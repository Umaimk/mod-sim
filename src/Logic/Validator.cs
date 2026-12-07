// Validator.cs - checks the user's numbers BEFORE the simulation runs.
// Wrong input now gives a clear message instead of a silent change, a frozen page or an error.
namespace QueueSim.Logic;

// The biggest and smallest values the simulator accepts.
public static class Limits
{
    public const int MaxServers = 10;
    public const int MaxCustomers = 150;        // used when arrivals are G (formula)
    public const double MaxMinutes = 500;       // biggest time value allowed (keeps the Gantt chart a sensible size)
    public const double MaxServerStart = 1440;  // one day in minutes
}

public static class Validator
{
    // Returns a list of problems. An empty list means everything is fine.
    public static List<string> Check(Settings s)
    {
        var errors = new List<string>();

        if (s.Model != "MM" && s.Model != "MG" && s.Model != "GG") { errors.Add("Model must be M/M/c, M/G/c or G/G/c."); return errors; }
        if (s.Servers < 1 || s.Servers > Limits.MaxServers)
            errors.Add($"Servers must be between 1 and {Limits.MaxServers}.");
        if (!(s.ServerStart >= 0 && s.ServerStart <= Limits.MaxServerStart))
            errors.Add($"Servers start at must be between 0 and {Limits.MaxServerStart} minutes.");

        string arrival = ModelInfo.ArrivalKind(s);
        CheckTimes(errors, "Arrival", arrival, s.ArrivalRate, s.ArrivalMin, s.ArrivalMax, s.ArrivalMean, s.ArrivalStd);
        CheckTimes(errors, "Service", ModelInfo.ServiceKind(s), s.ServiceRate, s.ServiceMin, s.ServiceMax, s.ServiceMean, s.ServiceStd);

        // the number of customers is only typed in when arrivals come from a formula
        if (arrival != "M" && (s.Customers < 1 || s.Customers > Limits.MaxCustomers))
            errors.Add($"Customers to generate must be between 1 and {Limits.MaxCustomers}.");

        return errors;
    }

    // Checks the numbers of one side (arrival or service) for the distribution that is in use.
    private static void CheckTimes(List<string> errors, string name, string kind,
                                   double rate, double min, double max, double mean, double std)
    {
        double most = Limits.MaxMinutes;
        if (kind == "M")
        {
            if (!(rate >= 1 / most))
                errors.Add($"{name} rate must be more than 0 (at least {1 / most}).");
        }
        else if (kind == "U")
        {
            if (min < 0 || max < 0) errors.Add($"{name} Uniform: minimum and maximum cannot be negative.");
            else if (min > max) errors.Add($"{name} Uniform: minimum cannot be bigger than maximum.");
            else if (max <= 0) errors.Add($"{name} Uniform: maximum must be more than 0.");
            else if (max > most) errors.Add($"{name} Uniform: maximum cannot be more than {most} minutes.");
        }
        else if (kind == "N")
        {
            if (!(mean > 0 && mean <= most)) errors.Add($"{name} Normal: mean must be more than 0 and at most {most} minutes.");
            if (!(std >= 0 && std <= most)) errors.Add($"{name} Normal: standard deviation must be between 0 and {most}.");
        }
        else errors.Add($"{name} distribution must be Uniform or Normal.");
    }
}
