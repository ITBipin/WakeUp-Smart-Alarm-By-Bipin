using Microsoft.EntityFrameworkCore;
using WakeUp.Core.Entities;
using WakeUp.Core.Interfaces;
using WakeUp.Infrastructure.Persistence;

namespace WakeUp.Infrastructure.Repositories;

public sealed class AlarmRepository : IAlarmRepository
{
    private readonly WakeUpDbContext _dbContext;

    public AlarmRepository(WakeUpDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Alarm>> GetAllAsync(CancellationToken cancellationToken = default)
        => await _dbContext.Alarms.AsNoTracking().ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Alarm>> GetEnabledAsync(CancellationToken cancellationToken = default)
        => await _dbContext.Alarms.AsNoTracking()
            .Where(a => a.IsEnabled)
            .ToListAsync(cancellationToken);

    public async Task<Alarm?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => await _dbContext.Alarms.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<Alarm> AddAsync(Alarm alarm, CancellationToken cancellationToken = default)
    {
        _dbContext.Alarms.Add(alarm);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return alarm;
    }

    public async Task UpdateAsync(Alarm alarm, CancellationToken cancellationToken = default)
    {
        var tracked = _dbContext.ChangeTracker.Entries<Alarm>().FirstOrDefault(e => e.Entity.Id == alarm.Id);
        if (tracked is not null)
        {
            tracked.CurrentValues.SetValues(alarm);
        }
        else
        {
            _dbContext.Alarms.Update(alarm);
        }
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var existing = await _dbContext.Alarms.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (existing is null) return;
        _dbContext.Alarms.Remove(existing);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed class AlarmHistoryRepository : IAlarmHistoryRepository
{
    private readonly WakeUpDbContext _dbContext;

    public AlarmHistoryRepository(WakeUpDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<AlarmHistory>> GetRecentAsync(int count = 50, CancellationToken cancellationToken = default)
        => await _dbContext.AlarmHistories.AsNoTracking()
            .OrderByDescending(h => h.TriggeredAt)
            .Take(Math.Clamp(count, 1, 500))
            .ToListAsync(cancellationToken);

    public async Task<AlarmHistory> AddAsync(AlarmHistory entry, CancellationToken cancellationToken = default)
    {
        _dbContext.AlarmHistories.Add(entry);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return entry;
    }

    public async Task UpdateAsync(AlarmHistory entry, CancellationToken cancellationToken = default)
    {
        var tracked = _dbContext.ChangeTracker.Entries<AlarmHistory>().FirstOrDefault(e => e.Entity.Id == entry.Id);
        if (tracked is not null)
        {
            tracked.CurrentValues.SetValues(entry);
        }
        else
        {
            _dbContext.AlarmHistories.Update(entry);
        }
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<AlarmHistory?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => await _dbContext.AlarmHistories.FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

    public async Task ClearAllAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.AlarmHistories.ExecuteDeleteAsync(cancellationToken);
    }
}

public sealed class SettingsRepository : ISettingsRepository
{
    private readonly WakeUpDbContext _dbContext;

    public SettingsRepository(WakeUpDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ApplicationSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _dbContext.ApplicationSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == ApplicationSettings.SingletonId, cancellationToken);

        if (settings is not null)
            return settings;

        settings = new ApplicationSettings { Id = ApplicationSettings.SingletonId };
        _dbContext.ApplicationSettings.Add(settings);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return settings;
    }

    public async Task<ApplicationSettings> SaveAsync(ApplicationSettings settings, CancellationToken cancellationToken = default)
    {
        settings.Id = ApplicationSettings.SingletonId;
        var existing = await _dbContext.ApplicationSettings
            .FirstOrDefaultAsync(s => s.Id == ApplicationSettings.SingletonId, cancellationToken);

        if (existing is null)
        {
            _dbContext.ApplicationSettings.Add(settings);
        }
        else
        {
            existing.Theme = settings.Theme;
            existing.StartupEnabled = settings.StartupEnabled;
            existing.MinimizeToTray = settings.MinimizeToTray;
            existing.DefaultVolume = settings.DefaultVolume;
            existing.DefaultSnoozeDuration = settings.DefaultSnoozeDuration;
            existing.TimeFormat = settings.TimeFormat;
            existing.DefaultAlarmSound = settings.DefaultAlarmSound;
            existing.YouTubeAutoplayEnabled = settings.YouTubeAutoplayEnabled;
            existing.UseFallbackOnFailure = settings.UseFallbackOnFailure;
            existing.UpdatedAt = settings.UpdatedAt;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return settings;
    }
}
