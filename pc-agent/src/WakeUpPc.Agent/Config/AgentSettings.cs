using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Config;

public sealed class AgentSettings
{
    public string DeviceId { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string? HostNameOverride { get; set; }
    public int Port { get; set; } = ProtocolJson.DefaultAgentPort;
    public int DiscoveryPort { get; set; } = ProtocolJson.DefaultDiscoveryPort;
    public string AuthToken { get; set; } = TokenAuthenticator.GenerateSecureToken();
    public int IdleThresholdSeconds { get; set; } = 10;
    public bool HardwareMonitoringEnabled { get; set; } = true;
    public string? RelayUrl { get; set; }
    public bool StartWithWindows { get; set; }

    public string EffectiveHostName =>
        string.IsNullOrWhiteSpace(HostNameOverride) ? Environment.MachineName : HostNameOverride.Trim();
}
