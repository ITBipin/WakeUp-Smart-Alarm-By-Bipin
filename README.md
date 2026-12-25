# WakeUp – Smart Alarm By Bipin

A modern Windows 11 desktop alarm scheduler built with **.NET 8**, **WPF**, **MVVM**, **SQLite / Entity Framework Core**, **Microsoft WebView2**, **Windows Toast Notifications**, **Dependency Injection**, and **Serilog**.

## Architecture

Clean Architecture with separated layers:

- `src/WakeUp.Core` — Domain entities (`Alarm`, `AlarmHistory`, `ApplicationSettings`), enums, domain exceptions, repository/service interfaces, `YouTubeUrlParser`, `RepeatDaysHelper`, `AlarmScheduleCalculator`.
- `src/WakeUp.Application` — Application services (`AlarmService`, `SettingsService`), DTOs/requests, and the wall-clock `AlarmSchedulerEngine` (handles recurrence, snooze queue, duplicate trigger prevention, missed alarm detection, sleep/resume recalculation).
- `src/WakeUp.Infrastructure` — EF Core `WakeUpDbContext` (SQLite with ISO-8601 converters & migrations), repositories, `YouTubeMetadataService` (official oEmbed API), and `ConnectivityService`.
- `src/WakeUp.App` — WPF MVVM UI (`MainWindow`, `AlarmEditorDialog`, `AlarmRingingWindow`), official YouTube WebView2 player host (`YouTubePlayerHost`), Dark/Light themes, Windows system tray (`TrayIconService`), startup registry (`StartupRegistryService`), Windows toast notifications (`ToastNotificationService`), sleep/resume monitor (`SystemEventsMonitor`), single-instance guard, and synthesized fallback alarm sounds (`FallbackSoundService`).
- `tests/WakeUp.Tests` — xUnit unit & SQLite integration tests using `FakeTimeProvider`.

## Prerequisites

- Windows 10 (19041+) or Windows 11
- .NET 8 SDK / Runtime (or build self-contained via `scripts/publish.ps1`)
- Microsoft Edge WebView2 Runtime (pre-installed on Windows 11)
- Optional: Inno Setup 6 (`ISCC.exe`) to compile `installer/WakeUpInstaller.iss`

## Build, Run & Test

```powershell
# Build entire solution
dotnet build WakeUp.sln

# Run unit & integration tests
dotnet test WakeUp.sln

# Run the desktop application
dotnet run --project src/WakeUp.App/WakeUp.App.csproj
```

## Database & Logs Location

All user data persists across upgrades under `%LocalAppData%\WakeUpByBipin\`:
- Database: `wakeup.db`
- Logs: `logs\wakeup-YYYYMMDD.log`
- WebView2 cache: `WebView2\`
- Generated fallback chimes: `sounds\`

## Installer & Deployment

Pre-built standalone executables (no .NET SDK or source code needed on Windows 10/11 x64):
- **Portable (single file, no install):** `releases/WakeUp-Portable-1.0.0-x64.exe` — double-click to run anywhere.
- **Setup Installer:** Available in GitHub Releases (`WakeUp-Setup-1.0.0-x64.exe`) — adds Desktop & Start Menu shortcuts, optional Windows startup, and clean uninstall.

To rebuild from source:

```powershell
# Publish self-contained win-x64 build and compile Inno Setup installer (if installed)
.\scripts\publish.ps1
```

If Inno Setup 6 is installed, the setup executable is generated at `installer/output/WakeUp-Setup-1.0.0-x64.exe` with Desktop shortcut, Start Menu shortcut, optional Windows startup registration, application icon, clean uninstall, and SQLite database preservation across upgrades.

## Important Notes

- **YouTube playback:** Uses the official YouTube IFrame Player API inside WebView2. It never bypasses YouTube policies, ads, or embedding restrictions. If autoplay is blocked by browser policy, a **Click to Enable YouTube Audio** button is shown. If offline or the video is unavailable/restricted, the built-in fallback alarm sound plays automatically.
- **Windows power states:** WakeUp monitors Windows sleep/resume (`PowerModeChanged`) and clock/timezone changes (`TimeChanged`) and detects missed alarms automatically. However, no desktop application can wake a laptop or PC from complete shutdown (power off) or every sleep state without compatible hardware, power configuration, and wake-timer support.
