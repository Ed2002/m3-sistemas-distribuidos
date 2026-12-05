using System.Numerics;

namespace FarcasterInspector.Metrics;

public sealed record Weighted(string Name, decimal Power);

public sealed record NakamotoResult(int GtOneThird, int GeOneThird, int GtHalf, int GtTwoThirds, IReadOnlyList<string> TopOperators);

/// <summary>Métricas de descentralização. Aritmética exata com decimal/BigInteger (sem float em comparações de limiar).</summary>
public static class Decentralization
{
    /// <summary>Soma poder por operador e ordena do maior para o menor.</summary>
    public static List<Weighted> ByOperator(IEnumerable<Weighted> items) =>
        items.GroupBy(i => i.Name).Select(g => new Weighted(g.Key, g.Sum(x => x.Power)))
             .OrderByDescending(w => w.Power).ThenBy(w => w.Name, StringComparer.Ordinal).ToList();

    /// <summary>Menor nº de operadores (somando os maiores primeiro) cuja soma satisfaz pred(soma, total).</summary>
    private static int MinOperators(List<Weighted> ops, Func<decimal, decimal, bool> pred)
    {
        decimal total = ops.Sum(o => o.Power), acc = 0;
        for (int i = 0; i < ops.Count; i++)
        {
            acc += ops[i].Power;
            if (pred(acc, total)) return i + 1;
        }
        return 0; // inatingível (ex.: total = 0)
    }

    public static NakamotoResult Nakamoto(IEnumerable<Weighted> validators)
    {
        var ops = ByOperator(validators);
        return new NakamotoResult(
            MinOperators(ops, (a, t) => a * 3 > t),       // > 1/3  (convenção usual do "coeficiente de Nakamoto" em BFT)
            MinOperators(ops, (a, t) => a * 3 >= t),      // >= 1/3 (limiar exato em que safety/liveness podem ser quebradas)
            MinOperators(ops, (a, t) => a * 2 > t),       // > 1/2
            MinOperators(ops, (a, t) => a * 3 > t * 2),   // > 2/3  (controla o quórum sozinho)
            ops.Take(3).Select(o => o.Name).ToList());
    }

    /// <summary>f máximo de nós bizantinos tolerado com n nós de peso igual: n >= 3f+1  =>  f = floor((n-1)/3).</summary>
    public static int MaxFaulty(int n) => n <= 0 ? 0 : (n - 1) / 3;

    /// <summary>Menor n para tolerar f falhas bizantinas: n = 3f+1.</summary>
    public static int MinNodesFor(int f) => 3 * f + 1;

    /// <summary>HHI em pontos (0..10.000): soma dos quadrados das participações percentuais. Normaliza as participações.</summary>
    public static decimal Hhi(IEnumerable<Weighted> shares)
    {
        var ops = ByOperator(shares);
        var total = ops.Sum(o => o.Power);
        if (total <= 0) return 0;
        return ops.Sum(o => (o.Power / total * 100m) * (o.Power / total * 100m));
    }

    public static string HhiBand(decimal h) => h switch
    {
        < 1000m => "pouco concentrado",
        < 1800m => "moderadamente concentrado",
        < 2500m => "concentrado",
        _ => "altamente concentrado",
    };
}
