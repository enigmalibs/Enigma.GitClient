# FEATURE-4609-PHASE02 — Rename dialog offers the remote

**Item:** FEATURE-4609 — Rename a branch on its remote too
**Phase:** PHASE02 — Rename dialog offers the remote
**Branch:** `feature/feature-4609-phase02-rename-dialog-remote`
**Run:** bugfix/2026-12-09-rename-pills-stage-buttons

## Summary

Renaming a branch that is published under its own name now renames it on the remote too, from the
dialog the window already had. This is the answer to the draft: one pill before the rename, one pill
with the remote icon after it, and no force push.

**In the dialog**

- A branch published under its own name gets a checkbox under the name box, **ticked**:
  `Rename it on "origin" too`.
- Under it, what it does: it changes the remote for everyone who uses it, the host may close a pull
  request opened from the old name, and unticked the branch is renamed here only and goes on following
  `origin/<old name>`.
- While it is ticked, a name the remote is known to have cannot be confirmed:
  `"origin" already has a branch called "<name>".` Unticking it lifts that, and the *Rename* button
  follows.
- Any other branch (not published, upstream gone, following another name) gets the dialog it had.

**On confirm**

- Unticked, or not offered: the local rename, exactly as before.
- Ticked:
  1. the repository's profile is asked whether it may push to that remote (`IPushGuard`). Refused:
     nothing is renamed, and the bar says why in the words a refused push hears, then
     `"<name>" was not renamed: untick the remote in the dialog to rename it here only.`
  2. `IBranchService.RenameWithRemoteAsync` runs under the repository lock.
  3. Accepted: `Renamed on "origin" too` — `"origin" now has "<new>" in place of "<old>", and the
     branch follows it.`
  4. Refused by the remote: `Could not rename "<old>"` with the sentence PHASE01 wrote for that
     refusal. A warning when fetching puts it right, an error when it takes the host or the sign-in.
     What is drawn is read again, because a failed write refreshes nothing by itself.

**Core changed too: the remote is asked first.** Before anything is renamed,
`git ls-remote -- <remote> refs/heads/<new name>` asks the remote itself whether it has the name.
See the first deviation.

## Files / modules touched

**Created**

- `docs/done/FEATURE-4609-PHASE02.md`

**Modified**

- `src/Enigma.GitClient.Desktop/ViewModels/Dialogs/BranchDialogViewModels.cs`:
  `RenameBranchDialogViewModel`.
- `src/Enigma.GitClient.Desktop/Views/Dialogs/RenameBranchDialogView.axaml`
- `src/Enigma.GitClient.Desktop/Services/BranchOperations.cs`: `IPushGuard`, `RenameAsync`, the shared
  `RunAsync`.
- `src/Enigma.GitClient.Core/Branches/BranchService.cs`: `RequireNameFreeOnRemoteAsync`.
- `src/Enigma.GitClient.Core/Branches/RemoteRenameRefusal.cs`: `NewNameTaken`.
- `tests/Enigma.GitClient.Desktop.UnitTests/HistoryRenameBranchTests.cs`
- `tests/Enigma.GitClient.Core.UnitTests/Branches/BranchServiceRemoteRenameTests.cs`
- `tests/Enigma.GitClient.Core.UnitTests/Branches/RemoteRenameTests.cs`
- `tests/Enigma.GitClient.Core.IntegrationTests/Branches/RemoteRenameTests.cs`
- `docs/roadmap.md`, `docs/plan/FEATURE-4609.md`: statuses.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| How a name the remote has, not fetched here, is caught | The remote is asked before anything is renamed (`git ls-remote`), and refuses in the sentence the lease has for it | The lease misses one case: see the first deviation |
| The remote cannot be asked | The rename is refused as the transfer failure it is, and nothing is renamed | A rename that cannot check the name must not guess |
| The lease on the new name | Kept in the push | It still covers a branch pushed, on another commit, between the question and the push |
| What a refusing profile is told | The title and message of a refused push (`SyncOperations.DescribeRefusal`, as the tag operations reuse it), then one sentence: the branch was not renamed, and how to rename it here only | One wording for "this profile does not push there". The added sentence is the part a rename needs |
| Where a `SyncException` is handled | Once, in `BranchOperations`' shared `RunAsync` | No other branch operation throws one, and the handling is the same for all |
| Its severity | A warning when `IsRecoverableLocally` (a stale lease: fetch), an error otherwise | As a push reports the same failures |
| After a failed rename on both sides | The context is refreshed explicitly | `RunExclusiveAsync` refreshes on success only, and the watcher ignores the app's own writes. A name that could not be given back, or a last step that failed, would otherwise be drawn wrong |
| The note under the box | The `fieldlabel` style, indented under the box's text, wrapped at the dialog's width | As the note of the remove-worktree dialog |
| The names "the remote is known to have" | Its remote-tracking branches here, with the remote's prefix removed | What the window knows without a round trip. The remote itself answers at confirm |
| The remote's default branch | Still offered, ticked | Knowing it needs `origin/HEAD`, which a repository does not always have. The refusal says what to do, and unticking renames it here |
| The existing test that renames the checked-out `main` | It now unticks the box | `main` is published in that test, and it is about HEAD following a local rename. What a remote does with its default branch has its own test |
| The tests' bare remote | Its HEAD is pointed at `main` explicitly | `git init --bare` takes its first branch from the machine's configuration, and two tests now depend on it |
| Tests the plan did not list | A refusing profile; the remote's default branch; a name the remote took since the last fetch | The three refusals a user can meet from the dialog |

