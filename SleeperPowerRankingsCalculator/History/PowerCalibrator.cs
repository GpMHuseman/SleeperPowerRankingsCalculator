namespace SleeperPowerRankings.History;

/// <summary>
/// Works out what a power score has been worth, by pooling every team-week of every
/// previous season and grouping them by the score itself.
/// </summary>
/// <remarks>
/// Band edges come from the league's own distribution rather than being written in, because
/// the score's scale follows the league's scoring settings. Quantiles keep the bands evenly
/// populated, which is what makes each rate worth quoting.
/// </remarks>
internal static class PowerCalibrator
{
    /// <summary>Quantiles to cut the bands at; seven bands from six edges.</summary>
    private static readonly double[] BandQuantiles = [0.15, 0.30, 0.45, 0.60, 0.78, 0.92];

    /// <summary>Below this many observations the rates are not worth quoting.</summary>
    private const int MinimumSample = 40;

    /// <summary>
    /// How sharply the score separated qualifiers from the rest at one week: the gap
    /// between the rate for above-average teams and the rate for below-average ones.
    /// </summary>
    internal static SeparationAtWeek Separation(IReadOnlyList<ReconstructedTeam> teams, int week)
    {
        var above = teams.Where(t => t.ZScore > 0).ToList();
        var below = teams.Where(t => t.ZScore <= 0).ToList();

        return new SeparationAtWeek(
            week,
            above.Count == 0 ? 0 : (double)above.Count(t => t.MadePlayoffs) / above.Count,
            below.Count == 0 ? 0 : (double)below.Count(t => t.MadePlayoffs) / below.Count,
            teams.Count);
    }

    /// <param name="pooled">Every team-week from every finished season.</param>
    /// <param name="week">The week the current report covers.</param>
    internal static PowerScoreCalibration? Calibrate(
        IReadOnlyList<ReconstructedTeam> pooled,
        int week,
        int seasons,
        IReadOnlyList<SeparationAtWeek> separationByWeek,
        IReadOnlyList<WeeklyAverage> averageByWeek)
    {
        if (pooled.Count < MinimumSample)
        {
            return null;
        }

        var qualified = pooled.Where(t => t.MadePlayoffs).ToList();
        var missed = pooled.Where(t => !t.MadePlayoffs).ToList();

        if (qualified.Count == 0 || missed.Count == 0)
        {
            return null;
        }

        var scores = pooled.Select(t => t.PowerScore).Order().ToList();

        // Seasons are not all the same length, so each one's final week has to be found on
        // its own. Taking a single global last week would silently drop a shorter season
        // from every figure below.
        var finalWeek = pooled
            .GroupBy(t => t.Season)
            .ToDictionary(g => g.Key, g => g.Max(t => t.Week));

        var atSeasonEnd = pooled.Where(t => t.Week == finalWeek[t.Season]).ToList();

        // A berth is won or lost on the finished standings, so these come from the end of
        // the season. Pooled over every week they would be meaningless: a low score in
        // week 1 says nothing about qualifying, with a whole season still to play.
        var cutLines = atSeasonEnd
            .Where(t => t.MadePlayoffs)
            .GroupBy(t => t.Season)
            .Select(g => g.Min(t => t.PowerScore))
            .ToList();

        var finishedQualified = atSeasonEnd.Where(t => t.MadePlayoffs).ToList();
        var finishedMissed = atSeasonEnd.Where(t => !t.MadePlayoffs).ToList();

        return new PowerScoreCalibration
        {
            Week = week,
            Observations = pooled.Count,
            Seasons = seasons,
            Bands = BuildBands(pooled, scores, atSeasonEnd),
            AverageByWeek = averageByWeek,
            SeparationByWeek = separationByWeek,
            HistoricalScores = scores,
            ScoresByWeek = pooled
                .GroupBy(t => t.Week)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<double>)g.Select(t => t.PowerScore).Order().ToList()),
            CutLineScore = cutLines.Count > 0 ? cutLines.Average() : scores[scores.Count / 2],
            HighestScoreMissed = finishedMissed.Count > 0 ? finishedMissed.Max(t => t.PowerScore) : 0,
            LowestScoreQualified = finishedQualified.Count > 0 ? finishedQualified.Min(t => t.PowerScore) : 0,
        };
    }

    private static List<PowerBandOutcome> BuildBands(
        IReadOnlyList<ReconstructedTeam> pooled,
        IReadOnlyList<double> sortedScores,
        IReadOnlyList<ReconstructedTeam> atSeasonEnd)
    {
        var edges = BandQuantiles
            .Select(q => Round(sortedScores[(int)(q * (sortedScores.Count - 1))]))
            .Distinct()
            .Order()
            .ToList();

        var bounds = new List<double> { double.NegativeInfinity };
        bounds.AddRange(edges);
        bounds.Add(double.PositiveInfinity);

        var bands = new List<PowerBandOutcome>();
        for (var i = 0; i < bounds.Count - 1; i++)
        {
            var (min, max) = (bounds[i], bounds[i + 1]);
            var inBand = pooled.Where(t => t.PowerScore >= min && t.PowerScore < max).ToList();

            if (inBand.Count > 0)
            {
                bands.Add(new PowerBandOutcome(
                    min,
                    max,
                    inBand.Count(t => t.MadePlayoffs),
                    inBand.Count,
                    // Counted once per season, from the finished standings.
                    atSeasonEnd.Count(t => t.WonChampionship && t.PowerScore >= min && t.PowerScore < max)));
            }
        }

        return bands;
    }

    /// <summary>Rounds a band edge to the nearest half point so the table reads cleanly.</summary>
    private static double Round(double score) => Math.Round(score * 2, MidpointRounding.AwayFromZero) / 2;
}
