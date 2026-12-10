# Enigma.GitClient

A modern, cross-platform git client for the desktop, inspired by GitKraken and built with
[Avalonia](https://avaloniaui.net/) 12. It runs on **Linux** and **Windows** from the same binary.

Two things matter more than everything else in this app:

1. **The commit graph** — lanes, merges and branches drawn so a real repository's history is readable
   at a glance, with the author, the timestamp and the short hash on every row.
2. **The diff viewer** — colour-coded additions, deletions and intra-line changes, unified or
   side-by-side.

> **What's new in 6.22** — renaming a branch renames it on its remote too, from a box the rename
> dialog ticks for a branch published under its own name: one step that happens on both sides or on
> neither, with no force push and no commit moved; a branch pushed again after a rename follows its new
> name, and the command bar's *Push* goes to the remote the branch follows; and *Stage everything* and
> *Unstage everything* are blue.
> 6.21 before it: the details panel's header names who committed the commit, and the author when
> someone else wrote it, above its date and time; fullscreen for the diffs and the panel, with the
> corners button or F11, Escape to leave; the file lists' filter hides behind a button, and each half
> of the working tree has one row of tools; a history line under the pointer shows its date and time;
> and a file another tool commits while its diff is open no longer leaves the page empty.
> Coming from 5.9? The buttons on the
> branches', tags' and remotes' rows moved into each line's menu in 6.0, and the automatic refresh
> runs every 60 seconds: read *Upgrading from 5.9* under 6.0.0. Coming from 5.1.0? The program was
> renamed `Enigma.GitClient.Desktop` in 5.1.1: read *Upgrading from 5.1.0* there (on Linux, run the
> installer again). Coming from 4.x? Read *Upgrading from 4.x* under 5.0.0 first. See
> [RELEASENOTES.md](RELEASENOTES.md).

## Features

- Commit graph with coloured lanes, merge curves, ref badges and virtualised scrolling
- History list with a column header you can resize — the graph's included — and a search, by
  message, SHA or author, that highlights what it found instead of hiding everything else and steps
  through it with its arrows or Enter
- Hide a branch from the history with *Hide from the history* in its line's menu in the branches
  dialog: the commits only it brings and its badge leave the graph, its line says *hidden*, the
  history says how many branches it is leaving out, and the choice is remembered for the repository
- Author, timestamp and 7-character short hash on every commit row
- Changed files for the selected commit in a panel beside the history, as GitKraken has it — click a
  line to open it, click the line again to close it — shown as a **list or a tree** (your choice),
  the tree's folders folding on a click and two buttons opening or closing them all; pick a file and
  its diff opens over the graph, with the panel still beside it, and click the file again to put the
  diff away
- The details panel's header names the commit, who committed it (and who wrote it, when that is
  someone else) and when it was made
- A commit's details — its title, description, author and email, date and how long ago that was, and
  full hash — in a dialog opened from the details panel's header, the diff view's or the commit's
  line menu, every value selectable to copy
- Colour-coded file diffs with word-level intra-line highlighting and **syntax highlighting** by the
  file's language, drawn by a read-only text editor: select the text with the mouse or the keyboard,
  copy the code alone (no numbers, markers or hunk bands), and search it with Ctrl+F
- Side by side shows the **whole file** on both sides, scrolling as one, down and sideways; unified
  shows the change with the context you chose, and wraps long lines if you ask it to
- A minimap in place of the diff's vertical scrollbar: where the changes are, where you are, and
  click or drag it to go there
- **Fullscreen** for the diffs and the details panel, for a commit or for the uncommitted work: the
  corners button in the panel's header, or F11, gives them the whole window; Escape, F11 or the
  panel's close button brings the rest back
- Branch management — create, rename, delete, set upstream, checkout; a branch published under its
  own name is renamed on its remote too, unless you untick the box: one atomic push, never a force,
  and the old name given back here if the remote refuses
- Worktrees: *Create worktree…* on a commit's line, a branch's badge or a branch's line in the
  branches dialog creates a new branch from it, checked out in a working directory of its own —
  proposed next to the repository, never inside it, as `<repository>.worktree.<branch>` — and opens
  it in a new window
