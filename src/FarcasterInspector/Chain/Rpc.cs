using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FarcasterInspector.Abi;
using FarcasterInspector.Crypto;

namespace FarcasterInspector.Chain;

public interface IRpc
{
    /// <summary>Chama um método JSON-RPC; devolve o "result" ou null se o nó respondeu com erro (ex.: revert).</summary>
    Task<JsonNode?> CallAsync(string method, params object?[] args);
    string Description { get; }
}

/// <summary>Cliente JSON-RPC 2.0 mínimo sobre HTTP (HttpClient da BCL).</summary>
public sealed class HttpRpc : IRpc
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(25) };
    private readonly string _url;
    private int _id;
    public HttpRpc(string url) => _url = url;
    public string Description => _url;

    public async Task<JsonNode?> CallAsync(string method, params object?[] args)
    {
        var body = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = Interlocked.Increment(ref _id),
            ["method"] = method,
            ["params"] = JsonSerializer.SerializeToNode(args),
        };
        using var resp = await _http.PostAsync(_url, new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
        resp.EnsureSuccessStatusCode();
        var node = JsonNode.Parse(await resp.Content.ReadAsStringAsync());
        if (node?["error"] is JsonNode err)
        {
            Console.Error.WriteLine($"AVISO RPC: {method} devolveu erro JSON-RPC: code={(string?)err["code"] ?? err["code"]?.ToJsonString()}, message=\"{(string?)err["message"]}\" " +
                "(revert esperado se o contrato não tem essa função; rate limit/erro de provedor se code -32005/429: troque OP_RPC_URL e repita; NÃO cite 'n/d' como fato).");
            return null;
        }
        if (node is null) throw new InvalidOperationException("resposta JSON-RPC vazia");
        return node?["result"];
    }
}

/// <summary>
/// RPC "de mentira" para --offline: responde a partir dos JSONs de /fixtures.
/// Os dados são EXEMPLOS FABRICADOS (não vêm da blockchain). O objetivo é exercitar
/// o mesmo código de decodificação sem rede.
/// </summary>
public sealed class FixtureRpc : IRpc
{
    private readonly JsonNode _contracts;
    private readonly JsonNode? _tx;
    public string Description => "OFFLINE (fixtures de exemplo — dados NÃO reais)";

    public FixtureRpc(JsonNode contracts, JsonNode? tx) { _contracts = contracts; _tx = tx; }

    private JsonNode? State(string address) => _contracts["state"]?.AsObject()
        .FirstOrDefault(kv => string.Equals(kv.Key, address, StringComparison.OrdinalIgnoreCase)).Value;

    public Task<JsonNode?> CallAsync(string method, params object?[] args)
    {
        JsonNode? result = null;
        switch (method)
        {
            case "eth_chainId": result = "0xa"; break;
            case "eth_getTransactionByHash": result = _tx?["transaction"]?.DeepClone(); break;
            case "eth_getTransactionReceipt": result = _tx?["receipt"]?.DeepClone(); break;
            case "eth_getCode":
                result = State((string)args[0]!) is { } st && (bool?)st["isContract"] == true ? "0x6080604052" : "0x";
                break;
            case "eth_call":
                var call = JsonSerializer.SerializeToNode(args[0])!;
                var to = (string)call["to"]!;
                var data = (string?)call["data"] ?? (string?)call["input"] ?? "0x";
                var sel = data.Length >= 10 ? data[2..10] : "";
                var s = State(to);
                if (s is null) break;
                if (sel == Keccak256.Selector("owner()")) result = "0x" + Hex.AddrWord((string)s["owner"]!);
                else if (sel == Keccak256.Selector("pendingOwner()")) result = "0x" + Hex.AddrWord((string?)s["pendingOwner"] ?? "0x0000000000000000000000000000000000000000");
                else if (sel == Keccak256.Selector("paused()")) result = "0x" + Hex.UintWord((bool?)s["paused"] == true ? 1 : 0);
                else if (sel == Keccak256.Selector("getThreshold()") && s["safeThreshold"] is not null)
                    result = "0x" + Hex.UintWord((int)s["safeThreshold"]!);
                else if (sel == Keccak256.Selector("getOwners()") && s["safeOwners"] is JsonArray arr)
                    result = "0x" + Hex.UintWord(32) + Hex.UintWord(arr.Count) + string.Concat(arr.Select(a => Hex.AddrWord((string)a!)));
                break;
        }
        return Task.FromResult(result);
    }
}
