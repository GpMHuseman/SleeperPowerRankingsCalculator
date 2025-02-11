using SleeperPowerRankingsCalculator.Models;

namespace SleeperPowerRankingsCalculator.ApiCalls
{
    internal class UserApi
    {
        internal static async Task GetUserInformation(List<Team> teams, string leagueId, HttpClient client)
        {
            /*
                     * GET USER INFORMATION
                     */
            var usersUrl = "https://api.sleeper.com/v1/league/" + leagueId + "/users";
            HttpResponseMessage usersResponse = client.GetAsync(usersUrl).Result;
            if (usersResponse.IsSuccessStatusCode)
            {
                var users = await usersResponse.Content.ReadAsStringAsync();
                var desUsers = new List<User>();
                desUsers = Newtonsoft.Json.JsonConvert.DeserializeObject<List<User>>(users);

                foreach (var user in desUsers)
                {
                    if (teams.FirstOrDefault(t => t.OwnerId == user.user_id) == null)
                    {
                        throw new KeyNotFoundException($"Could not find an owner ID for user {user.user_id}.");
                    }
#pragma warning disable CS8602 // Dereference of a possibly null reference. Already cheked this for null above.
                    teams.FirstOrDefault(t => t.OwnerId == user.user_id).Name = "(" + user.display_name + ") " + user.metadata.team_name + "";
#pragma warning restore CS8602 // Dereference of a possibly null reference.
                }
            }
        }
    }
}
