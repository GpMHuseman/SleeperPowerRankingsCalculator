using System.Net;
using System.Text;
using SleeperPowerRankings.Domain;
using SleeperPowerRankings.Sleeper;

namespace SleeperPowerRankings.Tests;

/// <summary>
/// Exercises the loader against canned Sleeper payloads, covering the parsing bugs
/// in the previous version: fractional points added as whole points, and bench totals
/// that leaked between rosters.
/// </summary>
public class LeagueLoaderTests
{
    private const string LeagueJson = """
        {
          "league_id": "123",
          "name": "Test League",
          "season": "2025",
          "total_rosters": 2,
          "settings": { "playoff_week_start": 15, "playoff_teams": 4, "divisions": 2, "leg": 3 }
        }
        """;

    private const string RostersJson = """
        [
          { "roster_id": 1, "owner_id": "u1",
            "settings": { "wins": 2, "losses": 1, "ties": 0, "fpts": 350, "fpts_decimal": 45,
                          "fpts_against": 300, "fpts_against_decimal": 5, "division": 1 } },
          { "roster_id": 2, "owner_id": "u2",
            "settings": { "wins": 1, "losses": 2, "ties": 0, "fpts": 320, "fpts_decimal": 0,
                          "fpts_against": 330, "fpts_against_decimal": 90, "division": 2 } }
        ]
        """;

    private const string UsersJson = """
        [
          { "user_id": "u1", "display_name": "alice", "metadata": { "team_name": "Alice FC" } },
          { "user_id": "u2", "display_name": "bob", "metadata": {} }
        ]
        """;

    /// <summary>Week 1: both rosters scored. Roster 1 has two bench players worth 12.5 total.</summary>
    private const string Week1Json = """
        [
          { "roster_id": 1, "matchup_id": 1, "points": 100.5,
            "starters": ["p1", "p2", "0"],
            "players_points": { "p1": 60.5, "p2": 40.0, "p3": 10.0, "p4": 2.5 } },
          { "roster_id": 2, "matchup_id": 1, "points": 90.0,
            "starters": ["p5"],
            "players_points": { "p5": 90.0, "p6": 7.0 } }
        ]
        """;

    /// <summary>A future week: the schedule exists but nothing has been scored.</summary>
    private const string FutureWeekJson = """
        [
          { "roster_id": 1, "matchup_id": 4, "points": 0, "starters": [], "players_points": null },
          { "roster_id": 2, "matchup_id": 4, "points": 0, "starters": [], "players_points": null }
        ]
        """;

    private static LeagueLoader BuildLoader() => new(new SleeperClient(new HttpClient(new StubHandler())));

    [Fact]
    public async Task Settings_ComeFromTheApiRatherThanHardCodedConstants()
    {
        var league = await BuildLoader().LoadSettingsAsync("123", requestedWeek: null, CancellationToken.None);

        Assert.Equal("Test League", league.Name);
        Assert.Equal(2025, league.Season);
        Assert.Equal("2025-2026", league.SeasonLabel);

        // playoff_week_start is 15, so the regular season runs through week 14.
        Assert.Equal(14, league.LastRegularSeasonWeek);
        Assert.Equal(4, league.PlayoffTeams);
        Assert.Equal(2, league.DivisionCount);
        Assert.Equal(2, league.TeamCount);

        // Falls back to the league's own current-week counter.
        Assert.Equal(3, league.CurrentWeek);
    }

    [Fact]
    public async Task CompletedWeeks_ComeFromFinalisedRecordsNotTheWeekCounter()
    {
        // The stub league reports leg 3, but its rosters have played three games (2-1 / 1-2).
        var league = await BuildLoader().LoadSettingsAsync("123", requestedWeek: null, CancellationToken.None);

        Assert.Equal(3, league.CompletedWeeks);
        Assert.Equal(3, league.CurrentWeek);
    }

