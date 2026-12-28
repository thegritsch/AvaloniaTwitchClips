using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using ClipBrowser.Models;

namespace ClipBrowser.ViewModels;

public sealed class BrowserViewModel : INotifyPropertyChanged
{
    const int PageSize = 20;
    readonly Func<string, DateTime?, DateTime?, Task<List<Clip>>> fetch;
    readonly Action<PlaybackViewModel> launch;
    List<Clip> clips = [];
    string channel = "";
    string sort = nameof(Clip.Views);
    bool descending = true;
    bool resetting;

    public event PropertyChangedEventHandler? PropertyChanged;
    void Changed([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public string? Login { get; set; }
    public DateTime? Start { get; set => Set(ref field, value); }
    public DateTime? End { get; set => Set(ref field, value); }
    public bool CustomTimes { get; set => Set(ref field, value); }
    public TimeSpan? StartTime { get; set => Set(ref field, value); } = TimeSpan.Zero;
    public TimeSpan? EndTime { get; set => Set(ref field, value); }
    public Command ClearDates { get; }
    public string Status { get; private set => Set(ref field, value); } = "";
    public bool Busy { get; private set => Set(ref field, value); }
    public string[] Categories { get; private set; } = [];
    public string[] Creators { get; private set; } = [];
    public List<ClipViewModel> Rows { get; private set; } = [];
    public List<PageButton> Pages { get; private set; } = [];

    public string? Search { get; set => Set(ref field, value, true); }
    public string? Category { get; set => Set(ref field, value, true); }
    public string? Creator { get; set => Set(ref field, value, true); }
    public string? MinSeconds { get; set => Set(ref field, value, true); }
    public string? MaxSeconds { get; set => Set(ref field, value, true); }
    public string? MinViews { get; set => Set(ref field, value, true); }
    public string? MaxViews { get; set => Set(ref field, value, true); }

    void Set<T>(ref T target, T value, bool filter = false, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(target, value)) return;
        target = value;
        Changed(name);
        if (filter && !resetting) Refresh();
    }

    public Command Fetch { get; }
    public Command Clear { get; }
    public Command Sort { get; }
    public string[] SortOptions { get; } = ["Views", "Date", "Duration", "Title", "Category", "Clipper"];
    public string SortLabel
    {
        get => sort switch { "Seconds" => "Duration", "Creator" => "Clipper", _ => sort };
        set
        {
            if (value == SortLabel || !SortOptions.Contains(value)) return;
            Sort.Execute(value switch { "Duration" => "Seconds", "Clipper" => "Creator", _ => value });
        }
    }
    public string SortField => sort;
    public string Direction => descending ? "↓" : "↑";

    public BrowserViewModel(Func<string, DateTime?, DateTime?, Task<List<Clip>>> fetch,
        Action<PlaybackViewModel> launch, bool demo = false)
    {
        this.fetch = fetch;
        this.launch = launch;
        Fetch = new(async () => await LoadAsync());
        Clear = new(ResetFilters);
        ClearDates = new(() =>
        {
            Start = End = null;
            StartTime = TimeSpan.Zero;
            EndTime = null;
            CustomTimes = false;
        });
        Sort = new(parameter =>
        {
            if (parameter is not string key) return;
            descending = sort == key ? !descending : key is "Seconds" or "Views" or "Date";
            sort = key;
            Changed(nameof(SortLabel));
            Changed(nameof(SortField));
            Changed(nameof(Direction));
            Refresh();
        });

        if (demo)
        {
            channel = "Demo";
            clips = Enumerable.Range(1, 47).Select(i => new Clip($"Sample clip {i}", 10 + i * .5,
                500 - i * 8, i % 2 == 0 ? "Just Chatting" : "Music", "Clipper" + i % 5,
                DateTime.Now.AddHours(-i), $"demo:{i % 6}", $"demo:{i % 6}")).ToList();
        }
        ResetFilters();
    }

    static DateTime LocalBoundary(DateTime date, TimeSpan? time, bool end)
    {
        // Advance the calendar date before converting to UTC, even on 23/25-hour days.
        var wall = DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified);
        wall = end && time == null ? wall.AddDays(1) : wall.Add(time ?? TimeSpan.Zero);
        if (TimeZoneInfo.Local.IsInvalidTime(wall))
            throw new FormatException("That time is skipped by the local clock change. Choose another time.");
        return DateTime.SpecifyKind(wall, DateTimeKind.Local);
    }

