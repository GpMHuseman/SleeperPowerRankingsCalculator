using System.Net;
using System.Text;
using SleeperPowerRankings.Domain;
using SleeperPowerRankings.History;

namespace SleeperPowerRankings.Reporting;

/// <summary>
/// Writes a single self-contained HTML file — no scripts, fonts or stylesheets are
/// fetched at view time, so it can be emailed or dropped in a chat and still render.
/// The standings table collapses into one card per team on a phone.
/// </summary>
internal static class HtmlReport
{
    /// <summary>A standings column, so the header and the mobile label cannot drift apart.</summary>
    private sealed record Column(string Header, bool Numeric, Func<RankedTeam, string> Cell);

    internal static void Write(RankingReport report, string filePath)
    {
        var html = new StringBuilder();

        html.AppendLine("<!doctype html>");
        html.AppendLine("<html lang=\"en\">");
        html.AppendLine("<head>");
        html.AppendLine("<meta charset=\"utf-8\">");
        html.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        html.AppendLine($"<title>{Escape(report.Title)}</title>");
        html.AppendLine($"<style>{Styles}</style>");
        html.AppendLine("</head>");
        html.AppendLine("<body>");

        AppendHeader(html, report);
        AppendTable(html, report);
        AppendHistory(html, report);
        AppendFooter(html, report);

        html.AppendLine("</body>");
        html.AppendLine("</html>");

        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        File.WriteAllText(filePath, html.ToString(), new UTF8Encoding(false));
    }

    private static void AppendHeader(StringBuilder html, RankingReport report)
    {
        var league = report.League;
        var shape = league.DivisionCount > 0
            ? $"{league.TeamCount} teams &middot; {league.DivisionCount} divisions &middot; {league.PlayoffTeams} playoff spots"
            : $"{league.TeamCount} teams &middot; {league.PlayoffTeams} playoff spots";

        html.AppendLine("<header>");
        html.AppendLine($"<p class=\"eyebrow\">{Escape(league.Name)}</p>");
        html.AppendLine($"<h1>Week {league.CurrentWeek} Power Rankings</h1>");
        html.AppendLine($"<p class=\"sub\">{Escape(league.SeasonLabel)} season &middot; {shape}</p>");
        html.AppendLine("</header>");
    }

    private static List<Column> BuildColumns(RankingReport report) =>
    [
        new("#", false, r => $"{r.Rank}"),
        new("Team", false, r =>
            $"<span class=\"name\">{Escape(r.Team.Name)}</span>"
            + $"<span class=\"mgr\">{Escape(r.Team.Manager)}</span>"),
        new("Record", true, r => Escape(r.Team.Record)),
        new("Power", true, r => $"<span class=\"strong\">{r.Team.PowerScore:0.00}</span>"),
        new("Quality", false, r => QualityCell(report.QualityOf(r))),
        new("Beats Avg Score", true, r => StrengthCell(r.Team.WinProbabilityVsAverage)),
        new("Avg PF", true, r => $"{r.Team.AverageStarterScore:0.0}"),
        new("Bench", true, r => $"<span class=\"muted\">{r.Team.AverageBenchScore:0.0}</span>"),
        new("Eff", true, r => $"{r.Team.LineupEfficiency * 100:0}%"),
        new("All-Play", true, r => $"<span class=\"muted\">{Escape(r.Team.AllPlayRecord)}</span>"),
        new("Luck", true, r =>
            $"<span class=\"{LuckClass(r.Team.LuckRating)}\">{r.Team.LuckRating * 100:+0;-0;0}</span>"),
        new("Playoff Odds", true, r => OddsCell(r.Team.PlayoffOdds)),
        new("Proj. Record", true, r => Escape(r.Team.ProjectedRecord)),
    ];

    private static void AppendTable(StringBuilder html, RankingReport report)
    {
        var columns = BuildColumns(report);

        html.AppendLine("<div class=\"scroll\">");
        html.AppendLine("<table class=\"standings\">");
        html.AppendLine("<thead><tr>");

        foreach (var column in columns)
        {
            html.Append($"<th{(column.Numeric ? " class=\"num\"" : string.Empty)}>{Escape(column.Header)}</th>");
        }

