using SleeperPowerRankings.Sleeper;

namespace SleeperPowerRankings.History;

/// <summary>
/// Walks a league back through its previous seasons and records how each one finished.
/// </summary>
internal sealed class HistoryLoader(SleeperClient client)
{
    /// <summary>Guards against a malformed chain looping forever.</summary>
    private const int MaxSeasons = 25;

    /// <summary>
    /// Follows <c>previous_league_id</c> from the given league and returns every finished
    /// season, oldest first. The current, unfinished season is skipped: it has no bracket
    /// yet, so there is no outcome to learn from.
    /// </summary>
    internal async Task<IReadOnlyList<SeasonOutcome>> LoadPreviousSeasonsAsync(
        string leagueId, CancellationToken ct)
    {
        var outcomes = new List<SeasonOutcome>();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var currentId = leagueId;

        for (var depth = 0; depth < MaxSeasons; depth++)
        {
            if (currentId.Length == 0 || !visited.Add(currentId))
            {
                break;
            }

            LeagueDto league;
            try
            {
                league = await client.GetLeagueAsync(currentId, ct);
            }
            catch (SleeperApiException)
            {
                // A season that has been deleted ends the chain rather than the whole run.
                break;
            }

            var outcome = await TryLoadSeasonAsync(league, ct);
            if (outcome is not null)
            {
                outcomes.Add(outcome);
            }

            currentId = league.PreviousLeagueId ?? string.Empty;
            if (currentId is "0" or "null")
            {
                break;
            }
        }

        return outcomes.OrderBy(o => o.Season).ToList();
    }

    private async Task<SeasonOutcome?> TryLoadSeasonAsync(LeagueDto league, CancellationToken ct)
    {
        var leagueId = league.LeagueId;
        if (string.IsNullOrEmpty(leagueId))
        {
            return null;
        }

        var bracketTask = client.GetWinnersBracketAsync(leagueId, ct);
        var rostersTask = client.GetRostersAsync(leagueId, ct);
        var usersTask = client.GetUsersAsync(leagueId, ct);

        try
        {
            await Task.WhenAll(bracketTask, rostersTask, usersTask);
        }
        catch (SleeperApiException)
        {
            return null;
        }

        var bracket = await bracketTask;
        var championship = bracket.FirstOrDefault(m => m.P == 1);

        // No decided championship means the season never finished, so there is nothing
        // to compare a prediction against.
        if (championship?.W is null)
        {
            return null;
        }

        var playoffRosters = bracket
            .SelectMany(m => new[] { m.T1, m.T2 })
            .OfType<int>()
            .ToHashSet();

        var names = (await usersTask)
            .Where(u => !string.IsNullOrEmpty(u.UserId))
            .ToDictionary(u => u.UserId!);

        var teams = (await rostersTask).Select(roster =>
        {
            var settings = roster.Settings ?? new RosterSettingsDto();
            names.TryGetValue(roster.OwnerId ?? string.Empty, out var user);

            var manager = user?.DisplayName ?? "Unknown";
            var teamName = string.IsNullOrWhiteSpace(user?.Metadata?.TeamName)
                ? manager
                : user!.Metadata!.TeamName!;

            return new TeamOutcome
            {
                RosterId = roster.RosterId,
                Manager = manager,
                TeamName = teamName,
                Wins = settings.Wins,
                Losses = settings.Losses,
                Ties = settings.Ties,
                PointsFor = settings.Fpts + settings.FptsDecimal / 100.0,
                MadePlayoffs = playoffRosters.Contains(roster.RosterId),
                WonChampionship = championship.W == roster.RosterId,
                WasRunnerUp = championship.L == roster.RosterId,
            };
        }).ToList();

        if (teams.Count == 0)
        {
            return null;
        }

        RankTeams(teams);

        return new SeasonOutcome
        {
            Season = int.TryParse(league.Season, out var season) ? season : 0,
            LeagueId = leagueId,
            PlayoffTeams = league.Settings?.PlayoffTeams > 0
                ? league.Settings.PlayoffTeams
                : playoffRosters.Count,
            Teams = teams,
        };
    }

    /// <summary>Assigns the standings and points placings the analytics compare against.</summary>
    private static void RankTeams(List<TeamOutcome> teams)
    {
        var byRecord = teams
            .OrderByDescending(t => t.WinPercentage)
            .ThenByDescending(t => t.PointsFor)
            .ToList();

        for (var i = 0; i < byRecord.Count; i++)
        {
            byRecord[i].StandingsPosition = i + 1;
        }

        var byPoints = teams.OrderByDescending(t => t.PointsFor).ToList();
        for (var i = 0; i < byPoints.Count; i++)
        {
            byPoints[i].PointsRank = i + 1;
        }
    }
}
