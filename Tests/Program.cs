using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using ClipBrowser.Services;
using System.Net;

var fake = new MockTwitch();
using var upstream = new HttpClient(fake);
var session = new TwitchSession(upstream, TimeProvider.System, "fake-id", "fake-secret");
await using var server = ClipServer.Create(["--urls", "http://127.0.0.1:0"], session);
await server.StartAsync();
var address = new Uri(server.Urls.Single());
using var http = new HttpClient { BaseAddress = address };
var client = new ClipApi(address);

void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    Console.WriteLine("Passed " + description);
}

try
{
    var clips = await client.Fetch("Example", null, null);
    Check(clips.Single().Category == "Music" && clips[0].Date.ToUniversalTime().Hour == 12,
        "desktop to server to simulated Twitch, including UTC and category mapping");
    Check(fake.Tokens == 2 && fake.Calls == 6, "automatic renewal after one upstream 401");
    var cached = await http.GetStringAsync("api/clips?login=example");
    Check(fake.Calls == 6 && !cached.Contains("fake-"), "cached results and no credential disclosure");
    await client.Fetch("Example", DateTime.UtcNow.AddDays(-2), DateTime.UtcNow.AddDays(-1));
    Check(fake.Dated && fake.Tokens == 2, "date range and token reuse");
    Check((await http.GetAsync("api/clips?login=bad%2Fname")).StatusCode == HttpStatusCode.BadRequest,
        "invalid login rejected");
    Check((await http.GetAsync("api/clips?login=missing")).StatusCode == HttpStatusCode.NotFound,
        "missing account");
    var failed = await http.GetAsync("api/clips?login=broken");
    Check(failed.StatusCode == HttpStatusCode.BadGateway &&
        !(await failed.Content.ReadAsStringAsync()).Contains("fake-"), "sanitized upstream failure");
    for (int i = 0; i < 2; i++) await http.GetAsync("api/clips?login=example");
    http.DefaultRequestHeaders.Add("CF-Connecting-IP", "192.0.2.85");
    http.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.86");
    using var denied = await http.GetAsync("api/clips?login=example");
    Check(denied.StatusCode == HttpStatusCode.TooManyRequests && denied.Headers.RetryAfter != null,
        "direct host ignores spoofed headers and returns Retry-After");
}
finally { await server.StopAsync(); }

await using (var embedded = ClipServer.Create([], session, "test-key"))
{
    await embedded.StartAsync();
    var url = new Uri(embedded.Urls.Single());
    Check(url.Host == "127.0.0.1" && url.Port > 0, "private loopback listener");
    Check((await http.GetAsync(new Uri(url, "/health"))).StatusCode == HttpStatusCode.Forbidden,
        "requests without the local key rejected");
    var results = await new ClipApi(url, "test-key").Fetch("example", null, null);
    Check(results.Count == 1, "embedded backend search");
    await embedded.StopAsync();
}

await using (var proxy = ClipServer.Create(["--urls", "http://127.0.0.1:0", "--ClipDemo:RenderProxy", "true"], session))
{
    await proxy.StartAsync();
    using var edge = new HttpClient { BaseAddress = new Uri(proxy.Urls.Single()) };
    async Task<HttpStatusCode> Search(string ip)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/clips?login=example");
        request.Headers.Add("CF-Connecting-IP", ip);
        request.Headers.Add("X-Forwarded-For", "192.0.2.77, " + ip);
        using var response = await edge.SendAsync(request);
        return response.StatusCode;
    }
    for (int i = 0; i < 8; i++)
        if (await Search("192.0.2.1") != HttpStatusCode.OK) throw new Exception("early rejection");
    Check(await Search("::ffff:192.0.2.1") == HttpStatusCode.TooManyRequests, "per-IP cap and mapped IPv4 normalization");
    for (int i = 0; i < 16; i++)
        if (await Search(i < 8 ? "192.0.2.2" : "192.0.2.3") != HttpStatusCode.OK)
            throw new Exception("independent IP budget failed");
    Check(await Search("192.0.2.4") == HttpStatusCode.TooManyRequests, "24 shared searches across IPs");
    Check((await edge.GetAsync("health")).IsSuccessStatusCode, "health remains available");
    await proxy.StopAsync();
}