- A branch checked out in another worktree carries a tree, on its badge in the history and its line
  in the branches dialog, the tooltip naming the folder; its menu opens that worktree in a new
  window, its folder or a terminal in it, or removes it — its branch too if you tick the box, which
  starts ticked only when nothing would be lost — after naming the uncommitted changes it would take.
  The *Worktrees* dialog, beside *Branches* in the toolbar, lists them all with the same actions.
  Deleting or checking out such a branch is refused up front, naming the folder, and the checkout
  offers to open the worktree instead; a window opened on a worktree shows a tree after the
  repository's name
- Submodules: in a repository that has some, the *Submodules* dialog, beside *Worktrees* in the
  toolbar, lists each one — nested ones under theirs — with the commit the repository expects it on
  and where it stands: up to date, behind, with new commits, elsewhere or not downloaded, and a mark
  when it holds uncommitted changes. Its menu opens it in a new window, updates it, opens its folder
  or a terminal in it, or copies its path; *Update all* puts every one on the commit the repository
  expects. An update never moves a submodule with uncommitted changes or one on a commit no branch
  contains — it names it instead — and never rebases
- Submodules follow: a clone downloads them (the box starts ticked), and after every checkout, pull,
  merge, reset, revert or squash the app performs, each submodule whose expected commit changed is
  put on it and the ones not downloaded are downloaded — a submodule you moved on purpose is left
  alone, and git's own `submodule.recurse` never moves one behind the app's back. *Update submodules
  automatically* in Settings turns it off. A band says when a submodule is not downloaded or behind,
  whatever the cause, with *Update* and *Submodules…*; a new worktree's submodules are downloaded
  before its window opens
- A window opened on a submodule shows a package after the repository's name, its tooltip naming
  the repository it belongs to; while it is on no branch — as every update leaves it — a band says
  commits made there are easy to lose, and offers to check out the branch already at that commit
  and to create one
- A submodule's change, in the history and in the working changes, says which way it goes —
  "libs/Common: a1b2c3d → f00ba12 · 3 new commits", or "goes back 3 commits" in the warning colour —
  and lists the commits; its line in the working changes says what it holds and opens it from its
  menu. A commit that would move a submodule back asks first; *Discard* puts a submodule back on its
  commit, after saying so — and refuses when the submodule has uncommitted changes of its own
- A push never publishes a submodule commit that is on no remote of its submodule — whatever
  `push.recurseSubmodules` says: it offers to push the submodule first (on its branch, where its
  profile may push), then the repository; a submodule on no branch is named, with a way to open it
- A merge that moves a submodule two ways shows both commits on the conflict page — title, author and
  date — with *Take ours* and *Take theirs*, which record the commit and put the submodule on it;
  keeping both means merging them inside the submodule first, which *Open submodule* leads to. A
  submodule added or removed on one side is left for a terminal
- Every local branch says where it stands: an arrow and a count for the commits to push and to
  pull, and whether the branch is on a remote at all
- Select a branch, tag or remote in its list, and drag one branch onto another to merge them: the
  drop opens a menu naming both, with the merge, the fast-forward-only merge and the reverse — and
  the list scrolls while you hold a branch near its edge
- The branches, the tags and the remotes are drawn like the changed files, one line each with the
  rest in its tooltip; the branches as a tree — *Local*, then each remote, a folder for every `/` in
  their names — with badges for the branch checked out, checked out in another worktree, hidden,
  ahead, behind, or on no remote
- Delete several branches, tags or remotes at once: select them with Ctrl+click, Shift+click or
  Ctrl+A, then *Delete (n)* (*Remove (n)* for remotes), the Delete key or a selected line's menu;
  one question names everything that goes, and what an unmerged branch would lose
- Sort the branches and the tags by name or by date, either way — newest first unless you choose
  otherwise, and remembered; select a branch's or a tag's line in the history from its menu
- Tag management — create (lightweight or annotated), push one tag to the remote, and delete one
  here or on the remote, from its badge in the history or its line in the tags dialog
- Checkout of anything in the graph: a branch from its badge's menu, a commit — detached — from its
  line's menu
- Reset the branch you are on to any commit from that commit's line menu: soft keeps every change,
  staged; hard discards them, after naming the files it takes
