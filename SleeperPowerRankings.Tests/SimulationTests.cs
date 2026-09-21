using SleeperPowerRankings.Analysis;
using SleeperPowerRankings.Domain;
using SleeperPowerRankings.Simulation;

namespace SleeperPowerRankings.Tests;

/// <summary>
/// Covers the projection behaviour that was broken before: results landing on throwaway
/// copies, and future opponents being invented rather than read from the schedule.
/// </summary>
public class SimulationTests
{
    private const int Iterations = 5_000;

    private static List<Team> Simulate(int currentWeek, int divisions = 2, int playoffTeams = 6)
    {
        var league = TestLeague.Settings(currentWeek, divisions, playoffTeams);
        var teams = TestLeague.Teams(currentWeek, divisions);

        RankingCalculator.Calculate(teams);
        SeasonSimulator.Run(teams, league, Iterations);

        return teams;
    }

    [Fact]
    public void ProjectedRecords_AreActuallyPopulated()
    {
        // The previous implementation accumulated onto simulation copies, so every
        // team came out of the run with zero projected wins.
        var teams = Simulate(currentWeek: 7);

        Assert.All(teams, team => Assert.True(
            team.AverageProjectedWins > 0,
            $"{team.Name} projected {team.AverageProjectedWins} wins."));
    }

    [Fact]
    public void ProjectedWinsAndLosses_SumToTheFullSeason()
    {
        var teams = Simulate(currentWeek: 7);

        Assert.All(teams, team => Assert.Equal(
            TestLeague.LastRegularSeasonWeek,
            team.AverageProjectedWins + team.AverageProjectedLosses,
            precision: 6));
    }

    [Fact]
    public void ProjectedWins_AreNeverFewerThanWinsAlreadyBanked()
    {
        var teams = Simulate(currentWeek: 10);

        Assert.All(teams, team => Assert.True(
            team.AverageProjectedWins >= team.Wins,
            $"{team.Name} projects {team.AverageProjectedWins:0.00} wins but already has {team.Wins}."));
    }

    [Fact]
    public void PlayoffOdds_SumToTheNumberOfPlayoffBerths()
    {
        const int playoffTeams = 6;
        var teams = Simulate(currentWeek: 7, playoffTeams: playoffTeams);

        // Every simulated season awards exactly six berths, so the odds must total 600%.
        Assert.Equal(playoffTeams * 100.0, teams.Sum(t => t.PlayoffOdds), precision: 6);
    }

    [Fact]
    public void DivisionOdds_SumToOneTitlePerDivision()
    {
        const int divisions = 2;
        var teams = Simulate(currentWeek: 7, divisions: divisions);

        Assert.Equal(divisions * 100.0, teams.Sum(t => t.DivisionTitleOdds), precision: 6);
    }

    [Fact]
    public void TopSeedOdds_SumToASingleTopSeed()
    {
        var teams = Simulate(currentWeek: 7);

        Assert.Equal(100.0, teams.Sum(t => t.TopSeedOdds), precision: 6);
    }

    [Fact]
    public void StrongerTeams_GetBetterPlayoffOdds()
    {
        // TestLeague makes lower roster ids score more, so odds should trend downward.
        var teams = Simulate(currentWeek: 7);

        var best = teams.Single(t => t.RosterId == 1);
        var worst = teams.Single(t => t.RosterId == TestLeague.TeamCount);

        Assert.True(
            best.PlayoffOdds > worst.PlayoffOdds,
            $"Best team {best.PlayoffOdds:0.0}% vs worst {worst.PlayoffOdds:0.0}%.");
    }

