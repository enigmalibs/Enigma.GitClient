using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Enigma.Avalonia.Desktop.Controls.ContentDialog;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Desktop.Controls;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.UnitTests.Infrastructure;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.Views.Pages;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// The diffs and the details panel in fullscreen: the page's bars step aside, the diff area covers the
/// graph — the diff, or an invitation to pick a file — and the panel's close button leaves it; F11
/// turns it on and off, Escape leaves it, and the focus stays in the page (FEATURE-272A).
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class HistoryFullscreenTests
{
    private const string GuideCommit = "Add the guide and the notes";

    private readonly HeadlessAvaloniaFixture _fixture;

    public HistoryFullscreenTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    // ---------------------------------------------------------------- the state

    [Fact]
    public void Fullscreen_IsRefused_WhileNoLineIsSelected()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);

            Assert.Null(model.SelectedRow);
            Assert.False(model.ToggleFullscreenCommand.CanExecute(null));

            model.IsFullscreen = true;

            Assert.False(model.IsFullscreen);
            Assert.False(model.IsDiffAreaShown);
        });
    }

    [Fact]
    public void TurningItOn_OpensTheFirstFilesDiff_AndTheCloseButtonLeavesIt_KeepingTheLine()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            CommitRowViewModel line = await SelectCommitAsync(model);

            Assert.True(model.ToggleFullscreenCommand.CanExecute(null));
            Assert.False(model.IsDiffViewOpen);

            model.ToggleFullscreenCommand.Execute(null);

            Assert.True(model.IsFullscreen);
            Assert.True(model.IsDiffViewOpen);
            Assert.True(model.IsDiffAreaShown);
            Assert.NotNull(model.Files.SelectedFile);
            Assert.Equal("Leave fullscreen (Esc)", model.CloseDetailsPanelTip);
            Assert.Equal("Leave fullscreen", model.CloseDetailsPanelName);

            // The way out of fullscreen, and nothing more: the line and its diff stay.
            model.CloseDetailsPanelCommand.Execute(null);

            Assert.False(model.IsFullscreen);
            Assert.Same(line, model.SelectedRow);
            Assert.True(model.IsDiffViewOpen);
            Assert.Equal("Close the panel", model.CloseDetailsPanelTip);
            Assert.Equal("Close the details panel", model.CloseDetailsPanelName);

            // Out of fullscreen, the button closes the panel as it always has.
            model.CloseDetailsPanelCommand.Execute(null);

            Assert.Null(model.SelectedRow);
            Assert.False(model.IsDetailsPanelOpen);
        });
    }

    [Fact]
    public void BackToTheHistory_LeavesFullscreen_AndTheDiff()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            CommitRowViewModel line = await SelectCommitAsync(model);

            model.IsFullscreen = true;
            model.CloseDiffViewCommand.Execute(null);

            Assert.False(model.IsFullscreen);
            Assert.False(model.IsDiffViewOpen);
            Assert.False(model.IsDiffAreaShown);
            Assert.Same(line, model.SelectedRow);
        });
    }

    [Fact]
    public void TheDiffClosing_KeepsFullscreen_WithTheDiffAreaShown()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            await SelectCommitAsync(model);

            model.IsFullscreen = true;

            // Letting go of the file, as a second click on it does.
            model.IsDiffViewOpen = false;

            Assert.True(model.IsFullscreen);
            Assert.True(model.IsDiffAreaShown);

            // Another file opens its diff in fullscreen.
            model.Files.SelectPath("docs/notes.md");

            Assert.True(model.IsDiffViewOpen);
            Assert.True(model.IsFullscreen);
        });
    }

    [Fact]
    public void LosingTheLine_OrLeavingThePage_EndsFullscreen()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            CommitRowViewModel line = await SelectCommitAsync(model);

            model.IsFullscreen = true;
            model.SelectedRow = null;

            Assert.False(model.IsFullscreen);
            Assert.False(model.ToggleFullscreenCommand.CanExecute(null));

            model.SelectedRow = line;
            await WaitUntilAsync(() => model.Files.FileCount == 2);
            model.IsFullscreen = true;

            Assert.True(await model.OnDisappearingAsync());
            Assert.False(model.IsFullscreen);
            Assert.Same(line, model.SelectedRow);
        });
    }

    // ---------------------------------------------------------------- the page

    [Fact]
    public void ACommit_InFullscreen_HasThePageWithItsPanel_AndTheBarsComeBackAfter()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            (Window window, HistoryPageView view) = Show(model);

            try
            {
                await SelectCommitAsync(model);

                // A search bar left open is hidden with the rest, and back afterwards.
                model.IsSearchBarOpen = true;
                Settle(window);

                Border bar = view.FindControl<Border>("CommandBar")!;
                Border search = view.FindControl<Border>("SearchBar")!;
                Border details = view.FindControl<Border>("DetailsPanel")!;
                Border diff = view.FindControl<Border>("DiffPage")!;
                ToggleButton toggle = view.FindControl<ToggleButton>("ToggleFullscreen")!;

                Assert.True(search.IsVisible);
                Assert.Equal("Show the diff and the panel in fullscreen (F11)", ToolTip.GetTip(toggle));

                Click(window, Centre(toggle, window));

                Assert.True(model.IsFullscreen);
                Assert.True(toggle.IsChecked);
                Assert.Equal("Leave fullscreen (F11)", ToolTip.GetTip(toggle));
                Assert.False(bar.IsVisible);
                Assert.False(search.IsVisible);
                Assert.True(diff.IsEffectivelyVisible);
                Assert.True(details.IsEffectivelyVisible);
                Assert.True(view.FindControl<DockPanel>("DiffPageBody")!.IsEffectivelyVisible);
                Assert.False(view.FindControl<EmptyState>("FullscreenEmpty")!.IsVisible);

                // The diff and the panel share the page, top to bottom, side by side.
                Rect diffBounds = BoundsIn(diff, view);
                Rect detailsBounds = BoundsIn(details, view);

                Assert.Equal(0, diffBounds.Top);
                Assert.Equal(0, detailsBounds.Top);
                Assert.Equal(view.Bounds.Height, detailsBounds.Height);
                Assert.True(diffBounds.Right <= detailsBounds.Left, "the diff runs under the panel");

                // With the diff closed, the area invites the reader to pick a file.
                model.IsDiffViewOpen = false;
                Settle(window);

                Assert.True(diff.IsEffectivelyVisible);
                Assert.True(view.FindControl<EmptyState>("FullscreenEmpty")!.IsEffectivelyVisible);
                Assert.False(view.FindControl<DockPanel>("DiffPageBody")!.IsVisible);

                model.Files.SelectPath("docs/guide.md");
                Settle(window);

                Click(window, Centre(toggle, window));

                Assert.False(model.IsFullscreen);
                Assert.True(bar.IsEffectivelyVisible);
                Assert.True(search.IsEffectivelyVisible);
                Assert.True(model.IsDiffViewOpen);
                Assert.True(diff.IsEffectivelyVisible);
                Assert.True(BoundsIn(diff, view).Top >= BoundsIn(search, view).Bottom, "the diff is over the bars");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheWorkingTree_InFullscreen_KeepsItsPanel_WithTheFirstFilesDiff()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: true);
            (Window window, HistoryPageView view) = Show(model);

            try
            {
                model.SelectedRow = model.Rows.First(row => row.IsUncommitted);
                await WaitUntilAsync(() => model.WorkingTree.Unstaged.FileCount == 1 && model.WorkingTree.Staged.FileCount == 1);
                Settle(window);

                Click(window, Centre(view.FindControl<ToggleButton>("ToggleFullscreen")!, window));
                await WaitUntilAsync(() => model.WorkingTree.SelectedChange is not null);
                Settle(window);

                Assert.True(model.IsFullscreen);
                Assert.True(model.IsDiffViewOpen);
                Assert.False(view.FindControl<Border>("CommandBar")!.IsVisible);
                Assert.True(view.FindControl<Border>("DiffPage")!.IsEffectivelyVisible);
                Assert.True(view.FindControl<Control>("DetailsWorkingTree")!.IsEffectivelyVisible);

                // The panel's ✕ leaves fullscreen, the working tree and its diff staying.
                Click(window, Centre(view.FindControl<Button>("CloseDetailsPanel")!, window));

                Assert.False(model.IsFullscreen);
                Assert.True(model.IsWorkingTreeShown);
                Assert.True(model.IsDiffViewOpen);
                Assert.True(view.FindControl<Border>("CommandBar")!.IsEffectivelyVisible);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheCloseButton_SaysWhatItDoes_InEachMode()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            (Window window, HistoryPageView view) = Show(model);

            try
            {
                await SelectCommitAsync(model);
                Settle(window);

                Button close = view.FindControl<Button>("CloseDetailsPanel")!;

                Assert.Equal("Close the panel", ToolTip.GetTip(close));
                Assert.Equal("Close the details panel", AutomationProperties.GetName(close));

                model.IsFullscreen = true;
                Settle(window);

                Assert.Equal("Leave fullscreen (Esc)", ToolTip.GetTip(close));
                Assert.Equal("Leave fullscreen", AutomationProperties.GetName(close));
            }
            finally
            {
                window.Close();
            }
        });
    }

    // ---------------------------------------------------------------- the keys

    [Fact]
    public void F11_TurnsFullscreenOnAndOff_ForACommit()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            (Window window, _) = Show(model);

            try
            {
                await SelectCommitAsync(model);
                Settle(window);

                // Straight to the key, the focus wherever the window left it.
                Press(window, Key.F11, PhysicalKey.F11);

                Assert.True(model.IsFullscreen);
                Assert.True(model.IsDiffViewOpen);

                Press(window, Key.F11, PhysicalKey.F11);

                Assert.False(model.IsFullscreen);
                Assert.True(model.IsDiffViewOpen);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void F11_TurnsFullscreenOnAndOff_ForTheWorkingTree()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: true);
            (Window window, _) = Show(model);

            try
            {
                model.SelectedRow = model.Rows.First(row => row.IsUncommitted);
                await WaitUntilAsync(() => model.WorkingTree.Unstaged.FileCount == 1);
                Settle(window);

                Press(window, Key.F11, PhysicalKey.F11);

                Assert.True(model.IsFullscreen);
                Assert.True(model.IsWorkingTreeShown);

                Press(window, Key.F11, PhysicalKey.F11);

                Assert.False(model.IsFullscreen);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void F11_DoesNothing_WithNoLine_OrUnderAnOpenDialog()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            HistoryPageView view = new() { DataContext = model };

            // As the window hosts it: the dialog over the page.
            ContentDialog dialog = new() { Title = "Commit details", CloseButtonText = "Close" };
            Window window = new() { Content = new Panel { Children = { view, dialog } }, Width = 1200, Height = 900 };
            window.Show();
            Settle(window);

            try
            {
                Press(window, Key.F11, PhysicalKey.F11);

                Assert.False(model.IsFullscreen);

                await SelectCommitAsync(model);
                _ = dialog.ShowAsync();
                Settle(window);

                Press(window, Key.F11, PhysicalKey.F11);

                Assert.False(model.IsFullscreen);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Escape_LeavesFullscreen_ThenPutsTheDiffAway()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            (Window window, _) = Show(model);

            try
            {
                CommitRowViewModel line = await SelectCommitAsync(model);
                Settle(window);

                Press(window, Key.F11, PhysicalKey.F11);
                Assert.True(model.IsFullscreen);

                Press(window, Key.Escape, PhysicalKey.Escape);

                Assert.False(model.IsFullscreen);
                Assert.True(model.IsDiffViewOpen);

                Press(window, Key.Escape, PhysicalKey.Escape);

                Assert.False(model.IsDiffViewOpen);
                Assert.Same(line, model.SelectedRow);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Escape_InAFilterBox_ClearsIt_PutsItAway_ThenLeavesFullscreen()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            (Window window, HistoryPageView view) = Show(model);

            try
            {
                await SelectCommitAsync(model);
                Settle(window);

                Press(window, Key.F11, PhysicalKey.F11);

                ToggleButton filter = view.GetVisualDescendants().OfType<ToggleButton>()
                    .First(candidate => candidate.Name == "ToggleFilter" && candidate.IsEffectivelyVisible);
                Click(window, Centre(filter, window));
                model.Files.SearchText = "guide";
                Settle(window);

                Press(window, Key.Escape, PhysicalKey.Escape);

                Assert.Equal(string.Empty, model.Files.SearchText);
                Assert.True(model.IsFullscreen);

                Press(window, Key.Escape, PhysicalKey.Escape);

                Assert.False(model.Files.IsFilterOpen);
                Assert.True(model.IsFullscreen);

                Press(window, Key.Escape, PhysicalKey.Escape);

                Assert.False(model.IsFullscreen);
                Assert.True(model.IsDiffViewOpen);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void F11_FromTheBarsItHides_LeavesTheFocusInThePage()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            (Window window, HistoryPageView view) = Show(model);

            try
            {
                await SelectCommitAsync(model);
                model.IsSearchBarOpen = true;
                Settle(window);

                TextBox search = view.FindControl<TextBox>("SearchBox")!;
                Assert.True(search.IsFocused);

                Press(window, Key.F11, PhysicalKey.F11);

                Assert.True(model.IsFullscreen);
                Assert.True(FocusIsIn(view, "DiffPage") || FocusIsIn(view, "DetailsPanel"), "the focus was left out of the page");

                // So the next key reaches the page.
                Press(window, Key.Escape, PhysicalKey.Escape);

                Assert.False(model.IsFullscreen);
                Assert.True(model.IsSearchBarOpen);

                // The same from a button of the command bar.
                ToggleButton toggle = view.FindControl<ToggleButton>("ToggleSearchBar")!;
                toggle.Focus();
                Settle(window);

                Press(window, Key.F11, PhysicalKey.F11);

                Assert.True(model.IsFullscreen);
                Assert.True(FocusIsIn(view, "DiffPage") || FocusIsIn(view, "DetailsPanel"), "the focus was left on the hidden bar");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheDiffClosing_InFullscreen_KeepsTheFocusInThePage()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            (Window window, HistoryPageView view) = Show(model);

            try
            {
                await SelectCommitAsync(model);
                Settle(window);

                Press(window, Key.F11, PhysicalKey.F11);

                // A control of the diff itself, which goes with it.
                Assert.True(view.FindControl<Button>("LeaveDiffView")!.Focus());
                Settle(window);

                model.IsDiffViewOpen = false;
                Settle(window);

                Assert.True(FocusIsIn(view, "DiffPage"), "the focus went with the diff");

                Press(window, Key.Escape, PhysicalKey.Escape);

                Assert.False(model.IsFullscreen);
                Assert.False(view.FindControl<Border>("DiffPage")!.IsVisible);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void CtrlF_InFullscreen_LeavesTheSearchBarClosed()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            HistoryPageViewModel model = await OpenAsync(services, dirty: false);
            (Window window, HistoryPageView view) = Show(model);

            try
            {
                await SelectCommitAsync(model);
                Settle(window);

                Press(window, Key.F11, PhysicalKey.F11);
                view.FindControl<Border>("DiffPage")!.Focus();
                Settle(window);

                window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
                Settle(window);

                Assert.False(model.IsSearchBarOpen);

                // Out of fullscreen, Ctrl+F opens it as it always has.
                Press(window, Key.Escape, PhysicalKey.Escape);
                window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");
                Settle(window);

                Assert.True(model.IsSearchBarOpen);
            }
            finally
            {
                window.Close();
            }
        });
    }

    // ---------------------------------------------------------------- helpers

    private static void Press(Window window, Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.None, physical, null);
        Settle(window);
    }

    private static bool FocusIsIn(Control page, string name)
    {
        Control area = page.FindControl<Control>(name) ?? throw new InvalidOperationException($"No {name}.");

        // A focus left on a hidden control is a focus no key reaches.
        return TopLevel.GetTopLevel(page)?.FocusManager?.GetFocusedElement() is Visual { IsEffectivelyVisible: true } focused
            && (ReferenceEquals(focused, area) || area.IsVisualAncestorOf(focused));
    }

    private static async Task<HistoryPageViewModel> OpenAsync(TestServices services, bool dirty)
    {
        RepositoryHandle repository = await BuildRepositoryAsync(services);

        if (dirty)
        {
            await WriteAsync(repository, "README.md", "# fullscreen\n\nmore\n");
            await WriteAsync(repository, "docs/staged.md", "staged\n");
            Git(repository, "add", "docs/staged.md");
        }

        await services.Get<IRepositoryContext>().OpenAsync(repository);

        HistoryPageViewModel model = services.Get<HistoryPageViewModel>();
        await model.ReloadAsync();

        return model;
    }

    private static async Task<CommitRowViewModel> SelectCommitAsync(HistoryPageViewModel model)
    {
        CommitRowViewModel line = model.Rows.First(row => row.Subject == GuideCommit);
        model.SelectedRow = line;
        await WaitUntilAsync(() => model.Files.FileCount == 2);

        return line;
    }

    private static (Window Window, HistoryPageView View) Show(HistoryPageViewModel model)
    {
        HistoryPageView view = new() { DataContext = model };

        Window window = new() { Content = view, Width = 1200, Height = 900 };
        window.Show();
        Settle(window);

        return (window, view);
    }

    private static async Task<RepositoryHandle> BuildRepositoryAsync(TestServices services)
    {
        string root = Path.Combine(services.ConfigurationRoot, "workspace");
        Directory.CreateDirectory(root);

        RepositoryHandle repository = await services.Get<IRepositoryService>()
            .InitAsync(Path.Combine(root, "fullscreen"), "main");

        await WriteAsync(repository, "README.md", "# fullscreen\n");
        Git(repository, "add", "--all");
        Git(repository, "commit", "-m", "Add the readme");

        await WriteAsync(repository, "docs/guide.md", "guide\n");
        await WriteAsync(repository, "docs/notes.md", "notes\n");
        Git(repository, "add", "--all");
        Git(repository, "commit", "-m", GuideCommit);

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

    private static Rect BoundsIn(Control control, Visual ancestor)
    {
        Point topLeft = control.TranslatePoint(default, ancestor)
            ?? throw new InvalidOperationException("The control is not under the ancestor.");

        return new Rect(topLeft, control.Bounds.Size);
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
