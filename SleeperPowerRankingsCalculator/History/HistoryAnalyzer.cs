namespace SleeperPowerRankings.History;

/// <summary>
/// Turns finished seasons into the figures the report quotes.
/// </summary>
/// <remarks>
/// One thing deliberately is not measured: the qualifying rate by final standings position.
/// The playoff field is defined as the top N by record with points breaking ties, so that
/// statistic is true by construction and says nothing. Everything here is a question the
/// standings do not already answer.
/// </remarks>
internal static class HistoryAnalyzer
{
    internal static HistoryInsights Analyze(IReadOnlyList<SeasonOutcome> seasons)
    {
        var teams = seasons.SelectMany(s => s.Teams).ToList();

        var insights = new HistoryInsights
        {
            SeasonsAnalyzed = seasons.Count,
            TeamSeasons = teams.Count,
            SeasonRange = seasons.Count == 0
                ? "no finished seasons"
                : $"{seasons[0].SeasonLabel} to {seasons[^1].SeasonLabel}",
            ByWins = ByWins(teams),
            ByPointsBand = ByPointsBand(seasons),
            CutLines = CutLines(seasons),
            Champions = Champions(seasons),
            FewestWinsEverIn = teams.Where(t => t.MadePlayoffs).Select(t => t.Wins).DefaultIfEmpty(0).Min(),
            MostWinsEverOut = teams.Where(t => !t.MadePlayoffs).Select(t => t.Wins).DefaultIfEmpty(0).Max(),
            WinsThatAlwaysQualify = WinsThatAlwaysQualify(teams),
            TopScorerMissed = seasons.Count(s =>
                s.Teams.Any(t => t.PointsRank == 1 && !t.MadePlayoffs)),
            LowScorerMadeIt = seasons.Sum(s =>
                s.Teams.Count(t => t.MadePlayoffs && t.PointsRank > s.Teams.Count / 2)),
        };

        return insights;
    }

    private static List<WinsOutcome> ByWins(List<TeamOutcome> teams) =>
        teams
            .GroupBy(t => t.Wins)
            .OrderBy(g => g.Key)
            .Select(g => new WinsOutcome(g.Key, g.Count(t => t.MadePlayoffs), g.Count()))
            .ToList();

    /// <summary>
    /// Buckets teams by where they finished in scoring, which — unlike the standings —
    /// is not what the playoff field is chosen on, so the rates are informative.
    /// </summary>
    private static List<PointsBandOutcome> ByPointsBand(IReadOnlyList<SeasonOutcome> seasons)
    {
        var bands = new (string Name, Func<int, int, bool> Matches)[]
        {
            ("Top 3 scorers", (rank, _) => rank <= 3),
            ("Upper half", (rank, count) => rank > 3 && rank <= count / 2),
            ("Lower half", (rank, count) => rank > count / 2 && rank <= count - 3),
            ("Bottom 3 scorers", (rank, count) => rank > count - 3),
        };

        return bands
            .Select(band =>
            {
                var matching = seasons
                    .SelectMany(s => s.Teams.Select(t => (Team: t, Count: s.Teams.Count)))
                    .Where(x => band.Matches(x.Team.PointsRank, x.Count))
                    .ToList();

                return new PointsBandOutcome(
                    band.Name,
                    matching.Count(x => x.Team.MadePlayoffs),
                    matching.Count);
            })
            .Where(b => b.Total > 0)
            .ToList();
    }

    private static List<SeasonCutLine> CutLines(IReadOnlyList<SeasonOutcome> seasons) =>
        seasons.Select(s => new SeasonCutLine(
            s.Season,
            s.PlayoffTeams,
            s.Teams.Where(t => t.MadePlayoffs).Select(t => t.Wins).DefaultIfEmpty(0).Min(),
            s.Teams.Where(t => !t.MadePlayoffs).Select(t => t.Wins).DefaultIfEmpty(0).Max(),
            s.Teams.Where(t => t.MadePlayoffs).Select(t => t.PointsFor).DefaultIfEmpty(0).Min()))
            .ToList();

    private static List<ChampionProfile> Champions(IReadOnlyList<SeasonOutcome> seasons) =>
        seasons
            .Select(s => (Season: s.Season, Champion: s.Teams.FirstOrDefault(t => t.WonChampionship)))
            .Where(x => x.Champion is not null)
            .Select(x => new ChampionProfile(
                x.Season,
                x.Champion!.Manager,
                x.Champion.StandingsPosition,
                x.Champion.Wins,
                x.Champion.Losses,
                x.Champion.PointsRank))
            .ToList();

    /// <summary>
    /// The lowest win total from which every team in the sample qualified. Null when even
    /// the best record on record has missed out.
    /// </summary>
    private static int? WinsThatAlwaysQualify(List<TeamOutcome> teams)
    {
        if (teams.Count == 0)
        {
            return null;
        }

        var missed = teams.Where(t => !t.MadePlayoffs).Select(t => t.Wins).ToList();
        var threshold = (missed.Count == 0 ? 0 : missed.Max()) + 1;

        return teams.Any(t => t.Wins >= threshold) ? threshold : null;
    }

}
