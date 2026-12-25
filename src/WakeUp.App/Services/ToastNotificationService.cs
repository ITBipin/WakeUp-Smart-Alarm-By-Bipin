using Microsoft.Extensions.Logging;
using Microsoft.Toolkit.Uwp.Notifications;
using WakeUp.Core.Interfaces;

namespace WakeUp.App.Services;

public sealed class ToastNotificationService : INotificationService
{
    private readonly ILogger<ToastNotificationService> _logger;

    public ToastNotificationService(ILogger<ToastNotificationService> logger)
    {
        _logger = logger;
    }

    public void ShowAlarmNotification(Guid alarmId, string title, string? songTitle)
    {
        try
        {
            var body = string.IsNullOrWhiteSpace(songTitle)
                ? "Your alarm is ringing now."
                : $"Now playing: {songTitle}";

            new ToastContentBuilder()
                .AddArgument("action", "openAlarm")
                .AddArgument("alarmId", alarmId.ToString())
                .AddText($"⏰ {title}")
                .AddText(body)
                .SetToastScenario(ToastScenario.Alarm)
                .Show();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not display Windows toast notification for alarm {AlarmId}.", alarmId);
        }
    }

    public void ShowMissedAlarmsNotification(IReadOnlyList<string> missedTitles)
    {
        if (missedTitles.Count == 0) return;
        try
        {
            var body = missedTitles.Count == 1
                ? $"Missed alarm: {missedTitles[0]}"
                : $"You missed {missedTitles.Count} alarms: {string.Join(", ", missedTitles.Take(3))}";

            new ToastContentBuilder()
                .AddArgument("action", "openHistory")
                .AddText("WakeUp – Missed Alarms")
                .AddText(body)
                .Show();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not display missed alarms toast notification.");
        }
    }

    public void ShowInfoNotification(string title, string message)
    {
        try
        {
            new ToastContentBuilder()
                .AddText(title)
                .AddText(message)
                .Show();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not display info toast notification.");
        }
    }
}
