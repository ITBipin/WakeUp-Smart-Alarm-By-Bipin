using System.Windows.Forms;
using Microsoft.Extensions.Logging;

namespace WakeUp.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly ILogger<TrayIconService> _logger;
    private NotifyIcon? _notifyIcon;
    private ToolStripMenuItem? _nextAlarmMenuItem;
    private bool _disposed;

    public event EventHandler? OpenRequested;
    public event EventHandler? AddAlarmRequested;
    public event EventHandler? TestSoundRequested;
    public event EventHandler? ExitRequested;

    public TrayIconService(ILogger<TrayIconService> logger)
    {
        _logger = logger;
    }

    public void Initialize()
    {
        if (_notifyIcon is not null) return;

        var menu = new ContextMenuStrip();
        var openItem = new ToolStripMenuItem("Open WakeUp") { Font = new System.Drawing.Font("Segoe UI", 9f, System.Drawing.FontStyle.Bold) };
        openItem.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);

        var addItem = new ToolStripMenuItem("Quick Add Alarm");
        addItem.Click += (_, _) => AddAlarmRequested?.Invoke(this, EventArgs.Empty);

        _nextAlarmMenuItem = new ToolStripMenuItem("Next: No upcoming alarm") { Enabled = false };

        var testItem = new ToolStripMenuItem("Test Fallback Sound");
        testItem.Click += (_, _) => TestSoundRequested?.Invoke(this, EventArgs.Empty);

        var exitItem = new ToolStripMenuItem("Exit WakeUp");
        exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        menu.Items.Add(openItem);
        menu.Items.Add(addItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_nextAlarmMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(testItem);
        menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = AppIconFactory.LoadAppOrFallbackIcon(),
            Text = "WakeUp – Smart Alarm By Bipin",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        _logger.LogInformation("System tray icon initialized.");
    }

    public void UpdateNextAlarmText(string text)
    {
        if (_nextAlarmMenuItem is not null)
        {
            _nextAlarmMenuItem.Text = text;
        }
        if (_notifyIcon is not null)
        {
            var tooltip = $"WakeUp – {text}";
            _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
        }
    }

    public void ShowBalloonTip(string title, string message)
    {
        _notifyIcon?.ShowBalloonTip(3500, title, message, ToolTipIcon.Info);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Icon?.Dispose();
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
    }
}
