
namespace SleeperPowerRankingsCalculator.Models
{
    public class Matchup
    {
        public float[] starters_points { get; set; }
        public string[] starters { get; set; }
        public int roster_id { get; set; }
        public float points { get; set; }
        public Dictionary<string,double> players_points { get; set; }
        public string[] players { get; set; }
        public int matchup_id { get; set; }
        public object custom_points { get; set; }

        //public int opponent_id { get; set; } // This might break deserialization

        //public int week_id { get; set; }
    }

    public class Players_Points
    {
        public IEnumerable<string> PlayerId { get; set; }
        public IEnumerable<float> Points { get; set; }
    }
}