using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Enigma.GitClient.Core.Diff;
using Enigma.GitClient.Core.Configuration;
using Enigma.GitClient.Core.Files;
using Enigma.GitClient.Desktop.Services;

namespace Enigma.GitClient.Desktop.ViewModels.Panels;

/// <summary>
/// How the changed files are arranged.
/// </summary>
public enum ChangedFilesViewMode
{
    /// <summary>One flat row per file, each showing its whole path.</summary>
    List,

    /// <summary>Files nested under their directories.</summary>
    Tree,
}

/// <summary>
/// The two actions a host page puts on every row of a changed-files panel.
/// </summary>
/// <remarks>
/// The panel itself has no opinion about what should happen to a file — in the history it is
/// something to read, in the working tree it is something to stage or throw away. The host supplies
/// the verbs; the panel only draws them.
/// </remarks>
/// <param name="PrimaryLabel">What the first action is called.</param>
/// <param name="Primary">The first action.</param>
/// <param name="SecondaryLabel">What the second action is called, or <see langword="null"/>.</param>
/// <param name="Secondary">The second action, or <see langword="null"/>.</param>
/// <param name="PrimaryIcon">The Phosphor icon name shown on the first action's button.</param>
/// <param name="SecondaryIcon">The Phosphor icon name the row's menu shows beside the second action.</param>
public sealed record ChangedFileRowActions(
    string PrimaryLabel,
    AsyncRelayCommand<ChangedFileNodeViewModel> Primary,
    string? SecondaryLabel = null,
    AsyncRelayCommand<ChangedFileNodeViewModel>? Secondary = null,
    string PrimaryIcon = "Plus",
    string SecondaryIcon = "TrashSimple");

/// <summary>
/// One row of the changed-files panel, in either shape.
/// </summary>
/// <remarks>
/// The same row type serves the list and the tree, which is what lets the two views share a
/// selection and never disagree about what is selected.
/// </remarks>
public sealed class ChangedFileNodeViewModel : ViewModelBase
{
    private readonly ChangedFilesPanelViewModel _owner;

    /// <summary>
    /// Initialises a file row.
    /// </summary>
    /// <param name="owner">The panel the row belongs to, whose commands the row's menu runs.</param>
    /// <param name="file">The changed file.</param>
    /// <param name="label">What the row displays.</param>
    public ChangedFileNodeViewModel(
        ChangedFilesPanelViewModel owner,
        ChangedFile file,
        string label)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(file);

