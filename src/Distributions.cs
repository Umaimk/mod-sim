namespace QueueingModel;

/// <summary>A distribution whose parameters were estimated from the data.</summary>
public sealed class FittedDistribution
{
    public required string Name { get; init; }
    public required int ParameterCount { get; init; }
    public required string ParameterText { get; init; }
    public required Func<double, double> Cdf { get; init; }
}

/// <summary>Builds the candidate distributions (parameters estimated from the sample).</summary>
public static class DistributionFactory
{
    public const string Exponential = "Exponential";
    public const string Geometric = "Geometric";

    public static List<FittedDistribution> Build(SampleStats s, bool discrete, List<string> skipped)
    {
        var list = new List<FittedDistribution>();

        // Exponential: rate = 1 / mean (1 parameter) - same as the Excel sheet
        double mean = s.Mean;
        list.Add(new FittedDistribution
        {
            Name = Exponential, ParameterCount = 1, ParameterText = $"rate = 1/mean = {1 / mean:F4}",
            Cdf = x => x <= 0 ? 0.0 : 1.0 - Math.Exp(-x / mean)
        });

        // Geometric: the whole-minute version of Exponential (memoryless, values 1, 2, 3 ...).
        // P(X = k) = p (1-p)^(k-1) with p = 1 / mean. Only used for whole-number data that has no zeros.
        if (discrete && s.Min >= 1.0 - 1e-9)
        {
            double p = 1.0 / mean;
            list.Add(new FittedDistribution
            {
                Name = Geometric, ParameterCount = 1, ParameterText = $"p = 1/mean = {p:F4}",
                Cdf = x => x < 1.0 ? 0.0 : 1.0 - Math.Pow(1.0 - p, Math.Floor(x))
            });
        }

        // Uniform(a, b): a = min, b = max. Whole-number data are rounded values, so each
        // recorded value v stands for the interval v-0.5 .. v+0.5.
        double a = discrete ? s.Min - 0.5 : s.Min;
        double b = discrete ? s.Max + 0.5 : s.Max;
        list.Add(new FittedDistribution
        {
            Name = "Uniform", ParameterCount = 2, ParameterText = $"a = {a:F4}, b = {b:F4}",
            Cdf = x => x <= a ? 0.0 : x >= b ? 1.0 : (x - a) / (b - a)
        });

        // Normal(mean, sd)
        double sd = s.StdDev;
        list.Add(new FittedDistribution
        {
            Name = "Normal", ParameterCount = 2, ParameterText = $"mean = {mean:F4}, sd = {sd:F4}",
            Cdf = x => SpecialFunctions.NormalCdf(x, mean, sd)
        });

        // Erlang(k, rate): k = round(mean^2 / variance), rate = k / mean. Needs k >= 2.
        int k = (int)Math.Round(mean * mean / s.Variance);
        if (k >= 2)
        {
            double rate = k / mean;
            list.Add(new FittedDistribution
            {
                Name = "Erlang", ParameterCount = 2, ParameterText = $"k = {k}, rate = {rate:F4}",
                Cdf = x => x <= 0 ? 0.0 : SpecialFunctions.GammaP(k, rate * x)
            });
        }
        else skipped.Add("Erlang: mean^2/variance rounds to k < 2 (variation too large), so it is not a candidate.");

        return list;
    }
}
