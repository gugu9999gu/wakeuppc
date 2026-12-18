using System.Net.WebSockets;
using System.Text;
using WakeUpPc.Agent.Config;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Server;

/// <summary>
/// Maintains an optional outbound WebSocket connection to WakeUpPc.Relay
/// so external LTE/5G mobile clients can observe activity and send lock commands.
/// </summary>
public sealed class RelayBridgeClient : IAsyncDisposable
{
    private readonly Func<AgentSettings> _settingsAccessor;
    private readonly ActivityBroadcaster _broadcaster;
    private readonly RemoteCommandExecutor _commandExecutor;
    private readonly SemaphoreSlim _sendGate = new(1, 1);

    private CancellationTokenSource _lifecycleCts = new();
    private CancellationTokenSource _reconnectCts = new();
    private ClientWebSocket? _activeSocket;
    private Task? _loopTask;

    public RelayBridgeClient(
        Func<AgentSettings> settingsAccessor,
        ActivityBroadcaster broadcaster,
        RemoteCommandExecutor commandExecutor)
    {
        _settingsAccessor = settingsAccessor;
        _broadcaster = broadcaster;
        _commandExecutor = commandExecutor;
    }

    public string ConnectionStateText { get; private set; } = "비활성 (LAN 전용)";
    public event Action<string>? ConnectionStateChanged;

    public void Start()
    {
        if (_loopTask is not null)
        {
            return;
        }

        _loopTask = Task.Run(() => RunLoopAsync(_lifecycleCts.Token));
    }

    public void Reconfigure()
    {
        var previous = Interlocked.Exchange(ref _reconnectCts, new CancellationTokenSource());
        previous.Cancel();
        previous.Dispose();
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        var backoffSeconds = 2;

        while (!ct.IsCancellationRequested)
        {
            var settings = _settingsAccessor();
            if (string.IsNullOrWhiteSpace(settings.RelayUrl))
            {
                SetState("비활성 (LAN 전용)");
                _broadcaster.AttachRelayForwarder(null, connected: false);
                await WaitForReconfigureOrDelayAsync(5000, ct).ConfigureAwait(false);
                backoffSeconds = 2;
                continue;
            }

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _reconnectCts.Token);
            var sessionCt = linkedCts.Token;

            try
            {
                var uri = BuildAgentRelayUri(settings.RelayUrl);
                SetState($"연결 시도 중 ({uri.Host})...");

                using var ws = new ClientWebSocket();
                ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
                await ws.ConnectAsync(uri, sessionCt).ConfigureAwait(false);

                _activeSocket = ws;
                var register = new RelayEnvelope(
                    Type: RelayMessageTypes.RegisterAgent,
                    DeviceId: settings.DeviceId,
                    AuthToken: settings.AuthToken);

                await SendLockedAsync(ws, register, sessionCt).ConfigureAwait(false);
                _broadcaster.AttachRelayForwarder(SendIfConnectedAsync, connected: true);
                SetState($"연결됨 ({uri.Host})");
                backoffSeconds = 2;

                await ReceiveLoopAsync(ws, sessionCt).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_reconnectCts.IsCancellationRequested && !ct.IsCancellationRequested)
            {
                backoffSeconds = 2;
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                SetState($"재연결 대기 ({backoffSeconds}초) - {ex.Message}");
                _broadcaster.AttachRelayForwarder(null, connected: false);
                await WaitForReconfigureOrDelayAsync(backoffSeconds * 1000, ct).ConfigureAwait(false);
                backoffSeconds = Math.Min(backoffSeconds * 2, 30);
            }
            finally
            {
                _activeSocket = null;
                _broadcaster.AttachRelayForwarder(null, connected: false);
            }
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var stream = new MemoryStream();

        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            stream.SetLength(0);
            WebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(buffer, ct).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }

                stream.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            if (result.MessageType != WebSocketMessageType.Text)
            {
                continue;
            }

            var json = Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
            var envelope = RelayEnvelope.FromJson(json);
            if (envelope?.Type != RelayMessageTypes.Command || envelope.Command is null)
            {
                continue;
            }

            var response = _commandExecutor.Execute(envelope.Command);
            _broadcaster.NotifyStateChanged();

            var reply = new RelayEnvelope(
                Type: RelayMessageTypes.CommandResult,
                DeviceId: _settingsAccessor().DeviceId,
                CommandResult: response);

            await SendLockedAsync(ws, reply, ct).ConfigureAwait(false);
        }
    }

    private async Task SendIfConnectedAsync(RelayEnvelope envelope, CancellationToken ct)
    {
        var ws = _activeSocket;
        if (ws is null || ws.State != WebSocketState.Open)
        {
            return;
        }

        await SendLockedAsync(ws, envelope, ct).ConfigureAwait(false);
    }

    private async Task SendLockedAsync(WebSocket ws, RelayEnvelope envelope, CancellationToken ct)
    {
        await _sendGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (ws.State != WebSocketState.Open)
            {
                return;
            }

            var bytes = Encoding.UTF8.GetBytes(envelope.ToJson());
            await ws.SendAsync(bytes, WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    private async Task WaitForReconfigureOrDelayAsync(int milliseconds, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _reconnectCts.Token);
        try
        {
            await Task.Delay(milliseconds, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void SetState(string text)
    {
        ConnectionStateText = text;
        ConnectionStateChanged?.Invoke(text);
    }

    public static Uri BuildAgentRelayUri(string rawUrl)
    {
        var trimmed = rawUrl.Trim().TrimEnd('/');
        if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "wss://" + trimmed["https://".Length..];
        }
        else if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "ws://" + trimmed["http://".Length..];
        }
        else if (!trimmed.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) &&
                 !trimmed.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = "wss://" + trimmed;
        }

        if (!trimmed.EndsWith("/ws/agent", StringComparison.OrdinalIgnoreCase))
        {
            trimmed += "/ws/agent";
        }

        return new Uri(trimmed, UriKind.Absolute);
    }

    public async ValueTask DisposeAsync()
    {
        _lifecycleCts.Cancel();
        _reconnectCts.Cancel();
        if (_loopTask is not null)
        {
            try { await _loopTask.ConfigureAwait(false); } catch { }
        }
        _sendGate.Dispose();
        _reconnectCts.Dispose();
        _lifecycleCts.Dispose();
    }
}
