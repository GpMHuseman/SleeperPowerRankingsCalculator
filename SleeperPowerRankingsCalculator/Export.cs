using Microsoft.VisualBasic;
using OfficeOpenXml;
using SleeperPowerRankingsCalculator.Models;

namespace SleeperPowerRankingsCalculator
{
    internal class Export
    {
        internal static string ExportToExcel(List<Team> teams, int currentWeek)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                var startYear = DateAndTime.Now.Year;
                var endYear = DateAndTime.Now.Year;

                if (DateTime.Now.Month > 5)
                {
                    endYear++;
                }
                else
                {
                   startYear--;
                }
            using (ExcelPackage excelPackage = new ExcelPackage())
            {

                excelPackage.Workbook.Properties.Title = $"{startYear}-{endYear} Power Rankings";

                ExcelWorksheet MainSheet = excelPackage.Workbook.Worksheets.Add("Main");

                MainSheet.Cells["A1"].Value = "Team";

                MainSheet.Cells["B1"].Value = "Week 1 Starters";
                MainSheet.Cells["C1"].Value = "Week 1 Bench";

                MainSheet.Cells["D1"].Value = "Week 2 Starters";
                MainSheet.Cells["E1"].Value = "Week 2 Bench";

                MainSheet.Cells["F1"].Value = "Week 3 Starters";
                MainSheet.Cells["G1"].Value = "Week 3 Bench";

                MainSheet.Cells["H1"].Value = "Week 4 Starters";
                MainSheet.Cells["I1"].Value = "Week 4 Bench";

                MainSheet.Cells["J1"].Value = "Week 5 Starters";
                MainSheet.Cells["K1"].Value = "Week 5 Bench";

                MainSheet.Cells["L1"].Value = "Week 6 Starters";
                MainSheet.Cells["M1"].Value = "Week 6 Bench";

                MainSheet.Cells["N1"].Value = "Week 7 Starters";
                MainSheet.Cells["O1"].Value = "Week 7 Bench";

                MainSheet.Cells["P1"].Value = "Week 8 Starters";
                MainSheet.Cells["Q1"].Value = "Week 8 Bench";

                MainSheet.Cells["R1"].Value = "Week 9 Starters";
                MainSheet.Cells["S1"].Value = "Week 9 Bench";

                MainSheet.Cells["T1"].Value = "Week 10 Starters";
                MainSheet.Cells["U1"].Value = "Week 10 Bench";

                MainSheet.Cells["V1"].Value = "Week 11 Starters";
                MainSheet.Cells["W1"].Value = "Week 11 Bench";

                MainSheet.Cells["X1"].Value = "Week 12 Starters";
                MainSheet.Cells["Y1"].Value = "Week 12 Bench";

                MainSheet.Cells["Z1"].Value = "Week 13 Starters";
                MainSheet.Cells["AA1"].Value = "Week 13 Bench";

                MainSheet.Cells["AB1"].Value = "Week 14 Starters";
                MainSheet.Cells["AC1"].Value = "Week 14 Bench";

                MainSheet.Cells["AD1"].Value = "Week 15 Starters";
                MainSheet.Cells["AE1"].Value = "Week 15 Bench";

                MainSheet.Cells["AF1"].Value = "Average Starter Score";
                MainSheet.Cells["AG1"].Value = "Average Bench Score";

                MainSheet.Cells["AH1"].Value = "Power Ranking Score";

                MainSheet.Cells["AI1"].Value = "Record";

                MainSheet.Cells["AJ1"].Value = "Playoff Chances";

                MainSheet.Cells["AK1"].Value = "Projected Record";

                var excelColumnArray = new string[] { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z", "AA", "AB", "AC", "AD", "AE", "AF", "AG", "AH", "AI", "AJ", "AK", "AL" };

                for (int i = 0; i < teams.Count; i++)
                {
                    var t = i + 3;
                    MainSheet.Cells["A" + t].Value = teams.ToArray()[i].Name;
                    var teamList = teams.ToList();
                    for (int w = 1; w < teamList[i].Weeks.Count + 1; w++)
                    {
                        var wk = w - 1;
                        var column = excelColumnArray[w * 2 - 1];
                        MainSheet.Cells[column + t].Value = teams.ToArray()[i].Weeks.ToArray()[wk].StartersScore;
                        column = excelColumnArray[w * 2];
                        MainSheet.Cells[column + t].Value = teams.ToArray()[i].Weeks.ToArray()[wk].BenchScore;
                    }
                    MainSheet.Cells["AF" + t].Value = teams.ToArray()[i].AverageStarterScore;
                    MainSheet.Cells["AG" + t].Value = teams.ToArray()[i].AverageBenchScore;


                    MainSheet.Cells["AH" + t].Value = Math.Round(teams.ToArray()[i].PowerRankingScore, 3);

                    var wins = teams.ToArray()[i].Wins;
                    var losses = teams.ToArray()[i].Losses;

                    MainSheet.Cells["AI" + t].Value = $"{wins}-{losses}";

                    MainSheet.Cells["AJ" + t].Value = $"{Math.Round(teams.ToArray()[i].ProjectedPlayoffOdds, 3)}%";

                    MainSheet.Cells["AK" + t].Value = $"{teams.ToArray()[i].AverageProjectedWins}-{14 - teams.ToArray()[i].AverageProjectedLosses}";
                }

                MainSheet.Cells.AutoFitColumns();

                var filePath = @"F:\Users\mikeh\Desktop\Automated Power Rankings\"+startYear+"-"+endYear+"\\Week " + currentWeek + " "+startYear+"-"+endYear+" Power Rankings-" + DateTime.Now.Millisecond + ".xlsx";
                Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                FileInfo fileInfo = new FileInfo(filePath);
                excelPackage.SaveAs(fileInfo);
            }
            Console.WriteLine("Finished");
            return "Finished: \r\n File written to: F:\\Users\\mikeh\\Desktop\\Automated Power Rankings\\"+startYear+" - "+endYear+"\\Week " + currentWeek + " "+startYear+" - "+endYear+" Power Rankings-" + DateTime.Now.Millisecond + ".xlsx";
        }
    }
}