- Revert any commit from its line menu: after one question, a new commit on the branch you are on
  undoes what it changed (a merge against the branch it went into); a revert that would conflict is
  abandoned on the spot, naming the files, and leaves everything as it was
- Squash a range of commits onto a new branch: set a line as the squash base, then from a line above
  it on its first-parent line squash everything since the base into one commit with that line's files,
  on a new branch you name; nothing that exists is rewritten or moved — no rebase, no cherry-pick — so
  the original branch keeps every commit until you delete it yourself
- Merging from the graph: set a branch as the merge source from its badge or its line, then merge it
  into any other local branch the same way — or drag one branch badge onto another, and pick the
  merge or the fast-forward
- Every merge the app offers records a merge commit, even when the branch could simply be
  fast-forwarded; the fast-forward-only merges are the way to move a branch without one
- Create (with a `README.md` holding its name as the first commit), clone and open repositories from
  a start window that lists a profile's repositories — pick the profile in the page's header: every
  profile keeps a list of its own, in the order you drag its rows into (the tile travels under the
  pointer, a dashed tile shows where it lands), and a "Default" profile is made when there is none;
  a filter box above the list keeps the repositories whose name or path holds the text, and the ×
  at its right edge, or Escape, clears it; a profile can name a base directory, where Open, Clone and Create start
  while it is picked (a clone from one of its integrations goes there too); the button beside the
  profile writes its name and email into every repository on its list, after one question, so each
  of them keeps committing as that profile whatever the global identity becomes; the repository you pick
  opens in a window of its own, and `Enigma.GitClient.Desktop <path>` opens one straight away; a
  right-click on a repository's tile opens its menu — open it, its folder or a terminal there, copy its
  path, forget it — and *Choose an icon…* there gives it a picture or an SVG of its own in place of the
  folder glyph, in every profile that lists it
- Working directory in the same panel: select the history's uncommitted line to see what is not
  staged and what is — stage/unstage, discard and commit (Ctrl+Enter) there, with each file's diff
  over the graph; every discard confirms with a red button, and the uncommitted line's menu discards
  all the uncommitted work at once
- Remotes: fetch, pull (merge only), push — a push the remote refuses because the branch no longer
  matches it offers a force push, after a warning with a red button that says how many commits the
  remote loses; it is a `--force-with-lease` pinned to the commit the warning named, never a bare
  `--force`, and is not offered over commits this repository has not fetched
- What changes outside the app shows within a second — a file saved in an editor, a commit,
  checkout or stash made in a terminal: the repository's files are watched, and a build's thousands
  of writes make one refresh every two seconds at most; every 60 seconds by default the repository is
  also fetched and refreshed on its own
- Stashes in the graph, one line each at the stash itself: stash your uncommitted work from the
  history's toolbar, then apply, pop or delete a stash from its line — a pop that conflicts keeps
  the stash, as git does
- Merge conflict resolution with a three-way view, per-hunk selection and a live preview of the
  file that will be written
- Integrations with **GitHub**, **GitLab** and **Azure DevOps**, connected under a profile: sign in
  with a personal access token, browse and clone your repositories, and open a commit, branch or file
  on the host — on the public instances and on self-hosted ones (GitHub Enterprise Server,
  self-hosted GitLab, Azure DevOps Server)
- A **Profiles** page, on the start window and in every repository window, to edit the
  global name and email git records on every commit, and profiles — work, personal — that switch
  them in one click, each with the hosting accounts it is connected to — a profile pushes only to
  the hosts it is connected to, so one without any integration stays local; in a repository's
  window, give that repository a name and email of its own (copied from the active profile in one
  click), or remove them again
- Preferences that stick: theme, history and graph metrics, the file list's shape, the diff's shape,
  font and context, the pull strategy, the path to git, how often the repository is fetched,
  whether its files are watched and whether submodules follow it — every one of them applied
  without a restart

## Non-goals

These are deliberate, permanent exclusions — not gaps waiting to be filled:

- **No rebase.** The client never rebases, and its command layer structurally refuses the verb.
  `git pull` is always invoked with `--no-rebase`, even in a repository configured otherwise.
