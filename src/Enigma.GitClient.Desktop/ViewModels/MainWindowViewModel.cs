using System;
using System.ComponentModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Enigma.Avalonia.Desktop.Controls.InfoBar;
using Enigma.Avalonia.Desktop.Services;
using Enigma.GitClient.Core.Diagnostics;
using Enigma.GitClient.Core.Refs;
using Enigma.GitClient.Desktop.Navigation;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.ViewModels.Pages;

namespace Enigma.GitClient.Desktop.ViewModels;

/// <summary>
/// The repository window: the navigation rail, the repository strip, and the repository's commands —
/// the way back to the start window among them — which the History page's command bar shows.
/// </summary>
public sealed class MainWindowViewModel : ViewModelBase
{
    private readonly IAppWindows _windows;
    private readonly IInfoBarService _infoBar;
    private readonly HistoryPageViewModel _history;
    private readonly ISyncOperations _sync;
    private readonly IMergeOperations _merges;
    private readonly IAutoRefreshService _autoRefresh;
    private readonly ISystemInterop _interop;
    private bool _initialised;

    /// <summary>
    /// Initialises a new instance.
    /// </summary>
    /// <param name="shell">Owns the navigation rail and the pages on it.</param>
    /// <param name="repositoryContext">The repository the application is looking at.</param>
    /// <param name="windows">Takes the reader back to the start window when the repository is closed.</param>
    /// <param name="infoBar">Says so when the folder or a terminal could not be opened.</param>
    /// <param name="history">
    /// The graph page, which the command bar's fetch, pull and push bring up to date.
    /// </param>
    /// <param name="conflicts">The conflicts page, whose progress the banner shows.</param>
    /// <param name="sync">Backs the command bar's fetch, pull and push.</param>
    /// <param name="merges">Backs the banner's way out of a merge.</param>
    /// <param name="autoRefresh">
    /// Fetches and refreshes the repository on its own, and when the command bar's refresh asks;
    /// the graph is told what each refresh found.
    /// </param>
    /// <param name="interop">Opens the repository's folder in the file manager, and a terminal in it.</param>
    /// <param name="signInNotice">
    /// Says when git signed in on its own because an integration's stored token could not be read.
    /// </param>
    public MainWindowViewModel(
        IShellNavigation shell,
        IRepositoryContext repositoryContext,
        IAppWindows windows,
        IInfoBarService infoBar,
        HistoryPageViewModel history,
        ConflictResolutionPageViewModel conflicts,
        ISyncOperations sync,
        IMergeOperations merges,
        IAutoRefreshService autoRefresh,
        ISystemInterop interop,
        GitSignInNoticeViewModel signInNotice,
        SubmoduleNoticeViewModel submoduleNotice,
        SubmoduleWindowViewModel submoduleWindow)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(repositoryContext);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(infoBar);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(conflicts);
        ArgumentNullException.ThrowIfNull(sync);
        ArgumentNullException.ThrowIfNull(merges);
        ArgumentNullException.ThrowIfNull(autoRefresh);
        ArgumentNullException.ThrowIfNull(interop);
        ArgumentNullException.ThrowIfNull(signInNotice);
        ArgumentNullException.ThrowIfNull(submoduleNotice);
        ArgumentNullException.ThrowIfNull(submoduleWindow);

        // What follows the repository's state (branches, tags, the working tree, this strip) follows
        // the refresh on its own; the graph is told, because redrawing it is what costs the reader
        // their place, and it only does so when there is something new — or when the reader pressed
        // refresh, which is asking for exactly that. The references were read again, which set the
        // working-tree panel reading too. A file changed on disk moved no reference: only the working
        // tree is read again, and the uncommitted line follows it.
        autoRefresh.Refreshed += (_, result) => (result.Changes == RepositoryChanges.WorkingTree
            ? history.RefreshWorkingTreeAsync()
            : history.RefreshInPlaceAsync(result.Changed || result.Requested, workingTreeRead: true)).Forget();

        Shell = shell;
        Conflicts = conflicts;
        SignInNotice = signInNotice;
        SubmoduleNotice = submoduleNotice;
        SubmoduleWindow = submoduleWindow;
        RepositoryContext = repositoryContext;
        _windows = windows;
        _infoBar = infoBar;
        _history = history;

