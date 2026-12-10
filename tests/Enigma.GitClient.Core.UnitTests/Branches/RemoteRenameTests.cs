using System;
using System.Collections.Generic;
using Enigma.GitClient.Core.Branches;
using Enigma.GitClient.Core.Sync;
using Xunit;

namespace Enigma.GitClient.Core.UnitTests.Branches;

/// <summary>
/// The one push that renames a branch on a remote, and the reading of what the remote answers —
/// against what git 2.52 wrote for each case, with a bare repository as the remote (FEATURE-4609).
/// </summary>
public sealed class RemoteRenameTests
{
    private const string Tip = "0123456789abcdef0123456789abcdef01234567";

    // ---------------------------------------------------------------- the push

    [Fact]
    public void BuildRemoteRenameArguments_CreatesTheNewNameOnTheRemotesOwnCommitAndDeletesTheOld_InOneAtomicPush()
    {
        List<string> arguments = BranchService.BuildRemoteRenameArguments("origin", "old", "feature/new", Tip);

        Assert.Equal(
            [
                "push",
                "--porcelain",
                "--atomic",
                "--no-follow-tags",
                "--recurse-submodules=check",
                "--force-with-lease=refs/heads/feature/new:",
                $"--force-with-lease=refs/heads/old:{Tip}",
                "origin",
                $"{Tip}:refs/heads/feature/new",
                ":refs/heads/old",
            ],
            arguments);
    }

    [Fact]
    public void BuildRemoteRenameArguments_NeverPassesABareForce_AndNeverPushesTheLocalBranch()
    {
        List<string> arguments = BranchService.BuildRemoteRenameArguments("origin", "old", "new", Tip);

        Assert.DoesNotContain("--force", arguments);
        Assert.DoesNotContain("-f", arguments);
        Assert.DoesNotContain("--force-with-lease", arguments);

        // Every lease is a condition on one reference, and what is pushed is a commit, not a branch:
        // nothing the local branch holds is published.
        Assert.All(
            arguments.FindAll(argument => argument.StartsWith("--force-with-lease", StringComparison.Ordinal)),
            lease => Assert.StartsWith("--force-with-lease=refs/heads/", lease, StringComparison.Ordinal));
        Assert.DoesNotContain("new", arguments);
        Assert.DoesNotContain("old", arguments);

        // Nor a tag: with push.followTags set, git would send the annotated tags of that commit's
        // history along with it.
        Assert.Contains("--no-follow-tags", arguments);
        Assert.DoesNotContain("--follow-tags", arguments);
        Assert.DoesNotContain("--tags", arguments);
    }

    [Fact]
    public void BuildRemoteRenameArguments_AcceptsASha256Commit()
    {
        string tip = new('a', 64);

        Assert.Contains($"{tip}:refs/heads/new", BranchService.BuildRemoteRenameArguments("origin", "old", "new", tip));
    }

    [Theory]
    [InlineData("--upload-pack=evil", Tip)]
    [InlineData("-o", Tip)]
    [InlineData("origin", "0123456")]
    [InlineData("origin", "origin/old")]
    [InlineData("origin", "g123456789abcdef0123456789abcdef01234567")]
    [InlineData("origin", "")]
    [InlineData(" ", Tip)]
    public void BuildRemoteRenameArguments_RefusesWhatIsNotARemoteAndAFullObjectName(string remote, string tip)
        => Assert.ThrowsAny<ArgumentException>(() => BranchService.BuildRemoteRenameArguments(remote, "old", "new", tip));

    // ---------------------------------------------------------------- what the remote answers

