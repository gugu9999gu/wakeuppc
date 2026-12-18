using System.Text;
using WakeUpPc.Protocol;

namespace WakeUpPc.Tests;

internal static class QrPairingTests
{
    // The Android unit test QrRoundTripTest decodes this exact file with ZXing.
    private const string FixtureRelativePath = "android-app/app/src/test/resources/qr-fixtures.txt";

    public static void RunAll(bool writeFixtures)
    {
        PairingUri_IsCompactAndEscaped();
        Capacity_MatchesStandardTables();
        Matrix_HasExpectedStructure();
        TooLongInput_Throws();
        Fixtures_MatchCheckedInFile(writeFixtures);
    }

    private static PairingInfo SamplePairing(string host = "OFFICE-PC", string? relay = null) => new(
        DeviceId: "a1b2c3d4e5f6",
        HostName: host,
        MacAddress: "AA:BB:CC:DD:EE:FF",
        LanIp: "192.168.0.15",
        BroadcastIp: "192.168.0.255",
        AgentPort: 48720,
        AuthToken: "Zx9_Qw-7Lm2Np4Rs6Tu8Vy0AbCdEfGhI",
        RelayUrl: relay);

    private static void PairingUri_IsCompactAndEscaped()
    {
        AssertEx.Equal(
            "wakeuppc://pair?v=1&d=a1b2c3d4e5f6&h=OFFICE-PC&m=AABBCCDDEEFF&i=192.168.0.15&b=192.168.0.255&p=48720&t=Zx9_Qw-7Lm2Np4Rs6Tu8Vy0AbCdEfGhI",
            PairingUriCodec.Build(SamplePairing()));

        var withRelay = PairingUriCodec.Build(SamplePairing(host: "거실 PC&1", relay: "wss://relay.example.com/a?b=1"));
        AssertEx.True(withRelay.Contains("&h=%EA%B1%B0%EC%8B%A4%20PC%261&"), "host name must be percent-encoded");
        AssertEx.True(withRelay.EndsWith("&r=wss%3A%2F%2Frelay.example.com%2Fa%3Fb%3D1"), "relay url must be percent-encoded");
        AssertEx.False(PairingUriCodec.Build(SamplePairing(relay: "  ")).Contains("&r="), "empty relay must be omitted");
    }

    private static void Capacity_MatchesStandardTables()
    {
        // ISO/IEC 18004 Table 7 byte-mode capacities.
        AssertEx.Equal(14, QrCodeEncoder.GetByteCapacity(1, QrEcLevel.M));
        AssertEx.Equal(17, QrCodeEncoder.GetByteCapacity(1, QrEcLevel.L));
        AssertEx.Equal(84, QrCodeEncoder.GetByteCapacity(5, QrEcLevel.M));
        AssertEx.Equal(122, QrCodeEncoder.GetByteCapacity(7, QrEcLevel.M));
        AssertEx.Equal(213, QrCodeEncoder.GetByteCapacity(10, QrEcLevel.M));
        AssertEx.Equal(271, QrCodeEncoder.GetByteCapacity(10, QrEcLevel.L));
        AssertEx.Equal(412, QrCodeEncoder.GetByteCapacity(15, QrEcLevel.M));
        AssertEx.Equal(520, QrCodeEncoder.GetByteCapacity(15, QrEcLevel.L));
    }

    private static void Matrix_HasExpectedStructure()
    {
        var m = QrCodeEncoder.Encode(new string('a', 14)); // exactly fills version 1-M
        AssertEx.Equal(21, m.GetLength(0));
        AssertEx.Equal(21, QrCodeEncoder.Encode("").GetLength(0));
        AssertEx.Equal(25, QrCodeEncoder.Encode(new string('a', 15)).GetLength(0));
        AssertEx.Equal(77, QrCodeEncoder.Encode(new string('a', 412)).GetLength(0));
        AssertEx.Equal(77, QrCodeEncoder.Encode(new string('a', 520)).GetLength(0)); // M -> L fallback

        // Finder pattern rows at the top-left corner, then the dark module.
        AssertEx.Equal("1111111", Row(m, 0, 0, 7));
        AssertEx.Equal("1000001", Row(m, 1, 0, 7));
        AssertEx.Equal("1011101", Row(m, 2, 0, 7));
        AssertEx.Equal("1111111", Row(m, 0, 14, 7));
        AssertEx.Equal("1111111", Row(m, 20, 0, 7));
        AssertEx.True(m[13, 8], "dark module");
    }

    private static void TooLongInput_Throws() =>
        AssertEx.Throws<ArgumentException>(() => QrCodeEncoder.Encode(new string('a', 521)));

    private static void Fixtures_MatchCheckedInFile(bool writeFixtures)
    {
        string[] texts =
        [
            PairingUriCodec.Build(SamplePairing()),
            PairingUriCodec.Build(SamplePairing(host: "거실 PC&1", relay: "wss://relay.example.com:8443/home?room=1")),
            "WAKEUPPC",                 // version 1
            new string('k', 106),       // version 6-M, largest without version info
            new string('v', 107),       // version 7-M, first with version info
            new string('x', 412),       // version 15-M, 10 interleaved blocks
            new string('L', 520)        // version 15-L fallback
        ];

        var sb = new StringBuilder();
        foreach (var text in texts)
        {
            var m = QrCodeEncoder.Encode(text);
            var size = m.GetLength(0);
            sb.Append(text).Append('\n').Append(size).Append('\n');
            for (var y = 0; y < size; y++)
            {
                sb.Append(Row(m, y, 0, size)).Append('\n');
            }
        }

        var path = Path.Combine(FindRepoRoot(), FixtureRelativePath);
        if (writeFixtures)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine($"QR fixtures written: {path}");
            return;
        }

        AssertEx.True(File.Exists(path), $"Missing {FixtureRelativePath}. Run the tests once with --write-qr-fixtures.");
        AssertEx.True(
            File.ReadAllText(path).Replace("\r\n", "\n") == sb.ToString(),
            $"{FixtureRelativePath} no longer matches QrCodeEncoder output. Re-run with --write-qr-fixtures and re-run the Android tests.");
    }

    private static string Row(bool[,] m, int y, int x, int count)
    {
        var chars = new char[count];
        for (var i = 0; i < count; i++)
        {
            chars[i] = m[y, x + i] ? '1' : '0';
        }

        return new string(chars);
    }

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "android-app")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Repository root (android-app folder) not found.");
    }
}
