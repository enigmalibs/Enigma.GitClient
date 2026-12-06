# FEATURE-8F0A-PHASE03 — Commit date in the details header

## Summary

The details panel's header now says when the commit it describes was made, on a second line under
its subject.

- `HistoryPageView.axaml`, `DetailsHeader`: the subject and a new `DetailsDate` share a `StackPanel`
  in the header's first column:
  - `DetailsDate`: 12 px, the secondary brush, trimmed;
  - its text is `DetailsRow.AbsoluteDate`, the author's date in the full absolute format the
    history's tooltip uses ("Wednesday 4 March 2026 at 10:20:30");
  - its tooltip is `DetailsRow.RelativeDate`, the commit's age;
  - it is shown only while `HasDetailsCommit`, so the uncommitted line has no date.
- The commit-details and close buttons stay vertically centred on the header.

## Files/modules touched

- Modified: `src/Enigma.GitClient.Desktop/Views/Pages/HistoryPageView.axaml`
- Created: `tests/Enigma.GitClient.Desktop.UnitTests/DetailsDateTests.cs`
- Modified: `docs/roadmap.md`, `docs/plan/FEATURE-8F0A.md`
- Created: `docs/done/FEATURE-8F0A-PHASE03.md`

## Deviations & follow-ups

- None from the plan. The header is about 16 px taller for a commit than for the uncommitted line.
- Pre-existing baseline failures, left alone: the five Desktop tests listed in
  `docs/done/FEATURE-8F0A-PHASE01.md`.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| Where the date comes from | The row's own `AbsoluteDate` / `RelativeDate`, already formatted when the row was built | No new formatting; the header and the history's date column agree by construction |
| Whether the date follows the *Date display* preference | No: always the date itself, the age as its tooltip | The request is for the date and time; the age is one hover away |

## Build/test evidence

- Baseline: see `docs/done/FEATURE-8F0A-PHASE01.md`.
- **This dev**, first full run (no fix cycle):
  - `dotnet build Enigma.GitClient.slnx --no-incremental`: 0 warnings, 0 errors.
  - Core unit: 1534 run, 1530 passed, 0 failed, 4 skipped.
  - Core integration: 449 run, 449 passed.
  - Desktop: 2033 run, 2028 passed, 5 failed: the baseline's five and no other.
- Tests added (`DetailsDateTests`, 2). Each runs over a real repository whose two commits carry fixed
  author dates in different offsets:
  - a selected commit shows `RelativeTime.FormatAbsolute` of its author date, under its subject, with
    its age as the tooltip; another commit shows its own date;
  - the uncommitted line shows no date.
- Documentation sweep (§7): the README's *commit's details* line describes the dialog, which is
  unchanged; no edit.