        _owner = owner;
        File = file;
        Label = label;
        Children = [];
    }

    /// <summary>
    /// Initialises a directory row.
    /// </summary>
    /// <param name="owner">The panel the row belongs to, whose commands the row's menu runs.</param>
    /// <param name="label">What the row displays.</param>
    /// <param name="fullPath">The directory's path.</param>
    /// <param name="counts">What the directory contains.</param>
    /// <param name="children">The rows beneath it.</param>
    /// <param name="isExpanded">Whether the row starts open.</param>
    public ChangedFileNodeViewModel(
        ChangedFilesPanelViewModel owner,
        string label,
        string fullPath,
        FileTreeCounts counts,
        IReadOnlyList<ChangedFileNodeViewModel> children,
        bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(owner);

        _owner = owner;
        Label = label;
        DirectoryPath = fullPath;
        Counts = counts;
        Children = children;
        IsExpanded = isExpanded;
    }

    /// <summary>Gets the command that copies the row's path, for the row's own menu.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> CopyPathCommand => _owner.CopyPathCommand;

    /// <summary>Gets the command that copies the row's file name.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> CopyNameCommand => _owner.CopyNameCommand;

    /// <summary>Gets the command that opens the row's file.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> OpenFileCommand => _owner.OpenFileCommand;

    /// <summary>Gets the command that shows the row's file in the file manager.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> RevealFileCommand => _owner.RevealFileCommand;

    /// <summary>Gets the command that opens the row's file on the repository's host.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> OpenOnHostCommand => _owner.OpenOnHostCommand;

    /// <summary>Gets what that menu item is called, which names the host.</summary>
    public string HostLinkLabel => _owner.HostLinkLabel;

    /// <summary>Gets a value indicating whether the row has a host to be opened on.</summary>
    public bool HasHostLink => _owner.HasHostLink && !IsDirectory;

    /// <summary>Gets the actions the host page put on the row, if any.</summary>
    public ChangedFileRowActions? Actions => _owner.Actions;

    /// <summary>Gets a value indicating whether the row has a host action to offer.</summary>
    public bool HasActions => Actions is not null;

    /// <summary>Gets a value indicating whether the row has a second host action.</summary>
    public bool HasSecondaryAction => Actions?.Secondary is not null;

    /// <summary>
    /// Gets the file this row stands for, or <see langword="null"/> for a directory.
    /// </summary>
    public ChangedFile? File { get; }

    /// <summary>
    /// Gets what the row displays: a file name, or a directory (possibly a collapsed chain).
    /// </summary>
    public string Label { get; }

    /// <summary>
    /// Gets the directory's path, empty for a file row.
    /// </summary>
    public string DirectoryPath { get; } = string.Empty;

    /// <summary>
    /// Gets the rows beneath this one.
    /// </summary>
    public IReadOnlyList<ChangedFileNodeViewModel> Children { get; }

    /// <summary>
    /// Gets what a directory row contains.
    /// </summary>
    public FileTreeCounts Counts { get; }

    /// <summary>
    /// Gets a value indicating whether this row is a directory.
    /// </summary>
    public bool IsDirectory => File is null;

    /// <summary>
    /// Gets or sets a value indicating whether a directory row is expanded.
    /// </summary>
    public bool IsExpanded { get; set => SetProperty(ref field, value); }

    /// <summary>
    /// Gets whether the tree would have opened this directory row on its own, which is what the reader
    /// leaving it some other way is measured against.
    /// </summary>
    internal bool DefaultExpanded { get; init; }

    /// <summary>
    /// Gets the file's path, used for selection and for asking for its patch.
    /// </summary>
    public string Path => File?.Path ?? DirectoryPath;

    /// <summary>
    /// Gets the single letter git uses for the change, which the row shows in a coloured chip.
    /// </summary>
    public string StatusGlyph
        => File?.ChangeKind switch
        {
            FileChangeKind.Added => "A",
            FileChangeKind.Modified => "M",
            FileChangeKind.Deleted => "D",
            FileChangeKind.Renamed => "R",
            FileChangeKind.Copied => "C",
            FileChangeKind.TypeChanged => "T",
            FileChangeKind.ModeChanged => "M",
            FileChangeKind.Unmerged => "U",
            _ => "?",
        };

    /// <summary>Gets a value indicating whether the file was added.</summary>
    public bool IsAdded => File?.ChangeKind == FileChangeKind.Added;

    /// <summary>Gets a value indicating whether the file was deleted.</summary>
    public bool IsDeleted => File?.ChangeKind == FileChangeKind.Deleted;

    /// <summary>Gets a value indicating whether the row is a submodule's.</summary>
    public bool IsSubmodule => File?.IsSubmodule == true;

    /// <summary>
    /// Gets a value indicating whether opening the file would run it — a program, a script, a
    /// shortcut (<see cref="RunnableFiles"/>). Such a file has no "Open" on its menu: it is shown in the
    /// file manager instead, since a commit's files are somebody else's content.
    /// </summary>
    public bool IsRunnable => !IsDirectory && RunnableFiles.IsRunnable(Path);

    /// <summary>
    /// Gets what a submodule's line says of it — "other commit checked out, modified content" — or an
    /// empty string for any other line.
    /// </summary>
    public string SubmoduleBadge
    {
        get
        {
            if (File is not { IsSubmodule: true } file)
            {
                return string.Empty;
            }

            List<string> parts = [];

            if (file.Submodule.CommitChanged)
            {
                parts.Add("other commit checked out");
            }

            if (file.Submodule.HasModifiedTracked)
            {
                parts.Add("modified content");
            }

            if (file.Submodule.HasUntracked)
            {
                parts.Add("untracked content");
            }

            return string.Join(", ", parts);
        }
    }

    /// <summary>Gets a value indicating whether the line carries a submodule badge.</summary>
    public bool HasSubmoduleBadge => SubmoduleBadge.Length > 0;

    /// <summary>Gets a value indicating whether the line's menu offers to open its submodule.</summary>
    public bool CanOpenSubmodule => IsSubmodule && !IsDeleted && _owner.CanOpenSubmodules;

    /// <summary>Gets the command that opens the line's submodule in a new window.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> OpenSubmoduleCommand => _owner.OpenSubmoduleCommand;

    /// <summary>Gets a value indicating whether the file moved or was copied.</summary>
    public bool IsMoved => File?.ChangeKind is FileChangeKind.Renamed or FileChangeKind.Copied;

    /// <summary>Gets a value indicating whether the file has unresolved conflicts.</summary>
    public bool IsConflicted => File?.ChangeKind == FileChangeKind.Unmerged;

    /// <summary>
    /// Gets the full path a moved file came from, shown as the rename label's tooltip.
    /// </summary>
    public string RenameSource => File is { IsRenamed: true, OldPath: { } oldPath } ? oldPath : string.Empty;

    /// <summary>
    /// Gets the rename arrow shown for a moved file.
    /// </summary>
    /// <remarks>
    /// A rename inside one directory — by far the common case — shows only the old name: the
    /// directory is unchanged, and repeating it costs the width the file's own name needs. A file
    /// that actually moved shows the whole old path, because that is the part worth reading.
    /// </remarks>
    public string RenameLabel
    {
        get
        {
            if (File is not { IsRenamed: true, OldPath: { } oldPath } file)
            {
                return string.Empty;
            }

            int separator = oldPath.LastIndexOf('/');
            string oldDirectory = separator < 0 ? string.Empty : oldPath.Substring(0, separator);

            return string.Equals(oldDirectory, file.DirectoryPath, StringComparison.Ordinal)
                ? $"← {oldPath.Substring(separator + 1)}"
                : $"← {oldPath}";
        }
    }

    /// <summary>
    /// Gets a value indicating whether the file moved.
    /// </summary>
    public bool IsRenamed => File?.IsRenamed == true;

    /// <summary>
    /// Gets the added and removed line counts, or an empty string for a binary file.
    /// </summary>
    public string LineCounts
    {
        get
        {
            if (File is null || File.IsBinary)
            {
                return File?.IsBinary == true ? "binary" : string.Empty;
            }

            // Nothing measured the change, so there is nothing honest to say about its size.
            if (!File.HasLineCounts)
            {
                return string.Empty;
            }

            return $"+{File.AddedLines.ToString(System.Globalization.CultureInfo.CurrentCulture)} "
                + $"−{File.RemovedLines.ToString(System.Globalization.CultureInfo.CurrentCulture)}";
        }
    }

    /// <summary>
    /// Gets the summary a directory row shows on the right.
    /// </summary>
    public string DirectorySummary
        => IsDirectory
            ? Counts.Total == 1
                ? "1 file"
                : $"{Counts.Total.ToString(System.Globalization.CultureInfo.CurrentCulture)} files"
            : string.Empty;

    /// <inheritdoc />
    public override string ToString() => IsDirectory ? $"{Label}/" : $"{StatusGlyph} {Label}";
}

