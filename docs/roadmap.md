# Roadmap

Registry of every tracked work item in Enigma.GitClient. Full details live in `docs/plan/<ID>.md`;
completion records live in `docs/done/<ID>.md`.

| ID               | Title                                    | Status      | Plan                          |
|------------------|------------------------------------------|-------------|-------------------------------|
| FEATURE-7CFD     | Solution foundation & git engine         | DONE        | docs/plan/FEATURE-7CFD.md     |
| - PHASE01        | Solution scaffolding & config            | DONE        | (in FEATURE-7CFD.md)          |
| - PHASE02        | Git process runner & discovery           | DONE        | (in FEATURE-7CFD.md)          |
| - PHASE03        | Commit log reading & model               | DONE        | (in FEATURE-7CFD.md)          |
| - PHASE04        | Refs, branches, tags & HEAD state        | DONE        | (in FEATURE-7CFD.md)          |
| FEATURE-6DB0     | Core graph, diff & tree algorithms       | DONE        | docs/plan/FEATURE-6DB0.md     |
| - PHASE01        | Commit graph lane layout                 | DONE        | (in FEATURE-6DB0.md)          |
| - PHASE02        | Unified diff & word-level diff           | DONE        | (in FEATURE-6DB0.md)          |
| - PHASE03        | File path tree builder                   | DONE        | (in FEATURE-6DB0.md)          |
| FEATURE-52FB     | App shell & repository opening           | DONE        | docs/plan/FEATURE-52FB.md     |
| - PHASE01        | Avalonia shell, theme & DI               | DONE        | (in FEATURE-52FB.md)          |
| - PHASE02        | Open, init & clone repositories          | DONE        | (in FEATURE-52FB.md)          |
| FEATURE-2326     | Commit graph UI                          | DONE        | docs/plan/FEATURE-2326.md     |
| - PHASE01        | Graph row rendering control              | DONE        | (in FEATURE-2326.md)          |
| - PHASE02        | History page & virtualisation            | DONE        | (in FEATURE-2326.md)          |
| FEATURE-7D1B     | Commit details & diff viewer             | DONE        | docs/plan/FEATURE-7D1B.md     |
| - PHASE01        | Changed files list/tree panel            | DONE        | (in FEATURE-7D1B.md)          |
| - PHASE02        | Colour-coded diff viewer                 | DONE        | (in FEATURE-7D1B.md)          |
| FEATURE-478C     | Branches, tags & checkout                | DONE        | docs/plan/FEATURE-478C.md     |
| - PHASE01        | Branch management                        | DONE        | (in FEATURE-478C.md)          |
| - PHASE02        | Tags & checkout anything                 | DONE        | (in FEATURE-478C.md)          |
| FEATURE-13FE     | Working directory & commits              | DONE        | docs/plan/FEATURE-13FE.md     |
| - PHASE01        | Status, staging & commit engine          | DONE        | (in FEATURE-13FE.md)          |
| - PHASE02        | Changes page & commit UI                 | DONE        | (in FEATURE-13FE.md)          |
| FEATURE-06FE     | Remotes & synchronisation                | DONE        | docs/plan/FEATURE-06FE.md     |
| - PHASE01        | Fetch, pull, push & remotes              | DONE        | (in FEATURE-06FE.md)          |
| - PHASE02        | Stash management                         | DONE        | (in FEATURE-06FE.md)          |
| FEATURE-6DCC     | Merge & conflict resolution              | DONE        | docs/plan/FEATURE-6DCC.md     |
| - PHASE01        | Merge engine & conflict model            | DONE        | (in FEATURE-6DCC.md)          |
| - PHASE02        | Conflict resolution engine               | DONE        | (in FEATURE-6DCC.md)          |
| - PHASE03        | Conflict resolution UI                   | DONE        | (in FEATURE-6DCC.md)          |
| FEATURE-22C0     | Repository hosting integrations          | DONE        | docs/plan/FEATURE-22C0.md     |
| - PHASE01        | Provider abstraction & tokens            | DONE        | (in FEATURE-22C0.md)          |
| - PHASE02        | GitHub provider                          | DONE        | (in FEATURE-22C0.md)          |
| - PHASE03        | GitLab & Azure DevOps providers          | DONE        | (in FEATURE-22C0.md)          |
| FEATURE-5D77     | Settings, preferences & docs             | DONE        | docs/plan/FEATURE-5D77.md     |
| BUG-6CE6         | Details panel ignores the splitter       | DONE        | docs/plan/BUG-6CE6.md         |
| FEATURE-0183     | Bigger graph nodes, taller rows          | DONE        | docs/plan/FEATURE-0183.md     |
| - PHASE01        | Double the graph node size               | DONE        | (in FEATURE-0183.md)          |
| - PHASE02        | Default row height of 36                 | DONE        | (in FEATURE-0183.md)          |
| FEATURE-7676     | Diff panel defaults and typography       | DONE        | docs/plan/FEATURE-7676.md     |
| - PHASE01        | Side by side by default                  | DONE        | (in FEATURE-7676.md)          |
| - PHASE02        | Configurable diff font                   | DONE        | (in FEATURE-7676.md)          |
| BUG-1D34         | Diff lines overlap the other pane        | DONE        | docs/plan/BUG-1D34.md         |
| - PHASE01        | An offsettable diff line                 | DONE        | (in BUG-1D34.md)              |
| - PHASE02        | Clip the panes and scroll them           | DONE        | (in BUG-1D34.md)              |
| FEATURE-2FDF     | More room between graph lanes            | DONE        | docs/plan/FEATURE-2FDF.md     |
| FEATURE-2288     | Diffs in a dialog, not a panel           | DONE        | docs/plan/FEATURE-2288.md     |
| - PHASE01        | The commit diff dialog                   | DONE        | (in FEATURE-2288.md)          |
| - PHASE02        | Reopen it from the row menu              | DONE        | (in FEATURE-2288.md)          |
| BUG-0DC2         | Scrolled diff text over the gutter       | DONE        | docs/plan/BUG-0DC2.md         |
| FEATURE-14E8     | History: diffs, badges and dragging      | DONE        | docs/plan/FEATURE-14E8.md     |
| - PHASE01        | Open the diffs on demand                 | DONE        | (in FEATURE-14E8.md)          |
| - PHASE02        | Branch badges in their own column        | DONE        | (in FEATURE-14E8.md)          |
| - PHASE03        | Merging by dropping a branch             | DONE        | (in FEATURE-14E8.md)          |
| - PHASE04        | Dragging branches in the graph           | DONE        | (in FEATURE-14E8.md)          |
| BUG-1AEA         | The diff dialog scrolls everything       | DONE        | docs/plan/BUG-1AEA.md         |
| FEATURE-295F     | Diff viewer: sync, paths, full file      | DONE        | docs/plan/FEATURE-295F.md     |
| - PHASE01        | Synchronised side-by-side scroll         | DONE        | (in FEATURE-295F.md)          |
| - PHASE02        | The whole file, side by side             | DONE        | (in FEATURE-295F.md)          |
| - PHASE03        | No path beside the file name             | DONE        | (in FEATURE-295F.md)          |
| FEATURE-3030     | History list: columns, menus, search     | DONE        | docs/plan/FEATURE-3030.md     |
| - PHASE01        | Right-click anywhere on the row          | DONE        | (in FEATURE-3030.md)          |
| - PHASE02        | Real columns with a resizable header     | DONE        | (in FEATURE-3030.md)          |
| - PHASE03        | No dragging from the history badges      | DONE        | (in FEATURE-3030.md)          |
| - PHASE04        | Merge nodes half a commit's size         | DONE        | (in FEATURE-3030.md)          |
| - PHASE05        | Search highlights instead of filters     | DONE        | (in FEATURE-3030.md)          |
| FEATURE-5EC4     | A minimap scrollbar for diffs            | DONE        | docs/plan/FEATURE-5EC4.md     |
| - PHASE01        | The change map and its control           | DONE        | (in FEATURE-5EC4.md)          |
| - PHASE02        | The minimap replaces the scrollbar       | DONE        | (in FEATURE-5EC4.md)          |
| FEATURE-3B62     | Selectable rows and branch drops         | DONE        | docs/plan/FEATURE-3B62.md     |
| - PHASE01        | Selectable branch and tag rows           | DONE        | (in FEATURE-3B62.md)          |
| - PHASE02        | Selectable remote rows                   | DONE        | (in FEATURE-3B62.md)          |
| - PHASE03        | Dropping one branch onto another         | DONE        | (in FEATURE-3B62.md)          |
| FEATURE-0DB4     | Bigger icons, readable selected rows     | DONE        | docs/plan/FEATURE-0DB4.md     |
| - PHASE01        | One icon scale for the whole app         | DONE        | (in FEATURE-0DB4.md)          |
| - PHASE02        | Readable text on a selected row          | DONE        | (in FEATURE-0DB4.md)          |
| BUG-3BAE         | Search matches are not highlighted       | DONE        | docs/plan/BUG-3BAE.md         |
| FEATURE-F04E     | Diffs take the whole page                | DONE        | docs/plan/FEATURE-F04E.md     |
| - PHASE01        | The diff view replaces the history       | DONE        | (in FEATURE-F04E.md)          |
| - PHASE02        | Escape leaves the diff at once           | DONE        | (in FEATURE-F04E.md)          |
| FEATURE-B14C     | A wider minimap that finds the change    | DONE        | docs/plan/FEATURE-B14C.md     |
| - PHASE01        | A minimap wide enough to grab            | DONE        | (in FEATURE-B14C.md)          |
| - PHASE02        | Opening at the first change              | DONE        | (in FEATURE-B14C.md)          |
| BUG-876A         | Branch rows: selection and dragging      | DONE        | docs/plan/BUG-876A.md         |
| - PHASE01        | Deselected rows go back to normal        | DONE        | (in BUG-876A.md)              |
| - PHASE02        | The drag cursor says yes                 | DONE        | (in BUG-876A.md)              |
| - PHASE03        | The list scrolls while dragging          | DONE        | (in BUG-876A.md)              |
| FEATURE-494B     | History refs: full names, bigger badges  | DONE        | docs/plan/FEATURE-494B.md     |
| - PHASE01        | Branch names in full, never trimmed      | DONE        | (in FEATURE-494B.md)          |
| - PHASE02        | A roomier badge, a size bigger           | DONE        | (in FEATURE-494B.md)          |
| BUG-36A9         | A found row cannot be hovered            | DONE        | docs/plan/BUG-36A9.md         |
| FEATURE-0FBE     | Tags get their own page                  | DONE        | docs/plan/FEATURE-0FBE.md     |
| - PHASE01        | The tags page and its rail item          | DONE        | (in FEATURE-0FBE.md)          |
| - PHASE02        | The branches page is only branches       | DONE        | (in FEATURE-0FBE.md)          |
| BUG-1A42         | The drag cursor still says no            | DONE        | docs/plan/BUG-1A42.md         |
| - PHASE01        | A drag that offers something             | DONE        | (in BUG-1A42.md)              |
| - PHASE02        | Every drag event gets an answer          | DONE        | (in BUG-1A42.md)              |
| FEATURE-2474     | Row action icons stay readable           | DONE        | docs/plan/FEATURE-2474.md     |
| FEATURE-0667     | Branch rows say where they stand         | DONE        | docs/plan/FEATURE-0667.md     |
| - PHASE01        | What a local branch knows of its remote  | DONE        | (in FEATURE-0667.md)          |
| - PHASE02        | Arrows, counts and a remote state        | DONE        | (in FEATURE-0667.md)          |
| BUG-11A4         | A drag the compositor cannot refuse      | DONE        | docs/plan/BUG-11A4.md         |
| - PHASE01        | A drag the page runs itself              | DONE        | (in BUG-11A4.md)              |
| - PHASE02        | A pointer that says yes, and a way out   | DONE        | (in BUG-11A4.md)              |
| BUG-39D9         | Progress reports arrive late, unordered  | DONE        | docs/plan/BUG-39D9.md         |
| FEATURE-5431     | A start window, one repo per window      | DONE        | docs/plan/FEATURE-5431.md     |
| - PHASE01        | Start window and repository window       | DONE        | (in FEATURE-5431.md)          |
| - PHASE02        | Several instances side by side           | DONE        | (in FEATURE-5431.md)          |
| FEATURE-7514     | Branches, tags and remotes as dialogs    | DONE        | docs/plan/FEATURE-7514.md     |
| - PHASE01        | Dialogs from the history toolbar         | DONE        | (in FEATURE-7514.md)          |
| - PHASE02        | A manual merge section                   | DONE        | (in FEATURE-7514.md)          |
| FEATURE-3507     | Branch actions in the history            | DONE        | docs/plan/FEATURE-3507.md     |
| - PHASE01        | Merge source and merge into              | DONE        | (in FEATURE-3507.md)          |
| - PHASE02        | Pull, push and delete per branch         | DONE        | (in FEATURE-3507.md)          |
| FEATURE-1296     | Automatic fetch and refresh              | DONE        | docs/plan/FEATURE-1296.md     |
| - PHASE01        | The interval setting                     | DONE        | (in FEATURE-1296.md)          |
| - PHASE02        | The periodic fetch and refresh           | DONE        | (in FEATURE-1296.md)          |
| BUG-45D9         | Uncommitted row shown twice              | DONE        | docs/plan/BUG-45D9.md         |
| FEATURE-1A7E     | Reset the branch to a commit             | DONE        | docs/plan/FEATURE-1A7E.md     |
| - PHASE01        | The reset engine                         | DONE        | (in FEATURE-1A7E.md)          |
| - PHASE02        | Soft and hard reset in the line menu     | DONE        | (in FEATURE-1A7E.md)          |
| FEATURE-7232     | Toolbars, one refresh, flat file lists   | DONE        | docs/plan/FEATURE-7232.md     |
| - PHASE01        | Toolbar buttons that look enabled        | DONE        | (in FEATURE-7232.md)          |
| - PHASE02        | One refresh for everything               | DONE        | (in FEATURE-7232.md)          |
| - PHASE03        | Flat file lists by default               | DONE        | (in FEATURE-7232.md)          |
| BUG-449E         | Theme toggle is forgotten on restart     | DONE        | docs/plan/BUG-449E.md         |
| BUG-1840         | Long context menu items are clipped      | DONE        | docs/plan/BUG-1840.md         |
| FEATURE-6151     | Git identity: global, profiles, local    | DONE        | docs/plan/FEATURE-6151.md     |
| - PHASE01        | Read and write the git identity          | DONE        | (in FEATURE-6151.md)          |
| - PHASE02        | The identity page, in both windows       | DONE        | (in FEATURE-6151.md)          |
| - PHASE03        | Identity profiles                        | DONE        | (in FEATURE-6151.md)          |
| - PHASE04        | A repository's own identity              | DONE        | (in FEATURE-6151.md)          |
| FEATURE-F873     | Tool dialogs on the window background    | DONE        | docs/plan/FEATURE-F873.md     |
| FEATURE-75F4     | A splash screen and an About box         | DONE        | docs/plan/FEATURE-75F4.md     |
| - PHASE01        | The splash screen                        | DONE        | (in FEATURE-75F4.md)          |
| - PHASE02        | The About dialog                         | DONE        | (in FEATURE-75F4.md)          |
| FEATURE-92A3     | History: no scope, no first parent       | DONE        | docs/plan/FEATURE-92A3.md     |
| - PHASE01        | No branch-scope selector                 | DONE        | (in FEATURE-92A3.md)          |
| - PHASE02        | No first-parent history                  | DONE        | (in FEATURE-92A3.md)          |
| FEATURE-70C1     | Hide branches from the history           | DONE        | docs/plan/FEATURE-70C1.md     |
| - PHASE01        | Leaving refs out of the walk             | DONE        | (in FEATURE-70C1.md)          |
| - PHASE02        | Remembering hidden branches              | DONE        | (in FEATURE-70C1.md)          |
| - PHASE03        | Show and hide from the branches          | DONE        | (in FEATURE-70C1.md)          |
| FEATURE-B4C0     | A Linux installer                        | DONE        | docs/plan/FEATURE-B4C0.md     |
| FEATURE-2B7B     | Release 1.0.0                            | DONE        | docs/plan/FEATURE-2B7B.md     |
| BUG-39CC         | Merge fast-forwards instead of merging   | DONE        | docs/plan/BUG-39CC.md         |
| FEATURE-A5D3     | Info bars that never block               | DONE        | docs/plan/FEATURE-A5D3.md     |
| - PHASE01        | The helper, in the operations            | DONE        | (in FEATURE-A5D3.md)          |
| - PHASE02        | Every page on the helper                 | DONE        | (in FEATURE-A5D3.md)          |
| FEATURE-5689     | Tool dialogs on the secondary surface    | DONE        | docs/plan/FEATURE-5689.md     |
| FEATURE-8EBF     | Pastel, more visible diff colours        | DONE        | docs/plan/FEATURE-8EBF.md     |
| FEATURE-8F62     | Release 1.1.0                            | DONE        | docs/plan/FEATURE-8F62.md     |
| FEATURE-8CC5     | The first file, every time               | DONE        | docs/plan/FEATURE-8CC5.md     |
| FEATURE-1406     | Profiles that own their integrations     | DONE        | docs/plan/FEATURE-1406.md     |
| - PHASE01        | Identity becomes Profiles                | DONE        | (in FEATURE-1406.md)          |
| - PHASE02        | Accounts belong to a profile             | DONE        | (in FEATURE-1406.md)          |
| - PHASE03        | Browse repositories in a dialog          | DONE        | (in FEATURE-1406.md)          |
| - PHASE04        | Integrations inside each profile         | DONE        | (in FEATURE-1406.md)          |
| - PHASE05        | A profile pushes only where it may       | DONE        | (in FEATURE-1406.md)          |
| FEATURE-4AC8     | Release 2.0.0                            | DONE        | docs/plan/FEATURE-4AC8.md     |
| FEATURE-6C81     | Git signs in with the profile's token    | DONE        | docs/plan/FEATURE-6C81.md     |
| - PHASE01        | Credential helper for git                | DONE        | (in FEATURE-6C81.md)          |
| - PHASE02        | Sync and remote pushes sign in           | DONE        | (in FEATURE-6C81.md)          |
| - PHASE03        | Clone signs in                           | DONE        | (in FEATURE-6C81.md)          |
| - PHASE04        | Token scopes and refused tokens          | DONE        | (in FEATURE-6C81.md)          |
| FEATURE-5CD8     | Release 3.0.0                            | DONE        | docs/plan/FEATURE-5CD8.md     |
| BUG-6B9E         | Graph stays stale after a push           | DONE        | docs/plan/BUG-6B9E.md         |
| FEATURE-2408     | Release 3.0.0 with the refresh fix       | DONE        | docs/plan/FEATURE-2408.md     |
| BUG-6CE0         | History badges arrive late               | DONE        | docs/plan/BUG-6CE0.md         |
| - PHASE01        | Badges as soon as the refs arrive        | DONE        | (in BUG-6CE0.md)              |
| - PHASE02        | A loader at the top of the history       | DONE        | (in BUG-6CE0.md)              |
| FEATURE-292D     | A resizable graph column                 | DONE        | docs/plan/FEATURE-292D.md     |
| BUG-58A7         | Azure DevOps sign-in answers 400         | DONE        | docs/plan/BUG-58A7.md         |
| FEATURE-2074     | Stashes like GitKraken                   | DONE        | docs/plan/FEATURE-2074.md     |
| - PHASE01        | One line per stash in the history        | DONE        | (in FEATURE-2074.md)          |
| - PHASE02        | Stash operations aware of conflicts      | DONE        | (in FEATURE-2074.md)          |
| - PHASE03        | Stashing from the history                | DONE        | (in FEATURE-2074.md)          |
| FEATURE-7762     | Drag a branch to merge it                | DONE        | docs/plan/FEATURE-7762.md     |
| FEATURE-3E5D     | Sort branches and tags                   | DONE        | docs/plan/FEATURE-3E5D.md     |
| - PHASE01        | Sorting the branches                     | DONE        | (in FEATURE-3E5D.md)          |
| - PHASE02        | Sorting the tags                         | DONE        | (in FEATURE-3E5D.md)          |
| FEATURE-5860     | Context menus that do more               | DONE        | docs/plan/FEATURE-5860.md     |
| - PHASE01        | A line's menu opens anywhere on it       | DONE        | (in FEATURE-5860.md)          |
| - PHASE02        | Copy names and hashes from the history   | DONE        | (in FEATURE-5860.md)          |
| - PHASE03        | Select the line in the history           | DONE        | (in FEATURE-5860.md)          |
| - PHASE04        | Icons on the important operations        | DONE        | (in FEATURE-5860.md)          |
| BUG-28E4         | Untracked file diff is empty             | DONE        | docs/plan/BUG-28E4.md         |
| FEATURE-6DDD     | Release 3.1.0                            | DONE        | docs/plan/FEATURE-6DDD.md     |
| BUG-EEC1         | Start page empty state not centred       | DONE        | docs/plan/BUG-EEC1.md         |
| FEATURE-49E4     | About in the start window                | DONE        | docs/plan/FEATURE-49E4.md     |
| BUG-A303         | File line menus only open on the text    | DONE        | docs/plan/BUG-A303.md         |
| FEATURE-CC8E     | Changes: way back, discards, commit box  | DONE        | docs/plan/FEATURE-CC8E.md     |
| - PHASE01        | Back to the history, in blue             | DONE        | (in FEATURE-CC8E.md)          |
| - PHASE02        | Red discards, one plain question         | DONE        | (in FEATURE-CC8E.md)          |
| - PHASE03        | No Amend, no Sign off                    | DONE        | (in FEATURE-CC8E.md)          |
| FEATURE-FC7E     | History: commit details, discard all     | DONE        | docs/plan/FEATURE-FC7E.md     |
| - PHASE01        | A commit details dialog                  | DONE        | (in FEATURE-FC7E.md)          |
| - PHASE02        | Details from the line's menu             | DONE        | (in FEATURE-FC7E.md)          |
| - PHASE03        | Discard from the uncommitted line        | DONE        | (in FEATURE-FC7E.md)          |
| FEATURE-10AA     | Release 4.0.0                            | DONE        | docs/plan/FEATURE-10AA.md     |
| BUG-29C8         | History column titles lack a margin      | DONE        | docs/plan/BUG-29C8.md         |
| BUG-5349         | Long dialog questions are cut off        | DONE        | docs/plan/BUG-5349.md         |
| FEATURE-A2A2     | Tags: bare placeholder, push from menus  | DONE        | docs/plan/FEATURE-A2A2.md     |
| - PHASE01        | The placeholder says 1.0.0               | DONE        | (in FEATURE-A2A2.md)          |
| - PHASE02        | Pushing one tag to the remote            | DONE        | (in FEATURE-A2A2.md)          |
| - PHASE03        | Push from the badge and the dialog       | DONE        | (in FEATURE-A2A2.md)          |
| FEATURE-A349     | Release 4.1.0                            | DONE        | docs/plan/FEATURE-A349.md     |
| BUG-6EAA         | Test suite fails on Windows              | ABANDONED   | docs/plan/BUG-6EAA.md         |
| BUG-7E5C         | Dialogs with a view show its type name   | DONE        | docs/plan/BUG-7E5C.md         |
| FEATURE-28C8     | Release 4.1.1                            | DONE        | docs/plan/FEATURE-28C8.md     |
| FEATURE-3071     | A narrower navigation rail               | DONE        | docs/plan/FEATURE-3071.md     |
| FEATURE-2087     | Clone remembers its directory            | DONE        | docs/plan/FEATURE-2087.md     |
| FEATURE-0842     | History: checked-out line, tag focus     | DONE        | docs/plan/FEATURE-0842.md     |
| - PHASE01        | The checked-out line is washed           | DONE        | (in FEATURE-0842.md)          |
| - PHASE02        | The tag name has the focus               | DONE        | (in FEATURE-0842.md)          |
| FEATURE-5261     | History details panel                    | DONE        | docs/plan/FEATURE-5261.md     |
| - PHASE01        | A details panel for commits              | DONE        | (in FEATURE-5261.md)          |
| - PHASE02        | The working tree in the panel            | DONE        | (in FEATURE-5261.md)          |
| FEATURE-711F     | Repository lists per profile             | DONE        | docs/plan/FEATURE-711F.md     |
| - PHASE01        | Profiles without a name and email        | DONE        | (in FEATURE-711F.md)          |
| - PHASE02        | A repository list per profile            | DONE        | (in FEATURE-711F.md)          |
| - PHASE03        | The profile picker on the home page      | DONE        | (in FEATURE-711F.md)          |
| - PHASE04        | Reorder repositories by dragging         | DONE        | (in FEATURE-711F.md)          |
| - PHASE05        | A theme button beside About              | DONE        | (in FEATURE-711F.md)          |
| FEATURE-1669     | New repositories start with a README     | DONE        | docs/plan/FEATURE-1669.md     |
| BUG-6787         | Diff text cannot be selected             | DONE        | docs/plan/BUG-6787.md         |
| - PHASE01        | The text selection and its drawing       | DONE        | (in BUG-6787.md)              |
| - PHASE02        | Selecting and copying with the pointer   | DONE        | (in BUG-6787.md)              |
| FEATURE-3988     | The name Enigma Git Client               | DONE        | docs/plan/FEATURE-3988.md     |
| FEATURE-5DFF     | Release 5.0.0                            | DONE        | docs/plan/FEATURE-5DFF.md     |
| FEATURE-85E2     | Enigma.Avalonia.Desktop 1.2.0            | DONE        | docs/plan/FEATURE-85E2.md     |
| FEATURE-45D3     | Info bars close after 2.5 seconds        | DONE        | docs/plan/FEATURE-45D3.md     |
| BUG-15B8         | The repository browser is cut off        | DONE        | docs/plan/BUG-15B8.md         |
| FEATURE-A35A     | A selected file lets go on a click       | DONE        | docs/plan/FEATURE-A35A.md     |
| - PHASE01        | The commit's files are toggles           | DONE        | (in FEATURE-A35A.md)          |
| - PHASE02        | The working tree's files too             | DONE        | (in FEATURE-A35A.md)          |
| BUG-546B         | Tool dialog headers stay on top          | DONE        | docs/plan/BUG-546B.md         |
| FEATURE-0C53     | Release 5.1.0                            | DONE        | docs/plan/FEATURE-0C53.md     |
| BUG-7E41         | App assembly renamed to .Desktop         | DONE        | docs/plan/BUG-7E41.md         |
| - PHASE01        | Rename the app project                   | DONE        | (in BUG-7E41.md)              |
| - PHASE02        | Rename the test project                  | DONE        | (in BUG-7E41.md)              |
| FEATURE-42B2     | Release 5.1.1                            | DONE        | docs/plan/FEATURE-42B2.md     |
| FEATURE-6149     | Delete tags locally and on the remote    | DONE        | docs/plan/FEATURE-6149.md     |
| FEATURE-551C     | Branches: grouping, reset, double-click  | DONE        | docs/plan/FEATURE-551C.md     |
| - PHASE01        | One badge for a branch and its remote    | DONE        | (in FEATURE-551C.md)          |
| - PHASE02        | Reset local to the remote's commit       | DONE        | (in FEATURE-551C.md)          |
| - PHASE03        | Double-click a badge to check out        | DONE        | (in FEATURE-551C.md)          |
| FEATURE-4D5A     | Release 5.2.0                            | DONE        | docs/plan/FEATURE-4D5A.md     |
| FEATURE-903B     | The home picker switches the identity    | DONE        | docs/plan/FEATURE-903B.md     |
| BUG-6DB7         | A refresh reopens collapsed folders      | DONE        | docs/plan/BUG-6DB7.md         |
| FEATURE-56BB     | Centred windows, repository maximised    | DONE        | docs/plan/FEATURE-56BB.md     |
| FEATURE-6F35     | Uncommitted line joins HEAD, dashed      | DONE        | docs/plan/FEATURE-6F35.md     |
| - PHASE01        | The working tree in the graph layout     | DONE        | (in FEATURE-6F35.md)          |
| - PHASE02        | The dashed line in the history           | DONE        | (in FEATURE-6F35.md)          |
| BUG-123A         | A repository opens on its history        | DONE        | docs/plan/BUG-123A.md         |
| BUG-3D1F         | Column titles run under the panel        | DONE        | docs/plan/BUG-3D1F.md         |
| FEATURE-3B4E     | Open the folder and a terminal           | DONE        | docs/plan/FEATURE-3B4E.md     |
| FEATURE-426F     | A fetch when a repository opens          | DONE        | docs/plan/FEATURE-426F.md     |
| FEATURE-6108     | Clone offers the global identity         | DONE        | docs/plan/FEATURE-6108.md     |
| FEATURE-3858     | Release 5.3.0                            | DONE        | docs/plan/FEATURE-3858.md     |
| FEATURE-659E     | Revert a commit from the history         | DONE        | docs/plan/FEATURE-659E.md     |
| - PHASE01        | The revert engine                        | DONE        | (in FEATURE-659E.md)          |
| - PHASE02        | Revert in the line menu                  | DONE        | (in FEATURE-659E.md)          |
| FEATURE-1CCB     | Changed files as a tree by default       | DONE        | docs/plan/FEATURE-1CCB.md     |
| FEATURE-1E0D     | A base directory per profile             | DONE        | docs/plan/FEATURE-1E0D.md     |
| - PHASE01        | The profile keeps a base directory       | DONE        | (in FEATURE-1E0D.md)          |
| - PHASE02        | Open, clone and create start there       | DONE        | (in FEATURE-1E0D.md)          |
| FEATURE-4707     | Release 5.4.0                            | DONE        | docs/plan/FEATURE-4707.md     |
| FEATURE-BB60     | Diffs on AvaloniaEdit                    | DONE        | docs/plan/FEATURE-BB60.md     |
| - PHASE01        | The diff editor control                  | DONE        | (in FEATURE-BB60.md)          |
| - PHASE02        | The unified diff on the editor           | DONE        | (in FEATURE-BB60.md)          |
| - PHASE03        | Side by side on two editors              | DONE        | (in FEATURE-BB60.md)          |
| - PHASE04        | Syntax highlighting in diffs             | DONE        | (in FEATURE-BB60.md)          |
| BUG-7823         | A drag to the diff's end hangs the app   | DONE        | docs/plan/BUG-7823.md         |
| FEATURE-6A0E     | Release 5.5.0                            | DONE        | docs/plan/FEATURE-6A0E.md     |
| BUG-6590         | A refresh resets the working-tree diff   | DONE        | docs/plan/BUG-6590.md         |
| BUG-09AD         | Scrollbar hides the diff's last line     | DONE        | docs/plan/BUG-09AD.md         |
| FEATURE-3E91     | Search SHAs, authors, step through       | DONE        | docs/plan/FEATURE-3E91.md     |
| - PHASE01        | Search SHAs and authors                  | DONE        | (in FEATURE-3E91.md)          |
| - PHASE02        | Step through the matches                 | DONE        | (in FEATURE-3E91.md)          |
| FEATURE-0743     | Roomier ref badges, a HEAD icon          | DONE        | docs/plan/FEATURE-0743.md     |
| FEATURE-630E     | Folder and terminal on the home list     | DONE        | docs/plan/FEATURE-630E.md     |
| BUG-6EA3         | Open folder falsely fails on Windows     | DONE        | docs/plan/BUG-6EA3.md         |
| FEATURE-1795     | Release 5.6.0                            | DONE        | docs/plan/FEATURE-1795.md     |
| BUG-1F3A         | A stash hides its untracked files        | DONE        | docs/plan/BUG-1F3A.md         |
| FEATURE-47B3     | Release 5.7.0                            | DONE        | docs/plan/FEATURE-47B3.md     |
| BUG-1B14         | Folders in the files panel never select  | DONE        | docs/plan/BUG-1B14.md         |
| BUG-D0D9         | Diff messages shown on their own         | DONE        | docs/plan/BUG-D0D9.md         |
| FEATURE-E2D2     | Expand all / collapse all in the tree    | DONE        | docs/plan/FEATURE-E2D2.md     |
| FEATURE-62B7     | A simpler About dialog                   | DONE        | docs/plan/FEATURE-62B7.md     |
| FEATURE-A57F     | Release 5.8.0                            | DONE        | docs/plan/FEATURE-A57F.md     |
| BUG-3163         | Racing write test hangs on Windows       | DONE        | docs/plan/BUG-3163.md         |
| FEATURE-2414     | Faster integration test suite            | DONE        | docs/plan/FEATURE-2414.md     |
| - PHASE01        | No git auto-maintenance in tests         | DONE        | (in FEATURE-2414.md)          |
| - PHASE02        | History fixture built once, copied       | DONE        | (in FEATURE-2414.md)          |
| FEATURE-158D     | Release 5.9.0                            | DONE        | docs/plan/FEATURE-158D.md     |
| FEATURE-B313     | Window title says Enigma Git Client      | DONE        | docs/plan/FEATURE-B313.md     |
| FEATURE-532B     | File-system watcher for instant refresh  | DONE        | docs/plan/FEATURE-532B.md     |
| - PHASE01        | Coalescer and suppression                | DONE        | (in FEATURE-532B.md)          |
| - PHASE02        | OS event sources                         | DONE        | (in FEATURE-532B.md)          |
| - PHASE03        | Wire the watcher into the app            | DONE        | (in FEATURE-532B.md)          |
| - PHASE04        | Setting and 60 s default                 | DONE        | (in FEATURE-532B.md)          |
| FEATURE-8E87     | Compact ref rows with multi-select       | DONE        | docs/plan/FEATURE-8E87.md     |
| - PHASE01        | Shared rows, compact tags and remotes    | DONE        | (in FEATURE-8E87.md)          |
| - PHASE02        | Bulk delete for tags and remotes         | DONE        | (in FEATURE-8E87.md)          |
| - PHASE03        | Branches as a compact tree               | DONE        | (in FEATURE-8E87.md)          |
| - PHASE04        | Bulk delete for branches                 | DONE        | (in FEATURE-8E87.md)          |
| FEATURE-AE9F     | Release 6.0.0                            | DONE        | docs/plan/FEATURE-AE9F.md     |
| FEATURE-8970     | Home list: filter and drag visuals       | DONE        | docs/plan/FEATURE-8970.md     |
| - PHASE01        | Filter the repositories                  | DONE        | (in FEATURE-8970.md)          |
| - PHASE02        | The tile drags, a dashed tile lands      | DONE        | (in FEATURE-8970.md)          |
| FEATURE-5BF5     | Force push a rejected branch             | DONE        | docs/plan/FEATURE-5BF5.md     |
| - PHASE01        | A lease pinned to a commit               | DONE        | (in FEATURE-5BF5.md)          |
| - PHASE02        | Force push offered on rejection          | DONE        | (in FEATURE-5BF5.md)          |
| FEATURE-68B9     | A clear button in the home filter        | DONE        | docs/plan/FEATURE-68B9.md     |
| FEATURE-1CE1     | Release 6.1.0                            | DONE        | docs/plan/FEATURE-1CE1.md     |
| FEATURE-E228     | Redraw the app icon's connections        | DONE        | docs/plan/FEATURE-E228.md     |
| FEATURE-1B37     | Release 6.2.0                            | DONE        | docs/plan/FEATURE-1B37.md     |
| FEATURE-70F3     | No New window button in the toolbar      | DONE        | docs/plan/FEATURE-70F3.md     |
| FEATURE-19A5     | Create a worktree from a branch or line  | DONE        | docs/plan/FEATURE-19A5.md     |
| - PHASE01        | A worktree service                       | DONE        | (in FEATURE-19A5.md)          |
| - PHASE02        | The worktree dialog                      | DONE        | (in FEATURE-19A5.md)          |
| - PHASE03        | Worktree items in the menus              | DONE        | (in FEATURE-19A5.md)          |
| FEATURE-B979     | Create offers the global identity        | DONE        | docs/plan/FEATURE-B979.md     |
| FEATURE-6352     | Release 6.3.0                            | DONE        | docs/plan/FEATURE-6352.md     |
| FEATURE-C3F3     | Remove worktrees, mark their branches    | DONE        | docs/plan/FEATURE-C3F3.md     |
| - PHASE01        | List, probe and remove in Core           | DONE        | (in FEATURE-C3F3.md)          |
| - PHASE02        | Worktrees in the state, tree marks       | DONE        | (in FEATURE-C3F3.md)          |
| - PHASE03        | Guards on delete and checkout            | DONE        | (in FEATURE-C3F3.md)          |
| - PHASE04        | Remove and open from branch menus        | DONE        | (in FEATURE-C3F3.md)          |
| - PHASE05        | The Worktrees tool dialog                | DONE        | (in FEATURE-C3F3.md)          |
| FEATURE-CA9D     | Windows open on the screen in use        | DONE        | docs/plan/FEATURE-CA9D.md     |
| - PHASE01        | Hand-over keeps the screen               | DONE        | (in FEATURE-CA9D.md)          |
| - PHASE02        | Fresh start on the last screen           | DONE        | (in FEATURE-CA9D.md)          |
| - PHASE03        | New instances on the caller's screen     | DONE        | (in FEATURE-CA9D.md)          |
| FEATURE-C56E     | Release 6.4.0                            | DONE        | docs/plan/FEATURE-C56E.md     |
| FEATURE-1DC2     | New repositories join at the top         | DONE        | docs/plan/FEATURE-1DC2.md     |
| FEATURE-1585     | Info bars at the bottom left             | DONE        | docs/plan/FEATURE-1585.md     |
| FEATURE-5595     | Branch tree open, expand/collapse all    | DONE        | docs/plan/FEATURE-5595.md     |
| FEATURE-1085     | Legible ref row details                  | DONE        | docs/plan/FEATURE-1085.md     |
| FEATURE-6E21     | Release 6.5.0                            | DONE        | docs/plan/FEATURE-6E21.md     |
| BUG-1E83         | Diff freezes when its grammar is removed | DONE        | docs/plan/BUG-1E83.md         |
| FEATURE-DDBC     | Release 6.6.0                            | DONE        | docs/plan/FEATURE-DDBC.md     |
| FEATURE-3D77     | History ages follow the auto refresh     | DONE        | docs/plan/FEATURE-3D77.md     |
| FEATURE-18E2     | Windows publish script                   | DONE        | docs/plan/FEATURE-18E2.md     |
| FEATURE-3789     | Release 6.7.0                            | DONE        | docs/plan/FEATURE-3789.md     |
| BUG-E74A         | Stale Desktop tests red on develop       | DONE        | docs/plan/BUG-E74A.md         |
| BUG-9DE3         | The app crashes on unhandled errors      | DONE        | docs/plan/BUG-9DE3.md         |
| - PHASE01        | The safety net                           | DONE        | (in BUG-9DE3.md)              |
| - PHASE02        | Fire-and-forget work reaches it          | DONE        | (in BUG-9DE3.md)              |
| BUG-3024         | Unreadable tokens cannot be reset        | DONE        | docs/plan/BUG-3024.md         |
| - PHASE01        | Failure reasons and reset in Core        | DONE        | (in BUG-3024.md)              |
| - PHASE02        | Reset on connect, no duplicates          | DONE        | (in BUG-3024.md)              |
| - PHASE03        | Profiles band, browse and replace        | DONE        | (in BUG-3024.md)              |
| - PHASE04        | Visible git sign-in fallback             | DONE        | (in BUG-3024.md)              |
| FEATURE-687C     | Release 6.8.0                            | DONE        | docs/plan/FEATURE-687C.md     |
| FEATURE-D977     | Repository strip and command bar         | DONE        | docs/plan/FEATURE-D977.md     |
| - PHASE01        | Bigger strip and head badge              | DONE        | (in FEATURE-D977.md)          |
| - PHASE02        | Centring command bar panel               | DONE        | (in FEATURE-D977.md)          |
| - PHASE03        | The History bar takes the commands       | DONE        | (in FEATURE-D977.md)          |
| FEATURE-47AE     | A lighter History command bar            | DONE        | docs/plan/FEATURE-47AE.md     |
| - PHASE01        | No theme switch nor About on the bar     | DONE        | (in FEATURE-47AE.md)          |
| - PHASE02        | Narrower search, clearer group gaps      | DONE        | (in FEATURE-47AE.md)          |
| FEATURE-715E     | Escape clears the History search         | DONE        | docs/plan/FEATURE-715E.md     |
| FEATURE-0ED1     | Profiles as cards, a clear active one    | DONE        | docs/plan/FEATURE-0ED1.md     |
| - PHASE01        | One card per profile, larger type        | DONE        | (in FEATURE-0ED1.md)          |
| - PHASE02        | The active profile and Make active       | DONE        | (in FEATURE-0ED1.md)          |
| FEATURE-1540     | Larger account rows and row actions      | DONE        | docs/plan/FEATURE-1540.md     |
| FEATURE-4358     | Release 6.9.0                            | DONE        | docs/plan/FEATURE-4358.md     |
| FEATURE-9A00     | Squash a range onto a new branch         | DONE        | docs/plan/FEATURE-9A00.md     |
| - PHASE01        | The squash engine                        | DONE        | (in FEATURE-9A00.md)          |
| - PHASE02        | Squash base, menu and dialog             | DONE        | (in FEATURE-9A00.md)          |
| FEATURE-D9C1     | Profile identity in every repository     | DONE        | docs/plan/FEATURE-D9C1.md     |
| - PHASE01        | Bulk local identity in Core              | DONE        | (in FEATURE-D9C1.md)          |
| - PHASE02        | The button on the home page              | DONE        | (in FEATURE-D9C1.md)          |
| FEATURE-839A     | Release 6.10.0                           | DONE        | docs/plan/FEATURE-839A.md     |
| FEATURE-075D     | Rename a branch from its badge           | DONE        | docs/plan/FEATURE-075D.md     |
| FEATURE-7CBA     | Release 6.11.0                           | DONE        | docs/plan/FEATURE-7CBA.md     |
| FEATURE-F7B5     | New application icon                     | DONE        | docs/plan/FEATURE-F7B5.md     |
| FEATURE-5736     | Release 6.12.0                           | DONE        | docs/plan/FEATURE-5736.md     |
| FEATURE-0DED     | Remove the splash screen                 | DONE        | docs/plan/FEATURE-0DED.md     |
| FEATURE-5096     | App icon in the output directory         | DONE        | docs/plan/FEATURE-5096.md     |
| FEATURE-0D4E     | Publish scripts for Windows and Linux    | DONE        | docs/plan/FEATURE-0D4E.md     |
| FEATURE-530E     | Release 6.13.0                           | DONE        | docs/plan/FEATURE-530E.md     |
| FEATURE-35EB     | New icon set without the tile            | DONE        | docs/plan/FEATURE-35EB.md     |
| FEATURE-EAB7     | Windows MSI build script                 | DONE        | docs/plan/FEATURE-EAB7.md     |
| - PHASE01        | Vendor the Enigma.Msi worker CLI         | DONE        | (in FEATURE-EAB7.md)          |
| - PHASE02        | The buildmsi script                      | DONE        | (in FEATURE-EAB7.md)          |
| FEATURE-AA46     | Release 6.14.0                           | DONE        | docs/plan/FEATURE-AA46.md     |
| FEATURE-E219     | Fill-the-frame icon set (final3)         | DONE        | docs/plan/FEATURE-E219.md     |
| FEATURE-69DF     | Release 6.15.0                           | DONE        | docs/plan/FEATURE-69DF.md     |
| FEATURE-D7D5     | Stacked ref badges in the History        | DONE        | docs/plan/FEATURE-D7D5.md     |
| - PHASE01        | Badge order: current, branches, tags     | DONE        | (in FEATURE-D7D5.md)          |
| - PHASE02        | Badges stacked, the line on top          | DONE        | (in FEATURE-D7D5.md)          |
| FEATURE-F452     | The line's items on badge menus          | DONE        | docs/plan/FEATURE-F452.md     |
| FEATURE-70CB     | Delete a branch and its remote at once   | DONE        | docs/plan/FEATURE-70CB.md     |
| FEATURE-0123     | Remote mark on tag badges                | DONE        | docs/plan/FEATURE-0123.md     |
| - PHASE01        | Read a remote's tags in Core             | DONE        | (in FEATURE-0123.md)          |
| - PHASE02        | The cloud on pushed tag badges           | DONE        | (in FEATURE-0123.md)          |
| FEATURE-2D0A     | Release 6.16.0                           | DONE        | docs/plan/FEATURE-2D0A.md     |
| FEATURE-0A3D     | Focus a dialog's first field or button   | DONE        | docs/plan/FEATURE-0A3D.md     |
| - PHASE01        | The focus rule on every dialog host      | DONE        | (in FEATURE-0A3D.md)          |
| - PHASE02        | Red questions for every destructive one  | DONE        | (in FEATURE-0A3D.md)          |
| FEATURE-83E5     | Badge menus: the badge's items only      | DONE        | docs/plan/FEATURE-83E5.md     |
| FEATURE-9D08     | Release 6.17.0                           | DONE        | docs/plan/FEATURE-9D08.md     |
| FEATURE-4F5C     | Repository tiles: menu and icon          | DONE        | docs/plan/FEATURE-4F5C.md     |
| - PHASE01        | Legible path, icon at 24                 | DONE        | (in FEATURE-4F5C.md)          |
| - PHASE02        | The tile's context menu                  | DONE        | (in FEATURE-4F5C.md)          |
| - PHASE03        | Store and draw a repository icon         | DONE        | (in FEATURE-4F5C.md)          |
| - PHASE04        | Choose an icon from the tile menu        | DONE        | (in FEATURE-4F5C.md)          |
| FEATURE-0CDE     | History search in its own bar            | DONE        | docs/plan/FEATURE-0CDE.md     |
| BUG-553F         | Disabled menu items grey their icon      | DONE        | docs/plan/BUG-553F.md         |
| FEATURE-092B     | Release 6.18.0                           | DONE        | docs/plan/FEATURE-092B.md     |
| FEATURE-6693     | Submodule support                        | DONE        | docs/plan/FEATURE-6693.md     |
| - PHASE01        | Read and update submodules in Core       | DONE        | (in FEATURE-6693.md)          |
| - PHASE02        | The Submodules dialog                    | DONE        | (in FEATURE-6693.md)          |
| - PHASE03        | Submodules follow the pin                | DONE        | (in FEATURE-6693.md)          |
| - PHASE04        | Working inside a submodule               | DONE        | (in FEATURE-6693.md)          |
| - PHASE05        | Pin changes: diff, guard, discard        | DONE        | (in FEATURE-6693.md)          |
| - PHASE06        | Push guard for submodule commits         | DONE        | (in FEATURE-6693.md)          |
| - PHASE07        | Pin conflicts on the conflict page       | DONE        | (in FEATURE-6693.md)          |
| BUG-FACC         | App crashes at startup: DI cycle         | DONE        | docs/plan/BUG-FACC.md         |
| FEATURE-9C3D     | Release 6.19.0                           | DONE        | docs/plan/FEATURE-9C3D.md     |
| CODE-REVIEW-6E56 | Fixes from review 2026-11-19             | DONE        | docs/plan/CODE-REVIEW-6E56.md |
| - PHASE01        | [High] SEC-01 System programs by path    | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE02        | [High] SEC-02 Atomic token and key files | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE03        | [High] EXC-01 Corrupt accounts backed up | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE04        | [High] SOLID-01 No service locator       | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE05        | [High] TEST-01 Desktop suite on Windows  | ABANDONED   | (in CODE-REVIEW-6E56.md)      |
| - PHASE06        | [Medium] SEC-03 Open never runs a file   | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE07        | [Medium] TEST-02 Token test on Windows   | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE08        | [Medium] EXC-02 Git start keeps cause    | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE09        | [Medium] ASYNC-01 No blocking at startup | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE10        | [Medium] SOLID-05 One git run sequence   | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE11        | [Medium] SOLID-04 Diff viewer lifetime   | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE12        | [Medium] ASYNC-02 Hosted refresh loops   | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE13        | [Medium] LOG-01 Rolling log file         | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE14        | [Medium] PERF-03 Validation off UI       | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE15        | [Medium] PERF-01 Bulk collection refills | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE16        | [Medium] PERF-02 Folded conflict context | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE17        | [Medium] TEST-03 No fixed test delays    | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE18        | [Medium] XAML-01 Field label styles      | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE19        | [Medium] XAML-02 One edge auto-scroll    | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE20        | [Medium] XAML-03 Theme colour resources  | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE21        | [Medium] STYLE-01 Null-forgiving removed | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE22        | [Medium] SOLID-03 Split SubmoduleService | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE23        | [Medium] SOLID-02 Shared clone flow      | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE24        | [Medium] SOLID-02 History ref commands   | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE25        | [Medium] SOLID-02 History row commands   | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE26        | [Medium] SOLID-03 History search, stash  | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE27        | [Medium] SOLID-02 Profiles page split    | DONE        | (in CODE-REVIEW-6E56.md)      |
| - PHASE28        | [Medium] SOLID-02 Operation reporter     | DONE        | (in CODE-REVIEW-6E56.md)      |
| FEATURE-A173     | Release 6.20.0                           | DONE        | docs/plan/FEATURE-A173.md     |
| FEATURE-8F0A     | Right panel and history date polish      | DONE        | docs/plan/FEATURE-8F0A.md     |
| - PHASE01        | Filter files behind a toggle             | DONE        | (in FEATURE-8F0A.md)          |
| - PHASE02        | One toolbar row per file list            | DONE        | (in FEATURE-8F0A.md)          |
| - PHASE03        | Commit date in the details header        | DONE        | (in FEATURE-8F0A.md)          |
| - PHASE04        | Exact date on a hovered line             | DONE        | (in FEATURE-8F0A.md)          |
| BUG-1DD7         | Uncommitted line after external commit   | DONE        | docs/plan/BUG-1DD7.md         |
| FEATURE-272A     | Near-fullscreen diffs and panel          | DONE        | docs/plan/FEATURE-272A.md     |
| - PHASE01        | Fullscreen mode on the history page      | DONE        | (in FEATURE-272A.md)          |
| - PHASE02        | F11 toggles, Escape leaves               | DONE        | (in FEATURE-272A.md)          |
| - PHASE03        | The window's chrome steps aside          | DONE        | (in FEATURE-272A.md)          |
| FEATURE-A097     | Committer above the details date         | DONE        | docs/plan/FEATURE-A097.md     |
| FEATURE-899B     | Release 6.21.0                           | DONE        | docs/plan/FEATURE-899B.md     |
| BUG-9A3A         | Five Desktop tests green on Linux        | DONE        | docs/plan/BUG-9A3A.md         |
| - PHASE01        | Command bar tests skip hidden buttons    | DONE        | (in BUG-9A3A.md)              |
| - PHASE02        | Dialog test uses a name no OS allows     | DONE        | (in BUG-9A3A.md)              |
| - PHASE03        | Watcher test reads the watch's failures  | DONE        | (in BUG-9A3A.md)              |
| BUG-2340         | Push re-tracks a gone upstream           | DONE        | docs/plan/BUG-2340.md         |
| FEATURE-4609     | Rename a branch on its remote too        | IN PROGRESS | docs/plan/FEATURE-4609.md     |
| - PHASE01        | Atomic rename on the remote, in Core     | DONE        | (in FEATURE-4609.md)          |
| - PHASE02        | Rename dialog offers the remote          | TODO        | (in FEATURE-4609.md)          |
| FEATURE-9C35     | Blue stage-all and unstage-all buttons   | TODO        | docs/plan/FEATURE-9C35.md     |

> `BUG-6EAA` abandoned at the user's request: out of the run's scope. Its unverified work (a Windows retry in
> `AtomicFile`, Windows-safe App test cleanup) is on the unmerged branch `bugfix/bug-6eaa-windows-test-suite`.
> Its Core half (the `AtomicFile` retry, a racing test that cannot hang) is redone by `BUG-3163`.

> `CODE-REVIEW-6E56-PHASE05` abandoned at planning by `/vibe` run `review/2026-11-19-solution-review-fixes` — its fix is verified only by running the Desktop suite on Windows, which this machine's standing rule forbids in `/vibe` runs; reopen it (with `BUG-6EAA`) where that suite may run.
