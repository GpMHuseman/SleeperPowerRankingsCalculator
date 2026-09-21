namespace SleeperPowerRankings.Domain;

/// <summary>
/// League shape resolved from the Sleeper API, replacing the constants the old
/// calculator hard-coded (a 14-week season, two divisions, six playoff spots).
/// </summary>
internal sealed record LeagueSettings
{
    internal required string LeagueId { get; init; }
    internal required string Name { get; init; }

    /// <summary>Starting year of the season, e.g. 2025 for the 2025-2026 season.</summary>
    internal required int Season { get; init; }

    /// <summary>The most recent week with results, as chosen by the user.</summary>
    internal required int CurrentWeek { get; init; }

    /// <summary>
    /// Weeks the league has actually finished. A week that is still being played shows
    /// scores in the matchup feed but has not moved anyone's record yet.
    /// </summary>
    internal required int CompletedWeeks { get; init; }

    /// <summary>Last week that counts toward regular-season seeding.</summary>
    internal required int LastRegularSeasonWeek { get; init; }

    internal required int PlayoffTeams { get; init; }

    /// <summary>Number of divisions, or 0 when the league does not use them.</summary>
    internal required int DivisionCount { get; init; }

    internal required int TeamCount { get; init; }

    internal string SeasonLabel => $"{Season}-{Season + 1}";
}