- **No issues and no pull requests.** The hosting integrations cover repositories, cloning and deep
  links only; no issue or pull-request scope is ever requested from a host.

## Connecting a host

Integrations are connected under a profile, with **Connect an account** on the Profiles page, so
each profile has accounts of its own. Each one signs in with a personal access token you create on
the host itself, and asks for the smallest scope that lists and clones repositories — plus write
access to the code if you push with it:

| Host | Scope to grant | To push as well | Where to put the instance URL |
|------|----------------|-----------------|-------------------------------|
| GitHub | `repo` — or, for a fine-grained token, read access to **Contents** and **Metadata** | `repo`, or **Contents: Read and write** | `https://github.com`, or your Enterprise Server's own address |
| GitLab | `read_api` and `read_repository` | `write_repository` instead of `read_repository` | `https://gitlab.com`, or your instance's own address |
| Azure DevOps | **Code: Read** | **Code: Read & write** | `https://dev.azure.com/your-organisation`, `https://your-organisation.visualstudio.com`, or a Server collection such as `https://tfs.example.com/tfs/DefaultCollection` |

When the host refuses the token — it expired, or cannot push — the error says so and names the scope
a push needs; connect the account again on the Profiles page with a new token, and the integration
already listed takes it.

**A profile pushes only where one of its integrations leads.** When a repository's commits are made
as a profile — its name and email, as git resolves them there — a push goes ahead only if that
profile has an integration for the remote's host; a profile with no integration never pushes, to a
host or to a folder. A repository whose identity matches no profile pushes as it always did.

**The integration is also how git signs in.** Every fetch, pull and push — a tag's or a branch's
included — to an HTTPS remote on the integration's host signs in with its token, with nothing to set
up in git; so does a clone, with the integration you browsed the repository from, or else the current
profile's. The token is handed to that one git process through its environment, never through its
command line, its configuration or a credential helper that could store it. SSH remotes keep using
your SSH key, and hosts none of the profile's integrations cover keep using git's own credentials.

An integration connected with a 1.x version belongs to no profile: it is listed under **Earlier
integrations** on the Profiles page until you move it into the profile it is for.

No issue, work-item, merge-request or pull-request scope is ever requested, and the client never
calls those APIs. Tokens are encrypted at rest — AES-GCM with a key protected by DPAPI on Windows
and by file permissions (`0600`) on Linux — and are redacted from every log line and error message.

## Where your things are kept

Everything the client remembers about you lives in one per-user directory —
`$XDG_CONFIG_HOME/Enigma.GitClient` on Linux, `%APPDATA%\Enigma.GitClient` on Windows:

| File | What is in it |
|------|---------------|
| `settings.json` | Your preferences, as plain readable JSON |
| `repository-lists.json` | Each profile's list of repositories, in its order |
| `host-accounts.json` | The hosting accounts you connected, each under the profile it belongs to — never their tokens |
| `tokens.json` + `tokens.key` | Those tokens, encrypted, and the key that reads them |
| `identity-profiles.json` | Your profiles: a label each, and the name and email it sets, if any |
| `hidden-branches.json` | The branches you hid from the history, per repository |
| `repository-icons/` | A copy of each icon you chose for a repository's tile |
| `logs/` | The application's log, one file a day (`enigma-gitclient-<yyyyMMdd>.log`, UTC), the last 7 days kept — the file to attach to a bug report |

The log records what the client did at the *Information* level, with credentials redacted from every
line. The *Something went wrong* dialog says where it is. For more detail — every git command it runs,
for instance — put an `appsettings.json` beside the executable:

```json
{ "Logging": { "LogLevel": { "Default": "Debug" } } }
```

Nothing else is written anywhere — apart from git's own configuration (your global one, or a
repository's), and only when you save or remove a name and email, make a profile active on the
Profiles page, pick one in the start window, give a profile's identity to every repository on its
list, or let a new clone or repository use your identity —
and nothing is sent anywhere: the client talks to your git and to the hosts you connected, and to
nothing else.

## Requirements

- **git 2.20 or newer** on the `PATH` (the app drives the real `git` executable, so your existing
  SSH keys, credential helpers and configuration all keep working — an integration's token only takes
  over HTTPS sign-in to its own host)
