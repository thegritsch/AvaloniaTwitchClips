using System.Security.Cryptography;
using System.Text.Json;

namespace ClipBrowser.Services;

internal sealed class CredentialStore(string path)
{
    internal sealed class Credentials(string clientId, string secret)
    {
        public string ClientId { get; } = clientId;
        public string Secret { get; } = secret;
    }

    public static CredentialStore ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ClipBrowser", "credentials.dat"));

    public Credentials? Read()
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(path)) return null;
        byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
        try
        {
            var data = JsonSerializer.Deserialize<Credentials>(plain);
            if (string.IsNullOrWhiteSpace(data?.ClientId) || string.IsNullOrWhiteSpace(data.Secret))
                throw new InvalidDataException();
            return data;
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    public void Save(Credentials data)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var plain = JsonSerializer.SerializeToUtf8Bytes(data);
        byte[] encrypted;
        try { encrypted = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser); }
        finally { CryptographicOperations.ZeroMemory(plain); }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllBytes(temp, encrypted);
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    public void Clear() => File.Delete(path);
}
