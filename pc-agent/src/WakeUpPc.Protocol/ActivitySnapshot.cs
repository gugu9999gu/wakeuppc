namespace WakeUpPc.Protocol;

[Flags]
public enum InputActivityKind
{
    None = 0,
    MouseMove = 1,
    MouseClick = 2,
    MouseWheel = 4,
    Keyboard = 8
}

public sealed record HardwareMetrics(
    double CpuUsagePercent,
    long MemoryUsedMb,
    long MemoryTotalMb,
    double MemoryUsagePercent,
    DateTimeOffset SampledAtUtc
);

public sealed record ActivitySnapshot(
    string DeviceId,
    string HostName,
    DateTimeOffset TimestampUtc,
    bool IsLocked,
    bool IsIdle,
    long IdleSeconds,
    bool MouseMoving,
    bool MouseClicking,
    bool MouseScrolling,
    bool KeyboardTyping,
    int MouseMoveRatePerSec,
    int MouseClickRatePerSec,
    int MouseWheelRatePerSec,
    int KeyboardRatePerSec,
    DateTimeOffset? LastMouseActivityUtc,
    DateTimeOffset? LastKeyboardActivityUtc,
    string SummaryStatus,
    bool HardwareMonitoringEnabled,
    HardwareMetrics? Hardware,
    long UptimeSeconds
);