- **.NET 10 SDK** to build. The Linux installer bundles the .NET runtime with the application by
  default; a framework-dependent build needs the .NET 10 runtime instead
- Linux or Windows

## Build and run

```bash
dotnet build Enigma.GitClient.slnx
dotnet test --solution Enigma.GitClient.slnx
dotnet run --project src/Enigma.GitClient.Desktop
```

## Publish

The publish scripts run `dotnet publish` from any directory: a Release build compiled ReadyToRun, which
runs on an installed .NET 10 runtime, with the application icon beside the executable as `app.ico`.

| Platform | Script | Result |
|----------|--------|--------|
| Windows | `packaging\windows\publish.ps1` or `publish.bat` | `src\Enigma.GitClient.Desktop\bin\Release\net10.0\win-x64\publish\` |
| Linux | `packaging/linux/publish.sh` | `src/Enigma.GitClient.Desktop/bin/Release/net10.0/linux-x64/publish/` |

## Windows installer

`packaging\windows\buildmsi.ps1` (or `buildmsi.bat`, from a `cmd` prompt) builds
`artifacts\Enigma.GitClient.X.Y.Z.msi` in one step:

1. it runs `git clean -dxf`, which deletes **every file git does not track**: build output,
   `artifacts\`, IDE folders, and any new file you have not added yet;
2. it publishes with `publish.ps1`;
3. it packages the result, uncompressed, with Enigma.Msi. A copy of Enigma.Msi's worker is in
   `packaging\windows\Enigma.Msi.Worker\`.

The MSI installs **Enigma Git Client** for all users in `%ProgramFiles%\Enigma Git Client`, with a
shortcut on the desktop and one in the program menu. It replaces an earlier version installed from an
MSI. The version is the one in `Directory.Build.props`. Building it needs Windows and the WiX CLI
(`dotnet tool install --global wix`) as well as the .NET 10 SDK; the installed application needs the
.NET 10 runtime.

```powershell
.\packaging\windows\buildmsi.ps1
# Under Windows PowerShell's default execution policy, which refuses local scripts:
powershell -ExecutionPolicy Bypass -File packaging\windows\buildmsi.ps1
```

## Install on Linux

`packaging/linux/install.sh` builds the application from this repository and installs it for you —
no root, no `sudo`, nothing outside your home directory — so that **Enigma Git Client** is in your
application launcher:

```bash
./packaging/linux/install.sh
```

| What | Where (`XDG_DATA_HOME` and `XDG_BIN_HOME` are honoured) |
|------|---------------------------------------------------------|
| The application | `~/.local/share/enigma-git-client` |
| A launcher command, `enigma-git-client [repository]` | `~/.local/bin/enigma-git-client` |
| The desktop entry | `~/.local/share/applications/enigma-git-client.desktop` |
| The icon, in eight sizes | `~/.local/share/icons/hicolor/<N>x<N>/apps/enigma-git-client.png` |

By default the .NET runtime is bundled with the application (about 116 MB), so it runs whatever is
installed on the machine. `--framework-dependent` builds against an installed .NET 10 runtime instead
(about 37 MB); `--from DIR` installs a directory you published yourself, and `--rid` picks another
runtime identifier. Run the installer again to upgrade in place. `./packaging/linux/uninstall.sh`
removes those four things and nothing else: your settings, accounts and tokens in
`~/.config/Enigma.GitClient` are left as they are.

## Repository layout

| Path                                       | What it is                                            |
|--------------------------------------------|-------------------------------------------------------|
| `src/Enigma.GitClient.Core`                | The headless git engine: process wrapper, parsers, graph layout, diff model |
| `src/Enigma.GitClient.Desktop`             | The Avalonia 12 desktop application                   |
| `tests/Enigma.GitClient.Core.UnitTests`    | Pure-logic tests (parsers, algorithms, validation)    |
| `tests/Enigma.GitClient.Core.IntegrationTests` | Tests driving a real `git` against temporary repositories |
| `tests/Enigma.GitClient.Desktop.UnitTests` | ViewModel and headless render tests                   |
| `docs/`                                    | Roadmap, per-item plans and completion records        |

## Licence

MIT — see [LICENSE.md](LICENSE.md).
