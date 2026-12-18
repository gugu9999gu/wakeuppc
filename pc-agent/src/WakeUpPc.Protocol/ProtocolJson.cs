using System.Text.Json;
using System.Text.Json.Serialization;

namespace WakeUpPc.Protocol;

public static class ProtocolJson
{
    public const int ProtocolVersion = 1;
    public const int DefaultAgentPort = 48720;
    public const int DefaultDiscoveryPort = 48721;
    public const int DefaultRelayPort = 48722;
    public const string DiscoveryProbeMagic = "WAKEUPPC_DISCOVER_V1";

    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };
}
