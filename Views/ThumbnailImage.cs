using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace ClipBrowser.Views;

public sealed class ThumbnailImage : Image
{
    static readonly HttpClient Client = new();
    CancellationTokenSource? pending;

    public static readonly StyledProperty<string?> UrlProperty =
        AvaloniaProperty.Register<ThumbnailImage, string?>(nameof(Url));

    public string? Url
    {
        get => GetValue(UrlProperty);
        set => SetValue(UrlProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == UrlProperty && this.IsAttachedToVisualTree()) Reload();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Reload();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Release();
        base.OnDetachedFromVisualTree(e);
    }

    void Release()
    {
        pending?.Cancel();
        pending?.Dispose();
        pending = null;
        var old = Source as Bitmap;
        Source = null;
        old?.Dispose();
    }

    async void Reload()
    {
        Release();
        if (string.IsNullOrEmpty(Url)) return;
        pending = new();
        var token = pending.Token;
        try
        {
            var bytes = Url.Length == 6 && Url.StartsWith("demo:") && char.IsAsciiDigit(Url[5])
                ? await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Player", Url[5] + ".png"), token)
                : await Client.GetByteArrayAsync(Url, token);
            if (token.IsCancellationRequested) return;
            using var stream = new MemoryStream(bytes);
            Source = Bitmap.DecodeToWidth(stream, 480);
        }
        catch (OperationCanceledException) { }
        catch (Exception error) { System.Diagnostics.Debug.WriteLine(error.Message); }
    }
}

