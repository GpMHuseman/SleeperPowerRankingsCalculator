namespace SleeperPowerRankings.Reporting;

/// <summary>Where the generated files ended up.</summary>
internal readonly record struct WrittenReports(string ExcelPath, string HtmlPath);

/// <summary>Writes every output format for a finished report under one shared base name.</summary>
internal static class ReportWriter
{
    internal static WrittenReports WriteAll(RankingReport report, string outputRoot)
    {
        var basePath = OutputPaths.BuildBasePath(outputRoot, report.League, "xlsx", "html");
        var excelPath = $"{basePath}.xlsx";
        var htmlPath = $"{basePath}.html";

        ExcelReport.Write(report, excelPath);
        HtmlReport.Write(report, htmlPath);

        return new WrittenReports(excelPath, htmlPath);
    }
}
