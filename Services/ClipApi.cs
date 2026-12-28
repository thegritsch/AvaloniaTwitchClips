using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClipBrowser.Models;

namespace ClipBrowser.Services;

internal sealed class ClipApi(Uri? address = null, string? localKey = null)
{
    static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(165) };

    internal static bool Embedded
    {
        get
        {
            try
            {
                using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "backend.json")));
                return settings.RootElement.TryGetProperty("BaseUrl", out var url) &&
                    url.ValueKind == JsonValueKind.String && url.GetString() == "embedded";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
            {
                return false;
            }
        }
    }

    static Uri ReadAddress()
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "backend.json")));
        string? value = settings.RootElement.GetProperty("BaseUrl").GetString();
        if (!Uri.TryCreate(value?.TrimEnd('/') + "/", UriKind.Absolute, out var url)
            || !(url.Scheme == "https" || (url.Scheme == "http" && url.IsLoopback))
            || url.UserInfo != "" || url.Query != "" || url.Fragment != "")
            throw new InvalidOperationException("Set a valid HTTPS server address in backend.json.");
        return url;
    }

    Uri? readyServer;
    DateTimeOffset checkedAt;

    // Render may send a loading page or transient gateway error during a cold start.
    // Probe only on demand, leaving the instance free to sleep between demonstrations.
    async Task WaitUntilReady(Uri server)
    {
        if (localKey != null || (readyServer == server &&
            DateTimeOffset.UtcNow - checkedAt < TimeSpan.FromMinutes(12))) return;

        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(110));
        try
        {
            while (true)
            {
                try
                {
                    using var response = await Http.GetAsync(new Uri(server, "health"), budget.Token);
                    if (response.IsSuccessStatusCode &&
                        response.Content.Headers.ContentType?.MediaType == "application/json")
                    {
                        using var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync(budget.Token));
                        if (data.RootElement.ValueKind == JsonValueKind.Object &&
                            data.RootElement.TryGetProperty("status", out var status) && status.ToString() == "up")
                        {
                            readyServer = server;
                            checkedAt = DateTimeOffset.UtcNow;
                            return;
                        }
                    }
                    if ((int)response.StatusCode is >= 300 and < 500 and not 408 and not 429)
                        throw new InvalidOperationException("Check the clip server URL in backend.json.");
                }
                catch (HttpRequestException ex) when (ex.HttpRequestError is HttpRequestError.ConnectionError
                    or HttpRequestError.ResponseEnded) { }
                await Task.Delay(TimeSpan.FromSeconds(4), budget.Token);
            }
        }
        catch (OperationCanceledException)
        {
            throw new InvalidOperationException("The clip server is still starting or offline. Try again shortly.");
        }
    }

    public async Task<List<Clip>> Fetch(string login, DateTime? start, DateTime? end)
    {
        var path = "api/clips?login=" + Uri.EscapeDataString(login);
        if (start.HasValue) path += $"&start={start.Value.ToUniversalTime():O}";
        if (end.HasValue) path += $"&end={end.Value.ToUniversalTime():O}";
        try
        {
            var server = address ?? ReadAddress();
            await WaitUntilReady(server);
            using var search = new CancellationTokenSource(TimeSpan.FromSeconds(55));
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(server, path));
            if (localKey != null) request.Headers.Add("X-ClipBrowser-Session", localKey);
            using var response = await Http.SendAsync(request, search.Token);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(response.StatusCode switch
                {
                    HttpStatusCode.BadRequest => "Check the streamer name and date range.",
                    HttpStatusCode.NotFound => "Streamer not found.",
                    HttpStatusCode.TooManyRequests => $"Search limit reached. Retry in {Math.Ceiling(response.Headers.RetryAfter?.Delta?.TotalSeconds ?? 60)} seconds.",
                    HttpStatusCode.BadGateway when localKey != null => "Twitch request failed. Check your credentials in Settings or try again later.",
                    _ => "The clip service is temporarily unavailable. Try again later."
                });
            var clips = await response.Content.ReadFromJsonAsync<List<Clip>>() ?? [];
            return clips.Select(c => c with { Date = c.Date.ToLocalTime() }).ToList();
        }
        catch (HttpRequestException) { throw new InvalidOperationException("Cannot reach the clip server. Check your connection or server address."); }
        catch (OperationCanceledException) { throw new InvalidOperationException("Search timed out. Try a shorter date range."); }
    }
}


