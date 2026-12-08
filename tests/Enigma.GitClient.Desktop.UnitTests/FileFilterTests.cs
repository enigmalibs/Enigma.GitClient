using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Enigma.GitClient.Core.Diff;
using Enigma.GitClient.Core.Files;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.UnitTests.Infrastructure;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.ViewModels.Panels;
using Enigma.GitClient.Desktop.Views.Pages;
using Enigma.GitClient.Desktop.Views.Panels;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// A file list's filter box is on screen only when its toggle asks for it, so the list keeps its
/// height; putting it away clears it, and Escape backs out of it one step at a time (FEATURE-8F0A).
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class FileFilterTests
{
    private readonly HeadlessAvaloniaFixture _fixture;

    public FileFilterTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    // ---------------------------------------------------------------- the panel

    [Fact]
    public void TheFilter_IsClosedAtFirst_AndPuttingItAwayClearsIt()
    {
        ChangedFilesPanelViewModel panel = Loaded();

        Assert.False(panel.IsFilterOpen);

        panel.IsFilterOpen = true;
        panel.SearchText = "readme";

        Assert.Equal(["README.md"], PathsOf(panel));

        // A box nobody sees must not go on hiding files.
        panel.IsFilterOpen = false;

        Assert.Equal(string.Empty, panel.SearchText);
        Assert.Equal(3, PathsOf(panel).Length);
    }

    [Fact]
    public void TheFilterBox_IsHidden_UntilItsToggleShowsIt_AndThenHasTheCaret()
    {
        _fixture.Run(() =>
        {
            ChangedFilesPanelViewModel panel = Loaded();
            (Window window, ChangedFilesPanelView view) = Show(panel);

            try
            {
                Border row = view.FindControl<Border>("FilterRow")!;
                TextBox box = view.FindControl<TextBox>("FilterBox")!;
                ToggleButton toggle = view.FindControl<ToggleButton>("ToggleFilter")!;

                Assert.False(row.IsVisible);
                Assert.True(toggle.IsEffectivelyVisible);
                Assert.Equal("Filter the files", ToolTip.GetTip(toggle));

                Click(window, Centre(toggle, window));

                Assert.True(panel.IsFilterOpen);
                Assert.True(row.IsEffectivelyVisible);
                Assert.True(box.IsFocused);

                panel.SearchText = "readme";
                Click(window, Centre(toggle, window));

                Assert.False(panel.IsFilterOpen);
                Assert.False(row.IsVisible);
                Assert.Equal(string.Empty, panel.SearchText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Escape_InTheFilterBox_ClearsIt_ThenPutsItAway()
    {
        _fixture.Run(() =>
        {
            ChangedFilesPanelViewModel panel = Loaded();
            (Window window, ChangedFilesPanelView view) = Show(panel);

            try
            {
                ToggleButton toggle = view.FindControl<ToggleButton>("ToggleFilter")!;
                TextBox box = view.FindControl<TextBox>("FilterBox")!;

                Click(window, Centre(toggle, window));
                panel.SearchText = "readme";
                Settle(window);

                // The text first: the box stays, with the caret in it.
                PressEscape(window);

                Assert.Equal(string.Empty, panel.SearchText);
                Assert.True(panel.IsFilterOpen);
                Assert.True(box.IsFocused);

                // Then the box, the focus going to the toggle rather than to nothing.
                PressEscape(window);

                Assert.False(panel.IsFilterOpen);
                Assert.True(toggle.IsFocused);
            }
            finally
            {
                window.Close();
            }
        });
    }

    // ---------------------------------------------------------------- in the history

    [Fact]
    public void Escape_InACommitsFilterBox_LeavesTheDiffsOpen_UntilTheBoxIsAway()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowCommitFilesAsync(services);

            ChangedFilesPanelView files = Panel(view, "DetailsFiles");
            ToggleButton toggle = files.FindControl<ToggleButton>("ToggleFilter")!;

            Assert.False(files.FindControl<Border>("FilterRow")!.IsVisible);

            model.Files.SelectPath("docs/guide.md");
            Settle(window);
            Assert.True(model.IsDiffViewOpen);

            Click(window, Centre(toggle, window));
            model.Files.SearchText = "guide";
            Settle(window);

            Assert.True(files.FindControl<TextBox>("FilterBox")!.IsFocused);

            PressEscape(window);

            Assert.Equal(string.Empty, model.Files.SearchText);
            Assert.True(model.IsDiffViewOpen);

            PressEscape(window);

            Assert.False(model.Files.IsFilterOpen);
            Assert.True(model.IsDiffViewOpen);

            // Out of the box, Escape is the page's again: it leaves the diffs.
            PressEscape(window);

            Assert.False(model.IsDiffViewOpen);

            window.Close();
        });
    }

    [Fact]
    public void BothHalvesOfTheWorkingTree_HideTheirFilterBehindAToggle()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowWorkingTreeAsync(services);

            foreach ((string name, ChangedFilesPanelViewModel half) in new[]
            {
                ("UnstagedFiles", model.WorkingTree.Unstaged),
                ("StagedFiles", model.WorkingTree.Staged),
            })
            {
                ChangedFilesPanelView panel = Panel(view, name);
                Border row = panel.FindControl<Border>("FilterRow")!;
                ToggleButton toggle = panel.FindControl<ToggleButton>("ToggleFilter")!;

                Assert.False(row.IsVisible);

                Click(window, Centre(toggle, window));

                Assert.True(half.IsFilterOpen);
                Assert.True(row.IsEffectivelyVisible);
                Assert.True(panel.FindControl<TextBox>("FilterBox")!.IsFocused);

                Click(window, Centre(toggle, window));

                Assert.False(half.IsFilterOpen);
            }

            // Opening one half's filter opens no other.
            model.WorkingTree.Unstaged.IsFilterOpen = true;

            Assert.False(model.WorkingTree.Staged.IsFilterOpen);
            Assert.False(model.Files.IsFilterOpen);

            window.Close();
        });
    }

    // ---------------------------------------------------------------- helpers

    private static ChangedFilesPanelViewModel Loaded()
    {
        ChangedFilesPanelViewModel panel = new(new RecordingSystemInterop());
        panel.SetFiles(
        [
            new ChangedFile { Path = "README.md", ChangeKind = FileChangeKind.Modified },
            new ChangedFile { Path = "src/app.txt", ChangeKind = FileChangeKind.Added },
            new ChangedFile { Path = "docs/guide.md", ChangeKind = FileChangeKind.Modified },
        ]);

        return panel;
    }

    private static string[] PathsOf(ChangedFilesPanelViewModel panel)
        => [.. ChangedFilesPanelViewModel.Flatten(panel.Nodes).Where(node => !node.IsDirectory).Select(node => node.Path)];

    private static (Window Window, ChangedFilesPanelView View) Show(ChangedFilesPanelViewModel panel)
    {
        ChangedFilesPanelView view = new() { DataContext = panel };

        Window window = new() { Content = view, Width = 420, Height = 500 };
        window.Show();
        Settle(window);

        return (window, view);
    }

    private static ChangedFilesPanelView Panel(Control page, string name)
        => page.GetVisualDescendants().OfType<ChangedFilesPanelView>().Single(candidate => candidate.Name == name);

    private static async Task<(Window Window, HistoryPageViewModel Model, HistoryPageView View)> ShowCommitFilesAsync(TestServices services)
    {
        RepositoryHandle repository = await BuildRepositoryAsync(services);
        await services.Get<IRepositoryContext>().OpenAsync(repository);

        HistoryPageViewModel model = services.Get<HistoryPageViewModel>();
        await model.ReloadAsync();

        HistoryPageView view = services.Get<HistoryPageView>();
        view.DataContext = model;

        Window window = new() { Content = view, Width = 1200, Height = 900 };
        window.Show();
        window.UpdateLayout();

        model.SelectedRow = model.Rows.First(row => row.Subject == "Add the guide and the notes");
        await WaitUntilAsync(() => model.Files.FileCount == 2);
        Settle(window);

        return (window, model, view);
    }

    private static async Task<(Window Window, HistoryPageViewModel Model, HistoryPageView View)> ShowWorkingTreeAsync(TestServices services)
    {
        RepositoryHandle repository = await BuildRepositoryAsync(services);

        await WriteAsync(repository, "README.md", "# filter\n\nmore\n");
        await WriteAsync(repository, "docs/staged.md", "staged\n");
        Git(repository, "add", "docs/staged.md");

        await services.Get<IRepositoryContext>().OpenAsync(repository);

        HistoryPageViewModel model = services.Get<HistoryPageViewModel>();
        await model.ReloadAsync();

        HistoryPageView view = services.Get<HistoryPageView>();
        view.DataContext = model;

        Window window = new() { Content = view, Width = 1200, Height = 900 };
        window.Show();
        window.UpdateLayout();

        model.SelectedRow = model.Rows.First(row => row.IsUncommitted);
        await WaitUntilAsync(() => model.WorkingTree.Unstaged.FileCount == 1 && model.WorkingTree.Staged.FileCount == 1);
        Settle(window);

        return (window, model, view);
    }

    private static async Task<RepositoryHandle> BuildRepositoryAsync(TestServices services)
    {
        string root = Path.Combine(services.ConfigurationRoot, "workspace");
        Directory.CreateDirectory(root);

        RepositoryHandle repository = await services.Get<IRepositoryService>()
            .InitAsync(Path.Combine(root, "filter"), "main");

        await WriteAsync(repository, "README.md", "# filter\n");
        Git(repository, "add", "--all");
        Git(repository, "commit", "-m", "Add the readme");

        await WriteAsync(repository, "docs/guide.md", "guide\n");
        await WriteAsync(repository, "docs/notes.md", "notes\n");
        Git(repository, "add", "--all");
        Git(repository, "commit", "-m", "Add the guide and the notes");

        return repository;
    }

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

    private static Point Centre(Control control, Window window)
        => control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("The control is not in the window.");

    private static void Click(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Settle(window);
    }

    private static void PressEscape(Window window)
    {
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Settle(window);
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

        Assert.True(condition(), "the condition was never met");
    }
}
