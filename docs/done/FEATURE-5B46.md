# FEATURE-5B46 — Release 6.22.0

**Item:** FEATURE-5B46 — Release 6.22.0
**Branch:** `feature/feature-5b46-release-6-22-0`
**Run:** feature/2026-12-09-release-6-22-0

## Summary

Cut **6.22.0** in 6.21.0's shape:

- the version in `Directory.Build.props` is 6.22.0. `buildmsi.ps1` reads it from there, so the
  installer it builds is now `artifacts\Enigma.GitClient.6.22.0.msi`;
- `RELEASENOTES.md` starts with a dated `## 6.22.0 — 2026-12-09` section:
  - one section per change a user meets: renaming a branch on its remote, the stage and unstage
    buttons;
  - *Fixes*, for BUG-2340 and the remote the command bar's *Push* uses;
  - *Upgrading from 6.21*;
  - *Dependencies*, *Version*;
- the README callout names 6.22 and sums up 6.21 after it; 6.20's sentence goes. The *Branch
  management* line of *Features* says a rename carries to the remote;
- `SECURITY.md` supports 6.22.x only;
- Microsoft.Extensions.Hosting, Microsoft.Extensions.Http and ProtectedData are 10.0.16, the .NET 10
  servicing patch.

The release carries everything built since the `6.21.0` tag, all `DONE`:

- BUG-2340;
- FEATURE-4609 (two phases);
- FEATURE-9C35.

## Files/modules touched

- Modified:
  - `Directory.Build.props`
  - `Directory.Packages.props`
  - `RELEASENOTES.md`
  - `README.md`
  - `SECURITY.md`
  - `docs/roadmap.md`, `docs/plan/FEATURE-5B46.md`: statuses.
- Created: `docs/done/FEATURE-5B46.md`

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| Microsoft.Extensions.* and ProtectedData 10.0.15 → 10.0.16 | Applied, the three together | The .NET 10 servicing patch, as 6.20.0 took 10.0.15. Not in the Avalonia set |
| Their 11.0.1 | Not taken | A major, on the .NET 11 train; the app targets `net10.0` |
| Avalonia 12.2.1 | Held at 12.1.4, logged in *Dependencies* | Enigma.Avalonia.Desktop 1.3.0 is still the latest (not in the outdated list). It is built against 12.1.4, and the set moves only with it |
| A vulnerability check | Run (`--vulnerable --include-transitive`), none found, said in *Dependencies* | Cheap, and the notes can then say so |
| README *Features* | The *Branch management* line extended, not a new line | The rename is a branch operation the line already lists; the line said nothing about the remote |
| The notes on other clones | Only that they keep following a name the remote no longer has | Their next push under the old name would publish it again: the notes promise nothing there |
| *Upgrading from 6.21* behaviour list | The three changes to existing behaviour: the rename's default, the command bar's *Push*, the blue buttons | All three change what an existing action does or looks like |
| `docs/RELEASE.md` | Unchanged | It names no current version: 6.13.0 is the MSI's history |
| *Under the hood* | Left out | Core's new members are named under *Version*; nothing structural is worth a reader's time |

## Deviations & follow-ups

- **The Desktop suite was not run** (standing instruction for this Windows machine); it compiles. Not
  one Desktop test of this release's three items has run yet:
  - `HistoryRenameBranchTests` (FEATURE-4609-PHASE02);
  - `RemotesAndSyncTests`, the two BUG-2340 tests;
  - `ToolbarButtonLookTests` and `FileListToolbarTests` (FEATURE-9C35);
  - `AboutDialogTests`, which reads the version.

  **Run the Desktop suite on Linux before tagging 6.22.0.** A failure there is a BUG item of its own.
- **Not yet seen by eye:** the rename dialog's checkbox and note, and the two blue buttons in both
  themes (FEATURE-4609-PHASE02 and FEATURE-9C35 list what to look at).
- **After merging**, on Windows: run `packaging\windows\buildmsi.ps1` on `main` to build
  `artifacts\Enigma.GitClient.6.22.0.msi`, then install it over 6.21.0 (`docs/RELEASE.md` §6–§7). The
  run did not run the script, because it starts with `git clean -dxf`.
- **This run branch carries the 2026-12-09 run** `bugfix/2026-12-09-rename-pills-stage-buttons`,
  which is not on `develop` yet. Merging it into `develop` brings both.
- Merging into `develop` and `main`, tagging `6.22.0` and pushing are the user's (`docs/RELEASE.md`).
  Nothing here ran them.
- `roadmap.py set-status … "IN PROGRESS"` widened the Status column and re-padded every row; the
  `DONE` flip narrowed it back, so the commit changes one row.
- Line endings: the touched files are LF; no CRLF churn.

