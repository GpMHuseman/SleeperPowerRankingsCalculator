
namespace SleeperPowerRankingsCalculator.Models
{

    public class User
    {
        public string user_id { get; set; }
        public object settings { get; set; }
        public Meta metadata { get; set; }
        public string league_id { get; set; }
        public bool? is_owner { get; set; }
        public bool is_bot { get; set; }
        public string display_name { get; set; }
        public string avatar { get; set; }
    }

    public class Meta
    {
        public string team_name { get; set; }
    }

}