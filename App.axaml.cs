using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ClipBrowser.Services;
using ClipBrowser.ViewModels;
using ClipBrowser.Views;


namespace ClipBrowser;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            window.DataContext = new BrowserViewModel(Twitch.Fetch, window.Overlay.Play,
                desktop.Args?.Contains("--demo") == true);
            desktop.MainWindow = window;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
