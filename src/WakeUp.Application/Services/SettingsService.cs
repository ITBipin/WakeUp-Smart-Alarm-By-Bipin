using Microsoft.Extensions.Logging;
using WakeUp.Application.Interfaces;
using WakeUp.Core.Entities;
using WakeUp.Core.Interfaces;

namespace WakeUp.Application.Services;

public sealed class SettingsService : ISettingsService
{
    private readonly ISettingsRepository _settingsRepository;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SettingsService> _logger;

    public SettingsService(
        ISettingsRepository settingsRepository,
        TimeProvider timeProvider,
        ILogger<SettingsService> logger)
    {
        _settingsRepository = settingsRepository;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public Task<ApplicationSettings> GetSettingsAsync(CancellationToken cancellationToken = default)
        => _settingsRepository.GetAsync(cancellationToken);

    public async Task<ApplicationSettings> SaveSettingsAsync(ApplicationSettings settings, CancellationToken cancellationToken = default)
    {
        settings.Id = ApplicationSettings.SingletonId;
        settings.DefaultVolume = Math.Clamp(settings.DefaultVolume, 0, 100);
        settings.DefaultSnoozeDuration = Math.Clamp(settings.DefaultSnoozeDuration, 1, 120);
        settings.DefaultAlarmSound = string.IsNullOrWhiteSpace(settings.DefaultAlarmSound)
            ? "ClassicChime"
            : settings.DefaultAlarmSound.Trim();
        settings.UpdatedAt = _timeProvider.GetUtcNow();

        var saved = await _settingsRepository.SaveAsync(settings, cancellationToken);
        _logger.LogInformation(
            "Saved settings: Theme={Theme}, Startup={Startup}, Tray={Tray}, Volume={Volume}, Snooze={Snooze}, TimeFormat={TimeFormat}",
            saved.Theme, saved.StartupEnabled, saved.MinimizeToTray, saved.DefaultVolume, saved.DefaultSnoozeDuration, saved.TimeFormat);
        return saved;
    }
}
