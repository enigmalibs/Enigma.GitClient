using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Enigma.GitClient.Core.Git;
using Enigma.GitClient.Core.Hosting;
using Enigma.GitClient.Core.Refs;
using Enigma.GitClient.Core.Repositories;

namespace Enigma.GitClient.Core.Sync;

/// <summary>
/// What to push, and how.
/// </summary>
public sealed record PushRequest
{
    /// <summary>
    /// Gets the remote to push to.
    /// </summary>
    public string Remote { get; init; } = GitRemote.DefaultName;

    /// <summary>
    /// Gets the branch to push. <see langword="null"/> pushes the current one.
    /// </summary>
    public string? Branch { get; init; }

    /// <summary>
    /// Gets a value indicating whether the branch's upstream is set to what it was pushed to.
    /// </summary>
    public bool SetUpstream { get; init; }

    /// <summary>
    /// Gets a value indicating whether tags are pushed along with the branch.
    /// </summary>
    public bool PushTags { get; init; }

    /// <summary>
    /// Gets a value indicating whether the push may replace commits on the remote, provided they
    /// are the ones last fetched.
    /// </summary>
    /// <remarks>
    /// This is <c>--force-with-lease</c>, never a bare <c>--force</c>. The lease is what refuses to
    /// clobber work that arrived since the last fetch — the exact case a bare force destroys, and
    /// the only reason force is offered at all.
    /// </remarks>
    public bool ForceWithLease { get; init; }

    /// <summary>
    /// Gets the commit the forced push may replace on the remote — the full object name of the
    /// remote's branch as the user was shown it — or <see langword="null"/> for git's own lease.
    /// </summary>
    /// <remarks>
    /// git's own lease is the remote-tracking branch, which every fetch moves: a background fetch
    /// while the user is deciding would let the push replace commits nobody told them about. Pinned,
    /// the push replaces exactly the commit the question named, or nothing. It needs
    /// <see cref="Branch"/>, the branch's name on the remote, and has no effect without
    /// <see cref="ForceWithLease"/>.
    /// </remarks>
    public string? ExpectedRemoteTip { get; init; }

    /// <summary>
    /// Gets a value indicating whether this deletes the branch on the remote instead of publishing
    /// it.
    /// </summary>
    public bool Delete { get; init; }

    /// <summary>
    /// Builds the ordinary push of a branch: where it goes, and whether it records the branch's
    /// upstream.
    /// </summary>
    /// <param name="name">The branch to push, or <see langword="null"/> for a detached HEAD.</param>
    /// <param name="branch">
    /// That branch as the references were last read, or <see langword="null"/> when there is none.
    /// </param>
    /// <param name="setUpstream">
    /// Whether the upstream is recorded whatever the branch follows already.
    /// </param>
    /// <returns>The push, with its tags.</returns>
    /// <remarks>
    /// The push goes to the remote the branch follows, and <c>origin</c> when it follows none. An
    /// upstream the remote no longer has — the branch was renamed and its old name deleted there, or
    /// its remote branch was merged and removed — counts as none: the push records what it pushed
    /// to. Left alone, the branch would keep following a name that is gone, beside the one it was
    /// just pushed under. Every push of a branch is built here, so that they never disagree.
    /// </remarks>
    public static PushRequest ForBranch(string? name, GitBranch? branch, bool setUpstream = false)
    {
        string? upstream = branch is { Tracking.IsUpstreamGone: false, UpstreamShortName: { Length: > 0 } followed }
            ? followed
            : null;

        // The remote is the part before the first slash, which is how git abbreviates an upstream.
        int separator = upstream?.IndexOf('/') ?? -1;

        return new PushRequest
        {
            Remote = upstream is not null && separator > 0 ? upstream[..separator] : GitRemote.DefaultName,
            Branch = name,
            SetUpstream = setUpstream || upstream is null,
            PushTags = true,
        };
    }
}

