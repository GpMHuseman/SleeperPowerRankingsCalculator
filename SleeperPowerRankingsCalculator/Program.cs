using OfficeOpenXml;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Interactions;
using OpenQA.Selenium.Support.UI;
using SleeperPowerRankingsCalculator.Models;
using System.Collections.ObjectModel;

namespace SleeperPowerRankingsCalculator;

class Program
{
    static void Main(string[] args)
    {
        IWebDriver driver;
        WebDriverWait wait;
        IJavaScriptExecutor js;

        int currentWeek = 1; // Update this to the current week played

        Console.WriteLine("Start Reading Data");

        using (driver = new ChromeDriver("C:\\Chrome Driver\\"))
        {
            driver.Manage().Window.Maximize();
            js = (IJavaScriptExecutor)driver;
            js.ExecuteScript("document.body.style.zoom='75%'");
            wait = new WebDriverWait(driver, TimeSpan.FromSeconds(60));

            driver.Navigate().GoToUrl(""); //Get your league url and put it here

            wait.Until<bool>((d) => { return d.Title.Contains("Sleeper"); });


            IWebElement loginBox = driver.FindElement(By.CssSelector(".box-text-input:nth-child(1) input"));
            loginBox.SendKeys(""); //Enter your phone number or email

            IWebElement continueButton = driver.FindElement(By.ClassName("login-button"));
            continueButton.Click();
            Thread.Sleep(5000);

            IWebElement passwordBox = driver.FindElement(By.CssSelector(".box-text-input:nth-child(2) input"));
            passwordBox.SendKeys(""); //Enter your password

            IWebElement loginButton = driver.FindElement(By.ClassName("login-button"));
            loginButton.Click();
            Thread.Sleep(5000);

            /*
             * Below here is for debugging on previous years
             */

            /*IWebElement settingsButton = driver.FindElement(By.ClassName("settings-header-container"));
            settingsButton.Click();

            IWebElement previousLeaguesButton = driver.FindElement(By.CssSelector(".league-settings-panel .nav-item:nth-child(11)"));
            previousLeaguesButton.Click();
            Thread.Sleep(500);

            IWebElement lastYearsLeagueButton = driver.FindElement(By.CssSelector(".panel-with-sub-nav .panel-content div .item"));
            lastYearsLeagueButton.Click();
            Thread.Sleep(2000);*/

            IWebElement leagueLink = driver.FindElement(By.CssSelector(".league-panel-tabs-wrapper .item-tab:nth-child(3)"));
            leagueLink.Click();
            Thread.Sleep(1000);

            IWebElement weekSelector = driver.FindElement(By.ClassName("week-selector-dropdown"));
            weekSelector.Click();
            Thread.Sleep(500);

            var league = new League();
            ReadOnlyCollection<IWebElement> weeks = driver.FindElements(By.CssSelector(".week-selector-dropdown .week-items-container .week"));

            var matchupTeam1Score = 0.0;
            var matchupTeam2Score = 0.0;
            var matchupTeam1Name = string.Empty;
            var matchupTeam2Name = string.Empty;


            foreach (var week in weeks)
            {
                var intWeek = 0;
                    Actions action = new Actions(driver);
                try
                {
                    action.SendKeys(OpenQA.Selenium.Keys.Escape).Perform();
                    var weeksPlayed = 0;

                    IWebElement newWeekSelector = driver.FindElement(By.ClassName("week-selector-dropdown"));
                    newWeekSelector.Click();
                    Thread.Sleep(500);
                    var weekText = week.GetAttribute("innerHTML");
                    intWeek = Convert.ToInt32(weekText.Split(' ')[1]);
                    week.Click();
                    // Only do this for the first week of competition.
                    if (intWeek == 1)
                    {
                        IWebElement tempLeagLink = driver.FindElement(By.CssSelector(".league-panel-tabs-wrapper .item-tab:nth-child(3)"));
                        tempLeagLink.Click();
                    }
                    Thread.Sleep(2000);
                }
                catch (StaleElementReferenceException ex)
                {
                    var weeksPlayed = 0;
                    weekSelector = driver.FindElement(By.ClassName("week-selector-dropdown"));
                    weekSelector.Click();
                    Thread.Sleep(500);
                    var newWeeks = driver.FindElements(By.CssSelector(".week-selector-dropdown .week-items-container .week")).ToList();
                    newWeeks = newWeeks.Skip(league.Teams.FirstOrDefault().Weeks.Count).ToList();
                    var newWeek = newWeeks.FirstOrDefault();
                    var newWeekText = newWeek.GetAttribute("innerHTML");
                    intWeek = Convert.ToInt32(newWeekText.Split(' ')[1]);
                    newWeek.Click();
                    Thread.Sleep(2000);
                }

                if (intWeek > currentWeek)
                {
                    break;
                }
                ReadOnlyCollection<IWebElement> teamScore = driver.FindElements(By.CssSelector(".matchup-owner-item .roster-score-and-projection-matchup .score"));
                ReadOnlyCollection<IWebElement> teamName = driver.FindElements(By.CssSelector(".matchup-owner-item .meta .name"));
                ReadOnlyCollection<IWebElement> teamRecord = driver.FindElements(By.CssSelector(".matchup-owner-item .space-between .description"));


                //var teams = league.Teams;
                for (var i = 0; i < teamName.Count(); i++)
                {
                    var name = teamName[i].GetAttribute("innerHTML");
                    var score = teamScore[i].GetAttribute("innerHTML");
                    var record = teamRecord[i].GetAttribute("innerHTML");

                    var wins = Convert.ToInt32(record.Split('-')[0]);
                    var losses = Convert.ToInt32(record.Split('-')[1]);

                    var team = new Team(name);
                    if (league.Teams.Any(t => t.Name == name))
                    {
                        team = league.Teams.FirstOrDefault(t => t.Name == name);
                    }

                    if (Convert.ToDouble(score) > 0)
                    {
                        team.Wins = wins;
                        team.Losses = losses;

                        var teamWeek = new Week();
                        teamWeek.StartersScore = Convert.ToDouble(score);
                        teamWeek.WeekNumber = intWeek;

                        if (!team.Weeks.Any(tw => tw.WeekNumber == teamWeek.WeekNumber))
                        {
                            team.Weeks.Add(teamWeek);
                        }
                    }
                    if (!league.Teams.Any(lt => lt.Name == team.Name))
                    {
                        league.Teams.Add(team);
                    }
                }

                ReadOnlyCollection<IWebElement> weeklyTeamLinks = driver.FindElements(By.CssSelector(".league-matchup-row-item .user.reverse"));
                foreach (var teamLink in weeklyTeamLinks)
                 {
                    try
                    {
                        action = new Actions(driver);
                        action.SendKeys(OpenQA.Selenium.Keys.Escape).Perform();
                    }
                    catch (Exception ex)
                    {

                    }
                    teamLink.Click();
                    Thread.Sleep(2000);

                    matchupTeam1Name = driver.FindElement(By.CssSelector(".modal-item .matchup-header .user .meta .name")).GetAttribute("innerHTML");
                    matchupTeam2Name = driver.FindElement(By.CssSelector(".modal-item .matchup-header .user.reverse .meta .name")).GetAttribute("innerHTML");
                    matchupTeam1Score = 0.0;
                    matchupTeam2Score = 0.0;

                    ReadOnlyCollection<IWebElement> matchupBenchScores = driver.FindElements(By.CssSelector(".roster-matchup-tab-wrapper div:nth-child(3) .matchup-player-row-container .matchup-player-item .player-scoring .score"));
                    foreach (var matchupBenchScore in matchupBenchScores)
                    {
                        var score = matchupBenchScore.GetAttribute("innerHTML");
                        if (score == "-")
                        {
                            score = "0.00";
                        }
                        if (matchupBenchScores.IndexOf(matchupBenchScore) % 2 == 0)
                        {
                            matchupTeam1Score += Convert.ToDouble(score);
                        }
                        else
                        {
                            matchupTeam2Score += Convert.ToDouble(score);
                        }
                    }

                    league.Teams.FirstOrDefault(t => t.Name == matchupTeam1Name).Weeks.FirstOrDefault(w => w.WeekNumber == intWeek).BenchScore = matchupTeam1Score;
                    league.Teams.FirstOrDefault(t => t.Name == matchupTeam2Name).Weeks.FirstOrDefault(w => w.WeekNumber == intWeek).BenchScore = matchupTeam2Score;

                }
            }

            foreach (var team in league.Teams)
            {
                double teamStarterScore = 0.0;
                double teamBenchScore = 0.0;
                foreach (var teamWeek in team.Weeks)
                {
                    teamStarterScore += teamWeek.StartersScore;
                    teamBenchScore += teamWeek.BenchScore;
                }
                team.AverageStarterScore = teamStarterScore / currentWeek;
                team.AverageBenchScore = teamBenchScore / currentWeek;

                team.PowerRankingScore = Calculations.CalculatePowerScore(team.AverageStarterScore, team.AverageBenchScore, team.Wins);
            }

            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            using (ExcelPackage excelPackage = new ExcelPackage())
            {
                excelPackage.Workbook.Properties.Title = "2022-2023 Power Rankings";

                ExcelWorksheet worksheet = excelPackage.Workbook.Worksheets.Add("Main");

                worksheet.Cells["A1"].Value = "Team";

                worksheet.Cells["B1"].Value = "Week 1 Starters";
                worksheet.Cells["C1"].Value = "Week 1 Bench";

                worksheet.Cells["D1"].Value = "Week 2 Starters";
                worksheet.Cells["E1"].Value = "Week 2 Bench";

                worksheet.Cells["F1"].Value = "Week 3 Starters";
                worksheet.Cells["G1"].Value = "Week 3 Bench";

                worksheet.Cells["H1"].Value = "Week 4 Starters";
                worksheet.Cells["I1"].Value = "Week 4 Bench";

                worksheet.Cells["J1"].Value = "Week 5 Starters";
                worksheet.Cells["K1"].Value = "Week 5 Bench";

                worksheet.Cells["L1"].Value = "Week 6 Starters";
                worksheet.Cells["M1"].Value = "Week 6 Bench";

                worksheet.Cells["N1"].Value = "Week 7 Starters";
                worksheet.Cells["O1"].Value = "Week 7 Bench";

                worksheet.Cells["P1"].Value = "Week 8 Starters";
                worksheet.Cells["Q1"].Value = "Week 8 Bench";

                worksheet.Cells["R1"].Value = "Week 9 Starters";
                worksheet.Cells["S1"].Value = "Week 9 Bench";

                worksheet.Cells["T1"].Value = "Week 10 Starters";
                worksheet.Cells["U1"].Value = "Week 10 Bench";

                worksheet.Cells["V1"].Value = "Week 11 Starters";
                worksheet.Cells["W1"].Value = "Week 11 Bench";

                worksheet.Cells["X1"].Value = "Week 12 Starters";
                worksheet.Cells["Y1"].Value = "Week 12 Bench";

                worksheet.Cells["Z1"].Value = "Week 13 Starters";
                worksheet.Cells["AA1"].Value = "Week 13 Bench";

                worksheet.Cells["AB1"].Value = "Week 14 Starters";
                worksheet.Cells["AC1"].Value = "Week 14 Bench";

                worksheet.Cells["AD1"].Value = "Week 15 Starters";
                worksheet.Cells["AE1"].Value = "Week 15 Bench";

                worksheet.Cells["AF1"].Value = "Average Starter Score";
                worksheet.Cells["AG1"].Value = "Average Bench Score";

                worksheet.Cells["AH1"].Value = "Power Ranking Score";

                var excelColumnArray = new string[] {"A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z", "AA", "AB", "AC", "AD", "AE", "AF", "AG", "AH", "AI"};

                for (int i = 0; i < league.Teams.Count; i++)
                {
                    var t = i + 3;
                    worksheet.Cells["A" + t].Value = league.Teams.ToArray()[i].Name;
                    var teamList = league.Teams.ToList();
                    for (int w = 1; w < teamList[i].Weeks.Count + 1; w++)
                    {
                        var wk = w - 1;
                        var column = excelColumnArray[w*2-1];
                        worksheet.Cells[column + t].Value = league.Teams.ToArray()[i].Weeks.ToArray()[wk].StartersScore;
                        column = excelColumnArray[w*2];
                        worksheet.Cells[column + t].Value = league.Teams.ToArray()[i].Weeks.ToArray()[wk].BenchScore;
                    }
                    worksheet.Cells["AF" + t].Value = league.Teams.ToArray()[i].AverageStarterScore;
                    worksheet.Cells["AG" + t].Value = league.Teams.ToArray()[i].AverageBenchScore;


                    worksheet.Cells["AH" + t].Value = league.Teams.ToArray()[i].PowerRankingScore;
                }

                worksheet.Cells.AutoFitColumns();
                FileInfo fileInfo = new FileInfo(@"C:\Users\mikeh\Desktop\Automated Power Rankings\22-23 Power Rankings Week "+league.Teams.FirstOrDefault().Weeks.Count()+"-"+DateTime.Now.Millisecond+".xlsx");
                excelPackage.SaveAs(fileInfo);
            }

            js.ExecuteScript("document.body.style.zoom='100%'");
            Thread.Sleep(12000000);
        }
    }
}
