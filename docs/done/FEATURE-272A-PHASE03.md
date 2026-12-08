# FEATURE-272A-PHASE03 — The window's chrome steps aside

## Summary

In fullscreen, the diffs and the details panel now take the whole window, not just the page. The
window's repository strip, the four bands under it (operation, sign-in notice, submodule notice,
submodule on no branch) and the navigation rail are hidden while the history is in fullscreen. They
come back as they were when it ends, each band with its own reason to show.

- `MainWindowViewModel.IsFullscreen` follows `HistoryPageViewModel.IsFullscreen`.
- The info bar moves to the window's left edge while the rail is hidden, and back after.
- The README's feature list says how to go fullscreen and how to leave it.

## Files/modules touched

- Modified: `src/Enigma.GitClient.Desktop/ViewModels/MainWindowViewModel.cs`
- Modified: `src/Enigma.GitClient.Desktop/Views/MainWindow.axaml`
- Modified: `src/Enigma.GitClient.Desktop/Views/MainWindow.axaml.cs`
- Modified: `README.md`
- Created: `tests/Enigma.GitClient.Desktop.UnitTests/MainWindowFullscreenTests.cs`
- Modified: `docs/roadmap.md`, `docs/plan/FEATURE-272A.md`

## Deviations & follow-ups

- The operation banner had no name. It is now `OperationBand`, so it can be found the way the other
  bands are.
- `InfoBarPlacement` is unchanged. The window passes a rail width of 0 while the rail is hidden, and
  places the bar again when the rail's `IsVisible` changes.
- Pre-existing baseline failures, left alone: the five Desktop tests in
  `docs/done/FEATURE-272A-PHASE01.md`.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| How the strip and the bands are hidden together | One top-docked vertical `StackPanel` (`WindowBands`) around them, bound to `!IsFullscreen` | It stacks them as the `DockPanel` did, keeps every band's own binding and name, and gives one switch instead of five `MultiBinding`s |
| What re-places the info bar | The rail's `IsVisible` change, read in `MainWindow`'s code-behind | The bar follows the rail, whatever hides it. The placement stays the one tested function |

## Build/test evidence

- Baseline: see `docs/done/FEATURE-272A-PHASE01.md`.
- **This dev**, first full run, no fix cycle:
  - `dotnet build Enigma.GitClient.slnx --no-incremental`: 0 warnings, 0 errors.
  - Core unit: 1534 run, 1530 passed, 4 skipped.
  - Core integration: 449 passed.
  - Desktop: 2062 run, 2057 passed, 5 failed: the baseline's five and no other.
- Tests added (`MainWindowFullscreenTests`, 3, the real `MainWindow` over a real repository):
  - the window's view model follows the history's fullscreen, and raises its change;
  - F11 in the window hides the strip, every band (all four forced visible) and the rail, and the page
    then fills the window exactly; Escape brings them all back, and the page is beside the rail again;
  - the info bar starts at the window's edge, at the width for no rail, in fullscreen, and right of the
    rail otherwise.
- Mutation check: with the rail-visibility re-placement disabled, the info bar test fails.
- `InfoBarPlacementTests` and `MainWindowShellTests` pass unchanged.
- Documentation sweep (§7): `README.md` has the line the plan calls for, after the diff bullets.
  Nothing else in the README or `docs/RELEASE.md` describes the window's chrome. No other edit.
