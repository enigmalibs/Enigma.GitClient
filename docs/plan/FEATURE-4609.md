# FEATURE-4609 — Rename a branch on its remote too

**Status:** IN PROGRESS
**Type:** FEATURE
**Branch:** one per phase, see below
**Run:** bugfix/2026-12-09-rename-pills-stage-buttons

## Objective

Renaming a branch renames it here only. A branch that was pushed then keeps following its old name on
the remote, and the history shows `origin/<old name>` beside it. Let a rename carry to the remote in
the same step: the rename dialog offers it, ticked, for a branch that is published under its own name,
and the branch ends with one pill and the remote icon. Nothing is forced, and nothing is half done.

## Context & constraints

- `BranchService.RenameAsync` runs `git branch -m`. git moves the branch's settings with it, so the
  renamed branch still has `merge = refs/heads/<old>`.
- The draft asks whether a force push is needed. It is not: a force push replaces commits on a branch
  of the same name, and a rename changes no commit. Renaming on a remote is creating the new name and
  deleting the old one.
- Verified with git 2.52 against a bare remote — one push does both, all or nothing:

  ```
  git push --porcelain --atomic --recurse-submodules=check
      --force-with-lease=refs/heads/<new>:
      --force-with-lease=refs/heads/<old>:<tip>
      <remote> <tip>:refs/heads/<new> :refs/heads/<old>
  ```

  - `<tip>` is the commit of the remote-tracking branch: what the remote had when it was last
    fetched. The new name is created **there**, not on the local tip. So the rename publishes no
    commit and drops none, and the branch is as far ahead or behind afterwards as it was before.
  - The two leases are conditions, not permissions: the empty one means "only if the remote has no
    `<new>`", the other "only if `<old>` is still on `<tip>`". Nothing is overwritten either way.
  - `--atomic`: the remote applies both changes or neither.
  - Accepted, git also moves the local remote-tracking refs. `--set-upstream` does nothing for a
    source that is a commit, so the upstream is recorded afterwards.

  | Case | `--porcelain` says (`→` stands for a tab) | Remote afterwards |
  |---|---|---|
  | Accepted | `- → :refs/heads/<old> → [deleted]`, `* → <tip>:refs/heads/<new> → [new branch]` | renamed |
  | `<old>` moved since the last fetch | `! → (delete):refs/heads/<old> → [rejected] (stale info)` | unchanged |
  | The remote already has `<new>` | `! → <tip>:refs/heads/<new> → [rejected] (stale info)` | unchanged |
  | `<old>` is the remote's current branch | `! → :refs/heads/<old> → [remote rejected] (deletion of the current branch prohibited)` | unchanged |
  | A hook, a protection, a name the remote cannot hold | `! → … → [remote rejected] (<reason>)`, and `remote: error: …` on standard error | unchanged |

  In every refusal the other reference is reported as `atomic push failed`.
- git runs with `LC_ALL=C` (`GitProcessRunner`), so these words are stable.
- The house rules that apply: every method that could lose work refuses first; a change to a remote
  says that it changes it for everyone; never a bare `--force`.
- A profile pushes only where one of its integrations leads (`IPushGuard`). Renaming on a remote is a
  push, and asks the guard. Deleting a remote branch does not, "as before"; that is not changed here.
- A remote branch's delete shows no overlay: it is one short round trip. So is this.
- Deleting the old name may close the pull requests opened from it. That is the host's doing, and
  differs by host; the dialog says so.
- `Enigma.GitClient.Desktop.UnitTests` is compiled, not run, on this machine (standing instruction).
  The sequence and its guards therefore live in Core, proved by the suites that run here.

## PHASE01 — Atomic rename on the remote, in Core

**Status:** DONE
**Branch:** `feature/feature-4609-phase01-core-remote-rename`

### Steps

1. `src/Enigma.GitClient.Core/Branches/RemoteCounterpart.cs`:
   `public sealed record RemoteCounterpart(string Remote, string Name, string TipSha)` — the branch a
   local branch is published as — with `ShortName` (`origin/topic`) and
   `static RemoteCounterpart? Of(RefCollection refs, string branch)`. It answers only when:
   - the branch has an upstream, and it is not gone;
   - the upstream's name on its remote is the branch's own name;
   - the remote-tracking branch is among the references, which gives the tip.

   A branch that follows `origin/main` under another name has no counterpart: renaming it must never
   offer to rename `main`.
