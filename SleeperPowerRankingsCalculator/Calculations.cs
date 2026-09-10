using SleeperPowerRankingsCalculator.Models;

namespace SleeperPowerRankingsCalculator
{
    internal static class Calculations
    {
        internal static double CalculateMultipleWeekAverage(IEnumerable<double> scores, int numberOfWeeks)
        {
            var scoreTotal = 0.0;
            foreach (var score in scores)
            {
                scoreTotal += score;
            }

            return scoreTotal / numberOfWeeks;
        }

        internal static double CalculatePowerScore(double averageStarterScore, double averageBenchScore, int wins)
        {
            var scoreRatio = averageBenchScore / averageStarterScore;
            var performanceAdjustment = averageStarterScore * (1 + scoreRatio) * .1;
            var powerScore = wins * .6 + averageStarterScore * .3 + performanceAdjustment;
            return powerScore;
        }

        internal static void CalculatePlayoffOdds(List<Team> teams, int currentWeek, int lastRegularSeasonWeek)
        {
            Random rand = new();

            var teamsCalculatedIterations = new List<AllTeamsProjections>();
            var totalIterations = 50000;
            var currentIteration = 1;
            var allTeamsProjections = new AllTeamsProjections();

            CalculateMatchupProjections(teams, currentWeek, lastRegularSeasonWeek, rand, teamsCalculatedIterations, totalIterations, ref currentIteration, ref allTeamsProjections);
            CalculateRecordProjections(teams, teamsCalculatedIterations);

            //Calculate and set playoff odds
            foreach (var team in teams)
            {
                var appearances = team.ProjectedPlayoffAppearances;
                double odds = Convert.ToDouble(appearances) / Convert.ToDouble(totalIterations) * 100;
                team.ProjectedPlayoffOdds = odds;

                team.AverageProjectedWins = Math.Round(team.TotalProjectedWins / Convert.ToDouble(totalIterations),1);
                team.AverageProjectedLosses = Math.Round(team.TotalProjectedLosses / Convert.ToDouble(totalIterations),1);
            }
        }

        private static void CalculateMatchupProjections(List<Team> teams, int currentWeek, int lastRegularSeasonWeek, Random rand, List<AllTeamsProjections> teamsCalculatedIterations, int totalIterations, ref int currentIteration, ref AllTeamsProjections allTeamsProjections)
        {
            //Run through multiple times.
            while (currentIteration < totalIterations)
            {
                foreach (var team in teams)
                {
                    foreach (var week in team.Weeks)
                    {
                        //Only run for future projections up to playoffs
                        if (week.WeekNumber > currentWeek && week.WeekNumber <= lastRegularSeasonWeek)
                        {
                            var opponent = teams.FirstOrDefault(t => t.RosterId == week.OpponentId);

                            //Check if current team wins or loses the matchup
                            //Only add to team wins/losses not the opponent because opponent will be checked later on for itself
                            double teamProjectedWeekScore, opponentProjectedWeekScore;

                            CalculateProjectedScore(rand, team, opponent, out teamProjectedWeekScore, out opponentProjectedWeekScore);

                            if (teamProjectedWeekScore > opponentProjectedWeekScore)
                            {
                                team.ProjectedWins++;
                            }
                            else
                            {
                                team.ProjectedLosses++;
                            }
                            team.ProjectedTotalPoints += teamProjectedWeekScore;
                        }
                    }
                    //Add the current wins and losses to the projected wins and losses
                    team.ProjectedWins += team.Wins;
                    team.ProjectedLosses += team.Losses;
                    //Add points scored so far to projected points
                    team.ProjectedTotalPoints += team.TotalPointsScored;
                    allTeamsProjections.Teams.Add(new Team(team));
                    allTeamsProjections.ProjectionIteration = currentIteration;
                    team.ProjectedLosses = 0;
                    team.ProjectedWins = 0;
                    team.ProjectedTotalPoints = 0;
                }
                teamsCalculatedIterations.Add(allTeamsProjections);
                //Create a new object for each iteration so previous iterations don't get stacked
                allTeamsProjections = new AllTeamsProjections();
                currentIteration++;
            }
        }

        private static void CalculateRecordProjections(List<Team> teams, List<AllTeamsProjections> teamsCalculatedIterations)
        {
            //Get the record for each team in each iteration and store that in a variable to be used in odds calculation
            foreach (var teamIteration in teamsCalculatedIterations)
            {
                //single iteration of the entire league simulation ordered by record and by projection season points to break ties.
                var orderedTeams = teamIteration.Teams.OrderByDescending(t => t.ProjectedWins).ThenByDescending(t => t.ProjectedTotalPoints).ToList();
                var division1Winner = orderedTeams.First(ot => ot.Division == 1);
                var division2Winner = orderedTeams.First(ot => ot.Division == 2);

                //Add a playoff appearance for the division winner.
                teams.First(t => t.RosterId == division1Winner.RosterId).ProjectedPlayoffAppearances++;
                teams.First(t => t.RosterId == division2Winner.RosterId).ProjectedPlayoffAppearances++;

                //Remove the winners and take next 4 teams to playoffs
                orderedTeams.Remove(division1Winner);
                orderedTeams.Remove(division2Winner);
                var playoffTeams = orderedTeams.Take(4);

                foreach (var playoffTeam in playoffTeams)
                {
                    teams.First(t => t.RosterId == playoffTeam.RosterId).ProjectedPlayoffAppearances++;
                }

                foreach (var team in teamIteration.Teams)
                {
                    team.TotalProjectedWins += team.ProjectedWins;
                    team.TotalProjectedLosses += team.ProjectedLosses;
                }
            }
        }

        private static void CalculateProjectedScore(Random rand, Team team, Team? opponent, out double teamProjectedWeekScore, out double opponentProjectedWeekScore)
        {
            // Calculate week score by randomly picking a number plus/minus 14% of their weekly average
            teamProjectedWeekScore = team.AverageStarterScore + team.AverageStarterScore * (rand.Next(2) == 0 ? .14 : -.14);
            opponentProjectedWeekScore = opponent == null ? 0 : opponent.AverageStarterScore + opponent.AverageStarterScore * (rand.Next(2) == 0 ? .14 : -.14);
        }
    }
}
