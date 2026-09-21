using System.Diagnostics;
using SleeperPowerRankings.Analysis;
using SleeperPowerRankings.Cli;
using SleeperPowerRankings.Domain;
using SleeperPowerRankings.History;
using SleeperPowerRankings.Reporting;
using SleeperPowerRankings.Simulation;
using SleeperPowerRankings.Sleeper;

namespace SleeperPowerRankings;

internal static class Program
{
    private static async Task<int> Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };

        try
        {
            await RunAsync(cancellation.Token);
            return 0;
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine();
            Console.WriteLine(Ansi.Style("Cancelled.", Ansi.Yellow));
            return 130;
        }
        catch (SleeperApiException ex)
        {
            WriteError(ex.Message);
            return 1;
        }
        catch (Exception ex)
        {
            WriteError($"Unexpected error: {ex.Message}");
            return 1;
        }
    }

    private static async Task RunAsync(CancellationToken ct)
    {
        WriteBanner();

        var settings = UserSettings.Load();

        // A local league.local.json, when present, is the authoritative default;
        // otherwise fall back to whatever was answered last time.
        var local = LocalDefaults.Load();

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var client = new SleeperClient(http);
        var loader = new LeagueLoader(client);

        var leagueId = Prompt.Text("Sleeper league ID", local.LeagueId ?? settings.LastLeagueId);

        // Read the league first so the week prompt can be bounded by the real season length.
        var league = await Step(
            "Reading league settings",
            () => loader.LoadSettingsAsync(leagueId, requestedWeek: null, ct));

        Console.WriteLine();
        Console.WriteLine(Ansi.Style(
            $"  {league.Name} — {league.SeasonLabel}, {league.TeamCount} teams, "
            + $"regular season through week {league.LastRegularSeasonWeek}",
            Ansi.Dim));

        if (league.CompletedWeeks == 0)
        {
            Console.WriteLine();
            Console.WriteLine(Ansi.Style(
                "  No games have been finalised yet this season.",
                Ansi.Yellow,
                Ansi.Bold));
            Console.WriteLine(Ansi.Style(
                "  Any points showing now are from a week still in progress, so there is\n"
                + "  nothing to rank yet. Come back once week 1 is complete.",
                Ansi.Yellow));
            Console.WriteLine();

            if (!Prompt.Confirm("Continue anyway?", defaultValue: false))
            {
                return;
            }
        }

        Console.WriteLine();

        var week = Prompt.Integer(
            "Most recent completed week",
            min: 1,
            max: league.LastRegularSeasonWeek,
            defaultValue: Math.Max(league.CompletedWeeks, 1));

        if (week > league.CompletedWeeks && league.CompletedWeeks > 0)
        {
            Console.WriteLine(Ansi.Style(
                $"  Only {league.CompletedWeeks} week(s) are final; weeks after that are ignored.",
                Ansi.Yellow));
        }

        league = league with { CurrentWeek = week };

        var outputRoot = Prompt.Text(
            "Output folder",
            local.OutputDirectory ?? settings.OutputDirectory ?? UserSettings.DefaultOutputDirectory);

        Console.WriteLine();

        var remainingWeeks = league.LastRegularSeasonWeek - league.CurrentWeek;
        const int iterations = SeasonSimulator.DefaultIterations;

        var report = await Step(
            remainingWeeks > 0
                ? $"Ranking the league and simulating {iterations:N0} seasons"
                : "Ranking the league",
            () => RankingsPipeline.BuildAsync(loader, league, iterations, ct));

        var history = await Step(
            "Reading previous seasons",
            () => HistoryService.LoadAsync(client, league.LeagueId, league.CurrentWeek, ct));

        report = report with { History = history };

        ConsoleReport.Write(report);
        WriteHistorySummary(history);

        var written = Step("Writing reports", () => ReportWriter.WriteAll(report, outputRoot));

        Console.WriteLine();
        Console.WriteLine(Ansi.Style("Saved:", Ansi.Bold));
        Console.WriteLine($"  {written.ExcelPath}");
        Console.WriteLine($"  {written.HtmlPath}");
        Console.WriteLine();

        (settings with { LastLeagueId = leagueId, OutputDirectory = outputRoot }).Save();

        if (Prompt.Confirm("Open the web report now?", defaultValue: true))
        {
            OpenInBrowser(written.HtmlPath);
        }
    }

    /// <summary>A short read on what previous seasons show.</summary>
    private static void WriteHistorySummary(History.HistoryInsights? history)
    {
        if (history is not { SeasonsAnalyzed: > 0 })
        {
            return;
        }

        Console.WriteLine();
        Console.WriteLine(Ansi.Style(
            $"History  {history.SeasonsAnalyzed} finished seasons ({history.SeasonRange}), "
            + $"{history.TeamSeasons} team-seasons",
            Ansi.Bold));

        if (history.WinsThatAlwaysQualify is { } wins)
        {
            Console.WriteLine(Ansi.Style(
                $"  {wins} wins has always qualified; {history.MostWinsEverOut} wins has still missed out.",
                Ansi.Dim));
        }

        if (history.PowerCalibration is { } calibration)
        {
            Console.WriteLine(Ansi.Style(
                $"  Power scores rated against {calibration.Observations:N0} team-weeks "
                + $"from {calibration.Seasons} finished seasons.",
                Ansi.Dim));
        }
    }

    private static void WriteBanner()
    {
        Console.WriteLine();
        Console.WriteLine(Ansi.Style("  Sleeper Power Rankings", Ansi.Bold, Ansi.Cyan));
        Console.WriteLine(Ansi.Style("  Fantasy football power rankings and playoff odds", Ansi.Dim));
        Console.WriteLine();
    }

    /// <summary>Runs an async step, showing a spinner-free status line that resolves to a tick.</summary>
    private static async Task<T> Step<T>(string label, Func<Task<T>> work)
    {
        Console.Write($"  {label}… ");
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var result = await work();
            Console.WriteLine(Ansi.Style($"done ({stopwatch.ElapsedMilliseconds:N0} ms)", Ansi.Green));
            return result;
        }
        catch
        {
            Console.WriteLine(Ansi.Style("failed", Ansi.Red));
            throw;
        }
    }

    private static T Step<T>(string label, Func<T> work)
    {
        Console.Write($"  {label}… ");
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var result = work();
            Console.WriteLine(Ansi.Style($"done ({stopwatch.ElapsedMilliseconds:N0} ms)", Ansi.Green));
            return result;
        }
        catch
        {
            Console.WriteLine(Ansi.Style("failed", Ansi.Red));
            throw;
        }
    }

    private static void OpenInBrowser(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            // Opening a browser is a nicety; the file is already written either way.
            WriteError($"Could not open the report automatically: {ex.Message}");
        }
    }

    private static void WriteError(string message)
    {
        Console.WriteLine();
        Console.Error.WriteLine(Ansi.Style($"  {message}", Ansi.Red, Ansi.Bold));
        Console.WriteLine();
    }
}
