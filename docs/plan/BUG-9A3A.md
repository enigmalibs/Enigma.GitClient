# BUG-9A3A — Five Desktop tests green on Linux

**Status:** IN PROGRESS
**Type:** BUG
**Branch:** one per phase, see below
**Run:** bugfix/2026-12-08-desktop-suite-green

## Objective

Five Desktop tests fail on Linux, in Release and Debug alike. They failed in 6.20.0's baseline and in
every run since, and FEATURE-899B made fixing them a gate before tagging 6.21.0. Make the Desktop suite
fully green, with no failing test.

## Context & constraints

All five are **test bugs**. In each case the product does what it should, and the test either never
followed a change to the product or assumed Windows.

| Test(s) | Failure | Cause |
|---|---|---|
| `HistoryCommandBarTests.TheCommands_AreInTheOrderAskedFor_InFiveGroups`, `TheGroups_AreSetApart_ByTheRoomAroundTheirSeparators`, `OnANarrowWindow_TheCommandsGiveUpTheirNames_AndStayOnTheBar` | `LabelOf` finds no label; a gap of −566 where 2 is expected | FEATURE-6693-PHASE02 (6.19.0) added `OpenSubmodules` to the `Commands` row, visible only for a repository with submodules (`HasSubmodules`). The test repository has none, so the button is never laid out: it has no template, hence no label, and its bounds are empty. The sibling test `ACommandsIcon_IsTheCommandSize_AndItsNameIsUnderIt` was updated to read only the visible buttons; these three were not |
| `DialogTargetValidationTests.AFieldProblem_IsSaidAtOnce_AndNoProbeRuns` | 1 probe where 0 are expected | The name `bad\|name` is invalid only on Windows. `InitRepositoryDialogViewModel.FieldProblem` uses `Path.GetInvalidFileNameChars()`, which on Linux holds only `\0` and `/`, so the name passes and the probe runs, as it should |
| `RepositoryWatcherTests.AWatchTheSystemRefuses_CrashesNothing_RefreshesNothing_AndWarnsOnce` | `Entries[0]` is "The file-system watcher started" | CODE-REVIEW-6E56-PHASE12 made the watcher a hosted service, and its `StartAsync` logs that line first. The test reads the log by position, and its waits (`Count > 0`, `Count > 1`) are already met by the start line |

- The suites run in Release, as in the previous run. The baseline is taken on this run branch.
- No product code changes. No test is skipped or deleted.
- Re-enabling the Desktop suite on Windows (CODE-REVIEW-6E56-PHASE05, abandoned) is not this item's.

## PHASE01 — Command bar tests skip hidden buttons

**Status:** DONE
**Branch:** `bugfix/bug-9a3a-phase01-command-bar-tests`

### Steps

1. `tests/Enigma.GitClient.Desktop.UnitTests/HistoryCommandBarTests.cs`: a helper that returns the
   `Commands` row's visible children, in order. A comment says why: *Submodules* shows only for a
   repository that declares some.
2. `TheCommands_AreInTheOrderAskedFor_InFiveGroups` reads the visible children. It also checks that
   the hidden `OpenSubmodules` sits between `OpenWorktrees` and `OpenTags` among all the children, so
   its place stays pinned.
3. `TheGroups_AreSetApart_ByTheRoomAroundTheirSeparators` and
   `OnANarrowWindow_TheCommandsGiveUpTheirNames_AndStayOnTheBar` read the visible children only.

### Acceptance criteria

- The three tests pass. The whole class passes five runs in a row.
- No product file changes.
- Zero new warnings; the Desktop suite fails only the baseline's other two tests.

## PHASE02 — Dialog test uses a name no OS allows

**Status:** TODO
**Branch:** `bugfix/bug-9a3a-phase02-dialog-name-test`

### Steps

1. `tests/Enigma.GitClient.Desktop.UnitTests/DialogTargetValidationTests.cs`,
   `AFieldProblem_IsSaidAtOnce_AndNoProbeRuns`: the name becomes `bad/name`, with a comment that `/`
   is refused on every platform, while `|` is refused only on Windows.

### Acceptance criteria

- The test passes. The whole class passes five runs in a row.
- No product file changes.
- Zero new warnings; the Desktop suite fails only the watcher test.

## PHASE03 — Watcher test reads the watch's failures

**Status:** TODO
**Branch:** `bugfix/bug-9a3a-phase03-watcher-log-test`

### Steps

1. `tests/Enigma.GitClient.Desktop.UnitTests/RepositoryWatcherTests.cs`,
   `AWatchTheSystemRefuses_CrashesNothing_RefreshesNothing_AndWarnsOnce`:
   - it selects the entries saying a repository's files "cannot be watched";
   - it waits for one entry after the first open and two after the second;
   - it asserts that the first is the warning naming `max_user_watches`, and the second is at Debug;
   - it keeps `Assert.Single` over all entries for the one warning.

### Acceptance criteria

- The test passes. The whole class passes five runs in a row.
- No product file changes.
- Zero new warnings, and the **whole Desktop suite passes**: no failing test.

## Out of scope

- Any product change, such as refusing Windows-only file-name characters on Linux too.
- Running the Desktop suite on Windows (CODE-REVIEW-6E56-PHASE05).
- Editing FEATURE-899B's done doc, a historical record.

## Decisions taken autonomously

| Question | Chosen | Why | Alternatives rejected |
|---|---|---|---|
| Fix the tests or the product? | The tests | The product is right in all three: a hidden command takes no room, Linux allows `\|` in a file name, and the start line is a log the review asked for | Removing the start log line (loses a wanted diagnostic); rejecting `\|` on Linux (a product decision nobody asked for) |
| Command-bar tests: how to handle the hidden button | Read only the visible children, and pin `OpenSubmodules`' place among all children in the order test | The sibling test already reads only the visible buttons. Pinning its place keeps the order check honest for a repository with submodules | Giving the test repository a submodule (heavier, and it changes what the other tests measure); dropping the button from the order check |
| Dialog test's invalid name | `bad/name` | `/` is in `GetInvalidFileNameChars()` on every platform. The test means "a field problem", not "a Windows character" | `bad\0name` (unreadable); a platform switch in the test |
| Watcher test: how to read the log | The entries saying "cannot be watched", waited for and asserted in order | It follows what the test is about, the failures, and survives any other line the watcher logs | Offsetting the index by the start line (breaks again at the next log line) |
| Phasing | Three phases, one per cause | Each is a small, separate review with its own reason | One commit for all five; five items |
| Stability check | Each fixed class run five times | The command-bar and watcher tests depend on layout and on tasks | A single run |
