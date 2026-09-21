namespace SleeperPowerRankings.Analysis;

/// <summary>
/// The league's power-score formula, in one place so a score reconstructed from a previous
/// season is computed exactly the same way as this week's. Any drift between the two would
/// make the historical comparison meaningless.
/// </summary>
internal static class PowerScoreFormula
{
    /// <summary>
    /// Wins are worth 0.6 each, the starter average 0.3, plus a bonus that rewards teams
    /// carrying a lot of unused bench production. Ties count as half a win.
    /// </summary>
    internal static double Calculate(double wins, double ties, double averageStarterScore, double averageBenchScore)
    {
        if (averageStarterScore <= 0)
        {
            return 0;
        }

        var benchToStarterRatio = averageBenchScore / averageStarterScore;
        var performanceAdjustment = averageStarterScore * (1 + benchToStarterRatio) * 0.1;

        return (wins + ties * 0.5) * 0.6 + averageStarterScore * 0.3 + performanceAdjustment;
    }
}
