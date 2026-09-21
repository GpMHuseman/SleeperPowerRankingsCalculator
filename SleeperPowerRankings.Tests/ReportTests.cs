using SleeperPowerRankings.Analysis;
using SleeperPowerRankings.Domain;
using SleeperPowerRankings.Reporting;
using SleeperPowerRankings.Simulation;

namespace SleeperPowerRankings.Tests;

public class ReportTests : IDisposable
{
    /// <summary>ESC, written as a code point so no control character sits in this file.</summary>
    private const char Escape = (char)27;

    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "sleeper-report-tests",
        Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    private static RankingReport BuildReport(int currentWeek = 7)
    {
        var league = TestLeague.Settings(currentWeek);
        var teams = TestLeague.Teams(currentWeek);

        RankingCalculator.Calculate(teams);
        SeasonSimulator.Run(teams, league, iterations: 500);

        return RankingReport.Create(league, teams, iterations: 500);
    }

    [Fact]
    public void Report_RanksTeamsByPowerScoreDescending()
    {
        var report = BuildReport();

        Assert.Equal(TestLeague.TeamCount, report.Teams.Count);
        Assert.Equal(Enumerable.Range(1, TestLeague.TeamCount), report.Teams.Select(t => t.Rank));

        var scores = report.Teams.Select(t => t.Team.PowerScore).ToList();
        Assert.Equal(scores.OrderByDescending(s => s), scores);
    }

    [Fact]
    public void Report_ListsOnlyTheWeeksThatHaveBeenPlayed()
    {
        const int currentWeek = 4;
        var report = BuildReport(currentWeek);

        Assert.Equal(Enumerable.Range(1, currentWeek), report.PlayedWeekNumbers);
    }

    [Fact]
    public void ExcelReport_WritesAWorkbookWithAllThreeSheets()
    {
        var report = BuildReport();
        var path = Path.Combine(_directory, "rankings.xlsx");

        ExcelReport.Write(report, path);

        Assert.True(File.Exists(path));
        Assert.True(new FileInfo(path).Length > 0);

        using var workbook = new ClosedXML.Excel.XLWorkbook(path);
        Assert.Equal(
            ["Power Rankings", "Weekly Scores", "Projections"],
            workbook.Worksheets.Select(w => w.Name));

        // Header row plus one row per team.
        var sheet = workbook.Worksheet("Power Rankings");
        Assert.Equal(TestLeague.TeamCount + 1, sheet.LastRowUsed()!.RowNumber());
    }

    [Fact]
    public void ExcelReport_GeneratesOneColumnPairPerPlayedWeek()
    {
        const int currentWeek = 5;
        var report = BuildReport(currentWeek);
        var path = Path.Combine(_directory, "weeks.xlsx");

        ExcelReport.Write(report, path);

        using var workbook = new ClosedXML.Excel.XLWorkbook(path);
        var sheet = workbook.Worksheet("Weekly Scores");

        // Team, Manager, two columns per week, then five summary columns.
        Assert.Equal(2 + currentWeek * 2 + 5, sheet.LastColumnUsed()!.ColumnNumber());
        Assert.Equal($"Week {currentWeek} Bench", sheet.Cell(1, 2 + currentWeek * 2).GetString());
    }

    [Fact]
    public void HtmlReport_WritesASelfContainedPage()
    {
        var report = BuildReport();
        var path = Path.Combine(_directory, "rankings.html");

        HtmlReport.Write(report, path);

        var html = File.ReadAllText(path);

        Assert.StartsWith("<!doctype html>", html);
        Assert.Contains("</html>", html);

        // Nothing may be fetched at view time.
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("src=\"http", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("href=\"http", html, StringComparison.OrdinalIgnoreCase);

        Assert.All(report.Teams, ranked => Assert.Contains(ranked.Team.Name, html));
    }

    [Fact]
    public void HtmlReport_EscapesTeamNamesThatContainMarkup()
    {
        var league = TestLeague.Settings(currentWeek: 3);
        var teams = TestLeague.Teams(currentWeek: 3);
        teams[0].Name = "<script>alert('x')</script>";

        RankingCalculator.Calculate(teams);
        var report = RankingReport.Create(league, teams, iterations: 1);
        var path = Path.Combine(_directory, "escaped.html");

        HtmlReport.Write(report, path);
        var html = File.ReadAllText(path);

        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public void PlainTextSummary_CarriesNoEscapeSequences()
    {
        // This string goes straight into the desktop app's text box, where an escape
        // sequence would show up as literal garbage rather than as colour.
        var summary = ConsoleReport.RenderPlainText(BuildReport());

        Assert.DoesNotContain(Escape, summary);
        Assert.DoesNotContain($"{Escape}[", summary, StringComparison.Ordinal);
    }

    [Fact]
    public void PlainTextSummary_ListsEveryTeamAndTheProjectionBasis()
    {
        var report = BuildReport();
        var summary = ConsoleReport.RenderPlainText(report);

        Assert.Contains(report.League.Name, summary);
        Assert.All(report.Teams, ranked => Assert.Contains(ranked.Team.Name, summary));
        Assert.Contains(report.ProjectionBasis, summary);
    }

    [Fact]
    public void ReportWriter_WritesBothFormatsUnderOneSharedName()
    {
        var written = ReportWriter.WriteAll(BuildReport(), _directory);

        Assert.True(File.Exists(written.ExcelPath));
        Assert.True(File.Exists(written.HtmlPath));

        // The pair must stay named alike so they are obviously the same run.
        Assert.Equal(
            Path.GetFileNameWithoutExtension(written.ExcelPath),
            Path.GetFileNameWithoutExtension(written.HtmlPath));
    }

    [Fact]
    public void OutputPaths_SuffixesRatherThanOverwritingAndKeepsFormatsInStep()
    {
        var league = TestLeague.Settings(currentWeek: 3);

        var first = OutputPaths.BuildBasePath(_directory, league, "xlsx", "html");
        Directory.CreateDirectory(Path.GetDirectoryName(first)!);
        File.WriteAllText($"{first}.xlsx", "taken");

        var second = OutputPaths.BuildBasePath(_directory, league, "xlsx", "html");

        Assert.NotEqual(first, second);
        Assert.EndsWith("(2)", second);

        // Both formats move together, so the pair stays consistently named.
        Assert.False(File.Exists($"{second}.xlsx"));
        Assert.False(File.Exists($"{second}.html"));
    }
}
