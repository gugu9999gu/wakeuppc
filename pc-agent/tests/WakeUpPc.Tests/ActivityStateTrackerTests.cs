using WakeUpPc.Agent.Config;
using WakeUpPc.Agent.Monitoring;
using WakeUpPc.Agent.Server;
using WakeUpPc.Protocol;

namespace WakeUpPc.Tests;

internal sealed class AdjustableTimeProvider : TimeProvider
{
    private DateTimeOffset _now;
    public AdjustableTimeProvider(DateTimeOffset start) => _now = start;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan delta) => _now = _now.Add(delta);
}

public static class ActivityStateTrackerTests
{
    public static void RunAll()
    {
        SeparatesMouseAndKeyboardActivityAndTransitionsToIdle();
        RemoteLockCommand_UpdatesLockStatusAndReportsSuccess();
        HardwareCpuCalculator_ComputesAccurateDeltaPercentage();
        DisablingHardwareMonitoring_ClearsMetricsImmediately();
        AgentSettingsStore_PersistsAndReloadsAtomically();
    }

    private static void SeparatesMouseAndKeyboardActivityAndTransitionsToIdle()
    {
        var clock = new AdjustableTimeProvider(new DateTimeOffset(2026, 12, 18, 3, 0, 0, TimeSpan.Zero));
        var tracker = new ActivityStateTracker("dev-1", "WORKSTATION", idleThresholdSeconds: 10, timeProvider: clock);

        tracker.RecordMouseMove();
        tracker.RecordMouseClick();
        var s1 = tracker.BuildSnapshot();
        AssertEx.True(s1.MouseMoving);
        AssertEx.True(s1.MouseClicking);
        AssertEx.False(s1.KeyboardTyping);
        AssertEx.Equal("mouse", s1.SummaryStatus);
        AssertEx.False(s1.IsIdle);

        tracker.RecordKeyboardActivity();
        var s2 = tracker.BuildSnapshot();
        AssertEx.Equal("mouse+keyboard", s2.SummaryStatus);
        AssertEx.True(s2.KeyboardTyping);
        AssertEx.Equal(1, s2.KeyboardRatePerSec);

        clock.Advance(TimeSpan.FromSeconds(2));
        tracker.RecordKeyboardActivity();
        var s3 = tracker.BuildSnapshot();
        AssertEx.False(s3.MouseMoving);
        AssertEx.True(s3.KeyboardTyping);
        AssertEx.Equal("typing", s3.SummaryStatus);

        clock.Advance(TimeSpan.FromSeconds(12));
        var s4 = tracker.BuildSnapshot();
        AssertEx.True(s4.IsIdle);
        AssertEx.Equal("idle", s4.SummaryStatus);
        AssertEx.True(s4.IdleSeconds >= 12);
    }

    private static void RemoteLockCommand_UpdatesLockStatusAndReportsSuccess()
    {
        var lockInvoked = false;
        var tracker = new ActivityStateTracker("dev-1", "WORKSTATION");
        using var watcher = new SessionLockWatcher(tracker, lockWorkstationInvoker: () =>
        {
            lockInvoked = true;
            return true;
        });
        var executor = new RemoteCommandExecutor(watcher, tracker);

        var response = executor.Execute(new RemoteCommandRequest("cmd-1", RemoteCommandActions.LockWorkstation, DateTimeOffset.UtcNow));

        AssertEx.True(lockInvoked);
        AssertEx.True(response.Success);
        AssertEx.True(response.IsLocked);
        AssertEx.Equal("locked", tracker.BuildSnapshot().SummaryStatus);
    }

    private static void HardwareCpuCalculator_ComputesAccurateDeltaPercentage()
    {
        var cpu = HardwareCpuCalculator.CalculateCpuPercent(
            prevIdle: 1000, prevKernel: 2000, prevUser: 500,
            currIdle: 1750, currKernel: 3000, currUser: 500);
        AssertEx.Equal(25.0, cpu);

        var zero = HardwareCpuCalculator.CalculateCpuPercent(100, 100, 100, 100, 100, 100);
        AssertEx.Equal(0.0, zero);
    }

    private static void DisablingHardwareMonitoring_ClearsMetricsImmediately()
    {
        var tracker = new ActivityStateTracker("dev-1", "WORKSTATION", hardwareMonitoringEnabled: true);
        tracker.UpdateHardwareMetrics(new HardwareMetrics(12.5, 4096, 16384, 25.0, DateTimeOffset.UtcNow));
        AssertEx.NotNull(tracker.BuildSnapshot().Hardware);

        tracker.SetHardwareMonitoringEnabled(false);
        var snapshot = tracker.BuildSnapshot();
        AssertEx.False(snapshot.HardwareMonitoringEnabled);
        AssertEx.Null(snapshot.Hardware);
    }

    private static void AgentSettingsStore_PersistsAndReloadsAtomically()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"wakeuppc-test-{Guid.NewGuid():N}.json");
        try
        {
            var store = new AgentSettingsStore(tempFile);
            var created = store.LoadOrCreate();
            AssertEx.False(string.IsNullOrWhiteSpace(created.AuthToken));

            created.RelayUrl = "wss://relay.example.com";
            created.HardwareMonitoringEnabled = false;
            store.Save(created);

            var reloaded = store.LoadOrCreate();
            AssertEx.Equal(created.DeviceId, reloaded.DeviceId);
            AssertEx.Equal(created.AuthToken, reloaded.AuthToken);
            AssertEx.Equal("wss://relay.example.com", reloaded.RelayUrl);
            AssertEx.False(reloaded.HardwareMonitoringEnabled);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
