using SleeperPowerRankings.Domain;

namespace SleeperPowerRankings.Simulation;

/// <summary>A remaining regular-season game, stored by team index rather than roster id.</summary>
internal readonly record struct FutureMatchup(int TeamA, int TeamB);

/// <summary>
/// Monte Carlo projection of the rest of the regular season.
/// <para>
/// Two things separate this from the previous implementation. Weekly scores are drawn from
/// each team's own normal distribution rather than a coin flip between +14% and -14%, so the
/// iterations actually explore the outcome space. And results accumulate onto the real teams
/// instead of onto throwaway copies, which is why projected records used to come out as 0-14.
/// </para>
/// </summary>
internal static class SeasonSimulator
{
    internal const int DefaultIterations = 50_000;

    internal static void Run(List<Team> teams, LeagueSettings league, int iterations = DefaultIterations)
    {
        if (teams.Count == 0)
        {
            return;
        }

        var schedule = BuildFutureSchedule(teams, league);

        // With no games left the season is already decided, so one pass is exact.
        if (schedule.Count == 0)
        {
            iterations = 1;
        }

        var input = SimulationInput.From(teams, league);
        var totals = new Accumulator(teams.Count);
        var mergeLock = new object();

        Parallel.For(
            0,
            iterations,
            () => new WorkerState(teams.Count, Random.Shared.Next()),
            (_, _, worker) =>
            {
                RunSingleSeason(input, schedule, worker);
                return worker;
            },
            worker =>
            {
                lock (mergeLock)
                {
                    totals.Merge(worker.Totals);
                }
            });

        ApplyResults(teams, totals, iterations);
    }

    /// <summary>
    /// Collects each remaining matchup once, from Sleeper's published schedule.
    /// Byes and unscheduled weeks are skipped rather than invented.
    /// </summary>
    private static List<FutureMatchup> BuildFutureSchedule(List<Team> teams, LeagueSettings league)
    {
        var indexByRoster = teams
            .Select((team, index) => (team.RosterId, index))
            .ToDictionary(x => x.RosterId, x => x.index);

        var schedule = new List<FutureMatchup>();
        var seen = new HashSet<(int Week, int TeamA, int TeamB)>();

        foreach (var team in teams)
        {
            foreach (var week in team.Weeks)
            {
                if (week.WeekNumber <= league.CurrentWeek || week.WeekNumber > league.LastRegularSeasonWeek)
                {
                    continue;
                }

                if (week.OpponentRosterId is not { } opponentRosterId
                    || !indexByRoster.TryGetValue(team.RosterId, out var teamIndex)
                    || !indexByRoster.TryGetValue(opponentRosterId, out var opponentIndex))
                {
                    continue;
                }

                // Each matchup shows up on both rosters; keep one copy, keyed consistently.
                var key = (week.WeekNumber, Math.Min(teamIndex, opponentIndex), Math.Max(teamIndex, opponentIndex));
                if (seen.Add(key))
                {
                    schedule.Add(new FutureMatchup(teamIndex, opponentIndex));
                }
            }
        }

        return schedule;
    }

    private static void RunSingleSeason(SimulationInput input, List<FutureMatchup> schedule, WorkerState worker)
    {
        var teamCount = input.Means.Length;
        var wins = worker.Wins;
        var losses = worker.Losses;
        var points = worker.Points;

        Array.Copy(input.BaseWins, wins, teamCount);
        Array.Copy(input.BaseLosses, losses, teamCount);
        Array.Copy(input.BasePoints, points, teamCount);

        foreach (var (teamA, teamB) in schedule)
        {
            var scoreA = worker.NextScore(input.Means[teamA], input.StdDevs[teamA]);
            var scoreB = worker.NextScore(input.Means[teamB], input.StdDevs[teamB]);

            points[teamA] += scoreA;
            points[teamB] += scoreB;

            if (scoreA > scoreB)
            {
                wins[teamA]++;
                losses[teamB]++;
            }
            else if (scoreB > scoreA)
            {
                wins[teamB]++;
                losses[teamA]++;
            }
            else
            {
                // Vanishingly rare with continuous scores, but Sleeper does allow ties.
                wins[teamA] += 0.5;
                wins[teamB] += 0.5;
                losses[teamA] += 0.5;
                losses[teamB] += 0.5;
            }
        }

        SeedPlayoffs(input, worker);

        var totals = worker.Totals;
        for (var i = 0; i < teamCount; i++)
        {
            totals.Wins[i] += wins[i];
            totals.Losses[i] += losses[i];
            totals.Points[i] += points[i];
        }
    }

