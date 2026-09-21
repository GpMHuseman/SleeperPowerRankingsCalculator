namespace SleeperPowerRankings.Domain;

/// <summary>One team's slice of a single scoring week.</summary>
internal sealed class Week
{
    internal required int WeekNumber { get; init; }

    /// <summary>The opposing roster, or null for a bye or an unscheduled week.</summary>
    internal int? OpponentRosterId { get; init; }

    internal double StartersScore { get; init; }

    internal double BenchScore { get; init; }

    /// <summary>True once the week has been scored; future weeks carry a schedule but no points.</summary>
    internal bool Played { get; init; }

    /// <summary>Everything the roster produced, started or benched.</summary>
    internal double TotalScore => StartersScore + BenchScore;
}