    public async Task LoadAsync()
    {
        if (Busy) return;
        Busy = true;
        try
        {
            var user = Login?.Trim().TrimStart('@');
            if (string.IsNullOrEmpty(user)) throw new FormatException("Enter a Twitch username.");
            if (Start == null && (End != null || (CustomTimes && StartTime > TimeSpan.Zero)))
                throw new FormatException("Choose a start date.");
            if (CustomTimes && EndTime.HasValue && End == null)
                throw new FormatException("Choose an end date for the selected end time.");
            DateTime? from = Start.HasValue ? LocalBoundary(Start.Value, CustomTimes ? StartTime : null, false) : null;
            DateTime? to = End.HasValue ? LocalBoundary(End.Value, CustomTimes ? EndTime : null, true) : null;
            if (from >= (to ?? DateTime.Now)) throw new FormatException("Start must precede the end time.");
            Status = "Fetching clips…";
            var loading = fetch(user, from, to);
            if (await Task.WhenAny(loading, Task.Delay(5000)) != loading)
                Status = "Still connecting… A sleeping server can take a minute to start.";
            clips = await loading;
            channel = user;
            ResetFilters();
        }
        catch (Exception e) { Status = e.Message; }
        finally { Busy = false; }
    }

    void ResetFilters()
    {
        resetting = true;
        Search = MinSeconds = MaxSeconds = MinViews = MaxViews = "";
        Categories = clips.Select(c => c.Category).Distinct().Order().Prepend("Any Category").ToArray();
        Creators = clips.Select(c => c.Creator).Distinct().Order().Prepend("Any Clipper").ToArray();
        Changed(nameof(Categories));
        Changed(nameof(Creators));
        Category = Categories[0];
        Creator = Creators[0];
        resetting = false;
        Refresh();
    }

    void Open(PlaybackViewModel selection)
    {
        try { launch(selection); }
        catch (Exception e) { Status = e.Message; }
    }

    static double Bound(string? text, double fallback) =>
        string.IsNullOrWhiteSpace(text) ? fallback :
        double.TryParse(text.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var value) ? value : double.NaN;

    object SortKey(Clip c) => sort switch
    {
        "Title" => c.Title, "Seconds" => c.Seconds, "Views" => c.Views,
        "Category" => c.Category, "Creator" => c.Creator, _ => c.Date
    };

    void Refresh(int requested = 0)
    {
        var min = Bound(MinSeconds, 0);
        var max = Bound(MaxSeconds, double.PositiveInfinity);
        var low = Bound(MinViews, 0);
        var high = Bound(MaxViews, double.PositiveInfinity);
        var filtered = clips.Where(c => c.Title.Contains(Search ?? "", StringComparison.OrdinalIgnoreCase)
            && (Category == null || Category == Categories[0] || c.Category == Category)
            && (Creator == null || Creator == Creators[0] || c.Creator == Creator)
            && c.Seconds >= min && c.Seconds <= max && c.Views >= low && c.Views <= high);
        var sorted = (descending ? filtered.OrderByDescending(SortKey) : filtered.OrderBy(SortKey)).ToList();
        Status = !(min <= max && low <= high) ? "Check numeric ranges and minimums."
            : channel == "" ? "Enter a streamer to get started."
            : $"{channel}   ·   {sorted.Count} of {clips.Count} clips";

        int last = Math.Max(0, (sorted.Count - 1) / PageSize);
        int page = Math.Clamp(requested, 0, last);
        Pages = BuildPages(page, last);
        Rows = sorted.Skip(page * PageSize).Take(PageSize)
            .Select((c, i) => new ClipViewModel(c,
                () => Open(new PlaybackViewModel(sorted, page * PageSize + i)),
                value => Category = value, value => Creator = value)).ToList();
        Changed(nameof(Pages));
        Changed(nameof(Rows));
    }

    List<PageButton> BuildPages(int page, int last)
    {
        var buttons = new List<PageButton>();
        void Add(string caption, int target, bool current = false) =>
            buttons.Add(new(caption, target, target >= 0 && target <= last && (current || target != page),
                current, new Command(() => Refresh(target))));
        Add("«", 0);
        Add("‹", page - 1);
        int first = Math.Clamp(page - 2, 0, Math.Max(0, last - 4));
        for (int i = first; i <= Math.Min(first + 4, last); i++)
            Add((i + 1).ToString(), i, i == page);
        Add("›", page + 1);
        Add("»", last);
        return buttons;
    }
}



