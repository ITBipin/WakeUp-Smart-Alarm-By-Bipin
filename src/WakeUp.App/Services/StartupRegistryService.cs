using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using WakeUp.Core.Interfaces;

namespace WakeUp.App.Services;

public sealed class StartupRegistryService : IStartupService
{
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "WakeUpSmartAlarmByBipin";

    private readonly ILogger<StartupRegistryService> _logger;

    public StartupRegistryService(ILogger<StartupRegistryService> logger)
    {
        _logger = logger;
    }

    public bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var val = key?.GetValue(ValueName) as string;
            return !string.IsNullOrWhiteSpace(val);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read Windows startup registry entry.");
            return false;
        }
    }

    public void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

            if (enabled)
            {
                var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrWhiteSpace(exePath))
                    return;

                key.SetValue(ValueName, $"\"{exePath}\" --minimized", RegistryValueKind.String);
                _logger.LogInformation("Enabled Windows startup: {ExePath}", exePath);
            }
            else
            {
                if (key.GetValue(ValueName) is not null)
                {
                    key.DeleteValue(ValueName, throwOnMissingValue: false);
                }
                _logger.LogInformation("Disabled Windows startup.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update Windows startup registry entry (enabled={Enabled}).", enabled);
        }
    }
}
