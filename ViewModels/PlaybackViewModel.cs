using ClipBrowser.Models;

namespace ClipBrowser.ViewModels;

/// <summary>A position in the full filtered result set, independent of the visible page.</summary>
public sealed class PlaybackViewModel(IReadOnlyList<Clip> results, int index)
{
    public Clip Current => results[index];
    public string Position => $"{index + 1} / {results.Count}";
    public bool CanPrevious => index > 0;
    public bool CanNext => index + 1 < results.Count;

    public PlaybackViewModel? Move(int offset)
    {
        int target = index + offset;
        return target >= 0 && target < results.Count ? new(results, target) : null;
    }
}
