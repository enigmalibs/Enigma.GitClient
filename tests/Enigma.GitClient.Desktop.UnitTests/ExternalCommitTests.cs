using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.UnitTests.Infrastructure;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.ViewModels.Panels;
using Enigma.GitClient.Desktop.Views.Pages;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// The uncommitted line is selected with a file's diff on screen, and another tool — an AI agent, a
/// terminal — commits the work: the page goes back to the history, rather than staying on an empty
/// panel over an empty diff (BUG-1DD7).
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class ExternalCommitTests
{
    private readonly HeadlessAvaloniaFixture _fixture;

    public ExternalCommitTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    [Fact]
    public void AllTheWorkCommittedOutside_TheHistoryIsShown_WithNoLineSelected()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, RepositoryHandle repository) = await ShowDiffOfUncommittedAsync(services, "README.md");

            // Another tool commits everything.
            Git(repository, "add", "--all");
            Git(repository, "commit", "-m", "Committed by another tool");

            // What the automatic refresh runs when the references moved.
            await model.RefreshInPlaceAsync(referencesMoved: true);
            await WaitUntilAsync(() => !model.IsDetailsPanelOpen);
            Settle(window);

            Assert.False(model.IsDiffViewOpen);
            Assert.Null(model.SelectedRow);
            Assert.False(model.IsDetailsPanelOpen);
            Assert.DoesNotContain(model.Rows, row => row.IsUncommitted);
            Assert.Equal("Committed by another tool", model.Rows[0].Subject);

            window.Close();
        });
    }

    [Fact]
    public void AllTheWorkCommittedOutside_SeenByTheWorkingTreesOwnRefresh_TheHistoryIsShown()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, RepositoryHandle repository) = await ShowDiffOfUncommittedAsync(services, "README.md");

            Git(repository, "add", "--all");
            Git(repository, "commit", "-m", "Committed by another tool");

            // The refresh that follows a change to the working tree alone.
            await model.RefreshWorkingTreeAsync();
            await WaitUntilAsync(() => !model.IsDetailsPanelOpen);
            Settle(window);

            Assert.False(model.IsDiffViewOpen);
            Assert.Null(model.SelectedRow);
            Assert.DoesNotContain(model.Rows, row => row.IsUncommitted);

            window.Close();
        });
    }

    [Fact]
    public void TheFileOnScreenCommittedOutside_WithWorkLeft_PutsTheDiffAway_AndKeepsTheLine()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, RepositoryHandle repository) = await ShowDiffOfUncommittedAsync(services, "README.md");

            // Only the file on screen is committed; the other change is still there.
            Git(repository, "add", "README.md");
            Git(repository, "commit", "-m", "Committed by another tool");

            await model.RefreshInPlaceAsync(referencesMoved: true);
            await WaitUntilAsync(() => !model.IsDiffViewOpen && model.SelectedRow is { IsUncommitted: true } && model.Rows[1].Subject == "Committed by another tool");
            await WaitUntilAsync(() => model.WorkingTree.Unstaged.FileCount == 1);
            Settle(window);

            Assert.False(model.IsDiffViewOpen);
            Assert.True(model.SelectedRow?.IsUncommitted);
            Assert.True(model.IsDetailsPanelOpen);
            Assert.True(model.IsWorkingTreeShown);
            Assert.Equal(["src/app.txt"], PathsOf(model.WorkingTree.Unstaged));

            window.Close();
        });
    }

    [Fact]
    public void ShowWhatItChanged_OnTheUncommittedLine_StillOpensItsFirstFile_ThroughARefresh()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _) = await ShowHistoryAsync(services);

            CommitRowViewModel uncommitted = model.Rows.Single(row => row.IsUncommitted);

            // The diff opens before the files are read, and a refresh comes along meanwhile: a diff
            // still waiting for its first file is not a diff of nothing.
            model.RowCommands.ShowChanges.Execute(uncommitted);
            await model.RefreshInPlaceAsync(referencesMoved: false);
            await WaitUntilAsync(() => model.WorkingTree.SelectedChange is not null);
            Settle(window);

            Assert.True(model.IsDiffViewOpen);
            Assert.Same(uncommitted, model.SelectedRow);
            Assert.NotNull(model.WorkingTree.SelectedChange);

            window.Close();
        });
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>
    /// The history with two files changed and not staged, the uncommitted line selected and one of its
    /// files' diff on screen.
    /// </summary>
    private static async Task<(Window Window, HistoryPageViewModel Model, RepositoryHandle Repository)> ShowDiffOfUncommittedAsync(TestServices services, string path)
    {
        (Window window, HistoryPageViewModel model, RepositoryHandle repository) = await ShowHistoryAsync(services);

        model.SelectedRow = model.Rows.Single(row => row.IsUncommitted);
        await WaitUntilAsync(() => model.WorkingTree.Unstaged.FileCount == 2);

        Assert.True(model.WorkingTree.Unstaged.SelectPath(path));
        await WaitUntilAsync(() => model.IsDiffViewOpen);
        Settle(window);

        Assert.Equal(path, model.WorkingTree.SelectedChange?.File.Path);

        return (window, model, repository);
    }

    private static async Task<(Window Window, HistoryPageViewModel Model, RepositoryHandle Repository)> ShowHistoryAsync(TestServices services)
    {
        string root = Path.Combine(services.ConfigurationRoot, "workspace");
        Directory.CreateDirectory(root);

        RepositoryHandle repository = await services.Get<IRepositoryService>()
            .InitAsync(Path.Combine(root, "outside"), "main");

        await WriteAsync(repository, "README.md", "# outside\n");
        await WriteAsync(repository, "src/app.txt", "one\n");
        Git(repository, "add", "--all");
        Git(repository, "commit", "-m", "Add the initial files");

        await WriteAsync(repository, "README.md", "# outside, edited\n");
        await WriteAsync(repository, "src/app.txt", "one\ntwo\n");

        await services.Get<IRepositoryContext>().OpenAsync(repository);

        HistoryPageViewModel model = services.Get<HistoryPageViewModel>();
        await model.ReloadAsync();

        HistoryPageView view = services.Get<HistoryPageView>();
        view.DataContext = model;

        Window window = new() { Content = view, Width = 1200, Height = 900 };
        window.Show();
        Settle(window);

        return (window, model, repository);
    }

    private static string[] PathsOf(ChangedFilesPanelViewModel panel)
        => [.. ChangedFilesPanelViewModel.Flatten(panel.Nodes).Where(node => !node.IsDirectory).Select(node => node.Path)];

    private static async Task WriteAsync(RepositoryHandle repository, string path, string content)
    {
        string full = Path.Combine(repository.WorkTreePath, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, content);
    }

    private static void Git(RepositoryHandle repository, params string[] arguments)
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

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {error}");
        }
    }

    private static void Settle(Window window)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 300 && !condition(); attempt++)
        {
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
        }
    }
}
