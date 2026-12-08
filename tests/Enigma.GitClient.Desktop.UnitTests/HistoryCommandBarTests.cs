using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Enigma.GitClient.Core.History;
using Enigma.GitClient.Core.Refs;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.UnitTests.Infrastructure;
using Enigma.GitClient.Desktop.ViewModels;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.Views;
using Enigma.GitClient.Desktop.Views.Pages;
using Enigma.Icons.Avalonia;
using Enigma.Icons.Phosphor;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// The History page's command bar, which took the repository strip's buttons (FEATURE-D977): the
/// commands in the middle, labelled, in the order asked for, ending with the search bar's toggle; the
/// search in a bar of its own under it, shown on demand (FEATURE-0CDE); nothing else — the theme and
/// About are on the Settings page (FEATURE-47AE); over the whole page, so neither the details panel nor
/// a diff takes it away.
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class HistoryCommandBarTests
{
    private readonly HeadlessAvaloniaFixture _fixture;

    public HistoryCommandBarTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    /// <summary>
    /// The repository window, shown at a known size on a repository with no commit yet, on its History
    /// page.
    /// </summary>
    private static async Task<(MainWindow Window, MainWindowViewModel Shell, HistoryPageViewModel History, HistoryPageView Page)> ShowAsync(
        TestServices services,
        double width = 1920)
    {
        string root = Path.Combine(services.ConfigurationRoot, "workspace");
        Directory.CreateDirectory(root);
        RepositoryHandle repository = await services.Get<IRepositoryService>().InitAsync(Path.Combine(root, "bar"), "main");
        await services.Get<IRepositoryContext>().OpenAsync(repository);

        MainWindowViewModel shell = services.Get<MainWindowViewModel>();
        MainWindow window = services.Get<MainWindow>();
        window.DataContext = shell;
        window.WindowState = WindowState.Normal;
        window.Width = width;
        window.Height = 900;
        window.Show();
        window.UpdateLayout();

        HistoryPageView page = window.GetVisualDescendants().OfType<HistoryPageView>().Single();

        return (window, shell, services.Get<HistoryPageViewModel>(), page);
    }

    /// <summary>
    /// Lets the history's first read finish, so git is no longer running in the folder the test
    /// deletes once it is over.
    /// </summary>
    private static async Task LetTheHistoryFinishAsync(TestServices services)
    {
        HistoryPageViewModel history = services.Get<HistoryPageViewModel>();

        for (int attempt = 0; attempt < 500 && history.IsBusy; attempt++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(10);
        }
    }

    private static T Named<T>(Visual root, string name)
        where T : Control
        => root.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    /// <summary>
    /// A window narrow enough for the commands to give up their names: about the window's minimum, 900.
    /// </summary>
    private const double NarrowWidth = 1000;

    private static void Click(Window window, Control control)
    {
        Point centre = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException($"{control} is not in the window.");

        window.MouseDown(centre, MouseButton.Left);
        window.MouseUp(centre, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// The command row's children that are shown, in order. <c>OpenSubmodules</c> shows only for a
    /// repository that declares submodules, which the test repository does not: hidden, it is never
    /// laid out, so it has neither a label nor a place on the bar.
    /// </summary>
    private static Control[] ShownCommands(HistoryPageView page)
        => [.. Named<StackPanel>(page, "Commands").Children.Where(child => child.IsVisible)];

    private static TextBlock LabelOf(Button button)
        => button.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains("commandlabel"));

    private static Icon IconOf(Button button) => button.GetVisualDescendants().OfType<Icon>().First();

    /// <summary>
    /// Asserts the search box's placeholder reads in full: it is as wide as the room inside the box's
    /// padding and border, or narrower.
    /// </summary>
    private static void AssertThePlaceholderFits(TextBox box)
    {
        TextBlock placeholder = box.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PART_Placeholder");
        double room = box.Bounds.Width - box.Padding.Left - box.Padding.Right - box.BorderThickness.Left - box.BorderThickness.Right;

        Assert.True(placeholder.DesiredSize.Width <= room + 0.5, $"the placeholder needs {placeholder.DesiredSize.Width}, the box has {room}");
    }

    private static Rect BoundsIn(Visual control, Visual ancestor)
    {
        Point origin = control.TranslatePoint(default, ancestor)
            ?? throw new InvalidOperationException($"{control} is not under {ancestor}.");

        return new Rect(origin, control.Bounds.Size);
    }

    [Fact]
    public void TheCommands_AreInTheOrderAskedFor_InFiveGroups()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, _, HistoryPageView page) = await ShowAsync(services);

            try
            {
                string[] read = [.. ShownCommands(page)
                    .Select(child => child is Button button ? LabelOf(button).Text ?? string.Empty : "|")];

                Assert.Equal(
                    ["Fetch", "Pull", "Push", "Stash", "|", "Folder", "Terminal", "|",
                     "Branches", "Worktrees", "Tags", "Remotes", "|", "Refresh", "Close", "|", "Search"],
                    read);

                // Submodules, hidden here, has its place all the same: after Worktrees, before Tags.
                string?[] all = [.. Named<StackPanel>(page, "Commands").Children.Select(child => child.Name)];
                int submodules = Array.IndexOf(all, "OpenSubmodules");

                Assert.False(Named<Button>(page, "OpenSubmodules").IsVisible);
                Assert.Equal(["OpenWorktrees", "OpenSubmodules", "OpenTags"], all[(submodules - 1)..(submodules + 2)]);

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void EachCommand_IsTheWindowsOrTheHistorys_WithItsTipAndItsName()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, MainWindowViewModel shell, HistoryPageViewModel history, HistoryPageView page) = await ShowAsync(services);

            try
            {
                (string Name, ICommand Command)[] expected =
                [
                    ("Fetch", shell.FetchCommand),
                    ("Pull", shell.PullCommand),
                    ("Push", shell.PushCommand),
                    ("StashChanges", history.StashCommand),
                    ("OpenFolder", shell.OpenFolderCommand),
                    ("OpenTerminal", shell.OpenTerminalCommand),
                    ("OpenBranches", history.OpenBranchesCommand),
                    ("OpenWorktrees", history.OpenWorktreesCommand),
                    ("OpenSubmodules", history.OpenSubmodulesCommand),
                    ("OpenTags", history.OpenTagsCommand),
                    ("OpenRemotes", history.OpenRemotesCommand),
                    ("RefreshEverything", shell.RefreshCommand),
                    ("CloseRepository", shell.CloseRepositoryCommand),
                ];

                foreach ((string name, ICommand command) in expected)
                {
                    Button button = Named<Button>(page, name);

                    Assert.Same(command, button.Command);
                    Assert.False(string.IsNullOrEmpty(ToolTip.GetTip(button) as string), name);
                    Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(button)), name);
                }

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheCommands_AreAtTheBarsCentre_EndingWithTheSearchToggle()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, HistoryPageViewModel history, HistoryPageView page) = await ShowAsync(services);

            try
            {
                Border bar = Named<Border>(page, "CommandBar");
                StackPanel commands = Named<StackPanel>(page, "Commands");
                ToggleButton toggle = Named<ToggleButton>(page, "ToggleSearchBar");

                Assert.Equal(bar.Bounds.Width / 2, BoundsIn(commands, bar).Center.X, 0.5);

                // Last, after a separator right of Close; nothing right of the commands any more.
                Assert.Same(toggle, commands.Children[^1]);
                Assert.Contains("commandseparator", commands.Children[^2].Classes);
                Assert.Equal("CloseRepository", commands.Children[^3].Name);
                Assert.DoesNotContain(bar.GetVisualDescendants().OfType<TextBox>(), _ => true);

                // A command like the others, which says it is a switch and how to reach it from the keys.
                Assert.Equal(PhosphorIcon.MagnifyingGlass, IconOf(toggle).Kind);
                Assert.Equal(24, IconOf(toggle).Size);
                Assert.Equal("Show or hide the search bar (Ctrl+F)", ToolTip.GetTip(toggle));
                Assert.Equal("Show or hide the search bar", AutomationProperties.GetName(toggle));
                Assert.False(toggle.IsChecked);
                Assert.False(history.IsSearchBarOpen);

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheSearchBar_IsHidden_UntilTheToggleShowsItUnderTheCommandBar()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, HistoryPageViewModel history, HistoryPageView page) = await ShowAsync(services);

            try
            {
                DockPanel root = Named<DockPanel>(page, "PageRoot");
                Border bar = Named<Border>(page, "CommandBar");
                Border search = Named<Border>(page, "SearchBar");
                ToggleButton toggle = Named<ToggleButton>(page, "ToggleSearchBar");

                Assert.False(search.IsVisible);

                Click(window, toggle);

                Assert.True(history.IsSearchBarOpen);
                Assert.True(toggle.IsChecked);
                Assert.True(search.IsEffectivelyVisible);

                // Right under the command bar, as wide as the page, before the graph and the panels.
                Assert.Equal(BoundsIn(bar, root).Bottom, BoundsIn(search, root).Top, 0.5);
                Assert.Equal(root.Bounds.Width, search.Bounds.Width, 0.5);

                // On, the toggle stands on the selection plate.
                Assert.Contains(":checked", toggle.Classes);
                Assert.True(
                    Named<TextBox>(page, "SearchBox").IsKeyboardFocusWithin,
                    "showing the bar did not put the caret in its box");

                Click(window, toggle);

                Assert.False(history.IsSearchBarOpen);
                Assert.False(search.IsVisible);

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheSearchBar_HoldsTheBoxTheCountAndTheButtons_AtItsCentre()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, HistoryPageViewModel history, HistoryPageView page) = await ShowAsync(services);

            try
            {
                history.IsSearchBarOpen = true;
                window.UpdateLayout();

                Border search = Named<Border>(page, "SearchBar");
                TextBox box = Named<TextBox>(page, "SearchBox");
                Rect boxAt = BoundsIn(box, search);
                Rect counterAt = BoundsIn(Named<TextBlock>(page, "MatchCounter"), search);
                Rect previousAt = BoundsIn(Named<Button>(page, "PreviousMatch"), search);
                Rect nextAt = BoundsIn(Named<Button>(page, "NextMatch"), search);
                Button clear = Named<Button>(page, "ClearSearch");
                Rect clearAt = BoundsIn(clear, search);

                // In that order, left to right, and the whole row at the bar's centre.
                Assert.True(counterAt.Left >= boxAt.Right, "the count is not right of the box");
                Assert.True(previousAt.Left >= counterAt.Right, "the arrows are not right of the count");
                Assert.True(nextAt.Left >= previousAt.Right);
                Assert.True(clearAt.Left >= nextAt.Right);
                Assert.Equal(search.Bounds.Width / 2, (boxAt.Left + clearAt.Right) / 2, 0.5);

                // Twice the 200 px it had beside the commands; its placeholder reads in full, and what
                // it leaves out is in its tip.
                Assert.Equal(400, box.Bounds.Width, 0.5);
                AssertThePlaceholderFits(box);
                Assert.Equal("Search the commits by message, SHA or author", ToolTip.GetTip(box));

                // The buttons at the toolbar size they always had.
                Assert.Equal(18, IconOf(clear).Size);
                Assert.DoesNotContain("command", clear.Classes);

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheMatchCount_ReadsInTheSecondaryGrey()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, HistoryPageViewModel history, HistoryPageView page) = await ShowAsync(services);

            try
            {
                history.IsSearchBarOpen = true;
                history.SearchText = "nothing";
                window.UpdateLayout();

                TextBlock counter = Named<TextBlock>(page, "MatchCounter");
                Application application = Application.Current!;

                Assert.True(application.TryFindResource("EnigmaForegroundSecondaryBrush", application.ActualThemeVariant, out object? secondary));
                Assert.Same(secondary, counter.Foreground);
                Assert.Equal("no match", counter.Text);

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheGroups_AreSetApart_ByTheRoomAroundTheirSeparators()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, _, HistoryPageView page) = await ShowAsync(services);

            try
            {
                StackPanel commands = Named<StackPanel>(page, "Commands");
                Control[] children = ShownCommands(page);

                for (int index = 1; index < children.Length; index++)
                {
                    Control before = children[index - 1];
                    Control after = children[index];
                    double gap = after.Bounds.Left - before.Bounds.Right;

                    if (after is Border separator)
                    {
                        Assert.Contains("commandseparator", separator.Classes);
                        Assert.Equal(1, separator.Bounds.Width);

                        // 16 px either side of the line, besides the row's own spacing.
                        Assert.Equal(16 + commands.Spacing, gap, 0.5);
                        Assert.Equal(16 + commands.Spacing, children[index + 1].Bounds.Left - separator.Bounds.Right, 0.5);
                    }
                    else if (before is Button)
                    {
                        // Two commands of a group: only the row's spacing between them.
                        Assert.Equal(commands.Spacing, gap, 0.5);
                    }
                }

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheBar_HasNeitherTheThemeSwitchNorAbout()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, _, HistoryPageView page) = await ShowAsync(services);

            try
            {
                Border bar = Named<Border>(page, "CommandBar");

                // Both are on the Settings page: the theme preference, and its About button.
                Assert.DoesNotContain(bar.GetVisualDescendants().OfType<Button>(), button => button.Name is "SwitchTheme" or "OpenAbout");
                Assert.DoesNotContain(bar.GetVisualDescendants().OfType<Icon>(), icon => icon.Kind is PhosphorIcon.Palette or PhosphorIcon.Info);

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ACommandsIcon_IsTheCommandSize_AndItsNameIsUnderIt()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, _, HistoryPageView page) = await ShowAsync(services);

            try
            {
                // Submodules shows only for a repository that declares some, which this one does not.
                Button[] buttons = [.. Named<StackPanel>(page, "Commands").Children.OfType<Button>().Where(button => button.IsVisible)];

                // Twelve commands and the search bar's toggle, which is a button too.
                Assert.Equal(13, buttons.Length);
                Assert.False(Named<Button>(page, "OpenSubmodules").IsVisible);

                foreach (Button button in buttons)
                {
                    Icon icon = IconOf(button);
                    TextBlock label = LabelOf(button);
                    Rect iconAt = BoundsIn(icon, button);
                    Rect labelAt = BoundsIn(label, button);

                    Assert.Contains("command", icon.Classes);
                    Assert.Equal(24, icon.Size);
                    Assert.True(label.IsEffectivelyVisible, $"{label.Text}'s name is not shown");
                    Assert.Equal(11, label.FontSize);
                    Assert.True(labelAt.Top >= iconAt.Bottom, $"{label.Text}'s name is not under its icon");
                    Assert.Equal(iconAt.Center.X, labelAt.Center.X, 1.0);
                }

                // Bigger than the toolbar buttons they were.
                Assert.All(buttons, button => Assert.True(button.Bounds.Height > 30));

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void OnANarrowWindow_TheCommandsGiveUpTheirNames_AndStayOnTheBar()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();

            // Too narrow for the named commands beside the page's title.
            (MainWindow window, _, HistoryPageViewModel history, HistoryPageView page) = await ShowAsync(services, width: NarrowWidth);

            try
            {
                Border bar = Named<Border>(page, "CommandBar");
                Button[] buttons = [.. ShownCommands(page).OfType<Button>()];

                Assert.True(bar.GetVisualDescendants().OfType<Controls.CommandBarPanel>().Single().IsCompact);
                Assert.All(buttons, button => Assert.False(LabelOf(button).IsEffectivelyVisible));

                // Still a command each, with its icon and its tip.
                Assert.All(buttons, button => Assert.Equal(24, IconOf(button).Size));
                Assert.All(buttons, button => Assert.False(string.IsNullOrEmpty(ToolTip.GetTip(button) as string)));

                // And nothing is pushed off the bar: the toggle, last, included.
                ToggleButton toggle = Named<ToggleButton>(page, "ToggleSearchBar");
                Assert.True(BoundsIn(toggle, bar).Right <= bar.Bounds.Width - bar.Padding.Right + 1, "the search toggle is off the bar");

                // The groups are as far apart as on a wide bar.
                Assert.All(
                    Named<StackPanel>(page, "Commands").Children.OfType<Border>(),
                    separator => Assert.Equal(new Thickness(16, 8), separator.Margin));

                // The search bar's row fits too.
                history.IsSearchBarOpen = true;
                window.UpdateLayout();

                Border search = Named<Border>(page, "SearchBar");
                Assert.True(BoundsIn(Named<Button>(page, "ClearSearch"), search).Right <= search.Bounds.Width - search.Padding.Right + 1, "the search row is off its bar");
                Assert.True(BoundsIn(Named<TextBox>(page, "SearchBox"), search).Left >= search.Padding.Left - 1, "the search row is off its bar");

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void WidenedAgain_TheCommandsTakeBackTheirNames_AtTheCentre()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, _, HistoryPageView page) = await ShowAsync(services, width: NarrowWidth);

            try
            {
                Border bar = Named<Border>(page, "CommandBar");
                StackPanel commands = Named<StackPanel>(page, "Commands");
                Controls.CommandBarPanel panel = bar.GetVisualDescendants().OfType<Controls.CommandBarPanel>().Single();
                Assert.True(panel.IsCompact);

                // A headless window is arranged at its new width once the platform's resize has been
                // through the dispatcher.
                window.Width = 1920;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                Assert.False(panel.IsCompact);
                Assert.Equal(bar.Bounds.Width / 2, BoundsIn(commands, bar).Center.X, 0.5);

                foreach (Button button in commands.Children.OfType<Button>().Where(button => button.IsVisible))
                {
                    TextBlock label = LabelOf(button);

                    // Shown, laid out at its own width, under its icon.
                    Assert.True(label.IsEffectivelyVisible, $"{label.Text}'s name is not shown");
                    Assert.True(label.Bounds.Width > 0, $"{label.Text}'s name has no width");
                    Assert.True(BoundsIn(label, button).Top >= BoundsIn(IconOf(button), button).Bottom);
                    Assert.True(button.Bounds.Width >= 56, $"{label.Text} is narrower than a named command");
                }

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheRepositoryStrip_HasNoButtonLeft()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, _, _) = await ShowAsync(services);

            try
            {
                Assert.Empty(Named<Border>(window, "RepositoryStrip").GetVisualDescendants().OfType<Button>());

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void TheBar_SpansThePage_OverTheDetailsPanelAndADiff()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, _, HistoryPageView page) = await ShowAsync(services);

            try
            {
                DockPanel root = Named<DockPanel>(page, "PageRoot");
                Border bar = Named<Border>(page, "CommandBar");
                Border details = Named<Border>(page, "DetailsPanel");
                Border diff = Named<Border>(page, "DiffPage");

                // Both shown, as a selected line and a picked file show them.
                details.IsVisible = true;
                diff.IsVisible = true;
                window.UpdateLayout();

                Assert.Equal(root.Bounds.Width, bar.Bounds.Width);
                Assert.True(bar.IsEffectivelyVisible);
                Assert.True(BoundsIn(details, root).Top >= BoundsIn(bar, root).Bottom, "the details panel is over the bar");
                Assert.True(BoundsIn(diff, root).Top >= BoundsIn(bar, root).Bottom, "the diff is over the bar");

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void PullAndPush_SayHowManyCommitsAreWaiting_OnlyWhenThereAreAny()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build();
            (MainWindow window, _, _, HistoryPageView page) = await ShowAsync(services);

            try
            {
                Border behind = Named<Border>(page, "BehindCount");
                Border ahead = Named<Border>(page, "AheadCount");

                Assert.False(behind.IsVisible);
                Assert.False(ahead.IsVisible);

                FakeRefReader reader = (FakeRefReader)services.Get<IRefReader>();
                reader.Head = new HeadState(false, false, "main", "abc", RepositoryOperation.None);
                reader.Refs = new RefCollection(
                    [
                        new GitBranch(
                            "refs/heads/main",
                            "abc",
                            isCurrent: true,
                            upstreamShortName: "origin/main",
                            new BranchTracking(Ahead: 2, Behind: 3, IsUpstreamGone: false),
                            GitSignature.Empty,
                            DateTimeOffset.UnixEpoch,
                            "Subject"),
                    ],
                    [],
                    [],
                    []);
                await services.Get<IRepositoryContext>().RefreshAsync();
                window.UpdateLayout();

                Assert.True(behind.IsVisible);
                Assert.True(ahead.IsVisible);
                Assert.Equal("3", behind.GetVisualDescendants().OfType<TextBlock>().Single().Text);
                Assert.Equal("2", ahead.GetVisualDescendants().OfType<TextBlock>().Single().Text);

                // On the icon's corner, so the button is as wide as it was.
                Button pull = Named<Button>(page, "Pull");
                Assert.Equal(Named<Button>(page, "Fetch").Bounds.Width, pull.Bounds.Width);

                await LetTheHistoryFinishAsync(services);
            }
            finally
            {
                window.Close();
            }
        });
    }
}