2. `IBranchService.RenameWithRemoteAsync(repository, oldName, newName, cancellationToken)`, in
   `BranchService`:
   1. Validate the new name as `RenameAsync` does. The same name does nothing.
   2. Read the references. Refuse (`GitOperationRefusedException`), before anything is written, when
      the branch has no counterpart, when a local branch has the new name, or when the remote is
      already known to have one.
   3. `git branch -m <old> <new>`.
   4. The push above, with the credentials a remote delete uses. Its arguments come from
      `public static BuildRemoteRenameArguments(remote, oldName, newName, tip)`, which refuses a remote
      name starting with a dash and a tip that is not a full object name.
   5. Refused, failed or cancelled: `git branch -m <new> <old>` gives the name back — not cancellable
      — and a `SyncException` says why, in a sentence per case of the table. A failure before any
      reference is judged (no network, no credentials, an unknown remote) goes through
      `SyncErrorMapper.Map`. A remote that cannot push atomically gets a sentence of its own.
   6. Accepted: `git config --local --replace-all branch.<new>.merge refs/heads/<new>` — not
      cancellable. `git branch -m` already carried the remote's name.
3. Tests
   - Core unit: `RemoteCounterpart.Of` (published; no upstream; gone; another name; the tracking ref
     missing; names with slashes); `BuildRemoteRenameArguments`; the reading of a refusal.
   - Core integration, `tests/Enigma.GitClient.Core.IntegrationTests/Branches/`, real git and a bare
     remote:
     - the branch is renamed here and there, and tracks `origin/<new>`;
     - a commit that was not pushed is still not pushed: the remote's new name is on the old tip, and
       the branch is one ahead;
     - the branch that is checked out is renamed, and HEAD follows;
     - the remote moved since the last fetch: refused, nothing renamed anywhere;
     - the remote already has the new name, fetched or not: refused, nothing renamed;
     - the remote's current branch: refused, the local name is given back;
     - no upstream, a gone upstream, an upstream of another name: refused, and the remote branch of
       that other name is untouched;
     - a name git does not allow: refused before git runs.

### Acceptance criteria

- One call renames a published branch here and on its remote, and leaves it tracking the new name.
- No commit reaches the remote that it did not have, and none leaves it.
- Whatever the remote refuses, the branch has its old name here and there afterwards, and the
  exception says what was refused and what to do.
- A branch that is not published under its own name is refused before git is run.
- The solution builds with no new warning. The Core unit and integration suites pass, bar the
  baseline's failures.

## PHASE02 — Rename dialog offers the remote

**Status:** TODO
**Branch:** `feature/feature-4609-phase02-rename-dialog-remote`

### Steps

1. `RenameBranchDialogViewModel` (`ViewModels/Dialogs/BranchDialogViewModels.cs`) takes the remote
   the branch is published on, and the branch names that remote is known to have — both optional:
   - `CanRenameOnRemote`: there is such a remote;
   - `RenameOnRemote`: ticked when it is offered, and raises the validation when it changes;
   - `RemoteLabel`: `Rename it on "origin" too`;
   - `RemoteNote`: that it changes the remote for everyone, that a pull request opened from the old
     name may be closed, and what leaving it unticked means;
   - `ValidationMessage` adds `"origin" already has a branch called "<name>".` while it is ticked.
2. `RenameBranchDialogView.axaml`: the checkbox and its note under the name box, shown only when
   offered, with its automation name.
3. `BranchOperations` (`Services/BranchOperations.cs`) gains `IPushGuard`. `RenameAsync`:
   - builds the dialog from `RemoteCounterpart.Of(_context.Refs, name)`;
   - unticked, or not offered: `RenameAsync`, exactly as today;
   - ticked: asks the push guard — a refusal renames nothing and says so in the guard's words — then
     runs `RenameWithRemoteAsync` under the repository lock, and says that the remote has the new
     name too;
   - a `SyncException` is reported as `Could not rename "<old>"`: a warning when the user can fix it
     here, an error otherwise, and logged as the other failures are.
