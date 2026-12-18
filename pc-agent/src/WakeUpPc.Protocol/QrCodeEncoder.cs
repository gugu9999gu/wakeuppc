using System.Text;

namespace WakeUpPc.Protocol;

public enum QrEcLevel
{
    L,
    M
}

/// <summary>
/// ISO/IEC 18004 QR Code (Model 2) encoder: Byte mode, versions 1..15, EC level L/M.
/// Returns modules as [row, column] with true = dark. The caller adds the 4-module quiet zone.
/// </summary>
public static class QrCodeEncoder
{
    public const int MinVersion = 1;
    public const int MaxVersion = 15;

    // ISO/IEC 18004 Table 9, versions 1..15 (index 0 unused).
    private static readonly int[] EccPerBlockL = [0, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22];
    private static readonly int[] EccPerBlockM = [0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24];
    private static readonly int[] BlocksL = [0, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6];
    private static readonly int[] BlocksM = [0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10];

    /// <summary>Encodes UTF-8 text at the requested level, falling back from M to L when M does not fit.</summary>
    public static bool[,] Encode(string text, QrEcLevel preferredLevel = QrEcLevel.M)
    {
        var data = Encoding.UTF8.GetBytes(text);
        if (TryPickVersion(data.Length, preferredLevel, out var version))
        {
            return Encode(data, version, preferredLevel);
        }

        if (preferredLevel == QrEcLevel.M && TryPickVersion(data.Length, QrEcLevel.L, out version))
        {
            return Encode(data, version, QrEcLevel.L);
        }

        throw new ArgumentException($"QR 코드에 담기에는 내용이 너무 깁니다 ({data.Length}바이트).", nameof(text));
    }

    public static int GetByteCapacity(int version, QrEcLevel level)
    {
        var headerBits = 4 + (version <= 9 ? 8 : 16);
        return (GetDataCodewords(version, level) * 8 - headerBits) / 8;
    }

    private static bool TryPickVersion(int byteCount, QrEcLevel level, out int version)
    {
        for (version = MinVersion; version <= MaxVersion; version++)
        {
            if (byteCount <= GetByteCapacity(version, level))
            {
                return true;
            }
        }

        return false;
    }

    private static bool[,] Encode(byte[] data, int version, QrEcLevel level)
    {
        var dataCodewords = BuildDataCodewords(data, version, level);
        var allCodewords = AddEccAndInterleave(dataCodewords, version, level);

        var size = version * 4 + 17;
        var modules = new bool[size, size];
        var isFunction = new bool[size, size];

        DrawFunctionPatterns(modules, isFunction, version, level);
        DrawCodewords(modules, isFunction, allCodewords);

        var bestMask = 0;
        var bestPenalty = int.MaxValue;
        for (var mask = 0; mask < 8; mask++)
        {
            ApplyMask(modules, isFunction, mask);
            DrawFormatBits(modules, isFunction, level, mask);
            var penalty = GetPenaltyScore(modules);
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestMask = mask;
            }

            ApplyMask(modules, isFunction, mask); // XOR again to undo
        }

