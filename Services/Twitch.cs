using System.Net.Http.Headers;
using System.Text.Json;
using ClipBrowser.Models;
namespace ClipBrowser.Services;
static class Twitch
{
    static readonly HttpClient Api = new() { BaseAddress = new("https://api.twitch.tv/helix/") };

    static async Task<JsonElement> Get(string path)
    {
        var client = Environment.GetEnvironmentVariable("TWITCH_CLIENT_ID");
        var token = Environment.GetEnvironmentVariable("TWITCH_ACCESS_TOKEN");
        if (string.IsNullOrWhiteSpace(client) || string.IsNullOrWhiteSpace(token))
            throw new Exception("Set TWITCH_CLIENT_ID and TWITCH_ACCESS_TOKEN before launch. See README.md.");
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Client-Id", client);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await Api.SendAsync(request);
        if ((int)response.StatusCode == 401) throw new Exception("Check your Twitch client ID and token. The token may have expired.");
        response.EnsureSuccessStatusCode();
        return JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());
    }

    public static async Task<List<Clip>> Fetch(string login, DateTime? start, DateTime? end)
    {
        var users = (await Get("users?login=" + Uri.EscapeDataString(login))).GetProperty("data");
        if (users.GetArrayLength() == 0) throw new Exception("Streamer not found.");
        var path = "clips?first=100&broadcaster_id=" + users[0].GetProperty("id").GetString();
        if (start.HasValue)
            path += $"&started_at={start.Value.ToUniversalTime():O}&ended_at={(end ?? DateTime.Now).ToUniversalTime():O}";
        var rows = new List<Clip>();
        var seen = new HashSet<string>();
        string? cursor = null;
        for (int page = 0; page < 10; page++)
        {
            var json = await Get(path + (cursor == null ? "" : "&after=" + Uri.EscapeDataString(cursor)));
            foreach (var item in json.GetProperty("data").EnumerateArray())
            {
                string S(string key) => item.GetProperty(key).GetString() ?? "";
                if (seen.Add(S("id")))
                    rows.Add(new(S("title"), item.GetProperty("duration").GetDouble(),
                        item.GetProperty("view_count").GetInt32(), S("game_id"), S("creator_name"),
                        item.GetProperty("created_at").GetDateTimeOffset().LocalDateTime, S("url"), S("thumbnail_url")));
            }
            if (!json.GetProperty("pagination").TryGetProperty("cursor", out var next)) break;
            cursor = next.GetString();
            if (string.IsNullOrEmpty(cursor)) break;
        }
        var games = new Dictionary<string,string>();
        foreach (var batch in rows.Select(c => c.Category).Where(x => x != "" && x != "0").Distinct().Chunk(100))
        {
            var result = await Get("games?id=" + string.Join("&id=", batch));
            foreach (var game in result.GetProperty("data").EnumerateArray())
                games[game.GetProperty("id").GetString()!] = game.GetProperty("name").GetString()!;
        }
        return rows.Select(c => c with { Category = games.GetValueOrDefault(c.Category, "Unknown") }).ToList();
    }
}