4. Tests (Desktop: written and compiled, not run)
   - the view model: the offer, its default, the label, the validation with and without the tick;
   - headless, over a real repository with a bare remote: the dialog of a published branch shows the
     checkbox, the dialog of an unpublished one does not; confirming renames the branch on the remote
     and the branch tracks the new name; unticking leaves the remote alone.
5. `README.md`: the branch management line, if the sweep finds it wrong.

### Acceptance criteria

- The rename dialog of a branch published under its own name shows the checkbox, ticked, and says
  what it does to the remote. Any other branch gets the dialog it has today.
- Ticked: the branch is renamed here and on the remote, tracks the new name, and the history draws it
  as one pill with the remote icon. Unticked: only the local name changes, as today.
- A name the remote is known to have cannot be confirmed while the box is ticked.
- A profile that may not push to the remote renames nothing, and is told why.
- A refusal by the remote renames nothing and is said in a sentence.
- The solution builds with no new warning. The Core suites pass, bar the baseline's failures. The
  Desktop tests compile.

## Out of scope

- Renaming through the host's API, which keeps the pull requests of the old name and moves a default
  branch. The profiles' integrations could do it; it is another item.
- Renaming a remote's default or protected branch: the host refuses, and the dialog's unticked box
  still renames it here.
- A fallback for a remote without atomic pushes: it refuses, cleanly. The local rename, a delete of
  the old remote name and a push do the same in three steps, and BUG-2340 makes that push track.
- Other clones: a colleague's branch keeps following the old name, which git reports as gone.
- A progress overlay with a cancel for the round trip, and a confirm button that changes its words
  with the checkbox.

## Decisions taken autonomously

| Question | Chosen | Why | Alternatives rejected |
|---|---|---|---|
| Is a force push done? | No | Nothing is replaced. The leases only refuse when the remote is not as it was last seen | `--force`: it is what loses work. A plain delete: it would delete commits a colleague pushed since the last fetch |
| Is the user asked? | A checkbox in the rename dialog, ticked by default | It changes the remote for everyone, so it has to be in sight; ticked is what the draft expects to happen. One dialog, no second question | Renaming the remote silently. A separate confirmation after the dialog. Unticked by default: the reported behaviour would stay the default |
| When is it offered? | Only when the upstream is the branch's own name on a remote, and still there | It is the only case where "the same branch on the remote" is a fact rather than a guess | A remote branch that merely has the same name. Any upstream: a branch following `origin/main` would offer to rename `main` |
| What is the new remote branch created on? | The commit the remote already had | A rename then publishes nothing and drops nothing, whatever is ahead or behind | The local tip: it would publish commits as a side effect, and drop the remote's own when the branch is behind |
| One push or two? | One, `--atomic` | A default or protected branch refuses its delete: with two pushes the remote would keep both names | Push then delete: a half-done rename to clean up by hand |
| Local rename first, or the remote? | Local first, given back when the remote refuses | A name git cannot create here fails before the remote is touched, and giving a name back is local and immediate | Remote first: a local failure would leave the remote renamed |
| How is the upstream recorded? | `git config` on the branch's `merge` | It needs no remote-tracking ref, so it cannot fail in a clone that fetches only some branches, after the remote has already been renamed | `git branch --set-upstream-to`: it refuses when that ref is missing |
| Where does it live? | `BranchService`, next to `RenameAsync` and `DeleteRemoteAsync` | It has the references, the runner and the credentials already. Core is where it can be proved here | `SyncService`: it has no local branch operations. A new service: one method |
| Push guard? | Asked, as for any push | The rename writes to the remote under the profile's name | Skipping it as the remote delete does |
| An overlay? | None | One short round trip, as a remote delete | The sync overlay: a card that flashes |
| A remote without atomic pushes? | Refused with a sentence | The three-step way exists and now works | A non-atomic fallback: the half-done state this item removes |
| How is the Desktop side verified? | Tests written and compiled, not run | Standing instruction for this machine | Running a subset of the Desktop suite |