## Deviations & follow-ups

- **Core was changed in this phase, because PHASE01's rename had a hole.** Found while writing a
  Desktop test, and verified with git 2.52. When the remote already has a branch of the new name **on
  the very commit** of the branch being renamed, and this repository has not fetched it, the push
  reports that name `[up to date]` — git decides that before it looks at any lease — and goes on to
  delete the old name. Two branches of the remote had quietly become one. No commit was lost, but a
  colleague's branch was now the renamed one. The remote is therefore asked first, and a name it has
  is refused whatever it points at. Cost: one more round trip per rename on a remote.
- **A moment remains** between that question and the push. A branch of the new name pushed in it is
  refused by the lease when it is on another commit, and not when it is on the same one. git offers no
  condition for that case.
- **The question goes to the remote's fetch address, the push to its push address.** They are the
  same unless a remote was given a separate `pushurl`; there, only the lease protects the new name.
- **Desktop tests: written and compiled, not run** (standing instruction for this machine). They are
  the proof of this phase's acceptance criteria on the window's side, so run
  `HistoryRenameBranchTests` where the Desktop suite runs.
- **The look of the dialog was not seen.** Check by eye: the note's width and wrapping under the box,
  and the box's alignment with the name field.
- **No cancel during the round trip**, as planned. The dialog is closed by then and the bar reports
  the outcome.
- Follow-up, not done: when `refs/remotes/<remote>/HEAD` says the branch is the remote's default one,
  the box could open unticked with a line saying why.
- Follow-up, not done: the release notes. The entry of the release that introduced the rename says a
  rename leaves the remote branch as it was, which is what that release did; the release that ships
  this writes its own.
- Line endings: the touched files are LF; no CRLF churn.

## Documentation sweep

Nothing edited.

- `README.md`: *Branch management — create, rename, delete, set upstream, checkout* is still true.
- `RELEASENOTES.md`: its entries describe released versions; see the follow-up above.
- `docs/RELEASE.md`, `SECURITY.md`: nothing about renaming a branch.

## Build/test evidence

- Baseline: see `docs/done/BUG-2340.md` (0 warnings; Core unit and integration with no failure;
  Desktop compiled, not run).
- **Final run**, on the code as committed:
  - `dotnet build Enigma.GitClient.slnx -c Release --no-incremental`: 0 warnings, 0 errors.
  - Core unit: 1615 total, 1612 passed, 3 skipped, 0 failed.
  - Core integration: 470 total, 468 passed, 2 skipped (file modes on Windows), 0 failed.
  - `Enigma.GitClient.Desktop.UnitTests`: **compiled, not run** (standing instruction).
- **Tests added or changed**
  - `HistoryRenameBranchTests` (Desktop, compiled only), 10 added:
    - the view model: the offer, its default, that nothing ticks it without a remote, the label and
      the note; a name the remote has is refused only while ticked, the validation is raised when the
      box changes, and a local clash keeps its own words;
    - the view: the box ticked with its label, its automation name and the note under it, bound both
      ways; neither is shown for an unpublished branch;
    - over a real repository with a bare remote: the dialog of a published branch offers the remote
      and another's does not; ticked renames both sides, the branch follows the new name and the
      history draws one pill; unticked leaves the remote alone and the branch following its old name;
      a refusing profile renames nothing and is told why; the remote's default branch is renamed
      nowhere, as an error; a name the remote took since the last fetch is a warning.
    - changed: `RenamingTheCurrentBranch_KeepsHeadOnIt` unticks the box; `BuildPublishedAsync` points
      the bare remote's HEAD at `main`.
  - `BranchServiceRemoteRenameTests` (Core unit), 9 added: a name the remote has is refused before
    anything is renamed, on another commit and on the same one; a reference that only ends like the
    name is not in the way; a remote that cannot be asked; a cancellation while it is asked. The four
    tests of the sequence now expect the question first.
  - `RemoteRenameTests` (Core unit), 1 added: `NewNameTaken` says what the lease says.
  - `RemoteRenameTests` (Core integration), 2 added: the same-commit case, with the remote's two
    branches still two; `feature/new` and `newer` on the remote are not in the way of `new`.
- Fix budget: 0 cycles of 3. The Core change was made before the first full run of the dev.
