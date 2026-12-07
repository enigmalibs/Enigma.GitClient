using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Enigma.Avalonia.Desktop.Controls.Navigation;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.UnitTests.Infrastructure;
using Enigma.GitClient.Desktop.ViewModels;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.Views;
using Enigma.GitClient.Desktop.Views.Pages;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// In fullscreen the window's chrome steps aside — the repository strip, the bands under it and the
/// navigation rail — so the history's diffs and details panel have the whole window, and everything
/// comes back when it ends (FEATURE-272A).
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class MainWindowFullscreenTests
{
    private static readonly string[] Bands =
        ["OperationBand", "SignInNoticeBand", "SubmoduleNoticeBand", "SubmoduleDetachedBand"];

    private readonly HeadlessAvaloniaFixture _fixture;

    public MainWindowFullscreenTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    [Fact]
    public void TheWindow_FollowsTheHistorysFullscreen()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            await OpenAsync(services);

            MainWindowViewModel shell = services.Get<MainWindowViewModel>();
            HistoryPageViewModel history = services.Get<HistoryPageViewModel>();
            await history.ReloadAsync();
            await SelectCommitAsync(history);

            List<string?> raised = [];
            shell.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

            history.IsFullscreen = true;

            Assert.True(shell.IsFullscreen);
            Assert.Contains(nameof(MainWindowViewModel.IsFullscreen), raised);

            history.IsFullscreen = false;

            Assert.False(shell.IsFullscreen);
        });
    }

    [Fact]
    public void InFullscreen_TheStripTheBandsAndTheRailStepAside_AndThePageHasTheWindow()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (MainWindow window, HistoryPageViewModel history, HistoryPageView page) = await ShowAsync(services);

            try
            {
                await SelectCommitAsync(history);
                Settle(window);

                NavigationView rail = window.FindControl<NavigationView>("NavigationRail")!;
                Border strip = window.FindControl<Border>("RepositoryStrip")!;

                // Every band shown, as a merge, a sign-in notice and a submodule would show them.
                foreach (string band in Bands)
                {
                    window.FindControl<Border>(band)!.IsVisible = true;
                }

                Settle(window);

                Assert.True(rail.IsEffectivelyVisible);
                Assert.True(strip.IsEffectivelyVisible);
                Assert.All(Bands, band => Assert.True(window.FindControl<Border>(band)!.IsEffectivelyVisible, band));
                Assert.True(BoundsIn(page, window).Left >= rail.PaneSize, "the page is beside the rail");

                window.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
                Settle(window);

                Assert.True(history.IsFullscreen);
                Assert.False(rail.IsEffectivelyVisible);
                Assert.False(strip.IsEffectivelyVisible);
                Assert.All(Bands, band => Assert.False(window.FindControl<Border>(band)!.IsEffectivelyVisible, band));

                // The page has the whole window, top to bottom and edge to edge.
                Assert.Equal(new Rect(window.Bounds.Size), BoundsIn(page, window));

                // Escape gives the window its chrome back, the bands as they were.
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                Settle(window);

                Assert.False(history.IsFullscreen);
                Assert.True(rail.IsEffectivelyVisible);
                Assert.True(strip.IsEffectivelyVisible);
                Assert.All(Bands, band => Assert.True(window.FindControl<Border>(band)!.IsEffectivelyVisible, band));
                Assert.True(BoundsIn(page, window).Left >= rail.PaneSize, "the page is beside the rail again");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheInfoBar_StartsAtTheWindowsEdge_WhileTheRailIsHidden()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (MainWindow window, HistoryPageViewModel history, _) = await ShowAsync(services);

            try
            {
                await SelectCommitAsync(history);
                Settle(window);

                NavigationView rail = window.FindControl<NavigationView>("NavigationRail")!;
                double width = window.Bounds.Width;

                Assert.Equal(rail.PaneSize, window.HostInfoBar.Margin.Left);
                Assert.Equal(InfoBarPlacement.WidthFor(width, rail.PaneSize), window.HostInfoBar.Width);

                history.IsFullscreen = true;
                Settle(window);

                Assert.Equal(0, window.HostInfoBar.Margin.Left);
                Assert.Equal(InfoBarPlacement.WidthFor(width, 0), window.HostInfoBar.Width);

                history.IsFullscreen = false;
                Settle(window);

                Assert.Equal(rail.PaneSize, window.HostInfoBar.Margin.Left);
            }
            finally
            {
                window.Close();
            }
        });
    }

    // ---------------------------------------------------------------- helpers

    private static async Task<(MainWindow Window, HistoryPageViewModel History, HistoryPageView Page)> ShowAsync(TestServices services)
    {
        await OpenAsync(services);

        HistoryPageViewModel history = services.Get<HistoryPageViewModel>();
        await history.ReloadAsync();

        MainWindow window = services.Get<MainWindow>();
        window.DataContext = services.Get<MainWindowViewModel>();

        // Restored rather than maximised, so the window takes the size the test gives it.
        window.WindowState = WindowState.Normal;
        window.Width = 1400;
        window.Height = 900;
        window.Show();
        Settle(window);

        HistoryPageView page = window.GetVisualDescendants().OfType<HistoryPageView>().Single();

        return (window, history, page);
    }

    private static async Task OpenAsync(TestServices services)
    {
        string root = Path.Combine(services.ConfigurationRoot, "workspace");
        Directory.CreateDirectory(root);

        RepositoryHandle repository = await services.Get<IRepositoryService>()
            .InitAsync(Path.Combine(root, "window"), "main");

        await File.WriteAllTextAsync(Path.Combine(repository.WorkTreePath, "README.md"), "# window\n");
        Git(repository, "add", "--all");
        Git(repository, "commit", "-m", "Add the readme");

        await services.Get<IRepositoryContext>().OpenAsync(repository);
    }

    private static async Task SelectCommitAsync(HistoryPageViewModel history)
    {
        history.SelectedRow = history.Rows.First(row => row.Commit is not null);
        await WaitUntilAsync(() => history.Files.FileCount == 1);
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
