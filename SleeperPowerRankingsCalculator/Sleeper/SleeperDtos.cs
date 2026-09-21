using System.Text.Json.Serialization;

namespace SleeperPowerRankings.Sleeper;

/// <summary>
/// Wire models for the public Sleeper API. Property names are mapped from the API's
/// snake_case by <see cref="SleeperClient.JsonOptions"/>, so they stay idiomatic C# here.
/// Every field the API can omit or null out is modelled as nullable.
/// </summary>
internal sealed record LeagueDto
{
    public string? LeagueId { get; init; }
    /// <summary>The league this one carried over from, or null for its first season.</summary>
    public string? PreviousLeagueId { get; init; }

    public string? Name { get; init; }
    public string? Season { get; init; }
    public int TotalRosters { get; init; }
    public LeagueSettingsDto? Settings { get; init; }
}

internal sealed record LeagueSettingsDto
{
    /// <summary>First week of the playoffs; the regular season ends the week before.</summary>
    public int PlayoffWeekStart { get; init; }

    public int PlayoffTeams { get; init; }

    /// <summary>Number of divisions, or 0/absent when the league does not use them.</summary>
    public int Divisions { get; init; }

    /// <summary>Sleeper's current week counter for the league.</summary>
    public int Leg { get; init; }
}

internal sealed record RosterDto
{
    public int RosterId { get; init; }
    public string? OwnerId { get; init; }
    public RosterSettingsDto? Settings { get; init; }
}

internal sealed record RosterSettingsDto
{
    public int Wins { get; init; }
    public int Losses { get; init; }
    public int Ties { get; init; }

    /// <summary>Whole points scored. The fractional part lives in <see cref="FptsDecimal"/> as hundredths.</summary>
    public int Fpts { get; init; }
    public int FptsDecimal { get; init; }
    public int FptsAgainst { get; init; }
    public int FptsAgainstDecimal { get; init; }

    /// <summary>1-based division index, or 0 when the league has no divisions.</summary>
    public int Division { get; init; }
}

internal sealed record UserDto
{
    public string? UserId { get; init; }
    public string? DisplayName { get; init; }
    public UserMetadataDto? Metadata { get; init; }
}

internal sealed record UserMetadataDto
{
    public string? TeamName { get; init; }
}

internal sealed record MatchupDto
{
    public int RosterId { get; init; }

    /// <summary>Null when the roster has no scheduled opponent that week (bye, or an unscheduled week).</summary>
    public int? MatchupId { get; init; }

    public double Points { get; init; }

    /// <summary>Player ids in the starting lineup. Empty slots come back as "0".</summary>
    public string[]? Starters { get; init; }

    /// <summary>Per-player scoring for the whole roster; null before a week has been scored.</summary>
    [JsonPropertyName("players_points")]
    public Dictionary<string, double>? PlayersPoints { get; init; }
}

/// <summary>
/// One match in a playoff bracket. Sleeper fills <c>t1</c>/<c>t2</c> with roster ids once a
/// match is decided, but with a placeholder object such as <c>{"w":1}</c> beforehand, so
/// both are read leniently.
/// </summary>
internal sealed record BracketMatchDto
{
    /// <summary>Match id within the bracket.</summary>
    public int M { get; init; }

    /// <summary>Round number, counting from the first playoff round.</summary>
    public int R { get; init; }

    /// <summary>
    /// The place this match decides. 1 is the championship; absent for ordinary matches.
    /// </summary>
    public int? P { get; init; }

    /// <summary>Winning roster id, null until the match is played.</summary>
    public int? W { get; init; }

    /// <summary>Losing roster id, null until the match is played.</summary>
    public int? L { get; init; }

    [JsonConverter(typeof(LenientRosterIdConverter))]
    public int? T1 { get; init; }

    [JsonConverter(typeof(LenientRosterIdConverter))]
    public int? T2 { get; init; }
}

/// <summary>
/// Reads a bracket slot that is either a roster id or a "decided by another match"
/// placeholder object, yielding null for the placeholder rather than failing the parse.
/// </summary>
internal sealed class LenientRosterIdConverter : System.Text.Json.Serialization.JsonConverter<int?>
{
    public override int? Read(
        ref System.Text.Json.Utf8JsonReader reader,
        Type typeToConvert,
        System.Text.Json.JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case System.Text.Json.JsonTokenType.Number:
                return reader.GetInt32();

            case System.Text.Json.JsonTokenType.Null:
                return null;

            default:
                reader.Skip();
                return null;
        }
    }

    public override void Write(
        System.Text.Json.Utf8JsonWriter writer, int? value, System.Text.Json.JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteNumberValue(value.Value);
        }
    }
}
