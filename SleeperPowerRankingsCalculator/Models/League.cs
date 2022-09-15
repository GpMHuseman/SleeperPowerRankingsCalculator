using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SleeperPowerRankingsCalculator.Models
{
    internal class League
    {
        internal League()
        { }

        internal ICollection<Team> Teams { get; set; } = new List<Team>();
    }
}
