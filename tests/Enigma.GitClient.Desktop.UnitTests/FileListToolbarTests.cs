using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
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
using Enigma.Icons.Avalonia;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// Each of the working tree's two file lists has one row of tools above it — its title, its summary,
/// its filter, its folders, its shape and its own stage, unstage and discard buttons — instead of a bar
/// of its own over the list's bar and the filter box (FEATURE-8F0A).
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class FileListToolbarTests
{
    private readonly HeadlessAvaloniaFixture _fixture;

    public FileListToolbarTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    // ---------------------------------------------------------------- the panel

    [Fact]
    public void TheHeadersTip_SaysTheTitleAndTheSummary_AndFollowsBoth()
    {
        ChangedFilesPanelViewModel panel = new(new RecordingSystemInterop());
        List<string?> changed = [];
        panel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        panel.SetFiles(
        [
            new ChangedFile { Path = "README.md", ChangeKind = FileChangeKind.Modified },
            new ChangedFile { Path = "src/app.txt", ChangeKind = FileChangeKind.Added },
        ]);

        Assert.Null(panel.Title);
        Assert.Equal(panel.Summary, panel.HeaderTip);
        Assert.Contains(nameof(ChangedFilesPanelViewModel.HeaderTip), changed);

        changed.Clear();
        panel.Title = "Not staged";

        Assert.Equal($"Not staged — {panel.Summary}", panel.HeaderTip);
        Assert.Contains(nameof(ChangedFilesPanelViewModel.HeaderTip), changed);
    }

    [Fact]
    public void TheWorkingTreesHalves_AreTitled()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, _) = await ShowWorkingTreeAsync(services);

            Assert.Equal("Not staged", model.WorkingTree.Unstaged.Title);
            Assert.Equal("Staged", model.WorkingTree.Staged.Title);

            window.Close();
        });
    }

    // ---------------------------------------------------------------- the working tree

    [Fact]
    public void EachHalf_HasOneRowOfTools_RightAboveItsList()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowWorkingTreeAsync(services);

            WorkingTreePanelView working = view.GetVisualDescendants().OfType<WorkingTreePanelView>().Single();
            ChangedFilesPanelView unstaged = Panel(view, "UnstagedFiles");
            ChangedFilesPanelView staged = Panel(view, "StagedFiles");

            // Nothing of the working tree's own above the first list any more.
            Assert.Equal(0, Top(unstaged, working), 1);

            foreach (ChangedFilesPanelView half in new[] { unstaged, staged })
            {
                Border header = half.FindControl<Border>("Header")!;
                Control list = VisibleList(half);

                // The list starts where the one row ends: no bar, no filter box between them.
                Assert.Equal(Top(header, half) + header.Bounds.Height, Top(list, half), 1);
                Assert.True(header.Bounds.Height < 44, $"the row is {header.Bounds.Height} px high");
            }

            Assert.Equal("Not staged", unstaged.FindControl<TextBlock>("HeaderTitle")!.Text);
            Assert.Equal("Staged", staged.FindControl<TextBlock>("HeaderTitle")!.Text);

            // Every button the two bars had is on its list's row, bound to the working tree.
            Assert.Same(model.WorkingTree.DiscardAllCommand, HeaderButton(unstaged, "DiscardAll").Command);
            Assert.Same(model.WorkingTree.StashAllCommand, HeaderButton(unstaged, "StashAll").Command);
            Assert.Same(model.WorkingTree.StageAllCommand, HeaderButton(unstaged, "StageAll").Command);
            Assert.Same(model.WorkingTree.UnstageAllCommand, HeaderButton(staged, "UnstageAll").Command);
            Assert.Contains("danger", HeaderButton(unstaged, "DiscardAll").Classes);

            // Icons alone now, with their names kept for the tooltip and for assistive technology.
            Assert.Equal("Stage everything", ToolTip.GetTip(HeaderButton(unstaged, "StageAll")));
            Assert.Equal("Unstage everything", ToolTip.GetTip(HeaderButton(staged, "UnstageAll")));

            window.Close();
        });
    }

    [Theory]
    [InlineData(ChangedFilesViewMode.Tree)]
    [InlineData(ChangedFilesViewMode.List)]
    public void AtTheDefaultPanelWidth_EveryButtonOfBothRows_IsInsideThePanel(ChangedFilesViewMode mode)
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowWorkingTreeAsync(services);

            Assert.Equal(HistoryPageViewModel.DefaultDetailsPanelWidth, model.DetailsPanelWidth);

            model.WorkingTree.Unstaged.ViewMode = mode;
            model.WorkingTree.Staged.ViewMode = mode;
            Settle(window);

            foreach (string name in new[] { "UnstagedFiles", "StagedFiles" })
            {
                ChangedFilesPanelView half = Panel(view, name);
                Border header = half.FindControl<Border>("Header")!;

                Control[] buttons = [.. header.GetVisualDescendants()
                    .OfType<Control>()
                    .Where(control => control is Button or ToggleButton && control.IsEffectivelyVisible)];

                Assert.Equal(mode == ChangedFilesViewMode.Tree ? 5 : 3, buttons.Count(button => button.Name is not ("DiscardAll" or "StashAll" or "StageAll" or "UnstageAll")));

                foreach (Control button in buttons)
                {
                    Rect bounds = BoundsIn(button, half);

                    Assert.True(bounds.Left >= 0 && bounds.Right <= half.Bounds.Width + 0.5,
                        $"{name}: {button.Name ?? AutomationName(button)} at {bounds} is outside the panel's {half.Bounds.Width} px");
                }

                // The title still has its whole width beside them: only the summary gives way.
                TextBlock title = half.FindControl<TextBlock>("HeaderTitle")!;
                TextBlock natural = new() { Text = title.Text, FontSize = title.FontSize, FontWeight = title.FontWeight, FontFamily = title.FontFamily };
                natural.Measure(Size.Infinity);

                Assert.True(title.Bounds.Width >= natural.DesiredSize.Width - 0.5,
                    $"{name}: the title is {title.Bounds.Width} px of its {natural.DesiredSize.Width}");
            }

            window.Close();
        });
    }

    [Fact]
    public void StageEverythingAndUnstageEverything_AreTheBlueButtonOfTheirRow()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowWorkingTreeAsync(services);

            ChangedFilesPanelView unstaged = Panel(view, "UnstagedFiles");
            ChangedFilesPanelView staged = Panel(view, "StagedFiles");

            Button stageAll = HeaderButton(unstaged, "StageAll");
            Button unstageAll = HeaderButton(staged, "UnstageAll");
            Button stashAll = HeaderButton(unstaged, "StashAll");
            Button discardAll = HeaderButton(unstaged, "DiscardAll");

            // One blue button a row: the one the row is used for most (FEATURE-9C35).
            Assert.Contains("primary", stageAll.Classes);
            Assert.Contains("primary", unstageAll.Classes);
            Assert.DoesNotContain("primary", stashAll.Classes);

            // Red is still Discard everything's alone, and no button is both.
            Assert.Contains("danger", discardAll.Classes);
            Assert.DoesNotContain("primary", discardAll.Classes);
            Assert.DoesNotContain("danger", stageAll.Classes);
            Assert.DoesNotContain("danger", unstageAll.Classes);

            // Each list has a file, so both can be pressed, and are painted: the blue of a dialog's
            // confirm button behind a white glyph.
            foreach (Button button in new[] { stageAll, unstageAll })
            {
                Assert.True(button.IsEffectivelyEnabled);
                Assert.Same(Brush("ActionAccentBrush"), Plate(button).Background);
                Assert.Same(Brush("ActionAccentForegroundBrush"), Glyph(button).Foreground);
            }

            // The plain one beside them is as it was.
            Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(Plate(stashAll).Background).Color);
            Assert.Same(Brush("EnigmaForegroundBrush"), Glyph(stashAll).Foreground);

            // Painted, not resized: the rows still fit, and every button is where it was.
            Assert.Equal(stashAll.Bounds.Size, stageAll.Bounds.Size);
            Assert.Equal(stageAll.Bounds.Size, unstageAll.Bounds.Size);

            // Everything staged: nothing is left to stage, and a blue button that does nothing would
            // draw the eye to nothing. It is the ordinary disabled toolbar button; the other row's
            // keeps its blue.
            await model.WorkingTree.StageAllCommand.ExecuteAsync(null);
            await WaitUntilAsync(() => model.WorkingTree.Unstaged.FileCount == 0);
            Settle(window);

            Assert.False(stageAll.IsEffectivelyEnabled);
            Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(Plate(stageAll).Background).Color);
            Assert.Same(Brush("EnigmaForegroundSecondaryBrush"), Glyph(stageAll).Foreground);

            Assert.True(unstageAll.IsEffectivelyEnabled);
            Assert.Same(Brush("ActionAccentBrush"), Plate(unstageAll).Background);

            window.Close();
        });
    }

    // ---------------------------------------------------------------- a commit's files

    [Fact]
    public void ACommitsFileList_HasNoTitleAndNoToolsOfItsOwn()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowCommitFilesAsync(services);

            ChangedFilesPanelView files = Panel(view, "DetailsFiles");

            Assert.Null(model.Files.Title);
            Assert.False(files.FindControl<TextBlock>("HeaderTitle")!.IsVisible);
            Assert.False(files.FindControl<ContentControl>("HeaderTools")!.IsVisible);
            Assert.Equal(model.Files.Summary, files.FindControl<TextBlock>("HeaderSummary")!.Text);
            Assert.Equal(model.Files.Summary, ToolTip.GetTip(files.FindControl<DockPanel>("HeaderLabel")!));

            window.Close();
        });
    }

    // ---------------------------------------------------------------- helpers

    private static ChangedFilesPanelView Panel(Control page, string name)
        => page.GetVisualDescendants().OfType<ChangedFilesPanelView>().Single(candidate => candidate.Name == name);

    private static Control VisibleList(ChangedFilesPanelView panel)
        => panel.GetVisualDescendants()
            .OfType<Control>()
            .Single(control => control is ListBox or TreeView && control.Classes.Contains("rows") && control.IsVisible);

    private static Button HeaderButton(ChangedFilesPanelView panel, string name)
        => panel.FindControl<Border>("Header")!
            .GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Name == name);

    private static string AutomationName(Control control) => global::Avalonia.Automation.AutomationProperties.GetName(control) ?? "?";

    /// <summary>The part of a button its background is painted on.</summary>
    private static ContentPresenter Plate(Button button)
        => button.GetVisualDescendants()
            .OfType<ContentPresenter>()
            .First(presenter => presenter.Name == "PART_ContentPresenter");

    private static Icon Glyph(Button button) => button.GetVisualDescendants().OfType<Icon>().Single();

    private static IBrush Brush(string key)
    {
        Application application = Application.Current!;

        Assert.True(application.TryFindResource(key, application.ActualThemeVariant, out object? brush), key);

        return Assert.IsAssignableFrom<IBrush>(brush);
    }

    private static double Top(Visual visual, Visual relativeTo)
        => visual.TranslatePoint(new Point(0, 0), relativeTo)?.Y
            ?? throw new InvalidOperationException("The control is not under the other.");

    private static Rect BoundsIn(Visual visual, Visual relativeTo)
    {
        Point topLeft = visual.TranslatePoint(new Point(0, 0), relativeTo)
            ?? throw new InvalidOperationException("The control is not under the other.");

        return new Rect(topLeft, visual.Bounds.Size);
    }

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

    /// <summary>
    /// A change in a folder not staged (<c>src/deep/app.txt</c>, so the tree has a folder to fold) and
    /// one staged (<c>docs/staged.md</c>), shown with the uncommitted line selected.
    /// </summary>
    private static async Task<(Window Window, HistoryPageViewModel Model, HistoryPageView View)> ShowWorkingTreeAsync(TestServices services)
    {
        RepositoryHandle repository = await BuildRepositoryAsync(services);

        await WriteAsync(repository, "src/deep/app.txt", "app\n");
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
            .InitAsync(Path.Combine(root, "toolbar"), "main");

        await WriteAsync(repository, "README.md", "# toolbar\n");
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
