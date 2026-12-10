using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Enigma.Avalonia.Desktop.Controls.ContentDialog;
using Enigma.Avalonia.Desktop.Controls.InfoBar;
using Enigma.Avalonia.Desktop.Services;
using Enigma.GitClient.Core.Hosting;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Desktop.Controls;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.UnitTests.Infrastructure;
using Enigma.GitClient.Desktop.ViewModels.Dialogs;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.Views;
using Enigma.GitClient.Desktop.Views.Dialogs;
using Enigma.GitClient.Desktop.Views.Pages;
using Enigma.Icons.Avalonia;
using Enigma.Icons.Phosphor;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// A local branch's badge in the history renames it: the item in its menu, the dialog the branches
/// page asks with, and the history drawn again under the new name. Against real git, with a bare
/// <c>origin</c>.
/// </summary>
/// <remarks>
/// A branch that is published under its own name is renamed on <c>origin</c> too, when the dialog's
/// box for that is left ticked (FEATURE-4609): one pill before, one pill after.
/// </remarks>
[Collection(HeadlessCollection.Name)]
public sealed class HistoryRenameBranchTests
{
    private readonly HeadlessAvaloniaFixture _fixture;

    public HistoryRenameBranchTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    // ---------------------------------------------------------------- the menu

    [Fact]
    public void ALocalBranchsBadge_OffersRename_RightBeforeDelete()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildPublishedAsync(services);
            Git(repository, "branch", "topic");
            (Window window, HistoryPageView view) = await ShowAsync(services, repository);

