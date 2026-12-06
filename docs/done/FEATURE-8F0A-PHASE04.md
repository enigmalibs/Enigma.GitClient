# FEATURE-8F0A-PHASE04 — Exact date on a hovered line

## Summary

With the relative dates ("3 hours ago"), the history line under the pointer now shows its date and
time in place of its age. The age comes back when the pointer leaves.

- `RelativeTime.FormatCompact(DateTimeOffset)`: the local time in the current culture's short date and
  time (`g`, e.g. `04.03.2026 10:20` in fr-CH); empty for an unset timestamp. The full absolute form
  ("Wednesday 4 March 2026 at 10:20:30") would be cut off by the 110 px date column.
- `CommitRowViewModel.HoverDateText`:
  - in absolute mode, `AbsoluteDate`, so nothing changes on hover;
  - otherwise the compact date, formatted on first use and kept, so only realised rows pay;
  - empty for the uncommitted line.
- `HistoryPageView.axaml`, the date cell (`DateCell`):
  - two `TextBlock`s share it: `RowDate` (`DateText`, as before) and `RowHoverDate`
    (`HoverDateText`);
  - three list styles swap them on `ListBoxItem:pointerover`, so the whole line is the hover target;
  - visibility is set by styles only, since a local value would outrank them;
  - the date's tooltip moved from the text to the cell, so it serves both texts, and is unchanged
    (`DateTooltip`).

## Files/modules touched

- Modified: `src/Enigma.GitClient.Desktop/Formatting/RelativeTime.cs`
- Modified: `src/Enigma.GitClient.Desktop/ViewModels/Pages/CommitRowViewModel.cs`
- Modified: `src/Enigma.GitClient.Desktop/Views/Pages/HistoryPageView.axaml`
- Created: `tests/Enigma.GitClient.Desktop.UnitTests/HistoryHoverDateTests.cs`
- Modified: `docs/roadmap.md`, `docs/plan/FEATURE-8F0A.md`
- Created: `docs/done/FEATURE-8F0A-PHASE04.md`

## Deviations & follow-ups

- None from the plan.
- Follow-up, not done: a culture whose short pattern is long (en-US, `3/4/2026 10:20 AM`) may trim
  the hovered date at the default 110 px column. The tooltip still carries the full date, and the
  column can be widened from its grip.
- Pre-existing baseline failures, left alone: the five Desktop tests listed in
  `docs/done/FEATURE-8F0A-PHASE01.md`.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| How the swap is drawn | Two texts in one cell, swapped by `ListBoxItem:pointerover` styles | A pure view concern: no per-hover work in the view model, and the virtualised list re-renders nothing |
| Where the tooltip sits | On the cell, not on either text | Both texts are hit-testable in turn; one tooltip on their parent serves both |
| The hover text in absolute mode | The same `AbsoluteDate` the line already shows | The request is about the relative mode; the age stays in the tooltip |

## Build/test evidence

- Baseline: see `docs/done/FEATURE-8F0A-PHASE01.md`.
- **This dev**, first full run (no fix cycle):
  - `dotnet build Enigma.GitClient.slnx --no-incremental`: 0 warnings, 0 errors.
  - Core unit: 1534 run, 1530 passed, 0 failed, 4 skipped.
  - Core integration: 449 run, 449 passed.
  - Desktop: 2039 run, 2034 passed, 5 failed: the baseline's five and no other.
- Tests added (`HistoryHoverDateTests`, 6):
  - `FormatCompact` is the culture's short date and time in local time (fr-CH, invariant), and empty
    for `MinValue`;
  - `HoverDateText` in relative mode, in absolute mode, and for the uncommitted line;
  - headless, with a real pointer: the hovered line shows the compact date and hides its age, and only
    that line does; moving to another line swaps them back; leaving every line restores the age.
- Documentation sweep (§7): the README's "author, timestamp and short hash on every commit row" stays
  true; no edit.
