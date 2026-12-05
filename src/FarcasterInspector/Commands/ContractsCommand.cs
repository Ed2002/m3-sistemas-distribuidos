using System.Text;
using FarcasterInspector.Abi;
using FarcasterInspector.Chain;
using FarcasterInspector.Crypto;

namespace FarcasterInspector.Commands;

public sealed record ContractState(string Name, string Address, string? Owner, string? PendingOwner, bool? Paused,
    bool? OwnerIsContract, int? SafeThreshold, int? SafeOwners);

public static class ContractsCommand
{
    private const string Zero = "0x0000000000000000000000000000000000000000";

    private static async Task<string?> CallRaw(IRpc rpc, string to, string signature)
    {
        var data = "0x" + Keccak256.Selector(signature);
        var r = await rpc.CallAsync("eth_call", new { to, data }, "latest");
        var s = r?.GetValue<string>();
        return string.IsNullOrEmpty(s) || s == "0x" ? null : s;
    }

    public static async Task<List<ContractState>> ReadAsync(IRpc rpc)
    {
        var list = new List<ContractState>();
        foreach (var (name, addr) in KnownContracts.Contracts)
        {
            var owner = await CallRaw(rpc, addr, "owner()");
            var pend = await CallRaw(rpc, addr, "pendingOwner()");
            var paused = await CallRaw(rpc, addr, "paused()");
            string? ownerAddr = owner is null ? null : Hex.AddressFromWord(owner[2..]);
            string? pendAddr = pend is null ? null : Hex.AddressFromWord(pend[2..]);
            if (pendAddr is not null && Hex.ToBig(pendAddr).IsZero) pendAddr = null;
            bool? isContract = null; int? thr = null, nOwners = null;
            if (ownerAddr is not null)
            {
                var code = (await rpc.CallAsync("eth_getCode", ownerAddr, "latest"))?.GetValue<string>();
                isContract = code is not null && code != "0x";
                if (isContract == true)
                {
                    // Sonda de Gnosis Safe: getThreshold() / getOwners()
                    var t = await CallRaw(rpc, ownerAddr, "getThreshold()");
                    if (t is not null) thr = (int)Hex.ToBig(t);
                    var o = await CallRaw(rpc, ownerAddr, "getOwners()");
                    if (o is not null && o.Length >= 2 + 128) nOwners = (int)Hex.ToBig("0x" + o[(2 + 64)..(2 + 128)]);
                }
            }
            list.Add(new ContractState(name, addr, ownerAddr, pendAddr, paused is null ? null : !Hex.ToBig(paused).IsZero,
                isContract, thr, nOwners));
        }
        return list;
    }

    public static string Kind(ContractState c) => c.OwnerIsContract switch
    {
        null => "?",
        false => "EOA (chave única)",
        true when c.SafeThreshold is not null => $"Safe {c.SafeThreshold}-de-{(c.SafeOwners?.ToString() ?? "?")}",
        _ => "contrato (tipo não identificado)",
    };

    public static string Render(List<ContractState> states, string source)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Fonte dos dados: {source}");
        sb.AppendLine();
        string[] h = { "Contrato", "Endereço", "owner()", "pendingOwner()", "paused()", "Tipo do owner" };
        var rows = states.Select(s => new[]
        {
            s.Name, s.Address, s.Owner ?? "(sem owner()/falhou)", s.PendingOwner ?? "-",
            s.Paused is null ? "n/d" : s.Paused.Value ? "SIM" : "não", Kind(s),
        }).ToList();
        var w = h.Select((x, i) => Math.Max(x.Length, rows.Max(r => r[i].Length))).ToArray();
        string Line(string[] r) => string.Join(" | ", r.Select((x, i) => x.PadRight(w[i])));
        sb.AppendLine(Line(h));
        sb.AppendLine(string.Join("-+-", w.Select(x => new string('-', x))));
        foreach (var r in rows) sb.AppendLine(Line(r));
        sb.AppendLine();
        sb.AppendLine("Interpretação (quem controla):");
        foreach (var l in Interpret(states)) sb.AppendLine("  - " + l);
        return sb.ToString();
    }

    public static List<string> Interpret(List<ContractState> states)
    {
        var res = new List<string>();
        var withOwner = states.Where(s => s.Owner is not null).ToList();
        if (withOwner.Count == 0)
        {
            res.Add("Nenhum owner() pôde ser lido (falha de RPC ou endereços errados). Verifique OP_RPC_URL e os endereços (docs.farcaster.xyz/reference/contracts/deployments).");
            return res;
        }
        var distinct = withOwner.Select(s => s.Owner!.ToLowerInvariant()).Distinct().ToList();
        if (distinct.Count == 1)
            res.Add($"Um ÚNICO endereço ({withOwner[0].Owner}) é owner de {withOwner.Count} contrato(s): ponto único de controle sobre o registro de identidades/chaves/storage.");
        else
            res.Add($"{distinct.Count} owners distintos entre {withOwner.Count} contratos: {string.Join(", ", distinct.Select(Hex.Checksum))}.");
        foreach (var g in withOwner.GroupBy(s => s.Owner!.ToLowerInvariant()))
        {
            var f = g.First();
            var names = string.Join(", ", g.Select(x => x.Name));
            res.Add(f.OwnerIsContract switch
            {
                false => $"Owner {f.Owner} de [{names}] é uma EOA: UMA chave privada controla; não há multisig nem timelock visível. Risco de chave única.",
                true when f.SafeThreshold is not null => $"Owner {f.Owner} de [{names}] parece um Gnosis Safe com quórum {f.SafeThreshold}-de-{f.SafeOwners?.ToString() ?? "?"}: controle compartilhado entre os signatários do Safe. Identifique os signatários no explorador.",
                true => $"Owner {f.Owner} de [{names}] é um contrato (não é Safe pela sonda): pode ser multisig, timelock ou outro. Inspecione o código no explorador.",
                _ => $"Owner {f.Owner} de [{names}]: tipo não determinado.",
            });
        }
        foreach (var s in states.Where(s => s.PendingOwner is not null))
            res.Add($"{s.Name}: transferência de ownership PENDENTE (Ownable2Step) para {s.PendingOwner} — ainda não aceita.");
        foreach (var s in states.Where(s => s.Paused == true))
            res.Add($"{s.Name}: contrato está PAUSADO (novos registros/ações bloqueados).");
        res.Add("O owner tipicamente pode pausar e alterar parâmetros/dependências dos contratos (confira no código-fonte verificado no explorador); isso é o 'botão on-chain' da governança.");
        res.Add("O endereço NÃO diz quem é o dono real: associe-o a uma entidade (Neynar, Merkle etc.) com fontes externas (rótulos do explorador, anúncios).");
        return res;
    }

    public static async Task<int> RunAsync(IRpc rpc)
    {
        var states = await ReadAsync(rpc);
        Console.WriteLine(Render(states, rpc.Description));
        return states.Any(s => s.Owner is not null) ? 0 : 2;
    }
}
