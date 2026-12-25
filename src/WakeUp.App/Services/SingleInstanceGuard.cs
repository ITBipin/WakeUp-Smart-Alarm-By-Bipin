using System.Threading;

namespace WakeUp.App.Services;

public sealed class SingleInstanceGuard : IDisposable
{
    private const string MutexName = @"Local\WakeUpSmartAlarmByBipin_SingleInstance_Mutex";
    private const string EventName = @"Local\WakeUpSmartAlarmByBipin_ShowWindow_Event";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private CancellationTokenSource? _listenCts;

    public bool IsPrimaryInstance { get; }

    public SingleInstanceGuard()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        IsPrimaryInstance = createdNew;
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
    }

    public void SignalExistingInstance()
    {
        try { _showEvent.Set(); } catch { }
    }

    public void ListenForActivation(Action onActivate)
    {
        _listenCts = new CancellationTokenSource();
        var token = _listenCts.Token;

        Task.Run(() =>
        {
            while (!token.IsCancellationRequested)
            {
                if (_showEvent.WaitOne(500))
                {
                    onActivate();
                }
            }
        }, token);
    }

    public void Dispose()
    {
        _listenCts?.Cancel();
        _listenCts?.Dispose();
        _showEvent.Dispose();
        if (IsPrimaryInstance)
        {
            try { _mutex.ReleaseMutex(); } catch { }
        }
        _mutex.Dispose();
    }
}
