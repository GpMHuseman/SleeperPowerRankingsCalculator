using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SleeperPowerRankingsCalculator.Models
{
    internal static class Calculations
    {
        internal static double CalculateAverage(IEnumerable<double> scores, int numberOfWeeks)
        {
            var scoreTotal = 0.0;
            foreach (var score in scores)
            {
                scoreTotal += score;
            }

            return scoreTotal / numberOfWeeks;
        }

        internal static double CalculatePowerScore(double averageStarterScore, double averageBenchScore, int wins)
        {
            var scoreRatio = averageBenchScore / averageStarterScore;
            var performanceAdjustment = averageStarterScore * (1 + (scoreRatio)) *.1;
            var powerScore = (wins * .6) + (averageStarterScore * .3) + performanceAdjustment;
            return powerScore;
        }
    }
}
