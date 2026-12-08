using System;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Enigma.GitClient.Desktop.Controls;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.Views.Panels;
using Enigma.Icons.Phosphor;

namespace Enigma.GitClient.Desktop.Views.Pages;

/// <summary>
/// The commit history page.
/// </summary>
public partial class HistoryPageView : UserControl
{
    private static readonly Cursor Carrying = new(StandardCursorType.DragMove);

    private readonly EdgeAutoScroll _edgeScroll;

    private HistoryPageViewModel? _page;
    private TopLevel? _window;
    private ScrollViewer? _listScroll;
    private Vector? _offsetBeforeReplace;

    // Dragging one branch badge onto another. The gesture is the page's own, as on the branches
    // dialog: a platform drag session is what the compositor answered with a refusing pointer
    // (BUG-11A4), and the history's badges used to be dragged that way.
    private PendingBadgeDrag? _pending;
    private HistoryBranchViewModel? _dragging;
    private IPointer? _captured;
    private Cursor? _listCursor;
    private RefBadge? _highlighted;

    // A plain press on the line that is already selected, which lets go of it when it is released on
    // the same line without having become a drag.
    private PendingToggle? _toggle;

    /// <summary>
    /// Initialises a new instance.
    /// </summary>
    public HistoryPageView()
    {
        InitializeComponent();

        // Tunnelling, and on the page rather than on the panel: Escape has to leave the diffs
        // whatever inside them has the key — the file filter box, the patch, a list — and before
        // any of them can handle it first.
        AddHandler(KeyDownEvent, OnPageKeyDown, RoutingStrategies.Tunnel);

        // Tunnelling too, so Enter reaches the search before the box itself sees the key.
        SearchBox.AddHandler(KeyDownEvent, OnSearchKeyDown, RoutingStrategies.Tunnel);

        // Bubbling, and only for keys nobody handled: the diff viewer has a Ctrl+F of its own, which
        // keeps it while the focus is in the diff.
        AddHandler(KeyDownEvent, OnFindKeyDown, RoutingStrategies.Bubble);

        // Tunnelling too, so the line's menu is rebuilt before it opens: what it offers depends on
        // things that change while the line is on screen — the host's name, read after the rows were.
        AddHandler(ContextRequestedEvent, OnContextRequested, RoutingStrategies.Tunnel);

        Resizes(GraphGrip, HistoryColumn.Graph);
        Resizes(RefsGrip, HistoryColumn.Refs);
        Resizes(AuthorGrip, HistoryColumn.Author);
        Resizes(DateGrip, HistoryColumn.Date);
        Resizes(ShaGrip, HistoryColumn.Sha);

        DetailsGrip.DragDelta += (_, e) => (DataContext as HistoryPageViewModel)?.ResizeDetailsPanel(e.Vector.X);

        // The list's own viewport is the width the header has to match, and it is known only once
        // the list has a template to find a scroll viewer in.
        CommitList.TemplateApplied += OnCommitListTemplateApplied;

        // Tunnelling, because the list handles the pointer itself: the press and the move that turn
        // into a drag have to be seen before the ListBox captures the pointer for its selection.
        AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Tunnel);
        AddHandler(PointerCaptureLostEvent, OnPointerCaptureLost, RoutingStrategies.Tunnel);

