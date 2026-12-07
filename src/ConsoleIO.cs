using System.Globalization;

namespace QueueingModel;

/// <summary>All keyboard input and screen output lives here.</summary>
public static class ConsoleIO
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ---------- OUTPUT ----------
    public static void Title(string text)
    {
        Console.WriteLine();
        Console.WriteLine(new string('=', 70));
        Console.WriteLine(text);
        Console.WriteLine(new string('=', 70));
    }

    public static void Line(string text) => Console.WriteLine(text);

    public static string F(double v, int d = 4) => double.IsPositiveInfinity(v) ? "inf" : double.IsNegativeInfinity(v) ? "-inf" : v.ToString("F" + d, Inv);

    public static void PrintSampleStats(string name, SampleStats s)
    {
        Line($"{name}: n = {s.Count}, mean = {F(s.Mean)}, variance = {F(s.Variance)}, min = {F(s.Min)}, max = {F(s.Max)}");
    }

    public static void PrintFit(FitResult r)
    {
        Line("");
        Line($"--- {r.Distribution.Name}  ({r.Distribution.ParameterText}) ---");
        Line($"{"Bin",3} {"Lower",9} {"Upper",9} {"Observed",9} {"Expected",9} {"Chi-sq",9}");
        int i = 1;
        foreach (var b in r.Bins)
            Line($"{i++,3} {F(b.Lower),9} {F(b.Upper),9} {b.Observed,9} {F(b.Expected),9} {F(b.Contribution),9}");
        if (!r.Testable)
        {
            Line($"df = {r.Bins.Count} bins - 1 - {r.Distribution.ParameterCount} parameter(s) = {r.DegreesOfFreedom}  -> test NOT possible (needs df >= 1).");
            return;
        }
        Line($"Chi-square = {F(r.Statistic)},  df = {r.Bins.Count} - 1 - {r.Distribution.ParameterCount} = {r.DegreesOfFreedom},  critical ({F(r.Alpha, 3)}) = {F(r.CriticalValue)},  p-value = {F(r.PValue, 6)}");
        Line(r.Fits ? "  -> chi-square <= critical: FITS" : "  -> chi-square > critical: REJECTED");
    }

    public static void PrintAnalysis(VariableAnalysis a)
    {
        Title($"DISTRIBUTION TESTS: {a.Label}");
        Line($"n = {a.Stats.Count}, mean = {F(a.Stats.Mean)}, variance = {F(a.Stats.Variance)}, min = {F(a.Stats.Min)}, max = {F(a.Stats.Max)}");
        if (a.Deterministic)
        {
            Line("Variance is 0: every value is identical, so the variable is Deterministic (no test needed).");
            return;
        }
        if (a.Discrete)
            Line("Data are whole numbers (rounded to the minute): bins are built on half-minute edges (e.g. 1.5, 2.5, 3.5).");
        Line($"Bins with expected count < {ChiSquareTest.MinExpected:F0} are merged with a neighbour. df = bins - 1 - parameters.");
        foreach (var f in a.Fits) PrintFit(f);
        foreach (var s in a.Skipped) Line("\n" + s);

        Line("");
        Line($"SUMMARY ({a.Label})");
        Line($"{"Distribution",-14} {"Chi-sq",10} {"df",3} {"Critical",10} {"p-value",10}  Result");
        foreach (var f in a.Fits)
            Line(f.Testable
                ? $"{f.Distribution.Name,-14} {F(f.Statistic),10} {f.DegreesOfFreedom,3} {F(f.CriticalValue),10} {F(f.PValue, 6),10}  {(f.Fits ? "FITS" : "rejected")}"
                : $"{f.Distribution.Name,-14} {"-",10} {f.DegreesOfFreedom,3} {"-",10} {"-",10}  not testable (df < 1)");
        if (a.Accepted != null)
            Line($"=> {a.Label} follow the {a.Accepted.Distribution.Name} distribution (highest p-value among those that fit).");
        else
            Line($"=> No tested distribution fits {a.Label}. Treated as General (G)." +
                 (a.Closest != null ? $" Lowest chi-square among the testable ones: {a.Closest.Distribution.Name} ({F(a.Closest.Statistic)}), still rejected." : "") +
                 (a.Fits.Any(f => !f.Testable) ? " Distributions marked 'not testable' had too few bins (df < 1), so they could be neither accepted nor rejected." : ""));
    }

    public static void PrintMetrics(QueueMetrics m)
    {
        Title($"RESULTS: {m.Name} (all times in minutes)");
        Line($"lambda (arrival rate)  = {F(m.Lambda)} per min   [1 / mean inter-arrival]");
        Line($"mu (service rate)      = {F(m.Mu)} per min   [1 / mean service time]");
        foreach (var (label, value) in m.Extras) Line($"{label,-22} = {F(value)}");
        Line($"rho (utilisation)      = {F(m.Rho)}");
        Line($"Idle time (1 - rho)    = {F(m.IdleProbability)}");
        Line($"Lq (avg in queue)      = {F(m.Lq)}");
        Line($"Wq (avg wait in queue) = {F(m.Wq)} min");
        Line($"W  (avg time in system)= {F(m.W)} min");
        Line($"L  (avg in system)     = {F(m.L)}");
    }
}
