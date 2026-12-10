# FEATURE-4609-PHASE01 — Atomic rename on the remote, in Core

**Item:** FEATURE-4609 — Rename a branch on its remote too
**Phase:** PHASE01 — Atomic rename on the remote, in Core
**Branch:** `feature/feature-4609-phase01-core-remote-rename`
**Run:** bugfix/2026-12-09-rename-pills-stage-buttons

## Summary

Core can now rename a branch here and on the remote it is published on, in one call that happens on
both sides or on neither: `IBranchService.RenameWithRemoteAsync(repository, oldName, newName)`.
Nothing in the window calls it yet; PHASE02 wires it to the rename dialog.

**What it does, in order**

1. Refuses before writing anything when:
   - the new name is not one git allows;
   - a local branch has it;
   - the remote is known to have it;
   - the branch is not published under its own name.
2. Renames the branch here (`git branch -m`).
3. Sends one atomic push to the remote: the new name is created on the commit the remote's branch was
   last seen on, and the old name is deleted.
4. Refused, failed or cancelled: gives the branch its old name back, and throws a `SyncException`
   whose sentence says what was refused and what to do.
5. Accepted: points the branch's upstream at the new name.

**No force push.** The draft asked whether one was needed. It is not: a rename replaces no commit.
The push carries two leases, which are conditions and not permissions — "only if the remote has no
branch of the new name" and "only if the old one is still where it was last fetched". A remote that
moved, or that already has the name, refuses.

**Nothing is published and nothing is dropped.** The remote's new name is created on the remote's own
commit, not on the local tip. A branch that was one ahead is still one ahead; one that was behind is
still behind, and the remote keeps the commit it did not have. No tag goes along either, whatever
`push.followTags` says.

**"Published under its own name"** is `RemoteCounterpart.Of(refs, branch)`: the branch's upstream is
set, is still there, and is the same name on a remote. A branch that follows `origin/main` under
another name has no counterpart, so renaming it can never reach `main`. A remote branch that merely
has the same name is not one either.

**What the remote can answer**, each with its own sentence (`RemoteRenameRefusal.Read`):

| The remote | Kind | The sentence starts |
|---|---|---|
| already has the new name, not fetched here | `StaleLease` | `"origin" already has a branch called "new", which this repository has not fetched.` |
| moved since the last fetch | `StaleLease` | `"origin/old" has moved since it was last fetched: renaming it now would drop commits nobody here has seen.` |
| checks the branch out by default | `Unknown` | `"main" is the branch "origin" checks out by default, and a remote does not delete that one.` |
| refuses for its own reason (a protection, a hook) | `Unknown` | `"origin" refused to rename "old": <the remote's words, else git's reason>.` |
| cannot push atomically | `Unknown` | `"origin" cannot rename a branch in one step.` |
| could not be reached, or refused the sign-in | as any transfer | the transfer's own sentence |

Every one of them then says `Nothing was renamed.`

## Files / modules touched

**Created**

- `src/Enigma.GitClient.Core/Branches/RemoteCounterpart.cs`
- `src/Enigma.GitClient.Core/Branches/RemoteRenameRefusal.cs`
- `tests/Enigma.GitClient.Core.UnitTests/Branches/RemoteCounterpartTests.cs`
- `tests/Enigma.GitClient.Core.UnitTests/Branches/RemoteRenameTests.cs`
- `tests/Enigma.GitClient.Core.UnitTests/Branches/BranchServiceRemoteRenameTests.cs`
- `tests/Enigma.GitClient.Core.IntegrationTests/Branches/RemoteRenameTests.cs`
- `docs/done/FEATURE-4609-PHASE01.md`

**Modified**

- `src/Enigma.GitClient.Core/Branches/BranchService.cs`: `IBranchService.RenameWithRemoteAsync`, its
  implementation, `BuildRemoteRenameArguments`.
- `docs/roadmap.md`, `docs/plan/FEATURE-4609.md`: statuses.

## Decisions taken at build time

| Question | Chosen | Why |
|---|---|---|
| Where the reading of a refusal lives | Its own static class, `RemoteRenameRefusal` | As `SyncErrorMapper` sits beside `SyncService`: git's words in one place, pure and unit-tested. `BuildRemoteRenameArguments` is on `BranchService`, as planned |
| Which words a refusal of the remote's own shows | The remote's `remote: error:` lines, all of them. When a hook declined, everything the remote wrote. Otherwise the reason git reports for the reference | A host says what failed and why on two error lines; a hook, and a host that protects a branch with one, explains itself in plain lines. The plain lines of any other push are progress and notices, so they are read only for a hook |
| How much of it | The first three lines; all of it is in the failure's detail | A sentence in the info bar, not a hook's banner |
| How the remote's default branch is recognised | Both wordings: git's `deletion of the current branch prohibited` and `refusing to delete the current branch` | A bare repository answers the first; hosts relay the second |
| Kinds | The two lease refusals are `StaleLease`; the others `Unknown` | A stale lease is fixed here, by fetching: the window shows it as a warning. The others need the host |
| The old name cannot be given back | The sentence says which name the branch has, instead of `Nothing was renamed.` | It can only happen if something else takes the name in between; then "nothing was renamed" would be false |
| An exception out of the push (cancelled, git not found) | The name is given back, and the exception is rethrown as it is | The remote was not asked, or its answer never came: the state to go back to is "nothing happened" |
| The last step fails (recording the upstream) | git's failure is thrown as it is | Both sides are renamed by then, and it cannot be undone locally. The branch shows a gone upstream, which the next push repairs (BUG-2340) |
| The refusal for a local branch of the new name | `A branch called "x" already exists. Choose another name.` | `RenameAsync` adds "or replace it deliberately"; there is no replacing here |
| The integration test of a refusal of the remote's own | A remote with `receive.denyDeletes`, not "a name the remote cannot hold" | Whether `old` → `old/part` is refused depends on how a git version orders a transaction. Denying deletes is what a protected branch does, and answers the same everywhere |
| Tests the plan did not list | A branch that is behind stays behind; no tag is published; a remote that cannot be reached | The first two are the rest of "no commit reaches the remote, and none leaves it" |

