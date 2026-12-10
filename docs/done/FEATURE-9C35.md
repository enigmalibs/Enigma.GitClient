# FEATURE-9C35 — Blue stage-all and unstage-all buttons

**Item:** FEATURE-9C35 — Blue stage-all and unstage-all buttons
**Branch:** `feature/feature-9c35-blue-stage-buttons`
**Run:** bugfix/2026-12-09-rename-pills-stage-buttons

## Summary

*Stage everything* and *Unstage everything* are now painted in the application's blue, with a white
glyph: the blue of a dialog's confirm button (`ActionAccentBrush`). Each is the one blue button of
its row of tools, so it is the first thing the eye finds there.

- A new look, `Button.toolbar.primary`, in `Themes/Styles.axaml`: blue fill, white glyph, no frame;
  the accent's lighter blue under the pointer and its darker blue pressed.
- **Blue only while it can be pressed.** With an empty list the button is the ordinary disabled
  toolbar button, as the red *Discard everything* is: a blue button that does nothing would draw the
  eye to nothing.
- Both buttons are blue. *Unstage everything* is not orange: see the plan's decisions.
- Nothing moved or changed size. The icons, tooltips, automation names and commands are the same;
  *Discard everything* is still red and *Stash all changes* still plain.

## Files / modules touched

**Created**

- `docs/done/FEATURE-9C35.md`

**Modified**

- `src/Enigma.GitClient.Desktop/Themes/Styles.axaml`: `Button.toolbar.primary` and its states.
- `src/Enigma.GitClient.Desktop/Views/Panels/WorkingTreePanelView.axaml`: the class on `StageAll` and
  `UnstageAll`.
- `tests/Enigma.GitClient.Desktop.UnitTests/ToolbarButtonLookTests.cs`
- `tests/Enigma.GitClient.Desktop.UnitTests/FileListToolbarTests.cs`
- `docs/roadmap.md`, `docs/plan/FEATURE-9C35.md`: statuses.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| Where the styles sit | Right after the way back's, before the row actions' | After the toolbar's own states, which they have to beat, and beside the other blue toolbar button |
| The frame | Transparent, in every state | As the way back and the red button: a grey frame around a blue plate is noise |
| Tests the plan did not list | The size of a primary button beside a plain one; the four colours in both themes; in the real panel, the paint of both buttons and the disabled look once everything is staged | "No button moved or changed size", "in the dark and the light theme" and "with an empty list" are acceptance criteria |

## Deviations & follow-ups

- **Desktop tests: written and compiled, not run** (standing instruction for this machine). This item
  is Desktop only, so nothing of it was executed here: run `ToolbarButtonLookTests` and
  `FileListToolbarTests` where the Desktop suite runs.
- **The look was not seen.** Check by eye, in both themes: the blue of the two buttons against the
  panel, and the row with *Discard everything* in red two buttons away from *Stage everything* in
  blue.
- The page now has up to four blue controls (the way back, the two buttons, *Commit*), as the plan
  accepted.
- Line endings: the touched files are LF; no CRLF churn.

## Documentation sweep

Nothing edited. The README does not describe these buttons. The release notes of 6.21.0 name them
and their glyphs, not their colour, and stay true.

## Build/test evidence

- Baseline: see `docs/done/BUG-2340.md` (0 warnings; Core unit and integration with no failure;
  Desktop compiled, not run).
- `dotnet build Enigma.GitClient.slnx -c Release --no-incremental`: 0 warnings, 0 errors.
- Core unit: 1615 total, 1612 passed, 3 skipped, 0 failed.
- Core integration: 470 total, 468 passed, 2 skipped (file modes on Windows), 0 failed.
- `Enigma.GitClient.Desktop.UnitTests`: **compiled, not run** (standing instruction).
- **Tests added** (Desktop, compiled only)
  - `ToolbarButtonLookTests`, 4 cases: a primary button is blue with a white glyph and no frame,
    under the pointer and pressed too, the ordinary disabled button when it cannot be pressed, and
    blue again after; it is the size of the plain button beside it; its four colours are defined in
    the dark and the light theme.
  - `FileListToolbarTests`, 1 case, in the real panel: `StageAll` and `UnstageAll` carry the class
    and are painted, `StashAll` is plain and the same size as they are, `DiscardAll` is still the
    red one; with everything staged, `StageAll` is the disabled toolbar button and `UnstageAll`
    keeps its blue.
- Fix budget: 0 cycles of 3.
