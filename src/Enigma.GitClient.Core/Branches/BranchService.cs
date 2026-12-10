using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Enigma.GitClient.Core.Git;
using Enigma.GitClient.Core.Hosting;
using Enigma.GitClient.Core.Refs;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Core.Sync;

namespace Enigma.GitClient.Core.Branches;

/// <summary>
/// Creates, renames, deletes and checks out branches.
/// </summary>
/// <remarks>
/// Every method that could lose work refuses first and asks for an explicit <c>force</c> second.
/// Losing commits silently is the one thing a git client must never do, and "the user clicked the
/// button" is not consent when the button did not say what it would destroy.
/// </remarks>
public interface IBranchService
{
    /// <summary>
    /// Creates a branch.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="name">The new branch's name, without <c>refs/heads/</c>.</param>
    /// <param name="startPoint">
    /// What the branch points at — a sha, a branch, a tag. <see langword="null"/> means HEAD.
    /// </param>
    /// <param name="checkout">Whether to check the new branch out.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the branch exists.</returns>
    Task CreateAsync(
        RepositoryHandle repository,
        string name,
        string? startPoint = null,
        bool checkout = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renames a branch.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="oldName">The branch's current name.</param>
    /// <param name="newName">The name it should have.</param>
    /// <param name="force">Whether to overwrite an existing branch of the new name.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the branch is renamed.</returns>
    Task RenameAsync(
        RepositoryHandle repository,
        string oldName,
        string newName,
        bool force = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renames a branch here and on the remote it is published on, on both sides or on neither.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="oldName">The branch's current name, here and on its remote.</param>
    /// <param name="newName">The name it should have on both.</param>
    /// <param name="cancellationToken">Cancels the round trip to the remote.</param>
    /// <returns>
    /// A task that completes once both sides have the new name and the branch follows it there.
    /// </returns>
    /// <exception cref="GitOperationRefusedException">
    /// The new name is not one git allows, a branch already has it — here, or on the remote as it was
    /// last fetched — or the branch is not published under its own name
    /// (<see cref="RemoteCounterpart"/>). Nothing was written.
    /// </exception>
    /// <exception cref="SyncException">
    /// The remote already has the new name, refused the rename, or could not be reached. The branch
    /// has its old name.
    /// </exception>
    /// <remarks>
    /// The remote is asked first whether it has a branch of the new name; one it has is in the way
    /// whatever it points at. Then one atomic push: the new name is created on the commit the
    /// remote's branch was last seen on, and the old name is deleted — each under a lease, so a
    /// remote that has moved since refuses and nothing is overwritten. No commit is published and
    /// none is dropped: the branch is as far ahead or behind afterwards as it was before. Nothing is
    /// forced. It changes the remote for everyone who uses it, which is the caller's to say before
    /// calling.
    /// </remarks>
    Task RenameWithRemoteAsync(
        RepositoryHandle repository,
        string oldName,
        string newName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a local branch.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="name">The branch to delete.</param>
    /// <param name="force">Whether to delete it even if it holds unmerged commits.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the branch is gone.</returns>
    Task DeleteAsync(
        RepositoryHandle repository,
        string name,
        bool force = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a branch on a remote.
    /// </summary>
    /// <param name="repository">The repository to write from.</param>
    /// <param name="remote">The remote's name.</param>
    /// <param name="name">The branch's name on the remote, without <c>refs/heads/</c>.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the remote has accepted the deletion.</returns>
    Task DeleteRemoteAsync(
        RepositoryHandle repository,
        string remote,
        string name,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Points a branch at an upstream, or clears the one it has.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="name">The branch to change.</param>
    /// <param name="upstream">
    /// The upstream, as <c>remote/branch</c>. <see langword="null"/> clears it.
    /// </param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the upstream is set.</returns>
    Task SetUpstreamAsync(
        RepositoryHandle repository,
        string name,
        string? upstream,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks a local branch out.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="name">The branch to check out.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once HEAD points at the branch.</returns>
    Task CheckoutAsync(RepositoryHandle repository, string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks a remote branch out by creating a local branch that tracks it.
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="remoteBranch">The remote branch, as <c>remote/branch</c>.</param>
    /// <param name="localName">
    /// The local branch's name. <see langword="null"/> uses the remote branch's own name.
    /// </param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>The local branch's name.</returns>
    Task<string> CheckoutRemoteAsync(
        RepositoryHandle repository,
        string remoteBranch,
        string? localName = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves a local branch to a remote branch's commit and checks it out, tracking that remote branch
    /// — "reset local to here".
    /// </summary>
    /// <param name="repository">The repository to write to.</param>
    /// <param name="name">The local branch, which may be the one checked out.</param>
    /// <param name="remoteBranch">The remote branch, as <c>remote/branch</c>, it moves to.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once HEAD is on the branch, at the remote branch's commit.</returns>
    /// <remarks>
    /// <c>git checkout --track -B</c>: one step that moves and checks out together. Uncommitted changes
    /// come along as for any checkout, and git refuses — moving nothing — when one would be
    /// overwritten. Nothing uncommitted is ever thrown away. The commits only the branch had are left
    /// behind, and stay in its reflog.
    /// </remarks>
    Task ResetAndCheckoutAsync(
        RepositoryHandle repository,
        string name,
        string remoteBranch,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Answers whether every commit on one branch is already on another.
    /// </summary>
    /// <param name="repository">The repository to read.</param>
    /// <param name="branch">The branch that might be merged.</param>
    /// <param name="into">The branch it might be merged into. <see langword="null"/> means HEAD.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns><see langword="true"/> when nothing would be lost by deleting the branch.</returns>
    Task<bool> IsMergedAsync(
        RepositoryHandle repository,
        string branch,
        string? into = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the commits a branch holds that another does not, newest first.
    /// </summary>
    /// <param name="repository">The repository to read.</param>
    /// <param name="branch">The branch that might hold unmerged work.</param>
    /// <param name="into">The branch to compare against. <see langword="null"/> means HEAD.</param>
    /// <param name="limit">The most subjects to return.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The subjects of the commits that would be lost, newest first.</returns>
    Task<IReadOnlyList<string>> GetUnmergedCommitsAsync(
        RepositoryHandle repository,
        string branch,
        string? into = null,
        int limit = 10,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the commits a branch holds that another does not — all of them, where
    /// <see cref="GetUnmergedCommitsAsync"/> names only the first few.
    /// </summary>
    /// <param name="repository">The repository to read.</param>
    /// <param name="branch">The branch that might hold unmerged work.</param>
    /// <param name="into">The branch to compare against. <see langword="null"/> means HEAD.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>How many commits would be lost; 0 when git could not say.</returns>
    Task<int> CountUnmergedCommitsAsync(
        RepositoryHandle repository,
        string branch,
        string? into = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Answers whether a local branch already exists.
    /// </summary>
    /// <param name="repository">The repository to read.</param>
    /// <param name="name">The branch's name.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns><see langword="true"/> when the branch exists.</returns>
    Task<bool> ExistsAsync(RepositoryHandle repository, string name, CancellationToken cancellationToken = default);
}

/// <summary>
/// Default <see cref="IBranchService"/>, driving the real git executable.
/// </summary>
public sealed class BranchService : IBranchService
{
    private readonly IGitProcessRunner _runner;
    private readonly IGitCommandFactory _commandFactory;
    private readonly IRefReader _refReader;
    private readonly IGitCredentialResolver _credentials;

    /// <summary>
    /// Initialises a new instance.
    /// </summary>
    /// <param name="runner">Runs the commands.</param>
    /// <param name="commandFactory">Builds the commands.</param>
    /// <param name="refReader">Reads the current head, for the guards.</param>
    /// <param name="credentials">Works out the integration a push to a remote signs in with.</param>
    public BranchService(
        IGitProcessRunner runner,
        IGitCommandFactory commandFactory,
        IRefReader refReader,
        IGitCredentialResolver credentials)
    {
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(commandFactory);
        ArgumentNullException.ThrowIfNull(refReader);
        ArgumentNullException.ThrowIfNull(credentials);

        _runner = runner;
        _commandFactory = commandFactory;
        _refReader = refReader;
        _credentials = credentials;
    }

    /// <inheritdoc />
    public async Task CreateAsync(
        RepositoryHandle repository,
        string name,
        string? startPoint = null,
        bool checkout = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);

        Require(RefNameValidator.ValidateBranch(name));

        if (await ExistsAsync(repository, name, cancellationToken).ConfigureAwait(false))
        {
            throw new GitOperationRefusedException($"A branch called \"{name}\" already exists.");
        }

        List<string> arguments = checkout ? ["checkout", "-b", name] : ["branch", name];

        if (startPoint is { Length: > 0 })
        {
            arguments.Add(startPoint);
        }

        await RunAsync(repository, arguments, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RenameAsync(
        RepositoryHandle repository,
        string oldName,
        string newName,
        bool force = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(oldName);

        Require(RefNameValidator.ValidateBranch(newName));

        if (string.Equals(oldName, newName, StringComparison.Ordinal))
        {
            return;
        }

        if (!force && await ExistsAsync(repository, newName, cancellationToken).ConfigureAwait(false))
        {
            throw new GitOperationRefusedException(
                $"A branch called \"{newName}\" already exists. Choose another name, or replace it deliberately.");
        }

        await RunAsync(repository, ["branch", force ? "-M" : "-m", oldName, newName], cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task RenameWithRemoteAsync(
        RepositoryHandle repository,
        string oldName,
        string newName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(oldName);

        Require(RefNameValidator.ValidateBranch(newName));

        if (string.Equals(oldName, newName, StringComparison.Ordinal))
        {
            return;
        }

        RefCollection refs = await _refReader.GetRefsAsync(repository, cancellationToken).ConfigureAwait(false);

        if (RemoteCounterpart.Of(refs, oldName) is not { } published)
        {
            throw new GitOperationRefusedException(
                $"\"{oldName}\" is not published under its own name on a remote, so there is no remote branch to "
                + "rename with it. Rename it here only.");
        }

        if (HasBranch(refs.LocalBranches, newName))
        {
            throw new GitOperationRefusedException($"A branch called \"{newName}\" already exists. Choose another name.");
        }

        if (HasBranch(refs.RemoteBranches, $"{published.Remote}/{newName}"))
        {
            throw new GitOperationRefusedException(
                $"\"{published.Remote}\" already has a branch called \"{newName}\". Choose another name.");
        }

        List<string> push = BuildRemoteRenameArguments(published.Remote, oldName, newName, published.TipSha);

        GitCredentials credentials = await _credentials.ForRepositoryAsync(repository, cancellationToken)
            .ConfigureAwait(false);

        await RequireNameFreeOnRemoteAsync(repository, published.Remote, oldName, newName, credentials, cancellationToken)
            .ConfigureAwait(false);

        // Here first: a name git cannot create here fails before the remote is touched, and giving a
        // name back is local and immediate. A remote renamed alone would have to be renamed again.
        await RunAsync(repository, ["branch", "-m", oldName, newName], cancellationToken).ConfigureAwait(false);

        GitResult result;

        try
        {
            GitCommand command = _commandFactory.Create(repository.WorkTreePath, push).WithCredentials(credentials);

            result = await _runner.RunAsync(command, throwOnError: false, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Cancelled, or git could not be run: the remote was not asked, or its answer never came.
            await GiveNameBackAsync(repository, oldName, newName).ConfigureAwait(false);
            throw;
        }

        if (!result.IsSuccess)
        {
            bool givenBack = await GiveNameBackAsync(repository, oldName, newName).ConfigureAwait(false);

            throw new SyncException(RemoteRenameRefusal.Read(
                published.Remote,
                oldName,
                newName,
                result.StandardOutput,
                result.StandardError,
                usedHostToken: !credentials.IsEmpty,
                nameGivenBack: givenBack));
        }

        // Both sides have the new name. git moved the branch's settings along with its name, so it
        // still follows the old one, which is gone: point it at the new one. A plain setting rather
        // than "branch --set-upstream-to", which wants a remote-tracking branch that a clone fetching
        // only some branches does not have. Not cancellable: the rename has happened.
        await RunAsync(
                repository,
                ["config", "--local", "--replace-all", $"branch.{newName}.merge", GitBranch.LocalPrefix + newName],
                CancellationToken.None)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Builds the one push that renames a branch on a remote.
    /// </summary>
    /// <param name="remote">The remote's name.</param>
    /// <param name="oldName">The name the branch has there.</param>
    /// <param name="newName">The name it is to have.</param>
    /// <param name="tip">
    /// The full object name of the commit the remote's branch was on when it was last fetched.
    /// </param>
    /// <returns>The arguments.</returns>
    /// <exception cref="ArgumentException">
    /// The remote's name starts with a dash, or the commit is not a full object name.
    /// </exception>
    /// <remarks>
    /// A remote has no rename: the new name is created and the old one deleted — in one
    /// <c>--atomic</c> push, so that a remote which refuses one of the two, the delete of its default
    /// branch for instance, keeps neither. The new name is created on <paramref name="tip"/>, the
    /// remote's own commit, not on the local branch: the rename publishes nothing. The two leases are
    /// conditions, not permissions — "only if the remote has no branch of the new name" and "only if
    /// the old one is still on that commit" — so nothing is overwritten, and this is never a bare
    /// <c>--force</c>. <c>--no-follow-tags</c> keeps that promise for tags too: with
    /// <c>push.followTags</c> set, git would send along every annotated tag of that commit's history
    /// the remote does not have. <c>--porcelain</c> makes the remote's answer readable
    /// (<see cref="RemoteRenameRefusal"/>).
    /// </remarks>
    public static List<string> BuildRemoteRenameArguments(string remote, string oldName, string newName, string tip)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(remote);
        ArgumentException.ThrowIfNullOrWhiteSpace(oldName);
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);
        ArgumentNullException.ThrowIfNull(tip);

        if (remote.StartsWith('-'))
        {
            throw new ArgumentException("A remote's name cannot start with a dash.", nameof(remote));
        }

        if (tip.Length is not (40 or 64) || tip.AsSpan().IndexOfAnyExcept("0123456789abcdefABCDEF") >= 0)
        {
            throw new ArgumentException("A branch is renamed on a commit named in full.", nameof(tip));
        }

        return
        [
            "push",
            "--porcelain",
            "--atomic",
            "--no-follow-tags",
            SyncService.RecurseSubmodulesCheck,
            $"--force-with-lease={GitBranch.LocalPrefix}{newName}:",
            $"--force-with-lease={GitBranch.LocalPrefix}{oldName}:{tip}",
            remote,
            $"{tip}:{GitBranch.LocalPrefix}{newName}",
            $":{GitBranch.LocalPrefix}{oldName}",
        ];
    }

    /// <inheritdoc />
    public async Task DeleteAsync(
        RepositoryHandle repository,
        string name,
        bool force = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        HeadState head = await _refReader.GetHeadStateAsync(repository, cancellationToken).ConfigureAwait(false);

        // Deleting the branch you are standing on leaves the repository on a detached HEAD with no
        // way back to the name. git refuses it too; refusing here says why.
        if (string.Equals(head.BranchName, name, StringComparison.Ordinal))
        {
            throw new GitOperationRefusedException(
                $"\"{name}\" is the branch you have checked out. Switch to another branch first.");
        }

        if (!force && !await IsMergedAsync(repository, name, into: null, cancellationToken).ConfigureAwait(false))
        {
            throw new GitOperationRefusedException(
                $"\"{name}\" holds commits that are not on the current branch. Deleting it would lose them.");
        }

        await RunAsync(repository, ["branch", force ? "-D" : "-d", name], cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task DeleteRemoteAsync(
        RepositoryHandle repository,
        string remote,
        string name,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(remote);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        GitCredentials credentials = await _credentials.ForRepositoryAsync(repository, cancellationToken)
            .ConfigureAwait(false);

        GitCommand command = _commandFactory
            .Create(repository.WorkTreePath, ["push", remote, "--delete", name])
            .WithCredentials(credentials);

        await _runner.RunAsync(command, throwOnError: true, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task SetUpstreamAsync(
        RepositoryHandle repository,
        string name,
        string? upstream,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        List<string> arguments = upstream is { Length: > 0 }
            ? ["branch", $"--set-upstream-to={upstream}", name]
            : ["branch", "--unset-upstream", name];

        await RunAsync(repository, arguments, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task CheckoutAsync(
        RepositoryHandle repository,
        string name,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        await RunAsync(repository, ["checkout", name], cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<string> CheckoutRemoteAsync(
        RepositoryHandle repository,
        string remoteBranch,
        string? localName = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(remoteBranch);

        string local = localName is { Length: > 0 } ? localName : LocalNameFor(remoteBranch);

        Require(RefNameValidator.ValidateBranch(local));

        if (await ExistsAsync(repository, local, cancellationToken).ConfigureAwait(false))
        {
            throw new GitOperationRefusedException(
                $"A branch called \"{local}\" already exists. Check it out, or give the new branch another name.");
        }

        await RunAsync(repository, ["checkout", "-b", local, "--track", remoteBranch], cancellationToken)
            .ConfigureAwait(false);

        return local;
    }

    /// <inheritdoc />
    public async Task ResetAndCheckoutAsync(
        RepositoryHandle repository,
        string name,
        string remoteBranch,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(remoteBranch);

        Require(RefNameValidator.ValidateBranch(name));

        // A start point that git would read as an option is refused rather than quoted: there is no
        // name a remote branch can have that starts with a dash.
        if (remoteBranch.StartsWith('-'))
        {
            throw new GitOperationRefusedException($"\"{remoteBranch}\" is not a branch to reset to.");
        }

        await RunAsync(repository, ["checkout", "--track", "-B", name, remoteBranch], cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> IsMergedAsync(
        RepositoryHandle repository,
        string branch,
        string? into = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);

        GitCommand command = _commandFactory.Create(
            repository.WorkTreePath,
            ["merge-base", "--is-ancestor", branch, into is { Length: > 0 } ? into : "HEAD"]);

        // Exit status is the answer here, not an error: 0 means "already contained", 1 means "not".
        GitResult result = await _runner.RunAsync(command, throwOnError: false, cancellationToken)
            .ConfigureAwait(false);

        return result.ExitCode == 0;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetUnmergedCommitsAsync(
        RepositoryHandle repository,
        string branch,
        string? into = null,
        int limit = 10,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        string target = into is { Length: > 0 } ? into : "HEAD";

        GitCommand command = _commandFactory.Create(
            repository.WorkTreePath,
            [
                "log",
                "--format=%s",
                $"--max-count={limit.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
                $"{target}..{branch}",
            ]);

        GitResult result = await _runner.RunAsync(command, throwOnError: false, cancellationToken)
            .ConfigureAwait(false);

        return result.IsSuccess ? result.SplitOutput() : [];
    }

    /// <inheritdoc />
    public async Task<int> CountUnmergedCommitsAsync(
        RepositoryHandle repository,
        string branch,
        string? into = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);

        string target = into is { Length: > 0 } ? into : "HEAD";

        GitCommand command = _commandFactory.Create(
            repository.WorkTreePath,
            ["rev-list", "--count", $"{target}..{branch}"]);

        GitResult result = await _runner.RunAsync(command, throwOnError: false, cancellationToken)
            .ConfigureAwait(false);

        return result.IsSuccess
            && int.TryParse(result.StandardOutput.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int count)
                ? count
                : 0;
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(
        RepositoryHandle repository,
        string name,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(repository);

        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        GitCommand command = _commandFactory.Create(
            repository.WorkTreePath,
            ["show-ref", "--verify", "--quiet", $"{GitBranch.LocalPrefix}{name}"]);

        GitResult result = await _runner.RunAsync(command, throwOnError: false, cancellationToken)
            .ConfigureAwait(false);

        return result.ExitCode == 0;
    }

    /// <summary>
    /// Strips the remote from a remote branch's name, so <c>origin/topic</c> becomes <c>topic</c>.
    /// </summary>
    /// <param name="remoteBranch">The remote branch, as <c>remote/branch</c>.</param>
    /// <returns>The local branch name it maps onto.</returns>
    public static string LocalNameFor(string remoteBranch)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(remoteBranch);

        int separator = remoteBranch.IndexOf('/', StringComparison.Ordinal);

        return separator < 0 || separator == remoteBranch.Length - 1
            ? remoteBranch
            : remoteBranch[(separator + 1)..];
    }

    private static void Require(RefNameValidation validation)
    {
        if (!validation.IsValid)
        {
            throw new GitOperationRefusedException(validation.Message);
        }
    }

    private static bool HasBranch(IReadOnlyList<GitBranch> branches, string shortName)
    {
        foreach (GitBranch branch in branches)
        {
            if (string.Equals(branch.ShortName, shortName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Asks the remote itself whether it has a branch of the new name, and refuses the rename when
    /// it does — or when it cannot be asked — before anything is renamed.
    /// </summary>
    /// <remarks>
    /// The push's lease refuses a branch of that name on another commit. One on the very same commit
    /// it does not: git finds the reference up to date before it looks at any lease, deletes the old
    /// name, and two branches of the remote have quietly become one. A name the remote has is in the
    /// way whatever it points at, and only the remote knows what was pushed since the last fetch.
    /// </remarks>
    private async Task RequireNameFreeOnRemoteAsync(
        RepositoryHandle repository,
        string remote,
        string oldName,
        string newName,
        GitCredentials credentials,
        CancellationToken cancellationToken)
    {
        string reference = GitBranch.LocalPrefix + newName;

        // "--" first: the remote's name is never read as an option, whatever it is called.
        GitCommand command = _commandFactory
            .Create(repository.WorkTreePath, ["ls-remote", "--", remote, reference])
            .WithCredentials(credentials);

        GitResult asked = await _runner.RunAsync(command, throwOnError: false, cancellationToken).ConfigureAwait(false);

        if (!asked.IsSuccess)
        {
            // No reference was judged: a transfer that failed, classified as any other.
            throw new SyncException(RemoteRenameRefusal.Read(
                remote,
                oldName,
                newName,
                string.Empty,
                asked.StandardError,
                usedHostToken: !credentials.IsEmpty));
        }

        // One "<commit> TAB <reference>" line per match. The pattern matches the end of a name, so
        // the reference is compared whole.
        foreach (string raw in asked.StandardOutput.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            int tab = line.IndexOf('\t');

            if (tab >= 0 && string.Equals(line[(tab + 1)..], reference, StringComparison.Ordinal))
            {
                throw new SyncException(RemoteRenameRefusal.NewNameTaken(remote, newName, line));
            }
        }
    }

    /// <summary>
    /// Gives a branch its old name back after its remote did not take the new one.
    /// </summary>
    /// <returns><see langword="true"/> when the branch has its old name again.</returns>
    /// <remarks>
    /// Never cancelled: whatever stopped the push, half a rename is not what is left behind.
    /// </remarks>
    private async Task<bool> GiveNameBackAsync(RepositoryHandle repository, string oldName, string newName)
    {
        GitCommand command = _commandFactory.Create(repository.WorkTreePath, ["branch", "-m", newName, oldName]);

        GitResult result = await _runner.RunAsync(command, throwOnError: false, CancellationToken.None)
            .ConfigureAwait(false);

        return result.IsSuccess;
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
