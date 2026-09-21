namespace SleeperPowerRankings.History;

/// <summary>How often a given win total was enough to reach the playoffs.</summary>
internal sealed record WinsOutcome(int Wins, int Made, int Total)
{
    internal double Rate => Total == 0 ? 0 : (double)Made / Total;
}

/// <summary>How often finishing in a band of the scoring table was enough.</summary>
internal sealed record PointsBandOutcome(string Band, int Made, int Total)
{
    internal double Rate => Total == 0 ? 0 : (double)Made / Total;
}

/// <summary>The line a season was decided on.</summary>
internal sealed record SeasonCutLine(
    int Season,
    int PlayoffTeams,
    int FewestWinsIn,
    int MostWinsOut,
    double FewestPointsIn);

/// <summary>Who actually won it, and what they looked like in the regular season.</summary>
internal sealed record ChampionProfile(
    int Season,
    string Manager,
    int Seed,
    int Wins,
    int Losses,
    int PointsRank);

/// <summary>
/// How teams holding a power score in this range went on to fare. Scores are taken at face
/// value and pooled across every week of every season: the score is meant to say how good a
/// team is whenever it is measured.
/// </summary>
internal sealed record PowerBandOutcome(
    double MinScore, double MaxScore, int Made, int Total, int Championships)
{
    internal double Rate => Total == 0 ? 0 : (double)Made / Total;

    internal bool Contains(double score) => score >= MinScore && score < MaxScore;

    internal string Label => (double.IsNegativeInfinity(MinScore), double.IsPositiveInfinity(MaxScore)) switch
    {
        (true, _) => $"Below {MaxScore:0.#}",
        (_, true) => $"{MinScore:0.#} and up",
        _ => $"{MinScore:0.#} to {MaxScore:0.#}",
    };
}

/// <summary>The average power score at one week, for showing how little it drifts.</summary>
internal sealed record WeeklyAverage(int Week, double Mean, int Sample);

/// <summary>
/// How sharply the power score separated the teams that qualified from those that did not,
/// at one week of the season.
/// </summary>
internal sealed record SeparationAtWeek(int Week, double AboveAverageRate, double BelowAverageRate, int Sample)
{
    /// <summary>
    /// The gap between the two rates. Near zero means the score was not telling the two
    /// groups apart at this point; near one means it was calling the season.
    /// </summary>
    internal double Separation => AboveAverageRate - BelowAverageRate;
}

/// <summary>
/// What a power score has been worth, rebuilt from every week of every previous season.
/// </summary>
/// <remarks>
/// Scores are pooled at face value rather than being restated relative to each week. The
/// score is designed to say how good a team is whenever it is taken, and the league's own
/// history bears that out: across six seasons the average moved only from 48.3 in week 1 to
/// 52.0 in week 14. Pooling also gives bands of a hundred-odd observations each, where a
/// single week could only ever offer a dozen.
/// </remarks>
internal sealed record PowerScoreCalibration
{
    /// <summary>The week the current report covers, for the week-by-week figures.</summary>
    internal required int Week { get; init; }

    /// <summary>Team-weeks in the pooled sample.</summary>
    internal required int Observations { get; init; }

    internal required int Seasons { get; init; }
    internal required IReadOnlyList<PowerBandOutcome> Bands { get; init; }

    /// <summary>The average score at each week, showing how little it drifts.</summary>
    internal required IReadOnlyList<WeeklyAverage> AverageByWeek { get; init; }

    /// <summary>The average score of the last team into the playoffs each season.</summary>
    internal required double CutLineScore { get; init; }

    /// <summary>
    /// The highest score that has ever missed out, and the lowest that has ever qualified —
    /// the range in which a season is genuinely undecided.
    /// </summary>
    internal required double HighestScoreMissed { get; init; }
    internal required double LowestScoreQualified { get; init; }

    /// <summary>
    /// How well the score told qualifiers from non-qualifiers, week by week. Early entries
    /// are typically near zero: a couple of games say very little.
    /// </summary>
    internal required IReadOnlyList<SeparationAtWeek> SeparationByWeek { get; init; }

    /// <summary>The separation at the week this report covers.</summary>
    internal SeparationAtWeek? SeparationNow =>
        SeparationByWeek.FirstOrDefault(s => s.Week == Week);

