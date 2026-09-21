using SleeperPowerRankings.Domain;

namespace SleeperPowerRankings.Reporting;

/// <summary>
/// Builds the output file names. Replaces the previous hard-coded
/// <c>F:\Users\mikeh\Desktop\...</c> path and its millisecond-stamped file names.
/// </summary>
internal static class OutputPaths
{
    /// <summary>
    /// Picks a base path under <c>{root}/{season}/</c> that is free for every requested
    /// extension, appending " (2)", " (3)" and so on rather than overwriting a previous run.
    /// Choosing one suffix for all formats keeps the workbook and the web report named alike.
    /// </summary>
    /// <returns>The path without an extension; callers append their own.</returns>
    internal static string BuildBasePath(string root, LeagueSettings league, params string[] extensions)
    {
        var directory = Path.Combine(root, Sanitize(league.SeasonLabel));
        var baseName = Sanitize($"Week {league.CurrentWeek} - {league.SeasonLabel} Power Rankings");

        var candidate = Path.Combine(directory, baseName);
        var attempt = 2;

        while (extensions.Any(ext => File.Exists($"{candidate}.{ext}")))
        {
            candidate = Path.Combine(directory, $"{baseName} ({attempt})");
            attempt++;
        }

        return candidate;
    }

    private static string Sanitize(string name) =>
        string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)).Trim();
}
