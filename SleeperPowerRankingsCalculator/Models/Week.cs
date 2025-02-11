using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SleeperPowerRankingsCalculator.Models
{
    internal class Week
    {
        internal Week()
        { }

        internal int RosterId { get; set; }

        internal int OpponentId { get; set; }

        internal int MatchupId { get; set; }

        internal double StartersScore { get; set; }

        internal double BenchScore { get; set; }

        internal double TotalScore { get; set; }

        internal int WeekNumber { get; set; }

        internal bool WonMatchup { get; set; }

        internal int ProjectedWins { get; set; }

        internal int ProjectedLosses { get; set; }

        internal double ChanceToWin { get; set; }
    }
}
