
namespace SleeperPowerRankingsCalculator.Models
{
    internal class Team
    {
        internal Team(Team team)
        {
            RosterId = team.RosterId;
            Weeks = team.Weeks;
            Matchups = team.Matchups;
            ProjectedAverages = team.ProjectedAverages;
            ProjectedTotalPoints = team.ProjectedTotalPoints;
            ProjectedPlayoffOdds = team.ProjectedPlayoffOdds;
            ProjectedPlayoffAppearances = team.ProjectedPlayoffAppearances;
            Losses = team.Losses;
            Wins = team.Wins;
            ProjectedWins   = team.ProjectedWins;
            ProjectedLosses = team.ProjectedLosses;
            WeeksPlayed = team.WeeksPlayed;
            PowerRankingScore = team.PowerRankingScore;
            AverageBenchScore = team.AverageBenchScore;
            AverageStarterScore = team.AverageStarterScore;
            Name    = team.Name;
            OwnerId = team.OwnerId;
            TotalPointsScored = team.TotalPointsScored;
            Division = team.Division;
        }

        internal Team(string name)
        {
            Name = name;
            OwnerId = "EmptyOwner";
            ProjectedAverages = new[] { 0.0 };
        }

        internal Team()
        {
            Name = "EmptyName";
            OwnerId = "EmptyOwner";
            ProjectedAverages = new[] { 0.0 };
        }

        internal int RosterId { get; set; }

        internal string OwnerId { get; set; }

        internal int Division { get; set; }

        internal string Name { get; set; }

        internal double TotalPointsScored { get; set; }

        internal double AverageStarterScore { get; set; }

        internal double AverageBenchScore { get; set; }

        internal double PowerRankingScore { get; set; }

        internal int Wins { get; set; }

        internal int Losses { get; set; }

        internal int WeeksPlayed { get; set; }

        internal int ProjectedWins { get; set; }

        internal double AverageProjectedWins { get; set; }

        internal int TotalProjectedWins { get; set; }

        internal int ProjectedLosses { get; set; }

        internal double AverageProjectedLosses { get; set; }

        internal int TotalProjectedLosses { get; set; }

        internal int ProjectedPlayoffAppearances { get; set; }

        internal double ProjectedPlayoffOdds { get; set; }
        internal double ProjectedTotalPoints { get; set; }

        internal double[] ProjectedAverages { get; set; }

        internal ICollection<Matchup> Matchups { get; set; } = new List<Matchup>();

        internal ICollection<Week> Weeks { get; set; } = new List<Week>();
    }
}
