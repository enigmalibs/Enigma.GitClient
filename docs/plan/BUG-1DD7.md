# BUG-1DD7 — Uncommitted line after external commit

**Status:** DONE
**Type:** BUG
**Branch:** `bugfix/bug-1dd7-external-commit`
**Run:** feature/2026-12-06-right-panel-and-history

## Objective

The reader has the uncommitted line selected, with one of its files' diff on screen. Then another tool
commits the work (an AI agent, a terminal, another client). The page breaks and stays broken: the
panel's lists are empty and the diff page shows nothing. The page must go back to the history instead,
with no line selected.

## Context & constraints

- **Cause.** The automatic refresh (`MainWindowViewModel` → `HistoryPageViewModel.RefreshInPlaceAsync`,
  or `RefreshWorkingTreeAsync` → `ReadWorkingTreeAsync`) first has the working-tree panel read the tree.
  The panel finds nothing left: the picked file is gone, `SelectedChange` becomes `null`, and
  `OnWorkingTreeSelectionChanged` clears the diff. The diff page is still open (`IsDiffViewOpen`), so
  the refresh only records `_refreshPending` and returns: "the redraw waits for the diffs to close".
  Nothing closes them. The uncommitted line stays selected over an empty panel, and the diff page
  stays open with nothing in it.
- **Without a diff open** it already works: `ReloadKeepingPlaceAsync` cannot select the uncommitted line
  again, so the selection and the panel go (`HistoryPageTests.ThePanel_GoesWhenItsLineDoes`).
- **The in-app commit** already handles it: `OnWorkingTreeChanged` closes the diff when the panel has
  no file left (`IsDiffViewOpen && IsWorkingTreeShown && WorkingTree.SelectedChange is null`).
- **Closing the diff runs the held redraw:** `IsDiffViewOpen`'s setter calls `ReloadKeepingPlaceAsync`
  when `_refreshPending` is set.
- "Show what it changed" opens the diff before the files are read (`ShowWorkingTreeAsync` picks the
  first file once they arrive): the fix must not close a diff waiting for its files.

## Steps

1. `HistoryPageViewModel`: one helper does what `OnWorkingTreeChanged` does today: it closes the
   diff when it shows the working tree and the panel has no file picked any more (a diff of nothing).
   `OnWorkingTreeChanged` calls it.
2. `RefreshInPlaceAsync` and `ReadWorkingTreeAsync` call it right after the working tree is read,
   before deciding whether to redraw or to wait. A diff of nothing is then closed first, and the redraw
   runs at once:
   - the work was all committed: the uncommitted line goes, and with it the selection, the panel and
     the diff — the history is shown with no line selected;
   - part of it was committed and the file on screen with it: the diff closes, and the uncommitted
     line stays selected with what is left.
3. Tests (headless, a real repository):
   - uncommitted line selected, a file's diff open, the work committed by `git` outside the app, then
     the refresh the watcher would run: the diff page is closed, no line is selected, the details panel
     is closed, and there is no uncommitted line;
   - the same through the working-tree-only refresh (`RefreshWorkingTreeAsync`) after the commit;
   - a partial commit of the file on screen: the diff closes, the uncommitted line is still selected
     with the remaining file;
   - "Show what it changed" on the uncommitted line still opens the diff on its first file.

## Acceptance criteria

- After an external commit of all the uncommitted work, with the uncommitted line selected and a diff
  open, the page shows the history with no line selected and no details panel.
- No other refresh behaviour changes (the existing in-place refresh and diff tests stay green).
- Zero new warnings; the whole suite green against the run's baseline.

## Out of scope

- Deselecting the uncommitted line after an external commit that leaves work in it and does not touch
  the file on screen.
- Changing when the automatic refresh fires.

## Decisions taken autonomously

| Question | Chosen | Why | Alternatives rejected |
|---|---|---|---|
| What triggers the fix | A diff of a working-tree file that has left both lists is closed at once, which lets the held redraw run; the line, if gone, takes the selection and the panel with it | That is the broken state described (an empty list, an empty diff); the in-app commit already behaves so | Deselecting on any external commit (would throw away the reader's place while work remains, unlike the in-app partial commit) |
| Where the check lives | One helper shared by the in-app path and both automatic refreshes | One rule for "a diff of nothing", in one place | A close in `OnWorkingTreeSelectionChanged` (it also fires while "Show what it changed" waits for the files, and would close that diff) |
| A partial external commit of the file on screen | The diff closes; the uncommitted line stays selected | The line still stands for work; the panel lists it | Clearing the selection too |
