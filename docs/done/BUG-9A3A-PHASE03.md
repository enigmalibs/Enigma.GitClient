# BUG-9A3A-PHASE03 — Watcher test reads the watch's failures

**Item:** BUG-9A3A — Five Desktop tests green on Linux
**Branch:** `bugfix/bug-9a3a-phase03-watcher-log-test`
**Run:** bugfix/2026-12-08-desktop-suite-green

## Summary

`RepositoryWatcherTests.AWatchTheSystemRefuses_CrashesNothing_RefreshesNothing_AndWarnsOnce` had
failed since CODE-REVIEW-6E56-PHASE12. That phase made the watcher a hosted service, and its
`StartAsync` logs "The file-system watcher started" before anything else. The test read the log by
position (`Entries[0]` had to be the warning) and waited for `Count > 0` and `Count > 1`, both of which
the start line and the first refusal already satisfied. The product was right: the start line is a
wanted diagnostic.

- `Refusals()`, local to the test: the entries saying a repository's files "cannot be watched". Both
  of the watcher's refusal messages say so (`RepositoryWatcher.ReportFailure`).
- The test waits for one refusal after the first open and two after the second, then asserts:
  - the first refusal is the warning naming `max_user_watches`;
  - the second is at Debug;
  - over the whole log, there is still a single warning.

With this phase, **the whole Desktop suite passes**: the five tests that failed since 6.19.0 or 6.20.0
are green. That clears the gate FEATURE-899B set before tagging 6.21.0.

## Files/modules touched

- Modified:
  - `tests/Enigma.GitClient.Desktop.UnitTests/RepositoryWatcherTests.cs`
  - `docs/roadmap.md`, `docs/plan/BUG-9A3A.md`
- Created: `docs/done/BUG-9A3A-PHASE03.md`

## Deviations & follow-ups

- None from the plan. No product file changed.
- The Desktop suite on Windows is still not run (CODE-REVIEW-6E56-PHASE05, abandoned). The three
  fixes hold there too: `/` is refused on Windows, and the other two do not depend on the platform.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| What the test selects on | The phrase "cannot be watched", shared by the warning and the debug line | It names the subject of the test, and no other log line uses it |
| A helper method or a local function | A local function in the test | Only this test needs it |

## Build/test evidence

- Baseline: see `docs/done/BUG-9A3A-PHASE01.md`. Desktop: 2068 run, 2063 passed, 5 failed.
- **This dev**, first full run, no fix cycle:
  - Release build (`--no-incremental`): 0 warnings, 0 errors. Debug build: 0 warnings, 0 errors.
  - Core unit: 1540 run, 1536 passed, 4 skipped.
  - Core integration: 449 passed.
  - **Desktop: 2068 run, 2068 passed, 0 failed** (Release). The suite was run again in Debug:
    2068 passed.
- `RepositoryWatcherTests` (13 tests) ran five times in a row: 13 passed each time.

## Documentation sweep

- Test-only change: no document describes this test. No edit.
