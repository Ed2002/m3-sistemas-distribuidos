using System.Numerics;
using FarcasterInspector.Crypto;

namespace FarcasterInspector.Abi;

public static class Hex
{
    public static byte[] ToBytes(string hex)
    {
        hex = hex.Trim();
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) hex = hex[2..];
        if (hex.Length % 2 == 1) hex = "0" + hex;
        return Convert.FromHexString(hex);
    }

    public static string ToHex(byte[] b) => "0x" + Convert.ToHexString(b).ToLowerInvariant();

    public static BigInteger ToBig(string? hex)
    {
        if (string.IsNullOrEmpty(hex)) return BigInteger.Zero;
        var b = ToBytes(hex);
        return b.Length == 0 ? BigInteger.Zero : new BigInteger(b, isUnsigned: true, isBigEndian: true);
    }

    /// <summary>Endereço com checksum EIP-55 (usa nosso Keccak-256).</summary>
    public static string Checksum(string address)
    {
        var a = address.ToLowerInvariant().Replace("0x", "");
        var h = Convert.ToHexString(Keccak256.Hash(System.Text.Encoding.ASCII.GetBytes(a))).ToLowerInvariant();
        var chars = a.Select((c, i) => char.IsLetter(c) && h[i] >= '8' ? char.ToUpperInvariant(c) : c);
        return "0x" + new string(chars.ToArray());
    }

    public static string AddressFromWord(string wordHex)
    {
        var b = ToBytes(wordHex);
        var last = b.Skip(Math.Max(0, b.Length - 20)).ToArray();
        return Checksum(Convert.ToHexString(last));
    }

    public static string Pad32(string hexNoPrefix) => hexNoPrefix.PadLeft(64, '0');
    public static string AddrWord(string address) => Pad32(address.Replace("0x", "").ToLowerInvariant());
    public static string UintWord(BigInteger v) => Pad32(v.ToString("x").TrimStart('0') is { Length: > 0 } s ? s : "0");
}
