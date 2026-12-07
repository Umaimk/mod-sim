namespace QueueingModel;

/// <summary>Descriptive statistics of one sample (all values in the same time unit).</summary>
public sealed class SampleStats
{
    public int Count { get; }
    public double Mean { get; }
    public double Min { get; }
    public double Max { get; }
    /// <summary>Sample variance, divisor (n-1) - same as Excel VAR.S.</summary>
    public double Variance { get; }
    public double StdDev => Math.Sqrt(Variance);

    public SampleStats(IReadOnlyList<double> values)
    {
        if (values.Count < 2)
            throw new ArgumentException("At least 2 values are needed to compute a variance.");

        Count = values.Count;
        Mean = values.Average();
        Min = values.Min();
        Max = values.Max();
        Variance = values.Sum(v => (v - Mean) * (v - Mean)) / (Count - 1);
    }
}
