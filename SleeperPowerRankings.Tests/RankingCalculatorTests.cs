using SleeperPowerRankings.Analysis;
using SleeperPowerRankings.Domain;

namespace SleeperPowerRankings.Tests;

public class RankingCalculatorTests
{
    private static List<Team> Calculated(int currentWeek = 7)
    {
        var teams = TestLeague.Teams(currentWeek);
        RankingCalculator.Calculate(teams);
        return teams;
    }

    [Fact]
    public void Averages_CoverOnlyWeeksThatHaveBeenPlayed()
    {
        const int currentWeek = 5;
        var teams = Calculated(currentWeek);

        Assert.All(teams, team =>
        {
            var played = team.PlayedWeeks.ToList();
            Assert.Equal(currentWeek, played.Count);
            Assert.Equal(played.Average(w => w.StartersScore), team.AverageStarterScore, precision: 6);
        });
    }

    [Fact]
    public void PowerScore_MatchesTheEstablishedFormula()
    {
        var team = Calculated().First();

        var ratio = team.AverageBenchScore / team.AverageStarterScore;
        var expected = team.Wins * 0.6
                       + team.AverageStarterScore * 0.3
                       + team.AverageStarterScore * (1 + ratio) * 0.1;

        Assert.Equal(expected, team.PowerScore, precision: 6);
    }

    [Fact]
    public void PowerScore_CountsATieAsHalfAWin()
    {
        var withTie = new Team { RosterId = 1, OwnerId = "o", Wins = 3, Losses = 2, Ties = 1 };
        var withoutTie = new Team { RosterId = 2, OwnerId = "o", Wins = 3, Losses = 3, Ties = 0 };

        foreach (var team in new[] { withTie, withoutTie })
        {
            for (var week = 1; week <= 6; week++)
            {
                team.Weeks.Add(new Week
                {
                    WeekNumber = week,
                    OpponentRosterId = 99,
                    StartersScore = 120,
                    BenchScore = 40,
                    Played = true,
                });
            }
        }

        var teams = new List<Team> { withTie, withoutTie };
        RankingCalculator.Calculate(teams);

        Assert.Equal(0.3, withTie.PowerScore - withoutTie.PowerScore, precision: 6);
    }

    [Fact]
    public void StandardDeviation_IsPositiveEvenWhenEveryScoreIsIdentical()
    {
        // A zero spread would make the simulation deterministic for that team.
        var team = new Team { RosterId = 1, OwnerId = "o" };
        for (var week = 1; week <= 5; week++)
        {
            team.Weeks.Add(new Week
            {
                WeekNumber = week,
                OpponentRosterId = 2,
                StartersScore = 110,
                BenchScore = 30,
                Played = true,
            });
        }

        RankingCalculator.Calculate([team]);

        Assert.True(team.StarterScoreStdDev > 0);
    }

    [Fact]
    public void LineupEfficiency_IsStartersOverTotalRosterProduction()
    {
        var teams = Calculated();

        Assert.All(teams, team =>
        {
            var played = team.PlayedWeeks.ToList();
            var expected = played.Sum(w => w.StartersScore) / played.Sum(w => w.TotalScore);

            Assert.Equal(expected, team.LineupEfficiency, precision: 6);
            Assert.InRange(team.LineupEfficiency, 0, 1);
        });
    }

    [Fact]
    public void AllPlayRecords_CoverEveryOpponentInEveryPlayedWeek()
    {
        const int currentWeek = 6;
        var teams = Calculated(currentWeek);
        var expectedGames = currentWeek * (TestLeague.TeamCount - 1);

        Assert.All(teams, team => Assert.Equal(
            expectedGames,
            team.AllPlayWins + team.AllPlayLosses));
    }

    [Fact]
    public void AllPlayWins_TotalTheSameAsAllPlayLossesAcrossTheLeague()
    {
        var teams = Calculated();

        Assert.Equal(teams.Sum(t => t.AllPlayWins), teams.Sum(t => t.AllPlayLosses));
    }

    /// <summary>Builds a league where one team posts an outlier score and the rest are level.</summary>
    private static List<Team> OneOutlier(int weeksPlayed, double outlierScore, double othersScore)
    {
        var teams = Enumerable.Range(1, 4).Select(rosterId => new Team
        {
            RosterId = rosterId,
            OwnerId = $"o{rosterId}",
            Name = $"Team {rosterId}",
        }).ToList();

        foreach (var team in teams)
        {
            for (var week = 1; week <= weeksPlayed; week++)
            {
                team.Weeks.Add(new Week
                {
                    WeekNumber = week,
                    OpponentRosterId = team.RosterId == 1 ? 2 : 1,
                    StartersScore = team.RosterId == 1 ? outlierScore : othersScore,
                    BenchScore = 40,
                    Played = true,
                });
            }
        }

        RankingCalculator.Calculate(teams);
        return teams;
    }

