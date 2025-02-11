
namespace SleeperPowerRankingsCalculator.Models
{

    public class Roster
    {
        public object taxi { get; set; }
        public string[] starters { get; set; }
        public Settings settings { get; set; }
        public int roster_id { get; set; }
        public string[] reserve { get; set; }
        public string[] players { get; set; }
        public object player_map { get; set; }
        public string owner_id { get; set; }
        public Metadata metadata { get; set; }
        public string league_id { get; set; }
        public string[] keepers { get; set; }
        public object co_owners { get; set; }
    }

    public class Settings
    {
        public int wins { get; set; }
        public int waiver_position { get; set; }
        public int waiver_budget_used { get; set; }
        public int total_moves { get; set; }
        public int ties { get; set; }
        public int ppts_decimal { get; set; }
        public int ppts { get; set; }
        public int losses { get; set; }
        public int fpts_decimal { get; set; }
        public int fpts_against_decimal { get; set; }
        public int fpts_against { get; set; }
        public int fpts { get; set; }
        public int division { get; set; }
    }

    public class Metadata
    {
        public string streak { get; set; }
        public string restrict_pn_scoring_starters_only { get; set; }
        public string record { get; set; }
    }

}