        html.AppendLine("</tr></thead>");
        html.AppendLine("<tbody>");

        foreach (var ranked in report.Teams)
        {
            var inPlayoffs = ranked.Rank <= report.League.PlayoffTeams;
            html.AppendLine($"<tr class=\"{(inPlayoffs ? "in" : "out")}\">");

            foreach (var column in columns)
            {
                // data-label drives the "Header  value" rows the card layout shows on a phone.
                var classes = column.Header switch
                {
                    "#" => "rank",
                    "Team" or "Quality" => column.Header == "Team" ? "team" : "quality",
                    _ => column.Numeric ? "num" : string.Empty,
                };

                html.Append(
                    $"<td class=\"{classes}\" data-label=\"{Escape(column.Header)}\">{column.Cell(ranked)}</td>");
            }

            html.AppendLine("</tr>");
        }

        html.AppendLine("</tbody>");
        html.AppendLine("</table>");
        html.AppendLine("</div>");
        html.AppendLine(
            "<p class=\"legend\"><span class=\"swatch\"></span>Currently holding a playoff berth</p>");
    }

    private static void AppendFooter(StringBuilder html, RankingReport report)
    {
        html.AppendLine("<footer>");
        html.AppendLine($"<p>{Escape(report.ProjectionBasis)}</p>");
        html.AppendLine(
            "<p><strong>Eff</strong> is the share of roster points that came from the starting lineup. "
            + "<strong>Luck</strong> is win rate minus all-play win rate &mdash; positive means the schedule has been kind.</p>");
        html.AppendLine($"<p class=\"stamp\">Generated {report.GeneratedAt:dddd, d MMMM yyyy 'at' HH:mm}</p>");
        html.AppendLine("</footer>");
    }

    // --- History ---------------------------------------------------------------------

    private static void AppendHistory(StringBuilder html, RankingReport report)
    {
        if (report.History is not { SeasonsAnalyzed: > 0 } history)
        {
            return;
        }

        html.AppendLine("<section class=\"history\">");
        html.AppendLine("<h2>What previous seasons say</h2>");
        html.AppendLine(
            $"<p class=\"sub\">{history.SeasonsAnalyzed} finished seasons &middot; "
            + $"{Escape(history.SeasonRange)} &middot; {history.TeamSeasons} team-seasons</p>");

        AppendHeadlineCards(html, history);
        AppendPowerValueSection(html, report, history);
        AppendWinsTable(html, history);
        AppendPointsTable(html, history);
        AppendChampionsTable(html, history);
        AppendCurrentContext(html, report, history);

        html.AppendLine("</section>");
    }

    /// <summary>
    /// What the power score is actually worth, rather than just what order it puts teams in.
    /// </summary>
    private static void AppendPowerValueSection(
        StringBuilder html, RankingReport report, HistoryInsights history)
    {
        if (history.PowerCalibration is not { } calibration)
        {
            return;
        }

        html.AppendLine("<h3>What a power score is worth</h3>");
        html.AppendLine(
            $"<p class=\"sub\">Every week of {calibration.Seasons} finished seasons, rebuilt from "
            + $"Sleeper: {calibration.Observations:N0} team-weeks. Scores are taken at face value and "
            + "pooled, so a 55 counts as a 55 whenever it was posted &mdash; week 14 simply has more "
            + "games behind it.</p>");

        html.AppendLine("<div class=\"scroll\">");
        html.AppendLine("<table class=\"mini\">");
        html.AppendLine(
            "<thead><tr><th>Power score</th><th class=\"num\">Reached playoffs</th>"
            + "<th class=\"num\">Rate</th><th class=\"num\">Titles</th></tr></thead><tbody>");

        foreach (var band in calibration.Bands)
        {
            html.AppendLine(
                $"<tr><td data-label=\"Power score\">{Escape(band.Label)}</td>"
                + $"<td class=\"num\" data-label=\"Reached playoffs\">{band.Made} of {band.Total}</td>"
                + $"<td class=\"num bar-cell\" data-label=\"Rate\">{RateBar(band.Rate)}</td>"
                + $"<td class=\"num\" data-label=\"Titles\">{band.Championships}</td></tr>");
        }

        html.AppendLine("</tbody></table></div>");

        html.AppendLine(
            $"<p class=\"note\">The last team into the playoffs has averaged "
            + $"<strong>{calibration.CutLineScore:0.0}</strong>. The highest score ever to miss out was "
            + $"{calibration.HighestScoreMissed:0.0}; the lowest ever to qualify, "
            + $"{calibration.LowestScoreQualified:0.0}. Between those two the season is genuinely open.</p>");

        if (calibration.BandsAreNoisy)
        {
            html.AppendLine(
                "<p class=\"note warn\">These rates do not rise consistently with the score, so the "
                + "sample is not yet saying anything reliable.</p>");
        }

        AppendDriftTable(html, calibration);
        AppendSeparationTable(html, calibration);
        AppendTeamQuality(html, report, calibration);
    }

    /// <summary>
    /// Shows how little the score drifts over a season, which is what justifies pooling
    /// every week together in the table above.
    /// </summary>
    private static void AppendDriftTable(StringBuilder html, PowerScoreCalibration calibration)
    {
        if (calibration.AverageByWeek.Count < 3)
        {
            return;
        }

        html.AppendLine("<h3>Does a score mean the same thing all season?</h3>");
        html.AppendLine("<div class=\"scroll\">");
        html.AppendLine("<table class=\"mini\">");
        html.AppendLine(
            "<thead><tr><th>Week</th><th class=\"num\">Average score</th>"
            + "<th class=\"num\">Lowest</th><th class=\"num\">Highest</th></tr></thead><tbody>");

        foreach (var week in calibration.AverageByWeek)
        {
            var atWeek = calibration.ScoresAtWeek(week.Week);
            var here = week.Week == calibration.Week ? " class=\"in\"" : string.Empty;

            html.AppendLine(
                $"<tr{here}><td data-label=\"Week\">Week {week.Week}"
                + $"{(week.Week == calibration.Week ? " <span class=\"mgr\">this report</span>" : string.Empty)}</td>"
                + $"<td class=\"num strong\" data-label=\"Average score\">{week.Mean:0.0}</td>"
                + $"<td class=\"num muted\" data-label=\"Lowest\">{(atWeek.Count > 0 ? $"{atWeek.Min():0.0}" : "—")}</td>"
                + $"<td class=\"num muted\" data-label=\"Highest\">{(atWeek.Count > 0 ? $"{atWeek.Max():0.0}" : "—")}</td></tr>");
        }

        html.AppendLine("</tbody></table></div>");
        html.AppendLine(
            $"<p class=\"note\">Across a whole season the average moves just "
            + $"<strong>{Math.Abs(calibration.SeasonDrift):0.0} points</strong> "
            + $"({calibration.AverageByWeek[0].Mean:0.0} in week {calibration.AverageByWeek[0].Week} to "
            + $"{calibration.AverageByWeek[^1].Mean:0.0} in week {calibration.AverageByWeek[^1].Week}), "
            + "and almost all of that is the wins term accumulating. The score holds its meaning, "
            + "which is why every week can be pooled into one table rather than each week needing "
            + "its own.</p>");
    }

    /// <summary>
    /// How much the score has been worth at each stage of a season. This is the honest
    /// answer to "what does the number mean": early on, very little.
    /// </summary>
    private static void AppendSeparationTable(StringBuilder html, PowerScoreCalibration calibration)
    {
        if (calibration.SeparationByWeek.Count < 2)
        {
            return;
        }

        html.AppendLine("<h3>How much the score is worth, week by week</h3>");
        html.AppendLine("<div class=\"scroll\">");
        html.AppendLine("<table class=\"mini\">");
        html.AppendLine(
            "<thead><tr><th>Measured at</th><th class=\"num\">Above-average teams</th>"
            + "<th class=\"num\">Below-average teams</th><th class=\"num\">Separation</th></tr></thead><tbody>");

        foreach (var row in calibration.SeparationByWeek)
        {
            var here = row.Week == calibration.Week ? " class=\"in\"" : string.Empty;

            html.AppendLine(
                $"<tr{here}><td data-label=\"Measured at\">Week {row.Week}"
                + $"{(row.Week == calibration.Week ? " <span class=\"mgr\">this report</span>" : string.Empty)}</td>"
                + $"<td class=\"num good\" data-label=\"Above-average teams\">{row.AboveAverageRate:P0}</td>"
                + $"<td class=\"num bad\" data-label=\"Below-average teams\">{row.BelowAverageRate:P0}</td>"
                + $"<td class=\"num bar-cell\" data-label=\"Separation\">{RateBar(Math.Max(0, row.Separation))}</td></tr>");
        }

        html.AppendLine("</tbody></table></div>");
        html.AppendLine(
            "<p class=\"note\">Separation is the gap between how often an above-average side "
            + "qualified and how often a below-average one did. A small gap means the score was "
            + "not yet telling them apart; a large one means it was calling the season.</p>");
    }

    /// <summary>Places each current team on that historical scale.</summary>
    private static void AppendTeamQuality(
        StringBuilder html, RankingReport report, PowerScoreCalibration calibration)
    {
        // When the bands do not rise with the score, a per-team rate would put a higher
        // number against a worse team. Leave the column out rather than print nonsense.
        var showHistoricalRate = !calibration.BandsAreNoisy;

        html.AppendLine("<h3>How this season's teams compare</h3>");
        html.AppendLine("<div class=\"scroll\">");
        html.AppendLine("<table class=\"mini\">");
        html.Append(
            "<thead><tr><th>Team</th><th class=\"num\">Power score</th>"
            + "<th class=\"num\">Beats avg score</th><th>Quality</th>");

        if (showHistoricalRate)
        {
            html.Append("<th class=\"num\">Teams like this reached the playoffs</th>");
        }

        html.AppendLine("</tr></thead><tbody>");

        foreach (var ranked in report.Teams)
        {
            html.Append(
                $"<tr><td data-label=\"Team\">{Escape(ranked.Team.Name)}</td>"
                + $"<td class=\"num\" data-label=\"Power score\">{ranked.Team.PowerScore:0.00}</td>"
                + $"<td class=\"num bar-cell\" data-label=\"Beats avg score\">"
                + $"{RateBar(ranked.Team.WinProbabilityVsAverage)}</td>"
                + $"<td data-label=\"Quality\">{QualityCell(report.QualityOf(ranked))}</td>");

            if (showHistoricalRate)
            {
                var rate = calibration.RateFor(ranked.Team.PowerScoreZ);
                html.Append(
                    $"<td class=\"num bar-cell\" data-label=\"Teams like this reached the playoffs\">"
                    + $"{(rate is null ? "<span class=\"muted\">no precedent</span>" : RateBar(rate.Value))}</td>");
            }

            html.AppendLine("</tr>");
        }

        html.AppendLine("</tbody></table></div>");

        if (!showHistoricalRate)
        {
            html.AppendLine(
                $"<p class=\"note\">A historical rate per team is left out here: at week "
                + $"{calibration.Week} the previous seasons do not line up cleanly enough with the "
                + "score to put a number against any one side without it being misleading.</p>");
        }
        html.AppendLine(
            "<p class=\"note\"><strong>Beats avg score</strong> is how often this side would "
            + "outscore an average team in this league, given how much weekly scores swing. 50% is "
            + "exactly average. It is a better read on quality than the power score itself, because "
            + "a single huge week moves the score a long way but says much less about the team.</p>");
        html.AppendLine(
            "<p class=\"note\">The last column is what teams of similar quality did in previous "
            + "seasons, not a forecast for these teams &mdash; it ignores who is left to play and how "
            + "many games remain. The Playoff Odds column above is the actual projection.</p>");
    }

    /// <summary>Describes a band in plain terms rather than in standard deviations.</summary>
    private static string BandDescription(PowerBandOutcome band) => band.Label switch
    {
        "Well above average" => "clearly the best side in their league",
        "Above average" => "comfortably in the upper half",
        "Around average" => "in the middle of the pack",
        "Below average" => "in the lower half",
        _ => "clearly the weakest side in their league",
    };

    /// <summary>
    /// How often this team would outscore a typical team in the league, with the word for
    /// it underneath. 50% is exactly average.
    /// </summary>
    private static string StrengthCell(double probability)
    {
        var percent = probability * 100;
        var tone = percent switch
        {
            >= 60 => "good",
            <= 40 => "bad",
            _ => "muted",
        };

        return $"<span class=\"{tone} strong\">{percent:0}%</span>";
    }

    /// <summary>The quality word, with how unusual the score is underneath it.</summary>
    private static string QualityCell((string Label, string Detail) quality)
    {
        var tone = quality.Label switch
        {
            "Exceptional" or "Elite" or "Strong" => "good",
            "Poor" or "Dire" => "bad",
            _ => string.Empty,
        };

        return $"<span class=\"name {tone}\">{Escape(quality.Label)}</span>"
               + $"<span class=\"mgr\">{Escape(quality.Detail)}</span>";
    }

    private static void AppendHeadlineCards(StringBuilder html, HistoryInsights history)
    {
        html.AppendLine("<div class=\"cards\">");

        if (history.WinsThatAlwaysQualify is { } alwaysWins)
        {
            var band = history.ByWins.Where(w => w.Wins >= alwaysWins).ToList();
            AppendCard(html, $"{alwaysWins}", "wins has always been enough",
                $"{band.Sum(w => w.Made)} of {band.Sum(w => w.Total)} qualified");
        }

        AppendCard(html, $"{history.MostWinsEverOut}", "wins has still missed out",
            "the most by a team left at home");

        var titles = history.Champions;
        if (titles.Count > 0)
        {
            var fromTopSeed = titles.Count(c => c.Seed == 1);
            AppendCard(html, $"{fromTopSeed}/{titles.Count}", "titles won by the top seed",
                $"median seed of a champion: {Median(titles.Select(c => (double)c.Seed)):0}");
        }

        if (history.LowScorerMadeIt > 0)
        {
            AppendCard(html, $"{history.LowScorerMadeIt}", "berths from the bottom half for points",
                "scoring is not the whole story");
        }

        html.AppendLine("</div>");
    }

    private static void AppendCard(StringBuilder html, string big, string caption, string sub)
    {
        html.AppendLine("<div class=\"card\">");
        html.AppendLine($"<span class=\"big\">{Escape(big)}</span>");
        html.AppendLine($"<span class=\"cap\">{Escape(caption)}</span>");
        html.AppendLine($"<span class=\"sub\">{Escape(sub)}</span>");
        html.AppendLine("</div>");
    }

    private static void AppendWinsTable(StringBuilder html, HistoryInsights history)
    {
        if (history.ByWins.Count == 0)
        {
            return;
        }

        html.AppendLine("<h3>How many wins it takes</h3>");
        html.AppendLine("<div class=\"scroll\">");
        html.AppendLine("<table class=\"mini\">");
        html.AppendLine(
            "<thead><tr><th>Regular-season wins</th><th class=\"num\">Reached playoffs</th>"
            + "<th class=\"num\">Rate</th></tr></thead><tbody>");

        foreach (var row in history.ByWins)
        {
            html.AppendLine(
                $"<tr><td data-label=\"Wins\">{row.Wins}</td>"
                + $"<td class=\"num\" data-label=\"Reached playoffs\">{row.Made} of {row.Total}</td>"
                + $"<td class=\"num bar-cell\" data-label=\"Rate\">{RateBar(row.Rate)}</td></tr>");
        }

        html.AppendLine("</tbody></table></div>");
    }

    private static void AppendPointsTable(StringBuilder html, HistoryInsights history)
    {
        if (history.ByPointsBand.Count == 0)
        {
            return;
        }

        html.AppendLine("<h3>How much scoring it takes</h3>");
        html.AppendLine("<div class=\"scroll\">");
        html.AppendLine("<table class=\"mini\">");
        html.AppendLine(
            "<thead><tr><th>Finish in scoring</th><th class=\"num\">Reached playoffs</th>"
            + "<th class=\"num\">Rate</th></tr></thead><tbody>");

        foreach (var row in history.ByPointsBand)
        {
            html.AppendLine(
                $"<tr><td data-label=\"Finish in scoring\">{Escape(row.Band)}</td>"
                + $"<td class=\"num\" data-label=\"Reached playoffs\">{row.Made} of {row.Total}</td>"
                + $"<td class=\"num bar-cell\" data-label=\"Rate\">{RateBar(row.Rate)}</td></tr>");
        }

        html.AppendLine("</tbody></table></div>");
        html.AppendLine(
            $"<p class=\"note\">The league's top scorer has missed the playoffs "
            + $"{Plural(history.TopScorerMissed, "time", "times")} in this sample.</p>");
    }

    private static void AppendChampionsTable(StringBuilder html, HistoryInsights history)
    {
        if (history.Champions.Count == 0)
        {
            return;
        }

        html.AppendLine("<h3>Who actually wins it</h3>");
        html.AppendLine("<div class=\"scroll\">");
        html.AppendLine("<table class=\"mini\">");
        html.AppendLine(
            "<thead><tr><th>Season</th><th>Champion</th><th class=\"num\">Seed</th>"
            + "<th class=\"num\">Record</th><th class=\"num\">Points rank</th></tr></thead><tbody>");

        foreach (var champion in history.Champions.OrderByDescending(c => c.Season))
        {
            html.AppendLine(
                $"<tr><td data-label=\"Season\">{champion.Season}-{champion.Season + 1}</td>"
                + $"<td data-label=\"Champion\">{Escape(champion.Manager)}</td>"
                + $"<td class=\"num\" data-label=\"Seed\">{champion.Seed}</td>"
                + $"<td class=\"num\" data-label=\"Record\">{champion.Wins}-{champion.Losses}</td>"
                + $"<td class=\"num\" data-label=\"Points rank\">{champion.PointsRank}</td></tr>");
        }

        html.AppendLine("</tbody></table></div>");
        html.AppendLine(
            "<p class=\"note\">Seeding decides who gets in, not who wins. Once the bracket "
            + "starts, a top seed is worth much less than the standings suggest.</p>");
    }

    /// <summary>Places the current teams against the historical qualifying rates.</summary>
    private static void AppendCurrentContext(
        StringBuilder html, RankingReport report, HistoryInsights history)
    {
        if (report.League.CompletedWeeks == 0 || history.ByWins.Count == 0)
        {
            return;
        }

        html.AppendLine("<h3>This season against that history</h3>");
        html.AppendLine("<div class=\"scroll\">");
        html.AppendLine("<table class=\"mini\">");
        html.AppendLine(
            "<thead><tr><th>Team</th><th class=\"num\">Wins</th>"
            + "<th class=\"num\">Teams on this record that qualified</th></tr></thead><tbody>");

        foreach (var ranked in report.Teams)
        {
            var rate = history.QualifyingRateForWins(ranked.Team.Wins);
            var cell = rate is null
                ? "<span class=\"muted\">no precedent</span>"
                : RateBar(rate.Value);

            html.AppendLine(
                $"<tr><td data-label=\"Team\">{Escape(ranked.Team.Name)}</td>"
                + $"<td class=\"num\" data-label=\"Wins\">{ranked.Team.Wins}</td>"
                + $"<td class=\"num bar-cell\" data-label=\"Qualified on this record\">{cell}</td></tr>");
        }

        html.AppendLine("</tbody></table></div>");
        html.AppendLine(
            "<p class=\"note\">This is the record alone, with no regard for who is still to play. "
            + "The Playoff Odds column above is the one that accounts for the remaining schedule.</p>");
    }

    // --- Shared bits -----------------------------------------------------------------

    private static string RateBar(double rate)
    {
        var percent = Math.Clamp(rate * 100, 0, 100);
        var tone = percent switch
        {
            >= 75 => "good",
            >= 25 => "mid",
            _ => "bad",
        };

        return $"<span class=\"bar {tone}\" style=\"--pct:{percent.ToString("0.##")}%\">"
               + $"<span>{percent:0}%</span></span>";
    }

    private static string OddsCell(double odds)
    {
        var text = odds switch
        {
            >= 100 => "100%",
            >= 99.95 => "&gt;99.9%",
            <= 0 => "0%",
            < 0.05 => "&lt;0.1%",
            _ => $"{odds:0.0}%",
        };

        var width = Math.Clamp(odds, 0, 100).ToString("0.##");
        var tone = odds switch
        {
            >= 75 => "good",
            >= 25 => "mid",
            _ => "bad",
        };

        return $"<span class=\"bar {tone}\" style=\"--pct:{width}%\"><span>{text}</span></span>";
    }

    private static string LuckClass(double luck) => luck switch
    {
        > 0.05 => "good",
        < -0.05 => "bad",
        _ => "muted",
    };

    private static string Plural(int count, string one, string many) =>
        $"{count} {(count == 1 ? one : many)}";

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        if (sorted.Count == 0)
        {
            return 0;
        }

        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }

    private static string Escape(string value) => WebUtility.HtmlEncode(value);

    private const string Styles = """
        :root {
          color-scheme: light dark;
          --bg: #f6f7f9;
          --panel: #ffffff;
          --text: #111827;
          --muted: #6b7280;
          --line: #e5e7eb;
          --accent: #2563eb;
          --good: #16a34a;
          --mid: #d97706;
          --bad: #dc2626;
          --in: #f0fdf4;
          --warn-bg: #fffbeb;
        }
        @media (prefers-color-scheme: dark) {
          :root {
            --bg: #0b0f17;
            --panel: #121826;
            --text: #e5e7eb;
            --muted: #9ca3af;
            --line: #1f2937;
            --accent: #60a5fa;
            --good: #4ade80;
            --mid: #fbbf24;
            --bad: #f87171;
            --in: #0f2a1d;
            --warn-bg: #1f1a08;
          }
        }
        * { box-sizing: border-box; }
        body {
          margin: 0;
          padding: clamp(1.25rem, 4vw, 2.5rem) clamp(0.75rem, 3vw, 1.25rem) 4rem;
          background: var(--bg);
          color: var(--text);
          font: 15px/1.55 ui-sans-serif, system-ui, -apple-system, "Segoe UI", Roboto, sans-serif;
          -webkit-text-size-adjust: 100%;
        }
        header, .scroll, footer, .cards, .legend, h2, h3, .note, section > .sub {
          max-width: 1080px;
          margin-left: auto;
          margin-right: auto;
        }
        .eyebrow {
          margin: 0 0 .35rem;
          text-transform: uppercase;
          letter-spacing: .1em;
          font-size: .72rem;
          font-weight: 700;
          color: var(--accent);
        }
        h1 { margin: 0; font-size: clamp(1.5rem, 6vw, 2.3rem); letter-spacing: -.02em; }
        h2 {
          margin: 2.75rem 0 .25rem;
          font-size: clamp(1.2rem, 4.5vw, 1.6rem);
          letter-spacing: -.01em;
        }
        h3 {
          margin: 1.85rem auto .6rem;
          font-size: clamp(.95rem, 3.4vw, 1.05rem);
          letter-spacing: .01em;
        }
        .sub { margin: .4rem 0 1.5rem; color: var(--muted); font-size: .88rem; }
        .scroll {
          overflow-x: auto;
          -webkit-overflow-scrolling: touch;
          background: var(--panel);
          border: 1px solid var(--line);
          border-radius: 14px;
        }
        table { width: 100%; border-collapse: collapse; font-variant-numeric: tabular-nums; }
        th, td { padding: .7rem .85rem; text-align: left; white-space: nowrap; }
        th {
          background: var(--panel);
          border-bottom: 1px solid var(--line);
          font-size: .72rem;
          text-transform: uppercase;
          letter-spacing: .06em;
          color: var(--muted);
          font-weight: 700;
        }
        td { border-bottom: 1px solid var(--line); }
        tbody tr:last-child td { border-bottom: none; }
        tr.in td { background: var(--in); }
        .num, th.num { text-align: right; }
        .rank { color: var(--muted); width: 2.5rem; }
        .team { white-space: normal; min-width: 13rem; }
        .name { display: block; font-weight: 600; }
        .mgr { display: block; font-size: .78rem; color: var(--muted); }
        .strong { font-weight: 700; }
        .muted { color: var(--muted); }
        .good { color: var(--good); font-weight: 600; }
        .bad { color: var(--bad); font-weight: 600; }
        .bar-cell { min-width: 6.5rem; }
        .bar {
          position: relative;
          display: inline-block;
          width: 100%;
          min-width: 4.5rem;
          padding: .15rem .4rem;
          border-radius: 5px;
          overflow: hidden;
          font-weight: 600;
        }
        .bar::before {
          content: "";
          position: absolute;
          inset: 0 auto 0 0;
          width: var(--pct);
          background: currentColor;
          opacity: .2;
        }
        .bar > span { position: relative; }
        .bar.good { color: var(--good); }
        .bar.mid  { color: var(--mid); }
        .bar.bad  { color: var(--bad); }
        .legend {
          display: flex;
          align-items: center;
          gap: .5rem;
          margin: .7rem auto 0;
          color: var(--muted);
          font-size: .8rem;
        }
        .swatch {
          width: 1.1rem;
          height: .8rem;
          border-radius: 3px;
          background: var(--in);
          border: 1px solid var(--line);
        }
        .cards {
          display: grid;
          grid-template-columns: repeat(auto-fit, minmax(min(100%, 13rem), 1fr));
          gap: .75rem;
          margin-bottom: .5rem;
        }
        .card {
          display: flex;
          flex-direction: column;
          gap: .15rem;
          padding: .9rem 1rem;
          background: var(--panel);
          border: 1px solid var(--line);
          border-radius: 14px;
        }
        .card .big {
          font-size: clamp(1.5rem, 6vw, 1.9rem);
          font-weight: 700;
          letter-spacing: -.02em;
          color: var(--accent);
        }
        .card .cap { font-size: .88rem; font-weight: 600; }
        .card .sub { margin: 0; font-size: .78rem; color: var(--muted); }
        .note { margin: .7rem auto 0; color: var(--muted); font-size: .82rem; }
        .note code {
          padding: .1rem .3rem;
          border-radius: 4px;
          background: var(--bg);
          border: 1px solid var(--line);
          font-size: .95em;
        }
        .note.warn {
          padding: .6rem .8rem;
          background: var(--warn-bg);
          border: 1px solid var(--line);
          border-radius: 10px;
          color: var(--text);
        }
        .note.empty {
          padding: .9rem 1rem;
          background: var(--panel);
          border: 1px dashed var(--line);
          border-radius: 14px;
        }
        footer { margin-top: 2rem; color: var(--muted); font-size: .82rem; }
        footer p { margin: .4rem 0; }
        .stamp { opacity: .75; }

        /* Phones: every table becomes one card per row, labelled from data-label. */
        @media (max-width: 760px) {
          .scroll { background: none; border: none; border-radius: 0; overflow-x: visible; }
          table, tbody, tr, td { display: block; width: 100%; }
          thead { display: none; }
          tr {
            margin-bottom: .7rem;
            padding: .3rem .2rem;
            background: var(--panel);
            border: 1px solid var(--line);
            border-radius: 12px;
          }
          tr.in { border-color: var(--good); }
          tr.in td { background: none; }
          td {
            display: flex;
            align-items: baseline;
            justify-content: space-between;
            gap: 1rem;
            padding: .4rem .75rem;
            border-bottom: 1px solid var(--line);
            white-space: normal;
            text-align: right;
          }
          tr td:last-child { border-bottom: none; }
          td::before {
            content: attr(data-label);
            flex: 0 0 auto;
            font-size: .72rem;
            text-transform: uppercase;
            letter-spacing: .06em;
            color: var(--muted);
            font-weight: 700;
            text-align: left;
          }
          /* The rank and team name read as the card's heading rather than as fields. */
          .standings .rank {
            justify-content: flex-start;
            border-bottom: none;
            padding-bottom: 0;
            font-weight: 700;
            color: var(--accent);
          }
          .standings .rank::before { content: "#"; letter-spacing: 0; }
          .standings .team {
            display: block;
            text-align: left;
            padding-top: .1rem;
            font-size: 1.05rem;
          }
          .standings .team::before { content: none; }
          .bar { width: auto; min-width: 5.5rem; }
          .bar-cell { min-width: 0; }
        }
        """;
}
