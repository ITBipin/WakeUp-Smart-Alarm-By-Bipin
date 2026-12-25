using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using WakeUp.App.Services;
using WakeUp.App.ViewModels;
using WakeUp.App.Views;
using WakeUp.Application;
using WakeUp.Application.Interfaces;
using WakeUp.Core.Interfaces;
using WakeUp.Infrastructure;
using WakeUp.Infrastructure.Persistence;

namespace WakeUp.App;

public partial class App : System.Windows.Application
{
    private IHost? _host;
    private SingleInstanceGuard? _singleInstance;
    private MainWindow? _mainWindow;
    private TrayIconService? _trayIcon;
    private bool _trayHintShown;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new SingleInstanceGuard();
        if (!_singleInstance.IsPrimaryInstance)
        {
            _singleInstance.SignalExistingInstance();
            Shutdown(0);
            return;
        }

        ConfigureLogging();
        RegisterGlobalExceptionHandlers();

        try
        {
            Log.Information("Starting WakeUp – Smart Alarm By Bipin");

            _host = Host.CreateDefaultBuilder()
                .UseSerilog()
                .ConfigureServices((_, services) =>
                {
                    services.AddWakeUpApplication();
                    services.AddWakeUpInfrastructure();

                    services.AddSingleton<ThemeService>();
                    services.AddSingleton<IStartupService, StartupRegistryService>();
                    services.AddSingleton<IFallbackSoundService, FallbackSoundService>();
                    services.AddSingleton<INotificationService, ToastNotificationService>();
                    services.AddSingleton<TrayIconService>();
                    services.AddSingleton<SystemEventsMonitor>();
                    services.AddSingleton<AlarmCoordinatorService>();
                    services.AddSingleton<MainViewModel>();
                    services.AddSingleton<MainWindow>();
                })
                .Build();

            await _host.StartAsync();
            await _host.Services.InitializeDatabaseAsync();

            var mainVm = _host.Services.GetRequiredService<MainViewModel>();
            await mainVm.InitializeAsync();

            _mainWindow = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = _mainWindow;

            _trayIcon = _host.Services.GetRequiredService<TrayIconService>();
            _trayIcon.Initialize();
            _trayIcon.OpenRequested += (_, _) => Dispatcher.Invoke(() => _mainWindow.RestoreFromTray());
            _trayIcon.AddAlarmRequested += (_, _) => Dispatcher.Invoke(() =>
            {
                _mainWindow.RestoreFromTray();
                mainVm.QuickAddAlarmCommand.Execute(null);
            });
            _trayIcon.TestSoundRequested += (_, _) => Dispatcher.Invoke(() => mainVm.TestFallbackSoundCommand.Execute(null));
            _trayIcon.ExitRequested += (_, _) => Dispatcher.Invoke(ExitApplication);

            _mainWindow.IsVisibleChanged += (_, _) =>
            {
                if (!_mainWindow.IsVisible && !_trayHintShown && mainVm.CurrentSettings.MinimizeToTray)
                {
                    _trayHintShown = true;
                    _trayIcon.ShowBalloonTip("WakeUp is still running", "Your alarms will continue to ring in the background.");
                }
            };

            _singleInstance.ListenForActivation(() => Dispatcher.Invoke(() => _mainWindow.RestoreFromTray()));

            var coordinator = _host.Services.GetRequiredService<AlarmCoordinatorService>();
            coordinator.Start();

            var monitor = _host.Services.GetRequiredService<SystemEventsMonitor>();
            monitor.Start();

            var scheduler = _host.Services.GetRequiredService<IAlarmScheduler>();
            await scheduler.StartAsync();

            var startMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase))
                && mainVm.CurrentSettings.MinimizeToTray;

            if (!startMinimized)
            {
                _mainWindow.Show();
            }
            else
            {
                _trayIcon.ShowBalloonTip("WakeUp started", "Monitoring scheduled alarms in the background.");
            }
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Fatal startup error in WakeUp – Smart Alarm By Bipin.");
            System.Windows.MessageBox.Show(
                $"WakeUp encountered a fatal startup error:\n\n{ex.Message}",
                "WakeUp – Startup Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private async void ExitApplication()
    {
        try
        {
            Log.Information("Exiting WakeUp – Smart Alarm By Bipin.");
            _mainWindow?.PrepareForExplicitExit();
            if (_host is not null)
            {
                var scheduler = _host.Services.GetService<IAlarmScheduler>();
                if (scheduler is not null) await scheduler.StopAsync();

                _host.Services.GetService<IFallbackSoundService>()?.Stop();
                _host.Services.GetService<SystemEventsMonitor>()?.Dispose();
                _host.Services.GetService<AlarmCoordinatorService>()?.Dispose();
                _host.Services.GetService<MainViewModel>()?.Dispose();
                _trayIcon?.Dispose();

                await _host.StopAsync(TimeSpan.FromSeconds(3));
                _host.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during application shutdown.");
        }
        finally
        {
            _singleInstance?.Dispose();
            Log.CloseAndFlush();
            Shutdown(0);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        _singleInstance?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private static void ConfigureLogging()
    {
        var logFile = Path.Combine(AppDataPaths.GetLogsDirectory(), "wakeup-.log");
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Debug()
            .WriteTo.File(
                logFile,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "Unhandled WPF dispatcher exception.");
            System.Windows.MessageBox.Show(
                $"An unexpected error occurred:\n{args.Exception.Message}",
                "WakeUp – Error",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                Log.Fatal(ex, "Unhandled AppDomain exception (IsTerminating={IsTerminating}).", args.IsTerminating);
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error(args.Exception, "Unobserved task exception.");
            args.SetObserved();
        };
    }
}
