namespace QueueingModel;

public enum ModelType { MM1, MG1, GG1 }

public sealed class QueueMetrics
{
    public required string Name { get; init; }
    public required double Lambda { get; init; }
    public required double Mu { get; init; }
    public required double Rho { get; init; }
    public required double IdleProbability { get; init; }
    public required double Lq { get; init; }
    public required double Wq { get; init; }
    public required double W { get; init; }
    public required double L { get; init; }
    /// <summary>Extra model inputs shown in the report (sigma^2, Ca^2, Cs^2 ...).</summary>
    public required IReadOnlyList<(string Label, double Value)> Extras { get; init; }
}

/// <summary>Steady-state formulas for the three single-server models. Rates are per minute.</summary>
public static class QueueModels
{
    public static double Utilisation(double lambda, double mu) => lambda / mu;

    public static QueueMetrics MM1(double lambda, double mu)
    {
        double rho = lambda / mu;
        double lq = rho * rho / (1.0 - rho);
        return Finish("M/M/1", lambda, mu, rho, lq, Array.Empty<(string, double)>());
    }

    /// <param name="serviceVariance">sigma^2 = (max - min)^2 / 12</param>
    // NOTE: Lq below is exactly the formula supplied by the user. The textbook Pollaczek-Khinchine
    // result is Lq = (lambda^2 * sigma^2 + rho^2) / (2 * (1 - rho)); to use it, add rho*rho to the numerator.
    public static QueueMetrics MG1(double lambda, double mu, double serviceVariance)
    {
        double rho = lambda / mu;
        double lq = lambda * lambda * serviceVariance / (2.0 * (1.0 - rho));
        return Finish("M/G/1", lambda, mu, rho, lq, new[] { ("sigma^2 (service)", serviceVariance) });
    }

    /// <param name="arrivalVariance">sample variance of inter-arrival times</param>
    /// <param name="serviceVariance">sample variance of service times</param>
    public static QueueMetrics GG1(double lambda, double mu, double arrivalVariance, double serviceVariance)
    {
        double rho = lambda / mu;
        double ca2 = arrivalVariance / Math.Pow(1.0 / lambda, 2);
        double cs2 = serviceVariance / Math.Pow(1.0 / mu, 2);
        double lq = rho * rho * (1.0 + cs2) * (ca2 + rho * rho * cs2)
                    / (2.0 * (1.0 - rho) * (1.0 + rho * rho * cs2));
        return Finish("G/G/1", lambda, mu, rho, lq, new[] { ("Ca^2", ca2), ("Cs^2", cs2) });
    }

    // Formulas shared by all three models.
    private static QueueMetrics Finish(string name, double lambda, double mu, double rho, double lq,
                                       IReadOnlyList<(string, double)> extras)
    {
        double wq = lq / lambda;
        double w = wq + 1.0 / mu;
        return new QueueMetrics
        {
            Name = name, Lambda = lambda, Mu = mu, Rho = rho, IdleProbability = 1.0 - rho,
            Lq = lq, Wq = wq, W = w, L = lambda * w, Extras = extras
        };
    }
}
