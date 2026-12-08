# FEATURE-A097 — Committer above the details date

**Item:** FEATURE-A097 — Committer above the details date
**Branch:** `feature/feature-a097-committer-identity`
**Run:** feature/2026-12-08-committer-release-6-21

## Summary

The details panel's header now says who committed the selected commit, on a line between its
subject and its date.

- `GitSignature.IsSameIdentityAs` (Core): the same name exactly, and the same email whatever its case.
  The dates are ignored.
- `CommitRowViewModel`:
  - `CommitterText`: the committer's `Name <email>`. When someone else wrote the commit, it is followed
    by ` · authored by <author's name>` (the author's email if they have no name). The date under the
    line is the author's.
  - `CommitterTooltip`: `Author and committer: …`, or `Committer: …` and `Author: …` on two lines.
  - Both are formatted the first time they are read, then kept: only the details row reads them.
    Both are empty for the uncommitted line.
- `HistoryPageView.axaml`, `DetailsHeader`: `DetailsCommitter` sits between `DetailsSubject` and
  `DetailsDate`. It is 12 px, in the primary foreground, trimmed with an ellipsis, and visible only
  while its text is not empty.

## Files/modules touched

- Modified:
  - `src/Enigma.GitClient.Core/History/GitSignature.cs`
  - `src/Enigma.GitClient.Desktop/ViewModels/Pages/CommitRowViewModel.cs`
  - `src/Enigma.GitClient.Desktop/Views/Pages/HistoryPageView.axaml`
  - `tests/Enigma.GitClient.Core.UnitTests/History/GitCommitTests.cs`
  - `docs/roadmap.md`, `docs/plan/FEATURE-A097.md`
- Created:
  - `tests/Enigma.GitClient.Desktop.UnitTests/DetailsCommitterTests.cs`
  - `docs/done/FEATURE-A097.md`

## Deviations & follow-ups

- None from the plan. For a commit, the header is about 16 px taller than before.
- These five Desktop tests already fail in the baseline. They were left alone:
  - `DialogTargetValidationTests.AFieldProblem_IsSaidAtOnce_AndNoProbeRuns`;
  - `RepositoryWatcherTests.AWatchTheSystemRefuses_CrashesNothing_RefreshesNothing_AndWarnsOnce`;
  - three in `HistoryCommandBarTests`:
    - `TheCommands_AreInTheOrderAskedFor_InFiveGroups`;
    - `TheGroups_AreSetApart_ByTheRoomAroundTheirSeparators`;
    - `OnANarrowWindow_TheCommandsGiveUpTheirNames_AndStayOnTheBar`.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| Eager or lazy text | Lazy (`field ??=`), as `HoverDateText` | One row per history line; only the details row reads it |
| Visibility binding | `StringConverters.IsNotNullOrEmpty` on the text, not `HasDetailsCommit` | It also hides the line for a commit git recorded with no committer at all |
| An author with no name | Named by their email in the ` · authored by` suffix | Otherwise the suffix would end on nothing |
| Test layout | A new `DetailsCommitterTests`, with its own repository helper | The house pattern: each headless test class builds its own repository (`DetailsDateTests`) |

## Build/test evidence

- **Baseline**, taken once for the run, in Release, on Linux. It ran on the run branch at `f3a870a`:
  the starting `feature/2026-12-07-fullscreen-diffs-panel` @ `a2f23a5`, plus the planning commit.
  - `dotnet build Enigma.GitClient.slnx -c Release --no-incremental`: 0 warnings, 0 errors. Debug
    (`--no-incremental`): 0 warnings, 0 errors.
  - `dotnet test --project tests/Enigma.GitClient.Core.UnitTests -c Release`: 1534 run, 1530 passed,
    4 skipped.
  - `dotnet test --project tests/Enigma.GitClient.Core.IntegrationTests -c Release`: 449 run, 449
    passed.
  - `dotnet test --project tests/Enigma.GitClient.Desktop.UnitTests -c Release`: 2062 run, 2057
    passed, 5 failed: the five above.
- **This dev**, first full run, no fix cycle, with the same commands:
  - Release build: 0 warnings, 0 errors. Debug build: 0 warnings, 0 errors.
  - Core unit: 1540 run, 1536 passed, 4 skipped.
  - Core integration: 449 passed.
  - Desktop: 2068 run, 2063 passed, 5 failed: the baseline's five and no other.
- **Tests added:**
  - `GitCommitTests.IsSameIdentityAs_*`: 5 cases checked both ways, plus the null guard.
  - `DetailsCommitterTests`, 6 tests:
    - the row: one person (same name, email in another case, a later date); a different author; an
      author with no name; the uncommitted row;
    - headless, over a real repository where Ada commits Charles's change: the line sits under the
      subject and over the date; its text and tooltip for one person and for two; the uncommitted
      line shows none.

## Documentation sweep

- The README's *commit's details* line describes the dialog, which is unchanged. Nothing else in the
  README describes the header. No edit. The release notes come with FEATURE-899B.
