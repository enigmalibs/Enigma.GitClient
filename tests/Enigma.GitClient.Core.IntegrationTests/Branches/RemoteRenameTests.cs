using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Enigma.GitClient.Core.Branches;
using Enigma.GitClient.Core.Git;
using Enigma.GitClient.Core.IntegrationTests.Infrastructure;
using Enigma.GitClient.Core.Refs;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Core.Sync;
using Xunit;

namespace Enigma.GitClient.Core.IntegrationTests.Branches;

/// <summary>
/// Renames a branch here and on its remote in one step, against real git and a bare repository
/// standing in as the remote (FEATURE-4609).
/// </summary>
/// <remarks>
/// What is worth proving belongs to git: that the push is all or nothing, that a lease refuses a
/// remote which moved, that the remote answers for a name pushed to it since the last fetch, and
/// that nothing is published or dropped on the way. Each refusal is asserted on both sides — the
/// remote unchanged, the branch under its old name here.
/// </remarks>
public sealed class RemoteRenameTests : IAsyncLifetime
{
    private GitWorkspace _workspace = null!;
    private CoreTestHost _host = null!;
    private TemporaryRepository _origin = null!;
    private TemporaryRepository _local = null!;
    private RepositoryHandle _handle = null!;

    public async ValueTask InitializeAsync()
    {
        _workspace = GitWorkspace.Create();
        _host = CoreTestHost.Create(_workspace);

        _origin = await _workspace.InitRepositoryAsync("origin", bare: true);
        _local = await _workspace.InitRepositoryAsync("local");

        await _local.CommitFileAsync("README.md", "# one\n", "Add the readme");
        await _local.GitAsync("remote", "add", "origin", _origin.Path);
        await _local.GitAsync("push", "--set-upstream", "origin", "main");

        RepositoryDiscoveryResult discovery = await _host.GetRequiredService<IRepositoryLocator>()
            .DiscoverAsync(_local.Path, TestContext.Current.CancellationToken);

        _handle = discovery.Repository!;
    }

    public async ValueTask DisposeAsync()
    {
        _host.Dispose();
        await _workspace.DisposeAsync();
    }

    private IBranchService Service => _host.GetRequiredService<IBranchService>();

    private Task RenameAsync(string oldName, string newName)
        => Service.RenameWithRemoteAsync(_handle, oldName, newName, TestContext.Current.CancellationToken);

    private async Task<GitBranch?> LocalAsync(string name)
    {
        RefCollection refs = await _host.GetRequiredService<IRefReader>()
            .GetRefsAsync(_handle, TestContext.Current.CancellationToken);

        return refs.LocalBranches.SingleOrDefault(branch => branch.ShortName == name);
    }

    /// <summary>The branches the remote has, in name order.</summary>
    private Task<IReadOnlyList<string>> RemoteBranchesAsync()
        => _origin.GitLinesAsync("for-each-ref", "--format=%(refname:short)", "refs/heads/");

    /// <summary>The remote-tracking branches this repository has, in name order.</summary>
    private Task<IReadOnlyList<string>> TrackingBranchesAsync()
        => _local.GitLinesAsync("for-each-ref", "--format=%(refname:short)", "refs/remotes/origin/");

    /// <summary>
    /// A branch with one commit of its own, published under its own name. <c>main</c> stays checked out
    /// unless <paramref name="checkedOut"/> says otherwise.
    /// </summary>
    /// <returns>The commit the remote has for it.</returns>
    private async Task<string> PublishAsync(string name, bool checkedOut = false)
    {
        await _local.GitAsync("checkout", "-b", name);
        string tip = await _local.CommitFileAsync($"src/{name.Replace('/', '-')}.txt", "one\n", $"Work on {name}");
        await _local.GitAsync("push", "--set-upstream", "origin", name);

        if (!checkedOut)
        {
            await _local.GitAsync("checkout", "main");
        }

        return tip;
    }

    /// <summary>
    /// A second clone of the remote, so that the remote can move while this repository is unaware.
    /// </summary>
    private async Task<TemporaryRepository> BuildSecondCloneAsync()
    {
        string path = System.IO.Path.Combine(_workspace.RootPath, "other");
        System.IO.Directory.CreateDirectory(path);

        await GitCli.RunAsync(_workspace.RootPath, _workspace.Environment, ["clone", _origin.Path, path]);

        return new TemporaryRepository(_workspace, path, isBare: false);
    }

