using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using WakeUpPc.Protocol;

namespace WakeUpPc.Agent.Monitoring;

public sealed record NetworkEndpointSummary(
    string InterfaceName,
    string MacAddress,
    string LanIp,
    string BroadcastIp
);

public static class NetworkInterfaceInspector
{
    public static NetworkEndpointSummary DetectPrimaryNetwork()
    {
        var candidates = new List<(int Score, NetworkEndpointSummary Summary)>();

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }

            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            {
                continue;
            }

            var macRaw = nic.GetPhysicalAddress().GetAddressBytes();
            if (macRaw.Length != 6)
            {
                continue;
            }

            var props = nic.GetIPProperties();
            var ipv4Info = props.UnicastAddresses
                .FirstOrDefault(addr =>
                    addr.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(addr.Address));

            if (ipv4Info is null)
            {
                continue;
            }

            var mac = WolPacketBuilder.NormalizeMacAddress(Convert.ToHexString(macRaw));
            var lanIp = ipv4Info.Address.ToString();
            var broadcastIp = ComputeBroadcastAddress(ipv4Info.Address, ipv4Info.IPv4Mask);

            var score = ScoreInterface(nic, props);
            candidates.Add((score, new NetworkEndpointSummary(nic.Name, mac, lanIp, broadcastIp)));
        }

        if (candidates.Count == 0)
        {
            return new NetworkEndpointSummary("Unknown", "00:00:00:00:00:00", "127.0.0.1", "255.255.255.255");
        }

        return candidates.OrderByDescending(c => c.Score).First().Summary;
    }

    private static int ScoreInterface(NetworkInterface nic, IPInterfaceProperties props)
    {
        var score = 0;
        if (props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
        {
            score += 50;
        }

        if (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
        {
            score += 30; // Wired Ethernet is most reliable for Wake-on-LAN.
        }
        else if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
        {
            score += 20;
        }

        var desc = $"{nic.Name} {nic.Description}".ToLowerInvariant();
        if (desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("hyper-v") || desc.Contains("vethernet") || desc.Contains("wsl"))
        {
            score -= 40;
        }

        return score;
    }

    public static string ComputeBroadcastAddress(IPAddress address, IPAddress? subnetMask)
    {
        if (subnetMask is null)
        {
            return "255.255.255.255";
        }

        var ipBytes = address.GetAddressBytes();
        var maskBytes = subnetMask.GetAddressBytes();
        if (ipBytes.Length != 4 || maskBytes.Length != 4)
        {
            return "255.255.255.255";
        }

        var broadcast = new byte[4];
        for (var i = 0; i < 4; i++)
        {
            broadcast[i] = (byte)(ipBytes[i] | ~maskBytes[i]);
        }

        return new IPAddress(broadcast).ToString();
    }
}