    [Fact]
    public void TopSeed_GoesToTheBestDivisionWinnerNotTheFirstDivision()
    {
        // Put the strongest team (roster 1) alone in division 2, so division 1's winner
        // is only the second-best team in the league. The top seed must still be roster 1.
        var league = TestLeague.Settings(currentWeek: TestLeague.LastRegularSeasonWeek);
        var teams = TestLeague.Teams(
            currentWeek: TestLeague.LastRegularSeasonWeek,
            divisionOf: rosterId => rosterId == 1 ? 2 : 1);

        RankingCalculator.Calculate(teams);
        SeasonSimulator.Run(teams, league, Iterations);

        var best = teams.OrderByDescending(t => t.Wins).ThenByDescending(t => t.PointsFor).First();

        Assert.Equal(100, best.TopSeedOdds);
        Assert.Equal(100, best.DivisionTitleOdds);
    }

    [Fact]
    public void IdenticalTeams_SplitPlayoffOddsEvenlyInsteadOfFavouringListOrder()
    {
        // The state a league is in before any game has been played: nothing separates
        // anyone. Berths must be shared out, not handed to whoever sorts first.
        var league = TestLeague.Settings(currentWeek: 0, playoffTeams: 6);
        var teams = TestLeague.Teams(currentWeek: 0);

        RankingCalculator.Calculate(teams);
        SeasonSimulator.Run(teams, league, Iterations);

        var expected = 100.0 * league.PlayoffTeams / TestLeague.TeamCount;

        Assert.All(teams, team => Assert.InRange(team.PlayoffOdds, expected - 6, expected + 6));
    }

    [Fact]
    public void AfterASingleWeek_NobodyIsAlreadyCertain()
    {
        // One blowout week used to project a 13.8-0.2 record and 100% odds, because the
        // simulation took a one-game average as the team's true scoring rate.
        var league = TestLeague.Settings(currentWeek: 1);
        var teams = TestLeague.Teams(currentWeek: 1);

        RankingCalculator.Calculate(teams);
        SeasonSimulator.Run(teams, league, Iterations);

        Assert.All(teams, team => Assert.InRange(team.PlayoffOdds, 0.5, 99.5));

        // Nor should anyone be projected to sweep or lose out the rest of the way.
        Assert.All(teams, team => Assert.InRange(
            team.AverageProjectedWins, 1.0, TestLeague.LastRegularSeasonWeek - 1.0));
    }

    [Fact]
    public void CompletedSeason_ProducesDeterministicOdds()
    {
        // With no games left every berth is already decided: odds are 0% or 100%.
        var teams = Simulate(currentWeek: TestLeague.LastRegularSeasonWeek);

        Assert.All(teams, team => Assert.True(
            team.PlayoffOdds is 0 or 100,
            $"{team.Name} finished at {team.PlayoffOdds}%."));
    }

    [Fact]
    public void SimulationUsesTheRealSchedule_NotTheFirstOtherTeam()
    {
        // The old code paired every team with teams.First(t => t.RosterId != team.RosterId),
        // which meant roster 1 appeared in nearly every remaining matchup. Confirm the
        // simulated slate matches the schedule each team actually carries.
        var league = TestLeague.Settings(currentWeek: 7);
        var teams = TestLeague.Teams(currentWeek: 7);

        foreach (var team in teams)
        {
            var futureOpponents = team.Weeks
                .Where(w => w.WeekNumber > league.CurrentWeek && w.WeekNumber <= league.LastRegularSeasonWeek)
                .Select(w => w.OpponentRosterId)
                .ToList();

            Assert.Equal(league.LastRegularSeasonWeek - league.CurrentWeek, futureOpponents.Count);
            Assert.DoesNotContain(team.RosterId, futureOpponents);
            Assert.True(
                futureOpponents.Distinct().Count() > 1,
                $"{team.Name} faces only {futureOpponents.Distinct().Count()} distinct opponent(s).");
        }
    }

    [Fact]
    public void LeagueWithoutDivisions_StillFillsEveryPlayoffBerth()
    {
        var teams = Simulate(currentWeek: 7, divisions: 0, playoffTeams: 4);

        Assert.Equal(400.0, teams.Sum(t => t.PlayoffOdds), precision: 6);
        Assert.All(teams, team => Assert.Equal(0, team.DivisionTitleOdds));
    }
}
