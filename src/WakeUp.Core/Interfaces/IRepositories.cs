using WakeUp.Core.Entities;

namespace WakeUp.Core.Interfaces;

public interface IAlarmRepository
{
    Task<IReadOnlyList<Alarm>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Alarm>> GetEnabledAsync(CancellationToken cancellationToken = default);
    Task<Alarm?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Alarm> AddAsync(Alarm alarm, CancellationToken cancellationToken = default);
    Task UpdateAsync(Alarm alarm, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface IAlarmHistoryRepository
{
    Task<IReadOnlyList<AlarmHistory>> GetRecentAsync(int count = 50, CancellationToken cancellationToken = default);
    Task<AlarmHistory> AddAsync(AlarmHistory entry, CancellationToken cancellationToken = default);
    Task UpdateAsync(AlarmHistory entry, CancellationToken cancellationToken = default);
    Task<AlarmHistory?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task ClearAllAsync(CancellationToken cancellationToken = default);
}

public interface ISettingsRepository
{
    Task<ApplicationSettings> GetAsync(CancellationToken cancellationToken = default);
    Task<ApplicationSettings> SaveAsync(ApplicationSettings settings, CancellationToken cancellationToken = default);
}
