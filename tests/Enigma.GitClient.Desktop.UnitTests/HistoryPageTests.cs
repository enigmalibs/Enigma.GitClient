using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Avalonia.Input;
using Avalonia.Media;
using Enigma.Avalonia.Desktop.Controls.ContentDialog;
using Enigma.Avalonia.Desktop.Controls.InfoBar;
using Enigma.GitClient.Desktop.Controls;
using Enigma.GitClient.Desktop.Formatting;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.UnitTests.Infrastructure;
using Enigma.GitClient.Desktop.ViewModels.Dialogs;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.Views.Dialogs;
using Enigma.GitClient.Desktop.Views.Pages;
using Enigma.Icons.Avalonia;
using Enigma.Icons.Phosphor;
using Enigma.GitClient.Core.Configuration;
using Enigma.GitClient.Core.Git;
using Enigma.GitClient.Core.Graph;
using Enigma.GitClient.Core.History;
using Enigma.GitClient.Core.Refs;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Core.Status;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// Drives the history page against a real repository built for the test, which is the only way to
/// know the graph, the paging and the selection agree with what git actually reports.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class HistoryPageTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly HeadlessAvaloniaFixture _fixture;

    public HistoryPageTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    /// <summary>
    /// Builds a repository with a branch, a merge and an unmerged side branch, and opens it.
    /// </summary>
    private static async Task<RepositoryHandle> BuildHistoryAsync(TestServices services, int extraCommits = 0)
    {
        string root = Path.Combine(services.ConfigurationRoot, "workspace");
        Directory.CreateDirectory(root);

        RepositoryHandle repository = await services.Get<IRepositoryService>()
            .InitAsync(Path.Combine(root, "history"), "main");

        await CommitAsync(repository, "README.md", "# one\n", "Add the readme");
        await CommitAsync(repository, "src/app.txt", "one\n", "Add the application file");

        await GitAsync(repository, "checkout", "-b", "topic");
        await CommitAsync(repository, "src/topic.txt", "topic\n", "Work on the topic branch");

        await GitAsync(repository, "checkout", "main");
        await GitAsync(repository, "merge", "--no-ff", "topic", "-m", "Merge the topic branch");

        await CommitAsync(repository, "src/app.txt", "one\ntwo\n", "Extend the application file");

        await GitAsync(repository, "checkout", "-b", "feature", "HEAD~2");
        await CommitAsync(repository, "src/feature.txt", "feature\n", "Start the feature branch");
        await GitAsync(repository, "checkout", "main");

        for (int index = 0; index < extraCommits; index++)
        {
            await CommitAsync(
                repository,
                $"bulk/file{index.ToString(System.Globalization.CultureInfo.InvariantCulture)}.txt",
                "content\n",
                $"Bulk commit {index.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        }

        return repository;
    }

    private static async Task CommitAsync(RepositoryHandle repository, string path, string content, string message)
    {
        string full = Path.Combine(repository.WorkTreePath, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, content);

        await GitAsync(repository, "add", "--all");
        await GitAsync(repository, "commit", "-m", message);
    }

    private static Task GitAsync(RepositoryHandle repository, params string[] arguments)
    {
        System.Diagnostics.ProcessStartInfo startInfo = new()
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

        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(startInfo)!;
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        return process.ExitCode == 0
            ? Task.CompletedTask
            : throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {error}");
    }

    // ---------------------------------------------------------------- loading

    [Fact]
    public void Page_IsEmptyWithNoRepositoryOpen()
    {
        _fixture.Run(() =>
        {
            using TestServices services = TestServices.Build();
            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();

            Assert.True(page.IsEmpty);
            Assert.Contains("Open a repository", page.EmptyMessage, StringComparison.Ordinal);
            Assert.False(page.LoadMoreCommand.CanExecute(null));
        });
    }

    [Fact]
    public void Page_LoadsTheHistoryOfTheOpenRepository()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);

            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            Assert.False(page.IsEmpty);

            // Six commits across main, topic and feature, and every row carries a graph segment.
            Assert.Equal(6, page.Rows.Count);
            Assert.All(page.Rows, row => Assert.NotNull(row.Row));
            Assert.All(page.Rows, row => Assert.Equal(7, row.ShortSha.Length));
        });
    }

    [Fact]
    public void Page_MarksTheHeadCommitAndItsBadges()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            CommitRowViewModel head = page.Rows.Single(row => row.IsHead);

            Assert.Equal("Extend the application file", head.Subject);
            Assert.Contains(head.Refs, badge => badge.Name == "main" && badge.IsCurrent);
            Assert.True(head.HasRefs);
        });
    }

    [Fact]
    public void Page_FormatsTheAuthorAndTheDate()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            CommitRowViewModel row = page.Rows[0];

            Assert.Equal("Ada Lovelace", row.AuthorName);
            Assert.Equal("AL", row.AuthorInitials);
            Assert.Contains("ada@example.com", row.AuthorTooltip, StringComparison.Ordinal);
            Assert.Equal("just now", row.RelativeDate);
            Assert.NotEqual(string.Empty, row.AbsoluteDate);
        });
    }

    [Fact]
    public void Page_ShowsTheUncommittedRowOnlyWhenThereIsSomethingUncommitted()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            Assert.DoesNotContain(page.Rows, row => row.IsUncommitted);

            await File.WriteAllTextAsync(
                Path.Combine(repository.WorkTreePath, "src", "app.txt"),
                "one\ntwo\nthree uncommitted\n");

            await page.ReloadAsync();

            CommitRowViewModel uncommitted = Assert.Single(page.Rows, row => row.IsUncommitted);
            Assert.Same(page.Rows[0], uncommitted);
            Assert.Equal("Uncommitted changes", uncommitted.Subject);
            Assert.Null(uncommitted.Commit);
        });
    }

    [Fact]
    public void TheUncommittedLine_JoinsTheCheckedOutCommitByADashedLine_BelowANewerBranch()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);

            string root = Path.Combine(services.ConfigurationRoot, "workspace");
            Directory.CreateDirectory(root);
            RepositoryHandle repository = await services.Get<IRepositoryService>()
                .InitAsync(Path.Combine(root, "dashed"), "main");

            await CommitAsync(repository, "README.md", "# one\n", "Add the readme");
            await CommitAsync(repository, "src/app.txt", "one\n", "Add the application file");

            // A branch committed to after main, then main checked out again, with work on it.
            await GitAsync(repository, "checkout", "-b", "ahead");
            await CommitAsync(repository, "src/ahead.txt", "ahead\n", "Move ahead of main");
            await GitAsync(repository, "checkout", "main");
            await File.WriteAllTextAsync(Path.Combine(repository.WorkTreePath, "README.md"), "# edited\n");

            await services.Get<IRepositoryContext>().OpenAsync(repository);
            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            CommitRowViewModel uncommitted = page.Rows[0];
            CommitRowViewModel ahead = page.Rows.Single(row => row.Subject == "Move ahead of main");
            CommitRowViewModel head = page.Rows.Single(row => row.IsHead);

            Assert.True(uncommitted.IsUncommitted);
            Assert.Equal("Add the application file", head.Subject);

            // The newer branch sits beside the uncommitted line, never in its lane.
            int lane = uncommitted.Row.Lane;
            Assert.Equal(lane, head.Row.Lane);
            Assert.NotEqual(lane, ahead.Row.Lane);

            Assert.True(Assert.Single(uncommitted.Row.Edges).IsDashed);
            Assert.True(ahead.Row.Edges.Single(edge => edge.Kind == GraphEdgeKind.Straight && edge.FromLane == lane).IsDashed);
            Assert.True(head.Row.Edges.Single(edge => edge.Kind == GraphEdgeKind.MergeIn && edge.FromLane == lane).IsDashed);
            Assert.False(head.Row.Edges.Single(edge => edge.Kind == GraphEdgeKind.MergeIn && edge.FromLane != lane).IsDashed);

            // Nothing else is dashed, and nothing at all once the work is gone.
            Assert.Equal(3, page.Rows.SelectMany(row => row.Row.Edges).Count(edge => edge.IsDashed));

            await GitAsync(repository, "checkout", "--", "README.md");
            await page.ReloadAsync();

            Assert.DoesNotContain(page.Rows, row => row.IsUncommitted);
            Assert.DoesNotContain(page.Rows.SelectMany(row => row.Row.Edges), edge => edge.IsDashed);
        });
    }

    [Fact]
    public void Page_ShowsOneUncommittedRowWhenTwoLoadsOverlap()
    {
        _fixture.RunAsync(async () =>
        {
            GatedWorkingTreeProbe probe = new();
            using TestServices services = BuildWithProbe(probe);
            HistoryPageViewModel page = await OpenOverProbeAsync(services, probe);

            // Two reloads back to back — the page appearing while the automatic refresh redraws it.
            Task superseded = page.ReloadAsync();
            Task current = page.ReloadAsync();

            // git had answered the first one before it was superseded: cancelling cannot take that
            // answer back, and it reaches a list the second one has already cleared.
            probe.AnswerNext(dirty: true);
            await superseded.WaitAsync(Patience);

            probe.AnswerNext(dirty: true);
            await current.WaitAsync(Patience);

            CommitRowViewModel uncommitted = Assert.Single(page.Rows, row => row.IsUncommitted);
            Assert.Same(page.Rows[0], uncommitted);

            string[] commits = [.. page.Rows.Where(row => !row.IsUncommitted).Select(row => row.Sha)];
            Assert.Equal(6, commits.Length);
            Assert.Equal(commits.Length, commits.Distinct(StringComparer.Ordinal).Count());
        });
    }

    [Fact]
    public void Page_StaysBusyUntilTheLastOverlappingLoadHasFinished()
    {
        _fixture.RunAsync(async () =>
        {
            GatedWorkingTreeProbe probe = new();
            using TestServices services = BuildWithProbe(probe);
            HistoryPageViewModel page = await OpenOverProbeAsync(services, probe);

            Task superseded = page.ReloadAsync();
            Task current = page.ReloadAsync();

            probe.AnswerNext(dirty: false);
            await superseded.WaitAsync(Patience);

            // The second load is still waiting on git: the page says it is busy until it is over, which
            // is what keeps "load more" and the in-place refresh from starting a third. Read now and
            // asserted once both loads are over, so a failure never leaves one waiting.
            bool busyInBetween = page.IsBusy;

            probe.AnswerNext(dirty: false);
            await current.WaitAsync(Patience);

            Assert.True(busyInBetween);
            Assert.False(page.IsBusy);
        });
    }

    [Fact]
    public void Page_AFailedLoadIsOverWhileItsErrorIsStillOpen()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true, configure: collection =>
            {
                collection.RemoveAll<ICommitLogReader>();
                collection.AddSingleton<ICommitLogReader, FailingCommitLogReader>();
            });

            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            // The error stays until it is closed, as the real bar's does. The load must not wait for
            // that: a page left busy behind an unread error refuses "load more" and every refresh.
            services.InfoBar.HoldsOpen = true;
            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();

            await page.ReloadAsync().WaitAsync(Patience);

            Assert.False(page.IsBusy);
            Assert.True(services.InfoBar.IsOpen);

            RecordedNotification note = services.InfoBar.Last!;
            Assert.Equal("The history could not be read", note.Title);
            Assert.Equal("fatal: bad object HEAD", note.Message);
            Assert.Equal(InfoBarSeverity.Error, note.Severity);
            Assert.Null(note.DisplayDuration);
        });
    }

    // ---------------------------------------------------------------- paging

    [Fact]
    public void Page_PagesTheHistoryWithoutRepeatingACommit()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services, extraCommits: 8);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            page.PageSize = 5;
            await page.ReloadAsync();

            Assert.Equal(5, page.Rows.Count);
            Assert.True(page.HasMore);
            Assert.True(page.LoadMoreCommand.CanExecute(null));

            await page.LoadMoreCommand.ExecuteAsync(null);

            Assert.Equal(10, page.Rows.Count);

            while (page.HasMore)
            {
                await page.LoadMoreCommand.ExecuteAsync(null);
            }

            Assert.Equal(14, page.Rows.Count);
            Assert.Equal(14, page.Rows.Select(row => row.Sha).Distinct().Count());
            Assert.False(page.LoadMoreCommand.CanExecute(null));
        });
    }

    [Fact]
    public void Page_KeepsTheGraphConsistentAcrossPages()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services, extraCommits: 8);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel paged = services.Get<HistoryPageViewModel>();
            paged.PageSize = 3;
            await paged.ReloadAsync();

            while (paged.HasMore)
            {
                await paged.LoadMoreCommand.ExecuteAsync(null);
            }

            List<string> pagedLanes = [.. paged.Rows.Select(row =>
                $"{row.Sha}:{row.Row.Lane.ToString(System.Globalization.CultureInfo.InvariantCulture)}:{row.Row.Colour.ToString(System.Globalization.CultureInfo.InvariantCulture)}")];

            using TestServices second = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel whole = second.Get<HistoryPageViewModel>();
            await second.Get<IRepositoryContext>().OpenAsync(repository);
            await whole.ReloadAsync();

            List<string> wholeLanes = [.. whole.Rows.Select(row =>
                $"{row.Sha}:{row.Row.Lane.ToString(System.Globalization.CultureInfo.InvariantCulture)}:{row.Row.Colour.ToString(System.Globalization.CultureInfo.InvariantCulture)}")];

            Assert.Equal(wholeLanes, pagedLanes);
        });
    }

    // ---------------------------------------------------------------- the search

    [Fact]
    public void Search_MarksWhatItFoundAndHidesNothing()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            int rows = page.Rows.Count;
            Assert.Equal(6, rows);

            page.SearchText = "branch";

            // Every line is still there, and the graph with it: three of them are marked.
            Assert.Equal(rows, page.Rows.Count);
            Assert.Equal(3, page.MatchCount);

            // Nothing selected yet: three found, none of them the current one.
            Assert.Equal("match –/3", page.MatchSummary);

            Assert.All(
                page.Rows.Where(row => row.IsSearchMatch),
                row => Assert.Contains("branch", row.Subject, StringComparison.OrdinalIgnoreCase));

            Assert.Contains(page.Rows, row => !row.IsSearchMatch);
        });
    }

    [Fact]
    public void Search_MatchesTheBodyAsWellAsTheSubject()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);

            await File.WriteAllTextAsync(Path.Combine(repository.WorkTreePath, "notes.txt"), "note\n");
            await GitAsync(repository, "add", "--all");
            await GitAsync(repository, "commit", "-m", "Add a note", "-m", "Refs SUPPORT-4213 for the record");

            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            page.SearchText = "support-4213";

            CommitRowViewModel marked = Assert.Single(page.Rows, row => row.IsSearchMatch);

            Assert.Equal("Add a note", marked.Subject);
            Assert.Equal("match –/1", page.MatchSummary);
        });
    }

    [Fact]
    public void Search_SaysSoWhenItFoundNothing()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            page.SearchText = "nothing matches this";

            // The list is untouched — the page is not empty, and it says the search found nothing
            // rather than leaving the reader to wonder.
            Assert.False(page.IsEmpty);
            Assert.Equal(6, page.Rows.Count);
            Assert.Equal(0, page.MatchCount);
            Assert.Equal("no match", page.MatchSummary);
            Assert.All(page.Rows, row => Assert.False(row.IsSearchMatch));
        });
    }

    [Fact]
    public void Search_IsForgottenWhenTheBoxIsCleared()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            page.SearchText = "branch";
            Assert.True(page.HasSearch);
            Assert.Contains(page.Rows, row => row.IsSearchMatch);

            page.ClearSearchCommand.Execute(null);

            Assert.False(page.HasSearch);
            Assert.Equal(string.Empty, page.MatchSummary);
            Assert.Equal(0, page.MatchCount);
            Assert.All(page.Rows, row => Assert.False(row.IsSearchMatch));
        });
    }

    [Fact]
    public void Search_StepsThroughTheMatches_DownAndUp_AndWrapsAround()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            Assert.False(page.NextMatchCommand.CanExecute(null));
            Assert.False(page.PreviousMatchCommand.CanExecute(null));

            page.SearchText = "branch";

            List<CommitRowViewModel> found = [.. page.Rows.Where(row => row.IsSearchMatch)];
            Assert.Equal(3, found.Count);
            Assert.True(page.NextMatchCommand.CanExecute(null));

            // Nothing selected: down goes to the first match, from the top.
            page.NextMatchCommand.Execute(null);
            Assert.Same(found[0], page.SelectedRow);
            Assert.Equal(1, page.MatchPosition);
            Assert.Equal("match 1/3", page.MatchSummary);

            page.NextMatchCommand.Execute(null);
            page.NextMatchCommand.Execute(null);
            Assert.Same(found[2], page.SelectedRow);
            Assert.Equal("match 3/3", page.MatchSummary);

            // Past the last, back to the first.
            page.NextMatchCommand.Execute(null);
            Assert.Same(found[0], page.SelectedRow);

            // And up, past the first, round to the last.
            page.PreviousMatchCommand.Execute(null);
            Assert.Same(found[2], page.SelectedRow);

            page.PreviousMatchCommand.Execute(null);
            Assert.Same(found[1], page.SelectedRow);
            Assert.Equal("match 2/3", page.MatchSummary);
        });
    }

    [Fact]
    public void Search_StepsFromWhereverTheSelectionIs()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            page.SearchText = "branch";

            // A line the search did not find, picked by the reader: the counter says none is current,
            // and the arrows go to the nearest match below it, or above it.
            CommitRowViewModel miss = page.Rows.First(row => !row.IsSearchMatch);
            page.SelectedRow = miss;

            Assert.Equal(0, page.MatchPosition);
            Assert.Equal("match –/3", page.MatchSummary);

            int index = page.Rows.IndexOf(miss);
            CommitRowViewModel below = page.Rows.Skip(index + 1).Concat(page.Rows.Take(index)).First(row => row.IsSearchMatch);
            CommitRowViewModel above = page.Rows.Take(index).Reverse().Concat(page.Rows.Skip(index + 1).Reverse()).First(row => row.IsSearchMatch);

            page.NextMatchCommand.Execute(null);
            Assert.Same(below, page.SelectedRow);

            page.SelectedRow = miss;
            page.PreviousMatchCommand.Execute(null);
            Assert.Same(above, page.SelectedRow);
        });
    }

    [Fact]
    public void Search_WithNoSelection_GoesUpToTheLastMatch()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            page.SearchText = "branch";
            page.PreviousMatchCommand.Execute(null);

            Assert.Same(page.Rows.Last(row => row.IsSearchMatch), page.SelectedRow);
            Assert.Equal("match 3/3", page.MatchSummary);
        });
    }

    [Fact]
    public void Search_WithoutAMatch_CannotStep()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            page.SearchText = "branch";
            Assert.True(page.NextMatchCommand.CanExecute(null));

            page.SearchText = "nothing matches this";

            Assert.False(page.NextMatchCommand.CanExecute(null));
            Assert.False(page.PreviousMatchCommand.CanExecute(null));
            Assert.Equal("no match", page.MatchSummary);
        });
    }

    [Fact]
    public void TheSearchBox_StepsOnEnterAndShiftEnter_AndCarriesItsArrows()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            OpenTheSearchBar(window, model);

            TextBox box = view.FindControl<TextBox>("SearchBox")!;
            Button previous = view.FindControl<Button>("PreviousMatch")!;
            Button next = view.FindControl<Button>("NextMatch")!;
            TextBlock counter = view.FindControl<TextBlock>("MatchCounter")!;

            // The arrows, after the box: up for the previous match, down for the next.
            Assert.Same(model.PreviousMatchCommand, previous.Command);
            Assert.Same(model.NextMatchCommand, next.Command);
            Assert.Equal(PhosphorIcon.ArrowUp, Assert.IsType<Icon>(previous.Content).Kind);
            Assert.Equal(PhosphorIcon.ArrowDown, Assert.IsType<Icon>(next.Content).Kind);
            Assert.Equal("Go to the previous match", AutomationProperties.GetName(previous));
            Assert.Equal("Go to the next match", AutomationProperties.GetName(next));
            Assert.True(
                counter.TranslatePoint(new Point(0, 0), box)!.Value.X >= box.Bounds.Width,
                "the counter is not on the right of the box");

            model.SearchText = "branch";
            window.UpdateLayout();
            box.Focus();

            List<CommitRowViewModel> found = [.. model.Rows.Where(row => row.IsSearchMatch)];

            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Assert.Same(found[0], model.SelectedRow);

            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Assert.Same(found[1], model.SelectedRow);

            window.KeyPress(Key.Enter, RawInputModifiers.Shift, PhysicalKey.Enter, null);
            Assert.Same(found[0], model.SelectedRow);

            window.UpdateLayout();
            Assert.Equal("match 1/3", counter.Text);

            window.Close();
        });
    }

    [Fact]
    public void Escape_InTheSearchBox_ClearsTheSearch_AndKeepsTheFocusThere()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            OpenTheSearchBar(window, model);

            TextBox box = view.FindControl<TextBox>("SearchBox")!;
            TextBlock counter = view.FindControl<TextBlock>("MatchCounter")!;

            box.Focus();
            box.Text = "branch";
            window.UpdateLayout();

            Assert.Contains(model.Rows, row => row.IsSearchMatch);

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            // As the clear button does: no text, no match, no count.
            Assert.Equal(string.Empty, model.SearchText);
            Assert.True(string.IsNullOrEmpty(box.Text));
            Assert.DoesNotContain(model.Rows, row => row.IsSearchMatch);
            Assert.True(string.IsNullOrEmpty(counter.Text));
            Assert.False(model.ClearSearchCommand.CanExecute(null));

            // The next search is typed straight away.
            Assert.True(box.IsKeyboardFocusWithin, "the focus left the search box");
            Assert.Equal("Clear the search (Escape)", ToolTip.GetTip(view.FindControl<Button>("ClearSearch")!));

            window.Close();
        });
    }

    [Fact]
    public void Escape_InTheSearchBox_ClearsTheSearch_ThenPutsTheBarAway_BeforeItLeavesTheDiffs()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            model.RowCommands.ShowChanges.Execute(model.Rows.First(row => row.Commit is not null));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            // The bar is not under the diffs: the box can be clicked into while they are open.
            OpenTheSearchBar(window, model);
            TextBox box = view.FindControl<TextBox>("SearchBox")!;
            box.Focus();
            model.SearchText = "branch";
            window.UpdateLayout();

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(string.Empty, model.SearchText);
            Assert.True(model.IsSearchBarOpen, "the first Escape put the bar away rather than clearing the search");
            Assert.True(model.IsDiffViewOpen, "the first Escape put the diffs away rather than clearing the search");

            // Nothing left to clear: the next one puts the bar away, and the focus goes back to the diffs.
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Assert.False(model.IsSearchBarOpen);
            Assert.True(model.IsDiffViewOpen, "the second Escape put the diffs away rather than the bar");

            // And the one after that is the diffs'.
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();

            Assert.False(model.IsDiffViewOpen);

            window.Close();
        });
    }

    [Fact]
    public void Escape_InAnEmptySearchBox_PutsTheBarAway_AndChangesNothingElse()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            OpenTheSearchBar(window, model);

            TextBox box = view.FindControl<TextBox>("SearchBox")!;
            CommitRowViewModel selected = model.Rows.First(row => row.Commit is not null);
            model.SelectedRow = selected;
            box.Focus();

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Assert.False(model.IsSearchBarOpen);
            Assert.False(view.FindControl<Border>("SearchBar")!.IsVisible);
            Assert.Equal(string.Empty, model.SearchText);
            Assert.Same(selected, model.SelectedRow);
            Assert.False(model.IsDiffViewOpen);

            // The focus is not left on nothing: it is back on the graph, on the selected line.
            Assert.True(
                view.FindControl<ListBox>("CommitList")!.ContainerFromItem(selected)!.IsKeyboardFocusWithin,
                "the focus did not go back to the selected line");

            window.Close();
        });
    }

    [Fact]
    public void CtrlF_ShowsTheSearchBar_WithTheCaretInItsBox()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            ListBox list = view.FindControl<ListBox>("CommitList")!;
            TextBox box = view.FindControl<TextBox>("SearchBox")!;
            CommitRowViewModel selected = model.Rows.First(row => row.Commit is not null);
            model.SelectedRow = selected;
            window.UpdateLayout();

            // A line of the graph has the focus, as a click on it leaves it.
            Control line = list.ContainerFromItem(selected)!;
            line.Focus();

            Assert.False(model.IsSearchBarOpen);

            window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Assert.True(model.IsSearchBarOpen);
            Assert.True(box.IsKeyboardFocusWithin, "Ctrl+F did not put the caret in the search box");

            // Already shown: Ctrl+F from the graph goes back to the box, with what it holds selected.
            model.SearchText = "branch";
            line.Focus();

            window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
            Dispatcher.UIThread.RunJobs();

            Assert.True(model.IsSearchBarOpen);
            Assert.True(box.IsKeyboardFocusWithin, "Ctrl+F did not go back to the search box");
            Assert.Equal("branch", box.SelectedText);

            window.Close();
        });
    }

    [Fact]
    public void CtrlF_InADiff_IsTheDiffsOwnSearch()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            model.RowCommands.ShowChanges.Execute(model.Rows.First(row => row.Commit is not null));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Controls.Diff.DiffTextEditor editor = view.GetVisualDescendants()
                .OfType<Controls.Diff.DiffTextEditor>()
                .First(candidate => candidate.IsEffectivelyVisible);
            editor.TextArea.Focus();

            window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
            Dispatcher.UIThread.RunJobs();

            Assert.True(editor.SearchPanel.IsOpened, "Ctrl+F in the diff did not open the diff's search");
            Assert.False(model.IsSearchBarOpen, "Ctrl+F in the diff showed the history's search bar");

            window.Close();
        });
    }

    [Fact]
    public void PuttingTheSearchBarAway_ClearsTheSearch()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            Assert.False(page.IsSearchBarOpen);

            page.IsSearchBarOpen = true;
            page.SearchText = "branch";
            Assert.Contains(page.Rows, row => row.IsSearchMatch);

            page.IsSearchBarOpen = false;

            Assert.Equal(string.Empty, page.SearchText);
            Assert.DoesNotContain(page.Rows, row => row.IsSearchMatch);
            Assert.Equal(string.Empty, page.MatchSummary);
        });
    }

    [Fact]
    public void Escape_OnTheGraph_LeavesTheSearchAlone()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            model.SearchText = "branch";
            window.UpdateLayout();
            view.FindControl<ListBox>("CommitList")!.Focus();

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal("branch", model.SearchText);
            Assert.Contains(model.Rows, row => row.IsSearchMatch);

            window.Close();
        });
    }

    [Fact]
    public void Search_MarksThePageLoadedAfterIt()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services, extraCommits: 8);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            page.PageSize = 3;
            await page.ReloadAsync();

            Assert.Equal(3, page.Rows.Count);

            // "readme" is in the oldest commit, which the first page does not reach: the search
            // marks what is loaded, and what is loaded is what the reader asked for.
            page.SearchText = "readme";
            Assert.Equal(0, page.MatchCount);

            while (page.HasMore)
            {
                await page.LoadMoreCommand.ExecuteAsync(null);
            }

            Assert.Equal("Add the readme", Assert.Single(page.Rows, row => row.IsSearchMatch).Subject);
        });
    }

    [Fact]
    public void Search_LeavesTheUncommittedRowAlone()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);

            // A dirty working directory, which is what puts the pseudo-row at the top.
            await File.WriteAllTextAsync(Path.Combine(repository.WorkTreePath, "README.md"), "# dirty\n");

            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            CommitRowViewModel uncommitted = Assert.Single(page.Rows, row => row.IsUncommitted);

            // Its label is "Uncommitted changes", and it is not a commit message.
            page.SearchText = "uncommitted";

            Assert.False(uncommitted.IsSearchMatch);
            Assert.Equal(0, page.MatchCount);
        });
    }

    [Fact]
    public void Search_MarksTheRowsOnScreen()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, Panel workspace, _) =
                await ShowHistoryPageAsync(services);

            Assert.All(RowGrids(workspace), row => Assert.DoesNotContain("match", row.Classes));

            model.SearchText = "branch";
            window.UpdateLayout();

            List<Grid> rows = RowGrids(workspace);

            Assert.Equal(
                model.Rows.Count(row => row.IsSearchMatch),
                rows.Count(row => row.Classes.Contains("match")));

            // The marked rows are the ones the page marked, and no row left the list for it.
            Assert.Equal(model.Rows.Count, rows.Count);

            foreach (Grid row in rows)
            {
                Assert.Equal(
                    ((CommitRowViewModel)row.DataContext!).IsSearchMatch,
                    row.Classes.Contains("match"));
            }

            window.Close();
        });
    }

    [Fact]
    public void Search_WashesTheRowsItFound()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, Panel workspace, _) =
                await ShowHistoryPageAsync(services);

            Application application = Application.Current!;
            Assert.True(application.TryFindResource("SearchMatchBrush", application.ActualThemeVariant, out object? brush));

            Color found = Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

            // A row is always painted with something: that is what makes the whole line a hit
            // target for its own menu, washed or not.
            static Color Painted(Grid row) => Assert.IsAssignableFrom<ISolidColorBrush>(row.Background).Color;

            // Every line but the checked-out one, which has a wash of its own.
            List<Grid> plain() => [.. RowGrids(workspace).Where(row => !((CommitRowViewModel)row.DataContext!).IsHead)];

            Assert.All(RowGrids(workspace), row => Assert.NotEqual(found, Painted(row)));
            Assert.All(plain(), row => Assert.Equal(Colors.Transparent, Painted(row)));

            model.SearchText = "branch";
            window.UpdateLayout();

            List<Grid> washed = [.. RowGrids(workspace).Where(row => Painted(row) == found)];

            Assert.NotEmpty(washed);
            Assert.Equal(model.Rows.Count(row => row.IsSearchMatch), washed.Count);

            foreach (Grid row in RowGrids(workspace))
            {
                Assert.Equal(
                    ((CommitRowViewModel)row.DataContext!).IsSearchMatch,
                    Painted(row) == found);
            }

            model.ClearSearchCommand.Execute(null);
            window.UpdateLayout();

            Assert.All(plain(), row => Assert.Equal(Colors.Transparent, Painted(row)));

            window.Close();
        });
    }

    [Fact]
    public void Search_KeepsAFoundRowHoverableAndSelectable()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, Panel workspace, _) =
                await ShowHistoryPageAsync(services);

            Application application = Application.Current!;

            static Color Resource(string key)
            {
                Application application = Application.Current!;
                Assert.True(
                    application.TryFindResource(key, application.ActualThemeVariant, out object? brush),
                    $"the theme has no {key}");

                return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
            }

            Color found = Resource("SearchMatchBrush");
            Color hovered = Resource("SearchMatchHoverBrush");
            Color selected = Resource("SearchMatchSelectedBrush");

            // Three states a reader has to be able to tell apart.
            Assert.NotEqual(found, hovered);
            Assert.NotEqual(found, selected);
            Assert.NotEqual(hovered, selected);

            static Color Painted(Grid row) => Assert.IsAssignableFrom<ISolidColorBrush>(row.Background).Color;

            ListBox list = view.FindControl<ListBox>("CommitList")
                ?? throw new InvalidOperationException("The history page has no commit list.");

            model.SearchText = "branch";
            window.UpdateLayout();

            Grid match = RowGrids(workspace).First(row => ((CommitRowViewModel)row.DataContext!).IsSearchMatch);
            Grid miss = RowGrids(workspace).First(row => row.DataContext is CommitRowViewModel { IsSearchMatch: false, IsHead: false });

            Assert.Equal(found, Painted(match));
            Assert.Equal(Colors.Transparent, Painted(miss));

            // Hovered. The pseudo-class rather than a synthetic pointer, because it is the state the
            // style selects on and the one the branches page already sets by hand after a drag.
            ListBoxItem Container(Grid row) => list.GetRealizedContainers()
                .OfType<ListBoxItem>()
                .First(container => ReferenceEquals(container.DataContext, row.DataContext));

            ((IPseudoClasses)Container(match).Classes).Set(":pointerover", true);
            ((IPseudoClasses)Container(miss).Classes).Set(":pointerover", true);
            window.UpdateLayout();

            Assert.Equal(hovered, Painted(match));

            // A row the search did not find is still transparent under the pointer: its container
            // goes on painting the hover, which is what every other list in the application does.
            Assert.Equal(Colors.Transparent, Painted(miss));

            ((IPseudoClasses)Container(match).Classes).Set(":pointerover", false);
            ((IPseudoClasses)Container(miss).Classes).Set(":pointerover", false);
            window.UpdateLayout();

            Assert.Equal(found, Painted(match));

            // Selected.
            model.SelectedRow = (CommitRowViewModel)match.DataContext!;
            window.UpdateLayout();

            Assert.Equal(selected, Painted(match));
            Assert.Equal(Colors.Transparent, Painted(miss));

            // And a found row that is both selected and hovered still says "selected", which is the
            // state the reader is acting on.
            ((IPseudoClasses)Container(match).Classes).Set(":pointerover", true);
            window.UpdateLayout();

            Assert.Equal(selected, Painted(match));

            // Clearing the search puts every row back to the container's own states.
            ((IPseudoClasses)Container(match).Classes).Set(":pointerover", false);
            model.ClearSearchCommand.Execute(null);
            window.UpdateLayout();

            Assert.All(
                RowGrids(workspace).Where(row => !((CommitRowViewModel)row.DataContext!).IsHead),
                row => Assert.Equal(Colors.Transparent, Painted(row)));

            window.Close();
        });
    }

    [Fact]
    public void Search_HasAllThreeWashesInBothThemes()
    {
        _fixture.Run(() =>
        {
            Application application = Application.Current!;

            foreach (ThemeVariant variant in (ThemeVariant[])[ThemeVariant.Dark, ThemeVariant.Light])
            {
                foreach (string key in (string[])["SearchMatchBrush", "SearchMatchHoverBrush", "SearchMatchSelectedBrush"])
                {
                    Assert.True(
                        application.TryFindResource(key, variant, out object? brush),
                        $"the {variant} theme has no {key}");

                    Assert.IsAssignableFrom<ISolidColorBrush>(brush);
                }
            }
        });
    }

    // ---------------------------------------------------------------- the checked-out line

    private static Color ThemeColour(string key, ThemeVariant variant)
    {
        Assert.True(Application.Current!.TryFindResource(key, variant, out object? colour), $"the {variant} theme has no {key}");

        return Assert.IsType<Color>(colour);
    }

    private static Color BrushColour(string key)
    {
        Application application = Application.Current!;
        Assert.True(application.TryFindResource(key, application.ActualThemeVariant, out object? brush), $"the theme has no {key}");

        return Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
    }

    [Fact]
    public void TheCheckedOutLine_IsWashed_AndNoOtherLine()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, Panel workspace, _) =
                await ShowHistoryPageAsync(services);

            static Color Painted(Grid row) => Assert.IsAssignableFrom<ISolidColorBrush>(row.Background).Color;

            Assert.Single(model.Rows, row => row.IsHead);

            List<Grid> rows = RowGrids(workspace);
            Grid head = Assert.Single(rows, row => row.Classes.Contains("head"));

            // The line whose node carries the ring, across the whole of it.
            Assert.True(((CommitRowViewModel)head.DataContext!).IsHead);
            Assert.Equal(BrushColour("HeadRowBrush"), Painted(head));
            Assert.True(head.Bounds.Width > 400, $"the washed line was only {head.Bounds.Width} wide");

            Assert.All(rows.Where(row => !ReferenceEquals(row, head)), row => Assert.Equal(Colors.Transparent, Painted(row)));

            window.Close();
        });
    }

    [Fact]
    public void TheCheckedOutLine_AnswersForHoverAndSelection_AndGivesWayToTheSearch()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, Panel workspace, _) =
                await ShowHistoryPageAsync(services);

            static Color Painted(Grid row) => Assert.IsAssignableFrom<ISolidColorBrush>(row.Background).Color;

            ListBox list = view.FindControl<ListBox>("CommitList")
                ?? throw new InvalidOperationException("The history page has no commit list.");

            Grid head = RowGrids(workspace).Single(row => ((CommitRowViewModel)row.DataContext!).IsHead);
            ListBoxItem container = list.GetRealizedContainers()
                .OfType<ListBoxItem>()
                .First(item => ReferenceEquals(item.DataContext, head.DataContext));

            ((IPseudoClasses)container.Classes).Set(":pointerover", true);
            window.UpdateLayout();

            Assert.Equal(BrushColour("HeadRowHoverBrush"), Painted(head));

            // Selected — hovered or not — it is the ordinary selection, like any other line.
            model.SelectedRow = (CommitRowViewModel)head.DataContext!;
            window.UpdateLayout();

            Assert.Equal(BrushColour("EnigmaSelectionBrush"), Painted(head));

            ((IPseudoClasses)container.Classes).Set(":pointerover", false);
            window.UpdateLayout();

            Assert.Equal(BrushColour("EnigmaSelectionBrush"), Painted(head));

            model.SelectedRow = null;
            window.UpdateLayout();

            // Found by the search, it shows what the reader is doing now.
            model.SearchText = ((CommitRowViewModel)head.DataContext!).Subject;
            window.UpdateLayout();

            Assert.True(((CommitRowViewModel)head.DataContext!).IsSearchMatch);
            Assert.Equal(BrushColour("SearchMatchBrush"), Painted(head));

            model.ClearSearchCommand.Execute(null);
            window.UpdateLayout();

            Assert.Equal(BrushColour("HeadRowBrush"), Painted(head));

            window.Close();
        });
    }

    [Fact]
    public void TheCheckedOutLine_IsASubtleWash_InBothThemes()
    {
        _fixture.Run(() =>
        {
            static double Distance(Color one, Color other)
                => Math.Abs(one.R - other.R) + Math.Abs(one.G - other.G) + Math.Abs(one.B - other.B);

            foreach (ThemeVariant variant in (ThemeVariant[])[ThemeVariant.Dark, ThemeVariant.Light])
            {
                Color background = ThemeColour("EnigmaBackgroundColor", variant);
                Color selection = ThemeColour("EnigmaSelectionColor", variant);
                Color head = ThemeColour("HeadRowColor", variant);
                Color hovered = ThemeColour("HeadRowHoverColor", variant);

                // Visible: away from the page's background, and further under the pointer.
                Assert.True(Distance(head, background) >= 20, $"{variant}: the wash cannot be told from the background");
                Assert.True(Distance(hovered, background) > Distance(head, background), $"{variant}: the hover is no further");

                // Subtle: nearer the background than the selection is, hovered included.
                Assert.True(Distance(hovered, background) < Distance(selection, background) / 2, $"{variant}: the wash rivals the selection");

                // And blue, like the badge it goes with.
                Assert.True(head.B > head.R && head.B >= head.G, $"{variant}: the wash is not blue");
            }
        });
    }

    // ---------------------------------------------------------------- filters

    [Fact]
    public void Page_ShowsEveryBranch_NotOnlyTheCurrentOne()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            // "feature" is not checked out: its commit is there because every ref is walked.
            Assert.Contains(page.Rows, row => row.Subject == "Start the feature branch");
            Assert.Contains(page.Rows, row => row.Subject == "Extend the application file");
        });
    }

    [Fact]
    public void Page_FollowsEveryParentOfAMerge()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);

            // The merged topic branch is deleted, so its commit is reachable only through the merge's
            // second parent — and it is still in the graph.
            await GitAsync(repository, "branch", "-d", "topic");
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            Assert.Contains(page.Rows, row => row.Subject == "Work on the topic branch");
            Assert.Contains(page.Rows, row => row.Subject == "Merge the topic branch");
        });
    }

    [Fact]
    public void Toolbar_HasNoBranchScopeSelectorAndNoFirstParentSwitch()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, _, HistoryPageView view, _, _) = await ShowHistoryPageAsync(services);

            try
            {
                Assert.Empty(view.GetVisualDescendants().OfType<ComboBox>());
                Assert.Empty(view.GetVisualDescendants().OfType<CheckBox>());
            }
            finally
            {
                window.Content = null;
                window.Close();
            }
        });
    }

    // ---------------------------------------------------------------- selection

    [Fact]
    public void Page_PublishesTheSelectedCommitToTheShell()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            IRepositoryContext context = services.Get<IRepositoryContext>();
            await context.OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            page.SelectedRow = page.Rows[1];

            Assert.True(page.HasSelection);
            Assert.Equal(page.Rows[1].Sha, context.SelectedCommit?.Sha);

            page.SelectedRow = null;

            Assert.Null(context.SelectedCommit);
        });
    }

    [Fact]
    public void Page_ClearsItselfWhenTheRepositoryIsClosed()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            IRepositoryContext context = services.Get<IRepositoryContext>();
            await context.OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.OnAppearingAsync();

            Assert.False(page.IsEmpty);

            context.Close();
            await page.ReloadAsync();

            Assert.True(page.IsEmpty);
            Assert.Null(page.SelectedRow);
        });
    }

    // ---------------------------------------------------------------- formatting

    [Theory]
    [InlineData(0, "just now")]
    [InlineData(30, "just now")]
    [InlineData(60, "1 minute ago")]
    [InlineData(60 * 5, "5 minutes ago")]
    [InlineData(60 * 60, "1 hour ago")]
    [InlineData(60 * 60 * 5, "5 hours ago")]
    [InlineData(60 * 60 * 24, "1 day ago")]
    [InlineData(60 * 60 * 24 * 3, "3 days ago")]
    [InlineData(60 * 60 * 24 * 10, "1 week ago")]
    [InlineData(60 * 60 * 24 * 45, "1 month ago")]
    [InlineData(60 * 60 * 24 * 400, "1 year ago")]
    public void RelativeTime_ReadsTheWayAHistoryShould(int secondsAgo, string expected)
    {
        DateTimeOffset now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(expected, RelativeTime.Format(now.AddSeconds(-secondsAgo), now));
    }

    [Fact]
    public void RelativeTime_HandlesAFutureTimestamp()
    {
        DateTimeOffset now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal("just now", RelativeTime.Format(now.AddHours(3), now));
    }

    [Fact]
    public void RelativeTime_ReturnsNothingForAnUnsetTimestamp()
    {
        Assert.Equal(string.Empty, RelativeTime.Format(DateTimeOffset.MinValue));
        Assert.Equal(string.Empty, RelativeTime.FormatAbsolute(DateTimeOffset.MinValue));
    }

    [Fact]
    public void AuthorAvatar_GivesTheSameNameTheSameColourEveryTime()
    {
        int first = Controls.AuthorAvatar.IndexFor("Ada Lovelace");
        int second = Controls.AuthorAvatar.IndexFor("Ada Lovelace");

        Assert.Equal(first, second);
        Assert.NotEqual(first, Controls.AuthorAvatar.IndexFor("Grace Hopper"));
    }

    [Theory]
    [InlineData(null, 18, 9, 9)]
    [InlineData("profile", 36, 18, 14)]
    public void AuthorAvatar_IsDrawnAtItsRolesSize(string? role, double size, double radius, double letters)
    {
        _fixture.Run(() =>
        {
            Controls.AuthorAvatar avatar = new() { Initials = "AL", Seed = "Ada Lovelace" };

            if (role is not null)
            {
                avatar.Classes.Add(role);
            }

            Window window = new() { Content = new StackPanel { Children = { avatar } }, Width = 100, Height = 100 };
            window.Show();
            window.UpdateLayout();

            // The disc fills the control, round, and its letters scale with it: the history's column
            // keeps its 18 px avatar, and a profile's card draws the same control at twice that.
            Border disc = avatar.GetVisualDescendants().OfType<Border>().Single();
            TextBlock text = disc.GetVisualDescendants().OfType<TextBlock>().Single();

            Assert.Equal(new Size(size, size), avatar.Bounds.Size);
            Assert.Equal(new Size(size, size), disc.Bounds.Size);
            Assert.Equal(new CornerRadius(radius), disc.CornerRadius);
            Assert.Equal(letters, text.FontSize);
            Assert.Equal("AL", text.Text);

            window.Close();
        });
    }

    // ---------------------------------------------------------------- rendering

    [Fact]
    public void Page_RendersTheGraphWithItsColumns()
    {
        _fixture.RunAsync(async () =>
        {
            Application application = Application.Current!;
            ThemeVariant original = application.RequestedThemeVariant ?? ThemeVariant.Default;
            application.RequestedThemeVariant = ThemeVariant.Dark;

            try
            {
                using TestServices services = TestServices.Build(useRealRefReader: true);
                RepositoryHandle repository = await BuildHistoryAsync(services, extraCommits: 4);
                await services.Get<IRepositoryContext>().OpenAsync(repository);

                HistoryPageViewModel model = services.Get<HistoryPageViewModel>();
                await model.ReloadAsync();

                HistoryPageView view = services.Get<HistoryPageView>();
                view.DataContext = model;

                Window window = new() { Content = view, Width = 1200, Height = 460 };
                window.Show();

                for (int attempt = 0; attempt < 20; attempt++)
                {
                    Dispatcher.UIThread.RunJobs();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick(4);
                    Dispatcher.UIThread.RunJobs();
                }

                using Bitmap frame = window.CaptureRenderedFrame()
                    ?? throw new InvalidOperationException("The history page produced no rendered frame.");

                string directory = Path.Combine(AppContext.BaseDirectory, "snapshots");
                Directory.CreateDirectory(directory);
                frame.Save(Path.Combine(directory, "history-page.png"), PngBitmapEncoderOptions.Default);

                string[] texts = [.. view.GetVisualDescendants()
                    .OfType<TextBlock>()
                    .Select(block => block.Text ?? string.Empty)];

                Assert.Contains("Extend the application file", texts);
                Assert.Contains("Ada Lovelace", texts);
                Assert.Contains("main", texts);

                // The columns are named above the commits they hold.
                Assert.Contains("Message", texts);
                Assert.Contains("Author", texts);
                Assert.Contains("Date", texts);
                Assert.Contains("Commit", texts);
                Assert.Contains(texts, text => text.Length == 7 && text.All(char.IsAsciiLetterOrDigit));

                window.Close();
            }
            finally
            {
                application.RequestedThemeVariant = original;
            }
        });
    }

    // ---------------------------------------------------------------- the row's hit area

    /// <summary>
    /// Finds the grids the rows are drawn with — the ones carrying each row's own context menu.
    /// </summary>
    private static List<Grid> RowGrids(Panel workspace)
        => [.. workspace.GetVisualDescendants()
            .OfType<Grid>()
            .Where(grid => grid.ContextMenu is not null && grid.DataContext is CommitRowViewModel)];

    [Fact]
    public void Row_OpensItsMenuFromAnywhereOnTheLine()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, _, _, Panel workspace, _) = await ShowHistoryPageAsync(services);

            Grid row = Assert.IsType<Grid>(RowGrids(workspace).FirstOrDefault());

            // The line is the row: whatever the columns do, the grid is as wide as the list gives it.
            Assert.True(row.Bounds.Width > 400, $"the row was only {row.Bounds.Width} wide");

            // The message column's cell, which holds the subject in the line's first band.
            Panel subject = row.Children.OfType<Panel>().Single(cell => cell.Name == "SubjectCell");

            // The gap between two columns — ten points of ColumnSpacing carrying no child at all,
            // which is exactly where a right-click used to fall through to the list.
            Point gap = new(subject.Bounds.Right + 5, row.Bounds.Height / 2);

            Assert.False(
                row.Children.Any(child => child.Bounds.Contains(gap)),
                "the point picked for the test is inside a cell, so it proves nothing");

            // Hit testing reads the composed frame, so the window has to have drawn one.
            Render(window);

            Assert.Same(row, MenuOwnerAt(window, row.TranslatePoint(gap, window)));

            // And a point over a cell still reaches the same menu, through the cell.
            Assert.Same(row, MenuOwnerAt(window, row.TranslatePoint(subject.Bounds.Center, window)));

            window.Close();
        });
    }

    [Fact]
    public void ALinesMenu_IsBuiltFromItsEntriesAndABranchBadgeHasItsOwn()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, _, _, Panel workspace, _) = await ShowHistoryPageAsync(services);

            Grid line = RowGrids(workspace).First(grid => ((CommitRowViewModel)grid.DataContext!).HasBranch);
            CommitRowViewModel row = (CommitRowViewModel)line.DataContext!;

            ContextMenu menu = line.ContextMenu!;
            menu.Open(line);
            Render(window);

            string[] headers = [.. menu.GetLogicalDescendants()
                .OfType<MenuItem>()
                .Select(item => item.Header as string ?? string.Empty)
                .Where(header => header != "-")];

            Assert.Equal(
                row.MenuEntries.Where(entry => !entry.IsSeparator).Select(entry => entry.Header),
                headers);
            Assert.Contains(headers, header => header.EndsWith("as merge source", StringComparison.Ordinal));

            menu.Close();

            // Each branch badge on the line opens a menu about that branch; the line's own is
            // behind it for everything else.
            RefBadge[] badges = [.. line.GetVisualDescendants().OfType<RefBadge>()];
            Assert.Equal(row.Branches.Count, badges.Count(badge => badge.ContextMenu is not null));

            window.Close();
        });
    }

    /// <summary>
    /// Draws the window, which is what gives the headless platform a frame to hit-test against.
    /// </summary>
    private static void Render(Window window)
    {
        window.UpdateLayout();

        for (int attempt = 0; attempt < 10; attempt++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick(4);
            Dispatcher.UIThread.RunJobs();
        }
    }

    /// <summary>
    /// The control a right-click at a point would open a menu from: the nearest ancestor of what
    /// the pointer lands on that carries one.
    /// </summary>
    private static Control? MenuOwnerAt(Window window, Point? point)
        => (window.InputHitTest(point ?? throw new InvalidOperationException("The point is not in the window.")) as Visual)?
            .GetSelfAndVisualAncestors()
            .OfType<Control>()
            .FirstOrDefault(control => control.ContextMenu is not null);

    // ---------------------------------------------------------------- the columns and their header

    /// <summary>
    /// Reads the pixels of a region of the window's next frame, top row first.
    /// </summary>
    private static int[] RenderedPixels(Window window, PixelRect region)
    {
        Render(window);

        using Bitmap frame = window.CaptureRenderedFrame()
            ?? throw new InvalidOperationException("The window produced no rendered frame.");

        int stride = frame.PixelSize.Width * 4;
        byte[] bytes = new byte[stride * frame.PixelSize.Height];
        System.Runtime.InteropServices.GCHandle pinned = System.Runtime.InteropServices.GCHandle.Alloc(
            bytes,
            System.Runtime.InteropServices.GCHandleType.Pinned);

        try
        {
            frame.CopyPixels(new PixelRect(frame.PixelSize), pinned.AddrOfPinnedObject(), bytes.Length, stride);
        }
        finally
        {
            pinned.Free();
        }

        List<int> pixels = new(region.Width * region.Height);

        for (int y = region.Y; y < region.Bottom; y++)
        {
            for (int x = region.X; x < region.Right; x++)
            {
                pixels.Add(BitConverter.ToInt32(bytes, (y * stride) + (x * 4)));
            }
        }

        return [.. pixels];
    }

    [Fact]
    public void TheColumnTitles_StopAtTheDetailsPanel_AsTheRowsDo()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            // Narrow enough that, with the panel open, the columns' minimums no longer fit beside it.
            window.Width = 820;
            model.SelectedRow = model.Rows.First(candidate => candidate.Commit is not null);
            Render(window);

            Border panel = view.FindControl<Border>("DetailsPanel")!;
            Border header = view.FindControl<Border>("ColumnHeader")!;
            Grid titles = view.FindControl<Grid>("HeaderRow")!;
            Assert.True(panel.IsVisible);

            Point panelOrigin = panel.TranslatePoint(default, window)!.Value;
            Point headerOrigin = header.TranslatePoint(default, window)!.Value;

            // The rows and the titles are laid out past the panel's edge alike; the rows are cut there.
            TextBlock commitTitle = titles.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == "Commit");
            Assert.True(
                commitTitle.TranslatePoint(default, window)!.Value.X > panelOrigin.X,
                "the window is not narrow enough for the titles to reach the panel");

            // The panel, at the height of the titles: what is drawn there must be the panel's alone.
            PixelRect region = new(
                (int)Math.Ceiling(panelOrigin.X) + 1,
                (int)Math.Ceiling(headerOrigin.Y) + 1,
                (int)panel.Bounds.Width - 2,
                (int)header.Bounds.Height - 2);

            int[] drawn = RenderedPixels(window, region);

            titles.Opacity = 0;
            int[] withoutTitles = RenderedPixels(window, region);

            Assert.True(drawn.SequenceEqual(withoutTitles), "the column titles are drawn over the details panel");

            window.Close();
        });
    }

    [Fact]
    public void Columns_StartAtTheirDefaults()
    {
        HistoryColumnLayout columns = new();

        Assert.Equal(0, columns.RefsWidth);
        Assert.Equal(190, columns.AuthorWidth);
        Assert.Equal(110, columns.DateWidth);
        Assert.Equal(70, columns.ShaWidth);

        // Nothing has been laid out yet, so the header is Auto rather than a width of zero.
        Assert.True(double.IsNaN(columns.HeaderWidth));
        Assert.Equal(HistoryColumnLayout.MinimumMessageWidth, columns.MessageWidth);
    }

    [Fact]
    public void Columns_TakeTheMeasuredBadgeWidthUntilTheReaderResizesThatColumn()
    {
        HistoryColumnLayout columns = new() { Viewport = 1000 };

        columns.SeedRefsWidth(140);
        Assert.Equal(140, columns.RefsWidth);

        columns.SeedRefsWidth(60);
        Assert.Equal(60, columns.RefsWidth);

        columns.Resize(HistoryColumn.Refs, 40);
        Assert.Equal(100, columns.RefsWidth);

        // From here the width is the reader's: a refresh that measures the badges again leaves it.
        columns.SeedRefsWidth(60);
        Assert.Equal(100, columns.RefsWidth);
    }

    [Theory]
    // The badge column sits before the message and grows to the right; the three after it grow to
    // the left, so every grip follows the pointer.
    [InlineData(HistoryColumn.Refs, 30, 30)]
    [InlineData(HistoryColumn.Refs, -30, 0)]
    [InlineData(HistoryColumn.Author, -30, 220)]
    [InlineData(HistoryColumn.Author, 30, 160)]
    [InlineData(HistoryColumn.Date, -25, 135)]
    [InlineData(HistoryColumn.Sha, -25, 95)]
    public void Columns_ResizeTowardsTheMessage(HistoryColumn column, double delta, double expected)
    {
        HistoryColumnLayout columns = new() { Viewport = 1000 };

        columns.Resize(column, delta);

        Assert.Equal(expected, columns.WidthOf(column));
    }

    [Fact]
    public void Columns_StopAtTheirMinimum()
    {
        HistoryColumnLayout columns = new() { Viewport = 1000 };

        columns.Resize(HistoryColumn.Author, 500);
        Assert.Equal(HistoryColumnLayout.MinimumWidth(HistoryColumn.Author), columns.AuthorWidth);

        columns.Resize(HistoryColumn.Sha, 500);
        Assert.Equal(HistoryColumnLayout.MinimumWidth(HistoryColumn.Sha), columns.ShaWidth);

        // The badge column may go all the way: a history with nothing decorated asks for no column.
        columns.Resize(HistoryColumn.Refs, -500);
        Assert.Equal(0, columns.RefsWidth);
    }

    [Fact]
    public void Columns_NeverTakeTheMessageBelowItsMinimum()
    {
        // Graph, refs, author, date, sha and five gaps leave the message exactly its minimum plus 40.
        HistoryColumnLayout columns = new() { GraphWidth = 60 };
        columns.SeedRefsWidth(100);
        columns.Viewport = 60 + 100 + 190 + 110 + 70 + (HistoryColumnLayout.ColumnSpacing * 5)
            + HistoryColumnLayout.MinimumMessageWidth + 40;

        Assert.Equal(40, columns.Slack);

        columns.Resize(HistoryColumn.Author, -300);

        Assert.Equal(230, columns.AuthorWidth);
        Assert.Equal(0, columns.Slack);
        Assert.Equal(HistoryColumnLayout.MinimumMessageWidth, columns.MessageWidth);

        // And nothing else can grow either, while shrinking still works.
        columns.Resize(HistoryColumn.Date, -100);
        Assert.Equal(110, columns.DateWidth);

        columns.Resize(HistoryColumn.Date, 30);
        Assert.Equal(80, columns.DateWidth);
    }

    [Fact]
    public void Header_LinesUpWithEveryRow()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, Panel workspace, _) =
                await ShowHistoryPageAsync(services);

            Grid header = view.FindControl<Grid>("HeaderRow")
                ?? throw new InvalidOperationException("The history page has no column header.");

            // The header is drawn at the list's own viewport, which is what the rows are given too.
            Assert.True(model.Columns.Viewport > 0, "the list never reported its viewport");
            Assert.Equal(model.Columns.Viewport, header.Bounds.Width, 1);

            AssertColumnsLineUp(header, workspace);

            // And after a drag: the author column grows to the left, the message gives up the room.
            double message = model.Columns.MessageWidth;
            model.Columns.Resize(HistoryColumn.Author, -40);
            window.UpdateLayout();

            Assert.Equal(230, model.Columns.AuthorWidth);
            Assert.Equal(message - 40, model.Columns.MessageWidth, 1);

            AssertColumnsLineUp(header, workspace);

            window.Close();
        });
    }

    [Fact]
    public void Header_LinesUpWithTheRowsWhenAScrollbarTakesTheirWidth()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, Panel workspace, _) =
                await ShowHistoryPageAsync(services, extraCommits: 40);

            Grid header = view.FindControl<Grid>("HeaderRow")
                ?? throw new InvalidOperationException("The history page has no column header.");
            ListBox list = view.FindControl<ListBox>("CommitList")
                ?? throw new InvalidOperationException("The history page has no commit list.");

            // Fluent's scrollbar hides itself over the content, so by default it costs the rows
            // nothing. Pinned, it takes its width out of the viewport — which is the case the
            // header exists to survive, and the reason it follows the viewport rather than the page.
            ScrollViewer.SetAllowAutoHide(list, false);

            // Twice: the first pass is where the viewport shrinks and the header is told, the
            // second is where the header is laid out at what it was told.
            window.UpdateLayout();
            window.UpdateLayout();

            Assert.True(
                model.Columns.Viewport < view.Bounds.Width,
                $"the scrollbar took nothing: viewport {model.Columns.Viewport}, page {view.Bounds.Width}");

            Assert.Equal(model.Columns.Viewport, header.Bounds.Width, 1);
            AssertColumnsLineUp(header, workspace);

            window.Close();
        });
    }

    // ---------------------------------------------------------------- the graph column

    [Fact]
    public void GraphColumn_FollowsTheLanesUntilTheReaderResizesIt()
    {
        HistoryColumnLayout columns = new() { Viewport = 1200 };

        columns.SeedGraphWidth(60);
        Assert.Equal(60, columns.GraphWidth);
        Assert.False(columns.IsGraphWidthOwnedByReader);

        // A left-hand column: dragging its right edge to the right widens it.
        double message = columns.MessageWidth;
        columns.Resize(HistoryColumn.Graph, 30);

        Assert.Equal(90, columns.GraphWidth);
        Assert.Equal(message - 30, columns.MessageWidth, 1);
        Assert.True(columns.IsGraphWidthOwnedByReader);

        // More lanes loaded afterwards do not take the column back.
        columns.SeedGraphWidth(140);
        Assert.Equal(90, columns.GraphWidth);
        Assert.Equal(90, columns.WidthOf(HistoryColumn.Graph));
    }

    [Fact]
    public void GraphColumn_KeepsRoomForOneLaneAndGrowsOnlyIntoTheMessagesSpareRoom()
    {
        HistoryColumnLayout columns = new() { Viewport = 1000 };
        columns.SeedGraphWidth(60);

        columns.Resize(HistoryColumn.Graph, -500);
        Assert.Equal(HistoryColumnLayout.MinimumWidth(HistoryColumn.Graph), columns.GraphWidth);

        columns.Resize(HistoryColumn.Graph, 5000);
        Assert.Equal(HistoryColumnLayout.MinimumMessageWidth, columns.MessageWidth, 1);
    }

    [Fact]
    public void GraphColumn_HasATitledHeaderAndAGrip_AndTheRowsFollowItsWidth()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, Panel workspace, _) =
                await ShowHistoryPageAsync(services);

            Grid header = view.FindControl<Grid>("HeaderRow")
                ?? throw new InvalidOperationException("The history page has no column header.");
            Assert.NotNull(view.FindControl<global::Avalonia.Controls.Primitives.Thumb>("GraphGrip"));
            Assert.Contains(
                header.Children[0].GetVisualDescendants().OfType<TextBlock>(),
                text => text.Text == "Graph");

            double measured = model.GraphColumnWidth;
            model.Columns.Resize(HistoryColumn.Graph, -(measured - HistoryColumnLayout.MinimumWidth(HistoryColumn.Graph)));
            window.UpdateLayout();

            AssertColumnsLineUp(header, workspace);

            // Narrower than its lanes, every graph cell is clipped at the column's edge.
            foreach (Grid row in RowGrids(workspace))
            {
                Control cell = row.Children[0];
                Assert.Equal(HistoryColumnLayout.MinimumWidth(HistoryColumn.Graph), cell.Bounds.Width, 1);
                Assert.True(cell.ClipToBounds);
            }

            window.Close();
        });
    }

    [Fact]
    public void ColumnTitles_EachStartTheSameGapAfterTheSeparatorBeforeThem()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, _, HistoryPageView view, Panel workspace, _) = await ShowHistoryPageAsync(services);

            Grid header = view.FindControl<Grid>("HeaderRow")
                ?? throw new InvalidOperationException("The history page has no column header.");

            List<(string Text, double Left)> titles =
            [
                .. header.GetVisualDescendants()
                    .OfType<TextBlock>()
                    .Where(text => text.Classes.Contains("columnheader"))
                    .Select(text => (text.Text ?? string.Empty, text.TranslatePoint(default, header)!.Value.X))
                    .OrderBy(title => title.Item2),
            ];

            // Where each grip draws its rule: down its middle.
            List<double> rules =
            [
                .. header.GetVisualDescendants()
                    .OfType<global::Avalonia.Controls.Primitives.Thumb>()
                    .Select(grip => grip.TranslatePoint(new Point(grip.Bounds.Width / 2, 0), header)!.Value.X),
            ];

            Assert.Equal(["Graph", "Refs", "Message", "Author", "Date", "Commit"], titles.Select(title => title.Text));
            Assert.Equal(5, rules.Count);

            // The first title is not against the page's edge: it starts where the lanes do.
            Assert.True(
                titles[0].Left >= HistoryPageViewModel.LanePadding - 0.5,
                $"\"Graph\" starts at {titles[0].Left}");

            // Every other title starts a gap after the rule on its left, and the same gap for all of
            // them — "Author", "Date" and "Commit" used to sit against theirs.
            List<double> gaps = [];

            foreach ((string text, double left) in titles.Skip(1))
            {
                double rule = rules.Where(x => x < left).DefaultIfEmpty(double.NaN).Max();
                Assert.False(double.IsNaN(rule), $"no separator before \"{text}\"");

                double gap = left - rule;
                Assert.True(gap >= 8, $"\"{text}\" starts {gap} after its separator");
                gaps.Add(gap);
            }

            Assert.True(gaps.Max() - gaps.Min() <= 1, $"the gaps differ: {string.Join(", ", gaps)}");

            // Moving the grips moved nothing else: the header still lines up with the rows.
            AssertColumnsLineUp(header, workspace);

            window.Close();
        });
    }

    /// <summary>
    /// Asserts every row's cells sit at the same x as the header cell above them.
    /// </summary>
    private static void AssertColumnsLineUp(Grid header, Panel workspace)
    {
        List<double> headerEdges = ColumnEdges(header);

        foreach (Grid row in RowGrids(workspace))
        {
            List<double> rowEdges = ColumnEdges(row);

            Assert.Equal(headerEdges.Count, rowEdges.Count);

            for (int column = 0; column < headerEdges.Count; column++)
            {
                Assert.True(
                    Math.Abs(headerEdges[column] - rowEdges[column]) <= 1,
                    $"column {column} ends at {headerEdges[column]} in the header and {rowEdges[column]} in a row");
            }
        }
    }

    /// <summary>
    /// Where each of a grid's columns ends, in column order. A column can hold more than one cell — a
    /// row's subject shares its column with the squash base's flag, which starts at the column's left —
    /// so the column ends where the furthest of them does.
    /// </summary>
    private static List<double> ColumnEdges(Grid grid)
        => [.. grid.Children
            .GroupBy(Grid.GetColumn)
            .OrderBy(column => column.Key)
            .Select(column => column.Max(cell => cell.Bounds.Right))];

    // ---------------------------------------------------------------- the badge column

    [Fact]
    public void RefColumn_IsEmptyWhenNothingIsDecorated()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);

            string root = Path.Combine(services.ConfigurationRoot, "workspace");
            Directory.CreateDirectory(root);

            RepositoryHandle repository = await services.Get<IRepositoryService>()
                .InitAsync(Path.Combine(root, "bare-history"), "main");

            await CommitAsync(repository, "README.md", "# one\n", "Add the readme");

            // Only the checked-out branch decorates anything, and it is on the newest commit; the
            // older one carries nothing, which is the case the column must not pay for.
            await CommitAsync(repository, "README.md", "# two\n", "Extend the readme");

            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            await page.ReloadAsync();
            Assert.True(page.RefColumnWidth > 0, "the checked-out branch's badge asks for a column");

            // A history read with no references at all asks for nothing.
            Assert.Equal(0, RefBadgeMetrics.Measure([]));
            Assert.Equal(0, RefBadgeMetrics.Measure(null));
        });
    }

    [Fact]
    public void RefColumn_GrowsWithTheLongestBadgeAndStopsAtItsMaximum()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            double before = page.RefColumnWidth;
            Assert.True(before > 0);

            await GitAsync(repository, "branch", "a-considerably-longer-branch-name-than-main", "main");
            await services.Get<IRepositoryContext>().RefreshAsync();
            await page.ReloadAsync();

            Assert.True(
                page.RefColumnWidth > before,
                "the column kept its width when a longer branch name appeared");

            // And one absurd name does not take the subject's room.
            await GitAsync(repository, "branch", new string('x', 200), "main");
            await services.Get<IRepositoryContext>().RefreshAsync();
            await page.ReloadAsync();

            Assert.Equal(HistoryPageViewModel.MaximumRefColumnWidth, page.RefColumnWidth);
        });
    }

    [Fact]
    public void RefColumn_PutsEveryRowsSubjectAtTheSameX()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, Panel workspace, _) =
                await ShowHistoryPageAsync(services);

            Assert.True(model.RefColumnWidth > 0);
            Assert.Contains(model.Rows, row => row.HasRefs);
            Assert.Contains(model.Rows, row => !row.HasRefs);

            List<ItemsControl> strips = [.. workspace.GetVisualDescendants()
                .OfType<ItemsControl>()
                .Where(control => control.Name == "RefStrip")];

            Assert.NotEmpty(strips);

            // Every row's strip is the page's one width, decorated or not — which is what keeps the
            // columns after it on the same horizontal position. Within a pixel: layout rounding
            // snaps a measured width to the device grid, and the measurement is in points.
            foreach (ItemsControl strip in strips)
            {
                Assert.True(
                    Math.Abs(strip.Bounds.Width - model.RefColumnWidth) <= 1,
                    $"a row's badge strip was {strip.Bounds.Width} wide, not the column's {model.RefColumnWidth}");
            }

            List<double> subjectLefts = [.. strips
                .Select(strip => strip.GetVisualParent() as Grid)
                .OfType<Grid>()
                .Select(row => row.Children.OfType<Panel>().Single(cell => cell.Name == "SubjectCell"))
                .Select(subject => subject.Bounds.X)];

            Assert.NotEmpty(subjectLefts);
            Assert.All(subjectLefts, left => Assert.Equal(subjectLefts[0], left, 3));

            window.Close();
        });
    }

    // ---------------------------------------------------------------- the badges say the whole name

    [Fact]
    public void Badge_MeasuresItsWholeLabelHoweverLongItIs()
    {
        // A badge used to stop measuring at 180 points, which is the measurement side of the
        // ellipsis the template used to draw. Two names that differ only past that point must now
        // measure differently, or the column they seed cannot grow to hold them.
        string shorter = new('x', 200);
        string longer = new('x', 400);

        double shorterBadge = RefBadgeMetrics.MeasureBadge(shorter);
        double longerBadge = RefBadgeMetrics.MeasureBadge(longer);

        Assert.True(
            longerBadge > shorterBadge,
            $"a 400-character name measured {longerBadge}, no more than a 200-character one at {shorterBadge}");

        // And the chrome is still counted around the label, whatever the label is.
        double chrome = (RefBadgeMetrics.HorizontalPadding * 2) + RefBadgeMetrics.IconSize + RefBadgeMetrics.IconSpacing;

        Assert.Equal(chrome, RefBadgeMetrics.MeasureBadge(string.Empty));
        Assert.Equal(chrome, RefBadgeMetrics.MeasureBadge(null));
    }

    [Fact]
    public void Badge_DrawsItsNameWithoutTrimmingIt()
    {
        _fixture.Run(() =>
        {
            RefBadge badge = new() { Kind = GitRefKind.LocalBranch, Text = new string('x', 300) };

            Window window = new() { Content = badge, Width = 1100, Height = 120 };
            window.Show();
            window.UpdateLayout();

            TextBlock label = badge.GetVisualDescendants()
                .OfType<TextBlock>()
                .Single(text => text.Text == badge.Text);

            // No ellipsis, and nothing bounding the label: how much of a name fits is the reader's
            // decision, taken with the Refs column's grip.
            Assert.Equal(TextTrimming.None, label.TextTrimming);
            Assert.True(double.IsPositiveInfinity(label.MaxWidth), $"the label was bounded at {label.MaxWidth}");

            // The full name is still reachable where the strip clips it.
            Assert.Equal(badge.Text, ToolTip.GetTip(badge.GetVisualDescendants().OfType<Border>().First()));

            window.Close();
        });
    }

    [Fact]
    public void RefColumn_StillSeedsItselfAndStillStopsAtItsMaximum()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            RepositoryHandle repository = await BuildHistoryAsync(services);
            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel page = services.Get<HistoryPageViewModel>();
            await page.ReloadAsync();

            // The measurement is offered to the layout, and the layout takes it while the reader
            // has not claimed the column.
            Assert.True(page.RefColumnWidth > 0);
            Assert.False(page.Columns.IsRefsWidthOwnedByReader);
            Assert.Equal(page.RefColumnWidth, page.Columns.RefsWidth);

            // An untrimmed badge measures its whole name, but the column it seeds is still capped:
            // one absurd branch name does not take the subject's room on first paint.
            await GitAsync(repository, "branch", new string('x', 200), "main");
            await services.Get<IRepositoryContext>().RefreshAsync();
            await page.ReloadAsync();

            Assert.Equal(HistoryPageViewModel.MaximumRefColumnWidth, page.RefColumnWidth);
        });
    }

    [Fact]
    public void BadgeMetrics_AgreeWithWhatTheTemplateDraws()
    {
        _fixture.Run(() =>
        {
            RefBadge badge = new() { Kind = GitRefKind.LocalBranch, Text = "main" };

            Window window = new() { Content = badge, Width = 400, Height = 120 };
            window.Show();
            window.UpdateLayout();

            // The metrics are constants rather than bindings, because a per-badge binding to a
            // theme resource would measure thousands of rows through the resource system. This is
            // what keeps them honest: every one of them is read back off a realised badge.
            Border pill = badge.GetVisualDescendants().OfType<Border>().First();
            StackPanel content = pill.GetVisualDescendants().OfType<StackPanel>().First();
            TextBlock label = content.GetVisualDescendants().OfType<TextBlock>().First();

            Assert.Equal(RefBadgeMetrics.FontSize, label.FontSize);
            Assert.Equal(RefBadgeMetrics.IconSpacing, content.Spacing);
            Assert.Equal(RefBadgeMetrics.HorizontalPadding, pill.Padding.Left + pill.BorderThickness.Left);
            Assert.Equal(RefBadgeMetrics.HorizontalPadding, pill.Padding.Right + pill.BorderThickness.Right);

            Assert.All(
                content.GetVisualDescendants().OfType<Icon>(),
                icon => Assert.Equal(RefBadgeMetrics.IconSize, icon.Size));

            window.Close();
        });
    }

    [Fact]
    public void Badge_IsRoomierAndStillFitsAHistoryRow()
    {
        _fixture.Run(() =>
        {
            RefBadge badge = new() { Kind = GitRefKind.LocalBranch, Text = "main" };

            Window window = new() { Content = badge, Width = 400, Height = 200 };
            window.Show();
            window.UpdateLayout();

            Border pill = badge.GetVisualDescendants().OfType<Border>().First();
            StackPanel content = pill.GetVisualDescendants().OfType<StackPanel>().First();

            // Room on every side, not only beside the text.
            Assert.True(pill.Padding.Top > 0 && pill.Padding.Bottom > 0, "the badge has no vertical padding");

            Assert.True(
                pill.Bounds.Width > content.Bounds.Width,
                "the badge is no wider than the content it wraps");

            // And it still sits inside a history row at its default height.
            Assert.True(
                badge.Bounds.Height <= AppSettings.Defaults.GraphRowHeight,
                $"a badge is {badge.Bounds.Height} tall, more than a {AppSettings.Defaults.GraphRowHeight} px row");

            window.Close();
        });
    }

    [Fact]
    public void RefColumn_WidensForTheBiggerBadge()
    {
        // The same reference measured with the template's own numbers: a badge is the chrome the
        // template draws plus its label, and both grew.
        double chrome = (RefBadgeMetrics.HorizontalPadding * 2) + RefBadgeMetrics.IconSize + RefBadgeMetrics.IconSpacing;

        Assert.Equal(38, chrome);
        Assert.True(RefBadgeMetrics.MeasureBadge("main") > chrome);

        // Two badges on a row are stacked one under the other, so the strip is as wide as the wider
        // of them (FEATURE-D7D5); the checked-out one counts its check.
        RefBadgeItem[] two = [new(GitRefKind.LocalBranch, "main", true), new(GitRefKind.Tag, "v1.0.0", false)];

        Assert.Equal(
            Math.Max(RefBadgeMetrics.MeasureBadge("main", isCurrent: true), RefBadgeMetrics.MeasureBadge("v1.0.0")),
            RefBadgeMetrics.Measure(two));
    }

    [Fact]
    public void TheCheckedOutBranchsBadge_LeadsWithACheck_AndIsMeasuredWithIt()
    {
        _fixture.Run(() =>
        {
            RefBadge current = new() { Kind = GitRefKind.LocalBranch, Text = "main", IsCurrent = true };
            RefBadge other = new() { Kind = GitRefKind.LocalBranch, Text = "main" };
            RefBadge tag = new() { Kind = GitRefKind.Tag, Text = "main" };

            Window window = new()
            {
                Content = new StackPanel { Children = { current, other, tag } },
                Width = 400,
                Height = 200,
            };
            window.Show();
            window.UpdateLayout();

            static Icon Named(RefBadge badge, string name)
                => badge.GetVisualDescendants().OfType<Icon>().Single(icon => icon.Name == name);

            // First in the pill, before the branch's own icon, and only on the checked-out branch.
            Icon check = Named(current, "CurrentIcon");
            Assert.Equal(PhosphorIcon.Check, check.Kind);
            Assert.True(check.IsVisible);
            Assert.True(
                check.TranslatePoint(new Point(0, 0), current)!.Value.X < Named(current, "KindIcon").TranslatePoint(new Point(0, 0), current)!.Value.X,
                "the check is not left of the branch icon");

            Assert.False(Named(other, "CurrentIcon").IsVisible);
            Assert.False(Named(tag, "CurrentIcon").IsVisible);

            // The column is measured with it: one more icon and one more gap, as drawn.
            double drawn = current.Bounds.Width - other.Bounds.Width;

            Assert.Equal(RefBadgeMetrics.IconSize + RefBadgeMetrics.IconSpacing, drawn, 3);
            Assert.Equal(drawn, RefBadgeMetrics.MeasureBadge("main", isCurrent: true) - RefBadgeMetrics.MeasureBadge("main"), 3);

            window.Close();
        });
    }

    [Fact]
    public void Badge_HasItsSlightlyBiggerPadding()
    {
        _fixture.Run(() =>
        {
            RefBadge badge = new() { Kind = GitRefKind.Tag, Text = "v1.0.0" };

            Window window = new() { Content = badge, Width = 400, Height = 120 };
            window.Show();
            window.UpdateLayout();

            Border pill = badge.GetVisualDescendants().OfType<Border>().First();

            Assert.Equal(new Thickness(9, 3), pill.Padding);

            window.Close();
        });
    }

    // ---------------------------------------------------------------- the badges are not dragged

    [Fact]
    public void CommitList_TakesNoDrops()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, _, HistoryPageView view, Panel workspace, _) = await ShowHistoryPageAsync(services);

            ListBox list = view.FindControl<ListBox>("CommitList")
                ?? throw new InvalidOperationException("The history page has no commit list.");

            // Merging one branch into another by dropping it is the branches page's gesture; here
            // the badges say which references point at a commit and nothing more.
            Assert.False(DragDrop.GetAllowDrop(list));

            List<ItemsControl> strips = [.. workspace.GetVisualDescendants()
                .OfType<ItemsControl>()
                .Where(control => control.Name == "RefStrip")];

            Assert.NotEmpty(strips);
            Assert.All(strips, strip => Assert.Null(ToolTip.GetTip(strip)));

            window.Close();
        });
    }

    // ---------------------------------------------------------------- the diffs on the page

    /// <summary>
    /// Builds the page against a real repository, shows it, and hands the test the pieces the diff
    /// view's behaviour is read from.
    /// </summary>
    private static async Task<(Window Window, HistoryPageViewModel Model, HistoryPageView View, Panel Workspace, Border DiffPage)>
        ShowHistoryPageAsync(TestServices services, int extraCommits = 0)
    {
        RepositoryHandle repository = await BuildHistoryAsync(services, extraCommits);
        await services.Get<IRepositoryContext>().OpenAsync(repository);

        HistoryPageViewModel model = services.Get<HistoryPageViewModel>();
        await model.ReloadAsync();

        HistoryPageView view = services.Get<HistoryPageView>();
        view.DataContext = model;

        Window window = new() { Content = view, Width = 1200, Height = 900 };
        window.Show();
        window.UpdateLayout();

        Panel workspace = view.FindControl<Panel>("Workspace")
            ?? throw new InvalidOperationException("The history page has no workspace.");
        Border diffPage = view.FindControl<Border>("DiffPage")
            ?? throw new InvalidOperationException("The history page has no diff view.");

        return (window, model, view, workspace, diffPage);
    }

    /// <summary>
    /// What the diff view says it is showing.
    /// </summary>
    /// <summary>
    /// Shows the search bar, as its toggle does, and lets the layout show it.
    /// </summary>
    private static void OpenTheSearchBar(Window window, HistoryPageViewModel model)
    {
        model.IsSearchBarOpen = true;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    private static string SubjectOf(HistoryPageView view)
        => view.FindControl<TextBlock>("DiffSubject")?.Text ?? string.Empty;

    /// <summary>
    /// A point on a line of the history, so far from its left edge: in the message column, clear of
    /// the graph and the badges.
    /// </summary>
    private static Point OnLine(HistoryPageView view, CommitRowViewModel row, Window window, double x = 360)
    {
        ListBox list = view.FindControl<ListBox>("CommitList")!;
        Control item = list.ContainerFromItem(row)
            ?? throw new InvalidOperationException($"The line of {row} is not realised.");

        return item.TranslatePoint(new Point(x, item.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("The line is not in the window.");
    }

    /// <summary>
    /// A press and a release with the left button, and whatever they posted run.
    /// </summary>
    private static void Click(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    // ---------------------------------------------------------------- the details panel

    [Fact]
    public void ALine_IsTheDetailsPanelsToggle()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            Border panel = view.FindControl<Border>("DetailsPanel")!;
            CommitRowViewModel row = model.Rows.First(candidate => candidate.Subject == "Extend the application file");
            CommitRowViewModel other = model.Rows.First(candidate => candidate.Subject == "Add the readme");

            Assert.False(panel.IsVisible);

            // Nothing selected: the click selects the line and the panel opens on its files.
            Click(window, OnLine(view, row, window));
            await WaitUntilAsync(() => model.Files.FileCount > 0);
            window.UpdateLayout();

            Assert.Same(row, model.SelectedRow);
            Assert.True(panel.IsVisible);
            Assert.Equal(row.Subject, view.FindControl<TextBlock>("DetailsSubject")!.Text);
            Assert.Equal("src/app.txt", Assert.Single(ViewModels.Panels.ChangedFilesPanelViewModel.Flatten(model.Files.Nodes), node => !node.IsDirectory).Path);

            // The same line again — further along it, so it is a second click and not a double-click:
            // it lets go, and the panel goes.
            Click(window, OnLine(view, row, window, 480));

            Assert.Null(model.SelectedRow);
            Assert.False(model.IsDetailsPanelOpen);
            Assert.False(panel.IsVisible);

            // And comes back with the next click.
            Click(window, OnLine(view, row, window));

            Assert.Same(row, model.SelectedRow);
            Assert.True(panel.IsVisible);

            // Another line takes the selection, and the panel follows it rather than closing.
            Click(window, OnLine(view, other, window, 480));
            await WaitUntilAsync(() => model.Files.Nodes.Count == 1 && model.Files.Nodes[0].Path == "README.md");
            window.UpdateLayout();

            Assert.Same(other, model.SelectedRow);
            Assert.True(panel.IsVisible);
            Assert.Equal(other.Subject, view.FindControl<TextBlock>("DetailsSubject")!.Text);

            window.Close();
        });
    }

    [Fact]
    public void ADoubleClick_NeverLeavesThePanelClosed()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.First(candidate => candidate.Commit is not null);

            // On a line nobody had selected.
            Point first = OnLine(view, row, window);
            Click(window, first);
            Click(window, first);

            Assert.Same(row, model.SelectedRow);
            Assert.True(model.IsDetailsPanelOpen);

            // On the line that is selected: the first press lets go of it, the second takes it back.
            Point second = OnLine(view, row, window, 480);
            Click(window, second);
            Click(window, second);

            Assert.Same(row, model.SelectedRow);
            Assert.True(model.IsDetailsPanelOpen);

            // And a double-click opens nothing else: the diffs are the panel's files' to open.
            Assert.False(diffPage.IsVisible);

            window.Close();
        });
    }

    [Fact]
    public void ARightClickOnTheSelectedLine_LeavesItSelected()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.First(candidate => candidate.Commit is not null);
            model.SelectedRow = row;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Point point = OnLine(view, row, window);
            window.MouseDown(point, MouseButton.Right);
            window.MouseUp(point, MouseButton.Right);
            Dispatcher.UIThread.RunJobs();

            // The line's menu is what a right-click is for.
            Assert.Same(row, model.SelectedRow);
            Assert.True(model.IsDetailsPanelOpen);

            window.Close();
        });
    }

    [Fact]
    public void ThePanelsCloseButton_LetsGoOfTheLine()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            model.SelectedRow = model.Rows.First(candidate => candidate.Commit is not null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Button close = view.FindControl<Button>("CloseDetailsPanel")!;
            Assert.True(close.IsEffectivelyVisible);
            Assert.Equal("Close the details panel", global::Avalonia.Automation.AutomationProperties.GetName(close));

            Click(window, close.TranslatePoint(new Point(close.Bounds.Width / 2, close.Bounds.Height / 2), window)!.Value);

            Assert.Null(model.SelectedRow);
            Assert.False(view.FindControl<Border>("DetailsPanel")!.IsVisible);

            window.Close();
        });
    }

    [Fact]
    public void ThePanel_TakesItsWidthFromTheMessageColumnAlone()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            // Wide enough for the message column to stay above its minimum with the panel open.
            window.Width = 1600;
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            HistoryColumnLayout columns = model.Columns;
            CommitRowViewModel row = model.Rows.First(candidate => candidate.Commit is not null);

            (double Graph, double Refs, double Author, double Date, double Sha) fixedBefore =
                (columns.GraphWidth, columns.RefsWidth, columns.AuthorWidth, columns.DateWidth, columns.ShaWidth);
            double viewportBefore = columns.Viewport;
            double messageBefore = columns.MessageWidth;
            double subjectBefore = SubjectCell(view, row).Bounds.Width;

            model.SelectedRow = row;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            double panel = view.FindControl<Border>("DetailsPanel")!.Bounds.Width;

            Assert.Equal(HistoryPageViewModel.DefaultDetailsPanelWidth, panel, 3);
            Assert.Equal(viewportBefore - panel, columns.Viewport, 1);

            // Graph, Refs, Author, Date and Commit are as they were; the message gave the width up.
            Assert.Equal(fixedBefore, (columns.GraphWidth, columns.RefsWidth, columns.AuthorWidth, columns.DateWidth, columns.ShaWidth));
            Assert.Equal(messageBefore - panel, columns.MessageWidth, 1);
            Assert.Equal(subjectBefore - panel, SubjectCell(view, row).Bounds.Width, 1);

            // And takes it back when the panel closes.
            model.SelectedRow = null;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(messageBefore, columns.MessageWidth, 1);

            window.Close();
        });
    }

    /// <summary>
    /// The message column's cell on a line: its subject.
    /// </summary>
    private static TextBlock SubjectCell(HistoryPageView view, CommitRowViewModel row)
    {
        ListBox list = view.FindControl<ListBox>("CommitList")!;
        Control item = list.ContainerFromItem(row)!;

        return item.GetVisualDescendants()
            .OfType<Panel>()
            .Single(cell => cell.Name == "SubjectCell")
            .Children.OfType<TextBlock>()
            .Single();
    }

    [Fact]
    public void ThePanelsGrip_ResizesItWithinItsBounds()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            model.SelectedRow = model.Rows.First(candidate => candidate.Commit is not null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Border panel = view.FindControl<Border>("DetailsPanel")!;
            Control grip = view.FindControl<Control>("DetailsGrip")!;
            Point start = grip.TranslatePoint(new Point(grip.Bounds.Width / 2, grip.Bounds.Height / 2), window)!.Value;

            // The edge dragged to the left makes the panel wider.
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(new Point(start.X - 60, start.Y), RawInputModifiers.LeftMouseButton);
            window.MouseUp(new Point(start.X - 60, start.Y), MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(HistoryPageViewModel.DefaultDetailsPanelWidth + 60, model.DetailsPanelWidth, 3);
            Assert.Equal(model.DetailsPanelWidth, panel.Bounds.Width, 3);

            // Never narrower or wider than its bounds.
            model.ResizeDetailsPanel(10_000);
            Assert.Equal(HistoryPageViewModel.MinimumDetailsPanelWidth, model.DetailsPanelWidth);

            model.ResizeDetailsPanel(-10_000);
            Assert.Equal(HistoryPageViewModel.MaximumDetailsPanelWidth, model.DetailsPanelWidth);

            window.Close();
        });
    }

    [Fact]
    public void ThePanel_StaysOnItsLineThroughAnInPlaceRefresh()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, _, _) = await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.First(candidate => candidate.Subject == "Extend the application file");
            model.SelectedRow = row;
            await WaitUntilAsync(() => model.Files.FileCount > 0);

            List<bool> panelStates = [];
            model.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(HistoryPageViewModel.IsDetailsPanelOpen))
                {
                    panelStates.Add(model.IsDetailsPanelOpen);
                }
            };

            int emptied = 0;
            model.Files.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ViewModels.Panels.ChangedFilesPanelViewModel.FileCount) && model.Files.FileCount == 0)
                {
                    emptied++;
                }
            };

            // What the automatic refresh does when something moved.
            await model.RefreshInPlaceAsync(referencesMoved: true);
            await WaitUntilAsync(() => ReferenceEquals(model.DetailsRow, model.SelectedRow) && model.Files.FileCount > 0);

            Assert.Equal(row.Sha, model.SelectedRow?.Sha);
            Assert.NotSame(row, model.SelectedRow);
            Assert.True(model.IsDetailsPanelOpen);

            // Never closed, never emptied, while the rows were replaced under it.
            Assert.DoesNotContain(false, panelStates);
            Assert.Equal(0, emptied);

            window.Close();
        });
    }

    [Fact]
    public void ThePanel_GoesWhenItsLineDoes()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            RepositoryHandle repository = services.Get<IRepositoryContext>().Repository!;
            await File.WriteAllTextAsync(Path.Combine(repository.WorkTreePath, "src", "app.txt"), "one\ntwo\nfor a moment\n");
            await model.ReloadAsync();

            CommitRowViewModel uncommitted = Assert.Single(model.Rows, row => row.IsUncommitted);
            model.SelectedRow = uncommitted;
            await WaitUntilAsync(() => model.WorkingTree.HasUnstaged);
            Assert.True(model.IsDetailsPanelOpen);

            // The work the line stood for is thrown away, and the refresh that sees it takes the
            // line away.
            await GitAsync(repository, "checkout", "--", "src/app.txt");
            await model.RefreshInPlaceAsync(referencesMoved: false);
            await WaitUntilAsync(() => !model.IsDetailsPanelOpen);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.DoesNotContain(model.Rows, row => row.IsUncommitted);
            Assert.Null(model.SelectedRow);
            Assert.False(model.IsDetailsPanelOpen);
            Assert.False(view.FindControl<Border>("DetailsPanel")!.IsVisible);

            window.Close();
        });
    }

    [Fact]
    public void DiffView_OpenedFromThePanel_LeavesTheFocusInIt()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            model.SelectedRow = model.Rows.First(candidate => candidate.Subject == "Merge the topic branch");
            await WaitUntilAsync(() => model.Files.FileCount > 0);
            model.Files.ViewMode = ViewModels.Panels.ChangedFilesViewMode.List;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Border panel = view.FindControl<Border>("DetailsPanel")!;
            ListBox files = panel.GetVisualDescendants().OfType<ListBox>().First(list => list.IsVisible);
            Control line = files.ContainerFromIndex(0)!;

            // A click on the file: its line takes the focus and the selection.
            Click(window, line.TranslatePoint(new Point(line.Bounds.Width / 2, line.Bounds.Height / 2), window)!.Value);
            Dispatcher.UIThread.RunJobs();

            Assert.True(diffPage.IsVisible);
            Assert.True(panel.IsKeyboardFocusWithin, "opening the diff took the focus out of the panel");
            Assert.False(diffPage.IsFocused);

            // Escape still reaches the page from there.
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();

            Assert.False(model.IsDiffViewOpen);
            Assert.True(model.IsDetailsPanelOpen);

            window.Close();
        });
    }

    [Fact]
    public void DiffView_StaysClosedWhenARowIsMerelySelected()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, Panel workspace, Border diffPage) =
                await ShowHistoryPageAsync(services);

            Assert.Null(model.SelectedRow);
            Assert.False(model.IsDiffViewOpen);
            Assert.False(diffPage.IsVisible);

            // Nothing is taken from the graph: the list is the page's body.
            ListBox list = workspace.GetVisualDescendants().OfType<ListBox>().First();
            Assert.Equal(workspace.Bounds.Height, list.Bounds.Height);

            // Selecting a line opens the details panel. The diffs are asked for, not implied.
            model.SelectedRow = model.Rows[0];
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(model.IsDiffViewOpen);
            Assert.False(diffPage.IsVisible);
            Assert.True(model.IsDetailsPanelOpen);
            Assert.Same(model.Rows[0], model.SelectedRow);

            // Asking shows them, and the graph underneath keeps the height — and therefore the
            // scroll position — it had.
            model.RowCommands.ShowChanges.Execute(model.Rows[0]);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(model.IsDiffViewOpen);
            Assert.True(diffPage.IsVisible);
            Assert.Equal(workspace.Bounds.Height, list.Bounds.Height);

            window.Close();
        });
    }

    [Fact]
    public void DiffView_OpensFromAFileOfThePanel()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.First(candidate => candidate.Subject == "Extend the application file");
            model.SelectedRow = row;
            await WaitUntilAsync(() => model.Files.FileCount > 0);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            // The panel lists the files; nothing is open until one of them is picked.
            Assert.False(diffPage.IsVisible);
            Assert.Null(model.Files.SelectedNode);

            Assert.True(model.Files.SelectPath("src/app.txt"));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(model.IsDiffViewOpen);
            Assert.True(diffPage.IsVisible);
            Assert.Equal(row.Subject, SubjectOf(view));
            await WaitUntilAsync(() => model.Diff.Title == "src/app.txt");

            // Back lets go of the file, so picking it again opens it again.
            model.CloseDiffViewCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();

            Assert.Null(model.Files.SelectedNode);
            Assert.True(model.IsDetailsPanelOpen);
            Assert.Same(row, model.SelectedRow);

            Assert.True(model.Files.SelectPath("src/app.txt"));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(diffPage.IsVisible);

            window.Close();
        });
    }

    [Fact]
    public void DiffView_ShowsWhatTheSelectedCommitChanged()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.First(candidate => candidate.Commit is not null);
            model.RowCommands.ShowChanges.Execute(row);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(row.Subject, SubjectOf(view));

            // The diff over the graph, and the changed files beside it, in the details panel.
            Border panel = view.FindControl<Border>("DetailsPanel")!;
            Assert.True(panel.IsVisible);
            Assert.Single(panel.GetVisualDescendants().OfType<Views.Panels.ChangedFilesPanelView>());
            Assert.Empty(diffPage.GetVisualDescendants().OfType<Views.Panels.ChangedFilesPanelView>());
            Assert.Single(diffPage.GetVisualDescendants().OfType<Views.Panels.DiffViewerView>());

            // Asking for another row's changes leaves the view open and moves it onto that commit.
            CommitRowViewModel other = model.Rows.Last(candidate => candidate.Commit is not null);
            model.RowCommands.ShowChanges.Execute(other);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(diffPage.IsVisible);
            Assert.Equal(other.Subject, SubjectOf(view));

            window.Close();
        });
    }

    [Fact]
    public void DiffView_CoversTheGraphAndLeavesThePanelBesideIt()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, Panel workspace, Border diffPage) =
                await ShowHistoryPageAsync(services);

            model.RowCommands.ShowChanges.Execute(model.Rows[0]);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Border panel = view.FindControl<Border>("DetailsPanel")!;
            Border bar = view.FindControl<Border>("CommandBar")!;

            // Both under the command bar, which stays over the whole page (FEATURE-D977).
            Assert.True(panel.IsVisible);
            Assert.Equal(view.Bounds.Width - panel.Bounds.Width, diffPage.Bounds.Width, 3);
            Assert.Equal(view.Bounds.Height - bar.Bounds.Height, diffPage.Bounds.Height, 3);
            Assert.Equal(view.Bounds.Height - bar.Bounds.Height, panel.Bounds.Height, 3);

            // Side by side, not on top of each other.
            double diffRight = diffPage.TranslatePoint(new Point(diffPage.Bounds.Width, 0), view)?.X ?? double.NaN;
            double panelLeft = panel.TranslatePoint(default, view)?.X ?? double.NaN;
            Assert.Equal(diffRight, panelLeft, 3);

            // The history is still laid out underneath, which is what keeps the reader's place in
            // it; the diff is simply drawn over it.
            Assert.True(workspace.Bounds.Height > 0);

            window.Width = 900;
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(view.Bounds.Width - panel.Bounds.Width, diffPage.Bounds.Width, 3);

            window.Close();
        });
    }

    [Fact]
    public void DiffView_ClosesWithoutLosingTheSelection()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.First(candidate => candidate.Commit is not null);
            model.RowCommands.ShowChanges.Execute(row);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            model.CloseDiffViewCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(diffPage.IsVisible);
            Assert.False(model.IsDiffViewOpen);

            // The selection is also the start point "create a branch here" falls back to, and the
            // highlight that says where the reader is, so closing must not take it away.
            Assert.Same(row, model.SelectedRow);
            Assert.True(model.HasSelection);
            Assert.Equal(row.Sha, services.Get<IRepositoryContext>().SelectedCommit?.Sha);

            window.Close();
        });
    }

    [Fact]
    public void DiffView_ClosesFromItsBackButton()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            model.RowCommands.ShowChanges.Execute(model.Rows[0]);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Button back = view.FindControl<Button>("LeaveDiffView")
                ?? throw new InvalidOperationException("The diff view has no way back.");

            Assert.NotNull(back.Command);
            back.Command.Execute(back.CommandParameter);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(model.IsDiffViewOpen);
            Assert.False(diffPage.IsVisible);
            Assert.NotNull(model.SelectedRow);

            window.Close();
        });
    }

    [Fact]
    public void DiffView_GoesAwayWithTheSelection()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            model.RowCommands.ShowChanges.Execute(model.Rows[0]);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(diffPage.IsVisible);

            // What a reload does after a checkout: the selection it was showing is gone.
            model.SelectedRow = null;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(model.IsDiffViewOpen);
            Assert.False(diffPage.IsVisible);

            window.Close();
        });
    }

    [Fact]
    public void ShowChanges_BringsTheViewBackForTheSelectedRow()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.First(candidate => candidate.Commit is not null);
            model.RowCommands.ShowChanges.Execute(row);
            Dispatcher.UIThread.RunJobs();

            model.CloseDiffViewCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(diffPage.IsVisible);

            // The selection never changed, so nothing but the menu can bring the view back.
            model.RowCommands.ShowChanges.Execute(row);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(diffPage.IsVisible);
            Assert.Same(row, model.SelectedRow);

            window.Close();
        });
    }

    [Fact]
    public void ShowChanges_SelectsAnotherRowAndOpensItThere()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.Last(candidate => candidate.Commit is not null);

            Assert.Null(model.SelectedRow);

            model.RowCommands.ShowChanges.Execute(row);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Same(row, model.SelectedRow);
            Assert.True(diffPage.IsVisible);
            Assert.Equal(row.Subject, SubjectOf(view));

            window.Close();
        });
    }

    [Fact]
    public void DiffView_TakesTheFocusWhenItOpens()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            model.RowCommands.ShowChanges.Execute(model.Rows[0]);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            // Nothing was clicked: the page moved the focus itself, which is what makes the first
            // Escape work.
            Assert.True(diffPage.IsFocused, "the diff view did not take the focus when it opened");

            window.Close();
        });
    }

    [Fact]
    public void DiffView_BackButtonIsTheBlueOne()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            model.RowCommands.ShowChanges.Execute(model.Rows.First(row => row.Commit is not null));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Button back = view.FindControl<Button>("LeaveDiffView")
                ?? throw new InvalidOperationException("The diff view has no back button.");

            Assert.Contains("back", back.Classes);

            ContentPresenter presenter = back.GetVisualDescendants()
                .OfType<ContentPresenter>()
                .First(candidate => candidate.Name == "PART_ContentPresenter");

            Application application = Application.Current!;
            Assert.True(application.TryFindResource("ActionAccentBrush", application.ActualThemeVariant, out object? blue));
            Assert.Same(blue, presenter.Background);

            window.Close();
        });
    }

    [Fact]
    public void DiffView_HeaderIsOneLine_TheWayBackTheDetailsAndTheSubject()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.First(candidate => candidate.Commit is not null);
            model.RowCommands.ShowChanges.Execute(row);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Border header = diffPage.GetVisualDescendants().OfType<Border>()
                .First(border => DockPanel.GetDock(border) == Dock.Top);

            // One text: the subject. No author, date, hash or description any more.
            TextBlock subject = Assert.Single(header.GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal("DiffSubject", subject.Name);
            Assert.Equal(row.Subject, subject.Text);
            Assert.Equal(TextTrimming.CharacterEllipsis, subject.TextTrimming);

            Button back = view.FindControl<Button>("LeaveDiffView")!;
            Button details = view.FindControl<Button>("ShowCommitDetails")!;

            Assert.True(details.IsVisible);
            Assert.Same(model.ShowCommitDetailsCommand, details.Command);

            // The details button right after the way back, the subject after both.
            double backX = back.TranslatePoint(default, header)?.X ?? double.NaN;
            double detailsX = details.TranslatePoint(default, header)?.X ?? double.NaN;
            double subjectX = subject.TranslatePoint(default, header)?.X ?? double.NaN;
            Assert.True(backX < detailsX && detailsX < subjectX, "the header is not back, details, subject");

            // One line high: the buttons and the header's own padding, nothing more.
            Assert.True(
                header.Bounds.Height <= back.Bounds.Height + header.Padding.Top + header.Padding.Bottom + header.BorderThickness.Bottom + 0.5,
                $"the header is {header.Bounds.Height} high, more than one line");

            window.Close();
        });
    }

    [Fact]
    public void DiffView_DetailsButton_ShowsTheSelectedCommitsDetails()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.First(candidate => candidate.Commit is not null);
            model.RowCommands.ShowChanges.Execute(row);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Button details = view.FindControl<Button>("ShowCommitDetails")!;
            Point middle = details.TranslatePoint(new Point(details.Bounds.Width / 2, details.Bounds.Height / 2), window) ?? default;
            window.MouseDown(middle, MouseButton.Left);
            window.MouseUp(middle, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();

            ContentDialog dialog = Assert.Single(services.Dialogs.Shown);
            Assert.Equal("Commit details", dialog.Title);

            CommitDetailsViewModel shown = Assert.IsType<CommitDetailsViewModel>(
                Assert.IsType<CommitDetailsView>(dialog.Content).DataContext);

            Assert.Equal(row.Sha, shown.Sha);
            Assert.Equal(row.Subject, shown.Subject);
            Assert.Contains("Ada Lovelace", shown.Author, StringComparison.Ordinal);

            window.Close();
        });
    }

    [Fact]
    public void DiffView_OffersNoDetailsForTheUncommittedLine()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            string workTree = services.Get<IRepositoryContext>().Repository!.WorkTreePath;
            await File.WriteAllTextAsync(Path.Combine(workTree, "src", "app.txt"), "one\ntwo\nthree uncommitted\n");
            await model.ReloadAsync();

            CommitRowViewModel uncommitted = Assert.Single(model.Rows, row => row.IsUncommitted);
            model.RowCommands.ShowChanges.Execute(uncommitted);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(model.IsDiffViewOpen);
            Assert.False(model.ShowCommitDetailsCommand.CanExecute(null));
            Assert.False(view.FindControl<Button>("ShowCommitDetails")!.IsVisible);

            window.Close();
        });
    }

    [Fact]
    public void Escape_LeavesTheDiffViewAloneWhileADialogIsOpenOverIt()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, _) =
                await ShowHistoryPageAsync(services);

            // As the window hosts it: the dialog over the page, which keeps the focus.
            ContentDialog dialog = new() { Title = "Commit details", CloseButtonText = "Close" };
            window.Content = null;
            window.Content = new Panel { Children = { view, dialog } };
            window.UpdateLayout();

            model.RowCommands.ShowChanges.Execute(model.Rows.First(row => row.Commit is not null));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            _ = dialog.ShowAsync();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();

            Assert.True(model.IsDiffViewOpen, "Escape put the diffs away under an open dialog");

            window.Close();
        });
    }

    [Fact]
    public void Escape_LeavesTheDiffViewWithoutAClickFirst()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            CommitRowViewModel row = model.Rows.First(candidate => candidate.Commit is not null);
            model.RowCommands.ShowChanges.Execute(row);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Assert.True(diffPage.IsVisible);

            // Straight to the key, with nothing clicked in between.
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(model.IsDiffViewOpen);
            Assert.False(diffPage.IsVisible);

            // Every other way out keeps the selection, and so does this one.
            Assert.Same(row, model.SelectedRow);

            window.Close();
        });
    }

    [Fact]
    public void Escape_ClosesTheDiffViewFromInsideItsOwnPanes()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            model.RowCommands.ShowChanges.Execute(model.Rows[0]);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            // The details panel's filter toggle: where the focus is left when the filter box is put
            // away. The box itself answers Escape first — its text, then the box — and only then is
            // the key the page's (FEATURE-8F0A, FileFilterTests).
            global::Avalonia.Controls.Primitives.ToggleButton filter = view
                .FindControl<Views.Panels.ChangedFilesPanelView>("DetailsFiles")!
                .FindControl<global::Avalonia.Controls.Primitives.ToggleButton>("ToggleFilter")!;
            filter.Focus();
            Dispatcher.UIThread.RunJobs();

            Assert.True(filter.IsFocused);

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(model.IsDiffViewOpen);
            Assert.False(diffPage.IsVisible);

            window.Close();
        });
    }

    [Fact]
    public void Escape_DoesNothingOnTheGraphItself()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _, _, Border diffPage) =
                await ShowHistoryPageAsync(services);

            model.SelectedRow = model.Rows[0];
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(diffPage.IsVisible);

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            // Nothing opened, nothing closed, and the selection is where the reader left it.
            Assert.False(model.IsDiffViewOpen);
            Assert.Same(model.Rows[0], model.SelectedRow);

            window.Close();
        });
    }

    [Fact]
    public void DiffView_LetsEachPaneScrollItself()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);

            string root = Path.Combine(services.ConfigurationRoot, "workspace");
            Directory.CreateDirectory(root);

            RepositoryHandle repository = await services.Get<IRepositoryService>()
                .InitAsync(Path.Combine(root, "big"), "main");

            // Big in both directions: more files than the list can show, and a patch longer than
            // the viewer can show.
            string before = string.Join('\n', Enumerable.Range(0, 2000).Select(line => $"line {line}")) + "\n";
            string after = string.Join('\n', Enumerable.Range(0, 2000).Select(line => line % 5 == 0 ? $"changed {line}" : $"line {line}")) + "\n";

            await File.WriteAllTextAsync(Path.Combine(repository.WorkTreePath, "big.txt"), before);
            await GitAsync(repository, "add", "--all");
            await GitAsync(repository, "commit", "-m", "Add the big file");

            await File.WriteAllTextAsync(Path.Combine(repository.WorkTreePath, "big.txt"), after);

            for (int index = 0; index < 40; index++)
            {
                await File.WriteAllTextAsync(
                    Path.Combine(repository.WorkTreePath, $"file{index.ToString(CultureInfo.InvariantCulture)}.txt"),
                    "content\n");
            }

            await GitAsync(repository, "add", "--all");
            await GitAsync(repository, "commit", "-m", "Change a great deal");

            await services.Get<IRepositoryContext>().OpenAsync(repository);

            HistoryPageViewModel model = services.Get<HistoryPageViewModel>();
            await model.ReloadAsync();

            HistoryPageView view = services.Get<HistoryPageView>();
            view.DataContext = model;

            Window window = new() { Content = view, Width = 1200, Height = 900 };
            window.Show();
            window.UpdateLayout();

            model.RowCommands.ShowChanges.Execute(model.Rows.First(row => row.Subject == "Change a great deal"));

            await WaitUntilAsync(() => model.Files.FileCount > 0);

            model.Files.ViewMode = ViewModels.Panels.ChangedFilesViewMode.List;

            Assert.True(model.Files.SelectPath("big.txt"));
            await WaitUntilAsync(() => model.Diff.HasPatch);

            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Border diffPage = view.FindControl<Border>("DiffPage")!;
            DockPanel body = view.FindControl<DockPanel>("DiffPageBody")!;

            // The body is bounded by the page, so nothing above the two panes scrolls at all.
            Assert.True(
                body.Bounds.Height <= diffPage.Bounds.Height,
                $"the body is {body.Bounds.Height} tall inside a {diffPage.Bounds.Height} page");

            // And each pane has more than it can show, with its own viewport to show it in: the
            // diff over the graph, the file list in the details panel beside it. The list's own
            // scroll, not the filter box's: a TextBox templates one too.
            ScrollViewer files = ScrollOf(view.FindControl<Border>("DetailsPanel")!.GetVisualDescendants()
                .OfType<Views.Panels.ChangedFilesPanelView>()
                .Single());

            ScrollViewer diff = ScrollOf(diffPage.GetVisualDescendants()
                .OfType<Views.Panels.DiffViewerView>()
                .Single());

            Assert.True(
                files.Extent.Height > files.Viewport.Height,
                $"the file list does not scroll itself: extent {files.Extent.Height}, viewport {files.Viewport.Height}");

            Assert.True(
                diff.Extent.Height > diff.Viewport.Height,
                $"the diff does not scroll itself: extent {diff.Extent.Height}, viewport {diff.Viewport.Height}");

            // They are two scrolls, not one.
            Assert.NotSame(files, diff);

            window.Close();
        });
    }

    /// <summary>
    /// The scroll of the one list — or the one diff editor — a panel is currently showing.
    /// </summary>
    private static ScrollViewer ScrollOf(Control panel)
        => panel.GetVisualDescendants()
            .OfType<Controls.Diff.DiffTextEditor>()
            .Where(editor => editor.IsEffectivelyVisible && editor.Bounds.Height > 0)
            .Select(editor => editor.ScrollHost)
            .OfType<ScrollViewer>()
            .Concat(panel.GetVisualDescendants()
                .OfType<ListBox>()
                .Where(list => list.IsVisible && list.Bounds.Height > 0)
                .SelectMany(list => list.GetVisualDescendants().OfType<ScrollViewer>()))
            .First();

    private static async Task WaitUntilAsync(Func<bool> condition, int attempts = 200)
    {
        for (int attempt = 0; attempt < attempts && !condition(); attempt++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10);
        }

        Assert.True(condition(), "the page never reached the state the test waited for");
    }

    /// <summary>
    /// The container with the working-tree probe replaced, over the real reference reader.
    /// </summary>
    private static TestServices BuildWithProbe(IWorkingTreeProbe probe)
        => TestServices.Build(useRealRefReader: true, configure: services =>
        {
            services.RemoveAll<IWorkingTreeProbe>();
            services.AddSingleton(probe);
        });

    /// <summary>
    /// Opens the test history over a gated probe, and returns the page before it has read anything.
    /// </summary>
    /// <remarks>
    /// Building the page reads nothing — its first read is the one it makes when it appears — so the
    /// loads a test starts are the only ones asking the probe.
    /// </remarks>
    private static async Task<HistoryPageViewModel> OpenOverProbeAsync(TestServices services, GatedWorkingTreeProbe probe)
    {
        RepositoryHandle repository = await BuildHistoryAsync(services);
        await services.Get<IRepositoryContext>().OpenAsync(repository);

        HistoryPageViewModel page = services.Get<HistoryPageViewModel>();

        Assert.True(page.IsNotBusy);
        Assert.Empty(page.Rows);

        return page;
    }

    /// <summary>
    /// A commit log git cannot read, as a repository with a broken object store gives.
    /// </summary>
    private sealed class FailingCommitLogReader : ICommitLogReader
    {
        public Task<CommitLogPage> GetPageAsync(
            RepositoryHandle repository,
            CommitLogQuery query,
            CancellationToken cancellationToken = default)
            => throw new GitCommandException(
                new GitCommand(repository.WorkTreePath, ["log"]),
                128,
                "fatal: bad object HEAD\n",
                string.Empty);

        public Task<GitCommit?> GetCommitAsync(
            RepositoryHandle repository,
            string revision,
            CancellationToken cancellationToken = default)
            => Task.FromResult<GitCommit?>(null);

        public Task<int> CountAsync(
            RepositoryHandle repository,
            CommitLogQuery query,
            CancellationToken cancellationToken = default)
            => Task.FromResult(0);
    }

    /// <summary>
    /// A working-tree probe that answers when the test says so, oldest question first — and, like a
    /// <c>git status</c> that had already finished, answers a load that was cancelled in the meantime.
    /// </summary>
    private sealed class GatedWorkingTreeProbe : IWorkingTreeProbe
    {
        private readonly Queue<TaskCompletionSource<bool>> _questions = new();

        public Task<bool> IsDirtyAsync(
            RepositoryHandle repository,
            bool includeUntracked = true,
            CancellationToken cancellationToken = default)
        {
            TaskCompletionSource<bool> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _questions.Enqueue(answer);
            return answer.Task;
        }

        public void AnswerNext(bool dirty) => _questions.Dequeue().SetResult(dirty);
    }
}
