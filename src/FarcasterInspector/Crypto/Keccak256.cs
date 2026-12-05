namespace FarcasterInspector.Crypto;

/// <summary>
/// Keccak-256 (variante ORIGINAL do Keccak, padding 0x01, usada pelo Ethereum).
/// ATENÇÃO: NÃO é o SHA3-256 do NIST (padding 0x06). A BCL do .NET só tem SHA3 em
/// algumas plataformas e, de qualquer forma, o Ethereum usa Keccak.
/// </summary>
public static class Keccak256
{
    private static readonly ulong[] RC =
    {
        0x0000000000000001UL, 0x0000000000008082UL, 0x800000000000808AUL, 0x8000000080008000UL,
        0x000000000000808BUL, 0x0000000080000001UL, 0x8000000080008081UL, 0x8000000000008009UL,
        0x000000000000008AUL, 0x0000000000000088UL, 0x0000000080008009UL, 0x000000008000000AUL,
        0x000000008000808BUL, 0x800000000000008BUL, 0x8000000000008089UL, 0x8000000000008003UL,
        0x8000000000008002UL, 0x8000000000000080UL, 0x000000000000800AUL, 0x800000008000000AUL,
        0x8000000080008081UL, 0x8000000000008080UL, 0x0000000080000001UL, 0x8000000080008008UL,
    };
    private static readonly int[] Rotc = { 1, 3, 6, 10, 15, 21, 28, 36, 45, 55, 2, 14, 27, 41, 56, 8, 25, 43, 62, 18, 39, 61, 20, 44 };
    private static readonly int[] Piln = { 10, 7, 11, 17, 18, 3, 5, 16, 8, 21, 24, 4, 15, 23, 19, 13, 12, 2, 20, 14, 22, 9, 6, 1 };

    private static ulong Rotl(ulong x, int n) => (x << n) | (x >> (64 - n));

    private static void Permute(ulong[] s)
    {
        var bc = new ulong[5];
        for (int round = 0; round < 24; round++)
        {
            for (int i = 0; i < 5; i++) bc[i] = s[i] ^ s[i + 5] ^ s[i + 10] ^ s[i + 15] ^ s[i + 20];
            for (int i = 0; i < 5; i++)
            {
                ulong t = bc[(i + 4) % 5] ^ Rotl(bc[(i + 1) % 5], 1);
                for (int j = 0; j < 25; j += 5) s[j + i] ^= t;
            }
            ulong tt = s[1];
            for (int i = 0; i < 24; i++)
            {
                int j = Piln[i];
                ulong b0 = s[j];
                s[j] = Rotl(tt, Rotc[i]);
                tt = b0;
            }
            for (int j = 0; j < 25; j += 5)
            {
                for (int i = 0; i < 5; i++) bc[i] = s[j + i];
                for (int i = 0; i < 5; i++) s[j + i] ^= ~bc[(i + 1) % 5] & bc[(i + 2) % 5];
            }
            s[0] ^= RC[round];
        }
    }

    public static byte[] Hash(ReadOnlySpan<byte> data)
    {
        const int rate = 136; // 1088 bits
        var s = new ulong[25];
        var block = new byte[rate];
        int offset = 0;
        while (data.Length - offset >= rate)
        {
            Absorb(s, data.Slice(offset, rate));
            offset += rate;
        }
        var rest = data.Slice(offset);
        rest.CopyTo(block);
        block[rest.Length] ^= 0x01;
        block[rate - 1] ^= 0x80;
        Absorb(s, block);
        var output = new byte[32];
        for (int i = 0; i < 32; i++) output[i] = (byte)(s[i / 8] >> (8 * (i % 8)));
        return output;
    }

    private static void Absorb(ulong[] s, ReadOnlySpan<byte> block)
    {
        for (int i = 0; i < block.Length / 8; i++)
            s[i] ^= BitConverter.ToUInt64(block.Slice(i * 8, 8));
        Permute(s);
    }

    public static byte[] Hash(string utf8) => Hash(System.Text.Encoding.UTF8.GetBytes(utf8));
    public static string HashHex(string utf8) => Convert.ToHexString(Hash(utf8)).ToLowerInvariant();

    /// <summary>Primeiros 4 bytes do Keccak-256 da assinatura canônica, ex.: "owner()" -> 8da5cb5b.</summary>
    public static string Selector(string signature) => Convert.ToHexString(Hash(signature), 0, 4).ToLowerInvariant();
}
