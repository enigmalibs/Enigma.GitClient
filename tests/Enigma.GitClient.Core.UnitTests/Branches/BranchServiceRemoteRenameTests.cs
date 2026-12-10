using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Enigma.GitClient.Core.Branches;
using Enigma.GitClient.Core.Git;
using Enigma.GitClient.Core.History;
using Enigma.GitClient.Core.Hosting;
using Enigma.GitClient.Core.Refs;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Core.Sync;
using Xunit;

namespace Enigma.GitClient.Core.UnitTests.Branches;

/// <summary>
/// The order in which a rename on both sides runs git — the remote asked for the new name first —
/// and what it does when the push does not go through: the cases real git does not produce on
/// demand, a push cancelled half way, a name that cannot be given back. Against a runner that
/// answers from a script (FEATURE-4609).
/// </summary>
public sealed class BranchServiceRemoteRenameTests
{
    private const string Tip = "2222222222222222222222222222222222222222";

    private static readonly GitResult Done = new(0, string.Empty, string.Empty, TimeSpan.Zero);

    private static readonly string[] Push =
    [
        "push",
        "--porcelain",
        "--atomic",
        "--no-follow-tags",
        "--recurse-submodules=check",
        "--force-with-lease=refs/heads/new:",
        $"--force-with-lease=refs/heads/old:{Tip}",
        "origin",
        $"{Tip}:refs/heads/new",
        ":refs/heads/old",
    ];

    /// <summary>
    /// What the remote is asked before anything is renamed: whether it has the new name.
    /// </summary>
    private const string Asked = "ls-remote -- origin refs/heads/new";

    private static RepositoryHandle Handle()
        => new(AppContext.BaseDirectory, System.IO.Path.Combine(AppContext.BaseDirectory, ".git"));

    private static GitBranch Branch(string fullName, string? upstream = null)
        => new(fullName, Tip, false, upstream, BranchTracking.None, GitSignature.Empty, DateTimeOffset.UnixEpoch, "A subject");

    /// <summary>
    /// <c>old</c>, published as <c>origin/old</c>, beside <c>main</c> and <c>origin/main</c>.
    /// </summary>
    private static RefCollection Published()
        => new(
            [Branch("refs/heads/main", "origin/main"), Branch("refs/heads/old", "origin/old")],
            [Branch("refs/remotes/origin/main"), Branch("refs/remotes/origin/old")],
            [],
            []);

    private static BranchService Service(ScriptedRunner runner, RefCollection refs)
        => new(runner, new StubCommandFactory(), new FixedRefReader(refs), new NoCredentials());

    [Fact]
    public async Task Accepted_TheBranchIsRenamedHere_ThenThere_ThenFollowsItsNewName()
    {
        ScriptedRunner runner = new(_ => Done);

        await Service(runner, Published()).RenameWithRemoteAsync(Handle(), "old", "new", TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                Asked,
                "branch -m old new",
                string.Join(' ', Push),
                "config --local --replace-all branch.new.merge refs/heads/new",
            ],
            runner.Lines);