    // ---------------------------------------------------------------- renamed on both sides

    [Fact]
    public async Task RenameWithRemoteAsync_RenamesTheBranchHereAndThere_AndItFollowsItsNewName()
    {
        string tip = await PublishAsync("old");

        await RenameAsync("old", "feature/new");

        Assert.Null(await LocalAsync("old"));

        GitBranch renamed = Assert.IsType<GitBranch>(await LocalAsync("feature/new"));
        Assert.Equal(tip, renamed.TargetSha);
        Assert.Equal("origin/feature/new", renamed.UpstreamShortName);
        Assert.False(renamed.Tracking.IsUpstreamGone);
        Assert.True(renamed.Tracking.IsSynchronised);

        // The remote has the new name on the commit the old one was on, and the old one no more.
        string[] there = ["feature/new", "main"];
        Assert.Equal(there, await RemoteBranchesAsync());
        Assert.Equal(tip, await _origin.ResolveAsync("refs/heads/feature/new"));

        // git recorded the remote's side of it here too, without a fetch.
        string[] tracked = ["origin/feature/new", "origin/main"];
        Assert.Equal(tracked, await TrackingBranchesAsync());

        Assert.Equal("origin", await _local.GitLineAsync("config", "--get", "branch.feature/new.remote"));
        Assert.Equal("refs/heads/feature/new", await _local.GitLineAsync("config", "--get", "branch.feature/new.merge"));
        Assert.Equal("main", await _local.GitLineAsync("symbolic-ref", "--short", "HEAD"));
    }

    [Fact]
    public async Task RenameWithRemoteAsync_PublishesNothing_ACommitThatWasNotPushedIsStillNotPushed()
    {
        string pushed = await PublishAsync("old", checkedOut: true);
        string unpushed = await _local.CommitFileAsync("src/more.txt", "two\n", "Work nobody has yet");

        await RenameAsync("old", "new");

        GitBranch renamed = Assert.IsType<GitBranch>(await LocalAsync("new"));
        Assert.Equal(unpushed, renamed.TargetSha);
        Assert.Equal("origin/new", renamed.UpstreamShortName);
        Assert.Equal(1, renamed.Tracking.Ahead);
        Assert.Equal(0, renamed.Tracking.Behind);

        // The remote's new name is where its old one was: the rename carried no commit with it.
        Assert.Equal(pushed, await _origin.ResolveAsync("refs/heads/new"));
    }

    [Fact]
    public async Task RenameWithRemoteAsync_PublishesNoTag_EvenInARepositoryWhosePushesFollowTags()
    {
        string tip = await PublishAsync("old");

        // An annotated tag on a commit the remote has, never pushed, in a repository set to send such
        // tags along with every push: without --no-follow-tags, the rename would publish it.
        await _local.GitAsync("tag", "--annotate", "--message", "The first one", "v1", tip);
        await _local.GitAsync("config", "push.followTags", "true");

        await RenameAsync("old", "new");

        string[] there = ["main", "new"];
        Assert.Equal(there, await RemoteBranchesAsync());
        Assert.Empty(await _origin.GitLinesAsync("for-each-ref", "--format=%(refname)", "refs/tags/"));
        Assert.Equal("origin/new", Assert.IsType<GitBranch>(await LocalAsync("new")).UpstreamShortName);
    }

    [Fact]
    public async Task RenameWithRemoteAsync_DropsNothing_ABranchThatIsBehindIsStillBehind()
    {
        string here = await PublishAsync("old");

        TemporaryRepository other = await BuildSecondCloneAsync();
        await other.GitAsync("checkout", "old");
        string theirs = await other.CommitFileAsync("src/theirs.txt", "from elsewhere\n", "Work done elsewhere");
        await other.GitAsync("push", "origin", "old");

        // Fetched, not pulled: the branch is one behind, and knows it.
        await _local.GitAsync("fetch", "origin");

        await RenameAsync("old", "new");

        GitBranch renamed = Assert.IsType<GitBranch>(await LocalAsync("new"));
        Assert.Equal(here, renamed.TargetSha);
        Assert.Equal(0, renamed.Tracking.Ahead);
        Assert.Equal(1, renamed.Tracking.Behind);

        // The remote keeps the commit the local branch does not have.
        Assert.Equal(theirs, await _origin.ResolveAsync("refs/heads/new"));
    }

