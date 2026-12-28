using Avalonia.Controls;
using Avalonia.Interactivity;
using ClipBrowser.ViewModels;

namespace ClipBrowser.Views;

public partial class SettingsWindow : Window
{
    SettingsViewModel? model;
    bool confirming;

    public SettingsWindow()
    {
        InitializeComponent();
        Closed += (_, _) => Secret.Text = "";
    }

    internal SettingsWindow(SettingsViewModel settings) : this()
    {
        model = settings;
        ClientId.Text = settings.ClientId;
        Hint.Text = settings.Hint;
        Remove.IsVisible = settings.CanRemove;
        if (settings.CanRemove) Secret.Watermark = "New secret to replace saved credentials";
    }

    void Cancel(object? sender, RoutedEventArgs e) => Close();

    void Save(object? sender, RoutedEventArgs e)
    {
        confirming = false;
        Remove.Content = "Remove";
        Commit(() => model!.Save(ClientId.Text, Secret.Text));
    }

    void RemoveSaved(object? sender, RoutedEventArgs e)
    {
        if (confirming) { Commit(() => model!.Remove()); return; }
        confirming = true;
        Remove.Content = "Confirm removal";
        Error.Text = "Remove the saved credentials from this Windows account?";
    }

    void Commit(Action update)
    {
        try { update(); }
        catch (ArgumentException ex) { Error.Text = ex.Message; return; }
        catch (PlatformNotSupportedException) { Error.Text = "Secure storage requires Windows."; return; }
        catch (Exception) { Error.Text = "Could not update protected storage. Check your Windows profile and folder permissions."; return; }
        Close();
    }
}
