using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Desktop.Formatting;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.UnitTests.Infrastructure;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.Views.Pages;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// The details panel's header says when the commit it describes was made, under its subject: the
/// author's date in full, its age one hover away; the uncommitted line has none (FEATURE-8F0A).
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class DetailsDateTests
{
    private static readonly DateTimeOffset First = new(2026, 3, 4, 10, 20, 30, TimeSpan.FromHours(1));
    private static readonly DateTimeOffset Second = new(2026, 9, 17, 16, 5, 0, TimeSpan.FromHours(2));

    private readonly HeadlessAvaloniaFixture _fixture;

    public DetailsDateTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    [Fact]
    public void ASelectedCommit_ShowsItsDateAndTime_UnderItsSubject()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowHistoryAsync(services, dirty: false);

            TextBlock subject = view.FindControl<TextBlock>("DetailsSubject")!;
            TextBlock date = view.FindControl<TextBlock>("DetailsDate")!;

            CommitRowViewModel first = model.Rows.Single(row => row.Subject == "Add the readme");
            model.SelectedRow = first;
            Settle(window);

            Assert.True(date.IsEffectivelyVisible);
            Assert.Equal(RelativeTime.FormatAbsolute(First), date.Text);
            Assert.Equal(first.RelativeDate, ToolTip.GetTip(date));

            // Under the subject, not beside it.
            Assert.True(date.Bounds.Top >= subject.Bounds.Bottom, $"the date is at {date.Bounds.Top}, the subject ends at {subject.Bounds.Bottom}");

            // Another commit: its own date.
            model.SelectedRow = model.Rows.Single(row => row.Subject == "Add the guide");
            Settle(window);

            Assert.Equal(RelativeTime.FormatAbsolute(Second), date.Text);

            window.Close();
        });
    }

    [Fact]
    public void TheUncommittedLine_ShowsNoDate()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowHistoryAsync(services, dirty: true);

            model.SelectedRow = model.Rows.Single(row => row.IsUncommitted);
            Settle(window);

            Assert.True(model.IsDetailsPanelOpen);
            Assert.Equal("Uncommitted changes", view.FindControl<TextBlock>("DetailsSubject")!.Text);
            Assert.False(view.FindControl<TextBlock>("DetailsDate")!.IsVisible);

            window.Close();
        });
    }

    // ---------------------------------------------------------------- helpers

    private static async Task<(Window Window, HistoryPageViewModel Model, HistoryPageView View)> ShowHistoryAsync(TestServices services, bool dirty)
    {
        string root = Path.Combine(services.ConfigurationRoot, "workspace");
        Directory.CreateDirectory(root);

        RepositoryHandle repository = await services.Get<IRepositoryService>()
            .InitAsync(Path.Combine(root, "dates"), "main");

        await WriteAsync(repository, "README.md", "# dates\n");
        Git(repository, First, "add", "--all");
        Git(repository, First, "commit", "-m", "Add the readme");

        await WriteAsync(repository, "docs/guide.md", "guide\n");
        Git(repository, Second, "add", "--all");
        Git(repository, Second, "commit", "-m", "Add the guide");

        if (dirty)
        {
            await WriteAsync(repository, "README.md", "# dates, edited\n");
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

    private static void Git(RepositoryHandle repository, DateTimeOffset when, params string[] arguments)
    {
        System.Diagnostics.ProcessStartInfo startInfo = new()
        {
            FileName = "git",
            WorkingDirectory = repository.WorkTreePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        string date = when.ToString("yyyy-MM-ddTHH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture);

        startInfo.Environment["GIT_AUTHOR_NAME"] = "Ada Lovelace";
        startInfo.Environment["GIT_AUTHOR_EMAIL"] = "ada@example.com";
        startInfo.Environment["GIT_AUTHOR_DATE"] = date;
        startInfo.Environment["GIT_COMMITTER_NAME"] = "Ada Lovelace";
        startInfo.Environment["GIT_COMMITTER_EMAIL"] = "ada@example.com";
        startInfo.Environment["GIT_COMMITTER_DATE"] = date;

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