    [Fact]
    public void Read_TheRemoteAlreadyHasTheNewName_SaysSo()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "To ../origin.git\n"
            + $"!\t{Tip}:refs/heads/new\t[rejected] (stale info)\n"
            + "!\t(delete):refs/heads/old\t[rejected] (atomic push failed)\n"
            + "Done\n",
            "error: failed to push some refs to '../origin.git'\n");

        Assert.Equal(SyncFailureKind.StaleLease, failure.Kind);
        Assert.True(failure.IsRecoverableLocally);
        Assert.Equal(
            "\"origin\" already has a branch called \"new\", which this repository has not fetched. "
            + "Nothing was renamed. Fetch, then choose another name.",
            failure.Message);
        Assert.Contains("(stale info)", failure.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void NewNameTaken_SaysWhatTheLeaseSays_WhenTheRemoteWasAskedBeforeThePush()
    {
        // Asked first, the remote answers with the reference itself: the same finding as a lease
        // that refuses, so the same sentence and the same way out.
        SyncFailure asked = RemoteRenameRefusal.NewNameTaken("origin", "new", $"{Tip}\trefs/heads/new");

        SyncFailure refused = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            $"!\t{Tip}:refs/heads/new\t[rejected] (stale info)\n",
            string.Empty);

        Assert.Equal(SyncFailureKind.StaleLease, asked.Kind);
        Assert.True(asked.IsRecoverableLocally);
        Assert.Equal(refused.Message, asked.Message);
        Assert.Equal($"{Tip}\trefs/heads/new", asked.Detail);
    }

    [Fact]
    public void Read_TheRemotesBranchMovedSinceTheLastFetch_SaysWhatRenamingItWouldLose()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "To ../origin.git\n"
            + "!\t(delete):refs/heads/old\t[rejected] (stale info)\n"
            + $"!\t{Tip}:refs/heads/new\t[rejected] (atomic push failed)\n"
            + "Done\n",
            "error: atomic push failed for ref refs/heads/old. status: 7\n"
            + "error: failed to push some refs to '../origin.git'\n");

        Assert.Equal(SyncFailureKind.StaleLease, failure.Kind);
        Assert.Equal(
            "\"origin/old\" has moved since it was last fetched: renaming it now would drop commits nobody here "
            + "has seen. Nothing was renamed. Fetch, look at what arrived, then rename again.",
            failure.Message);
    }

    [Theory]
    [InlineData("[remote rejected] (deletion of the current branch prohibited)")]
    [InlineData("[remote rejected] (refusing to delete the current branch: refs/heads/main)")]
    public void Read_TheBranchTheRemoteChecksOut_IsNotDeleted_AndTheSentenceSaysWhatToDo(string summary)
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "main",
            "trunk",
            "To ../origin.git\n"
            + $"!\t:refs/heads/main\t{summary}\n"
            + $"!\t{Tip}:refs/heads/trunk\t[remote rejected] (atomic push failure)\n"
            + "Done\n",
            "remote: error: refusing to delete the current branch: refs/heads/main\n"
            + "error: failed to push some refs to '../origin.git'\n");

        Assert.Equal(SyncFailureKind.Unknown, failure.Kind);
        Assert.Equal(
            "\"main\" is the branch \"origin\" checks out by default, and a remote does not delete that one. "
            + "Nothing was renamed. Choose another default branch on the host first, or rename the branch here only.",
            failure.Message);
    }

    [Fact]
    public void Read_ARefusalOfTheRemotesOwn_IsSaidInTheRemotesWords()
    {
        // "old" renamed to "old/sub": the remote cannot hold a branch inside another.
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "old/sub",
            "To ../origin.git\n"
            + $"!\t{Tip}:refs/heads/old/sub\t[remote rejected] (atomic transaction failed)\n"
            + "!\t:refs/heads/old\t[remote rejected] (atomic transaction failed)\n"
            + "Done\n",
            "remote: error: cannot lock ref 'refs/heads/old/sub': 'refs/heads/old' exists; cannot create 'refs/heads/old/sub'\n"
            + "error: failed to push some refs to '../origin.git'\n");

        Assert.Equal(SyncFailureKind.Unknown, failure.Kind);
        Assert.Equal(
            "\"origin\" refused to rename \"old\": cannot lock ref 'refs/heads/old/sub': 'refs/heads/old' exists; "
            + "cannot create 'refs/heads/old/sub'. Nothing was renamed.",
            failure.Message);
        Assert.Contains("atomic transaction failed", failure.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_AHookThatSaysNothing_IsSaidWithTheReasonGitReports()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "!\t:refs/heads/old\t[remote rejected] (pre-receive hook declined)\n"
            + $"!\t{Tip}:refs/heads/new\t[remote rejected] (atomic push failure)\n",
            "error: failed to push some refs to 'https://example.com/team/app.git'\n");

        Assert.Equal(
            "\"origin\" refused to rename \"old\": pre-receive hook declined. Nothing was renamed.",
            failure.Message);
    }

    [Fact]
    public void Read_EveryErrorTheRemoteWrote_IsQuoted_NotOnlyTheFirst()
    {
        // The shape of a host's answer for a protected branch: what failed, then why, on two lines.
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "!\t:refs/heads/old\t[remote rejected] (protected branch hook declined)\n"
            + $"!\t{Tip}:refs/heads/new\t[remote rejected] (atomic push failure)\n",
            "remote: error: GH006: Protected branch update failed for refs/heads/old.        \n"
            + "remote: error: Cannot delete this protected branch\n"
            + "error: failed to push some refs to 'https://example.com/team/app.git'\n");

        Assert.Equal(SyncFailureKind.Unknown, failure.Kind);
        Assert.Equal(
            "\"origin\" refused to rename \"old\": GH006: Protected branch update failed for refs/heads/old. "
            + "Cannot delete this protected branch. Nothing was renamed.",
            failure.Message);
    }

    [Fact]
    public void Read_AHookThatDeclines_IsQuoted_ItsPlainLinesBeingTheExplanation()
    {
        // A hook explains itself in plain lines, and so does a host that protects a branch with one.
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "!\t:refs/heads/old\t[remote rejected] (pre-receive hook declined)\n"
            + $"!\t{Tip}:refs/heads/new\t[remote rejected] (atomic push failure)\n",
            "remote: \n"
            + "remote: ========================================\n"
            + "remote: You are not allowed to delete protected branches from this project.\n"
            + "remote: Only a maintainer can delete a protected branch.\n"
            + "remote: ========================================\n"
            + "To https://example.com/team/app.git\n"
            + "error: failed to push some refs to 'https://example.com/team/app.git'\n");

        Assert.Equal(
            "\"origin\" refused to rename \"old\": You are not allowed to delete protected branches from this project. "
            + "Only a maintainer can delete a protected branch. Nothing was renamed.",
            failure.Message);
    }

    [Fact]
    public void Read_AHookThatDeclines_IsQuotedBeforeTheErrorGitAddsForIt()
    {
        // An update hook: its own line, then the error git itself writes for the reference.
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "!\t:refs/heads/old\t[remote rejected] (hook declined)\n"
            + $"!\t{Tip}:refs/heads/new\t[remote rejected] (atomic push failure)\n",
            "remote: Branches are deleted by the release team.\n"
            + "remote: error: hook declined to update refs/heads/old\n");

        Assert.Equal(
            "\"origin\" refused to rename \"old\": Branches are deleted by the release team. "
            + "hook declined to update refs/heads/old. Nothing was renamed.",
            failure.Message);
    }

    [Fact]
    public void Read_ALongAnswer_IsQuotedByItsFirstLines_AndKeptWholeInTheDetail()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "!\t:refs/heads/old\t[remote rejected] (pre-receive hook declined)\n",
            "remote: one\nremote: two\nremote: three\nremote: four\nremote: five\n");

        Assert.Equal("\"origin\" refused to rename \"old\": one. two. three. Nothing was renamed.", failure.Message);
        Assert.Contains("remote: five", failure.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_WhatTheRemoteWritesBesideARefusalOfItsOwn_IsNotTakenForTheReason()
    {
        // No hook declined: the plain lines of a push are progress and notices, and only an error
        // explains the refusal.
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "!\t:refs/heads/old\t[remote rejected] (deletion prohibited)\n"
            + $"!\t{Tip}:refs/heads/new\t[remote rejected] (atomic push failure)\n",
            "remote: Resolving deltas: 100% (2/2), done.\n"
            + "remote: error: denying ref deletion for refs/heads/old\n"
            + "remote: Create a pull request for 'new' by visiting https://example.com/team/app/pull/new/new\n");

        Assert.Equal(
            "\"origin\" refused to rename \"old\": denying ref deletion for refs/heads/old. Nothing was renamed.",
            failure.Message);
    }

    [Fact]
    public void Read_AReasonWithBracketsOfItsOwn_IsReadWhole()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "!\t:refs/heads/old\t[remote rejected] (TF402455: Pushes to this branch are not permitted (policy).)\n"
            + $"!\t{Tip}:refs/heads/new\t[remote rejected] (atomic push failure)\n",
            "error: failed to push some refs to 'https://example.com/team/app.git'\n");

        Assert.Equal(
            "\"origin\" refused to rename \"old\": TF402455: Pushes to this branch are not permitted (policy). "
            + "Nothing was renamed.",
            failure.Message);
    }

    [Fact]
    public void Read_ARefusalWithNoReasonAtAll_SaysThatItGaveNone()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "!\t:refs/heads/old\t[remote rejected] (atomic push failure)\n"
            + $"!\t{Tip}:refs/heads/new\t[remote rejected] (atomic push failure)\n",
            string.Empty);

        Assert.Equal("\"origin\" refused to rename \"old\" and gave no reason. Nothing was renamed.", failure.Message);
    }

    [Fact]
    public void Read_ReadsWindowsLineEndingsToo()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            $"To ../origin.git\r\n!\t{Tip}:refs/heads/new\t[rejected] (stale info)\r\n!\t(delete):refs/heads/old\t[rejected] (atomic push failed)\r\nDone\r\n",
            string.Empty);

        Assert.Equal(SyncFailureKind.StaleLease, failure.Kind);
        Assert.StartsWith("\"origin\" already has a branch called \"new\"", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_ARemoteThatCouldNotBeReached_IsClassifiedAsAnyTransfer_AndSaysNothingWasRenamed()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "nowhere",
            "old",
            "new",
            string.Empty,
            "fatal: '../nowhere.git' does not appear to be a git repository\n"
            + "fatal: Could not read from remote repository.\n");

        Assert.Equal(SyncFailureKind.UnknownRemote, failure.Kind);
        Assert.Equal(
            "That remote could not be read. Check its URL, and that you have access to it. Nothing was renamed.",
            failure.Message);
    }

    [Fact]
    public void Read_ARefusedToken_SaysSo()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            string.Empty,
            "remote: Permission to team/app.git denied to ada.\n"
            + "fatal: unable to access 'https://example.com/team/app.git/': The requested URL returned error: 403\n",
            usedHostToken: true);

        Assert.Equal(SyncFailureKind.Authentication, failure.Kind);
        Assert.EndsWith(" Nothing was renamed.", failure.Message, StringComparison.Ordinal);
        Assert.Equal(
            SyncErrorMapper.Map("fatal: The requested URL returned error: 403", usedHostToken: true).Message + " Nothing was renamed.",
            failure.Message);
    }

    [Fact]
    public void Read_ARemoteThatCannotApplyTwoReferencesTogether_SaysTheThreeStepWay()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            string.Empty,
            "fatal: the receiving end does not support --atomic push\n");

        Assert.Equal(SyncFailureKind.Unknown, failure.Kind);
        Assert.Equal(
            "\"origin\" cannot rename a branch in one step. Nothing was renamed. Rename it here only, delete the old "
            + "name there, then push.",
            failure.Message);
    }

    [Fact]
    public void Read_WhenTheOldNameCouldNotBeGivenBack_SaysWhichNameTheBranchHas()
    {
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            $"!\t{Tip}:refs/heads/new\t[rejected] (stale info)\n"
            + "!\t(delete):refs/heads/old\t[rejected] (atomic push failed)\n",
            string.Empty,
            nameGivenBack: false);

        Assert.DoesNotContain("Nothing was renamed", failure.Message, StringComparison.Ordinal);
        Assert.Contains(
            "The remote was not changed, but the branch is called \"new\" here now: its old name could not be given back.",
            failure.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Read_AnotherBranchsStaleLease_IsNotTakenForThisRenames()
    {
        // A line about a reference this rename does not touch says nothing about its two names.
        SyncFailure failure = RemoteRenameRefusal.Read(
            "origin",
            "old",
            "new",
            "!\t(delete):refs/heads/older\t[rejected] (stale info)\n",
            string.Empty);

        Assert.Equal(SyncFailureKind.Unknown, failure.Kind);
        Assert.Equal("\"origin\" refused to rename \"old\" and gave no reason. Nothing was renamed.", failure.Message);
    }
}
