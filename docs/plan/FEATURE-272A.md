# FEATURE-272A — Near-fullscreen diffs and panel

**Status:** IN PROGRESS
**Type:** FEATURE
**Branch:** one per phase, see below
**Run:** feature/2026-12-07-fullscreen-diffs-panel

## Objective

On the history page, a **fullscreen mode** for the diff and the details panel beside it — for a
commit's files and for the uncommitted line's working tree alike. The diff and the panel take the
whole window: the window's repository strip, its bands and the navigation rail step aside, as do the
page's command bar and search bar. A **shortcut (F11)** turns it on and off; **Escape** or the
panel's **top-right close button** leaves it.

## Context & constraints

- **The page** (`Views/Pages/HistoryPageView.axaml`): `PageRoot` (a `DockPanel`) holds `CommandBar`
  and `SearchBar` (top), `DetailsPanel` (right, `Width="{Binding DetailsPanelWidth}"`, visible while
  `IsDetailsPanelOpen`) and `HistoryArea`, whose last child `DiffPage` is drawn opaque over the graph
  while `IsDiffViewOpen`. `DiffPage` holds a header (`LeaveDiffView` ← back, `ShowCommitDetails`,
  `DiffSubject`) and `DiffViewerView`.
- **The details header** (`DetailsHeader`): `DetailsSubject` / `DetailsDate`, then
  `DetailsCommitDetails` and `CloseDetailsPanel` (`X`, "Close the panel", automation name "Close the
  details panel" — pinned by `HistoryPageTests`). `CloseDetailsPanelCommand` lets go of the line
  (`SelectedRow = null`).
- **The view model** (`HistoryPageViewModel`): `DetailsRow` drives `IsDetailsPanelOpen`,
  `HasDetailsCommit`, `IsWorkingTreeShown`. `IsDiffViewOpen = true` selects the first file when none
  is (also as files arrive); `false` lets go of the file. `CloseDiffViewCommand` clears it. Automatic
  refreshes are deferred while `IsDiffViewOpen` (`_refreshPending`) and keep `DetailsRow` through an
  in-place reload (`_keepingPlace`). The page has `OnAppearingAsync`, no `OnDisappearingAsync`.
- **Keys** (`HistoryPageView.axaml.cs`): `OnPageKeyDown` (tunnel, on the page) answers Escape — a drag,
  then a file list's filter box (`ChangedFilesPanelView.IsInFilterBox`), then the search box, then
  (unless `IsBehindOpenDialog`) the diffs. `OnFindKeyDown` (bubble) opens the search bar on Ctrl+F.
  `MoveFocus` puts the focus in `DiffPage` when the diffs open (unless the details panel has it) and
  on the list when they close. `RepositoriesPageView` attaches a key handler to its window
  (`_window?.AddHandler(KeyDownEvent, …, RoutingStrategies.Tunnel)`) — the precedent for a
  window-wide key.
- **The window** (`Views/MainWindow.axaml`): a `DockPanel` with `RepositoryStrip` and four bands
  (operation, `SignInNoticeBand`, `SubmoduleNoticeBand`, `SubmoduleDetachedBand`) docked top,
  `NavigationRail` docked left, the page's `ContentControl`; the dialog hosts and `HostInfoBar` above
  it in the root `Panel`. `InfoBarPlacement` sizes and offsets the info bar from the rail's width.
  `MainWindowViewModel` already receives `HistoryPageViewModel` (`_history`).
- **No reparenting.** Moving the panel or the diff into another host would detach the text editor
  and lose the focus, the scroll and the page's name scope; everything here is layout bound to
  state.
- **Icons:** Phosphor `CornersOut` / `CornersIn` exist in `Enigma.Icons.Phosphor` 1.0.0.
- **Tests:** headless xUnit v3 (`HeadlessAvaloniaFixture`, `TestServices`); `FileFilterTests` and
  `HistoryCommandBarTests` show how to show the page alone or inside the real `MainWindow`.

## PHASE01 — Fullscreen mode on the history page

**Status:** DONE
**Branch:** `feature/feature-272a-phase01-fullscreen-page`

### Steps

1. `HistoryPageViewModel`:
   - `IsFullscreen` (bool). Setting it to `true` is refused (stays `false`) while no line is selected
     (`!IsDetailsPanelOpen`); turning it on with no diff open sets `IsDiffViewOpen = true` (the first
     file, as the row's *Show changes* does).
   - `IsDiffAreaShown => IsDiffViewOpen || IsFullscreen`, notified when either changes.
   - `ToggleFullscreenCommand` (`RelayCommand`), executable while `IsDetailsPanelOpen || IsFullscreen`,
     re-notified when `DetailsRow` changes.
   - `DetailsRow` becoming `null` ends fullscreen. `OnDisappearingAsync` (new override) ends it.
   - `CloseDetailsPanelCommand`: in fullscreen it leaves fullscreen and keeps the line; otherwise as
     today.
   - `CloseDiffViewCommand` ("Back to the history"): leaves fullscreen too, then closes the diff.
   - Texts that follow the mode: `CloseDetailsPanelTip` ("Close the panel" / "Leave fullscreen
     (Esc)"), `CloseDetailsPanelName` ("Close the details panel" / "Leave fullscreen"),
     `FullscreenTip` ("Fullscreen (F11)" / "Leave fullscreen (F11)").
2. `HistoryPageView.axaml`:
   - `CommandBar` and `SearchBar` hidden while `IsFullscreen` (the search bar keeps its own
     `IsSearchBarOpen`, and is back when fullscreen ends).
   - `DiffPage` visible while `IsDiffAreaShown`. Inside, the header and the viewer while
     `IsDiffViewOpen`; otherwise an `EmptyState` (`Name="FullscreenEmpty"`, icon `FileText`, "Pick a
     file in the panel to see its changes").
   - `DetailsHeader`: a `ToggleButton` `Name="ToggleFullscreen"` (toolbar look) before
     `CloseDetailsPanel`, bound two-way to `IsFullscreen`, `CornersOut` icon (`CornersIn` while on),
     tooltip and automation name from the view model. `CloseDetailsPanel` takes its tooltip and
     automation name from the view model.
3. Tests:
   - view model: on/off; refused with no line; entering opens the first file's diff; the close button
     leaves fullscreen and keeps the line, then closes the panel as today; the back button leaves
     both; losing the line and the page disappearing end it; `IsDiffAreaShown` with the diff closed;
     the command's can-execute follows the line.
   - headless, for a commit and for the uncommitted line: the toggle hides the command bar and the
     search bar (even when the search bar was open), the diff page covers the graph and the details
     panel stays beside it; with the diff closed the empty state shows; leaving brings the bars back
     with the diff still open; the close button's tooltip/automation name follow the mode.

### Acceptance criteria

- With a line selected, the panel's fullscreen toggle shows only the diff (or the empty state) and the
  panel on the page; the panel's ✕ leaves fullscreen without closing the panel; ← leaves both.
- Works for a commit's files and for the working tree.
- Zero new warnings; the whole suite green against the run's baseline.

## PHASE02 — F11 toggles, Escape leaves

**Status:** TODO
**Branch:** `feature/feature-272a-phase02-fullscreen-keys`

### Steps

1. `HistoryPageView.axaml.cs`, F11: a tunnelling `KeyDown` handler on the page's window, attached when
   the page is attached to a visual tree and detached when it leaves it (as `RepositoriesPageView`
   does). F11 with no modifier, while the page is effectively visible and no content dialog is open,
   runs `ToggleFullscreenCommand` when it can execute, and is handled; otherwise it is left alone.
2. `OnPageKeyDown`, Escape: after the drag, the filter box and the search box, and after
   `IsBehindOpenDialog`, a fullscreen page leaves fullscreen (handled) — before the diffs. The diff
   stays open; the next Escape closes it as today.
3. Ctrl+F (`OnFindKeyDown`) is left alone in fullscreen: the graph's search bar is hidden there. The
   diff viewer's own Ctrl+F is unchanged.
4. Focus: on entering, a focus not inside `DetailsPanel` or `DiffPage` (the command bar or the
   search box, now hidden, or nothing) goes to `DiffPage`. In fullscreen, the diff closing (the file
   let go of) leaves the focus on `DiffPage` (the empty state), so Escape still reaches the page. On
   leaving, a focus left on nothing (a hidden `DiffPage`) goes to the graph. Posted, as `MoveFocus` is.
5. Tests (headless): F11 turns fullscreen on and off, for a commit and for the working tree; F11 does
   nothing with no line selected and while a dialog is open; Escape leaves fullscreen with the diff
   open, and a second Escape closes the diff; Escape in an open filter box clears it, then closes it,
   then leaves fullscreen; F11 with the focus on a command-bar button (or in the search box) leaves
   the focus inside the page; Ctrl+F in fullscreen does not open the search bar.

### Acceptance criteria

- F11 toggles fullscreen whenever a line is selected; Escape leaves it, one step at a time with the
  filter box and dialogs keeping their own Escape.
- After every toggle the focus is inside the page, so the next key reaches it.
- Zero new warnings; the whole suite green against the run's baseline.

## PHASE03 — The window's chrome steps aside

**Status:** TODO
**Branch:** `feature/feature-272a-phase03-fullscreen-window`

### Steps

1. `MainWindowViewModel.IsFullscreen`: `_history.IsFullscreen`, raised when the history's changes.
2. `MainWindow.axaml`: `RepositoryStrip` and the four bands move into one top-docked vertical
   `StackPanel` (`Name="WindowBands"`), hidden while `IsFullscreen`; every band keeps its name and its
   own visibility binding. `NavigationRail` is hidden while `IsFullscreen`.
3. `InfoBarPlacement` / `MainWindow.axaml.cs`: the info bar's width and offset use a rail width of 0
   while the rail is hidden, and are placed again when fullscreen changes.
4. `README.md`: one line in the features list, after the diff bullets — the fullscreen toggle in the
   details panel's header, F11, Escape or ✕ to leave.
5. Tests (headless, the real `MainWindow`): fullscreen hides the strip, the bands (a visible operation
   band included) and the rail, and the page fills the window's width and height; leaving brings
   them back; the info bar starts at the window's left edge in fullscreen and right of the rail
   otherwise.

### Acceptance criteria

- In fullscreen the diff and the details panel fill the whole window; everything returns when it ends.
- README mentions the mode and its shortcut.
- Zero new warnings; the whole suite green against the run's baseline.

## Out of scope

- OS-level fullscreen of the window (the title bar and the task bar stay).
- Remembering fullscreen between sessions or between lines; a setting for it.
- Rebinding the shortcut; a shortcut list or help page.
- A wider maximum for the details panel in fullscreen.
- Fullscreen for the conflict page or the tool dialogs.

## Decisions taken autonomously

| Question | Chosen | Why | Alternatives rejected |
|---|---|---|---|
| What "near fullscreen" is | The diff and the details panel fill the window's client area: the window's strip, bands and rail and the page's command bar and search bar are hidden | Every pixel goes to the diff and the files; "near" — the window's own title bar stays, unlike OS fullscreen | A dimmed lightbox inset over the window (needs the panel and the diff reparented into a window layer, below the dialogs); OS fullscreen of the window (not asked, and hides the title bar) |
| How it is built | Visibility bindings on one `IsFullscreen` state; nothing reparented or duplicated | The text editor, the focus, the scroll and the names stay where they are; headless-testable | Moving the controls into an overlay host; a second view bound to the same view models (two editors, two selections) |
| Which shortcut | **F11** | The de-facto fullscreen key; free in the app, in AvaloniaEdit and on the targeted Windows and Linux desktops | Ctrl+Shift+F (find in files elsewhere); Ctrl+M; Ctrl+Shift+F12 (JetBrains' maximise, hard to reach) |
| Where F11 is heard | The page's window, tunnelling, while the page is shown and no dialog is open | It works wherever the focus is — even on nothing, where a freshly shown window leaves it | The page only (dead while the focus is outside it) |
| What Escape does in fullscreen | Leaves fullscreen and keeps the diff open; the filter box and dialogs keep their Escape first | The page's rule: each Escape backs out of one thing | Closing the diff and fullscreen at once |
| The panel's ✕ in fullscreen | Leaves fullscreen and keeps the line; its tooltip and automation name say so | The request names it as the way out; closing the panel would also end fullscreen with the line lost | Hiding the ✕ in fullscreen |
| The diff header's ← in fullscreen | Leaves fullscreen and closes the diff | It says "Back to the history"; the graph is the history | Closing only the diff, staying in fullscreen |
| Entering with no diff open | Opens the first file's diff, as *Show changes* does | The mode is for reading diffs; no extra click | Entering on an empty diff area |
| The diff closing in fullscreen | Fullscreen stays, with an empty state | Letting go of a file to pick another must not throw the reader out | Ending fullscreen with the diff |
| What ends fullscreen on its own | The line lost (`DetailsRow` null) and the page disappearing | Nothing left to show; another page must get its chrome back | Keeping it on with an empty panel |
| Where the toggle is | A toggle button in the details header, before ✕ (`CornersOut` / `CornersIn`) | The header is there for commits and the working tree, with or without a diff; next to the ✕ that leaves it | A button in the diff header (absent while no diff is open) |
| The warning bands in fullscreen | Hidden with the rest, back on leaving | The mode is temporary and asked for; they stay true and return untouched | Keeping the bands (costs the height the mode is for) |
| Ctrl+F in fullscreen | Ignored by the page (the diff viewer's own Ctrl+F still works) | The graph's search bar is hidden there | Opening a hidden bar |
| Refreshes in fullscreen | Unchanged: deferred while a diff is open, kept in place otherwise | The in-place reload keeps `DetailsRow`, so fullscreen survives it | A new deferral rule for fullscreen |
| Documentation | One README feature line in PHASE03 | The README lists features and their shortcuts (Ctrl+F, Ctrl+Enter) | No mention; a shortcut page |