/// <summary>
/// How a pull behaves when the branches have diverged.
/// </summary>
public enum PullStrategy
{
    /// <summary>Make a merge commit. Never a rebase — the client refuses that outright.</summary>
    Merge,

    /// <summary>Only move forward; refuse when a merge would be needed.</summary>
    FastForwardOnly,
}

/// <summary>
/// Talks to remotes: fetch, pull and push.
/// </summary>
public interface ISyncService
{
    /// <summary>
    /// Fetches from a remote, or from all of them.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="remote">The remote's name, or <see langword="null"/> for all of them.</param>
    /// <param name="prune">Whether to drop remote-tracking branches the remote no longer has.</param>
    /// <param name="fetchTags">Whether to fetch tags too.</param>
    /// <param name="progress">Receives git's own progress reports.</param>
    /// <param name="cancellationToken">Cancels the transfer.</param>
    /// <returns>A task that completes once the fetch is done.</returns>
    Task FetchAsync(
        RepositoryHandle repository,
        string? remote = null,
        bool prune = true,
        bool fetchTags = true,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Pulls into the current branch.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="remote">The remote's name, or <see langword="null"/> for the branch's upstream.</param>
    /// <param name="branch">The remote branch, or <see langword="null"/> for the upstream's.</param>
    /// <param name="strategy">What to do when the branches have diverged.</param>
    /// <param name="progress">Receives git's own progress reports.</param>
    /// <param name="cancellationToken">Cancels the transfer.</param>
    /// <returns>A task that completes once the pull is done.</returns>
    Task PullAsync(
        RepositoryHandle repository,
        string? remote = null,
        string? branch = null,
        PullStrategy strategy = PullStrategy.Merge,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Brings a local branch that is not checked out up to date with a remote branch, by
    /// fast-forwarding it and nothing else.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="remote">The remote's name.</param>
    /// <param name="remoteBranch">The branch's name on the remote — <c>main</c>, not <c>origin/main</c>.</param>
    /// <param name="localBranch">The local branch to move.</param>
    /// <param name="progress">Receives git's own progress reports.</param>
    /// <param name="cancellationToken">Cancels the transfer.</param>
    /// <returns>A task that completes once the branch has moved.</returns>
    /// <remarks>
    /// A pull merges into HEAD, so it can only ever update the branch that is checked out. This is
    /// the other branches' pull: <c>git fetch &lt;remote&gt; &lt;branch&gt;:&lt;local&gt;</c>, which
    /// git performs only when it is a fast-forward — a branch that has diverged is refused, never
    /// merged, and HEAD never moves. git also refuses it for the branch that is checked out, which is
    /// what <see cref="PullAsync"/> is for.
    /// </remarks>
    Task FastForwardBranchAsync(
        RepositoryHandle repository,
        string remote,
        string remoteBranch,
        string localBranch,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Pushes to a remote.
    /// </summary>
    /// <param name="repository">The repository to write from.</param>
    /// <param name="request">What to push, and how.</param>
    /// <param name="progress">Receives git's own progress reports.</param>
    /// <param name="cancellationToken">Cancels the transfer.</param>
    /// <returns>A task that completes once the remote has accepted the push.</returns>
    Task PushAsync(
        RepositoryHandle repository,
        PushRequest request,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Pushes one tag to a remote, and nothing else.
    /// </summary>
    /// <param name="repository">The repository to write from.</param>
    /// <param name="remote">The remote's name.</param>
    /// <param name="tag">The tag's short name — <c>1.0.0</c>, not <c>refs/tags/1.0.0</c>.</param>
    /// <param name="progress">Receives git's own progress reports.</param>
    /// <param name="cancellationToken">Cancels the transfer.</param>
    /// <returns>A task that completes once the remote has accepted the tag.</returns>
    /// <remarks>
    /// Lightweight or annotated alike — unlike <see cref="PushRequest.PushTags"/>, whose
    /// <c>--follow-tags</c> carries annotated tags only. It is never forced: a remote that already has a
    /// tag of that name on another commit refuses it, and keeps its own.
    /// </remarks>
    Task PushTagAsync(
        RepositoryHandle repository,
        string remote,
        string tag,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Default <see cref="ISyncService"/>.
/// </summary>
public sealed class SyncService : ISyncService
{
    private readonly IGitProcessRunner _runner;
    private readonly IGitCommandFactory _commandFactory;
    private readonly IGitCredentialResolver _credentials;

    /// <summary>
    /// Initialises a new instance.
    /// </summary>
    /// <param name="runner">Runs the commands and streams their progress.</param>
    /// <param name="commandFactory">Builds the commands.</param>
    /// <param name="credentials">Works out the integration each transfer signs in with.</param>
    public SyncService(IGitProcessRunner runner, IGitCommandFactory commandFactory, IGitCredentialResolver credentials)
    {
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(commandFactory);
        ArgumentNullException.ThrowIfNull(credentials);

        _runner = runner;
        _commandFactory = commandFactory;
        _credentials = credentials;
    }

    /// <summary>
    /// Builds the argument vector for a fetch.
    /// </summary>
    /// <param name="remote">The remote's name, or <see langword="null"/> for all of them.</param>
    /// <param name="prune">Whether to drop remote-tracking branches the remote no longer has.</param>
    /// <param name="fetchTags">Whether to fetch tags too.</param>
    /// <returns>The arguments.</returns>
    public static List<string> BuildFetchArguments(string? remote, bool prune, bool fetchTags)
    {
        List<string> arguments = ["fetch", "--progress"];

        if (prune)
        {
            arguments.Add("--prune");
        }

        arguments.Add(fetchTags ? "--tags" : "--no-tags");

        if (remote is { Length: > 0 })
        {
            arguments.Add(remote);
        }
        else
        {
            arguments.Add("--all");
        }

        return arguments;
    }

    /// <summary>
    /// Builds the argument vector for a pull.
    /// </summary>
    /// <param name="remote">The remote's name, or <see langword="null"/> for the upstream.</param>
    /// <param name="branch">The remote branch, or <see langword="null"/> for the upstream's.</param>
    /// <param name="strategy">What to do when the branches have diverged.</param>
    /// <returns>The arguments.</returns>
    /// <remarks>
    /// <c>--no-rebase</c> is always present. A repository configured with <c>pull.rebase=true</c>
    /// would otherwise rebase, which this client does not do — and the command factory refuses the
    /// verb outright, so the alternative is not a rebase but a failure the user cannot explain.
    /// </remarks>
    public static List<string> BuildPullArguments(string? remote, string? branch, PullStrategy strategy)
    {
        List<string> arguments = ["pull", "--progress", "--no-rebase"];

        if (strategy == PullStrategy.FastForwardOnly)
        {
            arguments.Add("--ff-only");
        }

        if (remote is { Length: > 0 })
        {
            arguments.Add(remote);

            if (branch is { Length: > 0 })
            {
                arguments.Add(branch);
            }
        }

        return arguments;
    }

    /// <summary>
    /// Builds the argument vector that fast-forwards a local branch from a remote one.
    /// </summary>
    /// <param name="remote">The remote's name.</param>
    /// <param name="remoteBranch">The branch's name on the remote.</param>
    /// <param name="localBranch">The local branch to move.</param>
    /// <returns>The arguments.</returns>
    /// <remarks>
    /// Both sides are written as full ref names, so neither can be read as an option, and the refspec
    /// never starts with <c>+</c> — which would make it a forced update, the one thing this must not be.
    /// </remarks>
    public static List<string> BuildFastForwardArguments(string remote, string remoteBranch, string localBranch)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(remote);
        ArgumentException.ThrowIfNullOrWhiteSpace(remoteBranch);
        ArgumentException.ThrowIfNullOrWhiteSpace(localBranch);

        if (remote.StartsWith('-'))
        {
            throw new ArgumentException("A remote's name cannot start with a dash.", nameof(remote));
        }

        return
        [
            "fetch",
            "--progress",
            "--no-tags",
            remote,
            $"refs/heads/{remoteBranch}:refs/heads/{localBranch}",
        ];
    }

    /// <summary>
    /// Builds the argument vector for a push.
    /// </summary>
    /// <param name="request">What to push, and how.</param>
    /// <returns>The arguments.</returns>
    /// <exception cref="ArgumentException">
    /// A pinned lease names no branch, or its commit is not a full object name.
    /// </exception>
    public static List<string> BuildPushArguments(PushRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        List<string> arguments = ["push", "--progress"];

        // Never a pin whose commit no remote of its submodule has — whatever push.recurseSubmodules
        // says. A delete records nothing.
        if (!request.Delete)
        {
            arguments.Add(RecurseSubmodulesCheck);
        }

        if (request.SetUpstream && !request.Delete)
        {
            arguments.Add("--set-upstream");
        }

        if (request.ForceWithLease && !request.Delete)
        {
            // Never a bare --force: the lease is the whole point.
            arguments.Add(request.ExpectedRemoteTip is { } tip
                ? BuildPinnedLease(request.Branch, tip)
                : "--force-with-lease");
        }

        if (request.PushTags && !request.Delete)
        {
            arguments.Add("--follow-tags");
        }

        if (request.Delete)
        {
            arguments.Add("--delete");
        }

        arguments.Add(request.Remote.Length > 0 ? request.Remote : GitRemote.DefaultName);

        if (request.Branch is { Length: > 0 })
        {
            arguments.Add(request.Branch);
        }

        return arguments;
    }

    /// <summary>
    /// Builds the lease that lets a push replace one commit on the remote's branch, and no other.
    /// </summary>
    /// <param name="branch">The branch's name on the remote.</param>
    /// <param name="tip">The full object name of the commit it may replace.</param>
    /// <returns><c>--force-with-lease=refs/heads/&lt;branch&gt;:&lt;tip&gt;</c>.</returns>
    private static string BuildPinnedLease(string? branch, string tip)
    {
        if (branch is not { Length: > 0 })
        {
            throw new ArgumentException("A lease pinned to a commit needs the branch it is about.", nameof(branch));
        }

        if (tip.Length is not (40 or 64) || tip.AsSpan().IndexOfAnyExcept("0123456789abcdefABCDEF") >= 0)
        {
            throw new ArgumentException("A lease is pinned to a full object name.", nameof(tip));
        }

        return $"--force-with-lease=refs/heads/{branch}:{tip}";
    }

    /// <summary>
    /// Builds the argument vector that pushes one tag.
    /// </summary>
    /// <param name="remote">The remote's name.</param>
    /// <param name="tag">The tag's short name.</param>
    /// <returns>The arguments.</returns>
    /// <remarks>
    /// The refspec names the tag in full on both sides, so it cannot be read as an option or as a
    /// branch of the same name, and it never starts with <c>+</c> — which would make it a forced update,
    /// moving a tag other people may already have fetched.
    /// </remarks>
    public static List<string> BuildPushTagArguments(string remote, string tag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(remote);
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);

        if (remote.StartsWith('-'))
        {
            throw new ArgumentException("A remote's name cannot start with a dash.", nameof(remote));
        }

        return ["push", "--progress", RecurseSubmodulesCheck, remote, $"refs/tags/{tag}:refs/tags/{tag}"];
    }

    /// <summary>
    /// The option that has git refuse a push recording submodule commits no remote of the submodule has.
    /// </summary>
    public const string RecurseSubmodulesCheck = "--recurse-submodules=check";

    /// <inheritdoc />
    public Task FetchAsync(
        RepositoryHandle repository,
        string? remote = null,
        bool prune = true,
        bool fetchTags = true,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
        => RunAsync(repository, BuildFetchArguments(remote, prune, fetchTags), progress, cancellationToken);

    /// <inheritdoc />
    public Task PullAsync(
        RepositoryHandle repository,
        string? remote = null,
        string? branch = null,
        PullStrategy strategy = PullStrategy.Merge,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
        => RunAsync(repository, BuildPullArguments(remote, branch, strategy), progress, cancellationToken);

    /// <inheritdoc />
    public Task FastForwardBranchAsync(
        RepositoryHandle repository,
        string remote,
        string remoteBranch,
        string localBranch,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
        => RunAsync(repository, BuildFastForwardArguments(remote, remoteBranch, localBranch), progress, cancellationToken);

    /// <inheritdoc />
    public Task PushAsync(
        RepositoryHandle repository,
        PushRequest request,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Delete && request.Branch is not { Length: > 0 })
        {
            throw new SyncException(new SyncFailure(
                SyncFailureKind.Unknown,
                "Name the branch to delete on the remote.",
                string.Empty));
        }

        return RunAsync(repository, BuildPushArguments(request), progress, cancellationToken);
    }

    /// <inheritdoc />
    public Task PushTagAsync(
        RepositoryHandle repository,
        string remote,
        string tag,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
        => RunAsync(repository, BuildPushTagArguments(remote, tag), progress, cancellationToken);

    private async Task RunAsync(
        RepositoryHandle repository,
        IReadOnlyList<string> arguments,
        IProgress<SyncProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);

        GitCredentials credentials = await _credentials.ForRepositoryAsync(repository, cancellationToken)
            .ConfigureAwait(false);

        GitCommand command = _commandFactory.Create(repository.WorkTreePath, arguments).WithCredentials(credentials);

        ParsedChunks? chunks = progress is null ? null : new ParsedChunks(progress);

        GitResult result = await _runner
            .RunStreamingAsync(command, chunks, throwOnError: false, cancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            throw new SyncException(SyncErrorMapper.Map(
                result.StandardError,
                result.StandardOutput,
                usedHostToken: !credentials.IsEmpty));
        }
    }

    /// <summary>
    /// Turns the chunks git writes into progress reports for the caller.
    /// </summary>
    /// <remarks>
    /// <para>
    /// git rewrites its progress line with carriage returns, so each chunk is one state of that line
    /// rather than a new message.
    /// </para>
    /// <para>
    /// Deliberately a plain <see cref="IProgress{T}"/> and not a <see cref="Progress{T}"/>. A
    /// <c>Progress&lt;T&gt;</c> does not run its callback where <c>Report</c> was called: it posts to
    /// the synchronisation context captured when it was <em>constructed</em>, and queues to the thread
    /// pool when there is none. The reader reports from a thread-pool thread, so wrapping it here sent
    /// every chunk through a queue — reports could arrive after the transfer had finished, and two of
    /// them could arrive the wrong way round, which for a progress line means an overlay going
    /// backwards. Marshalling belongs to the caller, which has its own <c>Progress&lt;T&gt;</c> built
    /// where its updates must land; this only has to translate a chunk and pass it on.
    /// </para>
    /// </remarks>
    private sealed class ParsedChunks : IProgress<string>
    {
        private readonly IProgress<SyncProgress> _target;

        public ParsedChunks(IProgress<SyncProgress> target) => _target = target;

        public void Report(string value)
        {
            if (SyncProgressParser.Parse(value) is { } parsed)
            {
                _target.Report(parsed);
            }
        }
    }
}

/// <summary>
/// Manages the remotes a repository knows about.
/// </summary>
public interface IRemoteService
{
    /// <summary>
    /// Lists the remotes.
    /// </summary>
    /// <param name="repository">The repository to read.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The remotes, in the order git listed them.</returns>
    Task<IReadOnlyList<GitRemote>> ListAsync(
        RepositoryHandle repository,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a remote.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="name">The remote's name.</param>
    /// <param name="url">Its URL.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the remote exists.</returns>
    Task AddAsync(
        RepositoryHandle repository,
        string name,
        string url,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renames a remote, moving its tracking branches with it.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="oldName">The remote's current name.</param>
    /// <param name="newName">The name it should have.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the remote is renamed.</returns>
    Task RenameAsync(
        RepositoryHandle repository,
        string oldName,
        string newName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a remote and its tracking branches.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="name">The remote's name.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the remote is gone.</returns>
    Task RemoveAsync(RepositoryHandle repository, string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes a remote's URLs.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="name">The remote's name.</param>
    /// <param name="fetchUrl">The URL to fetch from.</param>
    /// <param name="pushUrl">
    /// The URL to push to, when it differs. <see langword="null"/> makes pushes use the fetch URL.
    /// </param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the URLs are set.</returns>
    Task SetUrlAsync(
        RepositoryHandle repository,
        string name,
        string fetchUrl,
        string? pushUrl = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Default <see cref="IRemoteService"/>.
/// </summary>
public sealed class RemoteService : IRemoteService
{
    private readonly IGitProcessRunner _runner;
    private readonly IGitCommandFactory _commandFactory;
    private readonly IRemoteReader _reader;

    /// <summary>
    /// Initialises a new instance.
    /// </summary>
    /// <param name="runner">Runs the commands.</param>
    /// <param name="commandFactory">Builds the commands.</param>
    /// <param name="reader">Reads the remotes back.</param>
    public RemoteService(IGitProcessRunner runner, IGitCommandFactory commandFactory, IRemoteReader reader)
    {
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(commandFactory);
        ArgumentNullException.ThrowIfNull(reader);

        _runner = runner;
        _commandFactory = commandFactory;
        _reader = reader;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<GitRemote>> ListAsync(
        RepositoryHandle repository,
        CancellationToken cancellationToken = default)
        => _reader.GetRemotesAsync(repository, cancellationToken);

    /// <inheritdoc />
    public async Task AddAsync(
        RepositoryHandle repository,
        string name,
        string url,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);

        Require(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        RemoteUrlValidation validation = RemoteUrlValidator.Validate(url);

        if (!validation.IsValid)
        {
            throw new GitOperationRefusedException(validation.Message);
        }

        await RunAsync(repository, ["remote", "add", name, url], cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RenameAsync(
        RepositoryHandle repository,
        string oldName,
        string newName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(oldName);

        Require(newName);

        if (string.Equals(oldName, newName, StringComparison.Ordinal))
        {
            return;
        }

        await RunAsync(repository, ["remote", "rename", oldName, newName], cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RemoveAsync(
        RepositoryHandle repository,
        string name,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await RunAsync(repository, ["remote", "remove", name], cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SetUrlAsync(
        RepositoryHandle repository,
        string name,
        string fetchUrl,
        string? pushUrl = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(fetchUrl);

        RemoteUrlValidation validation = RemoteUrlValidator.Validate(fetchUrl);

        if (!validation.IsValid)
        {
            throw new GitOperationRefusedException(validation.Message);
        }

        await RunAsync(repository, ["remote", "set-url", name, fetchUrl], cancellationToken).ConfigureAwait(false);

        if (pushUrl is { Length: > 0 })
        {
            await RunAsync(repository, ["remote", "set-url", "--push", name, pushUrl], cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            // Clearing a push URL means making pushes use the fetch one, which is what setting it to
            // the fetch URL does. There is no "unset" that leaves the remote usable.
            await RunAsync(repository, ["remote", "set-url", "--push", name, fetchUrl], cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Checks a remote's name against the rules git applies to it.
    /// </summary>
    /// <param name="name">The proposed name.</param>
    private static void Require(string? name)
    {
        RefNameValidation validation = RefNameValidator.Validate(name, "remote");

        if (!validation.IsValid)
        {
            throw new GitOperationRefusedException(validation.Message);
        }
    }

    private async Task RunAsync(
        RepositoryHandle repository,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        GitCommand command = _commandFactory.Create(repository.WorkTreePath, arguments);

        await _runner.RunAsync(command, throwOnError: true, cancellationToken).ConfigureAwait(false);
    }
}
