using WakeUpPc.Protocol;

namespace WakeUpPc.Tests;

public static class WolPacketBuilderTests
{
    public static void RunAll()
    {
        NormalizeMacAddress_ValidInputs_ReturnsColonUppercase();
        BuildMagicPacket_InvalidMac_ThrowsArgumentException();
        BuildMagicPacket_ValidMac_ProducesStandard102ByteMagicPacket();
        TokenAuthenticator_VerifiesMatchingAndRejectsTamperedTokens();
    }

    private static void NormalizeMacAddress_ValidInputs_ReturnsColonUppercase()
    {
        AssertEx.Equal("AA:BB:CC:DD:EE:FF", WolPacketBuilder.NormalizeMacAddress("AA:BB:CC:DD:EE:FF"));
        AssertEx.Equal("AA:BB:CC:DD:EE:FF", WolPacketBuilder.NormalizeMacAddress("aa-bb-cc-dd-ee-ff"));
        AssertEx.Equal("AA:BB:CC:DD:EE:FF", WolPacketBuilder.NormalizeMacAddress("aabbccddeeff"));
        AssertEx.Equal("AA:BB:CC:DD:EE:FF", WolPacketBuilder.NormalizeMacAddress("aa.bb.cc.dd.ee.ff"));
    }

    private static void BuildMagicPacket_InvalidMac_ThrowsArgumentException()
    {
        foreach (var invalid in new[] { "", "AA:BB:CC", "GG:BB:CC:DD:EE:FF", "AA:BB:CC:DD:EE:FF:00" })
        {
            AssertEx.Throws<ArgumentException>(() => WolPacketBuilder.BuildMagicPacket(invalid));
        }
    }

    private static void BuildMagicPacket_ValidMac_ProducesStandard102ByteMagicPacket()
    {
        var packet = WolPacketBuilder.BuildMagicPacket("10:20:30:40:50:60");
        AssertEx.Equal(102, packet.Length);

        for (var i = 0; i < 6; i++)
        {
            AssertEx.Equal((byte)0xFF, packet[i]);
        }

        byte[] expectedMac = [0x10, 0x20, 0x30, 0x40, 0x50, 0x60];
        for (var rep = 0; rep < 16; rep++)
        {
            var slice = packet.AsSpan(6 + (rep * 6), 6).ToArray();
            AssertEx.SequenceEqual(expectedMac, slice);
        }
    }

    private static void TokenAuthenticator_VerifiesMatchingAndRejectsTamperedTokens()
    {
        var token = TokenAuthenticator.GenerateSecureToken();
        AssertEx.True(token.Length >= 32, "Token length should be >= 32");
        AssertEx.True(TokenAuthenticator.VerifyToken(token, token));
        AssertEx.False(TokenAuthenticator.VerifyToken(token + "x", token));
        AssertEx.False(TokenAuthenticator.VerifyToken(string.Empty, token));
        AssertEx.Equal(token, TokenAuthenticator.ExtractBearerToken($"Bearer {token}"));
        AssertEx.Null(TokenAuthenticator.ExtractBearerToken("Basic abc"));
    }
}
