# FEATURE-899B — Release 6.21.0

**Status:** DONE
**Type:** FEATURE
**Branch:** `feature/feature-899b-release-6-21-0`
**Run:** feature/2026-12-08-committer-release-6-21

## Objective

Cut **6.21.0** with the `dotnet-release` skill, using FEATURE-A173 (6.20.0) as the template. The
release covers:

- the version;
- the release notes for what 6.21.0 adds beyond 6.20.0;
- the README callout, and any README line the release's changes left stale;
- `SECURITY.md`;
- `docs/RELEASE.md`, where it names a version;
- a dependency check;
- a Release pre-flight, all three suites.

## Context & constraints

- **An app, not a package.** `docs/RELEASE.md` is the runbook. A release is a bare `X.Y.Z` tag on
  `main`. The version lives in `Directory.Build.props` (`6.20.0` today). `buildmsi.ps1` reads it from
  there and has no version of its own.
- **The version rule is the user's:** `x.y.z` → `x.(y+1).z` → 6.21.0 (z is 0).
- **6.21.0 carries** everything built since the `6.20.0` tag (`git log 6.20.0..HEAD`), all `DONE`:
  - FEATURE-8F0A, *Right panel and history date polish*:
    - the file filter behind a toggle;
    - one toolbar row per file list;
    - the commit's date in the details header;
    - the exact date on a hovered history line.
  - BUG-1DD7: the uncommitted line's diff is put away when another tool commits its file.
  - FEATURE-272A, *Near-fullscreen diffs and panel*:
    - the fullscreen mode on the history page;
    - F11 toggles it and Escape leaves it;
    - the window's chrome steps aside.
  - FEATURE-A097 (this run): the committer above the details date.
- **The starting point** is `feature/2026-12-07-fullscreen-diffs-panel` @ `a2f23a5`. It holds the
  2026-12-06 and 2026-12-07 runs, which are not merged into `develop` yet. The user merges this run
  branch, which carries them all.
- **Stored formats:** the version of each stored format is checked against `6.20.0` at build time
  (`AppSettings`, `RepositoryListStore`, `HostAccountService`, `TokenStore`, `IdentityProfileStore`,
  `HiddenBranchStore`).
- `SECURITY.md` supports only the latest minor line.
- The Avalonia set moves only as a whole, and only with Enigma.Avalonia.Desktop. 6.20.0 held it at
  12.1.4 with Enigma.Avalonia.Desktop 1.3.0.
- **This machine is Linux.** All three suites run here.
- **Five Desktop tests already fail** in 6.20.0 and in FEATURE-272A's baseline:
  - `DialogTargetValidationTests.AFieldProblem_IsSaidAtOnce_AndNoProbeRuns`;
  - `RepositoryWatcherTests.AWatchTheSystemRefuses_CrashesNothing_RefreshesNothing_AndWarnsOnce`;
  - three in `HistoryCommandBarTests`.

  The release records them and does not fix them.
- Never tag, push or merge into `develop`/`main` inside the run. Never run `buildmsi.ps1`: it starts
  with `git clean -dxf`.

## Steps

1. Check that `git tag --list 6.21.0` is empty.
2. `Directory.Build.props`: `<Version>6.21.0</Version>`.
3. `RELEASENOTES.md`: a dated `## 6.21.0 — <date>` section on top, in 6.20.0's shape:
   - a summary list;
   - one section per user-facing change:
     - the details panel's header (the date, the committer);
     - the file lists' toolbar and filter;
     - the date on a hovered line;
     - fullscreen;
     - the uncommitted line after an outside commit;
   - *Upgrading from 6.20*: the MSI and `install.sh`, the stored formats and going back, and what now
     behaves differently;
   - *Dependencies*;
   - *Version*.

   Every key, path, menu and button text, and number the notes quote is checked against the files.
4. `README.md`:
   - the callout names 6.21 and sums up 6.20 after it. 6.19's sentence goes. The older upgrade notes
     stay;
   - *Features* checked against the release's changes, and fixed only where it is wrong or silent on
     a shipped change a reader would look for.
