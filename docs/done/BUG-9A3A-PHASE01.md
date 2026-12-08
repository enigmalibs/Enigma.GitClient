# BUG-9A3A-PHASE01 — Command bar tests skip hidden buttons

**Item:** BUG-9A3A — Five Desktop tests green on Linux
**Branch:** `bugfix/bug-9a3a-phase01-command-bar-tests`
**Run:** bugfix/2026-12-08-desktop-suite-green

## Summary

Three `HistoryCommandBarTests` failed since 6.19.0:

- `TheCommands_AreInTheOrderAskedFor_InFiveGroups`;
- `TheGroups_AreSetApart_ByTheRoomAroundTheirSeparators`;
- `OnANarrowWindow_TheCommandsGiveUpTheirNames_AndStayOnTheBar`.

FEATURE-6693-PHASE02 added `OpenSubmodules` to the `Commands` row, shown only for a repository that
declares submodules. The test repository declares none, so the button is never laid out: it has no
template, so the tests found no label, and its bounds are empty, so a "gap" of −566 px. The three
tests read every child of the row. The product was right: a hidden command takes no room.

- `ShownCommands(page)`: the row's visible children, in order, with a comment saying why.
- The three tests read `ShownCommands`. The sibling test `ACommandsIcon_IsTheCommandSize_AndItsNameIsUnderIt`
  already filtered the same way.
- The order test also pins the hidden button's place: among all the children, `OpenSubmodules` sits
  between `OpenWorktrees` and `OpenTags`.

## Files/modules touched

- Modified:
  - `tests/Enigma.GitClient.Desktop.UnitTests/HistoryCommandBarTests.cs`
  - `docs/roadmap.md`, `docs/plan/BUG-9A3A.md`
- Created: `docs/done/BUG-9A3A-PHASE01.md`

## Deviations & follow-ups

- None from the plan. No product file changed.
- The baseline's two other failures are PHASE02's and PHASE03's.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| Where the filter lives | One helper, `ShownCommands`, used by the three tests | One place says why the hidden button is left out |
| How the hidden button's place is checked | By `Name`, among all the children, its two neighbours | Names need no layout, so they hold for a control never laid out |

## Build/test evidence

- **Baseline**, taken once for the run, in Release, on Linux. It ran on the run branch at `d46f76f`:
  the starting `feature/2026-12-08-committer-release-6-21` @ `e379e65`, plus the planning commit.
  - `dotnet build Enigma.GitClient.slnx -c Release --no-incremental`: 0 warnings, 0 errors.
  - Core unit: 1540 run, 1536 passed, 4 skipped.
  - Core integration: 449 run, 449 passed.
  - Desktop: 2068 run, 2063 passed, 5 failed:
    - `DialogTargetValidationTests.AFieldProblem_IsSaidAtOnce_AndNoProbeRuns`;
    - `RepositoryWatcherTests.AWatchTheSystemRefuses_CrashesNothing_RefreshesNothing_AndWarnsOnce`;
    - the three `HistoryCommandBarTests` above.
- **This dev**, first full run, no fix cycle:
  - Release build: 0 warnings, 0 errors.
  - Core unit: 1540 run, 1536 passed, 4 skipped.
  - Core integration: 449 passed.
  - Desktop: 2068 run, 2066 passed, 2 failed (the `DialogTargetValidationTests` and
    `RepositoryWatcherTests` failures above): the three command-bar tests now pass.
- `HistoryCommandBarTests` (14 tests) ran five times in a row: 14 passed each time.

## Documentation sweep

- Test-only change: no README, release note or other document describes these tests. No edit.
