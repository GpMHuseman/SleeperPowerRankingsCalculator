using System.Text;
using SleeperPowerRankings.Domain;

namespace SleeperPowerRankings.Reporting;

/// <summary>
/// Renders the rankings as an aligned table. Colour is applied only when writing to a
/// terminal that supports it, so the same layout can be handed to a GUI text box.
/// </summary>
internal sealed class ConsoleReport(bool colour)
{
    private const int MaxTeamNameWidth = 30;

    /// <summary>Writes the rankings to stdout, colourised when the terminal allows.</summary>
    internal static void Write(RankingReport report) =>
        Console.Write(new ConsoleReport(Ansi.Enabled).Render(report));

    /// <summary>The same table with no escape sequences, for a log file or a text box.</summary>
    internal static string RenderPlainText(RankingReport report) =>
        new ConsoleReport(colour: false).Render(report);

    internal string Render(RankingReport report)
    {
        var output = new StringBuilder();

        var teamColumnWidth = Math.Min(
            MaxTeamNameWidth,
            Math.Max(12, report.Teams.Max(t => t.Team.DisplayName.Length)));

        var columns = BuildColumns(teamColumnWidth, report);
        var totalWidth = columns.Sum(c => c.Width + 2);

        AppendHeading(output, report, totalWidth);
        AppendHeaderRow(output, columns);
        output.AppendLine(Style(new string('─', totalWidth), Ansi.Dim));

        foreach (var ranked in report.Teams)
        {
            AppendTeamRow(output, columns, ranked, report.League.PlayoffTeams);
        }

        output.AppendLine();
        AppendLegend(output, report);

        return output.ToString();
    }

    private void AppendHeading(StringBuilder output, RankingReport report, int width)
    {
        output.AppendLine();
        output.AppendLine(Style(report.League.Name, Ansi.Bold, Ansi.Cyan));
        output.AppendLine(Style(report.Title, Ansi.Bold, Ansi.White));

        var shape = report.League.DivisionCount > 0
            ? $"{report.League.TeamCount} teams · {report.League.DivisionCount} divisions · {report.League.PlayoffTeams} playoff spots"
            : $"{report.League.TeamCount} teams · {report.League.PlayoffTeams} playoff spots";

        output.AppendLine(Style(shape, Ansi.Dim));
        output.AppendLine(Style(new string('─', width), Ansi.Dim));
    }

    private void AppendHeaderRow(StringBuilder output, IReadOnlyList<Column> columns) =>
        output.AppendLine(string.Join("  ", columns.Select(c =>
            Ansi.Pad(Style(c.Header, Ansi.Bold), c.Width, c.AlignRight))));

    private void AppendTeamRow(
        StringBuilder output, IReadOnlyList<Column> columns, RankedTeam ranked, int playoffCutoff)
    {
        output.AppendLine(string.Join("  ", columns.Select(c =>
            Ansi.Pad(c.Render(ranked), c.Width, c.AlignRight))));

        // A rule under the last playoff spot shows the cut line at a glance.
        if (ranked.Rank == playoffCutoff)
        {
            output.AppendLine(Style(new string('·', columns.Sum(c => c.Width + 2)), Ansi.Dim));
        }
    }

    private void AppendLegend(StringBuilder output, RankingReport report)
    {
        output.AppendLine(Style(report.ProjectionBasis, Ansi.Dim));
        output.AppendLine(Style(
            "Quality rates the power score against what this league has posted at the same week before.",
            Ansi.Dim));
        output.AppendLine(Style(
            "Beats Avg Score = how often this team would outscore a typical team; 50% is average.",
            Ansi.Dim));
        output.AppendLine(Style(
            "Eff = share of roster points that started. Luck = win rate minus all-play win rate.",
            Ansi.Dim));
    }

    private List<Column> BuildColumns(int teamWidth, RankingReport report) =>
    [
        new("#", 3, true, r => Style(r.Rank.ToString(), Ansi.Dim)),
        new("Team", teamWidth, false, r => FormatTeamName(r.Team, teamWidth)),
        new("Rec", 7, true, r => r.Team.Record),
        new("Power", 7, true, r => Style($"{r.Team.PowerScore:0.00}", Ansi.Bold)),
        new("Quality", 12, false, r => FormatQuality(report.QualityOf(r).Label)),
        new("Beats Avg Score", 15, true, r => FormatStrength(r.Team.WinProbabilityVsAverage)),
        new("Avg PF", 7, true, r => $"{r.Team.AverageStarterScore:0.0}"),
        new("Bench", 6, true, r => Style($"{r.Team.AverageBenchScore:0.0}", Ansi.Dim)),
        new("Eff", 5, true, r => $"{r.Team.LineupEfficiency * 100:0}%"),
        new("All-Play", 8, true, r => Style(r.Team.AllPlayRecord, Ansi.Dim)),
        new("Luck", 6, true, r => FormatLuck(r.Team.LuckRating)),
        new("Playoff", 8, true, r => FormatOdds(r.Team.PlayoffOdds)),
        new("Proj Rec", 9, true, r => r.Team.ProjectedRecord),
    ];

    private string FormatTeamName(Team team, int width)
    {
        var name = Ansi.Truncate(team.Name, width - team.Manager.Length - 3);
        return $"{name} {Style($"({team.Manager})", Ansi.Dim)}";
    }

    private string FormatOdds(double odds)
    {
        var text = FormatOddsText(odds);
        var colour = odds switch
        {
            >= 75 => Ansi.Green,
            >= 25 => Ansi.Yellow,
            _ => Ansi.Red,
        };

        return Style(text, colour);
    }

    /// <summary>Shared with the other reports so a percentage reads the same everywhere.</summary>
    internal static string FormatOddsText(double odds) => odds switch
    {
        >= 100 => "100%",
        >= 99.95 => ">99.9%",
        <= 0 => "0%",
        < 0.05 => "<0.1%",
        _ => $"{odds:0.0}%",
    };

    /// <summary>
    /// How often this team would outscore a typical team in the league. 50% is exactly
    /// average; the further from it, the further from the pack.
    /// </summary>
    private string FormatStrength(double probability)
    {
        var percent = probability * 100;
        var colour = percent switch
        {
            >= 60 => Ansi.Green,
            <= 40 => Ansi.Red,
            _ => Ansi.Dim,
        };

        return Style($"{percent:0}%", colour);
    }

    /// <summary>Colours the quality word so the top and bottom of the table stand out.</summary>
    private string FormatQuality(string label)
    {
        var colour = label switch
        {
            "Exceptional" or "Elite" => Ansi.Green,
            "Strong" => Ansi.Green,
            "Poor" or "Dire" => Ansi.Red,
            "Below par" => Ansi.Yellow,
            _ => Ansi.Dim,
        };

        return Style(label, colour);
    }

    private string FormatLuck(double luck)
    {
        var colour = luck switch
        {
            > 0.05 => Ansi.Green,
            < -0.05 => Ansi.Red,
            _ => Ansi.Dim,
        };

        return Style($"{luck * 100:+0;-0;0}", colour);
    }

    private string Style(string text, params string[] codes) =>
        colour ? $"{string.Concat(codes)}{text}{Ansi.Reset}" : text;

    /// <summary>One table column: a header, a fixed width and how to render a cell.</summary>
    private sealed record Column(string Header, int Width, bool AlignRight, Func<RankedTeam, string> Render);
}