        _edgeScroll = new EdgeAutoScroll(() => _listScroll);
    }

    /// <summary>
    /// Gets the menu the last drop opened, for a test to read and to pick from.
    /// </summary>
    internal ContextMenu? DropMenu { get; private set; }

    /// <summary>Gets a value indicating whether a branch badge is being dragged.</summary>
    internal bool IsDragging => _dragging is not null;

    // ---------------------------------------------------------------- the columns

    /// <summary>
    /// Makes a header grip resize a column.
    /// </summary>
    /// <param name="grip">The grip.</param>
    /// <param name="column">The column it belongs to.</param>
    /// <remarks>
    /// A <see cref="Thumb"/> reports how far the pointer moved since the last report, which is
    /// exactly what the layout takes: it decides for itself which way that moves the column's edge,
    /// and how far it may go.
    /// </remarks>
    private void Resizes(Thumb grip, HistoryColumn column)
        => grip.DragDelta += (_, e) => (DataContext as HistoryPageViewModel)?.Columns.Resize(column, e.Vector.X);

    private void OnCommitListTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        if (_listScroll is not null)
        {
            _listScroll.ScrollChanged -= OnListScrollChanged;
            _listScroll.SizeChanged -= OnListResized;
        }

        _listScroll = e.NameScope.Find<ScrollViewer>("PART_ScrollViewer")
            ?? CommitList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();

        if (_listScroll is null)
        {
            return;
        }

        // Both, because the two ways the viewport changes are not the same event: the window being
        // resized, and the vertical scrollbar appearing when one more row than fits is loaded.
        _listScroll.ScrollChanged += OnListScrollChanged;
        _listScroll.SizeChanged += OnListResized;

        ReportViewport();
    }

    private void OnListScrollChanged(object? sender, ScrollChangedEventArgs e) => ReportViewport();

    private void OnListResized(object? sender, SizeChangedEventArgs e) => ReportViewport();

    /// <summary>
    /// Tells the columns how wide the list's viewport is, which is what the header is drawn at.
    /// </summary>
    private void ReportViewport()
    {
        if (_listScroll is not null && DataContext is HistoryPageViewModel page)
        {
            page.Columns.Viewport = _listScroll.Viewport.Width;
        }
    }

    /// <summary>
    /// Follows the page: the columns are measured against it, and the diffs opening is what moves
    /// the focus.
    /// </summary>
    /// <param name="e">The event.</param>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_page is not null)
        {
            _page.PropertyChanged -= OnPagePropertyChanged;
            _page.RowsReplacing -= OnRowsReplacing;
            _page.RowsReplaced -= OnRowsReplaced;
        }

        _page = DataContext as HistoryPageViewModel;

        if (_page is not null)
        {
            _page.PropertyChanged += OnPagePropertyChanged;
            _page.RowsReplacing += OnRowsReplacing;
            _page.RowsReplaced += OnRowsReplaced;
        }

        // Another page's columns know nothing of this list's width.
        ReportViewport();
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // On the window rather than on this page: F11 is heard wherever the focus is — on nothing too,
        // where a freshly shown window leaves it (FEATURE-272A).
        _window = TopLevel.GetTopLevel(this);
        _window?.AddHandler(KeyDownEvent, OnFullscreenKeyDown, RoutingStrategies.Tunnel);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _window?.RemoveHandler(KeyDownEvent, OnFullscreenKeyDown);
        _window = null;

        base.OnDetachedFromVisualTree(e);
    }

    // ---------------------------------------------------------------- keeping the reader's place

    /// <summary>
    /// Remembers where the list was scrolled to before a refresh replaces its rows.
    /// </summary>
    private void OnRowsReplacing(object? sender, EventArgs e) => _offsetBeforeReplace = _listScroll?.Offset;

    /// <summary>
    /// Puts the list back where it was once the new rows are in. Posted, because the rows are measured
    /// in the layout pass that follows, and an offset past what has been measured is clamped away.
    /// </summary>
    private void OnRowsReplaced(object? sender, EventArgs e)
    {
        if (_offsetBeforeReplace is not { } offset)
        {
            return;
        }

        _offsetBeforeReplace = null;

        Dispatcher.UIThread.Post(
            () =>
            {
                if (_listScroll is not null)
                {
                    _listScroll.Offset = offset;
                }
            },
            DispatcherPriority.Loaded);
    }

    // ---------------------------------------------------------------- leaving the diffs

    private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HistoryPageViewModel.IsDiffViewOpen) or null)
        {
            MoveFocus(_page?.IsDiffViewOpen ?? false);
        }

        if (e.PropertyName is nameof(HistoryPageViewModel.IsSearchBarOpen))
        {
            MoveSearchFocus(_page?.IsSearchBarOpen ?? false);
        }

        if (e.PropertyName is nameof(HistoryPageViewModel.IsFullscreen))
        {
            MoveFullscreenFocus(_page?.IsFullscreen ?? false);
        }
    }

    /// <summary>
    /// Keeps the focus inside the page when fullscreen starts or ends, so the next key — Escape, F11,
    /// an arrow in the files — reaches it (FEATURE-272A).
    /// </summary>
    /// <param name="isOn">Whether the page is in fullscreen now.</param>
    /// <remarks>
    /// Going fullscreen hides the command bar and the search bar: a focus there, or on nothing, goes to
    /// the diff area. A focus already in the panel or the diff stays where it is. Leaving it, a focus
    /// left on what is now hidden — the diff area when no diff was open, a back button gone with it —
    /// goes to the diff area if it is still up, else to the graph. Posted, as <see cref="MoveFocus"/>
    /// is: what is shown changes with the layout pass after this notification.
    /// </remarks>
    private void MoveFullscreenFocus(bool isOn)
        => Dispatcher.UIThread.Post(() =>
        {
            IInputElement? focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            Visual? shown = focused is Visual { IsEffectivelyVisible: true } visual && this.IsVisualAncestorOf(visual) ? visual : null;

            if (isOn)
            {
                bool inAPane = shown is not null
                    && (DetailsPanel.IsVisualAncestorOf(shown) || ReferenceEquals(shown, DiffPage) || DiffPage.IsVisualAncestorOf(shown));

                if (!inAPane && DiffPage.IsVisible)
                {
                    DiffPage.Focus();
                }

                return;
            }

            if (shown is not null)
            {
                return;
            }

            if (DiffPage.IsVisible)
            {
                DiffPage.Focus();
            }
            else if (CommitList.IsVisible)
            {
                FocusTheGraph();
            }
        });

    /// <summary>
    /// Turns fullscreen on and off on F11, while a line is selected and no dialog is asking a question
    /// over the page (FEATURE-272A).
    /// </summary>
    /// <param name="sender">The window.</param>
    /// <param name="e">The key.</param>
    private void OnFullscreenKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.F11
            || e.KeyModifiers != KeyModifiers.None
            || _page is not { } page
            || !IsEffectivelyVisible
            || this.IsBehindOpenDialog
            || !page.ToggleFullscreenCommand.CanExecute(null))
        {
            return;
        }

        page.ToggleFullscreenCommand.Execute(null);
        e.Handled = true;
    }

    /// <summary>
    /// Puts the caret in the search box when the search bar is shown, and gives the focus back to the
    /// diffs or the graph when it is put away from inside it.
    /// </summary>
    /// <param name="isOpen">Whether the bar is shown.</param>
    /// <remarks>
    /// Shown from the toggle or from Ctrl+F, the bar is there to be typed in. Put away while the focus
    /// is in it, the focus would be left on nothing; put away from the toggle, the focus stays on the
    /// toggle. Posted, as <see cref="MoveFocus"/> is: the bar is shown or hidden by the layout pass
    /// after this notification.
    /// </remarks>
    private void MoveSearchFocus(bool isOpen)
        => Dispatcher.UIThread.Post(() =>
        {
            if (isOpen)
            {
                if (SearchBar.IsVisible)
                {
                    SearchBox.Focus(NavigationMethod.Tab);
                    SearchBox.SelectAll();
                }

                return;
            }

            // Hiding the bar may already have taken the focus off the box, before this page heard of
            // it: whether it was inside is read from where the focus is now — nowhere, or still in
            // the hidden bar.
            IInputElement? focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

            if (focused is not null && !(focused is Visual visual && SearchBar.IsVisualAncestorOf(visual)))
            {
                return;
            }

            if (_page is { IsDiffViewOpen: true })
            {
                MoveFocus(true);
            }
            else if (CommitList.IsVisible)
            {
                FocusTheGraph();
            }
        });

    /// <summary>
    /// Gives the focus to the graph: to the selected line, else the first one shown. The list itself
    /// takes no focus — its lines do — so focusing it would leave the focus on nothing, where no key
    /// reaches this page.
    /// </summary>
    private void FocusTheGraph()
    {
        Control? line = _page?.SelectedRow is { } selected ? CommitList.ContainerFromItem(selected) : null;
        line ??= CommitList.GetRealizedContainers().FirstOrDefault();

        if (line is not null)
        {
            line.Focus(NavigationMethod.Directional);
        }
    }

    /// <summary>
    /// Shows the search bar on Ctrl+F, with the caret in its box — or puts the caret back in the box
    /// when the bar is already shown.
    /// </summary>
    /// <param name="sender">The page.</param>
    /// <param name="e">The key.</param>
    private void OnFindKeyDown(object? sender, KeyEventArgs e)
    {
        // In fullscreen the graph's search bar is hidden: Ctrl+F is the diff viewer's alone there.
        if (e.Key != Key.F || e.KeyModifiers != KeyModifiers.Control || _page is null || _page.IsFullscreen)
        {
            return;
        }

        if (_page.IsSearchBarOpen)
        {
            SearchBox.Focus(NavigationMethod.Tab);
            SearchBox.SelectAll();
        }
        else
        {
            _page.IsSearchBarOpen = true;
        }

        e.Handled = true;
    }

    /// <summary>
    /// Puts the focus where the keys should go: into the diffs while they are up, and back on the
    /// graph when they are not.
    /// </summary>
    /// <param name="isOpen">Whether the diffs are on screen.</param>
    /// <remarks>
    /// This is what makes Escape work on the first press. A key event is routed to whatever has
    /// focus; with the focus still on the list — or nowhere at all, which is where a freshly shown
    /// window leaves it — the route never passes through this page, and the key reached nothing
    /// until the reader happened to click inside the diffs first. The list is also under the diffs
    /// now, and its arrow keys would move the selection nobody can see.
    ///
    /// A diff opened from the details panel leaves the focus in the panel: the panel is on this
    /// page, so Escape still passes through it, and its arrow keys are how the reader goes from one
    /// file's diff to the next.
    ///
    /// Posted rather than called: the panel is collapsed until the layout pass that follows this
    /// notification, and a control that is not visible cannot take the focus.
    /// </remarks>
    private void MoveFocus(bool isOpen)
        => Dispatcher.UIThread.Post(() =>
        {
            if (isOpen && DiffPage.IsVisible)
            {
                if (!DetailsPanel.IsKeyboardFocusWithin)
                {
                    DiffPage.Focus();
                }

                return;
            }

            // In fullscreen the diff area stays up with no diff open (FEATURE-272A): a focus that was in
            // the diff goes to the area itself, so Escape still reaches the page.
            if (!isOpen && DiffPage.IsVisible)
            {
                if (!DetailsPanel.IsKeyboardFocusWithin)
                {
                    DiffPage.Focus();
                }

                return;
            }

            if (!isOpen && !DiffPage.IsVisible && CommitList.IsVisible)
            {
                CommitList.Focus();
            }
        });

    /// <summary>
    /// Clears the search on Escape while the search box has the focus, puts the search bar away when
    /// the box is already empty, and leaves the diffs on Escape otherwise.
    /// </summary>
    /// <param name="sender">The page.</param>
    /// <param name="e">The key.</param>
    /// <remarks>
    /// Handled here so that nothing below can claim the key first — the search box's own handler
    /// included, which would see it only after the diffs had gone. The search comes first: the bar is
    /// not under the diffs, and with the focus in the box the reader is in the box. Each Escape backs
    /// out of one thing: the text, then the bar (the focus going back to the diffs or the graph), then
    /// fullscreen (FEATURE-272A), then the diffs.
    ///
    /// The diffs are left only while they are on screen: Escape on the graph itself belongs to
    /// whatever the reader is using — a context menu, a tooltip, the shell.
    /// </remarks>
    private void OnPageKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        // A drag that brings no platform session has to bring its own way out.
        if (_dragging is not null)
        {
            StopDragging();
            e.Handled = true;
            return;
        }

        // A file list's filter box answers Escape itself — its text, then the box (FEATURE-8F0A) — so
        // it reaches the box rather than leaving the diffs from under it.
        if (ChangedFilesPanelView.IsInFilterBox(e.Source))
        {
            return;
        }

        // As the clear button does. The focus stays in the box, so the next search is typed at once.
        if (SearchBox.IsKeyboardFocusWithin && _page?.ClearSearchCommand is { } clear && clear.CanExecute(null))
        {
            clear.Execute(null);
            e.Handled = true;
            return;
        }

        // Nothing left to clear: the bar goes, as the toggle would put it away.
        if (SearchBox.IsKeyboardFocusWithin && _page is { IsSearchBarOpen: true } searching)
        {
            searching.IsSearchBarOpen = false;
            e.Handled = true;
            return;
        }

        if (_page is not { } page || !(page.IsFullscreen || page.IsDiffViewOpen))
        {
            return;
        }

        // The commit details dialog is opened from inside the diffs, and a dialog does not take the
        // focus: its Escape would otherwise put the diffs away under it.
        if (this.IsBehindOpenDialog)
        {
            return;
        }

        // Fullscreen first, the diff staying open: the next Escape puts it away.
        if (page.IsFullscreen)
        {
            page.IsFullscreen = false;
            e.Handled = true;
            return;
        }

        page.IsDiffViewOpen = false;
        e.Handled = true;
    }

    /// <summary>
    /// Goes to the next match on Enter, and to the previous one on Shift+Enter, as every find bar does.
    /// </summary>
    /// <param name="sender">The search box.</param>
    /// <param name="e">The key.</param>
    /// <remarks>
    /// The focus stays in the box, so the next press goes to the next match.
    /// </remarks>
    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _page is null)
        {
            return;
        }

        RelayCommand command = e.KeyModifiers.HasFlag(KeyModifiers.Shift)
            ? _page.PreviousMatchCommand
            : _page.NextMatchCommand;

        if (command.CanExecute(null))
        {
            command.Execute(null);
        }

        e.Handled = true;
    }

    // ---------------------------------------------------------------- dragging a branch onto another

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _pending = null;
        _toggle = null;

        bool left = e.GetCurrentPoint(this).Properties.IsLeftButtonPressed;

        // A double-click on a branch badge checks that branch out, as GitKraken does — through the
        // badge's own "Check out", so a remote one asks what its menu would.
        if (left && e.ClickCount == 2 && BadgeAt(e.Source)?.DataContext is HistoryBranchViewModel badge)
        {
            CheckOut(badge);
            return;
        }

        // The second press of a double-click is neither a drag nor a toggle: a double-click on a line
        // leaves it selected, however the first press found it.
        if (e.ClickCount != 1 || !left)
        {
            return;
        }

        // The list selects a line on the press, and leaves a selected line selected: letting go of
        // it is the page's, once the press is known to be a click.
        if (e.KeyModifiers == KeyModifiers.None
            && RowAt(e.Source) is { } row
            && ReferenceEquals(row, _page?.SelectedRow))
        {
            _toggle = new PendingToggle(row, e.GetPosition(this));
        }

        if (BadgeAt(e.Source)?.DataContext is not HistoryBranchViewModel branch)
        {
            return;
        }

        _pending = new PendingBadgeDrag(branch, e.GetPosition(this));
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        // A press that travels is a drag — of a badge, or of nothing — and not a click.
        if (_toggle is { } toggle && BranchDragGesture.IsDrag(toggle.Origin, e.GetPosition(this)))
        {
            _toggle = null;
        }

        if (_dragging is not null)
        {
            Steer(e);
            return;
        }

        if (_pending is not { } pending)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _pending = null;
            return;
        }

        if (!BranchDragGesture.IsDrag(pending.Origin, e.GetPosition(this)))
        {
            return;
        }

        _pending = null;
        _dragging = pending.Branch;
        _listCursor = CommitList.Cursor;

        // The capture makes the rest of the gesture the page's: every move and the release that ends
        // it are reported here, wherever the pointer goes.
        _captured = e.Pointer;
        _captured.Capture(CommitList);

        Steer(e);
    }

    private void Steer(PointerEventArgs e)
    {
        e.Handled = true;

        CommitList.Cursor = BranchDragGesture.CursorFor(
            BranchDragGesture.IsOverTheList(e.GetPosition(CommitList), CommitList.Bounds.Size)) is not null
                ? Carrying
                : _listCursor;

        RefBadge? badge = BadgeUnder(e);

        Highlight(DropFor(badge) is not null ? badge : null);
        _edgeScroll.Follow(e);
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _pending = null;

        PendingToggle? toggle = _toggle;
        _toggle = null;

        if (_dragging is null)
        {
            if (toggle is not null
                && e.InitialPressMouseButton == MouseButton.Left
                && ReferenceEquals(RowUnder(e), toggle.Row))
            {
                LetGoOf(toggle.Row);
            }

            return;
        }

        RefBadge? badge = BadgeUnder(e);
        HistoryBranchDrop? drop = DropFor(badge);

        StopDragging();

        e.Handled = true;

        if (drop is not null && badge is not null)
        {
            Offer(drop, badge);
        }
    }

    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _pending = null;

        if (_dragging is null)
        {
            return;
        }

        // Whoever took the capture owns that pointer now: releasing it here would take it back.
        _captured = null;

        StopDragging();
    }

    private void StopDragging()
    {
        _dragging = null;

        Highlight(null);
        _edgeScroll.Stop();

        CommitList.Cursor = _listCursor;
        _listCursor = null;

        IPointer? pointer = _captured;
        _captured = null;
        pointer?.Capture(null);
    }

    private void Offer(HistoryBranchDrop drop, Control target)
    {
        HistoryPageViewModel? page = DataContext as HistoryPageViewModel;

        DropMenu = new ContextMenu
        {
            Placement = PlacementMode.Pointer,
            ItemsSource = new object[]
            {
                new MenuItem
                {
                    Header = drop.MergeHeader,
                    Command = page?.MergeDropCommand,
                    CommandParameter = drop,
                    Icon = MenuIcon(PhosphorIcon.GitMerge),
                },
                new MenuItem
                {
                    Header = drop.FastForwardHeader,
                    Command = page?.FastForwardDropCommand,
                    CommandParameter = drop,
                    Icon = MenuIcon(PhosphorIcon.FastForward),
                },
            },
        };

        DropMenu.Open(target);
    }

    /// <summary>
    /// A menu item's glyph, as the menus written in XAML draw theirs.
    /// </summary>
    internal static Enigma.Icons.Avalonia.Icon MenuIcon(PhosphorIcon kind)
    {
        Enigma.Icons.Avalonia.Icon icon = new() { Kind = kind };
        icon.Classes.Add("menu");

        return icon;
    }

    private HistoryBranchDrop? DropFor(RefBadge? badge)
    {
        if (_dragging is not { } source || badge?.DataContext is not HistoryBranchViewModel target)
        {
            return null;
        }

        HistoryBranchDrop drop = new(source, target);

        return drop.CanDrop ? drop : null;
    }

    private RefBadge? BadgeUnder(PointerEventArgs e)
    {
        Point point = e.GetPosition(CommitList);

        return BranchDragGesture.IsOverTheList(point, CommitList.Bounds.Size)
            ? BadgeAt(CommitList.InputHitTest(point))
            : null;
    }

    private static RefBadge? BadgeAt(object? source)
        => source is Visual visual
            ? visual.GetSelfAndVisualAncestors()
                .OfType<RefBadge>()
                .FirstOrDefault(badge => badge.DataContext is HistoryBranchViewModel)
            : null;

    private void Highlight(RefBadge? badge)
    {
        if (ReferenceEquals(_highlighted, badge))
        {
            return;
        }

        _highlighted?.Classes.Set("droptarget", false);
        _highlighted = badge;
        _highlighted?.Classes.Set("droptarget", true);
    }

    /// <summary>
    /// Checks out the branch a double-click landed on, unless it is the one checked out.
    /// </summary>
    /// <param name="branch">The badge's branch: the local one, for a branch drawn with its upstream.</param>
    /// <remarks>
    /// Posted, as letting go of a line is: the list finishes with the press first, and the checkout's
    /// question — or the reload after it — does not land in the middle of the gesture.
    /// </remarks>
    private static void CheckOut(HistoryBranchViewModel branch)
        => Dispatcher.UIThread.Post(() =>
        {
            if (branch.Commands.Checkout.CanExecute(branch))
            {
                branch.Commands.Checkout.Execute(branch);
            }
        });

    private sealed record PendingBadgeDrag(HistoryBranchViewModel Branch, Point Origin);

    private sealed record PendingToggle(CommitRowViewModel Row, Point Origin);

    // ---------------------------------------------------------------- the lines are toggles

    /// <summary>
    /// Lets go of the selected line a click landed on, which closes the details panel.
    /// </summary>
    /// <param name="row">The line.</param>
    /// <remarks>
    /// Posted, so the list has finished with the release before the selection moves: a selection
    /// taken away while the list is still handling the gesture could be handed straight back.
    /// </remarks>
    private void LetGoOf(CommitRowViewModel row)
        => Dispatcher.UIThread.Post(() =>
        {
            if (_page is { } page && ReferenceEquals(page.SelectedRow, row))
            {
                page.ToggleSelection(row);
            }
        });

    /// <summary>
    /// The line under the pointer, wherever the pointer was captured.
    /// </summary>
    private CommitRowViewModel? RowUnder(PointerEventArgs e)
    {
        Point point = e.GetPosition(CommitList);

        return BranchDragGesture.IsOverTheList(point, CommitList.Bounds.Size)
            ? RowAt(CommitList.InputHitTest(point))
            : null;
    }

    private static CommitRowViewModel? RowAt(object? source)
        => source is Visual visual
            ? visual.GetSelfAndVisualAncestors()
                .OfType<Control>()
                .FirstOrDefault(control => control.DataContext is CommitRowViewModel)?.DataContext as CommitRowViewModel
            : null;

    /// <summary>
    /// Asks the line under a right-click to rebuild its menu before the menu opens.
    /// </summary>
    /// <remarks>
    /// A branch or a tag badge opens its own menu instead, with the badge's items only: the line's —
    /// create a branch or a tag here, reset, revert, copy the hash — are about the commit, and stay on
    /// the line's menu (FEATURE-83E5).
    /// </remarks>
    /// <param name="sender">The page.</param>
    /// <param name="e">The request, which is left for the menu to handle.</param>
    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.Source is Visual source
            && source.GetSelfAndVisualAncestors().OfType<Control>().FirstOrDefault(control => control.DataContext is CommitRowViewModel)
                is { DataContext: CommitRowViewModel row })
        {
            row.RefreshMenu();
        }
    }
}
