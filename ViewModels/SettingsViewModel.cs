using ClipBrowser.Services;

namespace ClipBrowser.ViewModels;

internal sealed class SettingsViewModel(LocalBackend account)
{
    public string ClientId => account.SavedId ?? "";
    public bool CanRemove => account.SavedId != null || account.ReadFailed;
    public string Hint => account.ReadFailed ? "Saved credentials could not be decrypted. Replace or remove them."
        : CanRemove ? "Credentials saved. Enter a new secret only to replace them."
        : "Use the credentials of your confidential app in the Twitch developer console.";

    public void Save(string? id, string? secret)
    {
        id = id?.Trim();
        secret = secret?.Trim();
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(secret))
            throw new ArgumentException("Enter both the client ID and the secret to save.");
        if (id.Any(char.IsWhiteSpace) || secret.Any(char.IsWhiteSpace))
            throw new ArgumentException("Credentials cannot contain spaces or line breaks.");
        account.Save(id, secret);
    }

    public void Remove() => account.Clear();
}
