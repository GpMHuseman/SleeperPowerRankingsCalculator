using SleeperPowerRankings.Analysis;
using SleeperPowerRankings.History;

namespace SleeperPowerRankings.Tests;

/// <summary>
/// Covers reading the power score's <em>value</em> rather than just the order it produces:
/// the shared formula, standardising a score, and calibrating it against past seasons.
/// </summary>
public class PowerScoreValueTests
{
    [Fact]
    public void Formula_ReproducesARealArchivedScore()
    {
        // shaunwade3, week 14 of 2025-2026, straight off the archived workbook:
        // 9-5, average starters 115.54142788478306, average bench 44.807142857142864,
        // recorded power score 56.097.
        var score = PowerScoreFormula.Calculate(
            wins: 9, ties: 0,
            averageStarterScore: 115.54142788478306,
            averageBenchScore: 44.807142857142864);

        Assert.Equal(56.097, score, precision: 3);
    }

    [Fact]
    public void Formula_CountsATieAsHalfAWin()
    {
        var withTie = PowerScoreFormula.Calculate(3, 1, 120, 40);
        var withoutTie = PowerScoreFormula.Calculate(3, 0, 120, 40);

        Assert.Equal(0.3, withTie - withoutTie, precision: 6);
    }

    [Fact]
    public void Formula_WithNoScoring_IsZeroRatherThanInfinite()
    {
        Assert.Equal(0, PowerScoreFormula.Calculate(0, 0, 0, 0));
    }

    [Theory]
    [InlineData(0.0, 0.5)]
    [InlineData(1.0, 0.8413)]
    [InlineData(-1.0, 0.1587)]
    [InlineData(1.96, 0.9750)]
    public void NormalCdf_MatchesTheKnownValues(double z, double expected)
    {
        Assert.Equal(expected, Statistics.NormalCdf(z), precision: 3);
    }

    [Fact]
    public void WinProbability_IsAnEvenChanceBetweenIdenticalTeams()
    {
        Assert.Equal(0.5, Statistics.WinProbability(110, 25, 110, 25), precision: 6);
    }

    [Fact]
    public void WinProbability_TreatsAScoringLeadAsWorthLessWhenScoresSwingMore()
    {
        // The same twenty-point edge is far less decisive in a high-variance league.
        var steady = Statistics.WinProbability(130, 10, 110, 10);
        var swingy = Statistics.WinProbability(130, 40, 110, 40);

        Assert.True(steady > swingy);
        Assert.InRange(swingy, 0.5, steady);
    }

    [Fact]
    public void WinProbability_NeverLeavesTheZeroToOneRange()
    {
        Assert.InRange(Statistics.WinProbability(500, 5, 50, 5), 0, 1);
        Assert.InRange(Statistics.WinProbability(50, 5, 500, 5), 0, 1);
    }

    [Fact]
    public void WinProbability_WithNoSpread_ComesDownToWhoScoresMore()
    {
        Assert.Equal(1, Statistics.WinProbability(120, 0, 100, 0));
        Assert.Equal(0, Statistics.WinProbability(100, 0, 120, 0));
        Assert.Equal(0.5, Statistics.WinProbability(100, 0, 100, 0));
    }

    [Theory]
    // A score is rated against what the league has actually posted at the same week, so a
    // number it has hardly ever produced reads as exceptional rather than merely first.
    [InlineData(1.00, "Exceptional")]
    [InlineData(0.93, "Elite")]
    [InlineData(0.75, "Strong")]
    [InlineData(0.50, "Solid")]
    [InlineData(0.30, "Below par")]
    [InlineData(0.15, "Poor")]
    [InlineData(0.02, "Dire")]
    public void QualityLabel_DescribesWhereAScoreSitsInTheLeaguesHistory(
        double percentile, string expected)
    {
        Assert.Equal(expected, Reporting.QualityLabel.FromPercentile(percentile).Label);
    }

