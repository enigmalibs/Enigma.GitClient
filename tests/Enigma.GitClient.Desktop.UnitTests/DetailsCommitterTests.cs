using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using Enigma.GitClient.Core.Graph;
using Enigma.GitClient.Core.History;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.UnitTests.Infrastructure;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.Views.Pages;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// The details panel's header says who committed the commit it describes, between its subject and
/// its date: the committer's name and email, and the author's name when someone else wrote it, both
/// in full one hover away; the uncommitted line has none (FEATURE-A097).
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class DetailsCommitterTests
{
    private const string Sha = "3fa9c07e1b2d4c5a6f7e8d9c0b1a2f3e4d5c6b7a";

    private static readonly DateTimeOffset When = new(2026, 3, 4, 10, 20, 30, TimeSpan.FromHours(1));

    private static readonly GitSignature Ada = new("Ada Lovelace", "ada@example.com", When);

    private static readonly GitSignature Charles = new("Charles Babbage", "charles@example.com", When);

    private readonly HeadlessAvaloniaFixture _fixture;

    public DetailsCommitterTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    // ---------------------------------------------------------------- the row

    [Fact]
    public void ACommitByOnePerson_NamesThemOnce()
    {
        _fixture.Run(() =>
        {
            // Committed again a day later, as an amend leaves it: the same person all the same.
            CommitRowViewModel row = Row(author: Ada, committer: Ada with { Email = "Ada@Example.com", When = When.AddDays(1) });

            Assert.Equal("Ada Lovelace <Ada@Example.com>", row.CommitterText);
            Assert.Equal("Author and committer: Ada Lovelace <Ada@Example.com>", row.CommitterTooltip);
        });
    }

    [Fact]
    public void ACommitWrittenBySomeoneElse_NamesTheCommitter_ThenTheAuthor()
    {
        _fixture.Run(() =>
        {
            CommitRowViewModel row = Row(author: Charles, committer: Ada);

            Assert.Equal("Ada Lovelace <ada@example.com> · authored by Charles Babbage", row.CommitterText);
            Assert.Equal("Committer: Ada Lovelace <ada@example.com>\nAuthor: Charles Babbage <charles@example.com>", row.CommitterTooltip);
        });
    }

    [Fact]
    public void AnAuthorWithNoName_IsNamedByTheirEmail()
    {
        _fixture.Run(() =>
        {
            CommitRowViewModel row = Row(author: new GitSignature(string.Empty, "anon@example.com", When), committer: Ada);

            Assert.Equal("Ada Lovelace <ada@example.com> · authored by anon@example.com", row.CommitterText);
        });
    }

    [Fact]
    public void TheUncommittedRow_HasNoCommitter()
    {
        _fixture.Run(() =>
        {
            CommitRowViewModel row = CommitRowViewModel.Uncommitted(Segment());

            Assert.Equal(string.Empty, row.CommitterText);
            Assert.Equal(string.Empty, row.CommitterTooltip);
        });
    }

    // ---------------------------------------------------------------- in the header

    [Fact]
    public void ASelectedCommit_ShowsItsCommitter_BetweenItsSubjectAndItsDate()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowHistoryAsync(services, dirty: false);

            TextBlock subject = view.FindControl<TextBlock>("DetailsSubject")!;
            TextBlock committer = view.FindControl<TextBlock>("DetailsCommitter")!;
            TextBlock date = view.FindControl<TextBlock>("DetailsDate")!;

            model.SelectedRow = model.Rows.Single(row => row.Subject == "Add the readme");
            Settle(window);

            Assert.True(committer.IsEffectivelyVisible);
            Assert.Equal("Ada Lovelace <ada@example.com>", committer.Text);
            Assert.Equal("Author and committer: Ada Lovelace <ada@example.com>", ToolTip.GetTip(committer));

            // Under the subject, above the date.
            Assert.True(committer.Bounds.Top >= subject.Bounds.Bottom, $"the committer is at {committer.Bounds.Top}, the subject ends at {subject.Bounds.Bottom}");
            Assert.True(date.Bounds.Top >= committer.Bounds.Bottom, $"the date is at {date.Bounds.Top}, the committer ends at {committer.Bounds.Bottom}");

            // A commit Ada committed for Charles: both are named.
            model.SelectedRow = model.Rows.Single(row => row.Subject == "Add the guide");
            Settle(window);

            Assert.Equal("Ada Lovelace <ada@example.com> · authored by Charles Babbage", committer.Text);
            Assert.Equal("Committer: Ada Lovelace <ada@example.com>\nAuthor: Charles Babbage <charles@example.com>", ToolTip.GetTip(committer));

            window.Close();
        });
    }

    [Fact]
    public void TheUncommittedLine_ShowsNoCommitter()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowHistoryAsync(services, dirty: true);

            model.SelectedRow = model.Rows.Single(row => row.IsUncommitted);
            Settle(window);

            Assert.True(model.IsDetailsPanelOpen);
            Assert.False(view.FindControl<TextBlock>("DetailsCommitter")!.IsVisible);

            window.Close();
        });
    }

    // ---------------------------------------------------------------- helpers

    private static GraphRow Segment() => new(Sha, 0, 0, false, true, [], 0);

    private static CommitRowViewModel Row(GitSignature author, GitSignature committer)
    {
        GitCommit commit = new(Sha, [], author, committer, "Fix the token refresh", string.Empty);

        return new CommitRowViewModel(commit, Segment(), null, false, When);
    }

    private static async Task<(Window Window, HistoryPageViewModel Model, HistoryPageView View)> ShowHistoryAsync(TestServices services, bool dirty)
    {
        string root = Path.Combine(services.ConfigurationRoot, "workspace");
        Directory.CreateDirectory(root);

        RepositoryHandle repository = await services.Get<IRepositoryService>()
            .InitAsync(Path.Combine(root, "committers"), "main");

        await WriteAsync(repository, "README.md", "# committers\n");
        Git(repository, Ada, Ada, "add", "--all");
        Git(repository, Ada, Ada, "commit", "-m", "Add the readme");

        await WriteAsync(repository, "docs/guide.md", "guide\n");
        Git(repository, Charles, Ada, "add", "--all");
        Git(repository, Charles, Ada, "commit", "-m", "Add the guide");

        if (dirty)
        {
            await WriteAsync(repository, "README.md", "# committers, edited\n");
        }

        await services.Get<IRepositoryContext>().OpenAsync(repository);

        HistoryPageViewModel model = services.Get<HistoryPageViewModel>();
        await model.ReloadAsync();

        HistoryPageView view = services.Get<HistoryPageView>();
        view.DataContext = model;

        Window window = new() { Content = view, Width = 1200, Height = 900 };
        window.Show();
        Settle(window);

        return (window, model, view);
    }

    private static async Task WriteAsync(RepositoryHandle repository, string path, string content)
    {
        string full = Path.Combine(repository.WorkTreePath, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await File.WriteAllTextAsync(full, content);
    }

    private static void Git(RepositoryHandle repository, GitSignature author, GitSignature committer, params string[] arguments)
    {
        System.Diagnostics.ProcessStartInfo startInfo = new()
        {
            FileName = "git",
            WorkingDirectory = repository.WorkTreePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        string date = When.ToString("yyyy-MM-ddTHH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture);

        IDictionary<string, string?> environment = startInfo.Environment;
        environment["GIT_AUTHOR_NAME"] = author.Name;
        environment["GIT_AUTHOR_EMAIL"] = author.Email;
        environment["GIT_AUTHOR_DATE"] = date;
        environment["GIT_COMMITTER_NAME"] = committer.Name;
        environment["GIT_COMMITTER_EMAIL"] = committer.Email;
        environment["GIT_COMMITTER_DATE"] = date;

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(startInfo)!;
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed: {error}");
        }
    }

    private static void Settle(Window window)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }
}