    /// <summary>
    /// Orders the league by record (points break ties), awards each division to its
    /// best finisher, then fills the remaining berths with the best teams left.
    /// </summary>
    private static void SeedPlayoffs(SimulationInput input, WorkerState worker)
    {
        var teamCount = input.Means.Length;
        var order = worker.Order;
        var selected = worker.Selected;
        var wins = worker.Wins;
        var points = worker.Points;
        var tiebreak = worker.Tiebreak;

        for (var i = 0; i < teamCount; i++)
        {
            order[i] = i;
            selected[i] = false;
            tiebreak[i] = worker.NextUnit();
        }

        Array.Sort(order, (a, b) =>
        {
            var byRecord = wins[b].CompareTo(wins[a]);
            if (byRecord != 0)
            {
                return byRecord;
            }

            var byPoints = points[b].CompareTo(points[a]);
            if (byPoints != 0)
            {
                return byPoints;
            }

            // Teams level on both record and points are separated by a coin flip rather
            // than by their position in the list, which would hand the same teams every
            // berth in the degenerate case where no games have been played yet.
            return tiebreak[b].CompareTo(tiebreak[a]);
        });

        var totals = worker.Totals;
        var playoffSpots = Math.Min(input.PlayoffTeams, teamCount);
        var topSeed = -1;
        var taken = 0;

        // Division winners are seeded ahead of wild cards. The top seed is the best of
        // them, which is not necessarily the first division's winner, so track how far
        // up the standings each winner sits rather than the order divisions are visited.
        var topSeedPosition = int.MaxValue;

        for (var division = 1; division <= input.DivisionCount && taken < playoffSpots; division++)
        {
            for (var position = 0; position < teamCount; position++)
            {
                var teamIndex = order[position];
                if (input.Divisions[teamIndex] != division || selected[teamIndex])
                {
                    continue;
                }

                selected[teamIndex] = true;
                totals.DivisionTitles[teamIndex]++;
                totals.PlayoffAppearances[teamIndex]++;
                taken++;

                if (position < topSeedPosition)
                {
                    topSeedPosition = position;
                    topSeed = teamIndex;
                }

                break;
            }
        }

        foreach (var teamIndex in order)
        {
            if (taken >= playoffSpots)
            {
                break;
            }

            if (selected[teamIndex])
            {
                continue;
            }

            selected[teamIndex] = true;
            totals.PlayoffAppearances[teamIndex]++;
            taken++;

            if (topSeed < 0)
            {
                topSeed = teamIndex;
            }
        }

        if (topSeed >= 0)
        {
            totals.TopSeeds[topSeed]++;
        }
    }

    private static void ApplyResults(List<Team> teams, Accumulator totals, int iterations)
    {
        for (var i = 0; i < teams.Count; i++)
        {
            var team = teams[i];
            team.PlayoffOdds = 100.0 * totals.PlayoffAppearances[i] / iterations;
            team.DivisionTitleOdds = 100.0 * totals.DivisionTitles[i] / iterations;
            team.TopSeedOdds = 100.0 * totals.TopSeeds[i] / iterations;
            team.AverageProjectedWins = totals.Wins[i] / iterations;
            team.AverageProjectedLosses = totals.Losses[i] / iterations;
            team.AverageProjectedPoints = totals.Points[i] / iterations;
        }
    }

