using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using WakeUpPc.Protocol;
using WakeUpPc.Relay;

var builder = WebApplication.CreateSlimBuilder(args);
var port = int.TryParse(Environment.GetEnvironmentVariable("WAKEUPPC_RELAY_PORT"), out var envPort)
    ? envPort
    : ProtocolJson.DefaultRelayPort;
var enableLanWol = string.Equals(
    Environment.GetEnvironmentVariable("WAKEUPPC_ENABLE_LAN_WOL"),
    "true",
    StringComparison.OrdinalIgnoreCase);
var wolBridgeSecret = Environment.GetEnvironmentVariable("WAKEUPPC_WOL_BRIDGE_TOKEN");

builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Any, port));

var app = builder.Build();
var hub = new RelayHub();

app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });

app.MapGet("/health", () => Results.Json(new
{
    status = "ok",
    service = "WakeUpPc.Relay",
    enableLanWol,
    protocolVersion = ProtocolJson.ProtocolVersion
}, ProtocolJson.Options));

// Optional LAN-bridge WoL endpoint (only when Relay itself runs inside the home LAN, e.g. Raspberry Pi / NAS)
app.MapPost("/api/wol", async (HttpContext ctx) =>
{
    if (!enableLanWol)
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    var request = await JsonSerializer.DeserializeAsync<RelayWolRequest>(
        ctx.Request.Body, ProtocolJson.Options, ctx.RequestAborted);
    if (request is null || !WolPacketBuilder.TryParseMacBytes(request.MacAddress, out _))
    {
        return Results.BadRequest(new { error = "유효한 MAC 주소가 필요합니다." });
    }

    var bearer = TokenAuthenticator.ExtractBearerToken(ctx.Request.Headers.Authorization);
    var authorized = hub.VerifyDeviceToken(request.DeviceId, bearer) ||
                     (!string.IsNullOrWhiteSpace(wolBridgeSecret) &&
                      TokenAuthenticator.VerifyToken(bearer, wolBridgeSecret));

    if (!authorized)
    {
        return Results.Unauthorized();
    }

    var packet = WolPacketBuilder.BuildMagicPacket(request.MacAddress);
    var broadcastIp = string.IsNullOrWhiteSpace(request.BroadcastIp) ? "255.255.255.255" : request.BroadcastIp.Trim();
    var wolPort = request.Port is >= 1 and <= 65535 ? request.Port : 9;

    using var udp = new UdpClient { EnableBroadcast = true };
    for (var i = 0; i < 3; i++)
    {
        await udp.SendAsync(packet, packet.Length, broadcastIp, wolPort);
        await Task.Delay(80, ctx.RequestAborted);
    }

    return Results.Json(new { success = true, message = "Relay에서 WoL 매직 패킷을 전송했습니다." }, ProtocolJson.Options);
});

app.Map("/ws/agent", async (HttpContext ctx) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest)
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
    await using var peer = new WebSocketRelayPeer(socket);
    string? registeredDeviceId = null;

    try
    {
        await foreach (var envelope in peer.ReadEnvelopesAsync(ctx.RequestAborted))
        {
            if (envelope.Type == RelayMessageTypes.RegisterAgent &&
                !string.IsNullOrWhiteSpace(envelope.DeviceId) &&
                !string.IsNullOrWhiteSpace(envelope.AuthToken))
            {
                registeredDeviceId = envelope.DeviceId.Trim();
                await hub.RegisterAgentAsync(registeredDeviceId, envelope.AuthToken, peer, ctx.RequestAborted);
                continue;
            }

            if (registeredDeviceId is null)
            {
                await peer.SendAsync(new RelayEnvelope(RelayMessageTypes.Error, ErrorMessage: "먼저 register_agent를 전송하세요."), ctx.RequestAborted);
                continue;
            }

            if (envelope.Type == RelayMessageTypes.Snapshot && envelope.Snapshot is not null)
            {
                await hub.ForwardSnapshotAsync(registeredDeviceId, envelope.Snapshot, ctx.RequestAborted);
            }
            else if (envelope.Type == RelayMessageTypes.CommandResult && envelope.CommandResult is not null)
            {
                await hub.ForwardCommandResultAsync(registeredDeviceId, envelope.CommandResult, ctx.RequestAborted);
            }
        }
    }
    catch (OperationCanceledException)
    {
    }
    catch (WebSocketException)
    {
    }
    finally
    {
        if (registeredDeviceId is not null)
        {
            await hub.UnregisterAgentAsync(registeredDeviceId, peer.PeerId, CancellationToken.None);
        }
    }
});

