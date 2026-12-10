using System;
using Enigma.GitClient.Core.History;
using Enigma.GitClient.Core.Refs;
using Enigma.GitClient.Core.Sync;
using Xunit;

namespace Enigma.GitClient.Core.UnitTests.Sync;

/// <summary>
/// Where the push of a branch goes, and whether it records the branch's upstream: one rule, which every
/// push of a branch is built with (BUG-2340).
/// </summary>
public sealed class PushRequestTests
{
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";

    private static GitBranch Local(string name, string? upstream, bool gone = false)
        => new(
            GitBranch.LocalPrefix + name,
            Sha,
            true,
            upstream,
            new BranchTracking(0, 0, gone),
            GitSignature.Empty,
            DateTimeOffset.UnixEpoch,
            "A subject");

    [Fact]
    public void ForBranch_ABranchThatFollowsNothing_GoesToOriginAndRecordsItsUpstream()
    {
        PushRequest request = PushRequest.ForBranch("topic", Local("topic", upstream: null));

        Assert.Equal("origin", request.Remote);
        Assert.Equal("topic", request.Branch);
        Assert.True(request.SetUpstream);
        Assert.True(request.PushTags);
    }

    [Fact]
    public void ForBranch_ABranchWhoseUpstreamIsThere_IsPushedToItsRemoteAndKeepsItsUpstream()
    {
        PushRequest request = PushRequest.ForBranch("main", Local("main", "origin/main"));

        Assert.Equal("origin", request.Remote);
        Assert.Equal("main", request.Branch);
        Assert.False(request.SetUpstream);
        Assert.True(request.PushTags);
        Assert.DoesNotContain("--set-upstream", SyncService.BuildPushArguments(request));
    }

    [Fact]
    public void ForBranch_GoesToTheRemoteTheBranchFollows()
    {
        PushRequest request = PushRequest.ForBranch("topic", Local("topic", "fork/topic"));

        Assert.Equal("fork", request.Remote);
        Assert.False(request.SetUpstream);
    }

    [Fact]
    public void ForBranch_AnUpstreamTheRemoteNoLongerHas_CountsAsNone()
    {
        // Renamed here, and its old name deleted from the remote: git still reports "origin/old", gone.
        PushRequest request = PushRequest.ForBranch("new", Local("new", "origin/old", gone: true));

        Assert.Equal("origin", request.Remote);
        Assert.Equal("new", request.Branch);
        Assert.True(request.SetUpstream);
        Assert.Contains("--set-upstream", SyncService.BuildPushArguments(request));
    }

    [Fact]
    public void ForBranch_AGoneUpstreamOnAnotherRemote_GoesToOrigin()
    {
        PushRequest request = PushRequest.ForBranch("topic", Local("topic", "fork/topic", gone: true));

        Assert.Equal("origin", request.Remote);
        Assert.True(request.SetUpstream);
    }

    [Fact]
    public void ForBranch_WithNoBranchAtAll_GoesToOriginAndNamesNone()
    {
        // A detached HEAD: there is no branch to read an upstream from.
        PushRequest request = PushRequest.ForBranch(null, null);

        Assert.Equal("origin", request.Remote);
        Assert.Null(request.Branch);
        Assert.True(request.SetUpstream);
        Assert.True(request.PushTags);
    }

    [Fact]
    public void ForBranch_RecordsTheUpstreamWhenAskedTo_WhateverTheBranchFollows()
    {
        PushRequest request = PushRequest.ForBranch("main", Local("main", "origin/main"), setUpstream: true);

        Assert.Equal("origin", request.Remote);
        Assert.True(request.SetUpstream);
    }

    [Theory]
    [InlineData("feature/login", "origin/feature/login", "origin")]
    [InlineData("feature/login", "fork/feature/login", "fork")]
    [InlineData("topic", "main", "origin")]
    public void ForBranch_TakesTheRemoteBeforeTheFirstSlash(string name, string upstream, string remote)
    {
        PushRequest request = PushRequest.ForBranch(name, Local(name, upstream));

        Assert.Equal(remote, request.Remote);
        Assert.Equal(name, request.Branch);
        Assert.False(request.SetUpstream);
    }

    [Fact]
    public void ForBranch_NeverForcesAndNeverDeletes()
    {
        PushRequest request = PushRequest.ForBranch("new", Local("new", "origin/old", gone: true));

        Assert.False(request.ForceWithLease);
        Assert.Null(request.ExpectedRemoteTip);
        Assert.False(request.Delete);
    }
}
