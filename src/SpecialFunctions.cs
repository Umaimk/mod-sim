namespace QueueingModel;

/// <summary>Numerical routines needed for the chi-square test (no external packages).</summary>
public static class SpecialFunctions
{
    // ln(Gamma(x)) - Lanczos approximation (g=7, n=9).
    private static readonly double[] LanczosCoef =
    {
        0.99999999999980993, 676.5203681218851, -1259.1392167224028,
        771.32342877765313, -176.61502916214059, 12.507343278686905,
        -0.13857109526572012, 9.9843695780195716e-6, 1.5056327351493116e-7
    };

    public static double LogGamma(double x)
    {
        if (x < 0.5)
            return Math.Log(Math.PI / Math.Abs(Math.Sin(Math.PI * x))) - LogGamma(1.0 - x);

        x -= 1.0;
        double a = LanczosCoef[0];
        double t = x + 7.5;
        for (int i = 1; i < LanczosCoef.Length; i++)
            a += LanczosCoef[i] / (x + i);
        return 0.5 * Math.Log(2 * Math.PI) + (x + 0.5) * Math.Log(t) - t + Math.Log(a);
    }

    /// <summary>Regularised lower incomplete gamma function P(a, x).</summary>
    public static double GammaP(double a, double x)
    {
        if (x <= 0) return 0.0;
        return x < a + 1.0 ? GammaSeries(a, x) : 1.0 - GammaContinuedFraction(a, x);
    }

    private static double GammaSeries(double a, double x)
    {
        double sum = 1.0 / a, term = sum, ap = a;
        for (int n = 0; n < 1000; n++)
        {
            ap += 1.0;
            term *= x / ap;
            sum += term;
            if (Math.Abs(term) < Math.Abs(sum) * 1e-14) break;
        }
        return sum * Math.Exp(-x + a * Math.Log(x) - LogGamma(a));
    }

    private static double GammaContinuedFraction(double a, double x)
    {
        const double tiny = 1e-300;
        double b = x + 1.0 - a;
        double c = 1.0 / tiny;
        double d = 1.0 / b;
        double h = d;
        for (int i = 1; i < 1000; i++)
        {
            double an = -i * (i - a);
            b += 2.0;
            d = an * d + b; if (Math.Abs(d) < tiny) d = tiny;
            c = b + an / c; if (Math.Abs(c) < tiny) c = tiny;
            d = 1.0 / d;
            double delta = d * c;
            h *= delta;
            if (Math.Abs(delta - 1.0) < 1e-14) break;
        }
        return Math.Exp(-x + a * Math.Log(x) - LogGamma(a)) * h;
    }

    /// <summary>Error function, via erf(z) = sign(z) * P(1/2, z^2).</summary>
    public static double Erf(double z) => Math.Sign(z) * GammaP(0.5, z * z);

    /// <summary>Standard normal CDF.</summary>
    public static double NormalCdf(double x, double mean, double sd) =>
        0.5 * (1.0 + Erf((x - mean) / (sd * Math.Sqrt(2.0))));

    /// <summary>Chi-square cumulative distribution function.</summary>
    public static double ChiSquareCdf(double x, int df) => GammaP(df / 2.0, x / 2.0);

    /// <summary>Right-tail critical value: the x with P(X &gt; x) = alpha (bisection on the CDF).</summary>
    public static double ChiSquareCritical(double alpha, int df)
    {
        double target = 1.0 - alpha;
        double lo = 0.0, hi = Math.Max(1.0, df);
        while (ChiSquareCdf(hi, df) < target) hi *= 2.0;
        for (int i = 0; i < 200; i++)
        {
            double mid = 0.5 * (lo + hi);
            if (ChiSquareCdf(mid, df) < target) lo = mid; else hi = mid;
        }
        return 0.5 * (lo + hi);
    }
}
