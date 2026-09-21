using SleeperPowerRankings.History;

namespace SleeperPowerRankings.Tests;

public class HistoryAnalyzerTests
{
    /// <summary>
    /// A finished season where the top <paramref name="playoffTeams"/> by record qualified,
    /// which is how Sleeper decides it.
    /// </summary>
    private static SeasonOutcome Season(
        int season, int teams = 10, int playoffTeams = 6, int championSeed = 1)
    {
        var outcomes = Enumerable.Range(0, teams).Select(i => new TeamOutcome
        {
            RosterId = i + 1,
            Manager = $"mgr{i}",
            TeamName = $"Team {i}",
            Wins = teams + 2 - i,
            Losses = i,
            Ties = 0,
            PointsFor = 1600 - i * 20,
            MadePlayoffs = i < playoffTeams,
            WonChampionship = i == championSeed - 1,
            WasRunnerUp = false,
            StandingsPosition = i + 1,
            PointsRank = i + 1,
        }).ToList();

        return new SeasonOutcome
        {
            Season = season,
            LeagueId = $"{season}",
            PlayoffTeams = playoffTeams,
            Teams = outcomes,
        };
    }

    [Fact]
    public void Analyze_CountsSeasonsAndTeamSeasons()
    {
        var insights = HistoryAnalyzer.Analyze([Season(2023), Season(2024)]);

        Assert.Equal(2, insights.SeasonsAnalyzed);
        Assert.Equal(20, insights.TeamSeasons);
        Assert.Equal("2023-2024 to 2024-2025", insights.SeasonRange);
    }

    [Fact]
    public void ByWins_SeparatesTheRecordsThatQualifiedFromThoseThatDidNot()
    {
        var insights = HistoryAnalyzer.Analyze([Season(2023)]);

        Assert.All(insights.ByWins, row => Assert.InRange(row.Rate, 0, 1));

        // Every qualifying record beat every missing one in this construction.
        var best = insights.ByWins.Where(w => w.Made > 0).Min(w => w.Wins);
        var worst = insights.ByWins.Where(w => w.Made < w.Total).Max(w => w.Wins);
        Assert.True(best > worst);
    }

    [Fact]
    public void WinsThatAlwaysQualify_IsOneBetterThanTheBestRecordThatMissed()
    {
        var insights = HistoryAnalyzer.Analyze([Season(2023)]);

        Assert.Equal(insights.MostWinsEverOut + 1, insights.WinsThatAlwaysQualify);
    }

    [Fact]
    public void Champions_AreListedWithTheirSeedAndRecord()
    {
        var insights = HistoryAnalyzer.Analyze([Season(2023, championSeed: 4)]);

        var champion = Assert.Single(insights.Champions);
        Assert.Equal(4, champion.Seed);
        Assert.Equal(2023, champion.Season);
    }

    [Fact]
    public void CutLines_RecordTheBestRecordLeftOutOfEachSeason()
    {
        var insights = HistoryAnalyzer.Analyze([Season(2023), Season(2024)]);

        Assert.Equal(2, insights.CutLines.Count);
        Assert.All(insights.CutLines, line =>
            Assert.True(line.FewestWinsIn > line.MostWinsOut));
    }

    [Fact]
    public void QualifyingRateForWins_AnswersOnlyForRecordsInTheSample()
    {
        var insights = HistoryAnalyzer.Analyze([Season(2023)]);

        Assert.Null(insights.QualifyingRateForWins(999));
        Assert.NotNull(insights.QualifyingRateForWins(insights.ByWins[0].Wins));
    }

    [Fact]
    public void NoSeasons_ProducesAnEmptyButUsableResult()
    {
        var insights = HistoryAnalyzer.Analyze([]);

        Assert.Equal(0, insights.SeasonsAnalyzed);
        Assert.Empty(insights.ByWins);
        Assert.Empty(insights.Champions);
        Assert.Null(insights.WinsThatAlwaysQualify);
    }
}
