namespace SleeperPowerRankings.Analysis;

/// <summary>Small statistical helpers shared across the analysis.</summary>
internal static class Statistics
{
    /// <summary>
    /// Probability that a standard normal falls below <paramref name="z"/>.
    /// Abramowitz and Stegun 7.1.26, accurate to about 1e-7 — far beyond what a percentage
    /// rounded to a whole number needs.
    /// </summary>
    internal static double NormalCdf(double z)
    {
        var sign = z < 0 ? -1 : 1;
        var x = Math.Abs(z) / Math.Sqrt(2);

        const double a1 = 0.254829592;
        const double a2 = -0.284496736;
        const double a3 = 1.421413741;
        const double a4 = -1.453152027;
        const double a5 = 1.061405429;
        const double p = 0.3275911;

        var t = 1.0 / (1.0 + p * x);
        var erf = 1.0 - ((((a5 * t + a4) * t + a3) * t + a2) * t + a1) * t * Math.Exp(-x * x);

        return 0.5 * (1.0 + sign * erf);
    }

    /// <summary>
    /// How often a team scoring <paramref name="mean"/> with spread <paramref name="stdDev"/>
    /// outscores one averaging <paramref name="opponentMean"/>.
    /// <para>
    /// The difference of two normals is itself normal, with the variances adding — which is
    /// why a big lead in average points is worth less than it looks when weekly scores swing
    /// as widely as they do in fantasy football.
    /// </para>
    /// </summary>
    internal static double WinProbability(
        double mean, double stdDev, double opponentMean, double opponentStdDev)
    {
        var combinedSpread = Math.Sqrt(stdDev * stdDev + opponentStdDev * opponentStdDev);

        // With no spread at all it comes down to who scores more.
        if (combinedSpread <= 0)
        {
            return mean > opponentMean ? 1 : mean < opponentMean ? 0 : 0.5;
        }

        return NormalCdf((mean - opponentMean) / combinedSpread);
    }
}
