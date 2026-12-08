# FEATURE-272A-PHASE02 — F11 toggles, Escape leaves

## Summary

Fullscreen now has its keys:

- **F11** turns fullscreen on and off while a line is selected, wherever the focus is in the window.
  It is ignored while a content dialog is open over the page.
- **Escape** leaves fullscreen, one step at a time. A file list's filter box keeps its own Escape (its
  text, then the box), and a dialog over the page keeps its Escape too. Escape then leaves fullscreen
  with the diff still open. The next Escape puts the diff away, as before.
- **Ctrl+F** no longer opens the graph's search bar in fullscreen, where that bar is hidden. The diff
  viewer's own Ctrl+F still works.
- **Focus** stays inside the page:
  - going fullscreen from the command bar or the search box moves the focus to the diff area;
  - closing the diff in fullscreen moves a focus that was in the diff to the diff area;
  - leaving fullscreen moves a focus left on a hidden control to the diff area, or to the graph.
- The tooltips name the keys: "Show the diff and the panel in fullscreen (F11)" / "Leave fullscreen
  (F11)" on the toggle, and "Leave fullscreen (Esc)" on the ✕. The empty state says "Escape or F11
  leaves fullscreen."

## Files/modules touched

- Modified: `src/Enigma.GitClient.Desktop/Views/Pages/HistoryPageView.axaml.cs`
- Modified: `src/Enigma.GitClient.Desktop/Views/Pages/HistoryPageView.axaml`
- Modified: `src/Enigma.GitClient.Desktop/ViewModels/Pages/HistoryPageViewModel.cs`
- Modified: `tests/Enigma.GitClient.Desktop.UnitTests/HistoryFullscreenTests.cs`
- Modified: `docs/roadmap.md`, `docs/plan/FEATURE-272A.md`

## Deviations & follow-ups

- None against the plan.
- Pre-existing baseline failures, left alone: the five Desktop tests in
  `docs/done/FEATURE-272A-PHASE01.md`.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| Where F11 is handled | A tunnelling handler on the page's window, attached and detached with the page | As `RepositoriesPageView` does. F11 works with the focus on nothing, and a page that is not shown is detached and hears nothing |
| Where Escape is handled | The page's existing tunnelling handler, with a fullscreen step after the filter box, the search box and the dialog check | One place keeps the order of what Escape backs out of |
| Where the focus goes | The diff area (`DiffPage`, focusable), never a particular file or line | It is always shown in fullscreen, and the page's keys reach it |

## Build/test evidence

- Baseline: see `docs/done/FEATURE-272A-PHASE01.md`.
- **This dev**, first full run, no fix cycle:
  - `dotnet build Enigma.GitClient.slnx --no-incremental`: 0 warnings, 0 errors.
  - Core unit: 1534 run, 1530 passed, 4 skipped.
  - Core integration: 449 passed.
  - Desktop: 2059 run, 2054 passed, 5 failed: the baseline's five and no other.
- Tests added to `HistoryFullscreenTests` (8; the file now holds 16):
  - F11 on and off, for a commit and for the working tree;
  - F11 does nothing with no line, or under an open dialog;
  - Escape leaves fullscreen, then puts the diff away;
  - Escape in a filter box clears it, puts it away, then leaves fullscreen;
  - F11 from the search box, and from a command-bar button, leaves the focus in the page, so the next
    Escape reaches it;
  - closing the diff in fullscreen keeps the focus in the page;
  - Ctrl+F in fullscreen leaves the search bar closed, and opens it once fullscreen is left.
- Mutation check: with the new focus moves disabled, the two focus tests fail. They pass with the moves
  in place. The diff-closing test first passed without the fix, because it focused the diff area
  itself. It now focuses the diff's back button, and the helper ignores a focus left on a hidden
  control.
- PHASE01's tests now expect the tooltips with their key hints.
- Documentation sweep (§7): nothing in the README or `docs/` describes these keys yet. PHASE03 adds the
  README line. No edit.
