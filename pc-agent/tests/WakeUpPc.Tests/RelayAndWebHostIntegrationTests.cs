using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using WakeUpPc.Agent.Config;
using WakeUpPc.Agent.Monitoring;
using WakeUpPc.Agent.Server;
using WakeUpPc.Protocol;
using WakeUpPc.Relay;

namespace WakeUpPc.Tests;

internal sealed class FakeRelayPeer : IRelayPeer
{
    public string PeerId { get; } = Guid.NewGuid().ToString("N");
    public bool IsOpen { get; private set; } = true;
    public List<RelayEnvelope> Sent { get; } = new();

    public Task SendAsync(RelayEnvelope envelope, CancellationToken ct)
    {
        Sent.Add(envelope);
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        IsOpen = false;
        return ValueTask.CompletedTask;
    }
}

public static class RelayAndWebHostIntegrationTests
{
    public static async Task RunAllAsync()
    {
        await RelayHub_EvictsUnauthorizedPreConnectedClient_AndRoutesValidSnapshotAndCommands();
        await AgentWebHost_EnforcesAuthAndStreamsActivityAndExecutesLockOverHttpAndWebSocket();
    }

    private static async Task RelayHub_EvictsUnauthorizedPreConnectedClient_AndRoutesValidSnapshotAndCommands()
    {
        var hub = new RelayHub();
        await using var attacker = new FakeRelayPeer();
        await using var ownerClient = new FakeRelayPeer();
        await using var agent = new FakeRelayPeer();

        AssertEx.True(await hub.SubscribeClientAsync("pc-01", "wrong-token", attacker, CancellationToken.None));
        AssertEx.True(await hub.SubscribeClientAsync("pc-01", "secret-token-123", ownerClient, CancellationToken.None));

        await hub.RegisterAgentAsync("pc-01", "secret-token-123", agent, CancellationToken.None);
        AssertEx.False(attacker.IsOpen, "Unauthorized pre-connected client must be evicted.");
        AssertEx.True(ownerClient.IsOpen, "Authorized client must remain connected.");

        var snapshot = new ActivitySnapshot(
            "pc-01", "DESK", DateTimeOffset.UtcNow, false, false, 0,
            true, false, false, true, 12, 0, 0, 4,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
            "mouse+keyboard", true, null, 100);

        await hub.ForwardSnapshotAsync("pc-01", snapshot, CancellationToken.None);

        AssertEx.True(ownerClient.Sent.Any(e => e.Type == RelayMessageTypes.Snapshot && e.Snapshot?.SummaryStatus == "mouse+keyboard"));
        AssertEx.False(attacker.Sent.Any(e => e.Type == RelayMessageTypes.Snapshot));

        var lockCmd = new RemoteCommandRequest("c1", RemoteCommandActions.LockWorkstation, DateTimeOffset.UtcNow);
        AssertEx.True(await hub.ForwardCommandToAgentAsync("pc-01", lockCmd, CancellationToken.None));
        AssertEx.True(agent.Sent.Any(e => e.Type == RelayMessageTypes.Command && e.Command?.Action == RemoteCommandActions.LockWorkstation));
    }

    private static async Task AgentWebHost_EnforcesAuthAndStreamsActivityAndExecutesLockOverHttpAndWebSocket()
    {
        var port = FindFreeTcpPort();
        var settings = new AgentSettings
        {
            DeviceId = "test-pc",
            HostNameOverride = "TEST-HOST",
            Port = port,
            AuthToken = "unit-test-token-999",
            HardwareMonitoringEnabled = false
        };

        var lockCalled = false;
        var tracker = new ActivityStateTracker(settings.DeviceId, settings.EffectiveHostName, hardwareMonitoringEnabled: false);
        using var lockWatcher = new SessionLockWatcher(tracker, () => { lockCalled = true; return true; });
        var sampler = new LightweightHardwareSampler();
        await using var broadcaster = new ActivityBroadcaster(tracker, sampler);
        var executor = new RemoteCommandExecutor(lockWatcher, tracker);
        await using var webHost = new AgentWebHost(() => settings, broadcaster, executor);

        await webHost.StartAsync();
        broadcaster.Start();

        using var handler = new HttpClientHandler { UseProxy = false };
        using var http = new HttpClient(handler) { BaseAddress = new Uri($"http://127.0.0.1:{port}") };

        var healthRes = await http.GetAsync("/api/health");
        AssertEx.Equal(HttpStatusCode.OK, healthRes.StatusCode, await healthRes.Content.ReadAsStringAsync());

        var unauthStatus = await http.GetAsync("/api/status");
        AssertEx.Equal(HttpStatusCode.Unauthorized, unauthStatus.StatusCode, await unauthStatus.Content.ReadAsStringAsync());

        var unauthLock = await http.PostAsync("/api/commands/lock", null);
        AssertEx.Equal(HttpStatusCode.Unauthorized, unauthLock.StatusCode);
        AssertEx.False(lockCalled);

        using var ws = new ClientWebSocket();
        ws.Options.Proxy = null;
        ws.Options.SetRequestHeader("Authorization", $"Bearer {settings.AuthToken}");
        await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/ws/activity"), CancellationToken.None);

        var initial = await ReceiveEnvelopeAsync(ws);
        AssertEx.Equal(RelayMessageTypes.Snapshot, initial?.Type);
        AssertEx.Equal("TEST-HOST", initial?.Snapshot?.HostName);

        var cmdEnvelope = new RelayEnvelope(
            Type: RelayMessageTypes.Command,
            DeviceId: settings.DeviceId,
            Command: new RemoteCommandRequest("ws-lock-1", RemoteCommandActions.LockWorkstation, DateTimeOffset.UtcNow));
        var cmdBytes = Encoding.UTF8.GetBytes(cmdEnvelope.ToJson());
        await ws.SendAsync(cmdBytes, WebSocketMessageType.Text, true, CancellationToken.None);

        RelayEnvelope? commandReply = null;
        for (var i = 0; i < 4; i++)
        {
            var msg = await ReceiveEnvelopeAsync(ws);
            if (msg?.Type == RelayMessageTypes.CommandResult)
            {
                commandReply = msg;
                break;
            }
        }

        AssertEx.NotNull(commandReply);
        AssertEx.True(commandReply!.CommandResult!.Success);
        AssertEx.True(commandReply.CommandResult.IsLocked);
        AssertEx.True(lockCalled);

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/status");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.AuthToken);
        var statusRes = await http.SendAsync(req);
        AssertEx.Equal(HttpStatusCode.OK, statusRes.StatusCode);
        var snapJson = await statusRes.Content.ReadAsStringAsync();
        var snap = JsonSerializer.Deserialize<ActivitySnapshot>(snapJson, ProtocolJson.Options);
        AssertEx.True(snap?.IsLocked == true);
    }

    private static async Task<RelayEnvelope?> ReceiveEnvelopeAsync(ClientWebSocket ws)
    {
        var buffer = new byte[8192];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var result = await ws.ReceiveAsync(buffer, cts.Token);
        var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
        return RelayEnvelope.FromJson(json);
    }

    private static int FindFreeTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