    [Fact]
    public void ProjectedMean_AfterOneWeek_IsPulledHardTowardTheLeagueAverage()
    {
        // A single enormous week says more about variance than about the team, so the
        // projection must not take it at face value.
        var teams = OneOutlier(weeksPlayed: 1, outlierScore: 200, othersScore: 100);
        var outlier = teams[0];

        Assert.Equal(200, outlier.AverageStarterScore, precision: 6);
        Assert.True(
            outlier.ProjectedScoreMean < outlier.AverageStarterScore,
            "A one-game average should be regressed downward.");

        // League mean is (200 + 100*3) / 4 = 125; with a four-game prior the weight is 1/5.
        Assert.Equal(0.2 * 200 + 0.8 * 125, outlier.ProjectedScoreMean, precision: 6);
    }

    [Fact]
    public void ProjectedMean_ConvergesOnTheTeamsOwnAverageAsGamesAccumulate()
    {
        var early = OneOutlier(weeksPlayed: 1, outlierScore: 200, othersScore: 100)[0];
        var late = OneOutlier(weeksPlayed: 12, outlierScore: 200, othersScore: 100)[0];

        var earlyGap = Math.Abs(early.ProjectedScoreMean - early.AverageStarterScore);
        var lateGap = Math.Abs(late.ProjectedScoreMean - late.AverageStarterScore);

        Assert.True(lateGap < earlyGap, "More games should mean less regression.");
        Assert.True(lateGap < 20, $"After 12 games the gap was still {lateGap:0.0}.");
    }

    [Fact]
    public void ProjectedMean_NeverAltersTheDescriptiveColumns()
    {
        // Regression is a forecasting device; the reported averages and the power score
        // must still describe what actually happened.
        var teams = OneOutlier(weeksPlayed: 1, outlierScore: 200, othersScore: 100);

        Assert.Equal(200, teams[0].AverageStarterScore, precision: 6);
        Assert.Equal(100, teams[1].AverageStarterScore, precision: 6);

        var ratio = teams[0].AverageBenchScore / teams[0].AverageStarterScore;
        var expectedPower = teams[0].Wins * 0.6 + 200 * 0.3 + 200 * (1 + ratio) * 0.1;
        Assert.Equal(expectedPower, teams[0].PowerScore, precision: 6);
    }

    [Fact]
    public void ProjectedStdDev_WithASingleGame_UsesTheLeagueSpreadNotZero()
    {
        var teams = OneOutlier(weeksPlayed: 1, outlierScore: 200, othersScore: 100);

        // One game gives a team no measurable spread of its own.
        Assert.All(teams, team => Assert.True(team.ProjectedScoreStdDev > 0));

        // Level teams share the league's spread rather than each inventing one.
        Assert.Equal(teams[1].ProjectedScoreStdDev, teams[2].ProjectedScoreStdDev, precision: 6);
    }

    [Fact]
    public void PowerScoreZ_RestatesTheScoreAgainstTheLeagueAverage()
    {
        var teams = Calculated();

        // Centred on the league, so the standings sum to zero and order is preserved.
        Assert.Equal(0, teams.Average(t => t.PowerScoreZ), precision: 6);

        var byScore = teams.OrderByDescending(t => t.PowerScore).Select(t => t.PowerScoreZ).ToList();
        Assert.Equal(byScore.OrderByDescending(z => z), byScore);
    }

    [Fact]
    public void WinProbabilityVsAverage_OrdersWithTheTeamsAndCentresNearAnEvenChance()
    {
        var teams = Calculated();

        var byPower = teams.OrderByDescending(t => t.PowerScore)
            .Select(t => t.WinProbabilityVsAverage).ToList();
        Assert.Equal(byPower.OrderByDescending(p => p), byPower);

        Assert.All(teams, team => Assert.InRange(team.WinProbabilityVsAverage, 0, 1));

        // An average league is an even chance, so the middle of the table sits near 50%.
        Assert.Equal(0.5, teams.Average(t => t.WinProbabilityVsAverage), precision: 1);
    }

    [Fact]
    public void WinProbabilityVsAverage_IsFarMoreCompressedThanThePowerScore()
    {
        // The point of the metric: after one week the power score spreads teams wildly,
        // but almost nobody is genuinely far from average yet.
        var teams = OneOutlier(weeksPlayed: 1, outlierScore: 200, othersScore: 100);

        var powerSpread = teams.Max(t => t.PowerScore) - teams.Min(t => t.PowerScore);
        var strengthSpread =
            teams.Max(t => t.WinProbabilityVsAverage) - teams.Min(t => t.WinProbabilityVsAverage);

        Assert.True(powerSpread > 20, $"Power scores spread only {powerSpread:0.0}.");
        Assert.True(
            strengthSpread < 0.45,
            $"A single week should not make anyone dominant, but the spread was {strengthSpread:P0}.");
    }

    [Fact]
    public void PowerScoreZ_IsZeroForEveryoneWhenNobodyHasPlayed()
    {
        var teams = TestLeague.Teams(currentWeek: 0);
        RankingCalculator.Calculate(teams);

        Assert.All(teams, team => Assert.Equal(0, team.PowerScoreZ));
    }

    [Fact]
    public void Teams_WithNoPlayedWeeks_DoNotProduceNaN()
    {
        var teams = TestLeague.Teams(currentWeek: 0);
        RankingCalculator.Calculate(teams);

        Assert.All(teams, team =>
        {
            Assert.Equal(0, team.PowerScore);
            Assert.False(double.IsNaN(team.AverageStarterScore));
            Assert.False(double.IsNaN(team.LineupEfficiency));
        });
    }
}
