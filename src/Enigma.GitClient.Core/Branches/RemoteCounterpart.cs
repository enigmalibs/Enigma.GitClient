using System;
using Enigma.GitClient.Core.Refs;

namespace Enigma.GitClient.Core.Branches;

/// <summary>
/// The branch a local branch is published as: its own name, on the remote it follows.
/// </summary>
/// <param name="Remote">The remote's name.</param>
/// <param name="Name">The branch's name on that remote, which is the local branch's own.</param>
/// <param name="TipSha">The commit the remote's branch was on when it was last fetched.</param>
public sealed record RemoteCounterpart(string Remote, string Name, string TipSha)
{
    /// <summary>
    /// Gets the remote branch's short name, <c>origin/topic</c>.
    /// </summary>
    public string ShortName => $"{Remote}/{Name}";

    /// <summary>
    /// Finds the branch a local branch is published as.
    /// </summary>
    /// <param name="refs">The repository's references.</param>
    /// <param name="branch">The local branch's name.</param>
    /// <returns>
    /// The counterpart; <see langword="null"/> when the branch follows nothing, follows a name its
    /// remote no longer has, follows a branch of another name, or has no remote-tracking branch
    /// here to say where the remote's stands.
    /// </returns>
    /// <remarks>
    /// "The same branch on the remote" is a fact only when the branch's own upstream says so. A
    /// branch that follows <c>origin/main</c> under another name has no counterpart: what is done to
    /// a counterpart — renaming it, first of all — must never reach <c>main</c>. A remote branch
    /// that merely has the same name is not one either: nothing records that the two are one.
    /// </remarks>
    public static RemoteCounterpart? Of(RefCollection refs, string branch)
    {
        ArgumentNullException.ThrowIfNull(refs);
        ArgumentException.ThrowIfNullOrWhiteSpace(branch);

        if (FindUpstream(refs, branch) is not { } upstream)
        {
            return null;
        }

        // The remote is the part before the first slash, which is how git abbreviates an upstream.
        int separator = upstream.IndexOf('/');

        if (separator <= 0 || !string.Equals(upstream[(separator + 1)..], branch, StringComparison.Ordinal))
        {
            return null;
        }

        foreach (GitBranch remote in refs.RemoteBranches)
        {
            if (string.Equals(remote.ShortName, upstream, StringComparison.Ordinal))
            {
                return new RemoteCounterpart(upstream[..separator], branch, remote.TargetSha);
            }
        }

        return null;
    }

    /// <summary>
    /// The upstream a local branch follows, when it has one its remote still has.
    /// </summary>
    private static string? FindUpstream(RefCollection refs, string branch)
    {
        foreach (GitBranch local in refs.LocalBranches)
        {
            if (string.Equals(local.ShortName, branch, StringComparison.Ordinal))
            {
                return local is { Tracking.IsUpstreamGone: false, UpstreamShortName: { Length: > 0 } upstream }
                    ? upstream
                    : null;
            }
        }

        return null;
    }
}