    [Fact]
    public void QualityLabel_WithoutHistory_FallsBackToPlaceInTheCurrentTable()
    {
        var top = Reporting.QualityLabel.FromLeagueRank(rank: 1, teams: 12);
        var bottom = Reporting.QualityLabel.FromLeagueRank(rank: 12, teams: 12);

        Assert.Equal("Exceptional", top.Label);
        Assert.Equal("1st of 12 this week", top.Detail);
        Assert.Equal("Dire", bottom.Label);
    }

    [Fact]
    public void PercentileFor_PlacesAScoreAgainstWhatTheLeagueHasPosted()
    {
        var calibration = CalibrateSample(i => i >= 20);

        // The sample runs from 40 to 79, so these sit at the extremes and the middle.
        Assert.Equal(1.0, calibration.PercentileFor(200)!.Value, precision: 2);
        Assert.Equal(0.0, calibration.PercentileFor(0)!.Value, precision: 2);
        Assert.InRange(calibration.PercentileFor(60)!.Value, 0.4, 0.6);
    }

    [Fact]
    public void PercentileFor_PutsATiedScoreAmongItsPeersRatherThanAboveThem()
    {
        var calibration = CalibrateSample(i => i >= 20);

        // 40 is the lowest score in the sample; matching it should not count as beating it.
        Assert.InRange(calibration.PercentileFor(40)!.Value, 0, 0.05);
    }

    private static List<ReconstructedTeam> Rebuilt(params (double Score, bool MadePlayoffs)[] teams) =>
        teams.Select((t, i) => new ReconstructedTeam(
            2020 + i % 3, 14, $"mgr{i}", t.Score, 7, 1400, t.MadePlayoffs, false)).ToList();

    [Fact]
    public void Standardise_CentresOnZeroWithUnitSpread()
    {
        var teams = Rebuilt((40, false), (50, false), (60, true), (70, true));

        PowerScoreReconstructor.Standardise(teams);

        Assert.Equal(0, teams.Average(t => t.ZScore), precision: 6);

        // The sample standard deviation of the z-scores is 1 by construction.
        var mean = teams.Average(t => t.ZScore);
        var variance = teams.Sum(t => (t.ZScore - mean) * (t.ZScore - mean)) / (teams.Count - 1);
        Assert.Equal(1, Math.Sqrt(variance), precision: 6);
    }

    [Fact]
    public void Standardise_MakesTwoDifferentlyScaledSeasonsComparable()
    {
        // The same shape of season at two scoring levels — week 4 numbers and week 14 ones.
        var early = Rebuilt((20, false), (25, false), (30, true), (35, true));
        var late = Rebuilt((48, false), (52, false), (56, true), (60, true));

        PowerScoreReconstructor.Standardise(early);
        PowerScoreReconstructor.Standardise(late);

        // Raw scores share nothing; standardised, the best team sits in the same place.
        Assert.Equal(
            early.Max(t => t.ZScore),
            late.Max(t => t.ZScore),
            precision: 6);
    }

    [Fact]
    public void Standardise_WithIdenticalScores_LeavesEveryoneAtZero()
    {
        var teams = Rebuilt((50, true), (50, false), (50, true));

        PowerScoreReconstructor.Standardise(teams);

        Assert.All(teams, t => Assert.Equal(0, t.ZScore));
    }

    [Fact]
    public void Separation_IsTheGapBetweenAboveAndBelowAverageQualifyingRates()
    {
        var teams = Rebuilt(
            (70, true), (65, true), (60, true), (55, false),
            (45, false), (40, false), (35, false), (30, true));

        PowerScoreReconstructor.Standardise(teams);
        var separation = PowerCalibrator.Separation(teams, week: 6);

        Assert.Equal(6, separation.Week);
        Assert.Equal(8, separation.Sample);

        // Three of four above average qualified; one of four below did.
        Assert.Equal(0.75, separation.AboveAverageRate, precision: 6);
        Assert.Equal(0.25, separation.BelowAverageRate, precision: 6);
        Assert.Equal(0.5, separation.Separation, precision: 6);
    }

