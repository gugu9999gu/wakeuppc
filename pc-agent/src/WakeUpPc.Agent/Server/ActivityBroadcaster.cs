using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using WakeUpPc.Agent.Monitoring;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Server;

/// <summary>
/// Pushes real-time ActivitySnapshots to connected LAN WebSockets and optional WAN Relay.
/// Samples lightweight hardware metrics ONLY when at least one observer is active.
/// </summary>
public sealed class ActivityBroadcaster : IAsyncDisposable
{
    private readonly ActivityStateTracker _tracker;
    private readonly LightweightHardwareSampler _hardwareSampler;
    private readonly ConcurrentDictionary<Guid, WebSocket> _lanSockets = new();
    private readonly SemaphoreSlim _signal = new(0, 1);
    private readonly CancellationTokenSource _cts = new();

    private Func<RelayEnvelope, CancellationToken, Task>? _relayForwarder;
    private int _localUiObservers;
    private int _relayConnectedFlag;
    private Task? _loopTask;
    private DateTimeOffset _lastHardwareSampleUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastPushUtc = DateTimeOffset.MinValue;

    public ActivityBroadcaster(
        ActivityStateTracker tracker,
        LightweightHardwareSampler hardwareSampler)
    {
        _tracker = tracker;
        _hardwareSampler = hardwareSampler;
        _tracker.StateChanged += NotifyStateChanged;
    }

    public int ConnectedLanClients => _lanSockets.Count;
    public bool IsRelayConnected => Volatile.Read(ref _relayConnectedFlag) == 1;
    public bool HasActiveObservers =>
        !_lanSockets.IsEmpty ||
        Volatile.Read(ref _localUiObservers) > 0 ||
        IsRelayConnected;

    public event Action<ActivitySnapshot>? SnapshotPublished;

    public void Start()
    {
        if (_loopTask is not null)
        {
            return;
        }

        _loopTask = Task.Run(() => BroadcastLoopAsync(_cts.Token));
    }

    public void RegisterLocalUiObserver()
    {
        Interlocked.Increment(ref _localUiObservers);
        NotifyStateChanged();
    }

    public void UnregisterLocalUiObserver()
    {
        Interlocked.Decrement(ref _localUiObservers);
    }

    public void AttachRelayForwarder(Func<RelayEnvelope, CancellationToken, Task>? forwarder, bool connected)
    {
        _relayForwarder = forwarder;
        Volatile.Write(ref _relayConnectedFlag, connected ? 1 : 0);
        if (connected)
        {
            NotifyStateChanged();
        }
    }

    public Guid AddLanClient(WebSocket socket)
    {
        var id = Guid.NewGuid();
        _lanSockets[id] = socket;
        NotifyStateChanged();
        return id;
    }

    public void RemoveLanClient(Guid id)
    {
        _lanSockets.TryRemove(id, out _);
    }

    public void NotifyStateChanged()
    {
        if (_signal.CurrentCount == 0)
        {
            try { _signal.Release(); } catch (SemaphoreFullException) { }
        }
    }

    public ActivitySnapshot CaptureCurrentSnapshot(bool sampleHardwareIfDue = true)
    {
        if (sampleHardwareIfDue && _tracker.HardwareMonitoringEnabled)
        {
            var now = DateTimeOffset.UtcNow;
            if ((now - _lastHardwareSampleUtc) >= TimeSpan.FromMilliseconds(2500))
            {
                _lastHardwareSampleUtc = now;
                _tracker.UpdateHardwareMetrics(_hardwareSampler.Sample());
            }
        }
        else if (!_tracker.HardwareMonitoringEnabled)
        {
            _hardwareSampler.ResetBaseline();
        }

        return _tracker.BuildSnapshot();
    }

    private async Task BroadcastLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var waitMs = HasActiveObservers ? 1000 : 3000;
                await _signal.WaitAsync(waitMs, ct).ConfigureAwait(false);

                if (!HasActiveObservers)
                {
                    _hardwareSampler.ResetBaseline();
                    continue;
                }

                // Throttle bursts of mouse moves to max ~4 updates/sec (250ms) for near-zero CPU & network cost.
                var sinceLast = DateTimeOffset.UtcNow - _lastPushUtc;
                if (sinceLast < TimeSpan.FromMilliseconds(220))
                {
                    await Task.Delay(220 - (int)sinceLast.TotalMilliseconds, ct).ConfigureAwait(false);
                }

                var snapshot = CaptureCurrentSnapshot(sampleHardwareIfDue: true);
                _lastPushUtc = DateTimeOffset.UtcNow;

                SnapshotPublished?.Invoke(snapshot);

                var envelope = new RelayEnvelope(
                    Type: RelayMessageTypes.Snapshot,
                    DeviceId: snapshot.DeviceId,
                    Snapshot: snapshot);

                await PushToLanClientsAsync(envelope, ct).ConfigureAwait(false);

                var forwarder = _relayForwarder;
                if (forwarder is not null && IsRelayConnected)
                {
                    try
                    {
                        await forwarder(envelope, ct).ConfigureAwait(false);
                    }
                    catch
                    {
                        // Relay client handles its own reconnection lifecycle.
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                // Keep loop resilient against transient socket drops.
            }
        }
    }

    private async Task PushToLanClientsAsync(RelayEnvelope envelope, CancellationToken ct)
    {
        if (_lanSockets.IsEmpty)
        {
            return;
        }

        var bytes = Encoding.UTF8.GetBytes(envelope.ToJson());
        var segment = new ArraySegment<byte>(bytes);

        foreach (var pair in _lanSockets)
        {
            var socket = pair.Value;
            if (socket.State != WebSocketState.Open)
            {
                _lanSockets.TryRemove(pair.Key, out _);
                continue;
            }

            try
            {
                await socket.SendAsync(segment, WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
            }
            catch
            {
                _lanSockets.TryRemove(pair.Key, out _);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _tracker.StateChanged -= NotifyStateChanged;
        _cts.Cancel();
        if (_loopTask is not null)
        {
            try { await _loopTask.ConfigureAwait(false); } catch { }
        }
        _signal.Dispose();
        _cts.Dispose();
    }
}
