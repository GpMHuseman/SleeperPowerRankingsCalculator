using SleeperPowerRankings.Domain;

namespace SleeperPowerRankings.Analysis;

/// <summary>Season-to-date metrics: averages, the power score, lineup efficiency and schedule luck.</summary>
internal static class RankingCalculator
{
    /// <summary>
    /// Fallback spread for a team with too few games to measure one, expressed as a
    /// share of its average score. Roughly matches observed fantasy week-to-week variance.
    /// </summary>
    private const double DefaultScoreVariation = 0.18;

    /// <summary>
    /// How many games of a team's own scoring it takes to outweigh the league average when
    /// projecting. Below this, one big or tiny week says more about variance than talent.
    /// </summary>
    private const double PriorGames = 4.0;

    internal static void Calculate(List<Team> teams)
    {
        foreach (var team in teams)
        {
            CalculateAverages(team);
            team.PowerScore = CalculatePowerScore(team);
        }

        CalculateAllPlayRecords(teams);
        CalculateProjectionInputs(teams);
        StandardisePowerScores(teams);
        CalculateStrength(teams);
    }

    /// <summary>
    /// Works out how often each team would beat a typical team in its league, using the
    /// same projected scoring the playoff simulation runs on. This is what the report
    /// quotes as a team's quality.
    /// </summary>
    private static void CalculateStrength(List<Team> teams)
    {
        if (teams.Count == 0)
        {
            return;
        }

        var averageMean = teams.Average(t => t.ProjectedScoreMean);
        var averageSpread = teams.Average(t => t.ProjectedScoreStdDev);

        foreach (var team in teams)
        {
            team.WinProbabilityVsAverage = Statistics.WinProbability(
                team.ProjectedScoreMean, team.ProjectedScoreStdDev, averageMean, averageSpread);
        }
    }

    /// <summary>
    /// Restates each power score as standard deviations from this league's mean, which is
    /// the only form comparable with another week or another season.
    /// </summary>
    private static void StandardisePowerScores(List<Team> teams)
    {
        if (teams.Count < 2)
        {
            return;
        }

        var scores = teams.Select(t => t.PowerScore).ToList();
        var mean = scores.Average();
        var stdDev = StandardDeviationOrZero(scores, mean);

        foreach (var team in teams)
        {
            team.PowerScoreZ = stdDev > 0 ? (team.PowerScore - mean) / stdDev : 0;
        }
    }

    private static double StandardDeviationOrZero(IReadOnlyList<double> values, double mean)
    {
        if (values.Count < 2)
        {
            return 0;
        }

        return Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1));
    }

    /// <summary>
    /// Regresses each team's scoring toward the league's before the season has produced
    /// enough games to trust a team's own average. Without this a side that wins week one
    /// by fifty points projects as though it will do that every week, which is how a
    /// one-game season produced 100% playoff odds.
    /// </summary>
    private static void CalculateProjectionInputs(List<Team> teams)
    {
        var allWeeks = teams.SelectMany(t => t.PlayedWeeks).Select(w => w.StartersScore).ToList();

        if (allWeeks.Count == 0)
        {
            foreach (var team in teams)
            {
                team.ProjectedScoreMean = team.AverageStarterScore;
                team.ProjectedScoreStdDev = team.StarterScoreStdDev;
            }

            return;
        }

        var leagueMean = allWeeks.Average();
        var leagueStdDev = StandardDeviation(allWeeks, leagueMean);

        foreach (var team in teams)
        {
            var games = team.PlayedWeeks.Count();
            var weight = games / (games + PriorGames);

            team.ProjectedScoreMean = weight * team.AverageStarterScore + (1 - weight) * leagueMean;

            // The same argument applies to spread: a team's own is only meaningful once it
            // has a few games behind it.
            team.ProjectedScoreStdDev = games >= 2
                ? weight * team.StarterScoreStdDev + (1 - weight) * leagueStdDev
                : leagueStdDev;
        }
    }

    private static void CalculateAverages(Team team)
    {
        var played = team.PlayedWeeks.ToList();
        if (played.Count == 0)
        {
            return;
        }

        var starterScores = played.Select(w => w.StartersScore).ToList();

        team.AverageStarterScore = starterScores.Average();
        team.AverageBenchScore = played.Average(w => w.BenchScore);
        team.StarterScoreStdDev = StandardDeviation(starterScores, team.AverageStarterScore);

        var totalProduction = played.Sum(w => w.TotalScore);
        team.LineupEfficiency = totalProduction > 0 ? played.Sum(w => w.StartersScore) / totalProduction : 0;
    }

    private static double CalculatePowerScore(Team team) => PowerScoreFormula.Calculate(
        team.Wins, team.Ties, team.AverageStarterScore, team.AverageBenchScore);

    /// <summary>
    /// Scores every team against every other team's score in each week. A team whose
    /// all-play record is far better than its real record has been losing close games
    /// to strong opponents; the gap is the luck rating.
    /// </summary>
    private static void CalculateAllPlayRecords(List<Team> teams)
    {
        var weekNumbers = teams
            .SelectMany(t => t.PlayedWeeks)
            .Select(w => w.WeekNumber)
            .Distinct();

        foreach (var weekNumber in weekNumbers)
        {
            var scores = teams
                .Select(t => (Team: t, Week: t.Weeks.FirstOrDefault(w => w.WeekNumber == weekNumber && w.Played)))
                .Where(x => x.Week is not null)
                .Select(x => (x.Team, x.Week!.StartersScore))
                .ToList();

            foreach (var (team, score) in scores)
            {
                team.AllPlayWins += scores.Count(other => other.Team != team && score > other.StartersScore);
                team.AllPlayLosses += scores.Count(other => other.Team != team && score < other.StartersScore);
            }
        }

        foreach (var team in teams)
        {
            var allPlayGames = team.AllPlayWins + team.AllPlayLosses;
            var allPlayRate = allPlayGames == 0 ? 0 : (double)team.AllPlayWins / allPlayGames;
            team.LuckRating = team.WinPercentage - allPlayRate;
        }
    }

    /// <summary>
    /// Sample standard deviation. Falls back to a proportional estimate below two
    /// games, where a measured spread would be meaningless.
    /// </summary>
    private static double StandardDeviation(IReadOnlyList<double> values, double mean)
    {
        if (values.Count < 2)
        {
            return mean * DefaultScoreVariation;
        }

        var sumOfSquares = values.Sum(v => (v - mean) * (v - mean));
        var stdDev = Math.Sqrt(sumOfSquares / (values.Count - 1));

        // A team that has posted identical scores would otherwise be simulated as deterministic.
        return stdDev > 0 ? stdDev : mean * DefaultScoreVariation;
    }
}
