using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ClipBrowser.Models;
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
            bool demo = desktop.Args?.Contains("--demo") == true;
            Func<string, DateTime?, DateTime?, Task<List<Clip>>> fetch = new ClipApi().Fetch;
#if !HOSTED_ONLY
            if (ClipApi.Embedded)
            {
                var local = new LocalBackend(CredentialStore.ForCurrentUser());
                fetch = local.Fetch;
                var settings = new SettingsViewModel(local);
                window.SettingsButton.IsVisible = true;
                window.SettingsButton.Click += async (_, _) => await new SettingsWindow(settings).ShowDialog(window);
                if (!demo && local.SavedId == null)
                    window.Opened += async (_, _) => await new SettingsWindow(settings).ShowDialog(window);
                desktop.Exit += (_, _) => local.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
#endif
            window.DataContext = new BrowserViewModel(fetch, window.Overlay.Play, demo);
            desktop.MainWindow = window;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