            try
            {
                RefBadge badge = Badge(view, "topic");
                HistoryBranchViewModel topic = Assert.IsType<HistoryBranchViewModel>(badge.DataContext);
                Assert.True(topic.CanRename);

                ContextMenu menu = badge.ContextMenu!;
                menu.Open(badge);
                Dispatcher.UIThread.RunJobs();

                MenuItem[] shown = [.. menu.Items.OfType<MenuItem>().Where(item => item.IsVisible)];

                MenuItem rename = shown.Single(item => (item.Header as string) == "Rename \"topic\"…");
                MenuItem delete = shown.Single(item => (item.Header as string) == "Delete \"topic\"…");

                Assert.Equal(Array.IndexOf(shown, rename) + 1, Array.IndexOf(shown, delete));
                Assert.Same(topic.Commands.Rename, rename.Command);
                Assert.Same(topic, rename.CommandParameter);
                Assert.Equal(PhosphorIcon.PencilSimple, Assert.IsType<Icon>(rename.Icon).Kind);

                menu.Close();
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ARemoteBranchsBadge_DoesNotOfferRename()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildPublishedAsync(services);

            // Only on the remote: pushed, then deleted here.
            Git(repository, "branch", "topic");
            Git(repository, "push", "origin", "topic");
            Git(repository, "branch", "-D", "topic");
            (Window window, HistoryPageView view) = await ShowAsync(services, repository);

            try
            {
                RefBadge badge = Badge(view, "origin/topic");
                HistoryBranchViewModel remote = Assert.IsType<HistoryBranchViewModel>(badge.DataContext);
                Assert.True(remote.IsRemote);
                Assert.False(remote.CanRename);
                Assert.False(remote.Commands.Rename!.CanExecute(remote));

                ContextMenu menu = badge.ContextMenu!;
                menu.Open(badge);
                Dispatcher.UIThread.RunJobs();

                Assert.DoesNotContain(
                    menu.Items.OfType<MenuItem>().Where(item => item.IsVisible),
                    item => (item.Header as string)?.StartsWith("Rename", StringComparison.Ordinal) == true);

                menu.Close();
            }
            finally
            {
                window.Close();
            }
        });
    }

    // ---------------------------------------------------------------- renaming

    [Fact]
    public void ConfirmingTheDialog_RenamesTheBranch_AndTheHistoryDrawsTheNewName()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildPublishedAsync(services);
            Git(repository, "branch", "topic");

            HistoryBranchViewModel topic = (await LineAsync(services, repository, "Add the readme"))
                .Branches.Single(branch => branch.Name == "topic");

            services.Dialogs.OnShown = dialog =>
            {
                if (dialog.Content is Control { DataContext: RenameBranchDialogViewModel model })
                {
                    model.Name = "feature/renamed";
                }
            };

            services.Dialogs.Result = DialogResult.Primary;

            await topic.Commands.Rename!.ExecuteAsync(topic);

            // The branches page's dialog, as the branches page asks it.
            ContentDialog asked = Assert.Single(services.Dialogs.Shown);
            Assert.Equal("Rename branch", asked.Title);
            Assert.Equal("Rename", asked.PrimaryButtonText);
            Assert.Equal("topic", Assert.IsType<RenameBranchDialogViewModel>(((Control)asked.Content!).DataContext).CurrentName);

            Assert.Equal(string.Empty, Git(repository, "branch", "--list", "topic"));
            Assert.Equal("feature/renamed", Git(repository, "branch", "--list", "feature/renamed").TrimStart('*', ' '));

            string[] drawn = [.. Line(services, "Add the readme").Branches.Select(branch => branch.Name)];
            Assert.Contains("feature/renamed", drawn);
            Assert.DoesNotContain("topic", drawn);
        });
    }

    [Fact]
    public void RenamingTheCurrentBranch_KeepsHeadOnIt()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildPublishedAsync(services);

            HistoryBranchViewModel main = (await LineAsync(services, repository, "Add the readme"))
                .Branches.Single(branch => branch.Name == "main");
            Assert.True(main.IsCurrent);
            Assert.True(main.Commands.Rename!.CanExecute(main));

            services.Dialogs.OnShown = dialog =>
            {
                if (dialog.Content is Control { DataContext: RenameBranchDialogViewModel model })
                {
                    model.Name = "trunk";

                    // main is published, so its dialog offers origin too. Here only: this is about
                    // HEAD, and origin would not let the branch it checks out be renamed.
                    model.RenameOnRemote = false;
                }
            };

            services.Dialogs.Result = DialogResult.Primary;

            await main.Commands.Rename.ExecuteAsync(main);

            Assert.Equal("trunk", Git(repository, "symbolic-ref", "--short", "HEAD"));
            Assert.Equal("trunk", services.Get<IRepositoryContext>().Head?.BranchName);

            HistoryBranchViewModel trunk = Line(services, "Add the readme").Branches.Single(branch => branch.Name == "trunk");
            Assert.True(trunk.IsCurrent);
        });
    }

    [Fact]
    public void CancellingTheDialog_RenamesNothing()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildPublishedAsync(services);
            Git(repository, "branch", "topic");

            HistoryBranchViewModel topic = (await LineAsync(services, repository, "Add the readme"))
                .Branches.Single(branch => branch.Name == "topic");

            // A name typed, then Cancel.
            services.Dialogs.OnShown = dialog =>
            {
                if (dialog.Content is Control { DataContext: RenameBranchDialogViewModel model })
                {
                    model.Name = "renamed";
                }
            };

            services.Dialogs.Result = DialogResult.None;

            await topic.Commands.Rename!.ExecuteAsync(topic);

            Assert.Single(services.Dialogs.Shown);
            Assert.Equal("topic", Git(repository, "branch", "--list", "topic").TrimStart('*', ' '));
            Assert.Equal(string.Empty, Git(repository, "branch", "--list", "renamed"));
        });
    }

    // ---------------------------------------------------------------- the dialog

    [Fact]
    public void TheRenameDialog_OpensWithTheWholeNameSelected()
    {
        _fixture.RunAsync(async () =>
        {
            // The dialog on a real host, opened from a control that had the focus — the badge's menu,
            // as it is in the window.
            Button opener = new() { Content = "Rename" };
            ContentDialog host = new();
            Window window = new() { Content = new Panel { Children = { opener, host } }, Width = 1200, Height = 800 };
            window.Show();

            ContentDialogService dialogs = new();
            dialogs.RegisterHost(host);
            DialogFocus.Attach(host);

            opener.Focus();
            Assert.True(opener.IsFocused);

            RenameBranchDialogView view = new() { DataContext = new RenameBranchDialogViewModel("topic", ["main", "topic"]) };

            try
            {
                Task<DialogResult> asking = dialogs.ShowAsync(dialog =>
                {
                    dialog.Title = "Rename branch";
                    dialog.Content = view;
                    dialog.PrimaryButtonText = "Rename";
                    dialog.CloseButtonText = "Cancel";
                });

                for (int attempt = 0; attempt < 3; attempt++)
                {
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }

                TextBox name = view.GetLogicalDescendants()
                    .OfType<TextBox>()
                    .Single(box => global::Avalonia.Automation.AutomationProperties.GetName(box) == "New branch name");

                Assert.True(name.IsFocused, "the name box does not have the focus: the new name cannot be typed straight away");
                Assert.False(opener.IsFocused);
                Assert.Equal("topic", name.SelectedText);

                await host.HideAsync();
                await asking;
            }
            finally
            {
                window.Close();
            }
        });
    }

    // ---------------------------------------------------------------- the remote, in the dialog

    [Fact]
    public void TheDialog_OffersTheRemote_OnlyForABranchThatIsPublished()
    {
        RenameBranchDialogViewModel unpublished = new("topic", ["main", "topic"]);

        Assert.False(unpublished.CanRenameOnRemote);
        Assert.False(unpublished.RenameOnRemote);

        // There is no box to tick, and nothing ticks it from behind.
        unpublished.RenameOnRemote = true;
        Assert.False(unpublished.RenameOnRemote);

        RenameBranchDialogViewModel published = new("topic", ["main", "topic"], "origin", ["main", "topic"]);

        // Ticked as it opens: a rename is expected to reach the remote.
        Assert.True(published.CanRenameOnRemote);
        Assert.True(published.RenameOnRemote);
        Assert.Equal("Rename it on \"origin\" too", published.RemoteLabel);

        // What it does to the remote, and what leaving it unticked means.
        Assert.Contains("changes the remote for everyone who uses it", published.RemoteNote, StringComparison.Ordinal);
        Assert.Contains("pull request", published.RemoteNote, StringComparison.Ordinal);
        Assert.Contains("goes on following \"origin/topic\"", published.RemoteNote, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDialog_RefusesANameTheRemoteHas_OnlyWhileTheRemoteIsRenamedToo()
    {
        RenameBranchDialogViewModel model = new("topic", ["main", "topic"], "origin", ["main", "topic", "theirs"]);

        model.Name = "theirs";

        Assert.False(model.IsValid);
        Assert.Equal("\"origin\" already has a branch called \"theirs\".", model.ValidationMessage);

        // Here only, the remote's branch of that name is in nobody's way — and the Rename button has
        // to hear that the box changed the answer.
        int heard = 0;
        model.ValidationChanged += (_, _) => heard++;

        model.RenameOnRemote = false;

        Assert.True(model.IsValid);
        Assert.Equal(string.Empty, model.ValidationMessage);
        Assert.Equal(1, heard);

        model.RenameOnRemote = true;

        Assert.False(model.IsValid);
        Assert.Equal(2, heard);

        // A local branch of the name is refused either way, in the words it always was.
        model.Name = "main";
        Assert.Equal("A branch called \"main\" already exists.", model.ValidationMessage);
    }

    [Fact]
    public void TheDialogOfAPublishedBranch_ShowsTheBox_Ticked_WithWhatItDoesUnderIt()
    {
        _fixture.Run(() =>
        {
            RenameBranchDialogViewModel model = new("topic", ["main", "topic"], "origin", ["main", "topic"]);
            RenameBranchDialogView view = new() { DataContext = model };
            Window window = new() { Content = view, Width = 800, Height = 400 };
            window.Show();

            try
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                CheckBox box = view.FindControl<CheckBox>("RenameOnRemoteBox")!;
                TextBlock note = view.FindControl<TextBlock>("RemoteNoteText")!;

                Assert.True(box.IsEffectivelyVisible);
                Assert.True(box.IsChecked);
                Assert.Equal("Rename it on \"origin\" too", box.Content as string);
                Assert.Equal("Rename it on \"origin\" too", global::Avalonia.Automation.AutomationProperties.GetName(box));

                Assert.True(note.IsEffectivelyVisible);
                Assert.Equal(model.RemoteNote, note.Text);

                // The box is the model's answer.
                box.IsChecked = false;
                Assert.False(model.RenameOnRemote);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheDialogOfAnUnpublishedBranch_IsTheOneItAlwaysWas()
    {
        _fixture.Run(() =>
        {
            RenameBranchDialogView view = new() { DataContext = new RenameBranchDialogViewModel("topic", ["main", "topic"]) };
            Window window = new() { Content = view, Width = 800, Height = 400 };
            window.Show();

            try
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                Assert.False(view.FindControl<CheckBox>("RenameOnRemoteBox")!.IsEffectivelyVisible);
                Assert.False(view.FindControl<TextBlock>("RemoteNoteText")!.IsEffectivelyVisible);
            }
            finally
            {
                window.Close();
            }
        });
    }

    // ---------------------------------------------------------------- on the remote too

    [Fact]
    public void RenamingAPublishedBranch_OffersTheRemote_AndRenamingAnotherDoesNot()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildPublishedAsync(services);
            Publish(repository, "shared");
            Git(repository, "branch", "mine");

            CommitRowViewModel line = await LineAsync(services, repository, "Add the readme");

            // Asked, then cancelled: nothing is renamed, the two dialogs are what is looked at.
            services.Dialogs.Result = DialogResult.None;

            HistoryBranchViewModel shared = line.Branches.Single(branch => branch.Name == "shared");
            await shared.Commands.Rename!.ExecuteAsync(shared);

            HistoryBranchViewModel mine = line.Branches.Single(branch => branch.Name == "mine");
            await mine.Commands.Rename!.ExecuteAsync(mine);

            RenameBranchDialogViewModel[] asked =
            [
                .. services.Dialogs.Shown.Select(
                    dialog => Assert.IsType<RenameBranchDialogViewModel>(((Control)dialog.Content!).DataContext)),
            ];

            Assert.Equal(2, asked.Length);

            Assert.Equal("shared", asked[0].CurrentName);
            Assert.True(asked[0].CanRenameOnRemote);
            Assert.True(asked[0].RenameOnRemote);
            Assert.Equal("Rename it on \"origin\" too", asked[0].RemoteLabel);

            // Not published: there is no branch on a remote that is "the same one".
            Assert.Equal("mine", asked[1].CurrentName);
            Assert.False(asked[1].CanRenameOnRemote);
        });
    }

    [Fact]
    public void ConfirmingWithTheBoxTicked_RenamesTheBranchOnTheRemoteToo_AndItIsStillOnePill()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildPublishedAsync(services);
            Publish(repository, "topic");

            HistoryBranchViewModel topic = (await LineAsync(services, repository, "Add the readme"))
                .Branches.Single(branch => branch.Name == "topic");
            Assert.True(topic.HasRemote);

            // The name typed, the box left as it opens.
            TypeTheName(services, "feature/renamed");

            await topic.Commands.Rename!.ExecuteAsync(topic);

            // Here, and following its new name.
            Assert.Equal(string.Empty, Git(repository, "branch", "--list", "topic"));
            Assert.Equal(
                "origin/feature/renamed",
                Git(repository, "rev-parse", "--abbrev-ref", "feature/renamed@{upstream}"));

            // There: the new name in place of the old one.
            string[] there = ["feature/renamed", "main"];
            Assert.Equal(there, BranchesOn(services, repository));

            // One pill for the two, where a rename here alone leaves "origin/topic" beside the branch.
            CommitRowViewModel line = Line(services, "Add the readme");
            HistoryBranchViewModel renamed = line.Branches.Single(branch => branch.Name == "feature/renamed");

            Assert.True(renamed.HasRemote);
            Assert.Equal("origin/feature/renamed", renamed.Badge.Upstream);
            Assert.DoesNotContain(line.Branches, branch => branch.Name.EndsWith("topic", StringComparison.Ordinal));

            RecordedNotification said = Assert.IsType<RecordedNotification>(services.InfoBar.Last);
            Assert.Equal(InfoBarSeverity.Success, said.Severity);
            Assert.Equal("Renamed on \"origin\" too", said.Title);
            Assert.Equal(
                "\"origin\" now has \"feature/renamed\" in place of \"topic\", and the branch follows it.",
                said.Message);
        });
    }

    [Fact]
    public void ConfirmingWithTheBoxUnticked_RenamesTheBranchHereOnly()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildPublishedAsync(services);
            Publish(repository, "topic");

            HistoryBranchViewModel topic = (await LineAsync(services, repository, "Add the readme"))
                .Branches.Single(branch => branch.Name == "topic");

            TypeTheName(services, "renamed", onRemote: false);

            await topic.Commands.Rename!.ExecuteAsync(topic);

            Assert.Equal(string.Empty, Git(repository, "branch", "--list", "topic"));
            Assert.Equal("renamed", Git(repository, "branch", "--list", "renamed").TrimStart('*', ' '));

            // The remote is as it was, and the branch goes on following its old name there: what
            // the note under the box says of leaving it unticked.
            string[] there = ["main", "topic"];
            Assert.Equal(there, BranchesOn(services, repository));
            Assert.Equal("origin/topic", Git(repository, "rev-parse", "--abbrev-ref", "renamed@{upstream}"));

            Assert.DoesNotContain(
                services.InfoBar.Shown,
                note => note.Title.StartsWith("Renamed on", StringComparison.Ordinal));
        });
    }

    [Fact]
    public void AProfileThatMayNotPushThere_RenamesNothing_AndIsToldWhy()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(
                useRealRefReader: true,
                configure: collection =>
                {
                    collection.RemoveAll<IPushGuard>();
                    collection.AddSingleton<IPushGuard>(new RefusingPushGuard());
                });

            RepositoryHandle repository = await BuildPublishedAsync(services);
            Publish(repository, "topic");

            HistoryBranchViewModel topic = (await LineAsync(services, repository, "Add the readme"))
                .Branches.Single(branch => branch.Name == "topic");

            TypeTheName(services, "renamed");

            await topic.Commands.Rename!.ExecuteAsync(topic);

            // Neither side: a rename that may not reach the remote is not done by half.
            Assert.Equal("topic", Git(repository, "branch", "--list", "topic").TrimStart('*', ' '));
            Assert.Equal(string.Empty, Git(repository, "branch", "--list", "renamed"));

            string[] there = ["main", "topic"];
            Assert.Equal(there, BranchesOn(services, repository));

            // In the words a refused push hears, then what they mean for the rename.
            RecordedNotification said = Assert.IsType<RecordedNotification>(services.InfoBar.Last);
            Assert.Equal(InfoBarSeverity.Warning, said.Severity);
            Assert.Equal("Nothing was pushed", said.Title);
            Assert.EndsWith(
                " \"topic\" was not renamed: untick the remote in the dialog to rename it here only.",
                said.Message,
                StringComparison.Ordinal);
        });
    }

    [Fact]
    public void TheBranchTheRemoteChecksOut_IsRenamedNowhere_AndTheSentenceSaysWhatToDo()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildPublishedAsync(services);

            HistoryBranchViewModel main = (await LineAsync(services, repository, "Add the readme"))
                .Branches.Single(branch => branch.Name == "main");

            TypeTheName(services, "trunk");

            await main.Commands.Rename!.ExecuteAsync(main);

            // origin does not delete the branch it checks out, and the one push asks for both names
            // at once: it keeps no "trunk" beside its main, and main has its name back here.
            Assert.Equal("main", Git(repository, "symbolic-ref", "--short", "HEAD"));
            Assert.Equal("origin/main", Git(repository, "rev-parse", "--abbrev-ref", "main@{upstream}"));

            string[] there = ["main"];
            Assert.Equal(there, BranchesOn(services, repository));

            // An error, not a warning: it takes the host to put right.
            RecordedNotification said = Assert.IsType<RecordedNotification>(services.InfoBar.Last);
            Assert.Equal(InfoBarSeverity.Error, said.Severity);
            Assert.Equal("Could not rename \"main\"", said.Title);
            Assert.StartsWith(
                "\"main\" is the branch \"origin\" checks out by default",
                said.Message,
                StringComparison.Ordinal);
            Assert.Contains("Nothing was renamed.", said.Message, StringComparison.Ordinal);

            Assert.Contains(Line(services, "Add the readme").Branches, branch => branch.Name == "main");
        });
    }

    [Fact]
    public void ANameTheRemoteTookSinceTheLastFetch_IsAWarning_AndNothingIsRenamed()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildPublishedAsync(services);
            Publish(repository, "topic");

            // Somebody pushed a branch of that name: origin has it, and nothing here knows.
            Git(repository, "--git-dir", OriginPath(services), "branch", "theirs", "main");

            HistoryBranchViewModel topic = (await LineAsync(services, repository, "Add the readme"))
                .Branches.Single(branch => branch.Name == "topic");

            TypeTheName(services, "theirs");

            await topic.Commands.Rename!.ExecuteAsync(topic);

            Assert.Equal("topic", Git(repository, "branch", "--list", "topic").TrimStart('*', ' '));
            Assert.Equal(string.Empty, Git(repository, "branch", "--list", "theirs"));

            string[] there = ["main", "theirs", "topic"];
            Assert.Equal(there, BranchesOn(services, repository));

            // A warning: fetching, here, is what puts it right.
            RecordedNotification said = Assert.IsType<RecordedNotification>(services.InfoBar.Last);
            Assert.Equal(InfoBarSeverity.Warning, said.Severity);
            Assert.Equal("Could not rename \"topic\"", said.Title);
            Assert.StartsWith(
                "\"origin\" already has a branch called \"theirs\", which this repository has not fetched.",
                said.Message,
                StringComparison.Ordinal);
        });
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>
    /// A repository whose one commit is on <c>main</c>, published to a bare <c>origin</c> that
    /// <c>main</c> tracks.
    /// </summary>
    private static async Task<RepositoryHandle> BuildPublishedAsync(TestServices services)
    {
        string root = Path.Combine(services.ConfigurationRoot, "workspace");
        Directory.CreateDirectory(root);

        RepositoryHandle repository = await services.Get<IRepositoryService>()
            .InitAsync(Path.Combine(root, "local"), "main");

        Commit(repository, "README.md", "# one\n", "Add the readme");

        string origin = OriginPath(services);
        Directory.CreateDirectory(origin);
        Git(repository, "init", "--bare", origin);

        // "git init" takes its first branch from the machine's configuration: the remote is pointed
        // at main explicitly, so that main is the branch it checks out wherever the tests run.
        Git(repository, "--git-dir", origin, "symbolic-ref", "HEAD", "refs/heads/main");

        Git(repository, "remote", "add", "origin", origin);
        Git(repository, "push", "--set-upstream", "origin", "main");

        return repository;
    }

    private static string OriginPath(TestServices services)
        => Path.Combine(services.ConfigurationRoot, "workspace", "origin.git");

    /// <summary>
    /// A branch on <c>main</c>'s commit, published under its own name, which it then follows.
    /// </summary>
    private static void Publish(RepositoryHandle repository, string name)
    {
        Git(repository, "branch", name);
        Git(repository, "push", "--set-upstream", "origin", name);
    }

    /// <summary>
    /// The branches <c>origin</c> has, in name order.
    /// </summary>
    private static string[] BranchesOn(TestServices services, RepositoryHandle repository)
        => Git(repository, "--git-dir", OriginPath(services), "for-each-ref", "--format=%(refname:short)", "refs/heads/")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// Answers the rename dialog: the name typed, the remote's box left ticked or cleared, then Rename.
    /// </summary>
    private static void TypeTheName(TestServices services, string name, bool onRemote = true)
    {
        services.Dialogs.OnShown = dialog =>
        {
            if (dialog.Content is Control { DataContext: RenameBranchDialogViewModel model })
            {
                model.Name = name;

                if (!onRemote)
                {
                    model.RenameOnRemote = false;
                }
            }
        };

        services.Dialogs.Result = DialogResult.Primary;
    }

    /// <summary>
    /// An <see cref="IPushGuard"/> that could not check the profile, which is a refusal: it fails
    /// closed.
    /// </summary>
    private sealed class RefusingPushGuard : IPushGuard
    {
        public Task<PushPermission> CheckAsync(RepositoryHandle repository, string remote, CancellationToken cancellationToken = default)
            => Task.FromResult(PushPermission.Unchecked());
    }

    private static async Task<CommitRowViewModel> LineAsync(TestServices services, RepositoryHandle repository, string subject)
    {
        await services.Get<IRepositoryContext>().OpenAsync(repository);

        HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
        await page.ReloadAsync();

        return Line(services, subject);
    }

    private static CommitRowViewModel Line(TestServices services, string subject)
        => services.Get<HistoryPageViewModel>().Rows.Single(row => row.Subject == subject);

    private static async Task<(Window Window, HistoryPageView View)> ShowAsync(TestServices services, RepositoryHandle repository)
    {
        await services.Get<IRepositoryContext>().OpenAsync(repository);

        HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
        await page.ReloadAsync();

        HistoryPageView view = services.Get<HistoryPageView>();
        view.DataContext = page;

        Window window = new() { Content = view, Width = 1200, Height = 700 };
        window.Show();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        return (window, view);
    }

    private static RefBadge Badge(HistoryPageView view, string name)
        => view.GetVisualDescendants()
            .OfType<RefBadge>()
            .First(badge => badge.DataContext is HistoryBranchViewModel branch && branch.Name == name);

    private static void Commit(RepositoryHandle repository, string path, string content, string message)
    {
        string full = Path.Combine(repository.WorkTreePath, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);

        Git(repository, "add", "--all");
        Git(repository, "commit", "-m", message);
    }

    private static string Git(RepositoryHandle repository, params string[] arguments)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = "git",
            WorkingDirectory = repository.WorkTreePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        startInfo.Environment["GIT_AUTHOR_NAME"] = "Ada Lovelace";
        startInfo.Environment["GIT_AUTHOR_EMAIL"] = "ada@example.com";
        startInfo.Environment["GIT_COMMITTER_NAME"] = "Ada Lovelace";
        startInfo.Environment["GIT_COMMITTER_EMAIL"] = "ada@example.com";

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(startInfo)!;
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        return process.ExitCode == 0
            ? output.Trim()
            : throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {error}");
    }
}
