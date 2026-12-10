# FEATURE-9C35 — Blue stage-all and unstage-all buttons

**Status:** DONE
**Type:** FEATURE
**Branch:** `feature/feature-9c35-blue-stage-buttons`
**Run:** bugfix/2026-12-09-rename-pills-stage-buttons

## Objective

Since FEATURE-8F0A-PHASE02 each file list of the working directory has one row of tools, and *Stage
everything* and *Unstage everything* are two framed icons among the others: the most used buttons of
the panel are hard to find. Paint both in the application's blue — the blue of a dialog's confirm
button — so they are the first thing the eye finds on their row.

## Context & constraints

- `src/Enigma.GitClient.Desktop/Views/Panels/WorkingTreePanelView.axaml` puts the buttons in each
  list's `Tools`: `DiscardAll` (`toolbar danger`), `StashAll`, `StageAll` over the unstaged files;
  `UnstageAll` over the staged ones. All are `Button.toolbar`: a glyph in a one-pixel grey frame.
- The blue of a dialog's confirm button is `ActionAccentBrush`, with `ActionAccentForegroundBrush`
  for what is drawn on it and `ActionAccentHoverBrush` / `ActionAccentPressedBrush` for its states.
  Both themes define them (`Themes/Graph.axaml`).
- `Themes/Styles.axaml` already has two coloured toolbar buttons:
  - `Button.toolbar.back`: blue with a white arrow, never disabled, so it has no disabled look;
  - `Button.toolbar.danger`: red while it can be pressed, the ordinary disabled toolbar button
    otherwise — "a red button that does nothing would say 'careful' about nothing".
- `StageAllCommand` and `UnstageAllCommand` cannot run while their list is empty, so the buttons are
  disabled then.
- `Button.accent` is "the one button on a page that performs the page's whole purpose. Exactly one
  per page". On this page it is *Commit*, a labelled button. The new look is for an icon button on a
  list's row of tools, and its comment says how the two differ.
- In Avalonia the later style wins: the new styles come after the toolbar's own states.
- `Enigma.GitClient.Desktop.UnitTests` is compiled, not run, on this machine (standing instruction).

## Steps

1. `Themes/Styles.axaml`: `Button.toolbar.primary`, after the back button's styles and modelled on
   `Button.toolbar.danger`:
   - blue fill, white glyph, no frame;
   - the accent's hover and pressed blues;
   - disabled: the ordinary disabled toolbar button.
2. `WorkingTreePanelView.axaml`: `Classes="toolbar primary"` on `StageAll` and `UnstageAll`. Their
   icons, tooltips, automation names, commands, size and place do not change.
3. Tests (Desktop: written and compiled, not run)
   - `ToolbarButtonLookTests`: a primary toolbar button is blue with a white glyph, and plain when it
     cannot be pressed — the red button's test, in blue;
   - `FileListToolbarTests`: `StageAll` and `UnstageAll` carry the class, `StashAll` does not, and
     `DiscardAll` is still the red one.

## Acceptance criteria

- `StageAll` and `UnstageAll` are painted in `ActionAccentBrush` with a glyph in
  `ActionAccentForegroundBrush` while they can be pressed, in the dark and the light theme.
- Under the pointer and pressed they take the accent's hover and pressed blues.
- With an empty list they look like any disabled toolbar button.
- *Discard everything* is still red and *Stash all changes* still plain. No button moved or changed
  size, so both rows still fit the panel at its default width.
- The solution builds with no new warning. The Core suites pass, bar the baseline's failures. The
  Desktop tests compile.

## Out of scope

- Moving, enlarging or labelling the buttons.
- An orange palette: the themes have none for a button.
- The other blue controls of the page (the back arrow, *Commit*).

## Decisions taken autonomously

| Question | Chosen | Why | Alternatives rejected |
|---|---|---|---|
| Blue or orange for *Unstage everything*? | Blue, as *Stage everything* | Unstaging loses nothing, so it has nothing to warn about. Orange is the application's warning colour, and a lone orange button would make the least needed of the row's actions the loudest. The glyphs (+ and −), the tooltips and the lists' titles tell the two apart | Orange: it would also need a new palette of four brushes in two themes |
| Which blue? | `ActionAccentBrush` and its hover and pressed brushes | It is the confirm button's blue, which is what the draft asks for, and the back button already uses that family | A new colour |
| How is it styled? | A new class, `Button.toolbar.primary` | `Button.accent` sets a labelled button's padding and weight and is one per page; `Button.toolbar.back` names one button and has no disabled look | Putting `accent` or `back` on the buttons |
| What does a disabled one look like? | The ordinary disabled toolbar button | A blue button that does nothing draws the eye to nothing — the red button's rule | A faded blue |
| Four blue controls on one page? | Accepted, and said here | The draft asks for it, and stage, then commit, is the page's main path. The back arrow is less alone as "the first thing the eye finds" | Refusing the request, or repainting the back arrow |
| How is it verified? | Tests written and compiled, not run; the look is to be checked by eye | Standing instruction for this machine | Running a subset of the Desktop suite |
