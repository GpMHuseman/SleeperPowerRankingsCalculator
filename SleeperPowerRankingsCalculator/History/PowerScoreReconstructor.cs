using SleeperPowerRankings.Analysis;
using SleeperPowerRankings.Domain;

namespace SleeperPowerRankings.History;

/// <summary>A team's power score at a point in a previous season, and how that season ended.</summary>
internal sealed record ReconstructedTeam(
    int Season,
    int Week,
    string Manager,
    double PowerScore,
    int Wins,
    double PointsFor,
    bool MadePlayoffs,
    bool WonChampionship)
{
    /// <summary>
    /// The score expressed in standard deviations from that season's mean. A raw score is
    /// not comparable across weeks or seasons; this is.
    /// </summary>
    internal double ZScore { get; set; }
}

/// <summary>
/// Rebuilds what the power rankings would have said at a given week of a previous season,
/// from Sleeper's own weekly scoring.
/// </summary>
/// <remarks>
/// This is what makes the score's <em>value</em> usable. The raw number drifts with the week
/// (the wins term grows all season) and with the league's scoring settings, so the only way
/// to read it is against teams measured at the same point. Comparing week 6 to week 6 across
/// every previous season gives that baseline without needing anything uploaded.
/// </remarks>
internal sealed class PowerScoreReconstructor(LeagueLoader loader)
{
    /// <summary>
    /// Reconstructs every roster's power score as of <paramref name="week"/>, paired with
    /// the outcome that season actually produced. Returns empty when the season cannot be
    /// rebuilt, which simply leaves it out of the sample.
    /// </summary>
    internal async Task<IReadOnlyList<ReconstructedTeam>> RebuildAsync(
        SeasonOutcome outcome, int week, CancellationToken ct) =>
        (await RebuildAsync(outcome, [week], ct)).GetValueOrDefault(week, []);

    /// <summary>
    /// Reconstructs at several week cut-offs from a single fetch. The loader already pulls
    /// the whole season's matchups, so every extra cut-off is free — which is what makes it
    /// affordable to show how the score's meaning changes as a season goes on.
    /// </summary>
    internal async Task<IReadOnlyDictionary<int, IReadOnlyList<ReconstructedTeam>>> RebuildAsync(
        SeasonOutcome outcome, IReadOnlyList<int> weeks, CancellationToken ct)
    {
        if (weeks.Count == 0)
        {
            return new Dictionary<int, IReadOnlyList<ReconstructedTeam>>();
        }

        List<Team> teams;
        LeagueSettings settings;

        try
        {
            // Load through the latest cut-off asked for; earlier ones are prefixes of it.
            settings = await loader.LoadSettingsAsync(outcome.LeagueId, weeks.Max(), ct);
            teams = await loader.LoadTeamsAsync(settings, ct);
        }
        catch (Sleeper.SleeperApiException)
        {
            return new Dictionary<int, IReadOnlyList<ReconstructedTeam>>();
        }

        var outcomesByRoster = outcome.Teams.ToDictionary(t => t.RosterId);
        var byWeek = new Dictionary<int, IReadOnlyList<ReconstructedTeam>>();

        // Seasons are not all the same length. Asking for week 14 of a 13-week season would
        // return the same standings as week 13 and double-count it.
        var usable = weeks
            .Where(w => w <= settings.LastRegularSeasonWeek)
            .Distinct()
            .OrderBy(w => w);

        foreach (var cutoff in usable)
        {
            var rebuilt = new List<ReconstructedTeam>();

            foreach (var team in teams)
            {
                var played = team.PlayedWeeks.Where(w => w.WeekNumber <= cutoff).ToList();
                if (played.Count == 0 || !outcomesByRoster.TryGetValue(team.RosterId, out var result))
                {
                    continue;
                }

                // The roster's win count on the API is the finished season's. Through week N
                // it has to be replayed from the head-to-head scores.
                var (wins, ties) = RecordThroughWeek(team, teams, cutoff);

                rebuilt.Add(new ReconstructedTeam(
                    outcome.Season,
                    cutoff,
                    result.Manager,
                    PowerScoreFormula.Calculate(
                        wins, ties, played.Average(w => w.StartersScore), played.Average(w => w.BenchScore)),
                    wins,
                    played.Sum(w => w.StartersScore),
                    result.MadePlayoffs,
                    result.WonChampionship));
            }

            Standardise(rebuilt);
            byWeek[cutoff] = rebuilt;
        }

        return byWeek;
    }

    /// <summary>Replays the scored weeks to get the record as it stood at that point.</summary>
    private static (int Wins, int Ties) RecordThroughWeek(Team team, List<Team> teams, int cutoff)
    {
        var byRoster = teams.ToDictionary(t => t.RosterId);
        var wins = 0;
        var ties = 0;

        foreach (var week in team.PlayedWeeks.Where(w => w.WeekNumber <= cutoff))
        {
            if (week.OpponentRosterId is not { } opponentId
                || !byRoster.TryGetValue(opponentId, out var opponent))
            {
                continue;
            }

            var opponentWeek = opponent.Weeks
                .FirstOrDefault(w => w.WeekNumber == week.WeekNumber && w.Played);

            if (opponentWeek is null)
            {
                continue;
            }

            if (week.StartersScore > opponentWeek.StartersScore)
            {
                wins++;
            }
            else if (Math.Abs(week.StartersScore - opponentWeek.StartersScore) < 0.001)
            {
                ties++;
            }
        }

        return (wins, ties);
    }

    /// <summary>
    /// Converts each score to standard deviations from that season's mean, which is what
    /// makes one season's numbers comparable with another's.
    /// </summary>
    internal static void Standardise(List<ReconstructedTeam> teams)
    {
        if (teams.Count < 2)
        {
            return;
        }

        var scores = teams.Select(t => t.PowerScore).ToList();
        var mean = scores.Average();
        var variance = scores.Sum(s => (s - mean) * (s - mean)) / (scores.Count - 1);
        var stdDev = Math.Sqrt(variance);

        foreach (var team in teams)
        {
            team.ZScore = stdDev > 0 ? (team.PowerScore - mean) / stdDev : 0;
        }
    }
}
