# FEATURE-8F0A-PHASE02 — One toolbar row per file list

## Summary

Each half of the working tree (not staged, staged) now has a single row of tools above its list.
Before, it had its own bar (title and bulk actions) over the list's bar (summary, expand/collapse,
list/tree), with the filter box under both; PHASE01 already made the filter box optional. Each list
gains the height of the removed bar.

- `ChangedFilesPanelViewModel.Title` (`string?`, set by the host as `EmptyTitle` is) and `HeaderTip`
  (title and summary in full; notified with either).
- `ChangedFilesPanelView.Tools` (a styled property): content the host adds at the right end of the row,
  after a separator, shown only when set.
- The header row (`Header`, padding 10,4, 39 px high) holds, from the left:
  - `HeaderLabel`, a `DockPanel` holding `HeaderTitle` (semibold, shown when there is a title) and
    `HeaderSummary`. A `DockPanel` hands the title only the width there is: the summary gives way
    first, then the title, and never the buttons. The gap between them is the summary's (style
    `HeaderSummary.titled`), so a summary with no room costs the title nothing;
  - the filter toggle, expand/collapse (tree mode), list/tree, then `HeaderTools`. The separators
    are narrower (margin 3 instead of 4); the buttons keep their toolbar size.
- `WorkingTreePanelView.axaml`:
  - the two bars are gone;
  - each half passes its buttons as `Tools`, a `StackPanel` whose `DataContext` is the working tree's
    view model: `DiscardAll` (red), `StashAll`, `StageAll` for not staged, `UnstageAll` for staged;
  - `StageAll` / `UnstageAll` are icon-only (`Plus` / `Minus`), keeping their tooltips, automation
    names and `Name`s;
  - `WorkingTreePanelViewModel` titles the halves "Not staged" and "Staged".
- A commit's file list is unchanged but for PHASE01's toggle: no title, no tools.

## Files/modules touched

- Modified: `src/Enigma.GitClient.Desktop/ViewModels/Panels/ChangedFilesPanelViewModel.cs`
- Modified: `src/Enigma.GitClient.Desktop/ViewModels/Panels/WorkingTreePanelViewModel.cs`
- Modified: `src/Enigma.GitClient.Desktop/Views/Panels/ChangedFilesPanelView.axaml`
- Modified: `src/Enigma.GitClient.Desktop/Views/Panels/ChangedFilesPanelView.axaml.cs`
- Modified: `src/Enigma.GitClient.Desktop/Views/Panels/WorkingTreePanelView.axaml`
- Created: `tests/Enigma.GitClient.Desktop.UnitTests/FileListToolbarTests.cs`
- Modified: `docs/roadmap.md`, `docs/plan/FEATURE-8F0A.md`
- Created: `docs/done/FEATURE-8F0A-PHASE02.md`

## Deviations & follow-ups

- **`Title` is on the view model, not on the view** (plan step 1 had both as view properties). The
  tooltip says the title and the summary in one string, which only the view model can build without a
  multi-binding. The title is set by the host like `EmptyTitle` and `EmptyMessage`. `Tools` stays a
  view property: it is view content.
- **At the default 380 px width, in tree mode, the not-staged summary has no room** ("1 file" gets 0
  px). The title shows in full, and the summary is in the label's tooltip. In list mode, or on the
  staged half, the summary shows. At the 280 px minimum, tree mode, the not-staged row is about 30 px
  wider than the panel. That was accepted at planning (*Out of scope*: smaller buttons, moving
  actions).
- Pre-existing baseline failures, left alone: the five Desktop tests listed in
  `docs/done/FEATURE-8F0A-PHASE01.md`.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| How the host's buttons reach their view model | `DataContext="{Binding $parent[panels:WorkingTreePanelView].DataContext}"` and `x:DataType` on the tools' `StackPanel` | Placed in the list's row, they would inherit the list's view model; one binding on the container keeps every button's binding plain |
| What hosts `Tools` | A `ContentControl` (`HeaderTools`) | It makes a control content its logical child, with a plain template |
| Fitting "Not staged" in tree mode at 380 px | The title/summary gap moved onto the summary; separators 7 px; toggle margin 2; column spacing 4 | A rendered probe showed the title at 58 of its 63 px. After the change it is whole, which the width test now asserts |

## Build/test evidence

- Baseline: see `docs/done/FEATURE-8F0A-PHASE01.md`.
- **This dev**, first full run (no fix cycle):
  - `dotnet build Enigma.GitClient.slnx --no-incremental`: 0 warnings, 0 errors.
  - Core unit: 1534 run, 1530 passed, 0 failed, 4 skipped.
  - Core integration: 449 run, 449 passed.
  - Desktop: 2031 run, 2026 passed, 5 failed: the baseline's five and no other.
- Tests added (`FileListToolbarTests`, 6):
  - the header's tip says the title and the summary and follows both;
  - the working tree's halves are titled;
  - each half has one row of tools right above its list (the list starts where the row ends; no bar
    above the first list), with every former button bound to the working tree's commands, the
    discard still red, and the icon-only buttons keeping their tooltips;
  - at the default panel width, in tree and in list mode, every button of both rows is inside the
    panel and the title has its whole width;
  - a commit's file list shows no title and no tools, its tooltip being the summary.
- Existing tests that find `DiscardAll` (`WorkingTreePanelTests`) and `ExpandAll` / `CollapseAll`
  (`FolderLineTests`), and the rendered snapshot asserting "Not staged" and "Staged", pass unchanged.
- A throwaway headless probe (not committed) rendered both modes to check the row by eye and measure
  the title.
- Documentation sweep (§7): the README's working-directory paragraph does not describe the bars; no
  edit.