## Deviations & follow-ups

- **The push has one flag more than the plan's: `--no-follow-tags`.** Found while reviewing the dev,
  and verified with git 2.52: in a repository with `push.followTags` set, the planned push also sent
  every annotated tag of the commit's history that the remote did not have. A rename publishes
  nothing; the flag keeps that true, and an integration test holds it.
- **Proved against a bare repository only**, not against a hosting service. GitHub and GitLab accept
  atomic pushes. A host that does not is refused with a sentence, and nothing is renamed.
- **The hosts' own wordings are not verified here.** The unit tests of a protected branch and of a
  declining hook use the shape those answers have (error lines, plain lines, a reason in brackets),
  not text captured from a host. What git itself writes was captured from git 2.52.
- **A push cancelled half way** leaves it unknown whether the remote took the rename. The local name
  is given back. If the remote did take it, the next fetch shows the branch with a gone upstream and
  `origin/<new name>` beside it; nothing is lost. PHASE02 shows no cancel button.
- **The remote is the part of the upstream before the first slash**, as everywhere in the client. A
  remote whose own name contains a slash is not recognised: such a branch gets no counterpart, so
  nothing is offered.
- Line endings: the touched files are LF; no CRLF churn.

## Documentation sweep

Nothing stale. The README's *Branch management* line describes the window, which this phase does not
change; PHASE02 looks at it again. The release notes are written by release items.

## Build/test evidence

- Baseline: see `docs/done/BUG-2340.md` (0 warnings; Core unit and integration with no failure;
  Desktop compiled, not run).
- **First full run**: build 0 warnings, 0 errors; Core unit 1599 total, 0 failed; Core integration 467
  total, 465 passed, 2 skipped, 0 failed.
- **Then a review of the dev's own code** changed two things: `--no-follow-tags`, and which of the
  remote's words a refusal quotes. With the flag added, three tests of the sequence failed: they spell
  the push out, and still spelled the old one. Their expected command was updated with it.
- **Final run**, on the code as committed:
  - `dotnet build Enigma.GitClient.slnx -c Release --no-incremental`: 0 warnings, 0 errors.
  - Core unit: 1605 total, 1602 passed, 3 skipped, 0 failed.
  - Core integration: 468 total, 466 passed, 2 skipped (file modes on Windows), 0 failed.
  - `Enigma.GitClient.Desktop.UnitTests`: **compiled, not run** (standing instruction). No Desktop
    code changed.
- **Tests added**
  - `RemoteCounterpartTests`, 13 cases: published; follows nothing beside a remote branch of its name;
    gone; another name; no remote-tracking branch; names with slashes and another remote; follows a
    local branch; not there.
  - `RemoteRenameTests` (unit), 29 cases: the exact push; never a bare force, never the local branch,
    never a tag; a SHA-256 commit; what is not a remote or a full object name. Then each answer of the
    table above, read from what git 2.52 wrote, with Windows line endings, with a refused token, and
    when the name could not be given back; and what is quoted of a remote's own refusal — every error
    line, a declining hook's plain lines, the first three of a long answer, a reason with brackets.
  - `BranchServiceRemoteRenameTests`, 12 cases, against a scripted runner: the order of the three
    commands; a refusal gives the name back and writes no setting; a cancellation during the push
    gives it back with a token that cannot be cancelled; a name that cannot be given back; a local
    rename git refuses never reaches the remote; what is refused is refused before git runs.
  - `RemoteRenameTests` (integration), 17 cases, real git and a bare remote:
    - renamed on both sides, following the new name, the tracking refs moved without a fetch;
    - an unpushed commit stays unpushed; a branch that is behind stays behind; an unpushed tag stays
      unpushed with `push.followTags` set;
    - the checked-out branch, with HEAD following;
    - refused, and nothing renamed on either side: the remote moved; it has the name, fetched or not;
      its default branch; a remote that denies deletes; a remote that cannot be reached;
    - refused before git: no upstream; a gone upstream; an upstream of another name, with that remote
      branch untouched; a local branch of the name; a name git does not allow.
- Fix budget: 1 cycle of 3 (the three sequence tests above).
