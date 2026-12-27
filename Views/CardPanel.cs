using Avalonia;
using Avalonia.Controls;

namespace ClipBrowser.Views;

// Equal-width cards keep their widescreen previews even on the last, partial row.
public sealed class CardPanel : Panel
{
    public double MinCardWidth { get; set; } = 264;
    public double Gap { get; set; } = 18;
    public double MetadataHeight { get; set; } = 108;

    (int Columns, double Width, double Height) LayoutFor(double width)
    {
        int count = Math.Max(1, (int)((width + Gap) / (MinCardWidth + Gap)));
        double card = Math.Max(0, (width + Gap) / count - Gap);
        return (count, card, card * 9 / 16 + MetadataHeight);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsFinite(availableSize.Width) ? availableSize.Width : MinCardWidth;
        var (columns, w, h) = LayoutFor(width);
        foreach (var child in Children) child.Measure(new Size(w, h));
        int rows = (Children.Count + columns - 1) / columns;
        return new Size(width, Math.Max(0, rows * (h + Gap) - Gap));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (columns, w, h) = LayoutFor(finalSize.Width);
        for (int i = 0; i < Children.Count; i++)
            Children[i].Arrange(new Rect(i % columns * (w + Gap), i / columns * (h + Gap), w, h));
        return finalSize;
    }
}
