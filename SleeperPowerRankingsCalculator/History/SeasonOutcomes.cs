namespace SleeperPowerRankings.History;

/// <summary>How one roster's season actually ended.</summary>
internal sealed class TeamOutcome
{
    internal required int RosterId { get; init; }
    internal required string Manager { get; init; }
    internal required string TeamName { get; init; }

    internal required int Wins { get; init; }
    internal required int Losses { get; init; }
    internal required int Ties { get; init; }
    internal required double PointsFor { get; init; }

    internal required bool MadePlayoffs { get; init; }
    internal required bool WonChampionship { get; init; }

    /// <summary>True for the team that lost the championship match.</summary>
    internal required bool WasRunnerUp { get; init; }

    /// <summary>1-based finish by regular-season record, points breaking ties.</summary>
    internal int StandingsPosition { get; set; }

    /// <summary>1-based finish by total points scored.</summary>
    internal int PointsRank { get; set; }

    internal int GamesPlayed => Wins + Losses + Ties;

    internal double WinPercentage => GamesPlayed == 0 ? 0 : (Wins + Ties * 0.5) / GamesPlayed;
}

/// <summary>One finished season as Sleeper recorded it.</summary>
internal sealed class SeasonOutcome
{
    internal required int Season { get; init; }
    internal required string LeagueId { get; init; }
    internal required int PlayoffTeams { get; init; }
    internal required IReadOnlyList<TeamOutcome> Teams { get; init; }

    internal string SeasonLabel => $"{Season}-{Season + 1}";
}