    /// <summary>
    /// True when the bands do not rise consistently with the score, which means the sample
    /// at this week is noise rather than signal and should not be read as a rate.
    /// </summary>
    internal bool BandsAreNoisy
    {
        get
        {
            var rates = Bands.Select(b => b.Rate).ToList();
            for (var i = 1; i < rates.Count; i++)
            {
                if (rates[i] < rates[i - 1] - 0.01)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Every power score the league has produced, any week, sorted.</summary>
    internal required IReadOnlyList<double> HistoricalScores { get; init; }

    /// <summary>The scores recorded at one week, for showing that week's range.</summary>
    internal required IReadOnlyDictionary<int, IReadOnlyList<double>> ScoresByWeek { get; init; }

    internal IReadOnlyList<double> ScoresAtWeek(int week) =>
        ScoresByWeek.TryGetValue(week, out var scores) ? scores : [];

    /// <summary>
    /// Where a score sits among all of them, from 0 to 1. This is what lets the report call
    /// an 85 exceptional rather than merely first: it measures the score against what the
    /// league has ever produced, not against the other eleven teams this week.
    /// </summary>
    internal double? PercentileFor(double score)
    {
        if (HistoricalScores.Count == 0)
        {
            return null;
        }

        var below = HistoricalScores.Count(s => s < score);
        var equal = HistoricalScores.Count(s => Math.Abs(s - score) < 0.0001);

        // Midpoint of the tied block, so an exact match lands in the middle of its peers
        // rather than being credited with beating them.
        return (below + equal / 2.0) / HistoricalScores.Count;
    }

    /// <summary>The highest score the league has ever produced.</summary>
    internal double HighestScoreSeen => HistoricalScores.Count == 0 ? 0 : HistoricalScores[^1];

    /// <summary>How the average score moved from the first week measured to the last.</summary>
    internal double SeasonDrift => AverageByWeek.Count < 2
        ? 0
        : AverageByWeek[^1].Mean - AverageByWeek[0].Mean;

    /// <summary>The historical qualifying rate for a score, or null if outside the sample.</summary>
    internal double? RateFor(double score) =>
        Bands.FirstOrDefault(b => b.Contains(score)) is { Total: > 0 } band ? band.Rate : null;

    internal PowerBandOutcome? BandFor(double score) => Bands.FirstOrDefault(b => b.Contains(score));
}

/// <summary>
/// Everything learned from previous seasons, all of it drawn from Sleeper.
/// </summary>
internal sealed record HistoryInsights
{
    internal required int SeasonsAnalyzed { get; init; }
    internal required int TeamSeasons { get; init; }
    internal required string SeasonRange { get; init; }

    internal required IReadOnlyList<WinsOutcome> ByWins { get; init; }
    internal required IReadOnlyList<PointsBandOutcome> ByPointsBand { get; init; }
    internal required IReadOnlyList<SeasonCutLine> CutLines { get; init; }
    internal required IReadOnlyList<ChampionProfile> Champions { get; init; }

    /// <summary>Fewest wins that has ever been enough to qualify.</summary>
    internal required int FewestWinsEverIn { get; init; }

    /// <summary>Most wins that has ever still missed out.</summary>
    internal required int MostWinsEverOut { get; init; }

    /// <summary>Wins from which every team in the sample has qualified.</summary>
    internal required int? WinsThatAlwaysQualify { get; init; }

    /// <summary>Times the league's highest scorer did not reach the playoffs.</summary>
    internal required int TopScorerMissed { get; init; }

    /// <summary>Times a team in the bottom half for points still reached the playoffs.</summary>
    internal required int LowScorerMadeIt { get; init; }

    /// <summary>
    /// What a power score has actually been worth, rebuilt from Sleeper at the same week
    /// as this report. Null when there is not enough history to calibrate against.
    /// </summary>
    internal PowerScoreCalibration? PowerCalibration { get; init; }

    /// <summary>
    /// The historical qualifying rate for a given win total, for putting a current team's
    /// record in context. Null when no season in the sample reached that many wins.
    /// </summary>
    internal double? QualifyingRateForWins(int wins) =>
        ByWins.FirstOrDefault(w => w.Wins == wins) is { Total: > 0 } match ? match.Rate : null;
}