5. `SECURITY.md`: 6.21.x supported; 6.20.x no longer.
6. `docs/RELEASE.md`: any line naming the current version is brought to 6.21.0. History stays.
7. Dependency check (`dotnet list Enigma.GitClient.slnx package --outdated`), logged:
   - non-coupled patch and minor bumps are applied;
   - the Avalonia set is held unless Enigma.Avalonia.Desktop moved with it.
8. Pre-flight in Release, on Linux:
   - a clean build (`--no-incremental`) with zero warnings, the Debug build too;
   - the Core unit, Core integration and Desktop suites against the run's baseline, with no new
     failure;
   - the built Core and Desktop assemblies carry `6.21.0`;
   - `buildmsi.ps1`'s version lookup, replayed read-only, gives `Enigma.GitClient.6.21.0.msi`.

## Acceptance criteria

- The Release and Debug builds are clean, with zero warnings.
- The Core unit, Core integration and Desktop suites show no failure the baseline lacks. Any failure
  the baseline has is named in the done doc and the run's report.
- The built assemblies carry 6.21.0, and the version-reading tests pass (`ProductInformationTests`,
  `HostHttpTests`, `DisplayNameConsistencyTests`, `AboutDialogTests`).
- `RELEASENOTES.md` covers FEATURE-8F0A, BUG-1DD7, FEATURE-272A and FEATURE-A097, with
  *Upgrading from 6.20*. Its quoted keys, texts and numbers match the files.
- The README callout names 6.21.
- `SECURITY.md` supports 6.21.x only.
- Nothing in the dev runs `git tag`, `git push`, `git clean`, `dotnet pack` or `buildmsi`, or
  installs an MSI.

## Out of scope

- NuGet packaging, building the MSI, and moving the Avalonia set on its own.
- Fixing a test the baseline already fails: that is a BUG item of its own.
- Merging into `develop`/`main` and tagging: the user does these after the run.

## Decisions taken autonomously

| Question | Chosen | Why | Alternatives rejected |
|---|---|---|---|
| Version number | 6.21.0 | The user's rule, x.y+1.z with z = 0. The release adds features and breaks nothing: a minor release | 6.20.1 (fullscreen and the committer line are features); 7.0.0 (nothing breaks) |
| What it carries | Every item since the `6.20.0` tag, FEATURE-A097 included | "When done create a new release": the committer line is the reason for the release, and the two earlier runs sit unreleased below it | Releasing only FEATURE-A097 (impossible: the history is linear) |
| Order in the run | After FEATURE-A097 | The notes describe the committer line, so it must be built first | — |
| Starting point | The current `HEAD`, `feature/2026-12-07-fullscreen-diffs-panel` @ `a2f23a5` | The run rule is to cut from `HEAD`, and it holds both unreleased runs | — |
| Shape of the notes | 6.20.0's, without *Under the hood* unless a change needs it | House shape | One section per phase |
| README callout | 6.21, then 6.20; 6.19's sentence goes | House shape: the newest two releases, then the older upgrade notes | Keeping 6.19's sentence |
| A Desktop failure already in the baseline | Recorded, flagged as a gate before tagging, not fixed in this dev | A release dev changes no product code; a fix needs its own item and review | Fixing it inside the release (scope creep, unreviewed code in a release commit) |
| Dependencies | Non-coupled patch and minor bumps applied. The Avalonia set held unless Enigma.Avalonia.Desktop moved | House rule from earlier releases | Bumping everything |
| Pre-flight configuration | Release, with the baseline in Release too. The Debug build checked for warnings | `docs/RELEASE.md` pre-flights in Release, and a baseline compares only in the same configuration | Debug only |
| Installer | No edit to `buildmsi`. Its version lookup is replayed read-only | It reads `Directory.Build.props` | Hard-coding the version; running the script (`git clean -dxf`) |
| Phasing | One phase | A routine release (`dotnet-release`) | Splitting the docs from the version |
