using ClipBrowser.Models;

namespace ClipBrowser.ViewModels;

public sealed class ClipViewModel(Clip clip, Action open,
    Action<string> filterCategory, Action<string> filterCreator)
{
    public string Title => clip.Title;
    public string Duration => $"{clip.Seconds:0.#}s";
    public int Views => clip.Views;
    public string Category => clip.Category;
    public string Creator => clip.Creator;
    public string Date => clip.Date.ToString("dd MMM yyyy  ·  HH:mm", System.Globalization.CultureInfo.InvariantCulture);
    public string Thumbnail => clip.Thumbnail;
    public bool IsDemo => clip.Url.StartsWith("demo:");
    public Command Watch { get; } = new(open);
    public Command SelectCategory { get; } = new(() => filterCategory(clip.Category));
    public Command SelectCreator { get; } = new(() => filterCreator(clip.Creator));
}

public record PageButton(string Caption, int Target, bool Enabled, bool Current, Command Navigate);

