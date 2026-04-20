using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Slutty.App.Services;

public sealed class WindowsUserIdleMonitor : IUserIdleMonitor
{
    private readonly DispatcherTimer _pollTimer;
    private readonly TimeSpan _idleThreshold;
    private bool _hasNotifiedCurrentIdlePeriod;

    public WindowsUserIdleMonitor(TimeSpan? idleThreshold = null)
    {
        _idleThreshold = idleThreshold ?? TimeSpan.FromSeconds(4);
        _pollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _pollTimer.Tick += OnPollTimerTick;
    }

    public event EventHandler? UserBecameIdle;

    public void Start()
    {
        if (_pollTimer.IsEnabled)
        {
            return;
        }

        _pollTimer.Start();
    }

    public void Dispose()
    {
        _pollTimer.Tick -= OnPollTimerTick;
        _pollTimer.Stop();
    }

    private void OnPollTimerTick(object? sender, EventArgs e)
    {
        if (GetIdleDuration() >= _idleThreshold)
        {
            if (!_hasNotifiedCurrentIdlePeriod)
            {
                _hasNotifiedCurrentIdlePeriod = true;
                UserBecameIdle?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        _hasNotifiedCurrentIdlePeriod = false;
    }

    private static TimeSpan GetIdleDuration()
    {
        var lastInputInfo = new LastInputInfo
        {
            CbSize = (uint)Marshal.SizeOf<LastInputInfo>()
        };

        if (!GetLastInputInfo(ref lastInputInfo))
        {
            return TimeSpan.Zero;
        }

        var idleMilliseconds = Environment.TickCount64 - lastInputInfo.DwTime;
        return TimeSpan.FromMilliseconds(Math.Max(0, idleMilliseconds));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint CbSize;
        public uint DwTime;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LastInputInfo plii);
}
