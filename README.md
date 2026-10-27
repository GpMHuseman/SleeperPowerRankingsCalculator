# Sleeper Power Rankings Calculator

Generates weekly power rankings and playoff odds for a [Sleeper](https://sleeper.com)
fantasy football league. Run it, answer three prompts, and it writes a terminal table,
an Excel workbook and a shareable HTML report.

## Running it

There are two front ends over the same library: a desktop app and a console app.

**Desktop app.** Build it once and it lands on your desktop:

```bash
powershell -ExecutionPolicy Bypass -File ..\SleeperPowerRankingsCalculatorApp\install.ps1
```

That publishes a single self-contained executable, installs it to
`%LOCALAPPDATA%\Programs\Sleeper Power Rankings`, and puts a shortcut on the desktop. It
needs nothing installed to run — the .NET runtime is inside the executable — so the same
file works on a machine with no .NET at all. Pass `-Uninstall` to remove both.

It installs outside the repository on purpose, so the shortcut survives a clean or a
rebuild. Re-run the script to update it after a change.

**Console app.** Better output, and easier to script:

```bash
dotnet run --project SleeperPowerRankings.Console
```

It asks for three things, each remembering your last answer:

| Prompt | Notes |
| --- | --- |
| Sleeper league ID | The number in your league's URL: `sleeper.com/leagues/<id>/…` |
| Most recent completed week | Defaults to the last week the league actually finished |
| Output folder | Defaults to `Documents\Sleeper Power Rankings` |

To stop retyping the league ID, copy `league.local.example.json` to `league.local.json`
and put this season's ID in it. That file is git-ignored, so the ID is never committed:

```json
{
  "leagueId": "1234567890123456789",
  "outputDirectory": null
}
```

It is picked up from beside the executable (the build copies it there) or from the working
directory, and takes precedence over the remembered answers. The desktop app reads the same
file and pre-fills its League ID box on open, so on the machine holding the file neither app
asks for the ID. On a fresh clone the file is absent and both simply ask.

Rankings need at least one completed week. While a week is still being played, Sleeper
already reports partial points, so the tool goes by each roster's win/loss record — the
only value that moves when a matchup is final — and tells you when there is nothing to
rank yet.

Reports are written to `<output folder>/<season>/Week N - <season> Power Rankings.{xlsx,html}`.
An existing file is never overwritten; a `(2)` suffix is added instead.

## What it produces

**Terminal** — a ranked table with a rule marking the playoff cut line.

**Excel workbook** — three sheets:
- *Power Rankings* — the summary table, with a colour scale on playoff odds
- *Weekly Scores* — starter and bench points per week, plus per-team spread
- *Projections* — simulated wins, losses, points and seeding odds

**HTML report** — a single self-contained file. Nothing is fetched when it is opened,
so it can be emailed or dropped into a group chat and still render, in light or dark mode.

## Previous seasons

The report ends with a **What previous seasons say** section. Nothing needs setting up and
nothing needs uploading: the league's `previous_league_id` chain is walked back through
every finished season, each one's playoff bracket is read, and each week's scoring is
pulled straight from Sleeper. That gives the record and the scoring it has actually taken
to qualify, who went on to win it, and what a power score has been worth.

An earlier version also read power-rankings workbooks this tool had written in past
seasons. That turned out to be unnecessary — rebuilding the scores from Sleeper reproduced
those workbooks exactly, to three decimal places — so the whole upload path was removed.
Rebuilding is strictly better anyway: a saved file only captures the week it was saved at,
while Sleeper has every week of every season.

The one case it does not cover is a season Sleeper does not hold: anything from before the
league moved to Sleeper, or a league recreated without linking `previous_league_id`. If
that ever comes up, the reader is recoverable from git history.

One statistic is deliberately absent: the qualifying rate by final standings position. The
playoff field *is* the top N by record with points breaking ties, so that number is 100% or
0% by construction and says nothing.

## Reading the power score's value

The score is meant to say how good a team is whenever it is taken, and the league's own
history bears that out. Across six seasons the average moved only from **48.3 in week 1 to
52.0 in week 14** — under four points, nearly all of it the wins term accumulating. A 55 in
week 2 and a 55 in week 14 really are the same thing; week 14 just has more games behind it.

So scores are pooled at face value across every week of every season, which also means the
bands rest on a hundred-odd observations each rather than the dozen a single week could
offer. From 830 team-weeks of this league:

| Power score | Reached playoffs | Rate |
| --- | --- | --- |
| Below 45 | 29 of 119 | 24% |
| 45 to 48 | 43 of 140 | 31% |
| 48 to 50 | 54 of 130 | 42% |
| 50 to 51.5 | 67 of 101 | 66% |
| 51.5 to 55 | 144 of 170 | 85% |
| 55 to 58 | 89 of 97 | 92% |
| 58 and up | 72 of 73 | 99% |

Band edges come from the league's own distribution rather than being written in, since the
score's scale follows the scoring settings.

The berth figures — the cut line, the highest score to miss, the lowest to qualify — are
taken from each season's *final* week, where the cut is actually made. Pooled over every
week they would be meaningless: a low score in week 1 says nothing about qualifying.

Two further things make the number readable.

**A word for the score.** The `Quality` column rates the power score against every score
this league has ever posted — Exceptional, Elite, Strong, Solid, Below par, Poor, Dire —
with the percentile underneath, so the label is checkable.

Measuring against the league's own history rather than against the other eleven teams is
what lets a huge number read as huge. A score of 85.60 came out as *Exceptional — top 1% of
scores this league has ever posted*, because a 193-point week really is that rare. Ranking
alone could only have said "first", which would have looked the same as topping a weak week.

**How often it actually wins.** The `Beats Avg Score` column is how often a team would
outscore a typical team in its league, from the same projected scoring the playoff
simulation uses. 50% is exactly average.

The two answer different questions, and both are worth having. A score can be extreme while
the team behind it is not yet proven: that 85.60 is a top-1% number, but it rests on one
week, so it converts to only a 65% chance of beating an average side. A twenty-point scoring
edge is worth far less in a high-variance league than a low-variance one, and this column
reflects that where a gap in average points does not.

The reconstruction was checked against a workbook this tool wrote in a previous season:
every team matched to three decimals. `PowerScoreFormula` is shared between the live
rankings and the rebuild so the two cannot drift apart.

The report also shows **how much the score is worth week by week**, which is the honest
answer to what it means:

| Measured at | Above-average teams | Below-average teams | Separation |
| --- | --- | --- | --- |
| Week 1 | 73% | 50% | 23% |
| Week 6 | 90% | 28% | 63% |
| Week 14 | 94% | 21% | 72% |

Early in a season the score barely tells the two groups apart. That is a statement about
how much a score has been *earned*, not about what it means: a 55 is a 55 either way, but
in week 1 far fewer teams have shown they can hold one.

## The numbers

**Power score** — the league's long-standing formula, unchanged:

```
power = wins × 0.6  +  avgStarterScore × 0.3  +  avgStarterScore × (1 + bench/starter) × 0.1
```

The third term rewards teams sitting on unused bench production. Ties count as half a win.

**Playoff odds** — 50,000 Monte Carlo seasons. Each remaining game is played out by drawing
both teams' scores from a normal distribution fitted to what they have actually scored.
Every simulated season is then seeded the way Sleeper seeds one: division winners first,
then the best records fill the remaining berths, with total points breaking ties.

Early in the season a team's own average is regressed toward the league average, weighted
by games played against a four-game prior. Without it, a side that wins week one by fifty
points projects as though it will keep doing that, which produced 100% playoff odds and a
13.8-0.2 record off a single game. The reported averages and the power score are left
alone — only the forecast is regressed.

The remaining schedule comes from Sleeper's own matchup data, so teams are projected against
the opponents they will really face.

**Lineup efficiency** — share of total roster production that came from the starting lineup.
Low efficiency means points are being left on the bench.

**All-play record and luck** — every team is scored against every *other* team's score each
week. Luck is real win rate minus all-play win rate: positive means the schedule has been
kind, negative means good scores keep running into better ones.

## League configuration

Season length, division count and playoff berths are read from the Sleeper API
(`playoff_week_start`, `divisions`, `playoff_teams`) rather than hard-coded, so the tool
works for any league. If a league omits its division count, it is inferred from the
divisions the rosters themselves report.

## Using it from another app

The desktop app (`SleeperPowerRankingsCalculatorApp`) drives the same pipeline through one
public entry point:

```csharp
using SleeperPowerRankings;

var result = await PowerRankings.GenerateAsync(new PowerRankingsRequest
{
    LeagueId = "1234567890123456789",
    Week = null,              // null = through the last completed week
    OutputDirectory = null,   // null = the default Documents folder
});

textBox.Text = result.Summary;        // the standings as a plain-text table
var odds = result.Standings[0].PlayoffOdds;
```

`PowerRankingsResult` carries the file paths, a `Standings` list for binding to a grid, and
`CompletedWeeks` — check it for `0` to tell whether anything has actually been settled yet.

This replaces the old `Program.RunApi(string[])`, which read its league ID and week from
fixed positions in a four-element array alongside two credentials it no longer used.

## Development

```bash
dotnet build
dotnet test
```

.NET 9. The only runtime dependency is [ClosedXML](https://github.com/ClosedXML/ClosedXML)
for the workbook; everything else is base class library.

```
SleeperPowerRankingsCalculator/   class library, the whole calculator
  Sleeper/      Typed client and DTOs for the Sleeper API
  Domain/       Team, Week, LeagueSettings, and the loader that builds them
  Analysis/     Averages, power score, lineup efficiency, all-play records
  Simulation/   Monte Carlo season projection
  History/      Previous seasons from Sleeper, and the analytics over them
  Reporting/    Console, Excel and HTML output
  Cli/          Prompts and remembered settings

SleeperPowerRankings.Console/    console front end (Program.cs)
SleeperPowerRankings.Tests/      tests over the library
```

The desktop app lives in a separate repository, `SleeperPowerRankingsCalculatorApp`, and
references the library by project path.
