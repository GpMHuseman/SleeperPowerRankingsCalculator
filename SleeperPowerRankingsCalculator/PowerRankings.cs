using SleeperPowerRankings.Analysis;
using SleeperPowerRankings.Cli;
using SleeperPowerRankings.Domain;
using SleeperPowerRankings.History;
using SleeperPowerRankings.Reporting;
using SleeperPowerRankings.Simulation;
using SleeperPowerRankings.Sleeper;

namespace SleeperPowerRankings;

/// <summary>What to generate. Only the league ID is required.</summary>
public sealed record PowerRankingsRequest
{
    /// <summary>The number from the league's URL: <c>sleeper.com/leagues/&lt;id&gt;/…</c>.</summary>
    public required string LeagueId { get; init; }

    /// <summary>
    /// Week to report through. Leave null to use the last week the league actually
    /// finished, which is almost always what you want.
    /// </summary>
    public int? Week { get; init; }

    /// <summary>Where the workbook and web report go. Null uses the per-user default folder.</summary>
    public string? OutputDirectory { get; init; }

    /// <summary>Seasons to simulate. More iterations means steadier odds and a longer run.</summary>
    public int Iterations { get; init; } = SeasonSimulator.DefaultIterations;
}

/// <summary>
/// Values read from the optional <c>league.local.json</c> sitting beside the executable,
/// for pre-filling a UI. Every value is null when the file is absent, which is the normal
/// case on any machine but the one it was written on — the file is deliberately git-ignored.
/// </summary>
public sealed record PowerRankingsDefaults
{
    public string? LeagueId { get; init; }
    public string? OutputDirectory { get; init; }
}

/// <summary>One team's line in the finished rankings.</summary>
public sealed record TeamStanding
{
    public required int Rank { get; init; }
    public required string Team { get; init; }
    public required string Manager { get; init; }
    public required string Record { get; init; }
    public required double PowerScore { get; init; }
    public required double AverageStarterScore { get; init; }
    public required double AverageBenchScore { get; init; }
    public required double LineupEfficiency { get; init; }
    public required double PlayoffOdds { get; init; }
    public required string ProjectedRecord { get; init; }

    /// <summary>True when this team currently holds a playoff berth.</summary>
    public required bool InPlayoffs { get; init; }
}

/// <summary>The generated rankings, plus where the files were written.</summary>
public sealed record PowerRankingsResult
{
    public required string LeagueName { get; init; }
    public required string SeasonLabel { get; init; }

    /// <summary>The week the report covers.</summary>
    public required int Week { get; init; }

    /// <summary>
    /// How many weeks the league has actually finished. When this is 0 nothing has been
    /// settled yet and the standings carry no information.
    /// </summary>
    public required int CompletedWeeks { get; init; }

    public required string ExcelPath { get; init; }
    public required string HtmlPath { get; init; }
    public required IReadOnlyList<TeamStanding> Standings { get; init; }

    /// <summary>The standings as a plain-text table, ready for a text box or a log.</summary>
    public required string Summary { get; init; }

    /// <summary>
    /// A sentence or two on what previous seasons show, or null when the league has none
    /// behind it.
    /// </summary>
    public string? HistorySummary { get; init; }
}

/// <summary>
/// The entry point for embedding the calculator in another application.
/// Replaces the old <c>Program.RunApi(string[])</c>, which took its league ID and week at
/// fixed positions in a four-element array alongside two credentials it never used.
/// </summary>
public static class PowerRankings
{
    /// <summary>
    /// Reads <c>league.local.json</c> so a caller can pre-fill its fields with this
    /// machine's saved league. Never throws: a missing or malformed file yields empty
    /// defaults, so a caller can use the result without guarding it.
    /// </summary>
    public static PowerRankingsDefaults LoadDefaults()
    {
        var local = LocalDefaults.Load();

        return new PowerRankingsDefaults
        {
            LeagueId = Clean(local.LeagueId),
            OutputDirectory = Clean(local.OutputDirectory),
        };

        static string? Clean(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// Fetches the league, ranks it, simulates the rest of the season and writes both
    /// report files.
    /// </summary>
    /// <exception cref="SleeperApiException">
    /// The league could not be read — usually a wrong or private league ID.
    /// </exception>
    public static async Task<PowerRankingsResult> GenerateAsync(
        PowerRankingsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.LeagueId))
        {
            throw new ArgumentException("A Sleeper league ID is required.", nameof(request));
        }

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var client = new SleeperClient(http);
        var loader = new LeagueLoader(client);

        var league = await loader.LoadSettingsAsync(
            request.LeagueId.Trim(), request.Week, cancellationToken);

        var iterations = Math.Max(1, request.Iterations);
        var report = await RankingsPipeline.BuildAsync(loader, league, iterations, cancellationToken);

        var outputRoot = string.IsNullOrWhiteSpace(request.OutputDirectory)
            ? UserSettings.DefaultOutputDirectory
            : request.OutputDirectory;

        // Previous seasons, read from Sleeper. Never fatal: without them the report simply
        // omits its history section.
        var history = await HistoryService.LoadAsync(
            client, league.LeagueId, league.CurrentWeek, cancellationToken);

        report = report with { History = history };

        var written = ReportWriter.WriteAll(report, outputRoot);

        return Describe(report, written);
    }

    /// <summary>A short read on previous seasons, for a caller that shows plain text.</summary>
    private static string? SummariseHistory(HistoryInsights? history)
    {
        if (history is not { SeasonsAnalyzed: > 0 })
        {
            return null;
        }

        var parts = new List<string>
        {
            $"{history.SeasonsAnalyzed} finished seasons ({history.SeasonRange}), "
            + $"{history.TeamSeasons} team-seasons.",
        };

        if (history.WinsThatAlwaysQualify is { } wins)
        {
            parts.Add(
                $"{wins} wins has always qualified; {history.MostWinsEverOut} wins has still missed out.");
        }

        if (history.PowerCalibration is { } calibration)
        {
            parts.Add(
                $"Power scores calibrated against {calibration.Observations:N0} team-weeks "
                + $"from every week of {calibration.Seasons} seasons.");
        }

        return string.Join(" ", parts);
    }

    private static PowerRankingsResult Describe(RankingReport report, WrittenReports written) => new()
    {
        HistorySummary = SummariseHistory(report.History),
        LeagueName = report.League.Name,
        SeasonLabel = report.League.SeasonLabel,
        Week = report.League.CurrentWeek,
        CompletedWeeks = report.League.CompletedWeeks,
        ExcelPath = written.ExcelPath,
        HtmlPath = written.HtmlPath,
        Summary = ConsoleReport.RenderPlainText(report),
        Standings = report.Teams.Select(ranked => new TeamStanding
        {
            Rank = ranked.Rank,
            Team = ranked.Team.Name,
            Manager = ranked.Team.Manager,
            Record = ranked.Team.Record,
            PowerScore = ranked.Team.PowerScore,
            AverageStarterScore = ranked.Team.AverageStarterScore,
            AverageBenchScore = ranked.Team.AverageBenchScore,
            LineupEfficiency = ranked.Team.LineupEfficiency,
            PlayoffOdds = ranked.Team.PlayoffOdds,
            ProjectedRecord = ranked.Team.ProjectedRecord,
            InPlayoffs = ranked.Rank <= report.League.PlayoffTeams,
        }).ToList(),
    };
}
