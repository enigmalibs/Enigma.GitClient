using System;
using System.Collections.Generic;
using System.Linq;
using Enigma.GitClient.Core.Refs;
using Enigma.GitClient.Core.Sync;

namespace Enigma.GitClient.Core.Branches;

/// <summary>
/// Reads why a remote did not take the push that renames a branch on it
/// (<see cref="BranchService.BuildRemoteRenameArguments"/>).
/// </summary>
/// <remarks>
/// That push runs with <c>--porcelain</c>, which writes one line per reference to standard output —
/// a flag, <c>from:to</c> and a summary, separated by tabs. <c>!</c> flags a refusal, and its reason
/// is in brackets at the end of the summary. The push is atomic, so one reference carries the reason
/// and the other only says that the whole push failed. git runs in the C locale, so the words are
/// the same everywhere. A failure that judged no reference — no network, no credentials, an unknown
/// remote — writes none of those lines, and is classified as any other transfer's.
/// </remarks>
public static class RemoteRenameRefusal
{
    private const string Refused = "!\t";

    private const string StaleLease = "(stale info)";

    private const string FromRemote = "remote:";

    private const string ErrorMark = "error:";

    private const string HookDeclined = "hook declined";

    /// <summary>How many of the remote's lines a sentence quotes; the failure's detail has them all.</summary>
    private const int MaximumQuotedLines = 3;

    /// <summary>
    /// Classifies a refused rename, in a sentence that says what was refused and what to do.
    /// </summary>
    /// <param name="remote">The remote's name.</param>
    /// <param name="oldName">The name the branch has on the remote.</param>
    /// <param name="newName">The name it was to have.</param>
    /// <param name="standardOutput">What the push wrote to standard output.</param>
    /// <param name="standardError">What the push wrote to standard error.</param>
    /// <param name="usedHostToken">Whether the push signed in with an integration's token.</param>
    /// <param name="nameGivenBack">
    /// Whether the local branch has its old name again, which is what the sentence then says; when it
    /// could not be given back, the sentence says which name the branch has.
    /// </param>
    /// <returns>The failure.</returns>
    public static SyncFailure Read(
        string remote,
        string oldName,
        string newName,
        string standardOutput,
        string standardError,
        bool usedHostToken = false,
        bool nameGivenBack = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(remote);
        ArgumentException.ThrowIfNullOrWhiteSpace(oldName);
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);
        ArgumentNullException.ThrowIfNull(standardOutput);
        ArgumentNullException.ThrowIfNull(standardError);

        string outcome = Outcome(newName, nameGivenBack);

        string oldReference = GitBranch.LocalPrefix + oldName;
        string newReference = GitBranch.LocalPrefix + newName;

        bool judged = false;
        bool newNameTaken = false;
        bool oldNameMoved = false;
        bool isCheckedOutThere = standardError.Contains("refusing to delete the current branch", StringComparison.Ordinal);
        string? reason = null;

        foreach (string raw in standardOutput.Split('\n'))
        {
            string line = raw.TrimEnd('\r');

            if (!line.StartsWith(Refused, StringComparison.Ordinal))
            {
                continue;
            }

            string[] fields = line.Split('\t');

            if (fields.Length < 3)
            {
                continue;
            }

            judged = true;

            // "<commit>:refs/heads/new", ":refs/heads/old" or "(delete):refs/heads/old": a reference's
            // name holds no colon, so what follows the last one is the reference on the remote.
            string target = fields[1][(fields[1].LastIndexOf(':') + 1)..];
            string summary = fields[2];

            if (summary.Contains(StaleLease, StringComparison.Ordinal))
            {
                newNameTaken |= string.Equals(target, newReference, StringComparison.Ordinal);
                oldNameMoved |= string.Equals(target, oldReference, StringComparison.Ordinal);
            }
            else if (summary.Contains("current branch", StringComparison.Ordinal))
            {
                isCheckedOutThere = true;
            }
            else if (reason is null && ReasonOf(summary) is { } own && !own.StartsWith("atomic ", StringComparison.Ordinal))
            {
                reason = own;
            }
        }

        if (!judged)
        {
            return ReadTransportFailure(remote, standardOutput, standardError, usedHostToken, outcome);
        }

        string detail = $"{standardError.Trim()}\n{standardOutput.Trim()}".Trim();

        if (newNameTaken)
        {
            return NewNameTaken(remote, newName, detail, nameGivenBack);
        }

        if (oldNameMoved)
        {
            return new SyncFailure(
                SyncFailureKind.StaleLease,
                $"\"{remote}/{oldName}\" has moved since it was last fetched: renaming it now would drop commits "
                + $"nobody here has seen. {outcome} Fetch, look at what arrived, then rename again.",
                detail);
        }

        if (isCheckedOutThere)
        {
            return new SyncFailure(
                SyncFailureKind.Unknown,
                $"\"{oldName}\" is the branch \"{remote}\" checks out by default, and a remote does not delete "
                + $"that one. {outcome} Choose another default branch on the host first, or rename the branch here only.",
                detail);
        }

