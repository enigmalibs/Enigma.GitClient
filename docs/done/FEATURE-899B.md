# FEATURE-899B — Release 6.21.0

**Item:** FEATURE-899B — Release 6.21.0
**Branch:** `feature/feature-899b-release-6-21-0`
**Run:** feature/2026-12-08-committer-release-6-21

## Summary

Cut **6.21.0** in 6.20.0's shape:

- the version in `Directory.Build.props` is 6.21.0. `buildmsi.ps1` reads it from there, so the
  installer it builds is now `artifacts\Enigma.GitClient.6.21.0.msi`;
- `RELEASENOTES.md` starts with a dated `## 6.21.0 — 2026-12-08` section:
  - one section per change a user meets: the details panel's header, fullscreen, the file lists, the
    history's dates;
  - *Fixes*, for BUG-1DD7;
  - *Upgrading from 6.20*;
  - *Dependencies*, *Version*;
- the README callout names 6.21 and sums up 6.20 after it; 6.19's sentence goes. *Features* gains a
  line for the details panel's header;
- `SECURITY.md` supports 6.21.x only;
- xunit.v3 is 4.0.4 (tests only).

The release carries everything built since the `6.20.0` tag, all `DONE`:

- FEATURE-8F0A (four phases);
- BUG-1DD7;
- FEATURE-272A (three phases);
- FEATURE-A097.

## Files/modules touched

- Modified:
  - `Directory.Build.props`
  - `Directory.Packages.props`
  - `RELEASENOTES.md`
  - `README.md`
  - `SECURITY.md`
  - `docs/roadmap.md`, `docs/plan/FEATURE-899B.md`: statuses.
- Created: `docs/done/FEATURE-899B.md`

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| xunit.v3 4.0.3 → 4.0.4 | Applied | A patch, not in a coupled set, used by the tests only |
| Avalonia 12.2.1 | Held at 12.1.4, logged in *Dependencies* | Enigma.Avalonia.Desktop 1.3.0 is still the latest (not in the outdated list). It is built against 12.1.4, and the set moves only with it |
| Microsoft.Extensions.* and ProtectedData 11.0.0 | Not taken | A major, on the .NET 11 train; the app targets `net10.0` |
| README *Features* | One line added, for the header | The README already describes the commit-details dialog, and fullscreen since FEATURE-272A. The header's committer and date are the release's lead change, and *Features* was silent on them |
| *Upgrading from 6.20* behaviour list | Only the two changes to existing behaviour (the hidden filter, the icon buttons) | F11, fullscreen and its Escape are new, not changed |
| `docs/RELEASE.md` | Unchanged | It names no current version: 6.13.0 is the MSI's history |
| *Under the hood* | Left out | No structural change worth a reader's time: the release is features and one fix |
| The five Desktop failures | Recorded here and in the run's report, not fixed | The plan's decision: a release commit changes no product code |

## Deviations & follow-ups

- **Five Desktop tests still fail**, in the baseline and in this dev alike, as they did in 6.20.0. Fix
  them before tagging 6.21.0, as a BUG item:
  - `DialogTargetValidationTests.AFieldProblem_IsSaidAtOnce_AndNoProbeRuns`;
  - `RepositoryWatcherTests.AWatchTheSystemRefuses_CrashesNothing_RefreshesNothing_AndWarnsOnce`;
  - in `HistoryCommandBarTests`:
    - `TheCommands_AreInTheOrderAskedFor_InFiveGroups`;
    - `TheGroups_AreSetApart_ByTheRoomAroundTheirSeparators`;
    - `OnANarrowWindow_TheCommandsGiveUpTheirNames_AndStayOnTheBar`.
- **After merging**, on Windows: run `packaging\windows\buildmsi.ps1` on `main` to build
  `artifacts\Enigma.GitClient.6.21.0.msi`, then install it over 6.20.0 (`docs/RELEASE.md` §6–§7). The
  run did not run the script, because it starts with `git clean -dxf`.
