namespace ClipBrowser.Models;

public record Clip(string Title, double Seconds, int Views, string Category, string Creator,
    DateTime Date, string Url, string Thumbnail);
