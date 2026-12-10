# FEATURE-5B46 — Release 6.22.0

**Status:** TODO
**Type:** FEATURE
**Branch:** `feature/feature-5b46-release-6-22-0`
**Run:** feature/2026-12-09-release-6-22-0

## Objective

Cut **6.22.0** with the `dotnet-release` skill, using FEATURE-899B (6.21.0) as the template. The
release covers:

- the version;
- the release notes for what 6.22.0 adds beyond 6.21.0;
- the README callout, and any README line the release's changes left stale;
- `SECURITY.md`;
- `docs/RELEASE.md`, where it names a version;
- a dependency check;
- a Release pre-flight: the build, and the suites this machine may run.

## Context & constraints

- **An app, not a package.** `docs/RELEASE.md` is the runbook. A release is a bare `X.Y.Z` tag on
  `main`. The version lives in `Directory.Build.props` (`6.21.0` today). `buildmsi.ps1` reads it from
  there and has no version of its own.
- **The version rule is the user's:** `x.y.z` → `x.(y+1).z` → 6.22.0 (z is 0).
- **6.22.0 carries** everything built since the `6.21.0` tag (`main` @ `6a88067`;
  `git log 6.21.0..HEAD`), all `DONE`:
  - BUG-2340: a push re-tracks an upstream the remote no longer has. The command bar's *Push* now
    goes to the remote the branch follows, and records the upstream when the old one is gone.
  - FEATURE-4609, *Rename a branch on its remote too*:
    - PHASE01: `IBranchService.RenameWithRemoteAsync`, one atomic push with two leases, the name
      given back on any refusal;
    - PHASE02: the rename dialog's `Rename it on "origin" too` checkbox, ticked for a branch
      published under its own name, behind the push guard.
  - FEATURE-9C35: *Stage everything* and *Unstage everything* are blue (`Button.toolbar.primary`).
- **The starting point** is `bugfix/2026-12-09-rename-pills-stage-buttons` @ `591ab10`. It holds the
  2026-12-09 run, which is not merged into `develop` yet. The user merges this run branch, which
  carries it.
- **Stored formats:** no `CurrentVersion` changed since `6.21.0` (`git diff 6.21.0..HEAD -- src`), to
  be confirmed at build time against `AppSettings`, `RepositoryListStore`, `HostAccountService`,
  `TokenStore`, `IdentityProfileStore` and `HiddenBranchStore`.
