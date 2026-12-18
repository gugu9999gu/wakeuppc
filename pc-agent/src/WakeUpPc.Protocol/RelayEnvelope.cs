using System.Text.Json;

namespace WakeUpPc.Protocol;

public static class RelayMessageTypes
{
    public const string RegisterAgent = "register_agent";
    public const string SubscribeClient = "subscribe_client";
    public const string Registered = "registered";
    public const string Subscribed = "subscribed";
    public const string AgentPresence = "agent_presence";
    public const string Snapshot = "snapshot";
    public const string Command = "command";
    public const string CommandResult = "command_result";
    public const string Error = "error";
    public const string Heartbeat = "heartbeat";
}

public sealed record RelayEnvelope(
    string Type,
    string? DeviceId = null,
    string? AuthToken = null,
    bool? AgentOnline = null,
    string? ErrorMessage = null,
    ActivitySnapshot? Snapshot = null,
    RemoteCommandRequest? Command = null,
    RemoteCommandResponse? CommandResult = null
)
{
    public string ToJson() => JsonSerializer.Serialize(this, ProtocolJson.Options);

    public static RelayEnvelope? FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        return JsonSerializer.Deserialize<RelayEnvelope>(json, ProtocolJson.Options);
    }
}

public sealed record RelayWolRequest(
    string DeviceId,
    string MacAddress,
    string? BroadcastIp,
    int Port = 9
);