## Documentation sweep

- The release documents are this dev's subject, and the README edits above are its own. There is no
  `CLAUDE.md`, `AGENTS.md`, `CONTRIBUTING.md` or `CHANGELOG.md`; `docs/review/` is a dated report.
  No further edit.

## Build/test evidence

- `git tag --list 6.22.0`: empty (6.21.0 is the latest tag).
- **Baseline**, taken once for the run, in Release, on Windows, on the run branch at `398b9c6` (the
  starting `bugfix/2026-12-09-rename-pills-stage-buttons` @ `591ab10`, plus the planning commit):
  - `dotnet build Enigma.GitClient.slnx -c Release --no-incremental`: 0 warnings, 0 errors.
  - `dotnet test --project tests/Enigma.GitClient.Core.UnitTests/Enigma.GitClient.Core.UnitTests.csproj -c Release --no-build`:
    1615 total, 1612 passed, 3 skipped, 0 failed.
  - `dotnet test --project tests/Enigma.GitClient.Core.IntegrationTests/Enigma.GitClient.Core.IntegrationTests.csproj -c Release --no-build`:
    470 total, 468 passed, 2 skipped (file modes on Windows), 0 failed, in 8 min 22 s.
  - `Enigma.GitClient.Desktop.UnitTests`: **compiled, not run** (standing instruction).
- **This dev**, first full run, no fix cycle, with the same commands:
  - Release build (`--no-incremental`): 0 warnings, 0 errors. Debug (`--no-incremental`): 0 warnings,
    0 errors.
  - Core unit: 1615 total, 1612 passed, 3 skipped, 0 failed.
  - Core integration: 470 total, 468 passed, 2 skipped (the baseline's two:
    `UnifiedDiffParserAgainstRealGitTests.Parse_ReadsAPureModeChangeFromLiveOutput`,
    `DiffServiceTests.GetChangedFilesAsync_HandlesAModeChange`), 0 failed, in 7 min 57 s.
  - Desktop: **compiled, not run**.
  - The version-reading classes, run on their own (`--filter-class`): `ProductInformationTests`,
    `HostHttpTests`, `DisplayNameConsistencyTests`, `WindowsInstallerIdentityTests`: 29 passed.
  - The Release `Enigma.GitClient.Core` and `Enigma.GitClient.Desktop` builds carry
    `6.22.0+398b9c6a…` (the run-branch tip), file version 6.22.0.0 (`FileVersionInfo`). The Desktop
    `deps.json` resolves the three servicing packages at 10.0.16.
- `buildmsi.ps1`'s version lookup, replayed read-only (`/Project/PropertyGroup/Version`,
  `^\d+\.\d+\.\d+$`): `version = 6.22.0`, `msi = artifacts\Enigma.GitClient.6.22.0.msi`.
- `dotnet list Enigma.GitClient.slnx package --outdated`, 2026-12-09 (and `--highest-minor`):
  - Microsoft.Extensions.Hosting, Microsoft.Extensions.Http and ProtectedData 10.0.15 → 10.0.16:
    applied; 11.0.1: not taken;
  - the Avalonia set 12.1.4 → 12.2.1 (Avalonia, Desktop, Themes.Fluent, Fonts.Inter, Headless, Skia):
    held;
  - nothing else outdated. `--vulnerable --include-transitive`: no vulnerable package in any project.
- **The notes were checked against the files:**
  - stored formats: no `CurrentVersion` changed since `6.21.0` (`git diff 6.21.0..HEAD -- src`):
    `AppSettings` 7, `RepositoryListStore` 1, `HostAccountService` 2, `TokenStore` 1,
    `IdentityProfileStore` 1, `HiddenBranchStore` 1; `packaging/` unchanged, so the Enigma.Msi line
    stands;
  - the dialog: "New name", `Rename it on "<remote>" too` and its note
    (`RenameBranchDialogView.axaml`, `RenameBranchDialogViewModel`), `"<remote>" already has a branch
    called "<name>".`;
  - the bar: `Renamed on "<remote>" too`, `"<remote>" now has "<new>" in place of "<old>", and the
    branch follows it.`, `… was not renamed: untick the remote in the dialog to rename it here only.`
    (`BranchOperations`);
  - the refusals and `Nothing was renamed.` (`RemoteRenameRefusal`);
  - "Stage everything", "Unstage everything", their + and − glyphs and the `toolbar primary` class
    (`WorkingTreePanelView.axaml`);
  - the push's remote and upstream rule (`PushRequest.ForBranch`).
- Nothing in this dev ran `git tag`, `git push`, `git clean`, `dotnet pack` or `buildmsi`, or installed
  an MSI.
- Fix budget: 0 cycles.
