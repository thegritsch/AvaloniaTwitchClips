using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Microsoft.Web.WebView2.Core;
using System.Text.RegularExpressions;

namespace ClipBrowser.Controls;

/// <summary>Hosts a Twitch clip URL or a demo:0 through demo:5 scene.</summary>
public sealed class ClipPlayer : NativeControlHost
{
    const string Host = "clipbrowser.example";
    public static readonly StyledProperty<string?> SourceProperty =
        AvaloniaProperty.Register<ClipPlayer, string?>(nameof(Source));

    public string? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public event Action<string>? PlaybackFailed;
    CoreWebView2Controller? controller;
    int generation;
    public event Action<Avalonia.Input.Key>? ShortcutPressed;

    protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
    {
        var handle = base.CreateNativeControlCore(parent);
        InitializeAsync(handle.Handle, ++generation);
        return handle;
    }

    async void InitializeAsync(IntPtr handle, int version)
    {
        try
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("In-app playback requires Windows and Edge WebView2.");
            var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ClipBrowser", "WebView2");
            // This dedicated player starts only after the user opens a clip.
            var options = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: profile, options: options);
            if (version != generation) return;
            var created = await environment.CreateCoreWebView2ControllerAsync(handle);
            if (version != generation) { created.Close(); return; }
            controller = created;
            controller.AcceleratorKeyPressed += (_, args) =>
            {
                if (args.KeyEventKind != CoreWebView2KeyEventKind.KeyDown || ShortcutPressed == null) return;
                var key = args.VirtualKey switch
                {
                    27 => Avalonia.Input.Key.Escape,
                    37 => Avalonia.Input.Key.Left,
                    39 => Avalonia.Input.Key.Right,
                    _ => Avalonia.Input.Key.None
                };
                if (key == Avalonia.Input.Key.None) return;
                args.Handled = true;
                Avalonia.Threading.Dispatcher.UIThread.Post(() => ShortcutPressed?.Invoke(key));
            };
            var web = controller.CoreWebView2;
            web.IsMuted = false;
            web.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "Player"),
                CoreWebView2HostResourceAccessKind.Deny);
            web.Settings.AreHostObjectsAllowed = false;
            web.Settings.IsWebMessageEnabled = false;
            web.NewWindowRequested += (_, args) => args.Handled = true;
            web.NavigationStarting += (_, args) =>
                args.Cancel = !args.Uri.StartsWith($"https://{Host}/", StringComparison.OrdinalIgnoreCase);
            web.NavigationCompleted += (_, args) =>
            {
                if (!args.IsSuccess && version == generation &&
                    args.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                    PlaybackFailed?.Invoke($"Player failed to load ({args.WebErrorStatus}).");
            };
            controller.IsVisible = true;
            Resize();
            Navigate();
        }
        catch (Exception ex)
        {
            if (version == generation) PlaybackFailed?.Invoke(ex.Message);
        }
    }

    internal static string PlayerUrl(string? source)
    {
        var page = $"https://{Host}/index.html";
        if (string.IsNullOrEmpty(source)) return page;
        if (Regex.IsMatch(source, "^demo:[0-5]$")) return page + "?demo=" + source[5];
        var match = Regex.Match(source,
            @"^https://(?:clips\.twitch\.tv/|(?:www\.)?twitch\.tv/[^/]+/clip/)([\w-]+)/?(?:[?#].*)?$",
            RegexOptions.IgnoreCase);
        if (!match.Success) throw new ArgumentException("Expected a Twitch clip URL.");
        return page + "?clip=" + Uri.EscapeDataString(match.Groups[1].Value);
    }

    void Navigate()
    {
        if (controller == null) return;
        try { controller.CoreWebView2.Navigate(PlayerUrl(Source)); }
        catch (Exception ex) { PlaybackFailed?.Invoke(ex.Message); }
    }

    void Resize()
    {
        if (controller == null) return;
        var size = PixelSize.FromSize(Bounds.Size, TopLevel.GetTopLevel(this)?.RenderScaling ?? 1);
        controller.Bounds = new System.Drawing.Rectangle(0, 0, size.Width, size.Height);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty) Resize();
        if (change.Property == SourceProperty) Navigate();
    }

    protected override void DestroyNativeControlCore(IPlatformHandle control)
    {
        generation++;
        controller?.Close();
        controller = null;
        base.DestroyNativeControlCore(control);
    }
}

