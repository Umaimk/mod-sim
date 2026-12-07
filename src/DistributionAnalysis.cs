namespace QueueingModel;

/// <summary>Result of testing all candidate distributions on one variable.</summary>
public sealed class VariableAnalysis
{
    public required string Label { get; init; }
    public required SampleStats Stats { get; init; }
    public required bool Discrete { get; init; }
    public required bool Deterministic { get; init; }
    public required IReadOnlyList<FitResult> Fits { get; init; }
    public required IReadOnlyList<string> Skipped { get; init; }
    /// <summary>Accepted distribution with the highest p-value, or null if none was accepted.</summary>
    public FitResult? Accepted { get; init; }
    /// <summary>Testable distribution with the smallest chi-square (used only if none is accepted).</summary>
    public FitResult? Closest { get; init; }
    /// <summary>True for Exponential and for Geometric (the whole-minute version of Exponential): both are "M".</summary>
    public bool IsExponential => Accepted?.Distribution.Name == DistributionFactory.Exponential
                              || Accepted?.Distribution.Name == DistributionFactory.Geometric;

    /// <summary>M (Exponential), D (constant) or G (anything else).</summary>
    public string Letter => IsExponential ? "M" : Deterministic ? "D" : "G";

    public string Verdict =>
        Deterministic ? "Deterministic (every value is the same)"
        : Accepted?.Distribution.Name == DistributionFactory.Geometric ? "Geometric (whole-minute Exponential)"
        : Accepted != null ? Accepted.Distribution.Name
        : "General (no tested distribution fits)";
}

public static class DistributionAnalysis
{
    public static VariableAnalysis Analyze(string label, IReadOnlyList<double> data, double alpha)
    {
        var stats = new SampleStats(data);
        bool discrete = data.All(v => Math.Abs(v - Math.Round(v)) < 1e-9);
        var skipped = new List<string>();

        if (stats.Variance < 1e-12)
            return new VariableAnalysis
            {
                Label = label, Stats = stats, Discrete = discrete, Deterministic = true,
                Fits = new List<FitResult>(), Skipped = skipped
            };

        var edges = ChiSquareTest.BinEdges(data, stats, discrete);
        var fits = DistributionFactory.Build(stats, discrete, skipped)
                                      .Select(d => ChiSquareTest.Run(d, data, edges, alpha)).ToList();

        var accepted = fits.Where(f => f.Fits).OrderByDescending(f => f.PValue).FirstOrDefault();
        var closest = fits.Where(f => f.Testable).OrderBy(f => f.Statistic).FirstOrDefault();

        return new VariableAnalysis
        {
            Label = label, Stats = stats, Discrete = discrete, Deterministic = false,
            Fits = fits, Skipped = skipped, Accepted = accepted, Closest = closest
        };
    }
}