    [Fact]
    public void Calibrate_RefusesToQuoteRatesFromATinySample()
    {
        var teams = Rebuilt((60, true), (40, false));
        PowerScoreReconstructor.Standardise(teams);

        Assert.Null(PowerCalibrator.Calibrate(
            teams, week: 6, seasons: 1, separationByWeek: [], averageByWeek: []));
    }

    /// <summary>
    /// Forty teams ordered worst to best by score, with <paramref name="qualified"/> saying
    /// which of them reached the playoffs.
    /// </summary>
    private static PowerScoreCalibration CalibrateSample(Func<int, bool> qualified)
    {
        var teams = Enumerable.Range(0, 40)
            .Select(i => new ReconstructedTeam(
                2020 + i % 5, 14, $"mgr{i}", 40 + i, 7, 1400, qualified(i), false))
            .ToList();

        PowerScoreReconstructor.Standardise(teams);
        return PowerCalibrator.Calibrate(
            teams, week: 14, seasons: 5, separationByWeek: [], averageByWeek: [])!;
    }

    [Fact]
    public void Calibrate_ProducesRisingRatesWhenTheScoreActuallySeparatesTeams()
    {
        var calibration = CalibrateSample(i => i >= 20);

        Assert.NotNull(calibration);
        Assert.False(calibration.BandsAreNoisy);

        var rates = calibration.Bands.Select(b => b.Rate).ToList();
        Assert.Equal(rates.OrderBy(r => r), rates);
    }

    [Fact]
    public void BandsAreNoisy_FlagsASampleWhoseRatesDoNotRiseWithTheScore()
    {
        // The week-1 situation: a couple of games tell you almost nothing, so the weakest
        // band can come out ahead of the one above it. Here the lowest-scoring teams all
        // qualified and the next group all missed, exactly the dip seen in the real data.
        var calibration = CalibrateSample(i => i < 7 || i >= 32);

        Assert.True(calibration.BandsAreNoisy);
    }

    [Fact]
    public void Calibrate_RecordsTheRangeInWhichASeasonIsStillOpen()
    {
        // Scores 40..79, with 60 and up qualifying.
        var calibration = CalibrateSample(i => i >= 20);

        Assert.Equal(60, calibration.LowestScoreQualified, precision: 6);
        Assert.Equal(59, calibration.HighestScoreMissed, precision: 6);
        Assert.InRange(calibration.CutLineScore, 40, 79);
    }

    [Fact]
    public void Bands_AreReportedAsScoreRangesAndCoverTheWholeLine()
    {
        var calibration = CalibrateSample(i => i >= 20);

        // Every score lands in exactly one band, however extreme.
        foreach (var score in new[] { -100.0, 0.0, 55.0, 1000.0 })
        {
            Assert.Single(calibration.Bands.Where(b => b.Contains(score)));
        }

        // The labels read as scores, not as statistics.
        Assert.Contains(calibration.Bands, b => b.Label.Contains("and up"));
        Assert.Contains(calibration.Bands, b => b.Label.StartsWith("Below"));
    }

    [Fact]
    public void RateFor_RisesWithTheScore()
    {
        var calibration = CalibrateSample(i => i >= 20);

        var low = calibration.RateFor(42)!.Value;
        var high = calibration.RateFor(78)!.Value;

        Assert.True(high > low, $"Expected a higher rate at 78 than at 42, got {high} and {low}.");
    }

    [Fact]
    public void SeasonDrift_ReportsHowFarTheAverageMovesAcrossASeason()
    {
        var calibration = PowerCalibrator.Calibrate(
            Enumerable.Range(0, 40)
                .Select(i => new ReconstructedTeam(2020 + i % 5, 14, $"mgr{i}", 40 + i, 7, 1400, i >= 20, false))
                .ToList(),
            week: 14,
            seasons: 5,
            separationByWeek: [],
            averageByWeek: [new WeeklyAverage(1, 48.3, 60), new WeeklyAverage(14, 52.0, 60)])!;

        Assert.Equal(3.7, calibration.SeasonDrift, precision: 6);
    }
}
