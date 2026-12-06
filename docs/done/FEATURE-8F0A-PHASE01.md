# FEATURE-8F0A-PHASE01 — Filter files behind a toggle

## Summary

Every file list in the details panel (a commit's files, and both halves of the working tree) loses its
always-visible filter row. A filter toggle in the list's header shows the box on demand.

- `ChangedFilesPanelViewModel.IsFilterOpen`, `false` by default. Putting the filter away clears
  `SearchText`, so a hidden box never hides a file.
- `ChangedFilesPanelView.axaml`: a `ToggleFilter` segment toggle (`FunnelSimple`, toolbar size) first in
  the header, bound two-way to `IsFilterOpen`. The filter row (`FilterRow`, box `FilterBox` with the
  `filefilter` class) is visible only while it is open.
- `ChangedFilesPanelView.axaml.cs`:
  - a click that opens the filter puts the caret in the box (posted, once the layout shows it);
  - Escape in the box clears the text, or, when it is empty, puts the box away and gives the focus to
    the toggle;
  - `IsInFilterBox(source)` tells the page that a key is the box's own.
- `HistoryPageView.OnPageKeyDown` leaves an Escape from a filter box to the box, before the search bar
  and the diffs. Each Escape backs out of one thing: the text, the box, then the diffs.

## Files/modules touched

- Modified: `src/Enigma.GitClient.Desktop/ViewModels/Panels/ChangedFilesPanelViewModel.cs`
- Modified: `src/Enigma.GitClient.Desktop/Views/Panels/ChangedFilesPanelView.axaml`
- Modified: `src/Enigma.GitClient.Desktop/Views/Panels/ChangedFilesPanelView.axaml.cs`
- Modified: `src/Enigma.GitClient.Desktop/Views/Pages/HistoryPageView.axaml.cs`
- Created: `tests/Enigma.GitClient.Desktop.UnitTests/FileFilterTests.cs`
- Modified: `tests/Enigma.GitClient.Desktop.UnitTests/HistoryPageTests.cs`
- Modified: `docs/roadmap.md`, `docs/plan/FEATURE-8F0A.md`
- Created: `docs/done/FEATURE-8F0A-PHASE01.md`

## Deviations & follow-ups

- **A test pinned the old Escape contract.**
  `HistoryPageTests.Escape_ClosesTheDiffViewFromInsideItsOwnPanes` focused the details panel's first
  `TextBox`, the always-visible filter, and expected Escape to close the diffs. The box is now hidden
  until asked for, and backs out of itself first. That is the plan's contract (step 4), so the test now
  focuses the filter toggle, where the focus is left once the box is put away; Escape there still
  closes the diffs. The box's own steps are covered by
  `FileFilterTests.Escape_InACommitsFilterBox_LeavesTheDiffsOpen_UntilTheBoxIsAway`. This took one fix
  cycle.
- Pre-existing baseline failures, left alone (see *Build/test evidence*): five Desktop tests.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| What puts the caret in the box | The toggle's `Click`, not a change of `IsFilterOpen` | Only the reader's click means "I am about to type". A view built over a panel whose filter is already open must not take the focus |
| How the toggle is set apart from expand/collapse | A 4 px right margin, no separator line | A separator would cost 9 px on a row PHASE02 has to fit into 380 px |
| How the page recognises the box | A style class (`filefilter`) read by `ChangedFilesPanelView.IsInFilterBox` | The page needs no reference to the three panels, and the commit message box (also a `TextBox` in the panel) keeps today's Escape |

## Build/test evidence

- **Baseline**, taken once for the run, on Linux, Debug: the run branch at `551cac7` (the starting
  `develop` @ `d7a662f` plus the planning commit).
  - `dotnet build Enigma.GitClient.slnx --no-incremental`: 0 warnings, 0 errors.
  - `dotnet test --project tests/Enigma.GitClient.Core.UnitTests`: 1534 run, 1530 passed, 0 failed,
    4 skipped.
  - `dotnet test --project tests/Enigma.GitClient.Core.IntegrationTests`: 449 run, 449 passed.
  - `dotnet test --project tests/Enigma.GitClient.Desktop.UnitTests`: 2020 run, 2015 passed, 5 failed:
    `DialogTargetValidationTests.AFieldProblem_IsSaidAtOnce_AndNoProbeRuns`,
    `HistoryCommandBarTests.OnANarrowWindow_TheCommandsGiveUpTheirNames_AndStayOnTheBar`,
    `HistoryCommandBarTests.TheGroups_AreSetApart_ByTheRoomAroundTheirSeparators`,
    `HistoryCommandBarTests.TheCommands_AreInTheOrderAskedFor_InFiveGroups`,
    `RepositoryWatcherTests.AWatchTheSystemRefuses_CrashesNothing_RefreshesNothing_AndWarnsOnce`.
- **This dev**, same commands:
  - first run: build 0 warnings. Desktop 2025 run, 6 failed: the baseline's five, plus
    `Escape_ClosesTheDiffViewFromInsideItsOwnPanes` (see above);
  - after the one fix cycle: build 0 warnings, 0 errors. Core unit 1534 run, 1530 passed, 4 skipped.
    Core integration 449 passed. Desktop 2025 run, 2020 passed, 5 failed: the baseline's five and no
    other.
- Tests added (`FileFilterTests`, 5):
  - the filter starts closed, and putting it away clears it;
  - the box is hidden until its toggle shows it, then has the caret;
  - Escape clears the box, then puts it away, the focus going to the toggle;
  - with the diffs open, Escape in a commit's filter box leaves them open until the box is away;
  - both working-tree halves hide their filter behind their own toggle.
- With the page's hand-off disabled, `Escape_InACommitsFilterBox_…` fails, so the test proves it.
- Documentation sweep (§7): README and `docs/` say nothing about the file lists' filter box; no edit.
