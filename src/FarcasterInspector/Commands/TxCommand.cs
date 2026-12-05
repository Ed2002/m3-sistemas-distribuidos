using System.Numerics;
using System.Text.Json.Nodes;
using FarcasterInspector.Abi;
using FarcasterInspector.Chain;

namespace FarcasterInspector.Commands;

public static class TxCommand
{
    private static string Eth(BigInteger wei) => $"{(decimal)wei / 1_000_000_000_000_000_000m:0.000000000000000000} ETH";
    private static string Gwei(BigInteger wei) => $"{(decimal)wei / 1_000_000_000m:0.#########} gwei";

    private static string Label(string? addr)
    {
        if (addr is null) return "(criação de contrato)";
        var n = KnownContracts.NameOf(addr);
        return n is null ? Hex.Checksum(addr) : $"{Hex.Checksum(addr)}  <- {n} (Farcaster)";
    }

    public static async Task<int> RunAsync(IRpc rpc, string hash)
    {
        var tx = await rpc.CallAsync("eth_getTransactionByHash", hash);
        if (tx is null) { Console.Error.WriteLine("Transação não encontrada (hash errado, rede errada ou RPC indisponível)."); return 2; }
        var rc = await rpc.CallAsync("eth_getTransactionReceipt", hash);

        Console.WriteLine($"Fonte dos dados: {rpc.Description}\n");
        Console.WriteLine("== TRANSAÇÃO ==");
        Console.WriteLine($"hash        : {(string?)tx["hash"]}");
        Console.WriteLine($"bloco       : {Hex.ToBig((string?)tx["blockNumber"])} ({(string?)tx["blockNumber"] ?? "pendente"})");
        Console.WriteLine($"from        : {Label((string?)tx["from"])}");
        Console.WriteLine($"to          : {Label((string?)tx["to"])}");
        Console.WriteLine($"value       : {Eth(Hex.ToBig((string?)tx["value"]))}");
        Console.WriteLine($"nonce       : {Hex.ToBig((string?)tx["nonce"])}");

        var input = (string?)tx["input"] ?? "0x";
        if (input.Length >= 10)
        {
            var sel = "0x" + input[2..10];
            var fn = KnownContracts.Functions.FirstOrDefault(f => f.Hex == sel);
            Console.WriteLine($"método      : selector {sel} -> {(fn is null ? "(desconhecido nesta ferramenta)" : fn.Canonical)}");
            if (fn is not null)
                foreach (var a in fn.DecodeCall(Hex.ToBytes(input[10..])))
                    Console.WriteLine($"   arg {a.Name,-14} ({a.Type}) = {a.Value}");
        }
        else Console.WriteLine("método      : (sem calldata — transferência simples)");

        if (rc is null) { Console.WriteLine("\n(recibo ainda indisponível: tx pendente?)"); return 0; }

        Console.WriteLine("\n== RECIBO ==");
        var status = (string?)rc["status"];
        Console.WriteLine($"status      : {(status == "0x1" ? "sucesso" : status == "0x0" ? "FALHOU (revert)" : status)}");
        var gasUsed = Hex.ToBig((string?)rc["gasUsed"]);
        var egp = Hex.ToBig((string?)rc["effectiveGasPrice"]);
        Console.WriteLine($"gasUsed     : {gasUsed}");
        Console.WriteLine($"effGasPrice : {egp} wei ({Gwei(egp)})");
        var l2 = gasUsed * egp;
        Console.WriteLine($"taxa L2     : {Eth(l2)}  (gasUsed x effectiveGasPrice)");
        if (rc["l1Fee"] is not null)
        {
            var l1 = Hex.ToBig((string?)rc["l1Fee"]);
            Console.WriteLine($"l1Fee       : {Eth(l1)}  (custo de publicar os dados no L1 — específico do OP Stack)");
            Console.WriteLine($"taxa total  : {Eth(l2 + l1)}");
        }
        else Console.WriteLine("l1Fee       : (campo ausente no recibo)");

        var logs = rc["logs"]?.AsArray() ?? new JsonArray();
        Console.WriteLine($"\n== LOGS ({logs.Count}) ==");
        int i = 0;
        foreach (var log in logs)
        {
            var topics = log!["topics"]!.AsArray().Select(t => ((string)t!).ToLowerInvariant()).ToList();
            var addr = (string?)log["address"];
            Console.WriteLine($"[{i++}] emitido por {Label(addr)}");
            if (topics.Count == 0) { Console.WriteLine("    (log anônimo)"); continue; }
            var ev = KnownContracts.FindEvent(topics[0], topics.Count);
            Console.WriteLine($"    topic0 = {topics[0]}");
            if (ev is null) { Console.WriteLine("    evento: (desconhecido nesta ferramenta)"); continue; }
            Console.WriteLine($"    evento: {ev.Canonical}");
            foreach (var a in ev.DecodeLog(topics, (string?)log["data"] ?? "0x"))
                Console.WriteLine($"      {(a.Indexed ? "[indexed]" : "         ")} {a.Name,-14} ({a.Type}) = {a.Value}");
        }
        return 0;
    }
}
