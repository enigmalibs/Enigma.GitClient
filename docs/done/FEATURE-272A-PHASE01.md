# FEATURE-272A-PHASE01 — Fullscreen mode on the history page

## Summary

The history page has a fullscreen mode for the diffs and the details panel, for a commit's files and
for the working tree. A toggle in the details panel's header (`CornersOut`, `CornersIn` while on)
turns it on. The command bar and the search bar step aside. The diff area covers the graph from the
top of the page, with the panel beside it. With no diff open, the area shows "Pick a file in the panel
to see its changes".

- Turning it on opens the first file's diff when none is open. It is refused while no line is
  selected.
- It ends when the line goes or the page disappears.
- In fullscreen, the panel's ✕ leaves fullscreen and keeps the line and its diff; its tooltip and
  automation name say "Leave fullscreen".
- "Back to the history" (←) leaves fullscreen and closes the diff.
- Closing the diff (letting go of the file) keeps fullscreen.

## Files/modules touched

- Modified: `src/Enigma.GitClient.Desktop/ViewModels/Pages/HistoryPageViewModel.cs`
- Modified: `src/Enigma.GitClient.Desktop/Views/Pages/HistoryPageView.axaml`
- Created: `tests/Enigma.GitClient.Desktop.UnitTests/HistoryFullscreenTests.cs`
- Modified: `docs/roadmap.md`, `docs/plan/FEATURE-272A.md`

## Deviations & follow-ups

- Texts: the toggle's tooltip is "Show the diff and the panel in fullscreen" / "Leave fullscreen", and
  the ✕'s is "Leave fullscreen". The plan's "(F11)" and "(Esc)" hints are added by PHASE02, which
  lands those keys.
- Pre-existing baseline failures, left alone: the five Desktop tests listed below.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| The toggle's look | A `ToggleButton.segment` padded `6,5` | `Button.toolbar` styles do not apply to a `ToggleButton`. Segment with the toolbar padding gives the same frame and size as its neighbours, plus the selection plate while on |
| The icon flip | Two icons switched by `IsFullscreen` in XAML | The view model stays free of icon kinds for this |
| The search bar's visibility | `MultiBinding` `IsSearchBarOpen` AND `!IsFullscreen` | `IsSearchBarOpen` stays the toggle's own state, so the bar comes back when fullscreen ends. The codebase already uses this binding shape |
| A refused `IsFullscreen = true` | Raises `IsFullscreen` changed | A two-way bound toggle snaps back to off |

## Build/test evidence

- **Baseline**, taken once for the run, on Linux, Debug: the run branch at `c5e6a82` (the starting
  `feature/2026-12-06-right-panel-and-history` @ `ea8933e` plus the planning commit).
  - `dotnet build Enigma.GitClient.slnx --no-incremental`: 0 warnings, 0 errors.
  - `dotnet test --project tests/Enigma.GitClient.Core.UnitTests`: 1534 run, 1530 passed, 4 skipped.
  - `dotnet test --project tests/Enigma.GitClient.Core.IntegrationTests`: 449 run, 449 passed.
  - `dotnet test --project tests/Enigma.GitClient.Desktop.UnitTests`: 2043 run, 2038 passed, 5 failed:
    `DialogTargetValidationTests.AFieldProblem_IsSaidAtOnce_AndNoProbeRuns`,
    `HistoryCommandBarTests.OnANarrowWindow_TheCommandsGiveUpTheirNames_AndStayOnTheBar`,
    `HistoryCommandBarTests.TheGroups_AreSetApart_ByTheRoomAroundTheirSeparators`,
    `HistoryCommandBarTests.TheCommands_AreInTheOrderAskedFor_InFiveGroups`,
    `RepositoryWatcherTests.AWatchTheSystemRefuses_CrashesNothing_RefreshesNothing_AndWarnsOnce`.
- **This dev**, first full run, no fix cycle, same commands: build 0 warnings, 0 errors. Core unit
  1534 run, 1530 passed, 4 skipped. Core integration 449 passed. Desktop 2051 run, 2046 passed,
  5 failed: the baseline's five and no other.
- Tests added (`HistoryFullscreenTests`, 8, over a real repository):
  - refused with no line;
  - turning it on opens the first file's diff; the ✕ leaves fullscreen and keeps the line, then closes
    the panel;
  - ← leaves fullscreen and the diff;
  - the diff closing keeps fullscreen, and another file opens in it;
  - losing the line, or the page disappearing, ends it;
  - headless, a commit: the bars hidden (an open search bar too), the diff and the panel from the
    page's top, side by side; the empty state with no diff; the bars back after;
  - headless, the working tree: the first file's diff, the panel kept, ✕ leaves fullscreen;
  - the ✕'s tooltip and automation name follow the mode.
- Documentation sweep (§7): the README's diff bullets stay true, since the diff still opens over the
  graph beside the panel. No edit. PHASE03 adds the README line the plan calls for.
