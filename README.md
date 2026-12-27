# Twitch Clips Searcher

The Windows build requires the .NET 10 runtime. Extract the entire archive and run ClipBrowser.exe. Open PowerShell in the extracted folder and run the following to try 47 sample rows with six local landscape thumbnails and silent animated previews.

    .\ClipBrowser.exe --demo

For live searches, use a Twitch app client ID and a matching app or user access token. See [Twitch authentication](https://dev.twitch.tv/docs/authentication/getting-tokens-oauth/). Keep tokens private. The app reads them at startup and does not refresh them. In PowerShell 7 run

    $env:TWITCH_CLIENT_ID = Read-Host "Client ID"
    $env:TWITCH_ACCESS_TOKEN = Read-Host "Token without Bearer prefix" -MaskInput
    .\ClipBrowser.exe

Enter a Twitch login and select Fetch Clips. Leave dates blank for Twitch defaults, or type local times like 26.12.2026 15:11. A start without an end runs through now. Searches stop at ten pages of 100 results. Narrow the date range to find more clips. [Twitch Get Clips](https://dev.twitch.tv/docs/api/reference/clips)

Choose a field in Sort by and click the arrow to reverse the order. Category and clipper links filter the results. Click the play icon, title or thumbnail to watch in the app. Open on Twitch launches the system browser.

## Browsing clips

Use **Previous** or **←** and **Next** or **→** to switch clips while the overlay stays open. The counter shows your position across all pages in the current filtered and sorted results. Navigation stops at each end. Press **Esc** to return to the original page.

## Architecture

```mermaid
flowchart TD
    API["Twitch service"] -->|Clip records| Browser["BrowserViewModel<br/>Filter, sort and page"]
    Demo["Demo data"] --> Browser
    Browser -->|Visible page| Row["ClipViewModel"]
    Row -->|Bindings| List["MainWindow + ClipTemplate"]
    List -->|Watch command| Playback["PlaybackViewModel<br/>Current clip and position"]
    Browser -->|Full ordered results| Playback
    Playback -->|Selection| Overlay["PlayerOverlay"]
    Overlay -->|Previous and Next| Playback
    Overlay -->|Source| Player["ClipPlayer · WebView2"]
    Player --> HTML["Player/index.html<br/>Twitch embed or offline scene"]
```

The overlay reuses one player while switching clips. Both Avalonia and WebView2 forward arrow keys to the same navigation logic. The original results page stays in place behind the overlay.

## Source

Install the .NET 10 SDK or newer with .NET 10 support. From the project folder run dotnet run -- --demo or set the variables above and run dotnet run. NuGet access is needed for the initial restore.

## Editing the interface

- Views/MainWindow.axaml defines the search form, filters, pager and sortable column headings. Its code-behind only initializes XAML.
- Views/ClipTemplate.axaml defines one result row. Edit the DataTemplate to move, remove or add fields.
- Styles/Browser.axaml defines the colors and control styles. The Card, Sidebar and Veil brushes control transparency. Replace Assets/Twilight.png and rebuild to change the offline wallpaper.
- Views/CardPanel.cs lays out the grid. Set MinCardWidth and Gap in Views/MainWindow.axaml to adjust density. Views/ClipTemplate.axaml defines thumbnail badges and card metadata.
- Views/ThumbnailImage.cs owns bitmap downloads, cancellation and disposal.
- ViewModels/BrowserViewModel.cs manages searches, filtering, sorting and pagination. ViewModels/ClipViewModel.cs exposes the display values and commands for a single clip. Both can run independently of Avalonia.
- Models/Clip.cs is the data record. Services/Twitch.cs retrieves clips. App.axaml.cs supplies the fetch and playback functions to the view model. Pass test functions instead to exercise the view model offline.

Bindings are compiled. Build after changing a property name to catch invalid XAML bindings.


## Reusing the player

Windows playback requires Microsoft Edge WebView2 Runtime. Keep the Player folder beside the executable. The app maps that folder to a WebView2 virtual HTTPS host and uses the official Twitch iframe embed. No local server is required. Demo scenes run offline and loop without audio.

Declare xmlns:controls="using:ClipBrowser.Controls" in your XAML and add

    <controls:ClipPlayer Source="{Binding ClipUrl}" MinWidth="480" MinHeight="300"/>

Source accepts an HTTPS Twitch clip URL, demo:0 through demo:5, or null to stop. Changing Source reuses the same WebView2 controller. Handle PlaybackFailed for initialization and navigation errors. Twitch displays its own errors inside the iframe. Controls/ClipPlayer.cs owns the native browser lifecycle. Views/PlayerOverlay.axaml hosts playback above the results in the main window. Close it with Escape, the Close button, or a click on the dimmed backdrop. The backdrop transition is defined in XAML and its target opacity is set in PlayerOverlay.Play. Player/index.html contains the iframe and offline scene renderer.

The app uses the WebView2 Core assembly only. The project excludes the package build targets to avoid importing WPF and WinForms into Avalonia.