    [Fact]
    public async Task RenameWithRemoteAsync_RenamesTheBranchThatIsCheckedOut_AndHeadFollows()
    {
        await PublishAsync("old", checkedOut: true);

        await RenameAsync("old", "new");

        Assert.Equal("new", await _local.GitLineAsync("symbolic-ref", "--short", "HEAD"));

        GitBranch renamed = Assert.IsType<GitBranch>(await LocalAsync("new"));
        Assert.True(renamed.IsCurrent);
        Assert.Equal("origin/new", renamed.UpstreamShortName);

        string[] there = ["main", "new"];
        Assert.Equal(there, await RemoteBranchesAsync());
    }

    // ---------------------------------------------------------------- refused by the remote

    [Fact]
    public async Task RenameWithRemoteAsync_ARemoteThatMovedSinceTheLastFetch_Refuses_AndNothingIsRenamed()
    {
        await PublishAsync("old", checkedOut: true);

        TemporaryRepository other = await BuildSecondCloneAsync();
        await other.GitAsync("checkout", "old");
        string theirs = await other.CommitFileAsync("src/theirs.txt", "from elsewhere\n", "Work done elsewhere");
        await other.GitAsync("push", "origin", "old");

        SyncException refusal = await Assert.ThrowsAsync<SyncException>(() => RenameAsync("old", "new"));

        Assert.Equal(SyncFailureKind.StaleLease, refusal.Failure.Kind);
        Assert.StartsWith("\"origin/old\" has moved since it was last fetched", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("Nothing was renamed.", refusal.Message, StringComparison.Ordinal);

        // The remote keeps the commit nobody here has seen, under the name it had.
        string[] there = ["main", "old"];
        Assert.Equal(there, await RemoteBranchesAsync());
        Assert.Equal(theirs, await _origin.ResolveAsync("refs/heads/old"));

        await AssertStillCalledAsync("old", upstream: "origin/old");
        Assert.Equal("old", await _local.GitLineAsync("symbolic-ref", "--short", "HEAD"));
    }

    [Fact]
    public async Task RenameWithRemoteAsync_ARemoteThatHasTheNewName_NotFetchedYet_Refuses_AndNothingIsRenamed()
    {
        await PublishAsync("old");

        TemporaryRepository other = await BuildSecondCloneAsync();
        await other.GitAsync("checkout", "-b", "new");
        string theirs = await other.CommitFileAsync("src/theirs.txt", "from elsewhere\n", "Another branch of that name");
        await other.GitAsync("push", "origin", "new");

        SyncException refusal = await Assert.ThrowsAsync<SyncException>(() => RenameAsync("old", "new"));

        Assert.Equal(SyncFailureKind.StaleLease, refusal.Failure.Kind);
        Assert.StartsWith("\"origin\" already has a branch called \"new\"", refusal.Message, StringComparison.Ordinal);

        // Their branch is exactly as they pushed it.
        string[] there = ["main", "new", "old"];
        Assert.Equal(there, await RemoteBranchesAsync());
        Assert.Equal(theirs, await _origin.ResolveAsync("refs/heads/new"));

        await AssertStillCalledAsync("old", upstream: "origin/old");
        Assert.Null(await LocalAsync("new"));
    }

    [Fact]
    public async Task RenameWithRemoteAsync_ARemoteThatHasTheNewNameOnTheSameCommit_Refuses_AndItsTwoBranchesStayTwo()
    {
        string tip = await PublishAsync("old");

        // Somebody else's branch of the new name, on the very commit of the branch being renamed,
        // pushed since the last fetch. No lease refuses this one: git finds the name up to date
        // before it looks at a lease, and would go on to delete "old".
        await _origin.GitAsync("branch", "new", tip);

        SyncException refusal = await Assert.ThrowsAsync<SyncException>(() => RenameAsync("old", "new"));

        Assert.Equal(SyncFailureKind.StaleLease, refusal.Failure.Kind);
        Assert.Equal(
            "\"origin\" already has a branch called \"new\", which this repository has not fetched. "
            + "Nothing was renamed. Fetch, then choose another name.",
            refusal.Message);

        // Two branches there, as before: theirs was not made the renamed one.
        string[] there = ["main", "new", "old"];
        Assert.Equal(there, await RemoteBranchesAsync());
        Assert.Equal(tip, await _origin.ResolveAsync("refs/heads/old"));

        await AssertStillCalledAsync("old", upstream: "origin/old");
        Assert.Null(await LocalAsync("new"));
    }

    [Fact]
    public async Task RenameWithRemoteAsync_ANameThatOnlyEndsLikeOneTheRemoteHas_IsNotInTheWay()
    {
        await PublishAsync("old");

        // "feature/new" is another branch altogether, and so is "newer".
        TemporaryRepository other = await BuildSecondCloneAsync();
        await other.GitAsync("push", "origin", "origin/main:refs/heads/feature/new", "origin/main:refs/heads/newer");

        await RenameAsync("old", "new");

        string[] there = ["feature/new", "main", "new", "newer"];
        Assert.Equal(there, await RemoteBranchesAsync());
        Assert.Equal("origin/new", Assert.IsType<GitBranch>(await LocalAsync("new")).UpstreamShortName);
    }

    [Fact]
    public async Task RenameWithRemoteAsync_ARemoteKnownToHaveTheNewName_IsRefusedBeforeAnythingIsWritten()
    {
        await PublishAsync("old");
        await PublishAsync("taken");
        await _local.GitAsync("branch", "-D", "taken");

        GitOperationRefusedException refusal = await Assert.ThrowsAsync<GitOperationRefusedException>(
            () => RenameAsync("old", "taken"));

        Assert.Equal("\"origin\" already has a branch called \"taken\". Choose another name.", refusal.Message);

        string[] there = ["main", "old", "taken"];
        Assert.Equal(there, await RemoteBranchesAsync());
        await AssertStillCalledAsync("old", upstream: "origin/old");
    }

    [Fact]
    public async Task RenameWithRemoteAsync_TheBranchTheRemoteChecksOut_Refuses_AndTheLocalNameIsGivenBack()
    {
        // The bare remote's HEAD is main: no remote deletes the branch it checks out by default.
        SyncException refusal = await Assert.ThrowsAsync<SyncException>(() => RenameAsync("main", "trunk"));

        Assert.StartsWith(
            "\"main\" is the branch \"origin\" checks out by default",
            refusal.Message,
            StringComparison.Ordinal);
        Assert.Contains("Nothing was renamed.", refusal.Message, StringComparison.Ordinal);

        // Not half of it either: the remote did not keep a "trunk" beside its main.
        string[] there = ["main"];
        Assert.Equal(there, await RemoteBranchesAsync());

        await AssertStillCalledAsync("main", upstream: "origin/main");
        Assert.Null(await LocalAsync("trunk"));
        Assert.Equal("main", await _local.GitLineAsync("symbolic-ref", "--short", "HEAD"));
    }

    [Fact]
    public async Task RenameWithRemoteAsync_ARefusalOfTheRemotesOwn_IsSaidInItsWords_AndTheNameIsGivenBack()
    {
        // A remote that lets no branch be deleted, as a protected branch does on a host. The new name
        // alone would be accepted: the push is atomic, so the remote keeps neither half.
        await PublishAsync("old", checkedOut: true);
        await _origin.GitAsync("config", "receive.denyDeletes", "true");

        SyncException refusal = await Assert.ThrowsAsync<SyncException>(() => RenameAsync("old", "new"));

        Assert.Equal(SyncFailureKind.Unknown, refusal.Failure.Kind);
        Assert.Equal(
            "\"origin\" refused to rename \"old\": denying ref deletion for refs/heads/old. Nothing was renamed.",
            refusal.Message);

        string[] there = ["main", "old"];
        Assert.Equal(there, await RemoteBranchesAsync());

        await AssertStillCalledAsync("old", upstream: "origin/old");
        Assert.Null(await LocalAsync("new"));
        Assert.Equal("old", await _local.GitLineAsync("symbolic-ref", "--short", "HEAD"));
    }

    [Fact]
    public async Task RenameWithRemoteAsync_ARemoteThatCannotBeReached_SaysSo_AndNothingIsRenamed()
    {
        await PublishAsync("old");
        await _local.GitAsync("remote", "set-url", "origin", System.IO.Path.Combine(_workspace.RootPath, "nowhere"));

        SyncException failure = await Assert.ThrowsAsync<SyncException>(() => RenameAsync("old", "new"));

        Assert.Equal(SyncFailureKind.UnknownRemote, failure.Failure.Kind);
        Assert.EndsWith(" Nothing was renamed.", failure.Message, StringComparison.Ordinal);

        await AssertStillCalledAsync("old", upstream: "origin/old");
        Assert.Null(await LocalAsync("new"));
    }

    // ---------------------------------------------------------------- refused before git is run

    [Fact]
    public async Task RenameWithRemoteAsync_ABranchThatFollowsNothing_IsRefused()
    {
        await _local.GitAsync("branch", "topic");

        GitOperationRefusedException refusal = await Assert.ThrowsAsync<GitOperationRefusedException>(
            () => RenameAsync("topic", "renamed"));

        Assert.StartsWith("\"topic\" is not published under its own name on a remote", refusal.Message, StringComparison.Ordinal);
        Assert.NotNull(await LocalAsync("topic"));
        Assert.Null(await LocalAsync("renamed"));
    }

    [Fact]
    public async Task RenameWithRemoteAsync_ABranchWhoseUpstreamIsGone_IsRefused()
    {
        await PublishAsync("old");
        await _local.GitAsync("push", "origin", "--delete", "old");

        await Assert.ThrowsAsync<GitOperationRefusedException>(() => RenameAsync("old", "new"));

        Assert.NotNull(await LocalAsync("old"));
        Assert.Null(await LocalAsync("new"));

        string[] there = ["main"];
        Assert.Equal(there, await RemoteBranchesAsync());
    }

    [Fact]
    public async Task RenameWithRemoteAsync_ABranchThatFollowsAnotherName_IsRefused_AndThatRemoteBranchIsLeftAlone()
    {
        // "work" follows origin/main: renaming it must never rename main on the remote.
        await _local.GitAsync("branch", "--track", "work", "origin/main");
        string main = await _origin.ResolveAsync("refs/heads/main");

        await Assert.ThrowsAsync<GitOperationRefusedException>(() => RenameAsync("work", "renamed"));

        string[] there = ["main"];
        Assert.Equal(there, await RemoteBranchesAsync());
        Assert.Equal(main, await _origin.ResolveAsync("refs/heads/main"));

        await AssertStillCalledAsync("work", upstream: "origin/main");
        Assert.Null(await LocalAsync("renamed"));
    }

    [Fact]
    public async Task RenameWithRemoteAsync_ANameALocalBranchHas_IsRefused()
    {
        await PublishAsync("old");
        await _local.GitAsync("branch", "taken");

        GitOperationRefusedException refusal = await Assert.ThrowsAsync<GitOperationRefusedException>(
            () => RenameAsync("old", "taken"));

        Assert.Equal("A branch called \"taken\" already exists. Choose another name.", refusal.Message);

        string[] there = ["main", "old"];
        Assert.Equal(there, await RemoteBranchesAsync());
        await AssertStillCalledAsync("old", upstream: "origin/old");
    }

    [Theory]
    [InlineData("bad name")]
    [InlineData("-new")]
    public async Task RenameWithRemoteAsync_ANameGitDoesNotAllow_IsRefused(string name)
    {
        await PublishAsync("old");

        await Assert.ThrowsAsync<GitOperationRefusedException>(() => RenameAsync("old", name));

        string[] there = ["main", "old"];
        Assert.Equal(there, await RemoteBranchesAsync());
        await AssertStillCalledAsync("old", upstream: "origin/old");
    }

    /// <summary>
    /// Asserts that a branch has the name and the upstream it had before a refused rename.
    /// </summary>
    private async Task AssertStillCalledAsync(string name, string upstream)
    {
        GitBranch kept = Assert.IsType<GitBranch>(await LocalAsync(name));

        Assert.Equal(upstream, kept.UpstreamShortName);
        Assert.False(kept.Tracking.IsUpstreamGone);
    }
}
