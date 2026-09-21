using SleeperPowerRankings.Domain;

namespace SleeperPowerRankings.Reporting;

/// <summary>A team paired with its finishing position in the power rankings.</summary>
internal sealed record RankedTeam(int Rank, Team Team);

/// <summary>
/// The finished analysis, ordered once so the console, workbook and web report all
/// present the same rankings.
/// </summary>
internal sealed record RankingReport
{
    internal required LeagueSettings League { get; init; }
    internal required IReadOnlyList<RankedTeam> Teams { get; init; }
    internal required DateTimeOffset GeneratedAt { get; init; }

    /// <summary>Every week that has been scored, in order. Drives the dynamic week columns.</summary>
    internal required IReadOnlyList<int> PlayedWeekNumbers { get; init; }

    /// <summary>How many seasons were simulated, so every report quotes the real number.</summary>
    internal required int Iterations { get; init; }

    /// <summary>
    /// What previous seasons say about reaching the playoffs, or null when the league has
    /// no finished seasons behind it.
    /// </summary>
    internal History.HistoryInsights? History { get; init; }

    internal string Title => $"Week {League.CurrentWeek} · {League.SeasonLabel} Power Rankings";

    /// <summary>
    /// The word for a team's power score, measured against what this league has produced at
    /// the same week in previous seasons. Falls back to its place in the current table when
    /// there is no history to measure against.
    /// </summary>
    internal (string Label, string Detail) QualityOf(RankedTeam ranked)
    {
        var percentile = History?.PowerCalibration?.PercentileFor(ranked.Team.PowerScore);

        return percentile is { } value
            ? QualityLabel.FromPercentile(value)
            : QualityLabel.FromLeagueRank(ranked.Rank, Teams.Count);
    }

    /// <summary>Regular-season weeks still to be played.</summary>
    internal int RemainingWeeks => League.LastRegularSeasonWeek - League.CurrentWeek;

    /// <summary>One sentence describing what the projections are based on.</summary>
    internal string ProjectionBasis => RemainingWeeks > 0
        ? $"Projections from {Iterations:N0} simulated seasons across the remaining "
          + $"{RemainingWeeks} week{(RemainingWeeks == 1 ? string.Empty : "s")} of the real schedule."
        : "The regular season is complete, so these standings are final.";

    internal static RankingReport Create(LeagueSettings league, List<Team> teams, int iterations) => new()
    {
        League = league,
        Iterations = iterations,
        Teams = teams
            .OrderByDescending(t => t.PowerScore)
            .ThenByDescending(t => t.PointsFor)
            .Select((team, index) => new RankedTeam(index + 1, team))
            .ToList(),
        PlayedWeekNumbers = teams
            .SelectMany(t => t.PlayedWeeks)
            .Select(w => w.WeekNumber)
            .Distinct()
            .Order()
            .ToList(),
        GeneratedAt = DateTimeOffset.Now,
    };
}
