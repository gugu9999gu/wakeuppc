using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WakeUpPc.Agent.Monitoring;

public sealed class SessionLockWatcher : IDisposable
{
    private readonly ActivityStateTracker _tracker;
    private readonly Func<bool> _lockWorkstationInvoker;
    private bool _disposed;

    public SessionLockWatcher(
        ActivityStateTracker tracker,
        Func<bool>? lockWorkstationInvoker = null)
    {
        _tracker = tracker;
        _lockWorkstationInvoker = lockWorkstationInvoker ?? LockWorkStation;
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    public bool TryLockWorkstation(out string message)
    {
        if (_tracker.IsLocked)
        {
            message = "PC 화면이 이미 잠겨 있습니다.";
            return true;
        }

        var succeeded = _lockWorkstationInvoker();
        if (!succeeded)
        {
            var err = Marshal.GetLastWin32Error();
            message = $"Windows 잠금 호출에 실패했습니다 (Win32 오류 {err}).";
            return false;
        }

        _tracker.SetLocked(true);
        message = "PC 화면을 잠금 상태로 전환했습니다.";
        return true;
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionLock)
        {
            _tracker.SetLocked(true);
            return;
        }

        if (e.Reason == SessionSwitchReason.SessionUnlock)
        {
            _tracker.SetLocked(false);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();
}
