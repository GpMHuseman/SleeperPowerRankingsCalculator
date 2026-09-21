using SleeperPowerRankings.Domain;
using SleeperPowerRankings.Reporting;
using SleeperPowerRankings.Simulation;

namespace SleeperPowerRankings.Analysis;

/// <summary>
/// The analysis every caller runs, in one place, so the console app and the desktop app
/// can never drift apart on how a ranking is produced.
/// </summary>
internal static class RankingsPipeline
{
    internal static async Task<RankingReport> BuildAsync(
        LeagueLoader loader,
        LeagueSettings league,
        int iterations,
        CancellationToken ct)
    {
        var teams = await loader.LoadTeamsAsync(league, ct);

        if (teams.Count == 0)
        {
            throw new Sleeper.SleeperApiException("The league returned no teams.");
        }

        league = LeagueLoader.Reconcile(league, teams);

        RankingCalculator.Calculate(teams);
        SeasonSimulator.Run(teams, league, iterations);

        return RankingReport.Create(league, teams, iterations);
    }
}