- **This run branch carries two earlier runs** that are not on `develop` yet:
  `feature/2026-12-06-right-panel-and-history` and `feature/2026-12-07-fullscreen-diffs-panel`.
  Merging it into `develop` brings all three.
- Merging into `develop` and `main`, tagging `6.21.0` and pushing are the user's (`docs/RELEASE.md`).
  Nothing here ran them.

## Build/test evidence

- `git tag --list 6.21.0`: empty (6.20.0 is the latest tag).
- Baseline: see `docs/done/FEATURE-A097.md` (Release, the run branch at `f3a870a`):
  - Core unit: 1534 run, 1530 passed, 4 skipped;
  - Core integration: 449 passed;
  - Desktop: 2062 run, 2057 passed, 5 failed.
- **This dev**, first full run, no fix cycle:
  - `dotnet build Enigma.GitClient.slnx -c Release --no-incremental`: 0 warnings, 0 errors. Debug
    (`--no-incremental`): 0 warnings, 0 errors.
  - Core unit: 1540 run, 1536 passed, 4 skipped (FEATURE-A097's six new tests included).
  - Core integration: 449 run, 449 passed.
  - Desktop: 2068 run, 2063 passed, 5 failed: the baseline's five and no other.
  - The version-reading classes, run on their own, all passed:
    - `ProductInformationTests` and `DisplayNameConsistencyTests`: 10;
    - `HostHttpTests`: 18;
    - `AboutDialogTests`: 17.
  - The Release `Enigma.GitClient.Core` and `Enigma.GitClient.Desktop` builds carry
    `6.21.0+18964726…` (the run-branch tip), file version 6.21.0.0.
- `buildmsi.ps1`'s version lookup, replayed read-only (`/Project/PropertyGroup/Version`,
  `^\d+\.\d+\.\d+$`): `version = 6.21.0`, `msi = artifacts\Enigma.GitClient.6.21.0.msi`.
- `dotnet list Enigma.GitClient.slnx package --outdated`, 2026-12-08:
  - xunit.v3 4.0.3 → 4.0.4: applied;
  - the Avalonia set 12.1.4 → 12.2.1: held;
  - Microsoft.Extensions.Hosting, Microsoft.Extensions.Http and ProtectedData 10.0.15 → 11.0.0: not
    taken;
  - nothing else outdated.
- **The notes were checked against the files:**
  - stored formats: no `CurrentVersion` changed since `6.20.0`, and no file under Core's
    configuration changed (`git diff 6.20.0..HEAD`);
  - the tooltips and texts: "Filter the files" (`ChangedFilesPanelView.axaml`); "Not staged" and
    "Staged" (`WorkingTreePanelViewModel`); "Discard everything", "Stash all changes", "Stage
    everything", "Unstage everything" (`WorkingTreePanelView.axaml`); "Leave fullscreen (Esc)",
    "Leave fullscreen (F11)" (`HistoryPageViewModel`); "Pick a file in the panel to see its changes.
    Escape or F11 leaves fullscreen." (`HistoryPageView.axaml`);
  - the date formats: `dddd d MMMM yyyy 'at' HH:mm:ss` (`RelativeTime.FormatAbsolute`), and the
    culture's `g` (`RelativeTime.FormatCompact`, `dd.MM.yyyy HH:mm` in fr-CH, per
    `HistoryHoverDateTests`);
  - the header line's "· authored by" (`CommitRowViewModel.CommitterText`).
- Nothing in this dev ran `git tag`, `git push`, `git clean`, `dotnet pack` or `buildmsi`, or installed
  an MSI.
- Fix budget: 0 cycles.

## Documentation sweep

- The release documents are this dev's subject, and the README edits above are its own. There is no
  `CLAUDE.md`, `AGENTS.md`, `CONTRIBUTING.md` or `CHANGELOG.md`. No further edit.
