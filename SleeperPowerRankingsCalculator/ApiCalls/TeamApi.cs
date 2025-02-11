using SleeperPowerRankingsCalculator.Models;

namespace SleeperPowerRankingsCalculator.ApiCalls
{
    internal class TeamApi
    {        
        internal static async Task GetTeamInformation(List<Team> teams, string leagueId, int currentWeek, HttpClient client)
        {
            /*
            * GET TEAM INFORMATION
            */
            var rostersurl = "https://api.sleeper.com/v1/league/" + leagueId + "/rosters";
            HttpResponseMessage response = client.GetAsync(rostersurl).Result;
            if (response.IsSuccessStatusCode)
            {
                var rosters = await response.Content.ReadAsStringAsync();
                var desRosters = new List<Roster>();
                desRosters = Newtonsoft.Json.JsonConvert.DeserializeObject<List<Roster>>(rosters);

                foreach (var desRoster in desRosters)
                {
                    var team = new Team()
                    {
                        Wins = desRoster.settings.wins,
                        Losses = desRoster.settings.losses,
                        OwnerId = desRoster.owner_id,
                        RosterId = desRoster.roster_id,
                        AverageStarterScore = desRoster.settings.fpts / currentWeek,
                        Weeks = new List<Week>(),
                        TotalPointsScored = desRoster.settings.fpts + desRoster.settings.fpts_decimal,
                        Division = desRoster.settings.division
                    };
                    teams.Add(team);
                }
            }
        }
    }
}