    [Fact]
    public async Task AWeekStillBeingPlayed_IsNotCountedAsCompleted()
    {
        // Every roster is 0-0, so nothing is final even though leg says week 1 and the
        // matchup feed already carries points. This is the state a league is in mid-week.
        var loader = new LeagueLoader(new SleeperClient(new HttpClient(new StubHandler(recordsSettled: false))));

        var league = await loader.LoadSettingsAsync("123", requestedWeek: null, CancellationToken.None);
        Assert.Equal(0, league.CompletedWeeks);

        var teams = await loader.LoadTeamsAsync(league, CancellationToken.None);

        // Partial scores must not reach the averages.
        Assert.All(teams, team => Assert.Empty(team.PlayedWeeks));
    }

    [Fact]
    public async Task RequestingAWeekBeyondWhatIsFinal_IgnoresTheUnfinishedWeeks()
    {
        var loader = BuildLoader();
        var league = await loader.LoadSettingsAsync("123", requestedWeek: 10, CancellationToken.None);

        // The user asked for week 10, but only week 1 has scores in the stub.
        var teams = await loader.LoadTeamsAsync(league, CancellationToken.None);

        Assert.Equal(10, league.CurrentWeek);
        Assert.All(teams, team => Assert.All(team.PlayedWeeks, w => Assert.True(w.WeekNumber <= 3)));
    }

    [Fact]
    public async Task Settings_ClampARequestedWeekToTheRegularSeason()
    {
        var loader = BuildLoader();

        var beyond = await loader.LoadSettingsAsync("123", requestedWeek: 99, CancellationToken.None);
        Assert.Equal(14, beyond.CurrentWeek);

        var below = await loader.LoadSettingsAsync("123", requestedWeek: 0, CancellationToken.None);
        Assert.Equal(1, below.CurrentWeek);
    }

    [Fact]
    public async Task PointsFor_TreatsFptsDecimalAsHundredths()
    {
        var teams = await LoadTeamsAsync();

        // fpts 350 + fpts_decimal 45 is 350.45, not 395.
        Assert.Equal(350.45, teams.Single(t => t.RosterId == 1).PointsFor, precision: 6);
        Assert.Equal(330.90, teams.Single(t => t.RosterId == 2).PointsAgainst, precision: 6);
    }

    [Fact]
    public async Task BenchScore_CountsOnlyThatRostersNonStarters()
    {
        var teams = await LoadTeamsAsync();

        var week1 = teams.Single(t => t.RosterId == 1).Weeks.Single(w => w.WeekNumber == 1);
        var week1Other = teams.Single(t => t.RosterId == 2).Weeks.Single(w => w.WeekNumber == 1);

        // Roster 1's bench is p3 (10.0) + p4 (2.5); "0" is an empty slot, not a player.
        Assert.Equal(12.5, week1.BenchScore, precision: 6);
        Assert.Equal(100.5, week1.StartersScore, precision: 6);

        // Roster 2's bench must not include roster 1's players.
        Assert.Equal(7.0, week1Other.BenchScore, precision: 6);
    }

    [Fact]
    public async Task Opponents_AreReadFromMatchupIdsForPlayedAndFutureWeeks()
    {
        var teams = await LoadTeamsAsync();
        var team1 = teams.Single(t => t.RosterId == 1);

        Assert.All(team1.Weeks, week => Assert.Equal(2, week.OpponentRosterId));
        Assert.Equal(14, team1.Weeks.Count);
    }

    [Fact]
    public async Task FutureWeeks_AreScheduledButNotMarkedPlayed()
    {
        var teams = await LoadTeamsAsync();
        var team1 = teams.Single(t => t.RosterId == 1);

        Assert.True(team1.Weeks.Single(w => w.WeekNumber == 1).Played);
        Assert.False(team1.Weeks.Single(w => w.WeekNumber == 9).Played);

        // Only week 1 has scores in the stub.
        Assert.Single(team1.PlayedWeeks);
    }

    [Fact]
    public async Task TeamName_FallsBackToTheManagerWhenUnset()
    {
        var teams = await LoadTeamsAsync();

        Assert.Equal("Alice FC", teams.Single(t => t.RosterId == 1).Name);
        Assert.Equal("bob", teams.Single(t => t.RosterId == 2).Name);
        Assert.Equal("bob", teams.Single(t => t.RosterId == 2).Manager);
    }