/// <summary>
/// The panel listing what a change touched, as a flat list or as a tree — the user's choice, which
/// the specification asks for explicitly.
/// </summary>
public sealed class ChangedFilesPanelViewModel : ViewModelBase, IDisposable
{
    /// <summary>
    /// How many files a change may touch before the tree stops opening itself.
    /// </summary>
    /// <remarks>
    /// An expanded row is a realised row. A commit touching thousands of files would otherwise pay
    /// for every one of them the moment it is selected, so past this many the tree opens collapsed
    /// and the user expands what they care about.
    /// </remarks>
    public const int DefaultAutoExpandLimit = 500;

    private readonly ISystemInterop _interop;
    private readonly ISettingsService? _settings;
    private readonly IInstanceLauncher? _launcher;

    private IReadOnlyList<ChangedFile> _files = [];

    // The directories the reader opened or closed against the tree's default, by path: a rebuild of
    // the same change — a refresh, the filter, the list/tree toggle — gives every one still there the
    // state the reader left it in.
    private readonly Dictionary<string, bool> _expanded = new(StringComparer.Ordinal);

    /// <summary>
    /// Initialises a new instance.
    /// </summary>
    /// <param name="interop">Runs the row menu's clipboard and open-file actions.</param>
    public ChangedFilesPanelViewModel(ISystemInterop interop, ISettingsService? settings = null, IInstanceLauncher? launcher = null)
    {
        ArgumentNullException.ThrowIfNull(interop);

        _interop = interop;
        _settings = settings;
        _launcher = launcher;

        OpenSubmoduleCommand = new AsyncRelayCommand<ChangedFileNodeViewModel>(
            node =>
            {
                if (node is { CanOpenSubmodule: true } && _launcher is not null)
                {
                    _launcher.Launch(System.IO.Path.Combine(WorkTreePath, node.Path.Replace('/', System.IO.Path.DirectorySeparatorChar)));
                }

                return Task.CompletedTask;
            },
            node => node?.CanOpenSubmodule == true);

        ShowAsListCommand = new RelayCommand(() => ViewMode = ChangedFilesViewMode.List);
        ShowAsTreeCommand = new RelayCommand(() => ViewMode = ChangedFilesViewMode.Tree);
        ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty, () => SearchText.Length > 0);

        // Before the preferences are applied below: applying them rebuilds the rows, which re-evaluates
        // these two.
        ExpandAllCommand = new RelayCommand(() => SetAllExpanded(true), HasFolders);
        CollapseAllCommand = new RelayCommand(() => SetAllExpanded(false), HasFolders);

