using System.Text.Json;

namespace SleeperPowerRankings.Cli;

/// <summary>Shared JSON settings for the small on-disk config files.</summary>
internal static class SettingsJson
{
    /// <summary>
    /// Case-insensitive so a hand-written file may use either "leagueId" or "LeagueId",
    /// and tolerant of trailing commas and comments for the same reason.
    /// </summary>
    internal static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };
}