        // The history's fullscreen is the window's too: its strip, its bands and its rail step aside
        // (FEATURE-272A).
        _history.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(HistoryPageViewModel.IsFullscreen))
            {
                OnPropertyChanged(nameof(IsFullscreen));
            }
        };

        _sync = sync;
        _merges = merges;
        _autoRefresh = autoRefresh;
        _interop = interop;

        FetchCommand = new AsyncRelayCommand(RunSyncAsync(_sync.FetchAsync), () => CanSync);
        PullCommand = new AsyncRelayCommand(RunSyncAsync(_sync.PullAsync), () => CanSync);
        PushCommand = new AsyncRelayCommand(RunSyncAsync(() => _sync.PushAsync()), () => CanSync);

        AbortMergeCommand = new AsyncRelayCommand(OnAbortMergeAsync, () => IsMergeInProgress);
        ResolveConflictsCommand = new RelayCommand(() => Shell.GoTo(ShellPage.Conflicts), () => IsMergeInProgress);
        RefreshCommand = new AsyncRelayCommand(OnRefreshAsync, () => RepositoryContext.IsRepositoryOpen);
        CloseRepositoryCommand = new RelayCommand(OnCloseRepository);
        OpenFolderCommand = new AsyncRelayCommand(OnOpenFolderAsync, () => RepositoryContext.IsRepositoryOpen);
        OpenTerminalCommand = new AsyncRelayCommand(OnOpenTerminalAsync, () => RepositoryContext.IsRepositoryOpen);

        RepositoryContext.PropertyChanged += OnRepositoryContextPropertyChanged;
    }

    /// <summary>
    /// Gets the shell navigation the rail and the content area bind to.
    /// </summary>
    public IShellNavigation Shell { get; }

    /// <summary>
    /// Gets the notice that git signed in on its own because an integration's stored token could not be
    /// read, which the band under the operation banner shows.
    /// </summary>
    public GitSignInNoticeViewModel SignInNotice { get; }

    /// <summary>
    /// Gets the band that says when submodules are not on the commit the repository expects.
    /// </summary>
    public SubmoduleNoticeViewModel SubmoduleNotice { get; }

    /// <summary>
    /// Gets what the window says when it is open on a submodule: whose it is, and a band while it is on
    /// no branch.
    /// </summary>
    public SubmoduleWindowViewModel SubmoduleWindow { get; }

    /// <summary>
    /// Gets the conflicts page, which the banner reads its progress and its commit button from.
    /// </summary>
    /// <remarks>
    /// The banner has to say how far a merge has got before the page has ever been opened, so it
    /// binds straight through to the page rather than keeping a second copy of the same counters.
    /// </remarks>
    public ConflictResolutionPageViewModel Conflicts { get; }

    /// <summary>
    /// Gets a value indicating whether the history's diffs and details panel have the whole window: the
    /// repository strip, the bands under it and the navigation rail are hidden meanwhile (FEATURE-272A).
    /// </summary>
    public bool IsFullscreen => _history.IsFullscreen;

    /// <summary>
    /// Gets the navigation service the rail and the content area bind to.
    /// </summary>
    public INavigationService Navigation => Shell.Service;

    /// <summary>
    /// Gets the repository the application is looking at.
    /// </summary>
    public IRepositoryContext RepositoryContext { get; }

    /// <summary>
    /// Gets the window title: the open repository, then the product's name in words.
    /// </summary>
    public string WindowTitle
        => RepositoryContext.Repository is { } repository
            ? $"{repository.Name} — {ProductInformation.DisplayName}"
            : ProductInformation.DisplayName;

    /// <summary>
    /// Gets the repository name shown in the strip, or a prompt when none is open.
    /// </summary>
    public string RepositoryName => RepositoryContext.Repository?.Name ?? "No repository open";

    /// <summary>
    /// Gets the full path of the open repository, shown as the strip's tooltip.
    /// </summary>
    public string? RepositoryPath => RepositoryContext.Repository?.WorkTreePath;

    /// <summary>
    /// Gets a value indicating whether the open repository is a linked worktree, which the strip marks
    /// with a tree after its name.
    /// </summary>
    public bool IsLinkedWorktree => RepositoryContext.IsLinkedWorktree;

    /// <summary>
    /// Gets what the strip's tree says when the pointer rests on it: whose worktree this is.
    /// </summary>
    public string LinkedWorktreeTip
        => RepositoryContext.MainWorktreePath is { } main ? $"A worktree of {main}" : string.Empty;

    /// <summary>
    /// Gets where HEAD is, as a short label.
    /// </summary>
    public string HeadDisplayName => RepositoryContext.Head?.DisplayName ?? string.Empty;

    /// <summary>
    /// Gets a value indicating whether HEAD is detached, which the strip marks in a warning colour.
    /// </summary>
    public bool IsHeadDetached => RepositoryContext.Head?.IsDetached ?? false;

    /// <summary>
    /// Gets a value indicating whether HEAD is on a branch — unborn included — which the strip draws
    /// with the badge the history gives the checked-out branch.
    /// </summary>
    public bool IsOnBranch => RepositoryContext.IsRepositoryOpen && RepositoryContext.Head is { IsDetached: false };

    /// <summary>
    /// Gets a value indicating whether a multi-step operation is in progress.
    /// </summary>
    public bool HasOperationInProgress => RepositoryContext.Head?.HasOperationInProgress ?? false;

    /// <summary>
    /// Gets the banner text describing the operation in progress.
    /// </summary>
    public string OperationDescription
        => RepositoryContext.Head?.Operation switch
        {
            RepositoryOperation.Merge => "A merge is in progress. Resolve the conflicts, or abort it.",
            RepositoryOperation.CherryPick => "A cherry-pick is in progress.",
            RepositoryOperation.Revert => "A revert is in progress.",
            RepositoryOperation.Bisect => "A bisect session is running.",
            RepositoryOperation.Rebase =>
                "This repository was left in the middle of a rebase by another tool. "
                + "Enigma.GitClient never rebases; finish or abort it with git before continuing.",
            RepositoryOperation.ApplyMailbox => "An 'am' session is in progress.",
            _ => string.Empty,
        };

    /// <summary>
    /// Gets the command that refreshes everything: the application's one refresh button.
    /// </summary>
    /// <remarks>
    /// It runs what the automatic refresh runs — a quiet fetch from every remote, then the repository's
    /// HEAD, references and status read again — and, because the reader asked, the history is redrawn
    /// in place whether or not anything moved.
    /// No page has a refresh button of its own: every one of them follows this.
    /// </remarks>
    public AsyncRelayCommand RefreshCommand { get; }

    /// <summary>
    /// Gets the command that closes the repository and goes back to the start window.
    /// </summary>
    public RelayCommand CloseRepositoryCommand { get; }

    /// <summary>
    /// Gets the command that opens the repository's folder in the file manager — Explorer on Windows.
    /// </summary>
    public AsyncRelayCommand OpenFolderCommand { get; }

    /// <summary>
    /// Gets the command that opens a terminal in the repository's folder.
    /// </summary>
    public AsyncRelayCommand OpenTerminalCommand { get; }

    /// <summary>Gets the command that fetches from every remote.</summary>
    public AsyncRelayCommand FetchCommand { get; }

    /// <summary>Gets the command that pulls into the current branch.</summary>
    public AsyncRelayCommand PullCommand { get; }

    /// <summary>Gets the command that pushes the current branch.</summary>
    public AsyncRelayCommand PushCommand { get; }

    /// <summary>Gets the command that abandons a merge in progress.</summary>
    public AsyncRelayCommand AbortMergeCommand { get; }

    /// <summary>Gets the command that opens the conflicts page.</summary>
    public RelayCommand ResolveConflictsCommand { get; }

    /// <summary>
    /// Gets a value indicating whether a merge is waiting to be finished or abandoned.
    /// </summary>
    public bool IsMergeInProgress
        => RepositoryContext.Head?.Operation == Core.Refs.RepositoryOperation.Merge;

    /// <summary>
    /// Gets a value indicating whether there is a repository to synchronise at all.
    /// </summary>
    public bool CanSync => RepositoryContext.IsRepositoryOpen;

    /// <summary>Gets how many commits the branch has that its upstream does not.</summary>
    public string Ahead
        => (RepositoryContext.Refs.CurrentBranch?.Tracking.Ahead ?? 0)
            .ToString(System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>Gets how many commits the upstream has that the branch does not.</summary>
    public string Behind
        => (RepositoryContext.Refs.CurrentBranch?.Tracking.Behind ?? 0)
            .ToString(System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>Gets a value indicating whether there is anything to push.</summary>
    public bool IsAhead => RepositoryContext.Refs.CurrentBranch?.Tracking.Ahead > 0;

    /// <summary>Gets a value indicating whether there is anything to pull.</summary>
    public bool IsBehind => RepositoryContext.Refs.CurrentBranch?.Tracking.Behind > 0;

    /// <summary>
    /// Gets a value indicating whether the current branch has an upstream to compare against.
    /// </summary>
    public bool HasUpstream => RepositoryContext.Refs.CurrentBranch?.UpstreamShortName is { Length: > 0 };

    /// <summary>
    /// Selects the first page, the first time the window opens. Called once the window is on
    /// screen rather than while the container is still wiring itself up, because selecting a page
    /// builds it.
    /// </summary>
    /// <returns>A task that completes once the page is selected.</returns>
    public Task InitialiseAsync()
    {
        if (!_initialised)
        {
            _initialised = true;
            Shell.Start();
        }

        return Task.CompletedTask;
    }

    private void OnRepositoryContextPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(IRepositoryContext.Repository):
            case nameof(IRepositoryContext.IsRepositoryOpen):
                OnPropertyChanged(nameof(WindowTitle));
                OnPropertyChanged(nameof(RepositoryName));
                OnPropertyChanged(nameof(RepositoryPath));
                OnPropertyChanged(nameof(CanSync));
                OnPropertyChanged(nameof(IsOnBranch));
                RefreshCommand.NotifyCanExecuteChanged();
                OpenFolderCommand.NotifyCanExecuteChanged();
                OpenTerminalCommand.NotifyCanExecuteChanged();
                FetchCommand.NotifyCanExecuteChanged();
                PullCommand.NotifyCanExecuteChanged();
                PushCommand.NotifyCanExecuteChanged();

                // A repository opens on its history, whatever page the rail was left on — the
                // previous repository's Profiles or Settings, or the Profiles page a clone was
                // started from. The rail's selection outlives the window, which is built afresh.
                if (e.PropertyName == nameof(IRepositoryContext.Repository) && RepositoryContext.IsRepositoryOpen)
                {
                    Shell.GoTo(ShellPage.History);
                }

                break;
            case nameof(IRepositoryContext.Refs):
                NotifyTracking();
                break;
            case nameof(IRepositoryContext.Worktrees):
                OnPropertyChanged(nameof(IsLinkedWorktree));
                OnPropertyChanged(nameof(LinkedWorktreeTip));
                break;
            case nameof(IRepositoryContext.Head):
                OnPropertyChanged(nameof(HeadDisplayName));
                OnPropertyChanged(nameof(IsHeadDetached));
                OnPropertyChanged(nameof(IsOnBranch));
                OnPropertyChanged(nameof(HasOperationInProgress));
                OnPropertyChanged(nameof(OperationDescription));
                OnPropertyChanged(nameof(IsMergeInProgress));
                AbortMergeCommand.NotifyCanExecuteChanged();
                ResolveConflictsCommand.NotifyCanExecuteChanged();

                // The rail carries the conflicts page only while there is a merge to resolve.
                Shell.SetConflictsVisible(IsMergeInProgress);
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// Wraps a synchronise operation so the command bar shows the result of it without each command
    /// repeating the same four lines.
    /// </summary>
    /// <remarks>
    /// The graph is brought up to date at once: a push moves the remote-tracking branch, a pull the
    /// current one, a fetch any of them — and the graph redraws only when something did move.
    /// </remarks>
    private Func<Task> RunSyncAsync(Func<Task<bool>> operation)
        => async () =>
        {
            IsBusy = true;

            try
            {
                await operation().ConfigureAwait(true);
                await _history.RefreshInPlaceAsync(referencesMoved: false).ConfigureAwait(true);
            }
            finally
            {
                IsBusy = false;
                NotifyTracking();
            }
        };

    private async Task OnAbortMergeAsync()
    {
        IsBusy = true;

        try
        {
            await _merges.AbortAsync().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void NotifyTracking()
    {
        OnPropertyChanged(nameof(Ahead));
        OnPropertyChanged(nameof(Behind));
        OnPropertyChanged(nameof(IsAhead));
        OnPropertyChanged(nameof(IsBehind));
        OnPropertyChanged(nameof(HasUpstream));
    }


    /// <summary>
    /// Closes the repository and hands the screen back to the start window, which is where another
    /// one is chosen.
    /// </summary>
    private void OnCloseRepository()
    {
        RepositoryContext.Close();
        _windows.ShowStart();
    }

    private async Task OnOpenFolderAsync()
    {
        if (RepositoryContext.Repository is not { } repository)
        {
            return;
        }

        if (!await _interop.OpenPathAsync(repository.WorkTreePath).ConfigureAwait(true))
        {
            _infoBar.Notify(
                "The folder did not open",
                $"Nothing on this desktop opened '{repository.WorkTreePath}'.",
                InfoBarSeverity.Warning);
        }
    }

    private async Task OnOpenTerminalAsync()
    {
        if (RepositoryContext.Repository is not { } repository)
        {
            return;
        }

        if (!await _interop.OpenTerminalAsync(repository.WorkTreePath).ConfigureAwait(true))
        {
            _infoBar.Notify(
                "No terminal started",
                $"No terminal could be started in '{repository.WorkTreePath}'.",
                InfoBarSeverity.Warning);
        }
    }

    private async Task OnRefreshAsync()
    {
        IsBusy = true;
        try
        {
            await _autoRefresh.RequestRefreshAsync().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
