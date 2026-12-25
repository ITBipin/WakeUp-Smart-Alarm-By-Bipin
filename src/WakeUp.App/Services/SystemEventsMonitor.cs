using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using WakeUp.Application.Interfaces;

namespace WakeUp.App.Services;

/// <summary>
/// Listens for Windows sleep/resume (PowerModeChanged) and system clock/timezone changes (TimeChanged)
/// and triggers scheduler recalculation so missed/upcoming alarms stay accurate.
/// </summary>
public sealed class SystemEventsMonitor : IDisposable
{
    private readonly IAlarmScheduler _scheduler;
    private readonly ILogger<SystemEventsMonitor> _logger;
    private bool _started;

    public SystemEventsMonitor(IAlarmScheduler scheduler, ILogger<SystemEventsMonitor> logger)
    {
        _scheduler = scheduler;
        _logger = logger;
    }

    public void Start()
    {
        if (_started) return;
        _started = true;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.TimeChanged += OnTimeChanged;
        _logger.LogInformation("SystemEventsMonitor subscribed to PowerModeChanged and TimeChanged.");
    }

    private async void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        try
        {
            if (e.Mode == PowerModes.Resume)
            {
                _logger.LogInformation("Windows resumed from sleep/hibernate. Recalculating alarms.");
                await Task.Delay(TimeSpan.FromSeconds(1));
                await _scheduler.RecalculateAfterSystemResumeAsync("resume");
            }
            else if (e.Mode == PowerModes.Suspend)
            {
                _logger.LogInformation("Windows entering sleep/suspend mode.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling PowerModeChanged ({Mode}).", e.Mode);
        }
    }

    private async void OnTimeChanged(object? sender, EventArgs e)
    {
        try
        {
            _logger.LogInformation("Windows system clock or timezone changed. Recalculating alarms.");
            await _scheduler.RecalculateAfterSystemResumeAsync("timechange");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling TimeChanged.");
        }
    }

    public void Dispose()
    {
        if (!_started) return;
        _started = false;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.TimeChanged -= OnTimeChanged;
    }
}
