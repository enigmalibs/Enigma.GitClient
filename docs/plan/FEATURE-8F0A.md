# FEATURE-8F0A — Right panel and history date polish

**Status:** IN PROGRESS
**Type:** FEATURE
**Branch:** one per phase, see below
**Run:** feature/2026-12-06-right-panel-and-history

## Objective

Three improvements to the history page:

1. **The uncommitted files** (the details panel for the uncommitted line): each half — not staged,
   staged — has three rows above its list today: the half's own bar (title, discard all, stash all,
   stage/unstage all), the list's bar (file count, expand/collapse, list/tree) and the filter box. On
   some screens that leaves the lists too little height. All the buttons go on **one row**, and the
   filter box appears only when a new **filter** button asks for it.
2. **A commit's files** (the details panel for a commit): the commit's **date and time** appear in the
   panel's header, under the commit's subject.
3. **The history list**: with the relative dates ("3 hours ago"), the line under the pointer shows the
   **date and time** instead, and goes back to the age when the pointer leaves.

## Context & constraints

- **One file-list control, three uses.** `Views/Panels/ChangedFilesPanelView.axaml` (bound to
  `ChangedFilesPanelViewModel`) is the commit's file list (`DetailsFiles` in `HistoryPageView.axaml`)
  and both halves of `WorkingTreePanelView.axaml` (`UnstagedFiles`, `StagedFiles`). Its header has the
  summary (`Summary`: "3 files, +12 −4"), expand/collapse (tree mode only), list/tree segments. Below
  it is the filter `TextBox` bound to `SearchText`. `ClearSearchCommand` already exists.
- **The halves' own bars** are in `WorkingTreePanelView.axaml`: "Not staged" + `DiscardAll` (danger) +
  `StashAll` + `StageAll` (icon + "Stage all"); "Staged" + `UnstageAll` (icon + "Unstage all"). The
  commands are `WorkingTreePanelViewModel`'s.
- **Width budget.** The details panel is 380 px by default (280–720, a 4 px grip). A toolbar button is
  32 px wide (18 px icon, padding 6,5), a segment 30 px. The not-staged half in tree mode carries
  eight buttons.
- **Escape on the page.** `HistoryPageView.OnPageKeyDown` handles Escape while tunnelling: it clears
  and closes the history's search bar, then leaves the diffs. A key in a file list's box reaches the
  page's handler first.
- **Dates.** `Formatting/RelativeTime.cs`: `Format` (the age) and `FormatAbsolute`
  ("dddd d MMMM yyyy 'at' HH:mm:ss", current culture). `CommitRowViewModel` builds `RelativeDate`,
  `AbsoluteDate`, `ShowsAbsoluteDate` (the *Date display* preference), `DateText` and `DateTooltip`
  from the author date. The history's date column is 110 px wide by default (`HistoryColumnLayout`).
- **The details header** (`DetailsHeader` in `HistoryPageView.axaml`): `DetailsSubject` bound to
  `DetailsRow.Subject`, then the commit-details and close buttons. `HasDetailsCommit` is false for the
  uncommitted line.
- **Tests pinned to today's layout:** `WorkingTreePanelTests` finds the `DiscardAll` button by name;
  `FolderLineTests` uses `ExpandAll` / `CollapseAll`; `ChangedFilesPanelTests` and
  `FileListToggleTests` set `SearchText` directly.

## PHASE01 — Filter files behind a toggle

**Status:** DONE
**Branch:** `feature/feature-8f0a-phase01-filter-toggle`

### Steps

1. `ChangedFilesPanelViewModel.IsFilterOpen` (observable, `false` by default); setting it to `false`
   clears `SearchText`, so a hidden filter never hides a file.
2. `ChangedFilesPanelView.axaml`, the header: a `ToggleButton` (`Name="ToggleFilter"`, segment look,
   `FunnelSimple` icon at the toolbar size) bound two-way to `IsFilterOpen`, before expand/collapse,
   with a tooltip and an automation name. The filter row (`Name="FilterRow"`) is visible only while
   `IsFilterOpen`; the box is `Name="FilterBox"`.
3. `ChangedFilesPanelView.axaml.cs`:
   - opening puts the caret in the box (posted, after the layout shows it);
   - Escape in the box clears the text when there is some, otherwise closes the filter and gives the
     focus to the toggle.
4. `HistoryPageView.OnPageKeyDown`: an Escape whose source is inside a file list's filter box is left
   to that box, before the search bar and the diffs. Each Escape backs out of one thing: the text, then
   the box, then the diffs.
5. Tests (headless): the filter is closed by default and the box hidden; the toggle opens it and focuses
   the box; closing clears the text and every file is back; Escape clears, then closes; with the diffs
   open, Escape in the box leaves the diffs open until the box is closed; the same holds for both
   halves of the working tree.

### Acceptance criteria

