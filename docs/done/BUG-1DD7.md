# BUG-1DD7 — Uncommitted line after external commit

## Summary

The reader had the uncommitted line selected with a file's diff on screen, and another tool committed
the work. The page then stayed broken: an empty panel over an empty diff page. Now the diff is put
away, and the page shows the history with no line selected.

- **Cause.** The automatic refresh had the working-tree panel read the tree. The panel found the file
  gone and cleared the diff. The refresh saw the diff page still open and only recorded a pending
  redraw ("the redraw waits for the diffs to close"), and nothing ever closed them.
- `HistoryPageViewModel.PutAwayADiffOfNothing(bool? dirty)`: one rule for a diff whose working-tree
  file has left both lists. It returns whether the redraw that was waiting has started. It is called
  by:
  - `OnWorkingTreeChanged`, the in-app commit, discard or stash (its former inline check);
  - `RefreshInPlaceAsync` and `ReadWorkingTreeAsync`, right after the working tree is read, before they
    decide to redraw or wait. The redraw then runs at once. A reload that no longer finds the
    uncommitted line takes the selection, the details panel and the diff with it.
- `_workingTreeFileShown`: set once the diffs have shown a working-tree file, and cleared when they
  close or the details panel moves to another line. A diff still waiting for its first file ("Show what
  it changed", before the files are read) has shown nothing, so the rule leaves it open.

## Files/modules touched

- Modified: `src/Enigma.GitClient.Desktop/ViewModels/Pages/HistoryPageViewModel.cs`
- Created: `tests/Enigma.GitClient.Desktop.UnitTests/ExternalCommitTests.cs`
- Modified: `docs/roadmap.md`, `docs/plan/BUG-1DD7.md`
- Created: `docs/done/BUG-1DD7.md`

## Deviations & follow-ups

- **One guard the plan did not name: `_workingTreeFileShown`.** The plan's condition (diff open, the
  working tree shown, no file picked) also holds in the short window between "Show what it changed"
  and the files arriving. A refresh landing there would have closed that diff. The flag tells the two
  apart. `ExternalCommitTests.ShowWhatItChanged_…_ThroughARefresh` runs a refresh in that window.
- A partial outside commit that does not touch the file on screen changes nothing, as planned (*Out of
  scope*).
- Pre-existing baseline failures, left alone: the five Desktop tests listed in
  `docs/done/FEATURE-8F0A-PHASE01.md`.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| A redraw already pending when the rule closes the diffs | Closing runs it, as the setter always did; the caller returns rather than reload a second time, handing it the working tree it just read (`_uncommittedJustRead`) | Two overlapping `ReloadKeepingPlaceAsync` would race over the selection; clearing the pending flag instead could lose a reason only it knew (a branch hidden meanwhile) |
| Recognising "a file has left the lists" | A flag set when a working-tree file is shown, not a comparison of paths | The panel already re-picks a file that moved to the other half, so `SelectedChange` is `null` only when the file is in neither list (or no file was ever picked) |

## Build/test evidence

- Baseline: see `docs/done/FEATURE-8F0A-PHASE01.md`.
- **Before the fix**, the new tests: 3 of 4 failed, the diff page still open
  (`Assert.False(model.IsDiffViewOpen)`). This reproduced the bug through both refresh paths and the
  partial commit. The fourth, "Show what it changed", passed.
- **This dev**, first full run (no fix cycle):
  - `dotnet build Enigma.GitClient.slnx --no-incremental`: 0 warnings, 0 errors.
  - Core unit: 1534 run, 1530 passed, 0 failed, 4 skipped.
  - Core integration: 449 run, 449 passed.
  - Desktop: 2043 run, 2038 passed, 5 failed: the baseline's five and no other.
- `ExternalCommitTests` with `WorkingTreePanelTests` and `FileListToggleTests`, three more runs: 52 of
  52 each time.
- Tests added (`ExternalCommitTests`, 4, over a real repository with `git` run outside the app):
  - all the work committed, then the in-place refresh: no diff, no selection, no panel, no uncommitted
    line, and the new commit on top;
  - the same through the working tree's own refresh (`RefreshWorkingTreeAsync`);
  - only the file on screen committed: the diff is put away, the uncommitted line stays selected
    with the remaining file;
  - "Show what it changed" with a refresh meanwhile still opens the first file.
- Existing `ThePanel_GoesWhenItsLineDoes` (no diff open) and the in-app commit and discard tests pass
  unchanged.
- Documentation sweep (§7): nothing in the README or `docs/` describes this; no edit.
