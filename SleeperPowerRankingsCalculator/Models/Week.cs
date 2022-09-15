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

        internal double StartersScore { get; set; }

        internal double BenchScore { get; set; }

        internal int WeekNumber { get; set; }

        internal bool WonMatchup { get; set; }
    }
}
