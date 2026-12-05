using FarcasterInspector.Crypto;

namespace FarcasterInspector.Abi;

public sealed record AbiParam(string Type, string Name, bool Indexed);

/// <summary>Assinatura de função ou evento. Parse de strings tipo
/// "event Register(address indexed to, uint256 indexed id, address recovery)".</summary>
public sealed class AbiSig
{
    public bool IsEvent { get; }
    public string Name { get; }
    public IReadOnlyList<AbiParam> Params { get; }
    public string Canonical => $"{Name}({string.Join(",", Params.Select(p => p.Type))})";
    public string Hex => IsEvent ? "0x" + Keccak256.HashHex(Canonical) : "0x" + Keccak256.Selector(Canonical);

    private AbiSig(bool isEvent, string name, List<AbiParam> ps) { IsEvent = isEvent; Name = name; Params = ps; }

    public static AbiSig Parse(string text)
    {
        text = text.Trim();
        bool isEvent = text.StartsWith("event ");
        if (isEvent) text = text[6..]; else if (text.StartsWith("function ")) text = text[9..];
        int i = text.IndexOf('(');
        int j = text.LastIndexOf(')');
        var name = text[..i];
        var ps = new List<AbiParam>();
        var inner = text[(i + 1)..j].Trim();
        if (inner.Length > 0)
            foreach (var part in inner.Split(','))
            {
                var t = part.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
                bool idx = t.Remove("indexed");
                ps.Add(new AbiParam(t[0], t.Count > 1 ? t[1] : "", idx));
            }
        return new AbiSig(isEvent, name, ps);
    }

    private static bool IsDynamic(string type) => type == "bytes" || type == "string" || type.EndsWith("[]");

    private static string DecodeStatic(string type, string word)
    {
        if (type == "address") return Abi.Hex.AddressFromWord(word);
        if (type == "bool") return Abi.Hex.ToBig(word).IsZero ? "false" : "true";
        if (type.StartsWith("uint")) return Abi.Hex.ToBig(word).ToString();
        return "0x" + word;
    }

    private static string DecodeDynamic(string type, byte[] data, int headWordOffset)
    {
        var off = (int)Abi.Hex.ToBig(Convert.ToHexString(data, headWordOffset, 32));
        if (off + 32 > data.Length) return "<dados truncados>";
        var len = (int)Abi.Hex.ToBig(Convert.ToHexString(data, off, 32));
        if (off + 32 + len > data.Length) return "<dados truncados>";
        if (type == "bytes") return len == 0 ? "0x" : "0x" + Convert.ToHexString(data, off + 32, len).ToLowerInvariant() + $" ({len} bytes)";
        if (type == "string") return System.Text.Encoding.UTF8.GetString(data, off + 32, len);
        return $"<{type} com {len} elementos>";
    }

    /// <summary>Decodifica argumentos de evento (topics[1..] + data).</summary>
    public List<(string Name, string Type, string Value, bool Indexed)> DecodeLog(IReadOnlyList<string> topics, string dataHex)
    {
        var data = Abi.Hex.ToBytes(dataHex);
        var res = new List<(string, string, string, bool)>();
        int ti = 1, di = 0;
        foreach (var p in Params)
        {
            if (p.Indexed)
            {
                var w = ti < topics.Count ? topics[ti++] : "0x";
                res.Add((p.Name, p.Type, IsDynamic(p.Type) ? "keccak256 do valor: " + w : DecodeStatic(p.Type, w.Replace("0x", "")), true));
            }
            else
            {
                if (di + 32 > data.Length) { res.Add((p.Name, p.Type, "<ausente>", false)); continue; }
                res.Add((p.Name, p.Type, IsDynamic(p.Type) ? DecodeDynamic(p.Type, data, di) : DecodeStatic(p.Type, Convert.ToHexString(data, di, 32)), false));
                di += 32;
            }
        }
        return res;
    }

    /// <summary>Decodifica calldata (sem o selector de 4 bytes).</summary>
    public List<(string Name, string Type, string Value, bool Indexed)> DecodeCall(byte[] args)
    {
        var res = new List<(string, string, string, bool)>();
        int di = 0;
        foreach (var p in Params)
        {
            if (di + 32 > args.Length) { res.Add((p.Name, p.Type, "<ausente>", false)); continue; }
            res.Add((p.Name, p.Type, IsDynamic(p.Type) ? DecodeDynamic(p.Type, args, di) : DecodeStatic(p.Type, Convert.ToHexString(args, di, 32)), false));
            di += 32;
        }
        return res;
    }
}
