using System.Text.Json;
using System.Text.Json.Serialization;

namespace SleeperPowerRankings.Cli;

/// <summary>
/// Remembers the last league and output folder so the prompts can be answered with Enter.
/// Stored beside the user's other app data; a missing or unreadable file is not an error.
/// </summary>
internal sealed record UserSettings
{
    public string? LastLeagueId { get; init; }
    public string? OutputDirectory { get; init; }

    [JsonIgnore]
    internal static string DefaultOutputDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "Sleeper Power Rankings");

    private static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SleeperPowerRankings",
        "settings.json");

    internal static UserSettings Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(FilePath), SettingsJson.Options) ?? new UserSettings()
                : new UserSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Preferences are a convenience; fall back to prompting from scratch.
            return new UserSettings();
        }
    }

    internal void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, SettingsJson.Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not being able to remember the answers should never fail a run.
        }
    }
}