var coldBuilder = WebApplication.CreateBuilder();
coldBuilder.WebHost.UseUrls("http://127.0.0.1:0");
await using (var cold = coldBuilder.Build())
{
    int probes = 0, searches = 0;
    cold.MapGet("/health", async () =>
    {
        if (++probes == 1) return Results.Content("<html>Starting up</html>", "text/html");
        if (args.Contains("--slow")) await Task.Delay(TimeSpan.FromSeconds(60));
        return Results.Ok(new { status = "up" });
    });
    cold.MapGet("/api/clips", () => { searches++; return Results.Json(Array.Empty<object>()); });
    await cold.StartAsync();
    await new ClipApi(new Uri(cold.Urls.Single())).Fetch("example", null, null);
    Check(probes == 2 && searches == 1, "cold start recovered and search sent exactly once");
    await cold.StopAsync();
}
DateTime? first = null, last = null;
int calls = 0;
var browser = new ClipBrowser.ViewModels.BrowserViewModel((login, from, to) =>
{
    first = from;
    last = to;
    calls++;
    return Task.FromResult(new List<ClipBrowser.Models.Clip>());
}, _ => { }) { Login = "sample" };
await browser.LoadAsync();
Check(first == null && last == null && calls == 1, "no dates retains Twitch defaults");
foreach (var day in new[] { new DateTime(2026, 3, 29), new DateTime(2026, 10, 25), new DateTime(2024, 2, 29) })
{
    browser.Start = browser.End = day;
    await browser.LoadAsync();
    Check(first == day && last == day.AddDays(1) && first.Value.Kind == DateTimeKind.Local &&
        last.Value.ToUniversalTime() == day.AddDays(1).ToUniversalTime(), "inclusive local day " + day.ToShortDateString());
}
browser.CustomTimes = true;
browser.StartTime = new TimeSpan(9, 15, 0);
browser.EndTime = new TimeSpan(16, 45, 0);
await browser.LoadAsync();
Check(first?.TimeOfDay == browser.StartTime && last?.TimeOfDay == browser.EndTime, "custom time range");
browser.EndTime = TimeSpan.Zero;
await browser.LoadAsync();
Check(calls == 5 && browser.Status.Contains("precede"), "explicit midnight and reversed range");
browser.CustomTimes = false;
await browser.LoadAsync();
Check(first?.Hour == 0 && last == first?.AddDays(1), "hidden clocks ignored");
browser.ClearDates.Execute(null);
Check(browser.Start == null && browser.End == null && browser.StartTime == TimeSpan.Zero &&
    browser.EndTime == null && !browser.CustomTimes, "clear dates");
browser.Start = new DateTime(2020, 1, 1);
await browser.LoadAsync();
Check(first == browser.Start && last == null, "start only");
sealed class MockTwitch : HttpMessageHandler
{
    public int Tokens, Calls;
    public bool Dated;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken token)
    {
        Calls++;
        var uri = req.RequestUri!;
        if (uri.Host == "id.twitch.tv")
        {
            if (!(await req.Content!.ReadAsStringAsync(token)).Contains("client_secret=fake-secret"))
                throw new Exception("Missing secret");
            Tokens++;
            return Json("{\"access_token\":\"fake-token\",\"expires_in\":3600}");
        }
        if (Tokens == 1) return new(HttpStatusCode.Unauthorized);
        if (req.Headers.Authorization?.Parameter != "fake-token") throw new Exception("Missing bearer");
        if (uri.Query.Contains("missing")) return Json("""{"data":[]}""");
        if (uri.Query.Contains("broken")) return new(HttpStatusCode.InternalServerError) { Content = new StringContent("fake-secret") };
        Dated |= uri.Query.Contains("started_at=") && uri.Query.Contains("ended_at=");
        return uri.AbsolutePath switch
        {
            "/helix/users" => Json("""{"data":[{"id":"10"}]}"""),
            "/helix/clips" => Json("""{"data":[{"id":"1","title":"Concert","duration":20,"view_count":4,"game_id":"2","creator_name":"Alex","created_at":"2026-01-01T12:00:00Z","url":"https://clips.twitch.tv/Example","thumbnail_url":""}],"pagination":{}}"""),
            "/helix/games" => Json("""{"data":[{"id":"2","name":"Music"}]}"""),
            _ => throw new Exception("Unexpected URL")
        };
    }

    static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };
}