    [Fact]
    public async Task Reconcile_RecoversDivisionCountWhenTheLeagueSettingsOmitIt()
    {
        var teams = await LoadTeamsAsync();

        // A league that reports no divisions but whose rosters are numbered 1 and 2.
        var league = TestLeague.Settings(currentWeek: 1, divisions: 0) with { TeamCount = 0 };
        var reconciled = LeagueLoader.Reconcile(league, teams);

        Assert.Equal(2, reconciled.DivisionCount);
        Assert.Equal(teams.Count, reconciled.TeamCount);
    }

    [Fact]
    public void Reconcile_LeavesAGenuinelyDivisionlessLeagueAlone()
    {
        // Rosters in a league without divisions report division 0.
        var teams = TestLeague.Teams(currentWeek: 1, divisions: 0);
        var league = TestLeague.Settings(currentWeek: 1, divisions: 0);

        Assert.Equal(0, LeagueLoader.Reconcile(league, teams).DivisionCount);
    }

    [Fact]
    public void LoadDefaults_NeverThrows_SoAUiCanCallItUnguarded()
    {
        // Deliberately makes no claim about the values: league.local.json is git-ignored,
        // so it is present on the machine that wrote it and absent on a fresh clone, and
        // this has to hold either way. The contract is only that it returns something.
        var defaults = PowerRankings.LoadDefaults();

        Assert.NotNull(defaults);

        // Blank entries are normalised away, so a value that survives is usable as-is.
        if (defaults.LeagueId is not null)
        {
            Assert.NotEmpty(defaults.LeagueId);
            Assert.Equal(defaults.LeagueId.Trim(), defaults.LeagueId);
        }
    }

    [Fact]
    public async Task MissingLeague_ReportsAUsableMessage()
    {
        var loader = new LeagueLoader(new SleeperClient(new HttpClient(new StubHandler(leagueFound: false))));

        var ex = await Assert.ThrowsAsync<SleeperApiException>(
            () => loader.LoadSettingsAsync("nope", null, CancellationToken.None));

        Assert.Contains("league ID", ex.Message);
    }

    private static async Task<List<Team>> LoadTeamsAsync()
    {
        var loader = BuildLoader();
        var league = await loader.LoadSettingsAsync("123", requestedWeek: 1, CancellationToken.None);
        return await loader.LoadTeamsAsync(league, CancellationToken.None);
    }

    /// <summary>Rosters mid-week: points are flowing in but no record has moved yet.</summary>
    private const string UnsettledRostersJson = """
        [
          { "roster_id": 1, "owner_id": "u1",
            "settings": { "wins": 0, "losses": 0, "ties": 0, "fpts": 0, "fpts_decimal": 0,
                          "fpts_against": 0, "fpts_against_decimal": 0, "division": 1 } },
          { "roster_id": 2, "owner_id": "u2",
            "settings": { "wins": 0, "losses": 0, "ties": 0, "fpts": 0, "fpts_decimal": 0,
                          "fpts_against": 0, "fpts_against_decimal": 0, "division": 2 } }
        ]
        """;

    /// <summary>Serves the canned payloads above in place of the live Sleeper API.</summary>
    private sealed class StubHandler(bool leagueFound = true, bool recordsSettled = true) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;

            if (path.Contains("/rosters"))
            {
                return Task.FromResult(Json(recordsSettled ? RostersJson : UnsettledRostersJson));
            }

            if (path.Contains("/users"))
            {
                return Task.FromResult(Json(UsersJson));
            }

            if (path.Contains("/matchups/"))
            {
                var week = int.Parse(path[(path.LastIndexOf('/') + 1)..]);
                return Task.FromResult(Json(week == 1 ? Week1Json : FutureWeekJson));
            }

            return Task.FromResult(leagueFound
                ? Json(LeagueJson)
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
    }
}