app.Map("/ws/client", async (HttpContext ctx) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest)
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
    await using var peer = new WebSocketRelayPeer(socket);
    string? subscribedDeviceId = null;

    try
    {
        await foreach (var envelope in peer.ReadEnvelopesAsync(ctx.RequestAborted))
        {
            if (envelope.Type == RelayMessageTypes.SubscribeClient &&
                !string.IsNullOrWhiteSpace(envelope.DeviceId) &&
                !string.IsNullOrWhiteSpace(envelope.AuthToken))
            {
                var ok = await hub.SubscribeClientAsync(envelope.DeviceId.Trim(), envelope.AuthToken, peer, ctx.RequestAborted);
                if (!ok)
                {
                    await peer.SendAsync(new RelayEnvelope(RelayMessageTypes.Error, ErrorMessage: "인증 토큰이 일치하지 않습니다."), ctx.RequestAborted);
                    return;
                }

                subscribedDeviceId = envelope.DeviceId.Trim();
                continue;
            }

            if (subscribedDeviceId is null)
            {
                await peer.SendAsync(new RelayEnvelope(RelayMessageTypes.Error, ErrorMessage: "먼저 subscribe_client로 인증하세요."), ctx.RequestAborted);
                continue;
            }

            if (envelope.Type == RelayMessageTypes.Command && envelope.Command is not null)
            {
                var forwarded = await hub.ForwardCommandToAgentAsync(subscribedDeviceId, envelope.Command, ctx.RequestAborted);
                if (!forwarded)
                {
                    var offlineResult = new RemoteCommandResponse(
                        CommandId: envelope.Command.CommandId,
                        Action: envelope.Command.Action,
                        Success: false,
                        Message: "PC 에이전트가 현재 오프라인 상태입니다.",
                        IsLocked: false,
                        ExecutedAtUtc: DateTimeOffset.UtcNow);
                    await peer.SendAsync(new RelayEnvelope(RelayMessageTypes.CommandResult, DeviceId: subscribedDeviceId, CommandResult: offlineResult), ctx.RequestAborted);
                }
            }
        }
    }
    catch (OperationCanceledException)
    {
    }
    catch (WebSocketException)
    {
    }
    finally
    {
        if (subscribedDeviceId is not null)
        {
            hub.UnsubscribeClient(subscribedDeviceId, peer.PeerId);
        }
    }
});

app.Run();

internal sealed class WebSocketRelayPeer : IRelayPeer
{
    private readonly WebSocket _socket;
    private readonly SemaphoreSlim _sendGate = new(1, 1);

    public WebSocketRelayPeer(WebSocket socket)
    {
        _socket = socket;
    }

    public string PeerId { get; } = Guid.NewGuid().ToString("N");
    public bool IsOpen => _socket.State == WebSocketState.Open;

    public async Task SendAsync(RelayEnvelope envelope, CancellationToken ct)
    {
        await _sendGate.WaitAsync(ct);
        try
        {
            if (_socket.State != WebSocketState.Open)
            {
                return;
            }

            var bytes = Encoding.UTF8.GetBytes(envelope.ToJson());
            await _socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    public async IAsyncEnumerable<RelayEnvelope> ReadEnvelopesAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var stream = new MemoryStream();

        while (_socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            stream.SetLength(0);
            WebSocketReceiveResult result;
            do
            {
                result = await _socket.ReceiveAsync(buffer, ct);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    yield break;
                }

                stream.Write(buffer, 0, result.Count);
                if (stream.Length > 65_536)
                {
                    yield break;
                }
            }
            while (!result.EndOfMessage);

            if (result.MessageType != WebSocketMessageType.Text)
            {
                continue;
            }

            var json = Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
            var envelope = RelayEnvelope.FromJson(json);
            if (envelope is not null)
            {
                yield return envelope;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_socket.State == WebSocketState.Open)
            {
                await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closed", CancellationToken.None);
            }
        }
        catch
        {
        }
        finally
        {
            _sendGate.Dispose();
        }
    }
}
