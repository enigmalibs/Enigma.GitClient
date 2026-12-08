# FEATURE-A097 — Committer above the details date

**Status:** TODO
**Type:** FEATURE
**Branch:** `feature/feature-a097-committer-identity`
**Run:** feature/2026-12-08-committer-release-6-21

## Objective

The right panel's header shows the selected commit's subject and, under it, its date and time
(FEATURE-8F0A-PHASE03). Add, between the two, **who committed it**: the committer's identity, as git
records it (`Name <email>`), directly above the date.

## Context & constraints

- The header is `DetailsHeader` in `src/Enigma.GitClient.Desktop/Views/Pages/HistoryPageView.axaml`.
  Its first column is a `StackPanel` holding `DetailsSubject` (14 px, semibold) and `DetailsDate`
  (12 px, secondary brush, `IsVisible="{Binding HasDetailsCommit}"`). The buttons on its right stay
  vertically centred. The same header serves the fullscreen mode (FEATURE-272A).
- `GitCommit` already carries `Committer` (`GitSignature`: `Name`, `Email`, `When`), read by
  `CommitLogParser` (`%cn`, `%ce`, `%cI`). Nothing in the app shows it yet. The history's avatar, the
  date column, the header's date and the commit-details dialog all use the **author**.
- `CommitRowViewModel` builds one row per history line, so a history of 100,000 lines builds 100,000
  rows. Only the details row ever reads the committer, so its text is formatted the first time it is
  read and then kept (the `HoverDateText` pattern, `field ??=`).
- `GitSignature.ToString()` gives `Name <email>`, or the name alone when there is no email. The
  avatar's tooltip and the details dialog already use it.
- The house MVVM style: explicit properties, no source generators. Compiled bindings.
- Five Desktop tests already fail on this branch's base (FEATURE-272A's baseline). They are not this
  item's to fix.

## Steps

1. **Core**: `GitSignature.IsSameIdentityAs(GitSignature other)`. It is true when the names match
   exactly (ordinal) and the emails match ignoring case. `When` is ignored. Unit tests in
   `tests/Enigma.GitClient.Core.UnitTests/History/GitCommitTests.cs`.
2. **`CommitRowViewModel`**: two read-only properties, formatted on first read and kept. Both are empty
   for the uncommitted line.
   - `CommitterText`:
     - the committer's `ToString()`;
     - when `!Committer.IsSameIdentityAs(Author)`, followed by ` · authored by <author's name>` (the
       email if the name is empty).
   - `CommitterTooltip`:
     - `Author and committer: <committer>` when they are the same;
     - otherwise `Committer: <committer>` and `Author: <author>` on two lines.
3. **`HistoryPageView.axaml`**: a `DetailsCommitter` `TextBlock` between `DetailsSubject` and
   `DetailsDate`. It is:
   - 12 px, in `EnigmaForegroundBrush`, trimmed with an ellipsis;
   - its text is `DetailsRow.CommitterText`, its tooltip `DetailsRow.CommitterTooltip`;
   - visible only while that text is not empty (`StringConverters.IsNotNullOrEmpty`).

   The header comment names FEATURE-A097.
4. **Tests**:
   - view model: same person; a different author; the uncommitted line;
   - headless, over a real repository with one commit whose committer differs from its author:
     - the committer line sits under the subject and over the date;
     - it shows `Name <email>`, with its tooltip;
     - the other commit adds `· authored by`;
     - the uncommitted line shows no identity.

## Acceptance criteria

- A selected commit's header shows, in order: its subject, its committer's `Name <email>`, its date and
  time.
- When the author is someone else, the line adds ` · authored by <author's name>`. The tooltip names
  both, in full.
- The uncommitted line shows no identity line.
- The text is built only when first read, not for every row.
- Zero new warnings, and the whole suite green against the run's baseline. The new tests pass.

## Out of scope

- A *Committer* row in the commit-details dialog.
- Showing the committer's date, or changing which date the header shows (it stays the author's,
  as the date column shows).
- Avatars in the header.

## Decisions taken autonomously

| Question | Chosen | Why | Alternatives rejected |
|---|---|---|---|
| Which identity is "the committer"? | Git's committer, plus ` · authored by <name>` when a different person wrote the commit | The request names the committer. The date under the line is the author's, and on a GitHub web merge the committer is `GitHub <noreply@github.com>`: naming the author too keeps the line and the date honest. In most commits the two are the same person, and the line is just `Name <email>` | Author only (contradicts the request); committer only (a rebased or web-merged commit would pair one person's name with another's date) |
| The identity's form | `Name <email>` (`GitSignature.ToString()`) | Git's own form, already used by the avatar's tooltip and the details dialog | Name alone (two people can share a name); email alone |
| Tooltip | `Author and committer: …`, or `Committer: …` and `Author: …` on two lines | The line may be trimmed in a narrow panel. The tooltip gives both identities in full, labelled as the details dialog labels the author | The text repeated as is |
| When are two signatures the same person? | Name ordinal, email ignoring case, timestamps ignored | Emails are case-insensitive in practice. An amend or a rebase changes the committer's date, not who they are | Comparing whole signatures (dates always differ after a rebase); comparing emails only |
| Where that rule lives | `GitSignature.IsSameIdentityAs` in Core | It is a rule about git identities, unit-testable without a view | A private helper in the view model |
| Style | 12 px, `EnigmaForegroundBrush`, trimmed; the date stays secondary | Three lines, three levels: subject, who, when | The secondary brush for both (the two lines blur together) |
| Uncommitted line | No identity line, hidden while the text is empty | There is no commit, so no committer | A placeholder such as the configured `user.name` |
| Cost on large histories | Formatted on first read and kept | Only the details row reads it (the `HoverDateText` pattern) | Formatting in the constructor for every row |
| Phasing | One phase | One header line, its view-model text and its tests: well under 30 minutes of review | Splitting Core from Desktop |