- Every file list (a commit's, not staged, staged) shows no filter box until its filter button is on;
  turning it off clears the filter.
- Escape in the box clears, then closes it, without leaving the diffs.
- Zero new warnings; the whole suite green against the run's baseline.

## PHASE02 — One toolbar row per file list

**Status:** TODO
**Branch:** `feature/feature-8f0a-phase02-one-toolbar-row`

### Steps

1. `ChangedFilesPanelView`: two styled properties, both `null` by default:
   - `Title` (`string?`): drawn before the summary, semibold;
   - `Tools` (`object?`): content placed at the right end of the header row, after a separator.
2. The header row: on the left, the title and the summary on one line. The summary trims first, then the
   title, and the tooltip says both. Then the filter toggle, expand/collapse (tree mode), list/tree,
   and the tools. Vertical padding 4. The buttons keep their toolbar size.
3. `WorkingTreePanelView.axaml`: the two halves' own bars are removed. Each half passes `Title`
   ("Not staged", "Staged") and its buttons as `Tools`: `DiscardAll`, `StashAll`, `StageAll`; and
   `UnstageAll`. Their `DataContext` is the working tree's view model. `StageAll` and `UnstageAll`
   become icon-only (`Plus`, `Minus`), keeping their tooltips and automation names. The names stay.
4. The commit's file list is unchanged but for the toggle (no title, no tools).
5. Tests (headless):
   - each half has exactly one bar above its list, carrying its title and all its buttons, and no
     other row between the bar and the list;
   - at the default panel width, in tree mode and in list mode, every button of both bars lies inside
     the panel;
   - the commit's file list shows no title and no tools;
   - existing tests that find `DiscardAll`, `ExpandAll`, `CollapseAll` still pass.

### Acceptance criteria

- Each half of the working tree has one toolbar row above its list (plus the filter row while it is
  open); no button was lost; each list is taller by the two rows removed.
- Zero new warnings; the whole suite green against the run's baseline.

## PHASE03 — Commit date in the details header

**Status:** TODO
**Branch:** `feature/feature-8f0a-phase03-details-date`

### Steps

1. `HistoryPageView.axaml`, `DetailsHeader`: the subject and, under it, `DetailsDate` (12 px, secondary
   brush, trimmed) bound to `DetailsRow.AbsoluteDate`, with `DetailsRow.RelativeDate` as its tooltip,
   visible only while `HasDetailsCommit`. The buttons stay vertically centred.
2. Tests (headless): a selected commit shows its author date formatted by
   `RelativeTime.FormatAbsolute`; the uncommitted line shows no date; selecting another commit shows
   that commit's date.

### Acceptance criteria

- A commit's date and time appear under its subject in the details panel; the uncommitted line shows
  none.
- Zero new warnings; the whole suite green against the run's baseline.

## PHASE04 — Exact date on a hovered line

**Status:** TODO
**Branch:** `feature/feature-8f0a-phase04-hover-date`

### Steps

1. `RelativeTime.FormatCompact(DateTimeOffset)`: the local time in the current culture's short date and
   time (`g`); empty for an unset timestamp.
2. `CommitRowViewModel.HoverDateText`: `AbsoluteDate` in absolute mode, otherwise the compact date —
   formatted on first use and kept, since only realised rows ask. Empty for the uncommitted line.
3. `HistoryPageView.axaml`, the date cell: two `TextBlock`s in the same cell — `DateText` (the age) and
   `HoverDateText` — whose visibility styles swap on `ListBoxItem:pointerover`. The date's tooltip is
   unchanged.
4. Tests:
   - `FormatCompact` matches the culture's `g` pattern, and is empty for `MinValue`;
   - `HoverDateText` in relative and absolute mode, and for the uncommitted line;
   - headless: a line not hovered shows the age; hovered (`:pointerover` on its container), it shows
     the compact date and hides the age; un-hovered, the age is back.

### Acceptance criteria

- In relative mode, the line under the pointer shows its date and time instead of its age, and the age
  comes back when the pointer leaves. Absolute mode is unchanged.
- Zero new warnings; the whole suite green against the run's baseline.

## Out of scope

- Moving any working-tree action elsewhere (stash all stays in the not-staged bar).
- A smaller toolbar-button size, or a new icon role.
- Showing the author or the committer date in the details header.
- Changing the *Date display* preference or the long absolute format.

## Decisions taken autonomously

| Question | Chosen | Why | Alternatives rejected |
|---|---|---|---|
| How to put a half's title and actions on the list's own row | Two styled properties on `ChangedFilesPanelView` (`Title`, `Tools`), filled by `WorkingTreePanelView` | Layout is the view's concern. The named buttons and their tests stay as they are, and the commit's list needs no change | Describing the actions in `ChangedFilesPanelViewModel` and drawing them with an `ItemsControl` (more code, loses the buttons' names); hiding the list's header and redrawing it in the working tree (duplicates the summary and the toggles) |
| How the row fits the 380 px default | Stage all / Unstage all icon-only; the summary trims first, then the title; tooltip with both | Keeps the house toolbar size and icon scale; the primary action stays at the right edge | Smaller buttons (a new look for one row); moving Stash all to the commit box (not asked); two text rows (what is being removed) |
| Where the filter toggle lives | In every file list's header, the commit's included | One control, one behaviour; the commit's list gains the same room | A toggle in the working tree only (two behaviours for one control) |
| What closing the filter does | Clears the text | A hidden filter would silently hide files | Keeping the text while hidden |
| Escape in the filter box | Clears the text, then closes the box (focus to the toggle), before the page leaves the diffs | The history's search bar does the same: each Escape backs out of one thing | No keyboard way out; Escape leaving the diffs first, as it does today |
| Filter icon | Phosphor `FunnelSimple` | It filters, not searches; the history's search keeps the magnifying glass | `MagnifyingGlass` |
| Which date the header shows | The author date, in the full absolute format, relative age as tooltip | The history's date column shows the author date | The committer date; the relative age |
| What a hover covers | The whole line (`ListBoxItem:pointerover`) | A bigger target, and it includes hovering the date | The date cell only |
| Hover format | The culture's short date and time (`g`), formatted on first use | The long format is cut off at the column's 110 px; only realised rows pay | The long format; ISO `yyyy-MM-dd HH:mm` (ignores the culture) |
| Hover in absolute mode | No change (the age stays in the tooltip) | The request is about relative mode | Showing the age on hover |
