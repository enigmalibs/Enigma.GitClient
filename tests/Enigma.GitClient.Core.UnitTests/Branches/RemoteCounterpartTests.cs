using System;
using Enigma.GitClient.Core.Branches;
using Enigma.GitClient.Core.History;
using Enigma.GitClient.Core.Refs;
using Xunit;

namespace Enigma.GitClient.Core.UnitTests.Branches;

/// <summary>
/// Which remote branch is "the same branch on the remote": the one a local branch follows under its
/// own name, and no other (FEATURE-4609).
/// </summary>
public sealed class RemoteCounterpartTests
{
    private const string LocalSha = "1111111111111111111111111111111111111111";

    private const string RemoteSha = "2222222222222222222222222222222222222222";

    private static GitBranch Local(string name, string? upstream, bool gone = false)
        => new(
            GitBranch.LocalPrefix + name,
            LocalSha,
            false,
            upstream,
            new BranchTracking(0, 0, gone),
            GitSignature.Empty,
            DateTimeOffset.UnixEpoch,
            "A subject");

    private static GitBranch Remote(string shortName)
        => new(
            GitBranch.RemotePrefix + shortName,
            RemoteSha,
            false,
            null,
            BranchTracking.None,
            GitSignature.Empty,
            DateTimeOffset.UnixEpoch,
            "A subject");

    private static RefCollection Refs(GitBranch[] local, params GitBranch[] remote) => new(local, remote, [], []);

    [Fact]
    public void Of_ABranchThatFollowsItsOwnNameOnARemote_IsThatRemoteBranch_AtTheCommitLastFetched()
    {
        RefCollection refs = Refs([Local("topic", "origin/topic")], Remote("origin/topic"));

        RemoteCounterpart? published = RemoteCounterpart.Of(refs, "topic");

        Assert.Equal(new RemoteCounterpart("origin", "topic", RemoteSha), published);
        Assert.Equal("origin/topic", published!.ShortName);
    }

    [Fact]
    public void Of_ABranchThatFollowsNothing_HasNone_EvenBesideARemoteBranchOfItsName()
    {
        // Nothing records that the two are one branch: a name that merely matches is not enough.
        RefCollection refs = Refs([Local("topic", upstream: null)], Remote("origin/topic"));

        Assert.Null(RemoteCounterpart.Of(refs, "topic"));
    }

    [Fact]
    public void Of_ABranchWhoseUpstreamIsGone_HasNone()
    {
        RefCollection refs = Refs([Local("topic", "origin/topic", gone: true)]);

        Assert.Null(RemoteCounterpart.Of(refs, "topic"));
    }

    [Fact]
    public void Of_ABranchThatFollowsAnotherName_HasNone()
    {
        // "work" follows origin/main: renaming "work" must never offer to rename main.
        RefCollection refs = Refs([Local("work", "origin/main")], Remote("origin/main"), Remote("origin/work"));

        Assert.Null(RemoteCounterpart.Of(refs, "work"));
    }

    [Fact]
    public void Of_WithoutTheRemoteTrackingBranch_HasNone()
    {
        // Nothing here says which commit the remote's branch is on.
        RefCollection refs = Refs([Local("topic", "origin/topic")], Remote("origin/main"));

        Assert.Null(RemoteCounterpart.Of(refs, "topic"));
    }

    [Theory]
    [InlineData("feature/login", "origin/feature/login", "origin")]
    [InlineData("topic", "fork/topic", "fork")]
    [InlineData("release/2.0/fixes", "fork/release/2.0/fixes", "fork")]
    public void Of_TakesTheRemoteBeforeTheFirstSlash(string branch, string upstream, string remote)
    {
        RefCollection refs = Refs([Local(branch, upstream)], Remote(upstream));

        RemoteCounterpart? published = RemoteCounterpart.Of(refs, branch);

        Assert.NotNull(published);
        Assert.Equal(remote, published.Remote);
        Assert.Equal(branch, published.Name);
        Assert.Equal(upstream, published.ShortName);
    }

    [Theory]
    [InlineData("topic", "main")]
    [InlineData("login", "feature/login")]
    public void Of_ABranchThatFollowsALocalBranch_HasNone(string branch, string upstream)
    {
        // git abbreviates a local upstream to its bare name: there is no remote in it.
        RefCollection refs = Refs([Local(branch, upstream), Local(upstream, upstream: null)]);

        Assert.Null(RemoteCounterpart.Of(refs, branch));
    }

    [Fact]
    public void Of_ABranchThatIsNotThere_HasNone()
    {
        RefCollection refs = Refs([Local("main", "origin/main")], Remote("origin/main"), Remote("origin/topic"));

        Assert.Null(RemoteCounterpart.Of(refs, "topic"));
    }

    [Fact]
    public void Of_ReadsOnlyTheBranchAskedFor()
    {
        RefCollection refs = Refs(
            [Local("main", "origin/main"), Local("topic", upstream: null)],
            Remote("origin/main"),
            Remote("origin/topic"));

        Assert.Equal("origin/main", RemoteCounterpart.Of(refs, "main")?.ShortName);
        Assert.Null(RemoteCounterpart.Of(refs, "topic"));
    }

    [Fact]
    public void Of_NeedsReferencesAndAName()
    {
        Assert.Throws<ArgumentNullException>(() => RemoteCounterpart.Of(null!, "topic"));
        Assert.Throws<ArgumentException>(() => RemoteCounterpart.Of(RefCollection.Empty, " "));
    }
}
