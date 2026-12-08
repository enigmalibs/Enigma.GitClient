using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Enigma.GitClient.Core.Graph;
using Enigma.GitClient.Core.History;
using Enigma.GitClient.Core.Repositories;
using Enigma.GitClient.Desktop.Formatting;
using Enigma.GitClient.Desktop.Services;
using Enigma.GitClient.Desktop.UnitTests.Infrastructure;
using Enigma.GitClient.Desktop.ViewModels.Pages;
using Enigma.GitClient.Desktop.Views.Pages;
using Xunit;

namespace Enigma.GitClient.Desktop.UnitTests;

/// <summary>
/// With the relative dates, the history line under the pointer shows its date and time in place of
/// its age, and the age comes back when the pointer leaves (FEATURE-8F0A).
/// </summary>
[Collection(HeadlessCollection.Name)]
public sealed class HistoryHoverDateTests
{
    private const string Sha = "3fa9c07e1b2d4c5a6f7e8d9c0b1a2f3e4d5c6b7a";

    private static readonly DateTimeOffset Committed = new(2026, 3, 4, 10, 20, 30, TimeSpan.FromHours(1));

    private readonly HeadlessAvaloniaFixture _fixture;

    public HistoryHoverDateTests(HeadlessAvaloniaFixture fixture) => _fixture = fixture;

    // ---------------------------------------------------------------- the format

    [Fact]
    public void FormatCompact_IsTheCulturesShortDateAndTime_InLocalTime()
    {
        CultureInfo original = CultureInfo.CurrentCulture;

        try
        {
            DateTime local = Committed.ToLocalTime().DateTime;

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-CH");
            Assert.Equal(local.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture), RelativeTime.FormatCompact(Committed));

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Equal(local.ToString("MM/dd/yyyy HH:mm", CultureInfo.InvariantCulture), RelativeTime.FormatCompact(Committed));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void FormatCompact_SaysNothingForAnUnsetTimestamp()
        => Assert.Equal(string.Empty, RelativeTime.FormatCompact(DateTimeOffset.MinValue));

    // ---------------------------------------------------------------- the row

    [Fact]
    public void ARelativeRow_HoversToTheCompactDate()
    {
        _fixture.Run(() =>
        {
            CommitRowViewModel row = Row(absoluteDates: false);

            Assert.Equal("just now", row.DateText);
            Assert.Equal(RelativeTime.FormatCompact(Committed), row.HoverDateText);
        });
    }

    [Fact]
    public void AnAbsoluteRow_GoesOnShowingItsDate()
    {
        _fixture.Run(() =>
        {
            CommitRowViewModel row = Row(absoluteDates: true);

            Assert.Equal(row.AbsoluteDate, row.DateText);
            Assert.Equal(row.DateText, row.HoverDateText);
        });
    }

    [Fact]
    public void TheUncommittedRow_HasNoDateToHoverTo()
    {
        _fixture.Run(() =>
        {
            CommitRowViewModel row = CommitRowViewModel.Uncommitted(Segment());

            Assert.Equal(string.Empty, row.HoverDateText);
        });
    }

    // ---------------------------------------------------------------- in the history

    [Fact]
    public void TheLineUnderThePointer_ShowsItsDateAndTime_UntilThePointerLeaves()
    {
        _fixture.RunAsync(async () =>
        {
            using TestServices services = TestServices.Build(useRealRefReader: true);
            (Window window, HistoryPageViewModel model, HistoryPageView view) = await ShowHistoryAsync(services);

            ListBox list = view.FindControl<ListBox>("CommitList")!;
            CommitRowViewModel newest = model.Rows.Single(row => row.Subject == "Add the guide");
            CommitRowViewModel oldest = model.Rows.Single(row => row.Subject == "Add the readme");

            ListBoxItem hovered = Container(list, newest);
            ListBoxItem other = Container(list, oldest);

            // Not hovered: the age, as before.
            Assert.True(Text(hovered, "RowDate").IsEffectivelyVisible);
            Assert.False(Text(hovered, "RowHoverDate").IsVisible);
            Assert.EndsWith("ago", Text(hovered, "RowDate").Text);

            // The pointer over the line — on its subject, far from the date: the date and time instead.
            window.MouseMove(Inside(hovered, window, 300));
            Settle(window);

            Assert.True(hovered.IsPointerOver);
            Assert.False(Text(hovered, "RowDate").IsVisible);
            Assert.True(Text(hovered, "RowHoverDate").IsEffectivelyVisible);
            Assert.Equal(RelativeTime.FormatCompact(newest.Commit!.Author.When), Text(hovered, "RowHoverDate").Text);

            // Only the line under the pointer.
            Assert.True(Text(other, "RowDate").IsEffectivelyVisible);
            Assert.False(Text(other, "RowHoverDate").IsVisible);

            // Onto the other line: the first goes back to its age.
            window.MouseMove(Inside(other, window, 300));
            Settle(window);

            Assert.True(Text(hovered, "RowDate").IsEffectivelyVisible);
            Assert.False(Text(hovered, "RowHoverDate").IsVisible);
            Assert.True(Text(other, "RowHoverDate").IsEffectivelyVisible);

            // Off every line.
            window.MouseMove(new Point(300, window.Bounds.Height - 5));
            Settle(window);

            Assert.True(Text(other, "RowDate").IsEffectivelyVisible);
            Assert.False(Text(other, "RowHoverDate").IsVisible);

            window.Close();
        });
    }

    // ---------------------------------------------------------------- helpers

    private static GraphRow Segment() => new(Sha, 0, 0, false, true, [], 0);

    /// <summary>A line drawn the moment its commit was made.</summary>
    private static CommitRowViewModel Row(bool absoluteDates)
    {
        GitSignature author = new("Ada Lovelace", "ada@example.com", Committed);
        GitCommit commit = new(Sha, [], author, author, "Fix the token refresh", string.Empty);

        return new CommitRowViewModel(commit, Segment(), null, false, Committed, absoluteDates: absoluteDates);
    }

    private static ListBoxItem Container(ListBox list, CommitRowViewModel row)
        => list.GetRealizedContainers().OfType<ListBoxItem>().Single(item => ReferenceEquals(item.DataContext, row));

    private static TextBlock Text(ListBoxItem item, string name)
        => item.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Name == name);

    private static Point Inside(Control control, Window window, double x)
        => control.TranslatePoint(new Point(x, control.Bounds.Height / 2), window)
            ?? throw new InvalidOperationException("The line is not in the window.");

    private static async Task<(Window Window, HistoryPageViewModel Model, HistoryPageView View)> ShowHistoryAsync(TestServices services)
    {
        string root = Path.Combine(services.ConfigurationRoot, "workspace");
        Directory.CreateDirectory(root);

        RepositoryHandle repository = await services.Get<IRepositoryService>()
            .InitAsync(Path.Combine(root, "hover"), "main");

        await WriteAsync(repository, "README.md", "# hover\n");
        Git(repository, Committed, "add", "--all");
        Git(repository, Committed, "commit", "-m", "Add the readme");

        await WriteAsync(repository, "docs/guide.md", "guide\n");
        Git(repository, Committed.AddDays(2), "add", "--all");
        Git(repository, Committed.AddDays(2), "commit", "-m", "Add the guide");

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

        string date = when.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);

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