- **Core's public surface gains** `PushRequest.ForBranch`, `RemoteCounterpart`,
  `RemoteRenameRefusal`, `IBranchService.RenameWithRemoteAsync` and
  `BranchService.BuildRemoteRenameArguments`. Core is not published, and earlier minors added
  interface members too (6.20.0's `ISettingsService.Load`).
- `SECURITY.md` supports only the latest minor line.
- The Avalonia set moves only as a whole, and only with Enigma.Avalonia.Desktop. 6.21.0 held it at
  12.1.4 with Enigma.Avalonia.Desktop 1.3.0.
- **This machine is Windows.** The Core unit and integration suites run here; the Desktop suite is
  compiled, not run (standing instruction). Its new tests (`HistoryRenameBranchTests`,
  `RemotesAndSyncTests`, `ToolbarButtonLookTests`, `FileListToolbarTests`, `AboutDialogTests`) have
  never been run, so running the Desktop suite on Linux is a gate before tagging.
- The Core integration suite takes 8–11 minutes here: run it in the background, output to a file.
- Never tag, push or merge into `develop`/`main` inside the run. Never run `buildmsi.ps1`: it starts
  with `git clean -dxf`.

## Steps

1. Check that `git tag --list 6.22.0` is empty.
2. `Directory.Build.props`: `<Version>6.22.0</Version>`.
3. `RELEASENOTES.md`: a dated `## 6.22.0 — <date>` section on top, in 6.21.0's shape:
   - a summary list;
   - one section per user-facing change:
     - renaming a branch on its remote (what is offered, when, what it does, what it refuses);
     - the blue stage and unstage buttons;
   - *Fixes*: BUG-2340, and the remote the command bar's *Push* uses;
   - *Upgrading from 6.21*: the MSI and `install.sh`, the stored formats and going back, and what now
     behaves differently;
   - *Dependencies*;
   - *Version*.

   Every label, sentence, path and number the notes quote is checked against the files.
4. `README.md`:
   - the callout names 6.22 and sums up 6.21 after it. 6.20's sentence goes. The older upgrade notes
     stay;
   - *Features* checked against the release's changes, and fixed only where it is wrong or silent on
     a shipped change a reader would look for.
5. `SECURITY.md`: 6.22.x supported; 6.21.x no longer.
6. `docs/RELEASE.md`: any line naming the current version is brought to 6.22.0. History stays.
7. Dependency check (`dotnet list Enigma.GitClient.slnx package --outdated`), logged:
   - non-coupled patch and minor bumps are applied;
   - the Avalonia set is held unless Enigma.Avalonia.Desktop moved with it;
   - the .NET 11 majors are not taken.
8. Pre-flight in Release, on Windows:
   - a clean build (`--no-incremental`) with zero warnings, the Debug build too;
   - the Core unit and Core integration suites against the run's baseline, with no new failure;
   - the Desktop suite compiled, not run;
   - the built Core and Desktop assemblies carry `6.22.0` (`FileVersionInfo`);
   - the Core version-reading tests pass on their own;
   - `buildmsi.ps1`'s version lookup, replayed read-only, gives `Enigma.GitClient.6.22.0.msi`.

## Acceptance criteria

- The Release and Debug builds are clean, with zero warnings.
- The Core unit and Core integration suites show no failure the baseline lacks. The Desktop suite
  compiles; that it was not run is said in the done doc and the run's report.
- The built assemblies carry 6.22.0, and the Core version-reading tests pass
  (`ProductInformationTests`, `HostHttpTests`, `DisplayNameConsistencyTests`,
  `WindowsInstallerIdentityTests`).
- `RELEASENOTES.md` covers BUG-2340, FEATURE-4609 and FEATURE-9C35, with *Upgrading from 6.21*. Its
  quoted labels, sentences and numbers match the files.
- The README callout names 6.22.
- `SECURITY.md` supports 6.22.x only.
- Nothing in the dev runs `git tag`, `git push`, `git clean`, `dotnet pack` or `buildmsi`, or
  installs an MSI.

## Out of scope

- NuGet packaging, building the MSI, and moving the Avalonia set on its own.
- Running the Desktop suite on this machine, and fixing anything it would find: that is a BUG item
  of its own, on Linux.
- Merging into `develop`/`main` and tagging: the user does these after the run.

## Decisions taken autonomously

| Question | Chosen | Why | Alternatives rejected |
|---|---|---|---|
| Version number | 6.22.0 | The user's rule, x.y+1.z with z = 0. The release adds features and breaks nothing: a minor release | 6.21.1 (the remote rename is a feature); 7.0.0 (nothing breaks) |
| What it carries | Every item since the `6.21.0` tag | The history is linear: the tag's descendants are the release | Releasing a subset (impossible without rewriting history) |
| Starting point | The current `HEAD`, `bugfix/2026-12-09-rename-pills-stage-buttons` @ `591ab10` | The run rule is to cut from `HEAD`, and it holds the unreleased run | Cutting from `main` (would release nothing new) |
| Shape of the notes | 6.21.0's, without *Under the hood* unless a change needs it | House shape | One section per phase |
| README callout | 6.22, then 6.21; 6.20's sentence goes | House shape: the newest two releases, then the older upgrade notes | Keeping 6.20's sentence |
| README *Features* | The branch-management line says a rename can carry to the remote | It is the release's lead change, and the line lists *rename* with no word on the remote. 6.21.0 added a line on the same grounds | Leaving it (FEATURE-4609-PHASE02's sweep found it still true, not complete) |
| The Desktop suite | Compiled, not run; flagged as a gate before tagging | Standing instruction for this Windows machine. Three of the four items' Desktop tests have never run | Running it (forbidden here); patching its Windows teardown (BUG-6EAA, abandoned) |
| Dependencies | Non-coupled patch and minor bumps applied. The Avalonia set held unless Enigma.Avalonia.Desktop moved. The .NET 11 majors not taken | House rule from earlier releases; the app targets `net10.0` | Bumping everything |
| Pre-flight configuration | Release, with the baseline in Release too. The Debug build checked for warnings | `docs/RELEASE.md` pre-flights in Release, and a baseline compares only in the same configuration | Debug only |
| Reading the built version | `FileVersionInfo` in PowerShell | `docs/RELEASE.md` uses `strings`, which Windows lacks; the product version carries the same `X.Y.Z+<sha>` | Installing binutils |
| Installer | No edit to `buildmsi`. Its version lookup is replayed read-only | It reads `Directory.Build.props` | Hard-coding the version; running the script (`git clean -dxf`) |
| Phasing | One phase | A routine release (`dotnet-release`) | Splitting the docs from the version |
