using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SleeperPowerRankingsCalculator.Models
{
    internal class Team
    {
        internal Team(string name)
        {
            Name = name;
        }

        internal string Name { get; set; }

        internal double AverageStarterScore { get; set; }

        internal double AverageBenchScore { get; set; }

        internal double PowerRankingScore { get; set; }

        internal int Wins { get; set; }

        internal int Losses { get; set; }

        internal int WeeksPlayed { get; set; }

        internal ICollection<Week> Weeks { get; set; } = new List<Week>();
    }
}
