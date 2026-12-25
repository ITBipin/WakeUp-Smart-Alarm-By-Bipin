using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WakeUp.Application.Interfaces;
using WakeUp.Application.Services;

namespace WakeUp.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddWakeUpApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IAlarmService, AlarmService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddSingleton<IAlarmScheduler, AlarmSchedulerEngine>();
        return services;
    }
}
