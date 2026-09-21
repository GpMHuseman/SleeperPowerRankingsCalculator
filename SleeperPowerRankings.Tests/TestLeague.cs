using SleeperPowerRankings.Domain;

namespace SleeperPowerRankings.Tests;

/// <summary>
/// Builds a synthetic league with a real round-robin schedule so the analysis and
/// simulation can be exercised without touching the Sleeper API.
/// </summary>
internal static class TestLeague
{
    internal const int TeamCount = 12;
    internal const int LastRegularSeasonWeek = 14;

    internal static LeagueSettings Settings(int currentWeek, int divisions = 2, int playoffTeams = 6) => new()
    {
        LeagueId = "test",
        Name = "Test League",
        Season = 2025,
        CurrentWeek = currentWeek,
        CompletedWeeks = currentWeek,
        LastRegularSeasonWeek = LastRegularSeasonWeek,
        PlayoffTeams = playoffTeams,
        DivisionCount = divisions,
        TeamCount = TeamCount,
    };

    /// <summary>
    /// Creates teams whose average scores differ predictably (team 1 is strongest),
    /// with every week of the season scheduled and weeks up to <paramref name="currentWeek"/> scored.
    /// </summary>
    /// <param name="divisionOf">
    /// Overrides which division a roster belongs to. Lets a test put the strongest team
    /// somewhere other than division 1.
    /// </param>
    internal static List<Team> Teams(int currentWeek, int divisions = 2, Func<int, int>? divisionOf = null)
    {
        var teams = Enumerable.Range(1, TeamCount)
            .Select(rosterId => new Team
            {
                RosterId = rosterId,
                OwnerId = $"owner-{rosterId}",
                Division = divisions > 0 ? divisionOf?.Invoke(rosterId) ?? (rosterId - 1) % divisions + 1 : 0,
                Wins = 0,
                Losses = 0,
                Ties = 0,
                PointsFor = 0,
                PointsAgainst = 0,
                Name = $"Team {rosterId}",
                Manager = $"manager{rosterId}",
            })
            .ToList();

        var byRoster = teams.ToDictionary(t => t.RosterId);

        for (var week = 1; week <= LastRegularSeasonWeek; week++)
        {
            foreach (var (rosterA, rosterB) in RoundRobinPairs(week))
            {
                var played = week <= currentWeek;
                AddWeek(byRoster[rosterA], week, rosterB, played);
                AddWeek(byRoster[rosterB], week, rosterA, played);
            }
        }

        // Recompute the wins/losses that the API would normally have supplied.
        return ApplyResults(teams, currentWeek);
    }

    private static void AddWeek(Team team, int week, int opponentRosterId, bool played)
    {
        // A lower roster id scores more, with a mild week-to-week wobble.
        var baseScore = 140 - team.RosterId * 3;
        var wobble = (week * 7 + team.RosterId * 13) % 11 - 5;

        team.Weeks.Add(new Week
        {
            WeekNumber = week,
            OpponentRosterId = opponentRosterId,
            StartersScore = played ? baseScore + wobble : 0,
            BenchScore = played ? 40 + team.RosterId : 0,
            Played = played,
        });
    }

    /// <summary>Rebuilds each team with the win/loss record implied by its scored weeks.</summary>
    private static List<Team> ApplyResults(List<Team> teams, int currentWeek)
    {
        var byRoster = teams.ToDictionary(t => t.RosterId);

        return teams.Select(team =>
        {
            var wins = 0;
            var losses = 0;
            var pointsFor = 0.0;

            foreach (var week in team.Weeks.Where(w => w.Played))
            {
                pointsFor += week.StartersScore;

                var opponentScore = byRoster[week.OpponentRosterId!.Value]
                    .Weeks.First(w => w.WeekNumber == week.WeekNumber).StartersScore;

                if (week.StartersScore > opponentScore)
                {
                    wins++;
                }
                else
                {
                    losses++;
                }
            }

            var rebuilt = new Team
            {
                RosterId = team.RosterId,
                OwnerId = team.OwnerId,
                Division = team.Division,
                Wins = wins,
                Losses = losses,
                Ties = 0,
                PointsFor = pointsFor,
                PointsAgainst = 0,
                Name = team.Name,
                Manager = team.Manager,
            };

            rebuilt.Weeks.AddRange(team.Weeks);
            return rebuilt;
        }).ToList();
    }

    /// <summary>Standard circle-method round robin, so every week pairs all twelve teams exactly once.</summary>
    private static IEnumerable<(int A, int B)> RoundRobinPairs(int week)
    {
        var rotating = Enumerable.Range(2, TeamCount - 1).ToList();
        var offset = (week - 1) % rotating.Count;

        // Rotate the non-fixed teams by the week number.
        rotating = rotating.Skip(offset).Concat(rotating.Take(offset)).ToList();

        yield return (1, rotating[0]);

        for (var i = 1; i < TeamCount / 2; i++)
        {
            yield return (rotating[i], rotating[^i]);
        }
    }
}
