using Avalonia.Data.Converters;

namespace ClipBrowser.Views;

public static class ClockDisplay
{
    public static readonly FuncValueConverter<TimeSpan?, string> Format =
        new(time => time?.ToString(@"hh\:mm") ?? "End of day");
}
