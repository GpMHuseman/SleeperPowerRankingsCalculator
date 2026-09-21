using ClosedXML.Excel;
using SleeperPowerRankings.Domain;

namespace SleeperPowerRankings.Reporting;

/// <summary>
/// Writes the workbook. Week columns are generated from the weeks actually played
/// rather than the fixed A1..AK1 header block the previous version hand-maintained.
/// </summary>
internal static class ExcelReport
{
    private static readonly XLColor HeaderFill = XLColor.FromHtml("#1F2937");
    private static readonly XLColor HeaderText = XLColor.White;
    private static readonly XLColor PlayoffFill = XLColor.FromHtml("#ECFDF5");
    private static readonly XLColor BandFill = XLColor.FromHtml("#F8FAFC");

    internal static void Write(RankingReport report, string filePath)
    {
        using var workbook = new XLWorkbook();
        workbook.Properties.Title = report.Title;
        workbook.Properties.Author = "Sleeper Power Rankings";

        WriteRankingsSheet(workbook, report);
        WriteWeeklyScoresSheet(workbook, report);
        WriteProjectionsSheet(workbook, report);

        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        workbook.SaveAs(filePath);
    }

    private static void WriteRankingsSheet(XLWorkbook workbook, RankingReport report)
    {
        var sheet = workbook.Worksheets.Add("Power Rankings");

        string[] headers =
        [
            "Rank", "Team", "Manager", "Division", "Record", "Points For", "Points Against",
            "Power Score", "Avg Starters", "Avg Bench", "Lineup Efficiency",
            "All-Play Record", "Luck", "Playoff Odds", "Division Odds", "Projected Record",
        ];

        WriteHeaders(sheet, headers);

        var row = 2;
        foreach (var (rank, team) in report.Teams)
        {
            sheet.Cell(row, 1).Value = rank;
            sheet.Cell(row, 2).Value = team.Name;
            sheet.Cell(row, 3).Value = team.Manager;
            sheet.Cell(row, 4).Value = team.Division > 0 ? team.Division.ToString() : "—";
            sheet.Cell(row, 5).Value = team.Record;
            sheet.Cell(row, 6).Value = Math.Round(team.PointsFor, 2);
            sheet.Cell(row, 7).Value = Math.Round(team.PointsAgainst, 2);
            sheet.Cell(row, 8).Value = Math.Round(team.PowerScore, 3);
            sheet.Cell(row, 9).Value = Math.Round(team.AverageStarterScore, 2);
            sheet.Cell(row, 10).Value = Math.Round(team.AverageBenchScore, 2);
            sheet.Cell(row, 11).Value = team.LineupEfficiency;
            sheet.Cell(row, 12).Value = team.AllPlayRecord;
            sheet.Cell(row, 13).Value = team.LuckRating;
            sheet.Cell(row, 14).Value = team.PlayoffOdds / 100.0;
            sheet.Cell(row, 15).Value = team.DivisionTitleOdds / 100.0;
            sheet.Cell(row, 16).Value = team.ProjectedRecord;

            sheet.Cell(row, 11).Style.NumberFormat.Format = "0.0%";
            sheet.Cell(row, 13).Style.NumberFormat.Format = "+0.0%;-0.0%;0.0%";
            sheet.Cell(row, 14).Style.NumberFormat.Format = "0.0%";
            sheet.Cell(row, 15).Style.NumberFormat.Format = "0.0%";

            // Tint the rows currently holding a playoff berth.
            if (rank <= report.League.PlayoffTeams)
            {
                sheet.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = PlayoffFill;
            }

            row++;
        }

        // Colour scale makes the playoff picture readable at a glance.
        sheet.Range(2, 14, row - 1, 14).AddConditionalFormat()
            .ColorScale()
            .LowestValue(XLColor.FromHtml("#FCA5A5"))
            .Midpoint(XLCFContentType.Percent, 50, XLColor.FromHtml("#FDE68A"))
            .HighestValue(XLColor.FromHtml("#86EFAC"));

        Finish(sheet, headers.Length, row - 1);
    }

