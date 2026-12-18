using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Monitoring;

public sealed class ActivityStateTracker
{
    private static readonly TimeSpan ActiveWindow = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan RateWindow = TimeSpan.FromSeconds(1);
    private const int MaxQueueSize = 512;

    private readonly object _gate = new();
    private readonly TimeProvider _timeProvider;
    private readonly Func<TimeSpan?> _osIdleProvider;
    private readonly Queue<DateTimeOffset> _mouseMoves = new();
    private readonly Queue<DateTimeOffset> _mouseClicks = new();
    private readonly Queue<DateTimeOffset> _mouseWheels = new();
    private readonly Queue<DateTimeOffset> _keyPresses = new();

    private string _deviceId;
    private string _hostName;
    private int _idleThresholdSeconds;
    private bool _isLocked;
    private bool _hardwareMonitoringEnabled;
    private HardwareMetrics? _hardwareMetrics;
    private DateTimeOffset? _lastMouseMoveUtc;
    private DateTimeOffset? _lastMouseClickUtc;
    private DateTimeOffset? _lastMouseWheelUtc;
    private DateTimeOffset? _lastKeyboardUtc;
    private DateTimeOffset _startedAtUtc;

    public ActivityStateTracker(
        string deviceId,
        string hostName,
        int idleThresholdSeconds = 10,
        bool hardwareMonitoringEnabled = true,
        TimeProvider? timeProvider = null,
        Func<TimeSpan?>? osIdleProvider = null)
    {
        _deviceId = deviceId;
        _hostName = hostName;
        _idleThresholdSeconds = Math.Max(3, idleThresholdSeconds);
        _hardwareMonitoringEnabled = hardwareMonitoringEnabled;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _osIdleProvider = osIdleProvider ?? (() => null);
        _startedAtUtc = _timeProvider.GetUtcNow();
    }

    public event Action? StateChanged;

    public bool IsLocked
    {
        get { lock (_gate) { return _isLocked; } }
    }

    public bool HardwareMonitoringEnabled
    {
        get { lock (_gate) { return _hardwareMonitoringEnabled; } }
    }

    public void UpdateIdentity(string deviceId, string hostName, int idleThresholdSeconds)
    {
        lock (_gate)
        {
            _deviceId = deviceId;
            _hostName = hostName;
            _idleThresholdSeconds = Math.Max(3, idleThresholdSeconds);
        }
        StateChanged?.Invoke();
    }

