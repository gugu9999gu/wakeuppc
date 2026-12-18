using System.Collections.Concurrent;
using WakeUpPc.Protocol;

namespace WakeUpPc.Relay;

public interface IRelayPeer : IAsyncDisposable
{
    string PeerId { get; }
    bool IsOpen { get; }
    Task SendAsync(RelayEnvelope envelope, CancellationToken ct);
}

internal sealed record SubscribedClientEntry(IRelayPeer Peer, string ProvidedToken);

internal sealed class DeviceChannel
{
    public object Gate { get; } = new();
    public string? AuthToken { get; set; }
    public IRelayPeer? Agent { get; set; }
    public ActivitySnapshot? LastSnapshot { get; set; }
    public ConcurrentDictionary<string, SubscribedClientEntry> Clients { get; } = new();
}

/// <summary>
/// Routes authenticated ActivitySnapshots from PC Agents to subscribed external Mobile Clients
/// and forwards RemoteCommands (e.g. LockWorkstation) back to the matching PC Agent.
/// </summary>
public sealed class RelayHub
{
    private readonly ConcurrentDictionary<string, DeviceChannel> _channels = new(StringComparer.Ordinal);

    public async Task RegisterAgentAsync(string deviceId, string authToken, IRelayPeer agentPeer, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(deviceId) || string.IsNullOrWhiteSpace(authToken))
        {
            await agentPeer.SendAsync(new RelayEnvelope(RelayMessageTypes.Error, ErrorMessage: "deviceId와 authToken이 필요합니다."), ct);
            return;
        }

        var normalizedId = deviceId.Trim();
        var normalizedToken = authToken.Trim();
        var channel = _channels.GetOrAdd(normalizedId, _ => new DeviceChannel());

        IRelayPeer? previousAgent;
        var authorizedClients = new List<IRelayPeer>();
        var evictedClients = new List<IRelayPeer>();

        lock (channel.Gate)
        {
            previousAgent = channel.Agent;
            channel.AuthToken = normalizedToken;
            channel.Agent = agentPeer;

            foreach (var (peerId, entry) in channel.Clients.ToArray())
            {
                if (TokenAuthenticator.VerifyToken(entry.ProvidedToken, normalizedToken))
                {
                    authorizedClients.Add(entry.Peer);
                }
                else
                {
                    channel.Clients.TryRemove(peerId, out _);
                    evictedClients.Add(entry.Peer);
                }
            }
        }

        if (previousAgent is not null && previousAgent.PeerId != agentPeer.PeerId)
        {
            await previousAgent.DisposeAsync();
        }

        foreach (var evicted in evictedClients)
        {
            try
            {
                await evicted.SendAsync(new RelayEnvelope(RelayMessageTypes.Error, ErrorMessage: "인증 토큰이 일치하지 않습니다."), ct);
            }
            catch
            {
            }
            await evicted.DisposeAsync();
        }

        await agentPeer.SendAsync(new RelayEnvelope(RelayMessageTypes.Registered, DeviceId: normalizedId, AgentOnline: true), ct);

