using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using WakeUpPc.Agent.Config;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Server;

public sealed class AgentWebHost : IAsyncDisposable
{
    private readonly Func<AgentSettings> _settingsAccessor;
    private readonly ActivityBroadcaster _broadcaster;
    private readonly RemoteCommandExecutor _commandExecutor;
    private WebApplication? _app;

    public AgentWebHost(
        Func<AgentSettings> settingsAccessor,
        ActivityBroadcaster broadcaster,
        RemoteCommandExecutor commandExecutor)
    {
        _settingsAccessor = settingsAccessor;
        _broadcaster = broadcaster;
        _commandExecutor = commandExecutor;
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        var settings = _settingsAccessor();
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Any, settings.Port);
        });

        var app = builder.Build();
        app.UseWebSockets(new WebSocketOptions
        {
            KeepAliveInterval = TimeSpan.FromSeconds(20)
        });

        app.MapGet("/api/health", () =>
        {
            var current = _settingsAccessor();
            return Results.Json(new
            {
                status = "ok",
                deviceId = current.DeviceId,
                hostName = current.EffectiveHostName,
                protocolVersion = ProtocolJson.ProtocolVersion
            }, ProtocolJson.Options);
        });

        app.MapGet("/api/status", (HttpContext ctx) =>
        {
            if (!IsAuthorized(ctx))
            {
                return Results.Unauthorized();
            }

            var snapshot = _broadcaster.CaptureCurrentSnapshot(sampleHardwareIfDue: true);
            return Results.Json(snapshot, ProtocolJson.Options);
        });

        app.MapPost("/api/commands/lock", async (HttpContext ctx) =>
        {
            if (!IsAuthorized(ctx))
            {
                return Results.Unauthorized();
            }

            RemoteCommandRequest? request = null;
            if (ctx.Request.ContentLength is > 0)
            {
                try
                {
                    request = await JsonSerializer.DeserializeAsync<RemoteCommandRequest>(
                        ctx.Request.Body, ProtocolJson.Options, ctx.RequestAborted);
                }
                catch
                {
                    // Use default lock request when body is empty or minimal.
                }
            }

            var effectiveRequest = new RemoteCommandRequest(
                CommandId: request?.CommandId ?? Guid.NewGuid().ToString("N")[..8],
                Action: RemoteCommandActions.LockWorkstation,
                RequestedAtUtc: request?.RequestedAtUtc ?? DateTimeOffset.UtcNow);

            var response = _commandExecutor.Execute(effectiveRequest);
            _broadcaster.NotifyStateChanged();
            return Results.Json(response, ProtocolJson.Options);
        });

        app.Map("/ws/activity", HandleWebSocketAsync);

        await app.StartAsync(ct).ConfigureAwait(false);
        _app = app;
    }

    private async Task HandleWebSocketAsync(HttpContext ctx)
    {
        if (!ctx.WebSockets.IsWebSocketRequest)
        {
            ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        if (!IsAuthorized(ctx))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        using var socket = await ctx.WebSockets.AcceptWebSocketAsync().ConfigureAwait(false);
        var clientId = _broadcaster.AddLanClient(socket);

        try
        {
            var initialSnapshot = _broadcaster.CaptureCurrentSnapshot(sampleHardwareIfDue: true);
            var initialEnvelope = new RelayEnvelope(
                Type: RelayMessageTypes.Snapshot,
                DeviceId: initialSnapshot.DeviceId,
                Snapshot: initialSnapshot);

            await SendEnvelopeAsync(socket, initialEnvelope, ctx.RequestAborted).ConfigureAwait(false);
            await ReceiveCommandsLoopAsync(socket, ctx.RequestAborted).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException)
        {
        }
        finally
        {
            _broadcaster.RemoveLanClient(clientId);
        }
    }

    private async Task ReceiveCommandsLoopAsync(WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var messageStream = new MemoryStream();

        while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            messageStream.SetLength(0);
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(buffer, ct).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None).ConfigureAwait(false);
                    return;
                }

                messageStream.Write(buffer, 0, result.Count);
                if (messageStream.Length > 32_768)
                {
                    return;
                }
            }
            while (!result.EndOfMessage);

            if (result.MessageType != WebSocketMessageType.Text)
            {
                continue;
            }

            var text = Encoding.UTF8.GetString(messageStream.GetBuffer(), 0, (int)messageStream.Length);
            var envelope = RelayEnvelope.FromJson(text);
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

            await SendEnvelopeAsync(socket, reply, ct).ConfigureAwait(false);
        }
    }

    private static Task SendEnvelopeAsync(WebSocket socket, RelayEnvelope envelope, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(envelope.ToJson());
        return socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
    }

    private bool IsAuthorized(HttpContext ctx)
    {
        var expected = _settingsAccessor().AuthToken;
        var bearer = TokenAuthenticator.ExtractBearerToken(ctx.Request.Headers.Authorization);
        if (TokenAuthenticator.VerifyToken(bearer, expected))
        {
            return true;
        }

        var queryToken = ctx.Request.Query["token"].ToString();
        return TokenAuthenticator.VerifyToken(queryToken, expected);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync().ConfigureAwait(false);
            await _app.DisposeAsync().ConfigureAwait(false);
            _app = null;
        }
    }
}
