namespace QueueingModel;

public sealed record FitBin(double Lower, double Upper, int Observed, double Expected, double Contribution);

public sealed class FitResult
{
    public required FittedDistribution Distribution { get; init; }
    public required IReadOnlyList<FitBin> Bins { get; init; }
    public required double Statistic { get; init; }
    public required int DegreesOfFreedom { get; init; }
    public required double Alpha { get; init; }
    public required double CriticalValue { get; init; }
    public required double PValue { get; init; }
    /// <summary>The test needs df &gt;= 1; with too few bins it cannot be carried out.</summary>
    public bool Testable => DegreesOfFreedom >= 1;
    public bool Fits => Testable && Statistic <= CriticalValue;
}

/// <summary>
/// Chi-square goodness-of-fit test (same formulas as the Excel sheet):
///   bin probability = F(upper) - F(lower),  expected = n * probability,
///   chi-square = sum (O - E)^2 / E,  df = bins - 1 - (number of estimated parameters).
/// Bins whose expected count is below 5 are merged with a neighbour.
/// </summary>
public static class ChiSquareTest
{
    public const double MinExpected = 5.0;

    /// <summary>Interior bin edges. Whole-number data: half-integers. Otherwise: equal-width (Sturges).</summary>
    public static double[] BinEdges(IReadOnlyList<double> data, SampleStats s, bool discrete)
    {
        if (discrete)
        {
            var edges = new List<double>();
            for (double e = s.Min - 0.5; e <= s.Max + 0.5 + 1e-9; e += 1.0) edges.Add(e);
            return edges.ToArray();
        }
        int k = Math.Max(3, (int)Math.Ceiling(1.0 + 3.322 * Math.Log10(data.Count)));
        double width = (s.Max - s.Min) / k;
        return Enumerable.Range(1, k - 1).Select(i => s.Min + i * width).ToArray();
    }

    public static FitResult Run(FittedDistribution dist, IReadOnlyList<double> data, double[] edges, double alpha)
    {
        int n = data.Count;
        int binCount = edges.Length + 1;

        // observed counts: bin b holds values x with edge[b-1] < x <= edge[b]
        var obs = new int[binCount];
        foreach (double x in data)
        {
            int b = 0;
            while (b < edges.Length && x > edges[b]) b++;
            obs[b]++;
        }

        // bins as (lower, upper, observed, expected)
        var bins = new List<(double Lo, double Up, int Obs, double Exp)>();
        for (int b = 0; b < binCount; b++)
        {
            double lo = b == 0 ? double.NegativeInfinity : edges[b - 1];
            double up = b == binCount - 1 ? double.PositiveInfinity : edges[b];
            double pLo = double.IsNegativeInfinity(lo) ? 0.0 : dist.Cdf(lo);
            double pUp = double.IsPositiveInfinity(up) ? 1.0 : dist.Cdf(up);
            bins.Add((lo, up, obs[b], n * (pUp - pLo)));
        }

        // merge bins with expected < 5 into the smaller neighbour
        while (bins.Count > 2)
        {
            int i = bins.FindIndex(x => x.Exp < MinExpected);
            if (i < 0) break;
            int smallest = 0;
            for (int j = 1; j < bins.Count; j++) if (bins[j].Exp < bins[smallest].Exp) smallest = j;
            i = smallest;
            int nb = i == 0 ? 1 : i == bins.Count - 1 ? i - 1 : (bins[i - 1].Exp <= bins[i + 1].Exp ? i - 1 : i + 1);
            int lo = Math.Min(i, nb), hi = Math.Max(i, nb);
            var merged = (bins[lo].Lo, bins[hi].Up, bins[lo].Obs + bins[hi].Obs, bins[lo].Exp + bins[hi].Exp);
            bins[lo] = merged;
            bins.RemoveAt(hi);
        }

        int df = bins.Count - 1 - dist.ParameterCount;
        var result = new List<FitBin>();
        double chi = 0.0;
        foreach (var b in bins)
        {
            double c = b.Exp > 0 ? (b.Obs - b.Exp) * (b.Obs - b.Exp) / b.Exp : double.NaN;
            chi += c;
            result.Add(new FitBin(b.Lo, b.Up, b.Obs, b.Exp, c));
        }

        bool ok = df >= 1 && !double.IsNaN(chi);
        return new FitResult
        {
            Distribution = dist, Bins = result, Statistic = chi, DegreesOfFreedom = df, Alpha = alpha,
            CriticalValue = ok ? SpecialFunctions.ChiSquareCritical(alpha, df) : double.NaN,
            PValue = ok ? 1.0 - SpecialFunctions.ChiSquareCdf(chi, df) : double.NaN
        };
    }
}
