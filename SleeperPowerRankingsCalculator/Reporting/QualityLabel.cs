namespace SleeperPowerRankings.Reporting;

/// <summary>
/// Puts a word to a power score by measuring it against what previous seasons produced at
/// the same week.
/// </summary>
/// <remarks>
/// The score is only comparable at a fixed week, so a percentile is always taken against
/// that week's history. Measuring against the league's own past rather than against the
/// other eleven teams is what lets a genuinely enormous score read as enormous: being top
/// of a weak league is not the same as posting a number the league has hardly ever seen.
/// </remarks>
internal static class QualityLabel
{
    /// <summary>
    /// A word for a score at a given percentile of the league's history, plus a short note
    /// on how unusual it is.
    /// </summary>
    internal static (string Label, string Detail) FromPercentile(double percentile)
    {
        var topPercent = Math.Max(1, (int)Math.Round((1 - percentile) * 100));

        return percentile switch
        {
            >= 0.98 => ("Exceptional", $"top {topPercent}% of scores this league has ever posted"),
            >= 0.90 => ("Elite", $"top {topPercent}%"),
            >= 0.70 => ("Strong", $"top {topPercent}%"),
            >= 0.45 => ("Solid", "about par for this stage"),
            >= 0.25 => ("Below par", $"bottom {(int)Math.Round(percentile * 100)}%"),
            >= 0.10 => ("Poor", $"bottom {Math.Max(1, (int)Math.Round(percentile * 100))}%"),
            _ => ("Dire", $"bottom {Math.Max(1, (int)Math.Round(percentile * 100))}%"),
        };
    }

    /// <summary>
    /// Fallback for a league with no history to measure against: rank within the current
    /// table, which at least says where a team sits among its rivals.
    /// </summary>
    internal static (string Label, string Detail) FromLeagueRank(int rank, int teams)
    {
        if (teams <= 1)
        {
            return ("Unrated", "no history to compare with");
        }

        // Rank 1 sits at the top of the table, so invert to a share of teams beaten.
        var percentile = (double)(teams - rank) / (teams - 1);
        var (label, _) = FromPercentile(percentile);

        return (label, $"{Ordinal(rank)} of {teams} this week");
    }

    private static string Ordinal(int value) => (value % 100, value % 10) switch
    {
        (11 or 12 or 13, _) => $"{value}th",
        (_, 1) => $"{value}st",
        (_, 2) => $"{value}nd",
        (_, 3) => $"{value}rd",
        _ => $"{value}th",
    };
}
