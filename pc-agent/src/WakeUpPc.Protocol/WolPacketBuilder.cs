using System.Globalization;
using System.Text.RegularExpressions;

namespace WakeUpPc.Protocol;

public static partial class WolPacketBuilder
{
    public const int MagicPacketLength = 102;
    private const int HeaderLength = 6;
    private const int MacByteLength = 6;
    private const int MacRepetitions = 16;

    [GeneratedRegex("^[0-9A-Fa-f]{12}$")]
    private static partial Regex CompactMacRegex();

    public static bool TryParseMacBytes(string? macAddress, out byte[] macBytes)
    {
        macBytes = Array.Empty<byte>();
        if (string.IsNullOrWhiteSpace(macAddress))
        {
            return false;
        }

        var cleaned = macAddress.Trim()
            .Replace(":", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace(".", string.Empty, StringComparison.Ordinal);

        if (!CompactMacRegex().IsMatch(cleaned))
        {
            return false;
        }

        var parsed = new byte[MacByteLength];
        for (var i = 0; i < MacByteLength; i++)
        {
            parsed[i] = byte.Parse(cleaned.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        macBytes = parsed;
        return true;
    }

    public static string NormalizeMacAddress(string macAddress)
    {
        if (!TryParseMacBytes(macAddress, out var bytes))
        {
            throw new ArgumentException($"Invalid MAC address format: '{macAddress}'", nameof(macAddress));
        }

        return string.Join(":", bytes.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
    }

    public static byte[] BuildMagicPacket(string macAddress)
    {
        if (!TryParseMacBytes(macAddress, out var macBytes))
        {
            throw new ArgumentException($"Invalid MAC address format: '{macAddress}'", nameof(macAddress));
        }

        var packet = new byte[MagicPacketLength];
        Array.Fill(packet, (byte)0xFF, 0, HeaderLength);

        for (var i = 0; i < MacRepetitions; i++)
        {
            Buffer.BlockCopy(macBytes, 0, packet, HeaderLength + (i * MacByteLength), MacByteLength);
        }

        return packet;
    }
}
