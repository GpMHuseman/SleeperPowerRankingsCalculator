using SleeperPowerRankings.Sleeper;

namespace SleeperPowerRankings.Domain;

/// <summary>Turns raw Sleeper responses into the domain model the rest of the app works with.</summary>
internal sealed class LeagueLoader(SleeperClient client)
{
    /// <summary>
    /// Resolves league shape from the API. The caller supplies the current week because
    /// Sleeper's own counter keeps advancing after the regular season ends.
    /// </summary>
    internal async Task<LeagueSettings> LoadSettingsAsync(string leagueId, int? requestedWeek, CancellationToken ct)
    {
        var leagueTask = client.GetLeagueAsync(leagueId, ct);
        var rostersTask = client.GetRostersAsync(leagueId, ct);
        await Task.WhenAll(leagueTask, rostersTask);

        var league = await leagueTask;
        var settings = league.Settings!;

        // playoff_week_start is the first playoff week, so the regular season ends the week before.
        // Leagues that have not configured playoffs report 0; fall back to a full 14-week season.
        var lastRegularSeasonWeek = settings.PlayoffWeekStart > 1 ? settings.PlayoffWeekStart - 1 : 14;

        var completedWeeks = Math.Min(CountCompletedWeeks(await rostersTask), lastRegularSeasonWeek);

        // Sleeper's own week counter (leg) advances the moment a week opens, so it points at
        // a week still being played. Prefer the number of finalised results.
        var currentWeek = Math.Clamp(
            requestedWeek ?? Math.Max(completedWeeks, 1),
            1,
            lastRegularSeasonWeek);

        return new LeagueSettings
        {
            LeagueId = leagueId,
            Name = string.IsNullOrWhiteSpace(league.Name) ? "Sleeper League" : league.Name.Trim(),
            Season = int.TryParse(league.Season, out var season) ? season : DateTime.Now.Year,
            CurrentWeek = currentWeek,
            CompletedWeeks = completedWeeks,
            LastRegularSeasonWeek = lastRegularSeasonWeek,
            PlayoffTeams = settings.PlayoffTeams > 0 ? settings.PlayoffTeams : 6,
            DivisionCount = Math.Max(0, settings.Divisions),
            TeamCount = league.TotalRosters,
        };
    }

    /// <summary>
    /// How many weeks have actually been settled. A roster's win/loss/tie totals only move
    /// once a matchup is final, which makes them the one trustworthy signal that a week is
    /// done — scores appear in the matchup feed as soon as the first game kicks off.
    /// </summary>
    private static int CountCompletedWeeks(IReadOnlyList<RosterDto> rosters) =>
        rosters.Count == 0
            ? 0
            : rosters.Max(r => r.Settings is { } s ? s.Wins + s.Losses + s.Ties : 0);

    /// <summary>
    /// Loads every roster with its results and its full schedule.
    /// Unlike the previous version, future opponents come from Sleeper's real matchup data
    /// rather than being guessed at, so projections run against the actual remaining schedule.
    /// </summary>
    internal async Task<List<Team>> LoadTeamsAsync(LeagueSettings league, CancellationToken ct)
    {
        var rostersTask = client.GetRostersAsync(league.LeagueId, ct);
        var usersTask = client.GetUsersAsync(league.LeagueId, ct);

        // Fetch the whole regular season at once: played weeks give us scores,
        // future weeks give us the schedule to simulate against.
        var allWeeks = Enumerable.Range(1, league.LastRegularSeasonWeek);
        var matchupsTask = client.GetMatchupsAsync(league.LeagueId, allWeeks, ct);

        await Task.WhenAll(rostersTask, usersTask, matchupsTask);

        var teams = BuildTeams(await rostersTask);
        ApplyUserNames(teams, await usersTask);

        // Never count a week the league has not finished, even if the user asked for a
        // later one — a live week's points are partial and would skew every average.
        ApplySchedule(teams, await matchupsTask, Math.Min(league.CurrentWeek, league.CompletedWeeks));

        return teams;
    }