    private static void WriteWeeklyScoresSheet(XLWorkbook workbook, RankingReport report)
    {
        var sheet = workbook.Worksheets.Add("Weekly Scores");
        var weeks = report.PlayedWeekNumbers;

        var headers = new List<string> { "Team", "Manager" };
        foreach (var week in weeks)
        {
            headers.Add($"Week {week} Starters");
            headers.Add($"Week {week} Bench");
        }

        headers.AddRange(["Avg Starters", "Avg Bench", "Std Dev", "Best Week", "Worst Week"]);
        WriteHeaders(sheet, headers);

        var row = 2;
        foreach (var (_, team) in report.Teams)
        {
            sheet.Cell(row, 1).Value = team.Name;
            sheet.Cell(row, 2).Value = team.Manager;

            var column = 3;
            foreach (var weekNumber in weeks)
            {
                var week = team.Weeks.FirstOrDefault(w => w.WeekNumber == weekNumber && w.Played);

                if (week is not null)
                {
                    sheet.Cell(row, column).Value = Math.Round(week.StartersScore, 2);
                    sheet.Cell(row, column + 1).Value = Math.Round(week.BenchScore, 2);
                }

                column += 2;
            }

            var played = team.PlayedWeeks.ToList();
            sheet.Cell(row, column).Value = Math.Round(team.AverageStarterScore, 2);
            sheet.Cell(row, column + 1).Value = Math.Round(team.AverageBenchScore, 2);
            sheet.Cell(row, column + 2).Value = Math.Round(team.StarterScoreStdDev, 2);
            sheet.Cell(row, column + 3).Value = played.Count > 0 ? Math.Round(played.Max(w => w.StartersScore), 2) : 0;
            sheet.Cell(row, column + 4).Value = played.Count > 0 ? Math.Round(played.Min(w => w.StartersScore), 2) : 0;

            if (row % 2 == 0)
            {
                sheet.Range(row, 1, row, headers.Count).Style.Fill.BackgroundColor = BandFill;
            }

            row++;
        }

        Finish(sheet, headers.Count, row - 1);
    }

    private static void WriteProjectionsSheet(XLWorkbook workbook, RankingReport report)
    {
        var sheet = workbook.Worksheets.Add("Projections");

        string[] headers =
        [
            "Rank", "Team", "Manager", "Current Record", "Projected Wins", "Projected Losses",
            "Projected Points", "Playoff Odds", "Division Odds", "Top Seed Odds",
        ];

        WriteHeaders(sheet, headers);

        var row = 2;
        foreach (var (rank, team) in report.Teams)
        {
            sheet.Cell(row, 1).Value = rank;
            sheet.Cell(row, 2).Value = team.Name;
            sheet.Cell(row, 3).Value = team.Manager;
            sheet.Cell(row, 4).Value = team.Record;
            sheet.Cell(row, 5).Value = Math.Round(team.AverageProjectedWins, 1);
            sheet.Cell(row, 6).Value = Math.Round(team.AverageProjectedLosses, 1);
            sheet.Cell(row, 7).Value = Math.Round(team.AverageProjectedPoints, 1);
            sheet.Cell(row, 8).Value = team.PlayoffOdds / 100.0;
            sheet.Cell(row, 9).Value = team.DivisionTitleOdds / 100.0;
            sheet.Cell(row, 10).Value = team.TopSeedOdds / 100.0;

            sheet.Range(row, 8, row, 10).Style.NumberFormat.Format = "0.0%";
            row++;
        }

        var note = sheet.Cell(row + 1, 1);
        note.Value = report.ProjectionBasis;
        note.Style.Font.Italic = true;
        note.Style.Font.FontColor = XLColor.Gray;

        Finish(sheet, headers.Length, row - 1);
    }

    private static void WriteHeaders(IXLWorksheet sheet, IReadOnlyList<string> headers)
    {
        for (var i = 0; i < headers.Count; i++)
        {
            var cell = sheet.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = HeaderText;
            cell.Style.Fill.BackgroundColor = HeaderFill;
            cell.Style.Alignment.WrapText = true;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }
    }

    private static void Finish(IXLWorksheet sheet, int columnCount, int lastRow)
    {
        sheet.SheetView.FreezeRows(1);
        sheet.Row(1).Height = 30;

        if (lastRow >= 1)
        {
            sheet.Range(1, 1, lastRow, columnCount).SetAutoFilter();
        }

        sheet.Columns(1, columnCount).AdjustToContents();

        // AdjustToContents can leave wrapped headers very wide; keep columns readable.
        foreach (var column in sheet.Columns(1, columnCount))
        {
            column.Width = Math.Clamp(column.Width, 9, 28);
        }
    }
}