        ApplyMask(modules, isFunction, bestMask);
        DrawFormatBits(modules, isFunction, level, bestMask);
        return modules;
    }

    // ---- Data stream ----

    private static byte[] BuildDataCodewords(byte[] data, int version, QrEcLevel level)
    {
        var capacityBits = GetDataCodewords(version, level) * 8;
        var bits = new List<bool>(capacityBits);
        AppendBits(bits, 0b0100, 4); // Byte mode indicator
        AppendBits(bits, data.Length, version <= 9 ? 8 : 16);
        foreach (var b in data)
        {
            AppendBits(bits, b, 8);
        }

        AppendBits(bits, 0, Math.Min(4, capacityBits - bits.Count)); // terminator
        AppendBits(bits, 0, (8 - bits.Count % 8) % 8);
        for (var pad = 0xEC; bits.Count < capacityBits; pad ^= 0xEC ^ 0x11)
        {
            AppendBits(bits, pad, 8);
        }

        var result = new byte[bits.Count / 8];
        for (var i = 0; i < bits.Count; i++)
        {
            if (bits[i])
            {
                result[i >> 3] |= (byte)(0x80 >> (i & 7));
            }
        }

        return result;
    }

    private static void AppendBits(List<bool> bits, int value, int count)
    {
        for (var i = count - 1; i >= 0; i--)
        {
            bits.Add(((value >> i) & 1) != 0);
        }
    }

    private static byte[] AddEccAndInterleave(byte[] data, int version, QrEcLevel level)
    {
        var numBlocks = (level == QrEcLevel.L ? BlocksL : BlocksM)[version];
        var blockEccLen = (level == QrEcLevel.L ? EccPerBlockL : EccPerBlockM)[version];
        var rawCodewords = GetRawDataModules(version) / 8;
        var numShortBlocks = numBlocks - rawCodewords % numBlocks;
        var shortBlockDataLen = rawCodewords / numBlocks - blockEccLen;

        var divisor = ReedSolomonDivisor(blockEccLen);
        var dataBlocks = new byte[numBlocks][];
        var eccBlocks = new byte[numBlocks][];
        for (int i = 0, offset = 0; i < numBlocks; i++)
        {
            var len = shortBlockDataLen + (i < numShortBlocks ? 0 : 1);
            dataBlocks[i] = data.AsSpan(offset, len).ToArray();
            eccBlocks[i] = ReedSolomonRemainder(dataBlocks[i], divisor);
            offset += len;
        }

        var result = new List<byte>(rawCodewords);
        for (var i = 0; i <= shortBlockDataLen; i++)
        {
            foreach (var block in dataBlocks)
            {
                if (i < block.Length)
                {
                    result.Add(block[i]);
                }
            }
        }

        for (var i = 0; i < blockEccLen; i++)
        {
            foreach (var block in eccBlocks)
            {
                result.Add(block[i]);
            }
        }

        return result.ToArray();
    }

    private static int GetDataCodewords(int version, QrEcLevel level)
    {
        if (version is < MinVersion or > MaxVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(version));
        }

        var blocks = (level == QrEcLevel.L ? BlocksL : BlocksM)[version];
        var eccPerBlock = (level == QrEcLevel.L ? EccPerBlockL : EccPerBlockM)[version];
        return GetRawDataModules(version) / 8 - blocks * eccPerBlock;
    }

    private static int GetRawDataModules(int version)
    {
        var result = (16 * version + 128) * version + 64;
        if (version >= 2)
        {
            var numAlign = version / 7 + 2;
            result -= (25 * numAlign - 10) * numAlign - 55;
            if (version >= 7)
            {
                result -= 36;
            }
        }

        return result;
    }

    // ---- Reed-Solomon over GF(2^8), primitive polynomial 0x11D ----

    private static byte[] ReedSolomonDivisor(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;
        var root = 1;
        for (var i = 0; i < degree; i++)
        {
            for (var j = 0; j < degree; j++)
            {
                result[j] = GfMultiply(result[j], root);
                if (j + 1 < degree)
                {
                    result[j] ^= result[j + 1];
                }
            }

            root = GfMultiply(root, 2);
        }

        return result;
    }

    private static byte[] ReedSolomonRemainder(byte[] data, byte[] divisor)
    {
        var result = new byte[divisor.Length];
        foreach (var b in data)
        {
            var factor = b ^ result[0];
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[^1] = 0;
            for (var i = 0; i < result.Length; i++)
            {
                result[i] ^= GfMultiply(divisor[i], factor);
            }
        }

        return result;
    }

    private static byte GfMultiply(int x, int y)
    {
        var z = 0;
        for (var i = 7; i >= 0; i--)
        {
            z = (z << 1) ^ ((z >> 7) * 0x11D);
            z ^= ((y >> i) & 1) * x;
        }

        return (byte)z;
    }

    // ---- Function patterns ----

    private static void DrawFunctionPatterns(bool[,] modules, bool[,] isFunction, int version, QrEcLevel level)
    {
        var size = modules.GetLength(0);
        for (var i = 0; i < size; i++)
        {
            SetFunction(modules, isFunction, 6, i, i % 2 == 0);
            SetFunction(modules, isFunction, i, 6, i % 2 == 0);
        }

        DrawFinder(modules, isFunction, 3, 3);
        DrawFinder(modules, isFunction, size - 4, 3);
        DrawFinder(modules, isFunction, 3, size - 4);

        var align = GetAlignmentPositions(version);
        for (var i = 0; i < align.Length; i++)
        {
            for (var j = 0; j < align.Length; j++)
            {
                var overlapsFinder = (i == 0 && j == 0) || (i == 0 && j == align.Length - 1) || (i == align.Length - 1 && j == 0);
                if (overlapsFinder)
                {
                    continue;
                }

                for (var dy = -2; dy <= 2; dy++)
                {
                    for (var dx = -2; dx <= 2; dx++)
                    {
                        SetFunction(modules, isFunction, align[i] + dx, align[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                    }
                }
            }
        }

        DrawFormatBits(modules, isFunction, level, 0); // reserves the area; real mask written later
        DrawVersionBits(modules, isFunction, version);
    }

    private static void DrawFinder(bool[,] modules, bool[,] isFunction, int cx, int cy)
    {
        var size = modules.GetLength(0);
        for (var dy = -4; dy <= 4; dy++)
        {
            for (var dx = -4; dx <= 4; dx++)
            {
                int x = cx + dx, y = cy + dy;
                if (x < 0 || x >= size || y < 0 || y >= size)
                {
                    continue;
                }

                var dist = Math.Max(Math.Abs(dx), Math.Abs(dy)); // dist 4 = separator
                SetFunction(modules, isFunction, x, y, dist != 2 && dist != 4);
            }
        }
    }

    private static int[] GetAlignmentPositions(int version)
    {
        if (version == 1)
        {
            return [];
        }

        var numAlign = version / 7 + 2;
        var step = (version * 8 + numAlign * 3 + 5) / (numAlign * 4 - 4) * 2;
        var result = new int[numAlign];
        result[0] = 6;
        for (int i = numAlign - 1, pos = version * 4 + 10; i >= 1; i--, pos -= step)
        {
            result[i] = pos;
        }

        return result;
    }

    private static void DrawFormatBits(bool[,] modules, bool[,] isFunction, QrEcLevel level, int mask)
    {
        var size = modules.GetLength(0);
        var data = ((level == QrEcLevel.L ? 1 : 0) << 3) | mask;
        var rem = data;
        for (var i = 0; i < 10; i++)
        {
            rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        }

        var bits = ((data << 10) | rem) ^ 0x5412;
        bool Bit(int i) => ((bits >> i) & 1) != 0;

        for (var i = 0; i <= 5; i++)
        {
            SetFunction(modules, isFunction, 8, i, Bit(i));
        }

        SetFunction(modules, isFunction, 8, 7, Bit(6));
        SetFunction(modules, isFunction, 8, 8, Bit(7));
        SetFunction(modules, isFunction, 7, 8, Bit(8));
        for (var i = 9; i < 15; i++)
        {
            SetFunction(modules, isFunction, 14 - i, 8, Bit(i));
        }

        for (var i = 0; i < 8; i++)
        {
            SetFunction(modules, isFunction, size - 1 - i, 8, Bit(i));
        }

        for (var i = 8; i < 15; i++)
        {
            SetFunction(modules, isFunction, 8, size - 15 + i, Bit(i));
        }

        SetFunction(modules, isFunction, 8, size - 8, true); // dark module
    }

    private static void DrawVersionBits(bool[,] modules, bool[,] isFunction, int version)
    {
        if (version < 7)
        {
            return;
        }

        var size = modules.GetLength(0);
        var rem = version;
        for (var i = 0; i < 12; i++)
        {
            rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
        }

        var bits = (version << 12) | rem;
        for (var i = 0; i < 18; i++)
        {
            var bit = ((bits >> i) & 1) != 0;
            int a = size - 11 + i % 3, b = i / 3;
            SetFunction(modules, isFunction, a, b, bit);
            SetFunction(modules, isFunction, b, a, bit);
        }
    }

    private static void SetFunction(bool[,] modules, bool[,] isFunction, int x, int y, bool dark)
    {
        modules[y, x] = dark;
        isFunction[y, x] = true;
    }

    // ---- Codeword placement, masking, penalty ----

    private static void DrawCodewords(bool[,] modules, bool[,] isFunction, byte[] codewords)
    {
        var size = modules.GetLength(0);
        var i = 0;
        for (var right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6)
            {
                right = 5;
            }

            for (var vert = 0; vert < size; vert++)
            {
                for (var j = 0; j < 2; j++)
                {
                    var x = right - j;
                    var upward = ((right + 1) & 2) == 0;
                    var y = upward ? size - 1 - vert : vert;
                    if (!isFunction[y, x] && i < codewords.Length * 8)
                    {
                        modules[y, x] = ((codewords[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                        i++;
                    }
                }
            }
        }
    }

    private static void ApplyMask(bool[,] modules, bool[,] isFunction, int mask)
    {
        var size = modules.GetLength(0);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                if (isFunction[y, x])
                {
                    continue;
                }

                var invert = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    _ => ((x + y) % 2 + x * y % 3) % 2 == 0
                };
                modules[y, x] ^= invert;
            }
        }
    }

    private static int GetPenaltyScore(bool[,] modules)
    {
        var size = modules.GetLength(0);
        var penalty = 0;
        var dark = 0;

        // N1 (runs of 5+) and N3 (1:1:3:1:1 finder-like pattern with 4 light modules on a side), rows then columns.
        for (var pass = 0; pass < 2; pass++)
        {
            for (var a = 0; a < size; a++)
            {
                var runLength = 0;
                var runColor = false;
                var window = 0; // last 11 modules as bits
                for (var b = 0; b < size; b++)
                {
                    var color = pass == 0 ? modules[a, b] : modules[b, a];
                    if (b > 0 && color == runColor)
                    {
                        runLength++;
                        if (runLength == 5)
                        {
                            penalty += 3;
                        }
                        else if (runLength > 5)
                        {
                            penalty++;
                        }
                    }
                    else
                    {
                        runColor = color;
                        runLength = 1;
                    }

                    window = ((window << 1) | (color ? 1 : 0)) & 0x7FF;
                    if (b >= 10 && (window == 0b10111010000 || window == 0b00001011101))
                    {
                        penalty += 40;
                    }
                }
            }
        }

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var color = modules[y, x];
                if (color)
                {
                    dark++;
                }

                // N2: 2x2 blocks of one color
                if (x + 1 < size && y + 1 < size && color == modules[y, x + 1] && color == modules[y + 1, x] && color == modules[y + 1, x + 1])
                {
                    penalty += 3;
                }
            }
        }

        // N4: deviation of the dark ratio from 50% in 5% steps
        var total = size * size;
        var k = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
        return penalty + k * 10;
    }
}