        // The rename has happened by then: recording it is not something a cancellation may skip.
        Assert.False(runner.Runs[^1].CanBeCancelled);
    }

    [Fact]
    public async Task Refused_TheNameIsGivenBack_AndTheReasonIsTheRemotes()
    {
        ScriptedRunner runner = new(command => command.Verb == "push"
            ? new GitResult(
                1,
                $"!\t{Tip}:refs/heads/new\t[rejected] (stale info)\n!\t(delete):refs/heads/old\t[rejected] (atomic push failed)\n",
                "error: failed to push some refs to 'origin'\n",
                TimeSpan.Zero)
            : Done);

        SyncException refusal = await Assert.ThrowsAsync<SyncException>(
            () => Service(runner, Published()).RenameWithRemoteAsync(Handle(), "old", "new", TestContext.Current.CancellationToken));

        Assert.Equal(SyncFailureKind.StaleLease, refusal.Failure.Kind);
        Assert.Contains("Nothing was renamed.", refusal.Message, StringComparison.Ordinal);

        // No setting is written for a rename that did not happen.
        Assert.Equal([Asked, "branch -m old new", string.Join(' ', Push), "branch -m new old"], runner.Lines);
        Assert.False(runner.Runs[^1].CanBeCancelled);
    }

    [Fact]
    public async Task Refused_AndTheNameCannotBeGivenBack_TheSentenceSaysWhichNameTheBranchHas()
    {
        ScriptedRunner runner = new(command => command.Arguments switch
        {
            ["push", ..] => new GitResult(1, string.Empty, "fatal: Could not read from remote repository.\n", TimeSpan.Zero),
            ["branch", "-m", "new", "old"] => new GitResult(128, string.Empty, "fatal: a branch named 'old' already exists\n", TimeSpan.Zero),
            _ => Done,
        });

        SyncException refusal = await Assert.ThrowsAsync<SyncException>(
            () => Service(runner, Published()).RenameWithRemoteAsync(Handle(), "old", "new", TestContext.Current.CancellationToken));

        Assert.Equal(SyncFailureKind.UnknownRemote, refusal.Failure.Kind);
        Assert.DoesNotContain("Nothing was renamed", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("the branch is called \"new\" here now", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CancelledDuringThePush_TheNameIsGivenBack_WhateverTheToken()
    {
        using CancellationTokenSource cancellation = new();

        ScriptedRunner runner = new(command =>
        {
            if (command.Verb == "push")
            {
                cancellation.Cancel();
                cancellation.Token.ThrowIfCancellationRequested();
            }

            return Done;
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Service(runner, Published()).RenameWithRemoteAsync(Handle(), "old", "new", cancellation.Token));

        Assert.Equal([Asked, "branch -m old new", string.Join(' ', Push), "branch -m new old"], runner.Lines);

        // The token is cancelled by then: giving the name back must not listen to it.
        Assert.False(runner.Runs[^1].CanBeCancelled);
    }

    [Fact]
    public async Task ALocalRenameGitRefuses_PushesNothing()
    {
        ScriptedRunner runner = new(command => command.Verb == "branch"
            ? new GitResult(128, string.Empty, "fatal: cannot lock ref 'refs/heads/new'\n", TimeSpan.Zero)
            : Done);

        await Assert.ThrowsAsync<GitCommandException>(
            () => Service(runner, Published()).RenameWithRemoteAsync(Handle(), "old", "new", TestContext.Current.CancellationToken));

        // The remote was asked, which changes nothing there; it is never pushed to.
        Assert.Equal([Asked, "branch -m old new"], runner.Lines);
    }

    [Theory]
    [InlineData("1111111111111111111111111111111111111111\trefs/heads/new\n")]
    [InlineData("1111111111111111111111111111111111111111\trefs/heads/new\r\n")]
    [InlineData("3333333333333333333333333333333333333333\trefs/pull/refs/heads/new\n2222222222222222222222222222222222222222\trefs/heads/new\n")]
    public async Task ANameTheRemoteHas_WhateverItPointsAt_IsRefusedBeforeAnythingIsRenamed(string answer)
    {
        ScriptedRunner runner = new(command => command.Verb == "ls-remote"
            ? new GitResult(0, answer, string.Empty, TimeSpan.Zero)
            : Done);

        SyncException refusal = await Assert.ThrowsAsync<SyncException>(
            () => Service(runner, Published()).RenameWithRemoteAsync(Handle(), "old", "new", TestContext.Current.CancellationToken));

        // The words the lease of the push has for it, and as recoverable: fetching shows the branch.
        Assert.Equal(SyncFailureKind.StaleLease, refusal.Failure.Kind);
        Assert.Equal(
            "\"origin\" already has a branch called \"new\", which this repository has not fetched. "
            + "Nothing was renamed. Fetch, then choose another name.",
            refusal.Message);

        // Whatever it points at: in the last case the very commit of the branch being renamed, where
        // a push would find that name up to date, delete the old one, and make one branch of the
        // remote's two. Nothing is renamed here, so there is no name to give back.
        Assert.Equal([Asked], runner.Lines);
        Assert.True(runner.Runs[0].CanBeCancelled);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    [InlineData("1111111111111111111111111111111111111111\trefs/pull/refs/heads/new\n")]
    [InlineData("warning: something git had to say\n")]
    public async Task ANameTheRemoteDoesNotHave_IsRenamed(string answer)
    {
        // The pattern is matched against the end of a reference: only the branch itself counts.
        ScriptedRunner runner = new(command => command.Verb == "ls-remote"
            ? new GitResult(0, answer, string.Empty, TimeSpan.Zero)
            : Done);

        await Service(runner, Published()).RenameWithRemoteAsync(Handle(), "old", "new", TestContext.Current.CancellationToken);

        Assert.Equal(4, runner.Runs.Count);
        Assert.Equal(string.Join(' ', Push), runner.Lines.ElementAt(2));
    }

    [Fact]
    public async Task ARemoteThatCannotBeAsked_RenamesNothing()
    {
        ScriptedRunner runner = new(command => command.Verb == "ls-remote"
            ? new GitResult(128, string.Empty, "fatal: Could not read from remote repository.\n", TimeSpan.Zero)
            : Done);

        SyncException refusal = await Assert.ThrowsAsync<SyncException>(
            () => Service(runner, Published()).RenameWithRemoteAsync(Handle(), "old", "new", TestContext.Current.CancellationToken));

        // What a push that did not get through says, of a rename that had not begun.
        Assert.Equal(SyncFailureKind.UnknownRemote, refusal.Failure.Kind);
        Assert.EndsWith("Nothing was renamed.", refusal.Message, StringComparison.Ordinal);
        Assert.Equal([Asked], runner.Lines);
    }

    [Fact]
    public async Task CancelledWhileTheRemoteIsAsked_RenamesNothing()
    {
        using CancellationTokenSource cancellation = new();

        ScriptedRunner runner = new(command =>
        {
            if (command.Verb == "ls-remote")
            {
                cancellation.Cancel();
                cancellation.Token.ThrowIfCancellationRequested();
            }

            return Done;
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Service(runner, Published()).RenameWithRemoteAsync(Handle(), "old", "new", cancellation.Token));

        // There is no name to give back: nothing had one yet.
        Assert.Equal([Asked], runner.Lines);
    }

    [Theory]
    [InlineData("old", "main", "A branch called \"main\" already exists. Choose another name.")]
    [InlineData("main", "old", "A branch called \"old\" already exists. Choose another name.")]
    [InlineData("topic", "new", "\"topic\" is not published under its own name on a remote, so there is no remote branch to rename with it. Rename it here only.")]
    [InlineData("old", "has space", null)]
    [InlineData("old", "-new", null)]
    public async Task WhatIsRefused_IsRefusedBeforeGitIsRun(string oldName, string newName, string? message)
    {
        ScriptedRunner runner = new(_ => Done);

        GitOperationRefusedException refusal = await Assert.ThrowsAsync<GitOperationRefusedException>(
            () => Service(runner, Published()).RenameWithRemoteAsync(Handle(), oldName, newName, TestContext.Current.CancellationToken));

        Assert.Empty(runner.Runs);

        if (message is not null)
        {
            Assert.Equal(message, refusal.Message);
        }
    }

    [Fact]
    public async Task ANameTheRemoteIsKnownToHave_IsRefusedBeforeGitIsRun()
    {
        RefCollection refs = new(
            [Branch("refs/heads/old", "origin/old")],
            [Branch("refs/remotes/origin/old"), Branch("refs/remotes/origin/new")],
            [],
            []);

        ScriptedRunner runner = new(_ => Done);

        GitOperationRefusedException refusal = await Assert.ThrowsAsync<GitOperationRefusedException>(
            () => Service(runner, refs).RenameWithRemoteAsync(Handle(), "old", "new", TestContext.Current.CancellationToken));

        Assert.Equal("\"origin\" already has a branch called \"new\". Choose another name.", refusal.Message);
        Assert.Empty(runner.Runs);
    }

    [Fact]
    public async Task TheSameName_DoesNothing()
    {
        ScriptedRunner runner = new(_ => Done);

        await Service(runner, Published()).RenameWithRemoteAsync(Handle(), "old", "old", TestContext.Current.CancellationToken);

        Assert.Empty(runner.Runs);
    }

    /// <summary>
    /// Answers every command from a script, and keeps what was run and whether it could be cancelled.
    /// </summary>
    private sealed class ScriptedRunner : IGitProcessRunner
    {
        private readonly Func<GitCommand, GitResult> _answer;

        public ScriptedRunner(Func<GitCommand, GitResult> answer) => _answer = answer;

        public List<(GitCommand Command, bool CanBeCancelled)> Runs { get; } = [];

        public IEnumerable<string> Lines => Runs.Select(run => string.Join(' ', run.Command.Arguments));

        public Task<GitResult> RunAsync(GitCommand command, bool throwOnError = true, CancellationToken cancellationToken = default)
        {
            Runs.Add((command, cancellationToken.CanBeCanceled));

            GitResult result = _answer(command);

            return throwOnError && !result.IsSuccess
                ? throw new GitCommandException(command, result.ExitCode, result.StandardError, result.StandardOutput)
                : Task.FromResult(result);
        }

        public Task<GitResult> RunStreamingAsync(
            GitCommand command,
            IProgress<string>? standardErrorChunks,
            bool throwOnError = true,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<GitRawResult> RunRawAsync(GitCommand command, bool throwOnError = true, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<string>> RunLinesAsync(GitCommand command, char separator = '\n', CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    /// <summary>
    /// Builds a command without the global options, which these tests do not look at.
    /// </summary>
    private sealed class StubCommandFactory : IGitCommandFactory
    {
        public GitCommand Create(string workingDirectory, params string[] arguments)
            => new(workingDirectory, arguments);

        public GitCommand Create(string workingDirectory, IEnumerable<string> arguments)
            => new(workingDirectory, [.. arguments]);

        public GitCommand CreateWithInput(string workingDirectory, string standardInput, IEnumerable<string> arguments)
            => new(workingDirectory, [.. arguments], standardInput: standardInput);
    }

    /// <summary>
    /// Reads the same references whatever the repository.
    /// </summary>
    private sealed class FixedRefReader : IRefReader
    {
        private readonly RefCollection _refs;

        public FixedRefReader(RefCollection refs) => _refs = refs;

        public Task<RefCollection> GetRefsAsync(RepositoryHandle repository, CancellationToken cancellationToken = default)
            => Task.FromResult(_refs);

        public Task<HeadState> GetHeadStateAsync(RepositoryHandle repository, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<RepositoryRefState> GetStateAsync(RepositoryHandle repository, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    /// <summary>
    /// Signs nothing in, as a repository without profiles does.
    /// </summary>
    private sealed class NoCredentials : IGitCredentialResolver
    {
        public event EventHandler<TokenUnreadableEventArgs>? TokenUnreadable
        {
            add { }
            remove { }
        }

        public Task<GitCredentials> ForRepositoryAsync(RepositoryHandle repository, CancellationToken cancellationToken = default)
            => Task.FromResult(GitCredentials.None);

        public Task<GitCredentials> ForCloneAsync(string url, HostAccount? account, CancellationToken cancellationToken = default)
            => Task.FromResult(GitCredentials.None);
    }
}
