using SleeperPowerRankingsCalculator.Models;

namespace SleeperPowerRankingsCalculator.Interfaces
{
    internal interface IExport
    {
        string ExportToExcel(List<Team> teams, int currentWeek);
    }
}
