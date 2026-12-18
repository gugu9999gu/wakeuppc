using System.Globalization;
using System.Text;

namespace WakeUpPc.Protocol;

/// <summary>
/// Compact QR-friendly pairing link:
/// wakeuppc://pair?v=1&amp;d=deviceId&amp;h=hostName&amp;m=mac&amp;i=lanIp&amp;b=broadcastIp&amp;p=agentPort&amp;t=authToken[&amp;r=relayUrl]
/// The Android app parses it in PairingCodeParser.kt (which also still accepts the PairingInfo JSON).
/// </summary>
public static class PairingUriCodec
{
    public const string Prefix = "wakeuppc://pair?";

    public static string Build(PairingInfo info)
    {
        var sb = new StringBuilder(Prefix).Append("v=1");
        Append(sb, 'd', info.DeviceId);
        Append(sb, 'h', info.HostName);
        Append(sb, 'm', info.MacAddress.Replace(":", "").Replace("-", "")); // 12 hex digits keep the QR small
        Append(sb, 'i', info.LanIp);
        Append(sb, 'b', info.BroadcastIp);
        Append(sb, 'p', info.AgentPort.ToString(CultureInfo.InvariantCulture));
        Append(sb, 't', info.AuthToken);
        if (!string.IsNullOrWhiteSpace(info.RelayUrl))
        {
            Append(sb, 'r', info.RelayUrl.Trim());
        }

        return sb.ToString();
    }

    private static void Append(StringBuilder sb, char key, string value) =>
        sb.Append('&').Append(key).Append('=').Append(Uri.EscapeDataString(value));
}
