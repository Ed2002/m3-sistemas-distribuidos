using System.Text.Json.Nodes;
using FarcasterInspector.Abi;
using FarcasterInspector.Chain;
using FarcasterInspector.Commands;
using FarcasterInspector.Crypto;

namespace FarcasterInspector;

public static class Program
{
    private const string Usage = @"FarcasterInspector — ferramenta de evidência (Trabalho 3, Tema 10, ênfase B)

Uso: FarcasterInspector [--offline] [--rpc <url>] <comando> [args]

  contracts                 lê owner()/pendingOwner()/paused() dos contratos do Farcaster na OP Mainnet
  tx <hash>                 decodifica uma transação (campos, método, logs/eventos)
  verify --pubkey H --hash H --sig H   confere assinatura Ed25519 (RFC 8032); 'verify --selftest' roda vetores
  metrics <arq.json> [...]  coeficiente de Nakamoto, f máximo (BFT) e HHI a partir de JSON
  keccak <texto>            Keccak-256 de um texto UTF-8 (utilitário)
  selector <assinatura>     selector de 4 bytes, ex.: selector ""owner()""

Opções globais:
  --offline                 usa fixtures de exemplo (dados NÃO reais) em vez de rede
  --rpc <url>               endpoint JSON-RPC (padrão: env OP_RPC_URL ou https://mainnet.optimism.io)";

    public static async Task<int> Main(string[] argv)
    {
        var args = argv.ToList();
        bool offline = args.Remove("--offline");
        string rpcUrl = Environment.GetEnvironmentVariable("OP_RPC_URL") is { Length: > 0 } e ? e : KnownContracts.DefaultRpc;
        int ri = args.IndexOf("--rpc");
        if (ri >= 0 && ri + 1 < args.Count) { rpcUrl = args[ri + 1]; args.RemoveRange(ri, 2); }
        if (args.Count == 0 || args[0] is "-h" or "--help" or "help") { Console.WriteLine(Usage); return args.Count == 0 ? 64 : 0; }

        var cmd = args[0];
        var rest = args.Skip(1).ToArray();
        try
        {
            switch (cmd)
            {
                case "contracts": return await ContractsCommand.RunAsync(MakeRpc(offline, rpcUrl));
                case "tx":
                    if (rest.Length < 1) { Console.Error.WriteLine("Uso: tx <hash>"); return 64; }
                    return await TxCommand.RunAsync(MakeRpc(offline, rpcUrl), rest[0]);
                case "verify": return VerifyCommand.Run(rest);
                case "metrics": return MetricsCommand.Run(rest);
                case "keccak":
                    Console.WriteLine(Keccak256.HashHex(string.Join(" ", rest))); return 0;
                case "selector":
                    Console.WriteLine("0x" + Keccak256.Selector(string.Join(" ", rest))); return 0;
                default:
                    Console.Error.WriteLine($"Comando desconhecido: {cmd}\n\n{Usage}"); return 64;
            }
        }
        catch (HttpRequestException ex)
        {
            Console.Error.WriteLine($"Falha de rede ao falar com o RPC ({rpcUrl}): {ex.Message}\nUse --offline para ver a saída com dados de exemplo, ou defina OP_RPC_URL.");
            return 3;
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or System.Text.Json.JsonException or UriFormatException or ArgumentException)
        {
            Console.Error.WriteLine($"Erro ao falar com o RPC ({rpcUrl}): {ex.GetType().Name}: {ex.Message}\n" +
                "Causas comuns: URL de RPC inválida (use http:// ou https://), resposta que não é JSON (portal cativo/proxy/WAF devolvendo HTML) ou resposta vazia. Tente --offline ou outro OP_RPC_URL.");
            return 3;
        }
        catch (TaskCanceledException)
        {
            Console.Error.WriteLine($"Timeout ao falar com o RPC ({rpcUrl}). Tente --offline ou outro OP_RPC_URL."); return 3;
        }
    }

    private static IRpc MakeRpc(bool offline, string url)
    {
        if (!offline) return new HttpRpc(url);
        Console.WriteLine("*** MODO OFFLINE: dados de EXEMPLO (fixtures), NÃO são dados reais da blockchain ***\n");
        var contracts = Fixtures.Load("contracts.example.json");
        var tx = Fixtures.Load("tx-register.example.json");
        return new FixtureRpc(contracts, tx);
    }
}
