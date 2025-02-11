using SleeperPowerRankingsCalculator.Interfaces;
using SleeperPowerRankingsCalculator.Models;

namespace SleeperPowerRankingsCalculator
{
    internal class Save : IExport
    {
        public string ExportToExcel(List<Team> teams, int currentWeek)
        {
            return Export.ExportToExcel(teams, currentWeek);
        }
    }
}
