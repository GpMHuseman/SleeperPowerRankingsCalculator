using SleeperPowerRankings.Sleeper;

namespace SleeperPowerRankings.History;

/// <summary>Loads previous seasons and works out what they say about this one.</summary>
/// <remarks>
/// Everything comes from Sleeper. Earlier versions also read power-rankings workbooks the
/// tool had written in past seasons, but that turned out to be unnecessary: Sleeper keeps
/// every week's scoring for every previous season, so the scores can be rebuilt from source
/// — and the rebuild reproduced the archived workbooks exactly. Rebuilding also gives every
/// week of a season rather than only the one a file happened to be saved at.
/// </remarks>
internal static class HistoryService
{
    /// <summary>
    /// Returns null when the league has no finished seasons behind it, or when the history
    /// could not be read. History is a bonus on top of the rankings, so a failure here
    /// never fails the run.
    /// </summary>
    internal static async Task<HistoryInsights?> LoadAsync(
        SleeperClient client,
        string leagueId,
        int currentWeek,
        CancellationToken ct)
    {
        try
        {
            var seasons = await new HistoryLoader(client).LoadPreviousSeasonsAsync(leagueId, ct);

            if (seasons.Count == 0)
            {
                return null;
            }

            return HistoryAnalyzer.Analyze(seasons) with
            {
                PowerCalibration = await CalibrateAsync(client, seasons, currentWeek, ct),
            };
        }
        catch (Exception ex) when (ex is SleeperApiException or IOException)
        {
            return null;
        }
    }

    /// <summary>
    /// Rebuilds every previous season's power scores at the same week as this report and
    /// works out what a given score has been worth. Comparing like week with like week is
    /// what makes the score's value readable at all.
    /// </summary>
    private static async Task<PowerScoreCalibration?> CalibrateAsync(
        SleeperClient client,
        IReadOnlyList<SeasonOutcome> seasons,
        int currentWeek,
        CancellationToken ct)
    {
        if (seasons.Count == 0 || currentWeek < 1)
        {
            return null;
        }

        var reconstructor = new PowerScoreReconstructor(new Domain.LeagueLoader(client));

        // Every week, not a sample of them. The loader already fetches the whole season, so
        // each extra cut-off is free, and pooling them is what gives the bands enough
        // observations to mean anything.
        var cutoffs = Enumerable.Range(1, MaxWeek).ToList();
        var byWeek = new Dictionary<int, List<ReconstructedTeam>>();

        foreach (var season in seasons)
        {
            foreach (var (week, teams) in await reconstructor.RebuildAsync(season, cutoffs, ct))
            {
                if (!byWeek.TryGetValue(week, out var bucket))
                {
                    byWeek[week] = bucket = [];
                }

                bucket.AddRange(teams);
            }
        }

        if (byWeek.Count == 0)
        {
            return null;
        }

        var weeks = byWeek.Keys.Order().ToList();

        var separation = weeks
            .Select(w => PowerCalibrator.Separation(byWeek[w], w))
            .ToList();

        var averages = weeks
            .Select(w => new WeeklyAverage(w, byWeek[w].Average(t => t.PowerScore), byWeek[w].Count))
            .ToList();

        var pooled = weeks.SelectMany(w => byWeek[w]).ToList();

        return PowerCalibrator.Calibrate(pooled, currentWeek, seasons.Count, separation, averages);
    }

    /// <summary>
    /// The longest regular season worth asking for. Each season is trimmed to its own
    /// length during the rebuild, so asking high costs nothing.
    /// </summary>
    private const int MaxWeek = 18;
}
