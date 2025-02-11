using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SleeperPowerRankingsCalculator.Models
{
    internal class AllTeamsProjections
    {
        internal AllTeamsProjections() { }

        internal List<Team> Teams { get; set; } = new List<Team>();

        internal int ProjectionIteration { get; set; }
    }
}
