using SleeperPowerRankingsCalculator.Models;
using SleeperPowerRankingsCalculator.ApiCalls;

namespace SleeperPowerRankingsCalculator;

public class Program
{

    public static async Task<string> RunApi(string[] args)
    {
        // Week matchups api: https://api.sleeper.com/v1/league/<league_id>/matchups/<week>
        var teams = new List<Team>();
        var leagueId = args[2];
        var currentWeek = Convert.ToInt32(args[3]);
        int weekCounter = 1;
        HttpClient client = new HttpClient();
        await TeamApi.GetTeamInformation(teams, leagueId, currentWeek, client);

        await UserApi.GetUserInformation(teams, leagueId, client);
        weekCounter = await MatchupApi.GetWeeklyScoreInformation(teams, leagueId, currentWeek, weekCounter, client);
        foreach (var team in teams)
        {
            double teamStarterScore = 0.0;
            double teamBenchScore = 0.0;
            foreach (var teamWeek in team.Weeks)
            {
                //Set points scored for that week
                if (teamWeek.WeekNumber <= currentWeek)
                {
                    teamStarterScore += teamWeek.StartersScore;
                    teamBenchScore += teamWeek.BenchScore;
                }
            }
            //Update team's season averages
            team.AverageStarterScore = teamStarterScore / currentWeek;
            team.AverageBenchScore = teamBenchScore / currentWeek;

            team.PowerRankingScore = Calculations.CalculatePowerScore(team.AverageStarterScore, team.AverageBenchScore, team.Wins);
        }
        var lastRegularSeasonWeek = 14;
        SetUpFutureOpponentSchedule(teams, currentWeek, lastRegularSeasonWeek);
        Calculations.CalculatePlayoffOdds(teams, currentWeek, lastRegularSeasonWeek);

        var save = new Save();
        return save.ExportToExcel(teams, currentWeek);
    }

    private static void SetUpFutureOpponentSchedule(List<Team> teams, int currentWeek, int lastRegularSeasonWeek)
    {
        foreach (var team in teams)
        {
            // Get each teams opponent to project against.
            for (var i = currentWeek + 1; i < lastRegularSeasonWeek; i++)
            {
                if (!team.Weeks.Any(w => w.WeekNumber == i))
                {
                    team.Weeks.Add(new Week() { WeekNumber = i, RosterId = team.RosterId });
                }
                //We don't have each teams schedule set up yet, so if we try to find a future opponent, they might not have that week created yet.
                //will loop through it again after everyone's weeks have been set up.

                //var tempWeek = team.Weeks.First(w => w.WeekNumber == i);

                //var opponent = teams.First(t => t.RosterId != team.RosterId).Weeks.First(w => w.WeekNumber == tempWeek.WeekNumber).RosterId;
                //team.Weeks.First(w => w.WeekNumber == i).OpponentId = opponent;
            }
        }

        foreach (var team in teams)
        {
            // Get each teams opponent to project against.
            for (var i = currentWeek + 1; i < lastRegularSeasonWeek; i++)
            {
                if (!team.Weeks.Any(w => w.WeekNumber == i))
                {
                    team.Weeks.Add(new Week() { WeekNumber = i, RosterId = team.RosterId });
                }
                var tempWeek = team.Weeks.First(w => w.WeekNumber == i);

                var opponent = teams.First(t => t.RosterId != team.RosterId).Weeks.First(w => w.WeekNumber == tempWeek.WeekNumber).RosterId;
                team.Weeks.First(w => w.WeekNumber == i).OpponentId = opponent;
            }
        }
    }

    public static void Main(string[] args)
    {
    }

}
