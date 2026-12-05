using System.Numerics;
using System.Security.Cryptography;

namespace FarcasterInspector.Crypto;

/// <summary>
/// Ed25519 (RFC 8032, seção 5.1) usando só System.Numerics.BigInteger + SHA-512 da BCL.
/// Objetivo DIDÁTICO: coordenadas afins, não é tempo-constante, não use em produção.
/// Verify é o que importa para o Farcaster (validadores conferem assinaturas);
/// Sign/DerivePublicKey existem apenas para os testes (vetores da RFC).
/// </summary>
public static class Ed25519
{
    private static readonly BigInteger P = BigInteger.Pow(2, 255) - 19;
    private static readonly BigInteger L = BigInteger.Pow(2, 252) + BigInteger.Parse("27742317777372353535851937790883648493");
    private static readonly BigInteger D = Mod(-121665 * Inv(121666));
    private static readonly BigInteger SqrtM1 = BigInteger.ModPow(2, (P - 1) / 4, P);

    private readonly record struct Pt(BigInteger X, BigInteger Y);
    private static readonly Pt Identity = new(0, 1);
    private static readonly Pt B = MakeBase();

    private static BigInteger Mod(BigInteger a) { var r = a % P; return r < 0 ? r + P : r; }
    private static BigInteger Inv(BigInteger a) => BigInteger.ModPow(Mod(a), P - 2, P);

    private static Pt MakeBase()
    {
        var y = Mod(4 * Inv(5));
        return RecoverX(y, 0) is { } x ? new Pt(x, y) : throw new InvalidOperationException("base point");
    }

    private static BigInteger? RecoverX(BigInteger y, int sign)
    {
        if (y >= P) return null;
        var y2 = Mod(y * y);
        var x2 = Mod((y2 - 1) * Inv(D * y2 + 1));
        if (x2.IsZero) return sign == 1 ? null : BigInteger.Zero;
        var x = BigInteger.ModPow(x2, (P + 3) / 8, P);
        if (Mod(x * x - x2) != 0) x = Mod(x * SqrtM1);
        if (Mod(x * x - x2) != 0) return null; // não é quadrado: ponto inválido
        if ((int)(x & 1) != sign) x = P - x;
        return x;
    }

    private static Pt Add(Pt a, Pt b)
    {
        var dxy = Mod(D * a.X * b.X * a.Y * b.Y);
        var x3 = Mod((a.X * b.Y + b.X * a.Y) * Inv(1 + dxy));
        var y3 = Mod((a.Y * b.Y + a.X * b.X) * Inv(1 - dxy));
        return new Pt(x3, y3);
    }

    private static Pt Mul(BigInteger k, Pt p)
    {
        var q = Identity;
        for (int i = (int)k.GetBitLength() - 1; i >= 0; i--)
        {
            q = Add(q, q);
            if (!((k >> i) & 1).IsZero) q = Add(q, p);
        }
        return q;
    }

    private static byte[] Encode(Pt p)
    {
        var bytes = new byte[32];
        var y = p.Y.ToByteArray(isUnsigned: true, isBigEndian: false);
        Array.Copy(y, bytes, Math.Min(32, y.Length));
        if (!(p.X & 1).IsZero) bytes[31] |= 0x80;
        return bytes;
    }

    private static Pt? Decode(ReadOnlySpan<byte> s)
    {
        if (s.Length != 32) return null;
        var tmp = s.ToArray();
        int sign = tmp[31] >> 7;
        tmp[31] &= 0x7F;
        var y = new BigInteger(tmp, isUnsigned: true, isBigEndian: false);
        var x = RecoverX(y, sign);
        return x is null ? null : new Pt(x.Value, y);
    }

    private static BigInteger HashToScalar(params byte[][] parts)
    {
        using var sha = SHA512.Create();
        var all = parts.SelectMany(p => p).ToArray();
        return new BigInteger(sha.ComputeHash(all), isUnsigned: true, isBigEndian: false) % L;
    }

    /// <summary>Verifica a assinatura (64 bytes) de <paramref name="message"/> sob a chave pública (32 bytes).</summary>
    public static bool Verify(byte[] publicKey, byte[] message, byte[] signature)
    {
        if (publicKey.Length != 32 || signature.Length != 64) return false;
        var a = Decode(publicKey);
        var r = Decode(signature.AsSpan(0, 32));
        if (a is null || r is null) return false;
        var s = new BigInteger(signature.AsSpan(32, 32), isUnsigned: true, isBigEndian: false);
        if (s >= L) return false; // maleabilidade: S deve ser < L
        var k = HashToScalar(signature[..32], publicKey, message);
        // [S]B == R + [k]A  (verificação sem cofator; suficiente aqui)
        var left = Mul(s, B);
        var right = Add(r.Value, Mul(k, a.Value));
        return left == right;
    }

    // ---- apenas para testes ----
    private static (BigInteger a, byte[] prefix) Expand(byte[] seed)
    {
        using var sha = SHA512.Create();
        var h = sha.ComputeHash(seed);
        var lo = h[..32];
        lo[0] &= 248; lo[31] &= 127; lo[31] |= 64;
        return (new BigInteger(lo, isUnsigned: true, isBigEndian: false), h[32..]);
    }

    public static byte[] DerivePublicKey(byte[] seed) => Encode(Mul(Expand(seed).a, B));

    public static byte[] Sign(byte[] seed, byte[] message)
    {
        var (a, prefix) = Expand(seed);
        var pub = Encode(Mul(a, B));
        var r = HashToScalar(prefix, message);
        var rEnc = Encode(Mul(r, B));
        var k = HashToScalar(rEnc, pub, message);
        var s = (r + k * a) % L;
        var sig = new byte[64];
        rEnc.CopyTo(sig, 0);
        var sb = s.ToByteArray(isUnsigned: true, isBigEndian: false);
        Array.Copy(sb, 0, sig, 32, sb.Length);
        return sig;
    }
}
