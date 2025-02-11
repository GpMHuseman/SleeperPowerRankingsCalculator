using Newtonsoft.Json;
using OfficeOpenXml;
using OfficeOpenXml.DataValidation;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Interactions;
using OpenQA.Selenium.Support.UI;
using SleeperPowerRankingsCalculator.Models;
using System.Collections.ObjectModel;
using System.Drawing;

namespace SleeperPowerRankingsCalculator;

public class Program
{
    public static async Task<string> RunApi(string[] args)
    {
        // Week matchups api: https://api.sleeper.com/v1/league/<league_id>/matchups/<week>
        var teams = new List<Team>();
        var leagueId = args[2];
        var currentWeek = Convert.ToInt32(args[3]);
        int weekCounter = 1;
        HttpClient client = new HttpClient();

        /*
         * GET TEAM INFORMATION
         */
        var rostersurl = "https://api.sleeper.com/v1/league/" + leagueId + "/rosters";
        HttpResponseMessage response = client.GetAsync(rostersurl).Result;
        if (response.IsSuccessStatusCode)
        {
            var rosters = await response.Content.ReadAsStringAsync();
            var desRosters = new List<Roster>();
            desRosters = Newtonsoft.Json.JsonConvert.DeserializeObject<List<Roster>>(rosters);

            foreach (var desRoster in desRosters)
            {
                var team = new Team()
                {
                    Wins = desRoster.settings.wins,
                    Losses = desRoster.settings.losses,
                    OwnerId = desRoster.owner_id,
                    RosterId = desRoster.roster_id,
                    AverageStarterScore = desRoster.settings.fpts / currentWeek,
                    Weeks = new List<Week>(),
                    TotalPointsScored = desRoster.settings.fpts + desRoster.settings.fpts_decimal,
                    Division = desRoster.settings.division
                };
                teams.Add(team);
            }
        }

        /*
         * GET USER INFORMATION
         */
        var usersUrl = "https://api.sleeper.com/v1/league/" + leagueId + "/users";
        HttpResponseMessage usersResponse = client.GetAsync(usersUrl).Result;
        if (usersResponse.IsSuccessStatusCode)
        {
            var users = await usersResponse.Content.ReadAsStringAsync();
            var desUsers = new List<User>();
            desUsers = Newtonsoft.Json.JsonConvert.DeserializeObject<List<User>>(users);

            foreach (var user in desUsers)
            {
                teams.FirstOrDefault(t => t.OwnerId == user.user_id).Name = "(" + user.display_name + ") " + user.metadata.team_name + "";
            }
        }



        /*
         * GET WEEKLY SCORE INFORMATION
         */
        while (weekCounter <= currentWeek) //During playoffs specify <= 15
        {

            var matchupurl = "https://api.sleeper.com/v1/league/" + leagueId + "/matchups/" + weekCounter;
            HttpResponseMessage matchupresponse = client.GetAsync(matchupurl).Result;
            if (matchupresponse.IsSuccessStatusCode)
            {
                var matchups = await matchupresponse.Content.ReadAsStringAsync();
                var desMatchup = new List<Matchup>();
                desMatchup = JsonConvert.DeserializeObject<List<Matchup>>(matchups);
                var dynamicObject = JsonConvert.DeserializeObject<List<Matchup>>(matchups);
                var benchTotal = 0.00;
                var groupedMatchups = dynamicObject.GroupBy(d => d.matchup_id);
                foreach (var matchup in dynamicObject)
                {
                    var startersPoints = matchup.points;
                    var pointsOnly = new string[20];
                    var currentObject = dynamicObject;
                    var rosterPoints = new Dictionary<string, double>();
                    var starters = new List<string>();
                    var benchPlayers = new List<string>();
                    starters.AddRange(matchup.starters);
                    foreach (var player in matchup.players_points)
                    {
                        rosterPoints.Add(player.Key, player.Value);
                    }
                    foreach (var point in rosterPoints)
                    {
                        if (!starters.Contains(point.Key))
                        {
                            benchPlayers.Add(point.Key);
                        }
                    }
                    foreach (var bench in benchPlayers)
                    {
                        benchTotal += rosterPoints.FirstOrDefault(rp => rp.Key == bench).Value;
                    }
                    var team = teams.FirstOrDefault(t => t.RosterId == matchup.roster_id);
                    if (!team.Weeks.Any(w => w.WeekNumber == weekCounter))
                    {
                        team.Weeks.Add(new Week() { WeekNumber = weekCounter });
                    }
                    
                    var week = team.Weeks.FirstOrDefault(w => w.WeekNumber == weekCounter);
                    
                    week.StartersScore = matchup.points;

                    week.BenchScore = benchTotal;
                    week.MatchupId = matchup.matchup_id;
                    week.RosterId = team.RosterId;
                    week.OpponentId = groupedMatchups.FirstOrDefault(gm => gm.Key == matchup.matchup_id).FirstOrDefault(m => m.roster_id != team.RosterId).roster_id;
                    benchTotal = 0.00;
                }

            }

            weekCounter++;
        }
        foreach (var team in teams)
        {
            double teamStarterScore = 0.0;
            double teamBenchScore = 0.0;
            foreach (var teamWeek in team.Weeks)
            {
                if (teamWeek.WeekNumber <= currentWeek)
                {
                    teamStarterScore += teamWeek.StartersScore;
                    teamBenchScore += teamWeek.BenchScore;
                }
            }
            var existingAverage = team.AverageStarterScore;
            team.AverageStarterScore = teamStarterScore / currentWeek;
            team.AverageBenchScore = teamBenchScore / currentWeek;

            team.PowerRankingScore = Calculations.CalculatePowerScore(team.AverageStarterScore, team.AverageBenchScore, team.Wins);
        }

        CalculatePlayoffOdds(teams, currentWeek);

        return ExportData(teams, currentWeek);
    }

