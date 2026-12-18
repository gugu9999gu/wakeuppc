namespace WakeUpPc.Protocol;

public static class RemoteCommandActions
{
    public const string LockWorkstation = "lock";
    public const string Ping = "ping";
}

public sealed record RemoteCommandRequest(
    string CommandId,
    string Action,
    DateTimeOffset RequestedAtUtc
);

public sealed record RemoteCommandResponse(
    string CommandId,
    string Action,
    bool Success,
    string Message,
    bool IsLocked,
    DateTimeOffset ExecutedAtUtc
);

public sealed record PairingInfo(
    string DeviceId,
    string HostName,
    string MacAddress,
    string LanIp,
    string BroadcastIp,
    int AgentPort,
    string AuthToken,
    string? RelayUrl
);

public sealed record DiscoveryAnnouncement(
    string DeviceId,
    string HostName,
    string MacAddress,
    string LanIp,
    string BroadcastIp,
    int AgentPort,
    int ProtocolVersion
);