        // The remote's own words when it wrote some; otherwise the reason git reported for the reference.
        bool hookDeclined = reason?.EndsWith(HookDeclined, StringComparison.Ordinal) == true;
        reason = RemoteWordsOf(standardError, hookDeclined) ?? reason;

        return new SyncFailure(
            SyncFailureKind.Unknown,
            reason is null
                ? $"\"{remote}\" refused to rename \"{oldName}\" and gave no reason. {outcome}"
                : $"\"{remote}\" refused to rename \"{oldName}\": {reason}. {outcome}",
            detail);
    }

    /// <summary>
    /// The refusal of a name the remote already has and this repository has not fetched: what the
    /// lease of the push answers, and what the remote answers when it is asked before the push.
    /// </summary>
    /// <param name="remote">The remote's name.</param>
    /// <param name="newName">The name the branch was to have.</param>
    /// <param name="detail">What git wrote.</param>
    /// <param name="nameGivenBack">
    /// Whether the local branch has its old name, as it does when nothing was renamed yet.
    /// </param>
    /// <returns>The failure: one that fetching, here, puts right.</returns>
    public static SyncFailure NewNameTaken(string remote, string newName, string detail, bool nameGivenBack = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(remote);
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);
        ArgumentNullException.ThrowIfNull(detail);

        return new SyncFailure(
            SyncFailureKind.StaleLease,
            $"\"{remote}\" already has a branch called \"{newName}\", which this repository has not fetched. "
            + $"{Outcome(newName, nameGivenBack)} Fetch, then choose another name.",
            detail);
    }

    /// <summary>
    /// What became of the local branch, which every sentence says: nothing, unless its old name could
    /// not be given back.
    /// </summary>
    private static string Outcome(string newName, bool nameGivenBack)
        => nameGivenBack
            ? "Nothing was renamed."
            : $"The remote was not changed, but the branch is called \"{newName}\" here now: its old name could not be given back.";

    /// <summary>
    /// A push that ended before the remote judged a reference.
    /// </summary>
    private static SyncFailure ReadTransportFailure(
        string remote,
        string standardOutput,
        string standardError,
        bool usedHostToken,
        string outcome)
    {
        // git says this itself, before it sends anything, of a server that cannot apply two
        // references together.
        if (standardError.Contains("does not support --atomic", StringComparison.Ordinal))
        {
            return new SyncFailure(
                SyncFailureKind.Unknown,
                $"\"{remote}\" cannot rename a branch in one step. {outcome} Rename it here only, delete the old "
                + "name there, then push.",
                standardError);
        }

        SyncFailure transfer = SyncErrorMapper.Map(standardError, standardOutput, usedHostToken);

        return transfer with { Message = $"{transfer.Message} {outcome}" };
    }

    /// <summary>
    /// The reason at the end of a summary: <c>[remote rejected] (hook declined)</c> gives
    /// <c>hook declined</c>.
    /// </summary>
    private static string? ReasonOf(string summary)
    {
        string trimmed = summary.Trim();

        // After the status in brackets, so that a reason which has brackets of its own is read whole.
        int open = trimmed.IndexOf('(', trimmed.IndexOf(']') + 1);

        if (open < 0 || !trimmed.EndsWith(')'))
        {
            return null;
        }

        string reason = trimmed[(open + 1)..^1].Trim().TrimEnd('.');

        return reason.Length == 0 ? null : reason;
    }

    /// <summary>
    /// What the remote itself wrote, which git relays line by line behind <c>remote:</c>.
    /// </summary>
    /// <param name="standardError">What the push wrote to standard error.</param>
    /// <param name="hookDeclined">
    /// Whether a hook declined the push. Everything the remote wrote is then the explanation: a hook
    /// says why in plain lines, and so does a host that protects a branch with one. Of any other
    /// refusal only the errors are read, the plain lines of a push being progress and notices.
    /// </param>
    /// <returns>
    /// The first lines of it, as sentences, or <see langword="null"/> when there is nothing to quote.
    /// </returns>
    private static string? RemoteWordsOf(string standardError, bool hookDeclined)
    {
        List<string> words = [];

        foreach (string raw in standardError.Split('\n'))
        {
            string line = raw.Trim();

            if (!line.StartsWith(FromRemote, StringComparison.Ordinal))
            {
                continue;
            }

            string text = line[FromRemote.Length..].Trim();
            bool isError = text.StartsWith(ErrorMark, StringComparison.Ordinal);

            if (isError)
            {
                text = text[ErrorMark.Length..].Trim();
            }
            else if (!hookDeclined)
            {
                continue;
            }

            text = text.TrimEnd('.');

            // Not a blank line, nor the rule of dashes a hook draws around its message.
            if (text.Any(char.IsLetterOrDigit))
            {
                words.Add(text);
            }
        }

        return words.Count == 0 ? null : string.Join(". ", words.Take(MaximumQuotedLines));
    }
}
