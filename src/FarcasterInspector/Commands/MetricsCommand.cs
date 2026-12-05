using System.Text;
using System.Text.Json.Nodes;
using FarcasterInspector.Metrics;

namespace FarcasterInspector.Commands;

public static class MetricsCommand
{
    public sealed record Report(string File, string Name, bool Illustrative, bool Bft, int Validators, int Operators, int F, int FOps,
        NakamotoResult Nak, decimal? Hhi, string? TopClient, decimal? TopShare, string Text);

    public static Report Analyze(string path)
    {
        var j = Fixtures.Load(path);
        var name = (string?)j["name"] ?? path;
        var illustrative = (bool?)j["illustrative"] == true;
        var vals = (j["validators"]?.AsArray() ?? new JsonArray())
            .Select(v => new { Op = (string)v!["operator"]!, Count = (int?)v["count"] ?? 1, Power = (decimal?)v["power"] })
            .ToList();
        // peso por validador: "power" (por validador) se existir; senão 1
        var weighted = vals.Select(v => new Weighted(v.Op, (v.Power ?? 1m) * v.Count)).ToList();
        int nVal = vals.Sum(v => v.Count);
        var nak = Decentralization.Nakamoto(weighted);
        int nOps = Decentralization.ByOperator(weighted).Count;
        int f = Decentralization.MaxFaulty(nVal), fOps = Decentralization.MaxFaulty(nOps);

        var clients = (j["clients"]?.AsArray() ?? new JsonArray())
            .Select(c => new Weighted((string)c!["name"]!, (decimal)c["share"]!)).ToList();
        decimal? hhi = clients.Count > 0 ? Decentralization.Hhi(clients) : null;
        var topClient = clients.Count > 0 ? Decentralization.ByOperator(clients)[0] : null;
        decimal? topShare = topClient is null ? null : topClient.Power / clients.Sum(c => c.Power) * 100m;

        var sb = new StringBuilder();
        sb.AppendLine($"=== {name} ===");
        if (illustrative) sb.AppendLine("  ** DADOS ILUSTRATIVOS/HIPOTÉTICOS — não representam medições reais **");
        if (j["source"] is not null) sb.AppendLine($"  fonte: {(string)j["source"]!}");
        if (j["note"] is not null) sb.AppendLine($"  nota : {(string)j["note"]!}");
        bool bft = ((string?)j["model"] ?? "bft") == "bft";
        if (bft)
        {
            sb.AppendLine("  -- Consenso BFT (Tendermint/Malachite: n >= 3f+1) --");
            sb.AppendLine($"  validadores (n)                    : {nVal}");
            sb.AppendLine($"  operadores independentes           : {nOps}  ({string.Join(", ", Decentralization.ByOperator(weighted).Select(o => $"{o.Name}={o.Power}"))})");
            sb.AppendLine($"  f máx. tolerado (por validadores)  : {f}   [floor((n-1)/3)]");
            sb.AppendLine($"  f máx. tolerado (por operadores)   : {fOps}   [se cada operador for um ponto de falha]");
            sb.AppendLine($"  Nakamoto  > 1/3 do poder de voto   : {Show(nak.GtOneThird)}   (convenção: bloquear/parar a finalização)");
            sb.AppendLine($"  Nakamoto >= 1/3 do poder de voto   : {Show(nak.GeOneThird)}   (limiar exato p/ quebrar safety: safety só é garantida com < 1/3 bizantino)");
            sb.AppendLine($"  Nakamoto  > 1/2                    : {Show(nak.GtHalf)}");
            sb.AppendLine($"  Nakamoto  > 2/3 (quórum sozinho)   : {Show(nak.GtTwoThirds)}   (finaliza blocos sem os demais)");
            if (nOps == 1 && nVal > 0) sb.AppendLine("  >> UM operador controla 100% do poder: BFT não oferece nenhuma garantia contra ele.");
            if (nVal > 0 && f == 0) sb.AppendLine("  >> f = 0: nenhum validador bizantino/defeituoso é tolerado.");
        }
        else
        {
            sb.AppendLine("  -- Infraestrutura (SEM consenso BFT global: limiares 1/3 e f não se aplicam) --");
            sb.AppendLine($"  operadores de infra                : {nOps}  ({string.Join(", ", Decentralization.ByOperator(weighted).Select(o => $"{o.Name}={o.Power}"))})");
            sb.AppendLine($"  Nakamoto  > 1/2 do peso de infra   : {Show(nak.GtHalf)}   (operadores para controlar a maioria do tráfego/armazenamento)");
        }
        sb.AppendLine("  -- Participação de clientes --");
        if (hhi is null) sb.AppendLine("  (sem dados de clientes)");
        else
        {
            foreach (var c in Decentralization.ByOperator(clients))
                sb.AppendLine($"    {c.Name,-28} {c.Power / clients.Sum(x => x.Power) * 100m,6:0.0}%");
            sb.AppendLine($"  HHI                                : {hhi:0} / 10000  ({Decentralization.HhiBand(hhi.Value)})");
            sb.AppendLine($"  cliente dominante                  : {topClient!.Name} ({topShare:0.0}%)");
            sb.AppendLine("  (faixas de HHI usadas: <1000, <1800, <2500, >=2500 — referência de diretrizes antitruste dos EUA; limiares variam entre versões)");
        }
        return new Report(path, name, illustrative, bft, nVal, nOps, f, fOps, nak, hhi, topClient?.Name, topShare, sb.ToString());
    }

    private static string Show(int n) => n == 0 ? "n/d" : n.ToString();

    public static int Run(string[] files)
    {
        if (files.Length == 0) { Console.Error.WriteLine("Uso: metrics <arquivo.json> [outros.json ...]"); return 64; }
        var reports = new List<Report>();
        foreach (var f in files)
        {
            try { var r = Analyze(f); reports.Add(r); Console.WriteLine(r.Text); }
            catch (Exception e) { Console.Error.WriteLine($"Erro em {f}: {e.Message}"); return 2; }
        }
        if (reports.Count > 1)
        {
            Console.WriteLine("=== COMPARAÇÃO ===");
            Console.WriteLine($"{"cenário",-44} {"n",3} {"ops",3} {"f",2} {"N>1/3",5} {"N>1/2",5} {"HHI",6}  ilustrativo?   (n/f/N>1/3: '-' = sem consenso BFT)");
            foreach (var r in reports)
                Console.WriteLine($"{Trunc(r.Name, 44),-44} {(r.Bft ? r.Validators.ToString() : "-"),3} {r.Operators,3} {(r.Bft ? r.F.ToString() : "-"),2} {(r.Bft ? Show(r.Nak.GtOneThird) : "-"),5} {Show(r.Nak.GtHalf),5} {(r.Hhi is null ? "n/d" : r.Hhi.Value.ToString("0")),6}  {(r.Illustrative ? "SIM" : "não")}");
        }
        return 0;
    }

    private static string Trunc(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
}
