using Newtonsoft.Json;
using SleeperPowerRankingsCalculator.Models;

namespace SleeperPowerRankingsCalculator.ApiCalls
{
    internal class MatchupApi
    {
        internal static async Task<int> GetWeeklyScoreInformation(List<Team> teams, string leagueId, int currentWeek, int weekCounter, HttpClient client)
        {
            /*
            * GET WEEKLY SCORE INFORMATION
            */
            while (weekCounter <= currentWeek) //During playoffs specify <= 15
            {

                var matchupurl = "https://api.sleeper.com/v1/league/" + leagueId + "/matchups/" + weekCounter;
                HttpResponseMessage matchupresponse = client.GetAsync(matchupurl).Result;
                if (matchupresponse.IsSuccessStatusCode)
                {
                    var matchups = await matchupresponse.Content.ReadAsStringAsync();
                    var desMatchup = new List<Matchup>();
                    desMatchup = JsonConvert.DeserializeObject<List<Matchup>>(matchups);
                    var dynamicObject = JsonConvert.DeserializeObject<List<Matchup>>(matchups);
                    var benchTotal = 0.00;
                    var groupedMatchups = dynamicObject.GroupBy(d => d.matchup_id);
                    foreach (var matchup in dynamicObject)
                    {
                        var startersPoints = matchup.points;
                        var pointsOnly = new string[20];
                        var currentObject = dynamicObject;
                        var rosterPoints = new Dictionary<string, double>();
                        var starters = new List<string>();
                        var benchPlayers = new List<string>();
                        starters.AddRange(matchup.starters);
                        foreach (var player in matchup.players_points)
                        {
                            rosterPoints.Add(player.Key, player.Value);
                        }
                        foreach (var point in rosterPoints)
                        {
                            if (!starters.Contains(point.Key))
                            {
                                benchPlayers.Add(point.Key);
                            }
                        }
                        foreach (var bench in benchPlayers)
                        {
                            benchTotal += rosterPoints.FirstOrDefault(rp => rp.Key == bench).Value;
                        }
                        var team = teams.FirstOrDefault(t => t.RosterId == matchup.roster_id);
                        if (team == null)
                        {
                            return 100;
                        }
                        if (!team.Weeks.Any(w => w.WeekNumber == weekCounter))
                        {
                            team.Weeks.Add(new Week() { WeekNumber = weekCounter });
                        }

                        var week = team.Weeks.FirstOrDefault(w => w.WeekNumber == weekCounter);
                        if (week == null)
                        {
                            return 99;
                        }
                        week.StartersScore = matchup.points;

                        week.BenchScore = benchTotal;
                        week.MatchupId = matchup.matchup_id;
                        week.RosterId = team.RosterId;
                        //Get the current matchup, then get the roster where it is NOT the current team (eg. the opponent) and get it's roster ID.
                        var thisMatchup = groupedMatchups.FirstOrDefault(gm => gm.Key == matchup.matchup_id);
                        if (thisMatchup == null)
                        {
                            throw new KeyNotFoundException($"Could not find Matchup ID {matchup.matchup_id}.");
                        }
                        week.OpponentId = thisMatchup.FirstOrDefault(m => m.roster_id != team.RosterId)?.roster_id ?? -1;
                        if (week.OpponentId == -1)
                        {
                            throw new KeyNotFoundException($"Could not find roster {team.RosterId}'s opponent's Roster ID for matchup {matchup.matchup_id}.");
                        }
                        benchTotal = 0.00;
                    }

                }

                weekCounter++;
            }

            return weekCounter;
        }
    }
}