        var presence = new RelayEnvelope(RelayMessageTypes.AgentPresence, DeviceId: normalizedId, AgentOnline: true);
        await BroadcastToClientsAsync(channel, authorizedClients, presence, ct);
    }

    public async Task UnregisterAgentAsync(string deviceId, string peerId, CancellationToken ct)
    {
        if (!_channels.TryGetValue(deviceId, out var channel))
        {
            return;
        }

        List<IRelayPeer> clientsToNotify;
        lock (channel.Gate)
        {
            if (channel.Agent?.PeerId != peerId)
            {
                return;
            }

            channel.Agent = null;
            clientsToNotify = channel.Clients.Values.Select(c => c.Peer).ToList();
        }

        var presence = new RelayEnvelope(RelayMessageTypes.AgentPresence, DeviceId: deviceId, AgentOnline: false);
        await BroadcastToClientsAsync(channel, clientsToNotify, presence, ct);
    }

    public async Task<bool> SubscribeClientAsync(string deviceId, string authToken, IRelayPeer clientPeer, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(deviceId) || string.IsNullOrWhiteSpace(authToken))
        {
            await clientPeer.SendAsync(new RelayEnvelope(RelayMessageTypes.Error, ErrorMessage: "인증 정보가 비어 있습니다."), ct);
            return false;
        }

        var normalizedId = deviceId.Trim();
        var normalizedToken = authToken.Trim();
        var channel = _channels.GetOrAdd(normalizedId, _ => new DeviceChannel());

        bool online;
        ActivitySnapshot? cachedSnapshot;

        lock (channel.Gate)
        {
            if (!string.IsNullOrEmpty(channel.AuthToken) &&
                !TokenAuthenticator.VerifyToken(normalizedToken, channel.AuthToken))
            {
                return false;
            }

            channel.Clients[clientPeer.PeerId] = new SubscribedClientEntry(clientPeer, normalizedToken);
            online = channel.Agent is { IsOpen: true };
            cachedSnapshot = channel.LastSnapshot;
        }

        await clientPeer.SendAsync(new RelayEnvelope(RelayMessageTypes.Subscribed, DeviceId: normalizedId, AgentOnline: online), ct);

        if (online && cachedSnapshot is not null)
        {
            await clientPeer.SendAsync(new RelayEnvelope(RelayMessageTypes.Snapshot, DeviceId: normalizedId, Snapshot: cachedSnapshot), ct);
        }

        return true;
    }

    public void UnsubscribeClient(string deviceId, string peerId)
    {
        if (_channels.TryGetValue(deviceId, out var channel))
        {
            channel.Clients.TryRemove(peerId, out _);
        }
    }

    public async Task ForwardSnapshotAsync(string deviceId, ActivitySnapshot snapshot, CancellationToken ct)
    {
        if (!_channels.TryGetValue(deviceId, out var channel))
        {
            return;
        }

        List<IRelayPeer> clients;
        lock (channel.Gate)
        {
            channel.LastSnapshot = snapshot;
            clients = channel.Clients.Values
                .Where(c => TokenAuthenticator.VerifyToken(c.ProvidedToken, channel.AuthToken))
                .Select(c => c.Peer)
                .ToList();
        }

        var envelope = new RelayEnvelope(RelayMessageTypes.Snapshot, DeviceId: deviceId, Snapshot: snapshot);
        await BroadcastToClientsAsync(channel, clients, envelope, ct);
    }

    public async Task ForwardCommandResultAsync(string deviceId, RemoteCommandResponse result, CancellationToken ct)
    {
        if (!_channels.TryGetValue(deviceId, out var channel))
        {
            return;
        }

        List<IRelayPeer> clients;
        lock (channel.Gate)
        {
            clients = channel.Clients.Values
                .Where(c => TokenAuthenticator.VerifyToken(c.ProvidedToken, channel.AuthToken))
                .Select(c => c.Peer)
                .ToList();
        }

        var envelope = new RelayEnvelope(RelayMessageTypes.CommandResult, DeviceId: deviceId, CommandResult: result);
        await BroadcastToClientsAsync(channel, clients, envelope, ct);
    }

    public async Task<bool> ForwardCommandToAgentAsync(string deviceId, RemoteCommandRequest command, CancellationToken ct)
    {
        if (!_channels.TryGetValue(deviceId, out var channel))
        {
            return false;
        }

        IRelayPeer? agent;
        lock (channel.Gate)
        {
            agent = channel.Agent;
        }

        if (agent is null || !agent.IsOpen)
        {
            return false;
        }

        var envelope = new RelayEnvelope(RelayMessageTypes.Command, DeviceId: deviceId, Command: command);
        await agent.SendAsync(envelope, ct);
        return true;
    }

    public bool VerifyDeviceToken(string deviceId, string? providedToken)
    {
        if (!_channels.TryGetValue(deviceId, out var channel))
        {
            return false;
        }

        lock (channel.Gate)
        {
            return TokenAuthenticator.VerifyToken(providedToken, channel.AuthToken);
        }
    }

    private static async Task BroadcastToClientsAsync(
        DeviceChannel channel,
        List<IRelayPeer> clients,
        RelayEnvelope envelope,
        CancellationToken ct)
    {
        foreach (var client in clients)
        {
            if (!client.IsOpen)
            {
                channel.Clients.TryRemove(client.PeerId, out _);
                continue;
            }

            try
            {
                await client.SendAsync(envelope, ct);
            }
            catch
            {
                channel.Clients.TryRemove(client.PeerId, out _);
            }
        }
    }
}
