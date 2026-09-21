using System.Text.Json;

namespace SleeperPowerRankings.Cli;

/// <summary>
/// Optional, git-ignored file holding this season's league ID so the prompts come
/// pre-filled without the ID ever being committed. See league.local.example.json
/// for the format.
/// <para>
/// When present it takes precedence over the remembered answers in
/// <see cref="UserSettings"/>, so the file is always the authoritative default.
/// </para>
/// </summary>
internal sealed record LocalDefaults
{
    public string? LeagueId { get; init; }
    public string? OutputDirectory { get; init; }

    internal const string FileName = "league.local.json";

    internal static LocalDefaults Empty { get; } = new();

    /// <summary>
    /// Looks beside the executable first — the build copies the file there — then in the
    /// working directory, so it is found whether the app is launched from Visual Studio,
    /// from its output folder, or via <c>dotnet run</c> from the repository root.
    /// </summary>
    internal static LocalDefaults Load()
    {
        foreach (var path in CandidatePaths())
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                var loaded = JsonSerializer.Deserialize<LocalDefaults>(
                    File.ReadAllText(path),
                    SettingsJson.Options);

                if (loaded is not null)
                {
                    return loaded;
                }
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                // A malformed local file should never stop a run; fall through to prompting.
                Console.WriteLine($"  Ignoring {Path.GetFileName(path)}: {ex.Message}");
                return Empty;
            }
        }

        return Empty;
    }

    private static IEnumerable<string> CandidatePaths()
    {
        yield return Path.Combine(AppContext.BaseDirectory, FileName);
        yield return Path.Combine(Directory.GetCurrentDirectory(), FileName);
    }
}
