# Twitch Clips

## Personal Windows build

Extract the entire Windows archive and open ClipBrowser.exe. This version uses the ASP.NET Core 10 runtime and WebView2. No script, administrator access or separate server launch is needed. Leave backend.json set to {"BaseUrl":"embedded"}.

The first live launch opens Settings. Save the client ID and secret for your own confidential Twitch app. The settings gear lets you replace or remove them later. The secret is checked on your first live search. Both values are protected with Windows DPAPI for your current Windows account in %LOCALAPPDATA%\ClipBrowser\credentials.dat. Older settings in this location are reused. Other software running under your account may also be able to decrypt the file.

The ASP.NET Core service runs inside ClipBrowser on a dynamically assigned loopback port. A random key is required for local requests. Closing ClipBrowser shuts it down. Offline demo mode is available with ClipBrowser.exe --demo.

## Render demo

Use the [Render deployment guide](Backend/DEPLOY.md) and render.yaml at the repository root. Run dotnet run --project Tests/ClipTests.csproj -- --slow for the simulated cold-start test with a 60-second delay.

## Distribution

Do not send users your credentials. For users who should never enter anything, deploy the standalone server and set BaseUrl to its HTTPS address before distribution. The hosted-only build omits local server code and credential settings. Build it with dotnet publish -c Release -p:HostedOnly=true and replace the published backend.json with your real URL. See [server setup](Backend/DEPLOY.md).

Enter a Twitch login and select Fetch Clips. Leave both calendars blank for Twitch defaults. A start alone runs from local midnight through now. Choose the same date twice for one full day. The end date is included by using the following local midnight as the boundary. Enable Set specific times for 24-hour controls. A blank end time still includes the whole end date. An explicit 00:00 ends at the beginning of that date. Clear dates resets both dates and clocks. Searches stop at ten pages of 100 results. Narrow the date range to find more clips. [Twitch Get Clips](https://dev.twitch.tv/docs/api/reference/clips)

Choose a field in Sort by and click the arrow to reverse the order. Category and clipper links filter the results. Click the play icon, title or thumbnail to watch in the app. Open on Twitch launches the system browser.

## Browsing clips

Use **Previous** or **←** and **Next** or **→** to switch clips while the overlay stays open. The counter shows your position across all pages in the current filtered and sorted results. Navigation stops at each end. Press **Esc** to return to the original page.

## Architecture

```mermaid
flowchart TD
    Twitch["Twitch OAuth + Helix"] --> Server["ASP.NET Core · ClipServer"]
    Server -->|Public clip metadata| Client["Desktop · ClipApi"]
    Client --> Browser["BrowserViewModel"]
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

Run dotnet run --project ClipBrowser.csproj for the integrated version. Run dotnet run --project Tests/ClipTests.csproj for an offline integration check using a real loopback server and a simulated Twitch API.

Install the .NET 10 SDK or newer with .NET 10 support. From the project folder run dotnet run -- --demo or set the variables above and run dotnet run. NuGet access is needed for the initial restore.

## Editing the interface

- Views/MainWindow.axaml defines the search form, filters, pager and sortable column headings. Its code-behind only initializes XAML.
- Views/ClipTemplate.axaml defines one result row. Edit the DataTemplate to move, remove or add fields.
- Styles/Browser.axaml defines the colors and control styles. The Card, Sidebar and Veil brushes control transparency. Replace Assets/Twilight.png and rebuild to change the offline wallpaper.
- Views/CardPanel.cs lays out the grid. Set MinCardWidth and Gap in Views/MainWindow.axaml to adjust density. Views/ClipTemplate.axaml defines thumbnail badges and card metadata.
- Views/ThumbnailImage.cs owns bitmap downloads, cancellation and disposal.
- ViewModels/BrowserViewModel.cs manages searches, filtering, sorting and pagination. ViewModels/ClipViewModel.cs exposes the display values and commands for a single clip. Both can run independently of Avalonia.
- Models/Clip.cs is the data record. Services/ClipApi.cs queries the backend. Backend/Twitch.cs retrieves clips from Twitch. App.axaml.cs supplies the fetch and playback functions to the view model. Pass test functions instead to exercise the view model offline.

Bindings are compiled. Build after changing a property name to catch invalid XAML bindings.


## Reusing the player

Windows playback requires Microsoft Edge WebView2 Runtime. Keep the Player folder beside the executable. The app maps that folder to a WebView2 virtual HTTPS host and uses the official Twitch iframe embed. No local server is required. Demo scenes run offline and loop without audio.

Declare xmlns:controls="using:ClipBrowser.Controls" in your XAML and add

    <controls:ClipPlayer Source="{Binding ClipUrl}" MinWidth="480" MinHeight="300"/>

Source accepts an HTTPS Twitch clip URL, demo:0 through demo:5, or null to stop. Changing Source reuses the same WebView2 controller. Handle PlaybackFailed for initialization and navigation errors. Twitch displays its own errors inside the iframe. Controls/ClipPlayer.cs owns the native browser lifecycle. Views/PlayerOverlay.axaml hosts playback above the results in the main window. Close it with Escape, the Close button, or a click on the dimmed backdrop. The backdrop transition is defined in XAML and its target opacity is set in PlayerOverlay.Play. Player/index.html contains the iframe and offline scene renderer.

The app uses the WebView2 Core assembly only. The project excludes the package build targets to avoid importing WPF and WinForms into Avalonia.