    public void RecordMouseMove()
    {
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            _lastMouseMoveUtc = now;
            EnqueueTrimmed(_mouseMoves, now);
        }
        StateChanged?.Invoke();
    }

    public void RecordMouseClick()
    {
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            _lastMouseClickUtc = now;
            EnqueueTrimmed(_mouseClicks, now);
        }
        StateChanged?.Invoke();
    }

    public void RecordMouseWheel()
    {
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            _lastMouseWheelUtc = now;
            EnqueueTrimmed(_mouseWheels, now);
        }
        StateChanged?.Invoke();
    }

    public void RecordKeyboardActivity()
    {
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            _lastKeyboardUtc = now;
            EnqueueTrimmed(_keyPresses, now);
        }
        StateChanged?.Invoke();
    }

    public void SetLocked(bool isLocked)
    {
        bool changed;
        lock (_gate)
        {
            changed = _isLocked != isLocked;
            _isLocked = isLocked;
        }
        if (changed)
        {
            StateChanged?.Invoke();
        }
    }

    public void SetHardwareMonitoringEnabled(bool enabled)
    {
        lock (_gate)
        {
            _hardwareMonitoringEnabled = enabled;
            if (!enabled)
            {
                _hardwareMetrics = null;
            }
        }
        StateChanged?.Invoke();
    }

    public void UpdateHardwareMetrics(HardwareMetrics? metrics)
    {
        lock (_gate)
        {
            _hardwareMetrics = _hardwareMonitoringEnabled ? metrics : null;
        }
    }

    public ActivitySnapshot BuildSnapshot()
    {
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            PruneOld(_mouseMoves, now);
            PruneOld(_mouseClicks, now);
            PruneOld(_mouseWheels, now);
            PruneOld(_keyPresses, now);

            var mouseMoving = IsRecent(_lastMouseMoveUtc, now);
            var mouseClicking = IsRecent(_lastMouseClickUtc, now);
            var mouseScrolling = IsRecent(_lastMouseWheelUtc, now);
            var keyboardTyping = IsRecent(_lastKeyboardUtc, now);

            var lastMouse = MaxTimestamp(_lastMouseMoveUtc, _lastMouseClickUtc, _lastMouseWheelUtc);
            var lastAnyInput = MaxTimestamp(lastMouse, _lastKeyboardUtc);

            var idleSeconds = ComputeIdleSeconds(now, lastAnyInput);
            var isIdle = idleSeconds >= _idleThresholdSeconds &&
                         !mouseMoving && !mouseClicking && !mouseScrolling && !keyboardTyping;

            var anyMouse = mouseMoving || mouseClicking || mouseScrolling;
            var summaryStatus = ResolveSummaryStatus(_isLocked, anyMouse, keyboardTyping, isIdle);
            var uptime = Math.Max(0L, (long)(now - _startedAtUtc).TotalSeconds);

            return new ActivitySnapshot(
                DeviceId: _deviceId,
                HostName: _hostName,
                TimestampUtc: now,
                IsLocked: _isLocked,
                IsIdle: isIdle,
                IdleSeconds: idleSeconds,
                MouseMoving: mouseMoving,
                MouseClicking: mouseClicking,
                MouseScrolling: mouseScrolling,
                KeyboardTyping: keyboardTyping,
                MouseMoveRatePerSec: _mouseMoves.Count,
                MouseClickRatePerSec: _mouseClicks.Count,
                MouseWheelRatePerSec: _mouseWheels.Count,
                KeyboardRatePerSec: _keyPresses.Count,
                LastMouseActivityUtc: lastMouse,
                LastKeyboardActivityUtc: _lastKeyboardUtc,
                SummaryStatus: summaryStatus,
                HardwareMonitoringEnabled: _hardwareMonitoringEnabled,
                Hardware: _hardwareMonitoringEnabled ? _hardwareMetrics : null,
                UptimeSeconds: uptime
            );
        }
    }

    private long ComputeIdleSeconds(DateTimeOffset now, DateTimeOffset? lastRawInputUtc)
    {
        long? rawIdle = lastRawInputUtc.HasValue
            ? Math.Max(0L, (long)(now - lastRawInputUtc.Value).TotalSeconds)
            : null;

        var osIdleSpan = _osIdleProvider();
        long? osIdle = osIdleSpan.HasValue
            ? Math.Max(0L, (long)osIdleSpan.Value.TotalSeconds)
            : null;

        if (rawIdle.HasValue && osIdle.HasValue)
        {
            return Math.Min(rawIdle.Value, osIdle.Value);
        }

        return rawIdle ?? osIdle ?? Math.Max(0L, (long)(now - _startedAtUtc).TotalSeconds);
    }

    private static string ResolveSummaryStatus(bool isLocked, bool anyMouse, bool keyboardTyping, bool isIdle)
    {
        if (isLocked) return "locked";
        if (anyMouse && keyboardTyping) return "mouse+keyboard";
        if (keyboardTyping) return "typing";
        if (anyMouse) return "mouse";
        if (isIdle) return "idle";
        return "active";
    }

    private static bool IsRecent(DateTimeOffset? timestamp, DateTimeOffset now) =>
        timestamp.HasValue && (now - timestamp.Value) <= ActiveWindow;

    private static void EnqueueTrimmed(Queue<DateTimeOffset> queue, DateTimeOffset now)
    {
        PruneOld(queue, now);
        if (queue.Count >= MaxQueueSize)
        {
            queue.Dequeue();
        }
        queue.Enqueue(now);
    }

    private static void PruneOld(Queue<DateTimeOffset> queue, DateTimeOffset now)
    {
        while (queue.Count > 0 && (now - queue.Peek()) > RateWindow)
        {
            queue.Dequeue();
        }
    }

    private static DateTimeOffset? MaxTimestamp(params DateTimeOffset?[] values)
    {
        DateTimeOffset? best = null;
        foreach (var value in values)
        {
            if (value.HasValue && (!best.HasValue || value.Value > best.Value))
            {
                best = value;
            }
        }
        return best;
    }
}
