# BUG-9A3A-PHASE02 — Dialog test uses a name no OS allows

**Item:** BUG-9A3A — Five Desktop tests green on Linux
**Branch:** `bugfix/bug-9a3a-phase02-dialog-name-test`
**Run:** bugfix/2026-12-08-desktop-suite-green

## Summary

`DialogTargetValidationTests.AFieldProblem_IsSaidAtOnce_AndNoProbeRuns` failed on Linux since
CODE-REVIEW-6E56-PHASE14, where it was written and only compiled, on Windows. Its directory name,
`bad|name`, is refused only on Windows. `InitRepositoryDialogViewModel.FieldProblem` checks
`Path.GetInvalidFileNameChars()`, which on Linux holds only `\0` and `/`. So on Linux the name is no
field problem, and the disk probe ran, as it should.

- The name is now `bad/name`. `/` is refused on every platform, so the test checks what it is about
  (a field problem stops the probe) wherever it runs. A comment says why.

## Files/modules touched

- Modified:
  - `tests/Enigma.GitClient.Desktop.UnitTests/DialogTargetValidationTests.cs`
  - `docs/roadmap.md`, `docs/plan/BUG-9A3A.md`
- Created: `docs/done/BUG-9A3A-PHASE02.md`

## Deviations & follow-ups

- None from the plan. No product file changed.
- A possible product follow-up, not taken: refusing Windows-only characters (`|`, `:`, `*`, …) on
  Linux too, so that a repository created there can be cloned on Windows. That would be a product
  decision, an item of its own if wanted.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| The name | `bad/name` | Refused by `GetInvalidFileNameChars()` on Windows and on Linux, and still readable |

## Build/test evidence

- Baseline: see `docs/done/BUG-9A3A-PHASE01.md`. Desktop: 2068 run, 2063 passed, 5 failed.
- **This dev**, first full run, no fix cycle:
  - Release build (`--no-incremental`): 0 warnings, 0 errors.
  - Core unit: 1540 run, 1536 passed, 4 skipped.
  - Core integration: 449 passed.
  - Desktop: 2068 run, 2067 passed, 1 failed:
    `RepositoryWatcherTests.AWatchTheSystemRefuses_CrashesNothing_RefreshesNothing_AndWarnsOnce`,
    which is PHASE03's.
- `DialogTargetValidationTests` (5 tests) ran five times in a row: 5 passed each time.

## Documentation sweep

- Test-only change: no document describes this test. No edit.