    private static string ExportData(List<Team> teams, int currentWeek)
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        using (ExcelPackage excelPackage = new ExcelPackage())
        {
            excelPackage.Workbook.Properties.Title = "2024-2025 Power Rankings";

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

            var excelColumnArray = new string[] { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z", "AA", "AB", "AC", "AD", "AE", "AF", "AG", "AH", "AI", "AJ", "AK" };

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
            }

            MainSheet.Cells.AutoFitColumns();

            var filePath = @"F:\Users\mikeh\Desktop\Automated Power Rankings\2024-2025\Week " + currentWeek + " 2024-25 Power Rankings-" + DateTime.Now.Millisecond + ".xlsx";
            FileInfo fileInfo = new FileInfo(filePath);
            excelPackage.SaveAs(fileInfo);
        }
        Console.WriteLine("Finished");
        return "Finished: \r\n File written to: F:\\Users\\mikeh\\Desktop\\Automated Power Rankings\\2024-2025\\ Week " + currentWeek + " 2024-25 Power Rankings-" + DateTime.Now.Millisecond + ".xlsx";
    }

    private static void CalculatePlayoffOdds(List<Team> teams, int currentWeek)
    {
        var lastRegularSeasonWeek = 14;
        var x = 0;
        Random rand = new Random();
        foreach (var team in teams)
        {
            // Get each teams opponent to project against.
            for (var i = currentWeek + 1; i < lastRegularSeasonWeek; i++)
            {
                if (!team.Weeks.Any(w => w.WeekNumber == i))
                {
                    team.Weeks.Add(new Week() { WeekNumber = i, RosterId = team.RosterId });
                }
                var tempWeek = team.Weeks.FirstOrDefault(w => w.WeekNumber == i);

                var opponent = teams.First(t => t.RosterId != team.RosterId).Weeks.First(w => w.WeekNumber == tempWeek.WeekNumber).RosterId;
                team.Weeks.FirstOrDefault(w => w.WeekNumber == i).OpponentId = opponent;
            }
        }

        var teamsCalculatedIterations = new List<AllTeamsProjections>();
        var totalIterations = 50000;
        var currentIteration = 1;
        var allTeamsProjections = new AllTeamsProjections();
        
        //Run through multiple times.
        while (currentIteration < totalIterations)
        {
            foreach (var team in teams)
            {
                foreach (var week in team.Weeks)
                {
                    //Only run for future projections up to playoffs
                    if (week.WeekNumber > currentWeek && week.WeekNumber <= lastRegularSeasonWeek)
                    {
                        var opponent = teams.FirstOrDefault(t => t.RosterId == week.OpponentId);
                        var opponentWeek = opponent.Weeks.FirstOrDefault(tw => tw.WeekNumber == week.WeekNumber);

                        //Check if current team wins or loses the matchup
                        //Only add to team wins/losses not the opponent because opponent will be checked later on for itself
                        var teamProjectedWeekScore = team.AverageStarterScore + (team.AverageStarterScore * (rand.Next(2) == 0 ? .14 : -.14));
                        var opponentProjectedWeekScore = opponent.AverageStarterScore + (opponent.AverageStarterScore * (rand.Next(2) == 0 ? .14 : -.14));
                        if (teamProjectedWeekScore > opponentProjectedWeekScore)
                        {
                            team.ProjectedWins++;
                        }
                        else
                        {
                            team.ProjectedLosses++;
                        }
                        team.ProjectedTotalPoints += teamProjectedWeekScore;
                    }
                }
                //Add the current wins and losses to the projected wins and losses
                team.ProjectedWins += team.Wins;
                team.ProjectedLosses += team.Losses;
                //Add points scored so far to projected points
                team.ProjectedTotalPoints += team.TotalPointsScored;
                allTeamsProjections.Teams.Add(new Team(team));
                allTeamsProjections.ProjectionIteration = currentIteration;
                team.ProjectedLosses = 0;
                team.ProjectedWins = 0;
                team.ProjectedTotalPoints = 0;
            }
            teamsCalculatedIterations.Add(allTeamsProjections);
            //Create a new object for each iteration so previous iterations don't get stacked
            allTeamsProjections = new AllTeamsProjections();
            currentIteration++;
        }

        //Get the record for each team in each iteration and store that in a variable to be used in odds calculation
        foreach (var teamIteration in teamsCalculatedIterations)
        {
            //single iteration of the entire league simulation ordered by record and by projection season points to break ties.
            var orderedTeams = teamIteration.Teams.OrderByDescending(t => t.ProjectedWins).ThenByDescending(t => t.ProjectedTotalPoints).ToList();
            var division1Winner = orderedTeams.First(ot => ot.Division == 1);
            var division2Winner = orderedTeams.First(ot => ot.Division == 2);

            //Add a playoff appearance for the division winner.
            teams.First(t => t.RosterId == division1Winner.RosterId).ProjectedPlayoffAppearances++;
            teams.First(t => t.RosterId == division2Winner.RosterId).ProjectedPlayoffAppearances++;

            //Remove the winners and take next 4 teams to playoffs
            orderedTeams.Remove(division1Winner);
            orderedTeams.Remove(division2Winner);
            var playoffTeams = orderedTeams.Take(4);

            foreach (var playoffTeam in playoffTeams)
            {
                teams.First(t => t.RosterId == playoffTeam.RosterId).ProjectedPlayoffAppearances++;
            }
        }

        //Calculate and set playoff odds
        foreach (var team in teams)
        {
            var appearances = team.ProjectedPlayoffAppearances;
            double odds = (Convert.ToDouble(appearances) / Convert.ToDouble(totalIterations)) * 100;
            team.ProjectedPlayoffOdds = odds;
        }
    }

    #region Obsolete due to API

    public static string Run(string[] args)
    {
        IWebDriver driver;
        WebDriverWait wait;
        IJavaScriptExecutor js;

        int currentWeek = Convert.ToInt32(args[3]); // Update this to the current week played

        Console.WriteLine("Start Reading Data");

        using (driver = new ChromeDriver("C:\\Chrome Driver\\"))
        {
            driver.Manage().Window.Maximize();

            wait = new WebDriverWait(driver, TimeSpan.FromSeconds(60));

            var leagueId = args[2];
            driver.Navigate().GoToUrl("https://sleeper.com/leagues/" + leagueId + "/league");

            wait.Until<bool>((d) => { return d.Title.Contains("Sleeper"); });


            IWebElement loginBox = driver.FindElement(By.CssSelector(".box-text-input:nth-child(1) input"));
            loginBox.SendKeys(args[0]); //Enter your phone number or email

            IWebElement continueButton = driver.FindElement(By.ClassName("login-button"));
            continueButton.Click();
            Thread.Sleep(5000);

            IWebElement passwordBox = driver.FindElement(By.CssSelector(".box-text-input:nth-child(2) input"));
            passwordBox.SendKeys(args[1]); //Enter your password

            IWebElement loginButton = driver.FindElement(By.ClassName("login-button"));
            loginButton.Click();
            Thread.Sleep(5000);

            driver.Navigate().GoToUrl("https://sleeper.com/leagues/" + leagueId + "/league");
            Thread.Sleep(5000);
            IWebElement html = driver.FindElement(By.TagName("html"));

            IWebElement leagueName = driver.FindElement(By.CssSelector(".center-panel-wrapper .left-header .league-panel-header .post-draft-league-header .left-header-row .name"));
            var leagueNameText = leagueName.GetAttribute("innerHTML");
           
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
                excelPackage.Workbook.Properties.Title = "2024-2025 Power Rankings";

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

                worksheet.Cells["AI1"].Value = "Record";

                var excelColumnArray = new string[] { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z", "AA", "AB", "AC", "AD", "AE", "AF", "AG", "AH", "AI", "AJ" };

                for (int i = 0; i < league.Teams.Count; i++)
                {
                    var t = i + 3;
                    worksheet.Cells["A" + t].Value = league.Teams.ToArray()[i].Name;
                    var teamList = league.Teams.ToList();
                    for (int w = 1; w < teamList[i].Weeks.Count + 1; w++)
                    {
                        var wk = w - 1;
                        var column = excelColumnArray[w * 2 - 1];
                        worksheet.Cells[column + t].Value = league.Teams.ToArray()[i].Weeks.ToArray()[wk].StartersScore;
                        column = excelColumnArray[w * 2];
                        worksheet.Cells[column + t].Value = league.Teams.ToArray()[i].Weeks.ToArray()[wk].BenchScore;
                    }
                    worksheet.Cells["AF" + t].Value = league.Teams.ToArray()[i].AverageStarterScore;
                    worksheet.Cells["AG" + t].Value = league.Teams.ToArray()[i].AverageBenchScore;


                    worksheet.Cells["AH" + t].Value = league.Teams.ToArray()[i].PowerRankingScore;

                    var wins = league.Teams.ToArray()[i].Wins;
                    var losses = league.Teams.ToArray()[i].Losses;

                    worksheet.Cells["AI" + t].Value = $"{wins}-{losses}";
                }

                worksheet.Cells.AutoFitColumns();
                var filePath = @"C:\Users\mikeh\Desktop\Automated Power Rankings\2024-2025\Week " + league.Teams.FirstOrDefault().Weeks.Count() + " 2024-25 Power Rankings-" + DateTime.Now.Millisecond + ".xlsx";
                FileInfo fileInfo = new FileInfo(filePath);
                excelPackage.SaveAs(fileInfo);
            }

            Console.WriteLine("Finished");
            return "Finished: \r\n File written to: C:\\Users\\mikeh\\Desktop\\Automated Power Rankings\\2024-2025\\" + leagueNameText + " Week " + league.Teams.FirstOrDefault().Weeks.Count() + " 2024-25 Power Rankings-" + DateTime.Now.Millisecond + ".xlsx";
        }
    }
    #endregion 
    #region Currently Unused
    public static void Main(string[] args)
    {
        IWebDriver driver;
        WebDriverWait wait;
        IJavaScriptExecutor js;

        int currentWeek = Convert.ToInt32(args[3]); // Update this to the current week played

        Console.WriteLine("Start Reading Data");

        using (driver = new ChromeDriver("C:\\Chrome Driver\\"))
        {
            driver.Manage().Window.Maximize();
            js = (IJavaScriptExecutor)driver;
            js.ExecuteScript("document.body.style.zoom='75%'");
            wait = new WebDriverWait(driver, TimeSpan.FromSeconds(60));

            var leagueId = args[2];
            driver.Navigate().GoToUrl("https://sleeper.com/leagues/"+leagueId+"/league");

            wait.Until<bool>((d) => { return d.Title.Contains("Sleeper"); });


            IWebElement loginBox = driver.FindElement(By.CssSelector(".box-text-input:nth-child(1) input"));
            loginBox.SendKeys(args[0]); //Enter your phone number or email

            IWebElement continueButton = driver.FindElement(By.ClassName("login-button"));
            continueButton.Click();
            Thread.Sleep(5000);

            IWebElement passwordBox = driver.FindElement(By.CssSelector(".box-text-input:nth-child(2) input"));
            passwordBox.SendKeys(args[1]); //Enter your password

            IWebElement loginButton = driver.FindElement(By.ClassName("login-button"));
            loginButton.Click();
            Thread.Sleep(5000);


            driver.Navigate().GoToUrl("https://sleeper.com/leagues/" + leagueId + "/league");


            IWebElement leagueName = driver.FindElement(By.CssSelector(".center-panel-wrapper .left-header .league-panel-header .post-draft-league-header .left-header-row .name"));
            var leagueNameText = leagueName.GetAttribute("innerHTML");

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

                worksheet.Cells["AI1"].Value = "Record";

                var excelColumnArray = new string[] {"A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z", "AA", "AB", "AC", "AD", "AE", "AF", "AG", "AH", "AI", "AJ"};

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

                    var wins = league.Teams.ToArray()[i].Wins;
                    var losses = league.Teams.ToArray()[i].Losses;

                    worksheet.Cells["AI" + t].Value = $"{wins}-{losses}";
                }

                worksheet.Cells.AutoFitColumns();

                FileInfo fileInfo = new FileInfo(@"C:\Users\Desktop\Automated Power Rankings\2023-2024\"+leagueNameText +" Week "+league.Teams.FirstOrDefault().Weeks.Count()+" 2022-23 Power Rankings-"+DateTime.Now.Millisecond+".xlsx");
                excelPackage.SaveAs(fileInfo);
            }

            js.ExecuteScript("document.body.style.zoom='75%'");
            Console.WriteLine("Finished");
        }
    }
    #endregion
}
