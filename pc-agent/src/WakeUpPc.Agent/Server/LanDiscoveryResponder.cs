using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using WakeUpPc.Agent.Config;
using WakeUpPc.Agent.Monitoring;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Server;

/// <summary>
/// Responds to LAN UDP discovery broadcasts with host/MAC/IP/port metadata.
/// Security: NEVER broadcasts AuthToken over LAN discovery.
/// </summary>
public sealed class LanDiscoveryResponder : IAsyncDisposable
{
    private readonly Func<AgentSettings> _settingsAccessor;
    private readonly CancellationTokenSource _cts = new();
    private UdpClient? _udpClient;
    private Task? _listenTask;

    public LanDiscoveryResponder(Func<AgentSettings> settingsAccessor)
    {
        _settingsAccessor = settingsAccessor;
    }

    public void Start()
    {
        if (_listenTask is not null)
        {
            return;
        }

        var port = _settingsAccessor().DiscoveryPort;
        try
        {
            _udpClient = new UdpClient();
            _udpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _udpClient.Client.Bind(new IPEndPoint(IPAddress.Any, port));
            _listenTask = Task.Run(() => ListenLoopAsync(_cts.Token));
        }
        catch
        {
            // Non-fatal if another local instance already holds the discovery port.
            _udpClient?.Dispose();
            _udpClient = null;
        }
    }

    private async Task ListenLoopAsync(CancellationToken ct)
    {
        if (_udpClient is null)
        {
            return;
        }

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var received = await _udpClient.ReceiveAsync(ct).ConfigureAwait(false);
                var text = Encoding.UTF8.GetString(received.Buffer).Trim();
                if (!string.Equals(text, ProtocolJson.DiscoveryProbeMagic, StringComparison.Ordinal))
                {
                    continue;
                }

                var settings = _settingsAccessor();
                var net = NetworkInterfaceInspector.DetectPrimaryNetwork();
                var announcement = new DiscoveryAnnouncement(
                    DeviceId: settings.DeviceId,
                    HostName: settings.EffectiveHostName,
                    MacAddress: net.MacAddress,
                    LanIp: net.LanIp,
                    BroadcastIp: net.BroadcastIp,
                    AgentPort: settings.Port,
                    ProtocolVersion: ProtocolJson.ProtocolVersion);

                var payload = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(announcement, ProtocolJson.Options));
                await _udpClient.SendAsync(payload, received.RemoteEndPoint, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                // Ignore malformed datagrams.
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _udpClient?.Dispose();
        if (_listenTask is not null)
        {
            try { await _listenTask.ConfigureAwait(false); } catch { }
        }
        _cts.Dispose();
    }
}
