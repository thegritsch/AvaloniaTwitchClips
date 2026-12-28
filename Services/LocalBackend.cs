using System.Security.Cryptography;
using ClipBrowser.Models;
using Microsoft.AspNetCore.Builder;

namespace ClipBrowser.Services;

internal sealed class LocalBackend : IAsyncDisposable
{
    readonly CredentialStore store;
    readonly SemaphoreSlim lifecycle = new(1, 1);
    WebApplication? server;
    ClipApi? client;
    Task? pending;
    public string? SavedId { get; private set; }
    public bool ReadFailed { get; private set; }

    public LocalBackend(CredentialStore store)
    {
        this.store = store;
        try { Apply(store.Read()); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            CryptographicException or System.Text.Json.JsonException or InvalidDataException)
        {
            ReadFailed = true;
        }
    }

    public void Save(string id, string secret)
    {
        var data = new CredentialStore.Credentials(id, secret);
        store.Save(data);
        Apply(data);
    }

    public void Clear()
    {
        store.Clear();
        Apply(null);
    }

    void Apply(CredentialStore.Credentials? data)
    {
        SavedId = data?.ClientId;
        ReadFailed = false;
        pending = RestartAsync(data);
    }

    async Task RestartAsync(CredentialStore.Credentials? data)
    {
        await lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            client = null;
            if (server != null)
            {
                await server.DisposeAsync().ConfigureAwait(false);
                server = null;
            }
            if (data == null) return;
            var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var session = TwitchSession.ForApp(data.ClientId, data.Secret);
            server = ClipServer.Create([], session, key);
            await server.StartAsync().ConfigureAwait(false);
            client = new ClipApi(new Uri(server.Urls.Single()), key);
        }
        finally { lifecycle.Release(); }
    }

    public async Task<List<Clip>> Fetch(string login, DateTime? start, DateTime? end)
    {
        if (SavedId == null)
            throw new InvalidOperationException("Open Settings (⚙) to enter your Twitch client ID and secret.");
        try { await pending!; }
        catch (Exception) { throw new InvalidOperationException("Local server failed to start. Restart ClipBrowser or save credentials again."); }
        return await client!.Fetch(login, start, end);
    }

    public async ValueTask DisposeAsync() => await RestartAsync(null).ConfigureAwait(false);
}