        CopyPathCommand = new AsyncRelayCommand<ChangedFileNodeViewModel>(
            node => _interop.CopyTextAsync(node?.Path ?? string.Empty));

        CopyNameCommand = new AsyncRelayCommand<ChangedFileNodeViewModel>(
            node => _interop.CopyTextAsync(node?.File?.Name ?? node?.Label ?? string.Empty));

        OpenFileCommand = new AsyncRelayCommand<ChangedFileNodeViewModel>(
            async node => await OpenAsync(node, reveal: false),
            CanReachOnDisk);

        RevealFileCommand = new AsyncRelayCommand<ChangedFileNodeViewModel>(
            async node => await OpenAsync(node, reveal: true),
            CanReachOnDisk);

        if (_settings is not null)
        {
            Apply(_settings.Current);
            _settings.Changed += OnSettingsChanged;
        }

        OpenOnHostCommand = new AsyncRelayCommand<ChangedFileNodeViewModel>(
            node => node?.File is { } file && OpenOnHost is { } open ? open(file) : Task.CompletedTask,
            node => node?.File is not null && OpenOnHost is not null);
    }

    /// <summary>
    /// Gets or sets what "open this file on the host" does, or <see langword="null"/> when the page
    /// has no host to open it on.
    /// </summary>
    /// <remarks>
    /// A delegate rather than a command, because only the host page knows which commit the file
    /// should be shown at — the panel only knows which file the row is.
    /// </remarks>
    public Func<ChangedFile, Task>? OpenOnHost
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasHostLink));
                OpenOnHostCommand.NotifyCanExecuteChanged();
                Rebuild();
            }
        }
    }

    /// <summary>
    /// Gets or sets what that menu item is called, which names the host.
    /// </summary>
    public string HostLinkLabel { get; set => SetProperty(ref field, value); } = "Open on the host";

    /// <summary>Gets a value indicating whether there is a host to open a file on.</summary>
    public bool HasHostLink => OpenOnHost is not null;

    /// <summary>Gets the command behind that menu item.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> OpenOnHostCommand { get; }

    /// <summary>
    /// Gets or sets what the panel says when it has nothing to show. The host sets it, because only
    /// the host knows what an empty panel means on its page.
    /// </summary>
    public string EmptyMessage { get; set => SetProperty(ref field, value); }
        = "Select a commit to see the files it changed.";

    /// <summary>
    /// Gets or sets the heading shown above that message.
    /// </summary>
    public string EmptyTitle { get; set => SetProperty(ref field, value); } = "No files";

    /// <summary>
    /// Gets or sets what the list is, said before its summary on the header's row — "Not staged" —
    /// or <see langword="null"/> when the page around it already says so. The host sets it.
    /// </summary>
    public string? Title
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HeaderTip));
            }
        }
    }

    /// <summary>
    /// Gets the header's title and summary in full, for its tooltip: on a narrow panel the row's
    /// buttons leave them little room, and they give way first (FEATURE-8F0A).
    /// </summary>
    public string HeaderTip => Title is { Length: > 0 } title ? $"{title} — {Summary}" : Summary;

    /// <summary>
    /// Gets or sets the actions the host page offers on every row, or <see langword="null"/> when
    /// the panel is read-only.
    /// </summary>
    public ChangedFileRowActions? Actions
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                // The rows hand the actions through, so they have to be rebuilt to pick them up.
                Rebuild();
            }
        }
    }

    /// <summary>
    /// Gets or sets the work tree the shown paths are relative to, which the row menu needs to
    /// reach a file on disk. Empty when the panel is showing a change from somewhere else.
    /// </summary>
    public string WorkTreePath
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OpenFileCommand.NotifyCanExecuteChanged();
                RevealFileCommand.NotifyCanExecuteChanged();
                OpenSubmoduleCommand.NotifyCanExecuteChanged();
            }
        }
    } = string.Empty;

    /// <summary>Gets the command that copies a row's path.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> CopyPathCommand { get; }

    /// <summary>Gets the command that copies a row's file name.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> CopyNameCommand { get; }

    /// <summary>Gets the command that opens a row's file with the desktop's default handler.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> OpenFileCommand { get; }

    /// <summary>Gets the command that shows a row's file in the file manager.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> RevealFileCommand { get; }

    /// <summary>
    /// Gets the rows currently shown, in whichever shape the user picked.
    /// </summary>
    public RangeObservableCollection<ChangedFileNodeViewModel> Nodes { get; } = [];

    /// <summary>
    /// Gets or sets how the files are arranged. A tree until the preference says otherwise, which is
    /// also the preference's own default.
    /// </summary>
    public ChangedFilesViewMode ViewMode
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(IsListMode));
                OnPropertyChanged(nameof(IsTreeMode));
                Rebuild();

                // After the rebuild, so the control now shown is handed a row it actually holds.
                AnnounceSelection();
            }
        }
    } = ChangedFilesViewMode.Tree;

    /// <summary>Gets a value indicating whether the flat list is shown.</summary>
    public bool IsListMode => ViewMode == ChangedFilesViewMode.List;

    /// <summary>Gets a value indicating whether the tree is shown.</summary>
    public bool IsTreeMode => ViewMode == ChangedFilesViewMode.Tree;

    /// <summary>
    /// Gets or sets a value indicating whether the filter box is on screen, which it is only when the
    /// reader asks for it: a box always there takes a row of the list's height (FEATURE-8F0A).
    /// </summary>
    /// <remarks>
    /// Closing it clears the filter: a box nobody sees must not go on hiding files from them.
    /// </remarks>
    public bool IsFilterOpen
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && !value)
            {
                SearchText = string.Empty;
            }
        }
    }

    /// <summary>
    /// Gets or sets a substring the shown paths must contain.
    /// </summary>
    public string SearchText
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                ClearSearchCommand.NotifyCanExecuteChanged();
                Rebuild();
            }
        }
    } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether a chain of single-child directories is shown as one
    /// row.
    /// </summary>
    public bool CollapseDirectories
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                Rebuild();
            }
        }
    } = true;

    /// <summary>
    /// Gets or sets the selected row, which the diff viewer follows. Only a file is ever selected.
    /// </summary>
    /// <remarks>
    /// A directory is refused, whoever offers it: the list, the keyboard or code. A selected directory
    /// had no diff to show, so the diff page was left open on "Select a file" and the file before it
    /// was lost (BUG-1B14). The selection stays where it was, and is announced again so that the
    /// control that offered the directory goes back to it.
    /// </remarks>
    public ChangedFileNodeViewModel? SelectedNode
    {
        get;
        set
        {
            if (value is { IsDirectory: true })
            {
                AnnounceSelection();
                return;
            }

            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(SelectedFile));
                OnPropertyChanged(nameof(ListSelection));
                OnPropertyChanged(nameof(TreeSelection));
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>
    /// Gets or sets the selection as the flat list sees it: <see cref="SelectedNode"/> while the list is
    /// the one shown, and nothing otherwise.
    /// </summary>
    /// <remarks>
    /// The view holds the list and the tree together, one of them hidden, and a hidden control still
    /// writes its selection back. The list holds only the tree's top rows, so a file nested in a folder
    /// is one it cannot select: bound to <see cref="SelectedNode"/> itself, it let go of its own
    /// selection and wrote that nothing over the tree's choice, and the first click on a nested file
    /// was lost (BUG-1B14). Each control is handed the selection only while it is the one shown, and
    /// is not listened to otherwise.
    /// </remarks>
    public ChangedFileNodeViewModel? ListSelection
    {
        get => IsListMode ? SelectedNode : null;
        set
        {
            if (IsListMode)
            {
                SelectedNode = value;
            }
        }
    }

    /// <summary>
    /// Gets or sets the selection as the tree sees it: <see cref="SelectedNode"/> while the tree is the
    /// one shown, and nothing otherwise (see <see cref="ListSelection"/>).
    /// </summary>
    public ChangedFileNodeViewModel? TreeSelection
    {
        get => IsTreeMode ? SelectedNode : null;
        set
        {
            if (IsTreeMode)
            {
                SelectedNode = value;
            }
        }
    }

    /// <summary>
    /// Gets the selected file, or <see langword="null"/> when nothing is selected.
    /// </summary>
    public ChangedFile? SelectedFile => SelectedNode?.File;

    /// <summary>
    /// Raised when the selection changes, so the diff viewer can follow it.
    /// </summary>
    public event EventHandler? SelectionChanged;

    /// <summary>
    /// Raised when a click let go of the selected line (<see cref="ToggleSelection"/>), after the
    /// selection is cleared.
    /// </summary>
    /// <remarks>
    /// Distinct from <see cref="SelectionChanged"/> going to nothing, which also happens on every
    /// rebuild — a filter, a refresh, a switch between list and tree — on the way to selecting the same
    /// path again. Only this one is the reader putting the file down.
    /// </remarks>
    public event EventHandler? SelectionReleased;

    /// <summary>
    /// What a plain click on a line does: the selected line lets go of the selection, and any other
    /// line takes it.
    /// </summary>
    /// <param name="node">The line clicked.</param>
    public void ToggleSelection(ChangedFileNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (!ReferenceEquals(node, SelectedNode))
        {
            SelectedNode = node;
            return;
        }

        SelectedNode = null;
        SelectionReleased?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Gets the command that switches to the flat list.</summary>
    public RelayCommand ShowAsListCommand { get; }

    /// <summary>Gets the command that switches to the tree.</summary>
    public RelayCommand ShowAsTreeCommand { get; }

    /// <summary>Gets the command that clears the search box.</summary>
    public RelayCommand ClearSearchCommand { get; }

    /// <summary>
    /// Gets the command that opens every folder of the tree, nested ones included.
    /// </summary>
    /// <remarks>
    /// Whatever <see cref="AutoExpandLimit"/> says: the limit is what the tree opens on its own, and
    /// this is the reader asking for all of it.
    /// </remarks>
    public RelayCommand ExpandAllCommand { get; }

    /// <summary>
    /// Gets the command that closes every folder of the tree. The selected file keeps the selection: a
    /// folder never takes it.
    /// </summary>
    public RelayCommand CollapseAllCommand { get; }

    /// <summary>Gets how many files the change touches.</summary>
    public int FileCount => _files.Count;

    /// <summary>Gets how many lines the change adds.</summary>
    public int AddedLines { get; private set => SetProperty(ref field, value); }

    /// <summary>Gets how many lines the change removes.</summary>
    public int RemovedLines { get; private set => SetProperty(ref field, value); }

    /// <summary>
    /// Gets the one-line summary shown in the panel's header.
    /// </summary>
    public string Summary
    {
        get
        {
            if (_files.Count == 0)
            {
                return "No files";
            }

            // Nothing measured these changes, so the header says how many files and stops there.
            return HasLineCounts
                ? $"{FileLabel(_files.Count)}, +{AddedLines.ToString(System.Globalization.CultureInfo.CurrentCulture)} "
                  + $"−{RemovedLines.ToString(System.Globalization.CultureInfo.CurrentCulture)}"
                : FileLabel(_files.Count);
        }
    }

    /// <summary>
    /// Gets a value indicating whether any of the shown files came with measured line counts.
    /// </summary>
    public bool HasLineCounts { get; private set => SetProperty(ref field, value); }

    /// <summary>
    /// Gets a value indicating whether the panel has nothing to show.
    /// </summary>
    public bool IsEmpty => Nodes.Count == 0;

    /// <summary>
    /// Replaces the files the panel shows.
    /// </summary>
    /// <param name="files">The changed files.</param>
    /// <param name="keepSelection">
    /// Whether this is a refresh of the same change: the selected path stays selected when the new
    /// files still have it, the directories keep the open or closed state they were left in, and the
    /// same files as before change nothing at all. <see langword="false"/> for another change
    /// altogether, whose list starts with nothing selected and its directories as the tree opens them.
    /// </param>
    public void SetFiles(IReadOnlyList<ChangedFile> files, bool keepSelection = true)
    {
        ArgumentNullException.ThrowIfNull(files);

        // The automatic refresh re-reads the working tree every few seconds, and nothing has changed
        // most of the time: rebuilding the rows then would only make the list jump.
        if (keepSelection && files.SequenceEqual(_files))
        {
            return;
        }

        string? keep = keepSelection ? SelectedFilePath : null;

        _files = files;

        int added = 0;
        int removed = 0;

        foreach (ChangedFile file in files)
        {
            added += file.AddedLines;
            removed += file.RemovedLines;
        }

        AddedLines = added;
        RemovedLines = removed;

        bool counted = false;

        foreach (ChangedFile file in files)
        {
            if (file.HasLineCounts)
            {
                counted = true;
                break;
            }
        }

        HasLineCounts = counted;

        OnPropertyChanged(nameof(FileCount));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(HeaderTip));

        Rebuild(keep, sameChange: keepSelection);
    }

    /// <summary>
    /// Selects the first file the panel shows: the list's first row, or the tree's first file depth
    /// first, with the directories above it opened so its row can be seen.
    /// </summary>
    /// <returns><see langword="true"/> when there was a file to select.</returns>
    public bool SelectFirstFile()
    {
        List<ChangedFileNodeViewModel> ancestors = [];
        ChangedFileNodeViewModel? first = FindFirstFile(Nodes, ancestors);

        if (first is null)
        {
            return false;
        }

        foreach (ChangedFileNodeViewModel directory in ancestors)
        {
            directory.IsExpanded = true;
        }

        SelectedNode = first;
        return true;
    }

    /// <summary>
    /// Clears the panel.
    /// </summary>
    public void Clear() => SetFiles([]);

    /// <summary>
    /// Selects a file by path, if it is shown.
    /// </summary>
    /// <param name="path">The file's path.</param>
    /// <returns><see langword="true"/> when a row was selected.</returns>
    public bool SelectPath(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        foreach (ChangedFileNodeViewModel node in Flatten(Nodes))
        {
            if (!node.IsDirectory && string.Equals(node.Path, path, StringComparison.Ordinal))
            {
                SelectedNode = node;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Enumerates every row, directories included, depth first.
    /// </summary>
    /// <param name="nodes">The rows to walk.</param>
    /// <returns>The rows and their descendants.</returns>
    public static IEnumerable<ChangedFileNodeViewModel> Flatten(IEnumerable<ChangedFileNodeViewModel> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        foreach (ChangedFileNodeViewModel node in nodes)
        {
            yield return node;

            foreach (ChangedFileNodeViewModel child in Flatten(node.Children))
            {
                yield return child;
            }
        }
    }

    /// <summary>
    /// Finds the first file row beneath some rows, depth first, collecting the directories on the way
    /// down to it.
    /// </summary>
    /// <param name="nodes">The rows to search.</param>
    /// <param name="ancestors">Receives the directories above the file, outermost first.</param>
    /// <returns>The file row, or <see langword="null"/> when there is none.</returns>
    private static ChangedFileNodeViewModel? FindFirstFile(
        IEnumerable<ChangedFileNodeViewModel> nodes,
        List<ChangedFileNodeViewModel> ancestors)
    {
        foreach (ChangedFileNodeViewModel node in nodes)
        {
            if (!node.IsDirectory)
            {
                return node;
            }

            ancestors.Add(node);

            if (FindFirstFile(node.Children, ancestors) is { } file)
            {
                return file;
            }

            ancestors.RemoveAt(ancestors.Count - 1);
        }

        return null;
    }

    /// <summary>
    /// Gets the path of the selected file, or <see langword="null"/> when no file is selected.
    /// </summary>
    private string? SelectedFilePath => SelectedNode?.IsDirectory == false ? SelectedNode.Path : null;

    private void Rebuild() => Rebuild(SelectedFilePath, sameChange: true);

    /// <summary>
    /// Tells the list and the tree what is selected, whether or not it changed: a control that offered
    /// a row the panel refused has to be told to go back.
    /// </summary>
    private void AnnounceSelection()
    {
        OnPropertyChanged(nameof(SelectedNode));
        OnPropertyChanged(nameof(ListSelection));
        OnPropertyChanged(nameof(TreeSelection));
    }

    /// <summary>
    /// Builds the rows again, selecting a path when it is still shown.
    /// </summary>
    /// <param name="previous">The path to select again, or <see langword="null"/> for none.</param>
    /// <param name="sameChange">
    /// Whether the rows show the same change as before, whose directories keep the state the reader
    /// left them in; another change starts from the default.
    /// </param>
    private void Rebuild(string? previous, bool sameChange)
    {
        List<ChangedFile> visible = [];

        foreach (ChangedFile file in _files)
        {
            if (Matches(file))
            {
                visible.Add(file);
            }
        }

        if (sameChange)
        {
            RememberExpansion();
        }
        else
        {
            _expanded.Clear();
        }

        List<ChangedFileNodeViewModel> nodes = [];

        if (ViewMode == ChangedFilesViewMode.List)
        {
            foreach (ChangedFile file in visible)
            {
                // The name alone. Two files of the same name in different directories are told
                // apart by the row's tooltip, which is the whole path — a column repeating it on
                // every row costs the name the width it needs to be read at all.
                nodes.Add(new ChangedFileNodeViewModel(this, file, file.Name));
            }
        }
        else
        {
            IReadOnlyList<FileTreeNode> tree = FileTreeBuilder.Build(
                visible,
                new FileTreeOptions { CollapseSingleChildDirectories = CollapseDirectories });

            bool expand = visible.Count <= AutoExpandLimit;

            foreach (FileTreeNode node in tree)
            {
                nodes.Add(Convert(node, expand));
            }
        }

        Nodes.ReplaceWith(nodes);

        OnPropertyChanged(nameof(IsEmpty));
        ExpandAllCommand.NotifyCanExecuteChanged();
        CollapseAllCommand.NotifyCanExecuteChanged();

        // Keeping the selection across a view-mode switch or a search is what makes the toggle feel
        // like a different view of the same thing rather than a reset.
        if (!SelectPath(previous))
        {
            SelectedNode = null;
        }
    }

    /// <summary>
    /// Whether the tree is shown with a folder in it, which is when there is anything to open or close.
    /// A nested folder is always under a top one, so the top rows are enough to tell.
    /// </summary>
    private bool HasFolders() => IsTreeMode && Nodes.Any(node => node.IsDirectory);

    private void SetAllExpanded(bool expanded)
    {
        foreach (ChangedFileNodeViewModel node in Flatten(Nodes))
        {
            if (node.IsDirectory)
            {
                node.IsExpanded = expanded;
            }
        }
    }

    private bool Matches(ChangedFile file)
        => SearchText.Trim().Length == 0 ||
           file.Path.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
           (file.OldPath?.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ?? false);

    private ChangedFileNodeViewModel Convert(FileTreeNode node, bool expand)
    {
        if (node is { IsDirectory: false, Change: { } change })
        {
            return new ChangedFileNodeViewModel(this, change, node.Name);
        }

        List<ChangedFileNodeViewModel> children = new(node.Children.Count);

        foreach (FileTreeNode child in node.Children)
        {
            children.Add(Convert(child, expand));
        }

        bool open = _expanded.TryGetValue(node.FullPath, out bool left) ? left : expand;

        return new ChangedFileNodeViewModel(this, node.Name, node.FullPath, node.Counts, children, open)
        {
            DefaultExpanded = expand,
        };
    }

    /// <summary>
    /// Notes which directory rows on screen the reader left otherwise than the tree opened them, before
    /// the rows are built again.
    /// </summary>
    /// <remarks>
    /// Only those: a directory the reader never touched follows the default, so a new auto-expand
    /// limit, or a change grown past it, still decides how it opens.
    /// </remarks>
    private void RememberExpansion()
    {
        foreach (ChangedFileNodeViewModel node in Flatten(Nodes))
        {
            if (!node.IsDirectory)
            {
                continue;
            }

            if (node.IsExpanded == node.DefaultExpanded)
            {
                _expanded.Remove(node.DirectoryPath);
            }
            else
            {
                _expanded[node.DirectoryPath] = node.IsExpanded;
            }
        }
    }

    /// <summary>
    /// Whether a row names something the menu can reach on disk. A deleted file and a directory row
    /// both fail this, and so does any row while the work tree is unknown.
    /// </summary>
    /// <summary>
    /// Gets a value indicating whether the panel can open a submodule's line in a new window: the
    /// working changes can, a commit's files cannot.
    /// </summary>
    public bool CanOpenSubmodules => _launcher is not null && WorkTreePath.Length > 0;

    /// <summary>Gets the command that opens a submodule's line in a new window.</summary>
    public AsyncRelayCommand<ChangedFileNodeViewModel> OpenSubmoduleCommand { get; }

    private bool CanReachOnDisk([NotNullWhen(true)] ChangedFileNodeViewModel? node)
        => node is { IsDirectory: false, IsDeleted: false } && WorkTreePath.Length > 0;

    private async Task OpenAsync(ChangedFileNodeViewModel? node, bool reveal)
    {
        if (!CanReachOnDisk(node))
        {
            return;
        }

        string full = System.IO.Path.Combine(WorkTreePath, node.Path.Replace('/', System.IO.Path.DirectorySeparatorChar));

        // A file that would run is shown, never opened, whichever way the request came: from a commit,
        // "open" would mean running whatever somebody else committed (SEC-03).
        if (reveal || node.IsRunnable)
        {
            await _interop.RevealPathAsync(full);
        }
        else
        {
            await _interop.OpenPathAsync(full);
        }
    }

    private static string FileLabel(int count)
        => count == 1
            ? "1 file"
            : $"{count.ToString(System.Globalization.CultureInfo.CurrentCulture)} files";

    /// <summary>
    /// Gets or sets how many files the tree will expand on its own.
    /// </summary>
    public int AutoExpandLimit
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                Rebuild();
            }
        }
    } = DefaultAutoExpandLimit;

    /// <summary>
    /// Takes the stored file-list preferences on, at startup and whenever they change.
    /// </summary>
    /// <param name="settings">The preferences.</param>
    /// <summary>
    /// Stops following the settings. The panel's owner calls it when the panel goes: the settings
    /// outlive every panel built on them (SOLID-04).
    /// </summary>
    public void Dispose()
    {
        if (_settings is not null)
        {
            _settings.Changed -= OnSettingsChanged;
        }
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e) => Apply(e.Settings);

    private void Apply(AppSettings settings)
    {
        ViewMode = settings.FilesView == FilesView.Tree ? ChangedFilesViewMode.Tree : ChangedFilesViewMode.List;
        AutoExpandLimit = settings.FilesAutoExpandLimit;
    }
}
