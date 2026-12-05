using FarcasterInspector.Abi;
using FarcasterInspector.Crypto;

namespace FarcasterInspector.Commands;

public static class VerifyCommand
{
    public static readonly (string Name, string Seed, string Pub, string Msg, string Sig)[] Rfc8032 =
    {
        ("RFC 8032 TEST 1 (mensagem vazia)",
         "9d61b19deffd5a60ba844af492ec2cc44449c5697b326919703bac031cae7f60",
         "d75a980182b10ab7d54bfed3c964073a0ee172f3daa62325af021a68f707511a", "",
         "e5564300c360ac729086e2cc806e828a84877f1eb8e5d974d873e065224901555fb8821590a33bacc61e39701cf9b46bd25bf5f0595bbe24655141438e7a100b"),
        ("RFC 8032 TEST 2 (1 byte: 0x72)",
         "4ccd089b28ff96da9db6c346ec114e0f5b8a319f35aba624da8cf6ed4fb8a6fb",
         "3d4017c3e843895a92b70aa74d1b7ebc9c982ccf2ec4968cc0cd55f12af4660c", "72",
         "92a009a9f0d4cab8720e820b5f642540a2b27b5416503f8fb3762223ebdb69da085ac1e43e15996e458f3613d0f11d8c387b2eaeb4302aeeb00d291612bb0c00"),
    };

    public static string? Opt(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
        return null;
    }

    public static int Run(string[] args)
    {
        if (args.Contains("--selftest"))
        {
            int bad = 0;
            foreach (var v in Rfc8032)
            {
                var ok = Ed25519.Verify(Hex.ToBytes(v.Pub), Hex.ToBytes(v.Msg), Hex.ToBytes(v.Sig));
                Console.WriteLine($"{(ok ? "VÁLIDA  " : "INVÁLIDA")}  {v.Name}");
                if (!ok) bad++;
            }
            var tampered = Hex.ToBytes(Rfc8032[0].Sig); tampered[10] ^= 1;
            var okT = Ed25519.Verify(Hex.ToBytes(Rfc8032[0].Pub), Array.Empty<byte>(), tampered);
            Console.WriteLine($"{(okT ? "VÁLIDA  " : "INVÁLIDA")}  TEST 1 com 1 bit da assinatura adulterado (esperado: INVÁLIDA)");
            if (okT) bad++;
            return bad == 0 ? 0 : 1;
        }
        var pub = Opt(args, "--pubkey");
        var msg = Opt(args, "--hash") ?? Opt(args, "--msg") ?? (args.Contains("--hash") ? "" : null);
        var sig = Opt(args, "--sig");
        if (pub is null || sig is null || msg is null)
        {
            Console.Error.WriteLine("Uso: verify --pubkey <hex32> --hash <hex> --sig <hex64>   (ou: verify --selftest)\n" +
                "No Farcaster, a assinatura Ed25519 é sobre o HASH BLAKE3 de 20 bytes do MessageData (passe-o em --hash).\n" +
                "Esta ferramenta NÃO calcula BLAKE3: ela só confere a assinatura sobre os bytes dados.");
            return 64;
        }
        try
        {
            var ok = Ed25519.Verify(Hex.ToBytes(pub), Hex.ToBytes(msg), Hex.ToBytes(sig));
            Console.WriteLine(ok ? "ASSINATURA VÁLIDA (Ed25519, RFC 8032)" : "ASSINATURA INVÁLIDA");
            return ok ? 0 : 1;
        }
        catch (FormatException) { Console.Error.WriteLine("Hex inválido."); return 64; }
    }
}