    /// <summary>
    /// Cross-checks the league settings against the rosters that were actually returned.
    /// Not every league reports a division count even when its rosters carry division
    /// numbers, and trusting the larger of the two keeps division seeding working.
    /// </summary>
    internal static LeagueSettings Reconcile(LeagueSettings league, List<Team> teams)
    {
        if (teams.Count == 0)
        {
            return league;
        }

        return league with
        {
            DivisionCount = Math.Max(league.DivisionCount, teams.Max(t => t.Division)),
            TeamCount = Math.Max(league.TeamCount, teams.Count),
        };
    }

    private static List<Team> BuildTeams(IReadOnlyList<RosterDto> rosters) =>
        rosters.Select(roster =>
        {
            var s = roster.Settings ?? new RosterSettingsDto();
            return new Team
            {
                RosterId = roster.RosterId,
                OwnerId = roster.OwnerId ?? string.Empty,
                Division = s.Division,
                Wins = s.Wins,
                Losses = s.Losses,
                Ties = s.Ties,
                // fpts_decimal holds hundredths of a point, not a second whole-point total.
                PointsFor = s.Fpts + s.FptsDecimal / 100.0,
                PointsAgainst = s.FptsAgainst + s.FptsAgainstDecimal / 100.0,
            };
        }).ToList();

    private static void ApplyUserNames(List<Team> teams, IReadOnlyList<UserDto> users)
    {
        var byUserId = users
            .Where(u => !string.IsNullOrEmpty(u.UserId))
            .ToDictionary(u => u.UserId!);

        foreach (var team in teams)
        {
            // Co-owned and orphaned rosters may have no matching user; those keep their defaults.
            if (!byUserId.TryGetValue(team.OwnerId, out var user))
            {
                continue;
            }

            team.Manager = user.DisplayName ?? "Unknown";
            team.Name = string.IsNullOrWhiteSpace(user.Metadata?.TeamName)
                ? team.Manager
                : user.Metadata.TeamName!;
        }
    }

    private static void ApplySchedule(
        List<Team> teams,
        IReadOnlyDictionary<int, IReadOnlyList<MatchupDto>> matchupsByWeek,
        int currentWeek)
    {
        var teamsByRoster = teams.ToDictionary(t => t.RosterId);

        foreach (var (weekNumber, matchups) in matchupsByWeek.OrderBy(kvp => kvp.Key))
        {
            // Group by matchup id so each roster can find its opponent. Byes have a null id.
            var opponentsByRoster = matchups
                .Where(m => m.MatchupId is not null)
                .GroupBy(m => m.MatchupId!.Value)
                .SelectMany(g => g.Select(m => (
                    m.RosterId,
                    OpponentId: g.FirstOrDefault(o => o.RosterId != m.RosterId)?.RosterId)))
                .ToDictionary(x => x.RosterId, x => x.OpponentId);

            foreach (var matchup in matchups)
            {
                if (!teamsByRoster.TryGetValue(matchup.RosterId, out var team))
                {
                    continue;
                }

                var played = weekNumber <= currentWeek && matchup.PlayersPoints is { Count: > 0 };

                team.Weeks.Add(new Week
                {
                    WeekNumber = weekNumber,
                    OpponentRosterId = opponentsByRoster.GetValueOrDefault(matchup.RosterId),
                    StartersScore = played ? matchup.Points : 0,
                    BenchScore = played ? CalculateBenchScore(matchup) : 0,
                    Played = played,
                });
            }
        }

        foreach (var team in teams)
        {
            team.Weeks.Sort((a, b) => a.WeekNumber.CompareTo(b.WeekNumber));
        }
    }

    /// <summary>Everything the roster scored that was not in the starting lineup.</summary>
    private static double CalculateBenchScore(MatchupDto matchup)
    {
        if (matchup.PlayersPoints is not { Count: > 0 } playerPoints)
        {
            return 0;
        }

        // "0" marks an empty starting slot rather than a real player.
        var starters = (matchup.Starters ?? [])
            .Where(id => id != "0")
            .ToHashSet(StringComparer.Ordinal);

        return playerPoints
            .Where(p => !starters.Contains(p.Key))
            .Sum(p => p.Value);
    }
}
