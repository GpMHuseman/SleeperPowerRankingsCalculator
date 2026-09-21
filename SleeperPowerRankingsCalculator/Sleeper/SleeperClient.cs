using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace SleeperPowerRankings.Sleeper;

/// <summary>Thrown when the Sleeper API is unreachable or returns something unusable.</summary>
internal sealed class SleeperApiException(string message, Exception? inner = null)
    : Exception(message, inner);

/// <summary>Read-only client for the endpoints this tool needs.</summary>
internal sealed class SleeperClient(HttpClient http)
{
    private const string BaseUrl = "https://api.sleeper.app/v1";

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
    };

    internal async Task<LeagueDto> GetLeagueAsync(string leagueId, CancellationToken ct)
    {
        var league = await GetAsync<LeagueDto>($"league/{leagueId}", ct);
        if (league?.Settings is null)
        {
            throw new SleeperApiException(
                $"League '{leagueId}' was not found, or is not public. Double-check the league ID.");
        }

        return league;
    }

    internal async Task<IReadOnlyList<RosterDto>> GetRostersAsync(string leagueId, CancellationToken ct)
    {
        var rosters = await GetAsync<List<RosterDto>>($"league/{leagueId}/rosters", ct);
        if (rosters is null || rosters.Count == 0)
        {
            throw new SleeperApiException($"League '{leagueId}' returned no rosters.");
        }

        return rosters;
    }

    internal async Task<IReadOnlyList<UserDto>> GetUsersAsync(string leagueId, CancellationToken ct)
        => await GetAsync<List<UserDto>>($"league/{leagueId}/users", ct) ?? [];

    /// <summary>
    /// Fetches every requested week's matchups concurrently. Weeks that have not been
    /// scheduled yet come back as an empty list rather than an error.
    /// </summary>
    internal async Task<IReadOnlyDictionary<int, IReadOnlyList<MatchupDto>>> GetMatchupsAsync(
        string leagueId, IEnumerable<int> weeks, CancellationToken ct)
    {
        var requests = weeks
            .Distinct()
            .Select(async week =>
            {
                var matchups = await GetAsync<List<MatchupDto>>($"league/{leagueId}/matchups/{week}", ct);
                return (Week: week, Matchups: (IReadOnlyList<MatchupDto>)(matchups ?? []));
            })
            .ToList();

        var results = await Task.WhenAll(requests);
        return results.ToDictionary(r => r.Week, r => r.Matchups);
    }

    /// <summary>
    /// The championship bracket for a finished season. Every roster appearing in it made
    /// the playoffs. Returns an empty list while a season is still in progress.
    /// </summary>
    internal async Task<IReadOnlyList<BracketMatchDto>> GetWinnersBracketAsync(
        string leagueId, CancellationToken ct) =>
        await GetAsync<List<BracketMatchDto>>($"league/{leagueId}/winners_bracket", ct) ?? [];

    private async Task<T?> GetAsync<T>(string path, CancellationToken ct)
    {
        var url = $"{BaseUrl}/{path}";
        HttpResponseMessage response;
        try
        {
            response = await http.GetAsync(url, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new SleeperApiException($"Could not reach the Sleeper API at {url}. Check your connection.", ex);
        }

        // Sleeper answers 404 for resources that simply don't exist yet (e.g. an unplayed week).
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return default;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new SleeperApiException($"Sleeper returned {(int)response.StatusCode} {response.ReasonPhrase} for {url}.");
        }

        try
        {
            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
        }
        catch (JsonException ex)
        {
            throw new SleeperApiException($"Could not parse the response from {url}.", ex);
        }
    }
}
