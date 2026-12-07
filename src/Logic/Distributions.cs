// Distributions.cs - everything about making random numbers and turning them into times.
namespace QueueSim.Logic;

// One row of the Poisson table (the table we draw in class).
public class PoissonRow
{
    public int X { get; set; }               // number of minutes between arrivals
    public double P { get; set; }            // P(x) = e^-lambda * lambda^x / x!
    public double Cumulative { get; set; }   // running total of P(x)
    public double Lookup { get; set; }       // 0 for the first row, then previous cumulative + 0.00001
}

public static class Poisson
{
    // Build the table. We stop when the cumulative probability reaches 1 (0.9995 or more).
    // So the number of rows is also the number of customers that will be generated.
    public static List<PoissonRow> BuildTable(double mean)
    {
        var rows = new List<PoissonRow>();
        double p = Math.Exp(-mean), total = 0;
        for (int x = 0; x < 90; x++)
        {
            if (x > 0) p *= mean / x;                                   // next P(x) from the previous one
            double lookup = x > 0 ? rows[x - 1].Cumulative + 0.00001 : 0;
            total += p;
            rows.Add(new PoissonRow { X = x, P = p, Cumulative = total, Lookup = lookup });
            if (total >= 0.9995) break;
        }
        return rows;
    }

    // Search the random number in the lookup column and return the minutes (x) of that row.
    public static int FindValue(List<PoissonRow> table, double randomNumber)
    {
        int value = 0;
        foreach (var row in table)
            if (row.Lookup <= randomNumber) value = row.X;
        return value;
    }
}

public static class NormalMath
{
    // Inverse of the normal curve: random number R (0 to 1) -> z value.
    public static double InverseCdf(double p)
    {
        double q = p < 0.5 ? p : 1 - p;
        double t = Math.Sqrt(-2 * Math.Log(q));
        double z = t - (2.515517 + 0.802853 * t + 0.010328 * t * t) /
                       (1 + 1.432788 * t + 0.189269 * t * t + 0.001308 * t * t * t);
        return p < 0.5 ? -z : z;
    }
}

// Turns one random number into one time (in whole minutes).
public static class TimeMaker
{
    // kind: "M" = Poisson table (arrival) / Exponential formula (service), "U" = Uniform, "N" = Normal
    public static int Draw(string kind, bool isArrival, double r, Settings s, List<PoissonRow>? table)
    {
        if (kind == "M")
        {
            if (isArrival) return Poisson.FindValue(table!, r);               // table lookup
            double meanService = 1 / Math.Max(1e-6, s.ServiceRate);
            return Math.Max(1, (int)Math.Ceiling(-meanService * Math.Log(r)));  // ROUNDUP(-mean * ln R)
        }

        double x;
        if (kind == "U")                                                       // a + (b - a) * R
        {
            double a = isArrival ? s.ArrivalMin : s.ServiceMin;
            double b = isArrival ? s.ArrivalMax : s.ServiceMax;
            x = a + (b - a) * r;
        }
        else                                                                   // mean + std * z
        {
            double mean = isArrival ? s.ArrivalMean : s.ServiceMean;
            double std = isArrival ? s.ArrivalStd : s.ServiceStd;
            x = mean + std * NormalMath.InverseCdf(r);
        }
        return isArrival ? Math.Max(0, (int)Math.Floor(x + 0.5))              // arrival gap: round
                         : Math.Max(1, (int)Math.Ceiling(x));                  // service: round up
    }
}

// Small helpers that answer "which distribution?" and "what is its mean?" for the chosen model.
public static class ModelInfo
{
    public static string ArrivalKind(Settings s) => s.Model == "GG" ? s.ArrivalDist : "M";
    public static string ServiceKind(Settings s) => s.Model == "MM" ? "M" : s.ServiceDist;

    // average time between two arrivals
    public static double MeanGap(Settings s)
    {
        string k = ArrivalKind(s);
        return k == "M" ? 1 / Math.Max(1e-6, s.ArrivalRate)
             : k == "U" ? (s.ArrivalMin + s.ArrivalMax) / 2 : s.ArrivalMean;
    }

    // average service time
    public static double MeanService(Settings s)
    {
        string k = ServiceKind(s);
        return k == "M" ? 1 / Math.Max(1e-6, s.ServiceRate)
             : k == "U" ? (s.ServiceMin + s.ServiceMax) / 2 : s.ServiceMean;
    }
}