    /// <summary>Immutable per-team inputs, flattened into arrays for the hot loop.</summary>
    private sealed class SimulationInput
    {
        internal required double[] Means { get; init; }
        internal required double[] StdDevs { get; init; }
        internal required double[] BaseWins { get; init; }
        internal required double[] BaseLosses { get; init; }
        internal required double[] BasePoints { get; init; }
        internal required int[] Divisions { get; init; }
        internal required int PlayoffTeams { get; init; }
        internal required int DivisionCount { get; init; }

        internal static SimulationInput From(List<Team> teams, LeagueSettings league) => new()
        {
            Means = teams.Select(t => t.ProjectedScoreMean).ToArray(),
            StdDevs = teams.Select(t => t.ProjectedScoreStdDev).ToArray(),
            BaseWins = teams.Select(t => t.Wins + t.Ties * 0.5).ToArray(),
            BaseLosses = teams.Select(t => t.Losses + t.Ties * 0.5).ToArray(),
            BasePoints = teams.Select(t => t.PointsFor).ToArray(),
            Divisions = teams.Select(t => t.Division).ToArray(),
            PlayoffTeams = league.PlayoffTeams,
            DivisionCount = league.DivisionCount,
        };
    }

    /// <summary>Per-thread scratch space, allocated once and reused across iterations.</summary>
    private sealed class WorkerState(int teamCount, int seed)
    {
        private readonly Random _random = new(seed);
        private double _spareGaussian;
        private bool _hasSpareGaussian;

        internal double[] Wins { get; } = new double[teamCount];
        internal double[] Losses { get; } = new double[teamCount];
        internal double[] Points { get; } = new double[teamCount];
        internal int[] Order { get; } = new int[teamCount];
        internal bool[] Selected { get; } = new bool[teamCount];
        internal double[] Tiebreak { get; } = new double[teamCount];
        internal Accumulator Totals { get; } = new(teamCount);

        /// <summary>A uniform value in [0, 1), used to settle exact ties in the standings.</summary>
        internal double NextUnit() => _random.NextDouble();

        /// <summary>
        /// Draws a weekly score from the team's own normal distribution, floored at zero.
        /// Box-Muller produces two independent samples per call, so the spare is kept.
        /// </summary>
        internal double NextScore(double mean, double stdDev)
        {
            if (_hasSpareGaussian)
            {
                _hasSpareGaussian = false;
                return Math.Max(0, mean + stdDev * _spareGaussian);
            }

            // 1 - NextDouble() keeps the value off zero, where Log is undefined.
            var magnitude = Math.Sqrt(-2.0 * Math.Log(1.0 - _random.NextDouble()));
            var angle = 2.0 * Math.PI * _random.NextDouble();

            _spareGaussian = magnitude * Math.Sin(angle);
            _hasSpareGaussian = true;

            return Math.Max(0, mean + stdDev * (magnitude * Math.Cos(angle)));
        }
    }

    /// <summary>Running totals across iterations, merged from each worker at the end.</summary>
    private sealed class Accumulator(int teamCount)
    {
        internal double[] Wins { get; } = new double[teamCount];
        internal double[] Losses { get; } = new double[teamCount];
        internal double[] Points { get; } = new double[teamCount];
        internal long[] PlayoffAppearances { get; } = new long[teamCount];
        internal long[] DivisionTitles { get; } = new long[teamCount];
        internal long[] TopSeeds { get; } = new long[teamCount];

        internal void Merge(Accumulator other)
        {
            for (var i = 0; i < Wins.Length; i++)
            {
                Wins[i] += other.Wins[i];
                Losses[i] += other.Losses[i];
                Points[i] += other.Points[i];
                PlayoffAppearances[i] += other.PlayoffAppearances[i];
                DivisionTitles[i] += other.DivisionTitles[i];
                TopSeeds[i] += other.TopSeeds[i];
            }
        }
    }
}
