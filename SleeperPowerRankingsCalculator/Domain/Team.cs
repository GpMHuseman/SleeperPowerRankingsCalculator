namespace SleeperPowerRankings.Domain;

/// <summary>
/// A single roster, its results so far, and everything computed about it.
/// Mutable by design: the pipeline fills sections in as each stage completes.
/// </summary>
internal sealed class Team
{
    internal required int RosterId { get; init; }
    internal required string OwnerId { get; init; }

    /// <summary>Sleeper display name of the manager.</summary>
    internal string Manager { get; set; } = "Unknown";

    /// <summary>Custom team name, falling back to the manager's name when unset.</summary>
    internal string Name { get; set; } = "Unnamed Team";

    /// <summary>1-based division index, or 0 in a league without divisions.</summary>
    internal int Division { get; init; }

    internal int Wins { get; init; }
    internal int Losses { get; init; }
    internal int Ties { get; init; }

    internal double PointsFor { get; init; }
    internal double PointsAgainst { get; init; }

    internal List<Week> Weeks { get; } = [];

    internal IEnumerable<Week> PlayedWeeks => Weeks.Where(w => w.Played);

    // --- Computed by RankingCalculator ---

    internal double AverageStarterScore { get; set; }
    internal double AverageBenchScore { get; set; }

    /// <summary>Sample standard deviation of weekly starter scores.</summary>
    internal double StarterScoreStdDev { get; set; }

    /// <summary>
    /// The scoring average the simulation projects from, regressed toward the league
    /// average by how few games a team has played. The descriptive columns keep the raw
    /// average; only the forecast is regressed.
    /// </summary>
    internal double ProjectedScoreMean { get; set; }

    /// <summary>The spread the simulation projects with, blended with the league's.</summary>
    internal double ProjectedScoreStdDev { get; set; }

    internal double PowerScore { get; set; }

    /// <summary>
    /// The power score in standard deviations from this league's mean. Used internally to
    /// pool seasons of different scoring levels; too abstract to put in front of a reader,
    /// who gets <see cref="WinProbabilityVsAverage"/> instead.
    /// </summary>
    internal double PowerScoreZ { get; set; }

    /// <summary>
    /// How often this team would outscore a typical team in its own league, from 0 to 1.
    /// This is the readable measure of how good a side is: it is in units anyone
    /// understands, and unlike a gap in average points it accounts for how wildly weekly
    /// fantasy scores swing.
    /// </summary>
    internal double WinProbabilityVsAverage { get; set; }

    /// <summary>Season-long share of roster points that came from the starting lineup.</summary>
    internal double LineupEfficiency { get; set; }

    /// <summary>Record against every other team, every week — a schedule-luck baseline.</summary>
    internal int AllPlayWins { get; set; }
    internal int AllPlayLosses { get; set; }

    /// <summary>Actual win rate minus all-play win rate. Positive means the schedule has been kind.</summary>
    internal double LuckRating { get; set; }

    // --- Computed by SeasonSimulator ---

    internal double PlayoffOdds { get; set; }
    internal double DivisionTitleOdds { get; set; }
    internal double TopSeedOdds { get; set; }
    internal double AverageProjectedWins { get; set; }
    internal double AverageProjectedLosses { get; set; }
    internal double AverageProjectedPoints { get; set; }

    // --- Display helpers ---

    internal int GamesPlayed => Wins + Losses + Ties;

    /// <summary>Ties count as half a win, matching how Sleeper seeds a league.</summary>
    internal double WinPercentage => GamesPlayed == 0 ? 0 : (Wins + Ties * 0.5) / GamesPlayed;

    internal string Record => Ties > 0 ? $"{Wins}-{Losses}-{Ties}" : $"{Wins}-{Losses}";

    internal string ProjectedRecord =>
        $"{AverageProjectedWins:0.0}-{AverageProjectedLosses:0.0}";

    internal string AllPlayRecord => $"{AllPlayWins}-{AllPlayLosses}";

    /// <summary>Name plus manager, e.g. "Team Name (mikeh)".</summary>
    internal string DisplayName => $"{Name} ({Manager})";
}
