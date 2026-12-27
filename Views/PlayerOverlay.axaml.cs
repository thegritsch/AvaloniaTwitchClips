using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using ClipBrowser.Controls;
using ClipBrowser.ViewModels;
using System.Diagnostics;

namespace ClipBrowser.Views;

public partial class PlayerOverlay : UserControl
{
    ClipPlayer? player;
    IInputElement? previousFocus;

    public PlayerOverlay()
    {
        InitializeComponent();
        PanelCard.DataContext = null;
        AddHandler(KeyDownEvent, OnOverlayKey, RoutingStrategies.Tunnel);
    }

    public void Play(PlaybackViewModel selection)
    {
        if (player == null)
        {
            previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            player = new ClipPlayer();
            player.PlaybackFailed += error => Message.Text = error;
            player.ShortcutPressed += HandleShortcut;
            VideoHost.Children.Add(player);
        }

        ShowClip(selection);
        IsHitTestVisible = true;
        Shade.Opacity = 0.74;
        PanelCard.IsVisible = true;
        CloseButton.Focus();
    }

    void ShowClip(PlaybackViewModel selection)
    {
        if (player == null) return;
        PanelCard.DataContext = selection;
        Message.Text = selection.Current.Title;
        External.IsVisible = !selection.Current.Url.StartsWith("demo:");
        player.Source = selection.Current.Url;
    }

    void Move(int offset)
    {
        if (PanelCard.DataContext is PlaybackViewModel current && current.Move(offset) is { } next)
        {
            ShowClip(next);
            // Keep keyboard navigation active when the clicked button becomes disabled.
            if (!next.CanPrevious || !next.CanNext) CloseButton.Focus();
        }
    }

    void Previous(object? sender, RoutedEventArgs e) => Move(-1);
    void Next(object? sender, RoutedEventArgs e) => Move(1);

    void Dismiss()
    {
        if (player == null) return;
        player.ShortcutPressed -= HandleShortcut;
        PanelCard.DataContext = null;
        // Detach the native browser so playback stops even while the shade fades out.
        VideoHost.Children.Clear();
        player = null;
        PanelCard.IsVisible = false;
        Shade.Opacity = 0;
        IsHitTestVisible = false;
        previousFocus?.Focus();
        previousFocus = null;
    }

    void OnOverlayKey(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Escape or Key.Left or Key.Right)) return;
        e.Handled = true;
        HandleShortcut(e.Key);
    }

    void HandleShortcut(Key key)
    {
        switch (key)
        {
            case Key.Left: Move(-1); break;
            case Key.Right: Move(1); break;
            case Key.Escape: Dismiss(); break;
        }
    }

    void DismissButton(object? sender, RoutedEventArgs e) => Dismiss();

    void DismissBackdrop(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Shade).Properties.IsLeftButtonPressed) return;
        e.Handled = true;
        Dismiss();
    }

    void OpenExternal(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (player?.Source is string url && url.StartsWith("https://"))
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception error) { Message.Text = error.Message; }
    }
}

