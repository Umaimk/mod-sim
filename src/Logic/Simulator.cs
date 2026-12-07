// Simulator.cs - the "boss" class. It calls the small reusable parts in the right order:
//   1. make customers (random numbers -> times)   2. schedule them   3. calculate statistics   4. give advice
namespace QueueSim.Logic;

public static class Simulator
{
    // numbers shown before the simulation is run (utilization and basic metrics)
    public static Preview GetPreview(Settings s)
    {
        int c = Math.Max(1, s.Servers);
        double gap = ModelInfo.MeanGap(s), service = ModelInfo.MeanService(s);
        double rho = service / (c * gap);
        string arrival = ModelInfo.ArrivalKind(s);
        int customers = arrival == "M" ? Poisson.BuildTable(s.ArrivalRate).Count
                                       : Math.Min(150, Math.Max(1, s.Customers));
        return new Preview
        {
            ArrivalRate = Safe(1 / gap),
            ServiceRate = Safe(1 / service),
            MeanService = Safe(service),
            Servers = c,
            ServerStart = Math.Max(0, s.ServerStart),
            Utilization = Safe(rho),
            Customers = customers,
            Stability = rho < 0.8 ? "ok" : rho < 1 ? "warn" : "bad"
        };
    }

    // the full simulation (customers can be given ready-made, for example to repeat or test a run)
    public static RunResult Run(Settings s, List<Customer>? given = null)
    {
        string arrivalKind = ModelInfo.ArrivalKind(s), serviceKind = ModelInfo.ServiceKind(s);
        bool priority = s.Priority, preemptive = priority && s.Preemptive;
        int servers = Math.Clamp(s.Servers, 1, 10);
        int serverStart = Math.Max(0, (int)Math.Floor(s.ServerStart));

        // 1. customers
        var table = arrivalKind == "M" ? Poisson.BuildTable(s.ArrivalRate) : null;
        int n = given?.Count ?? (table != null ? table.Count : Math.Min(150, Math.Max(1, s.Customers)));
        var customers = given ?? CreateCustomers(s, arrivalKind, serviceKind, table, n, priority);

        // 2. schedule
        var log = new List<string>();
        var schedule = Scheduler.Run(customers, servers, priority, preemptive, log, serverStart);
        var cs = schedule.Customers;
        var segs = schedule.Segments;

        // 3. statistics
        int span = Stats.Span(cs), window = Stats.Window(span, serverStart);
        double utilization = Stats.SystemUtilization(segs, servers, window);
        var (queue, peak) = Stats.QueueSeries(cs, segs);
        var sweep = Stats.ServerSweep(customers, servers, schedule, priority, preemptive, serverStart);

        var rows = new List<ServerRow>();
        for (int k = 0; k < servers; k++) rows.Add(Stats.ServerRow(cs, segs, k, servers, window));

        // 4. advice
        double rho = ModelInfo.MeanService(s) / (servers * ModelInfo.MeanGap(s));
        int stops = log.Count(x => x.Contains("stops"));

        return new RunResult
        {
            Servers = servers,
            ServerStart = serverStart,
            Span = span,
            Customers = cs,
            Segments = segs,
            Summary = Stats.Summary(cs, span, utilization, peak),
            ServerRows = rows,
            Total = Stats.ServerRow(cs, segs, -1, servers, window),
            Averages = Stats.Averages(cs),
            PoissonTable = table,
            Queue = queue,
            Sweep = sweep,
            Recommendations = Recommendations.Build(cs, servers, utilization, peak, rho, sweep, priority, preemptive, stops),
            PreemptionLog = log
        };
    }

    // Random numbers -> customers. Customer 1 arrives at time 0, the others arrive "previous arrival + gap".
    private static List<Customer> CreateCustomers(Settings s, string arrivalKind, string serviceKind,
                                                   List<PoissonRow>? table, int n, bool priority)
    {
        var random = new Random();                                   // new random numbers every run
        double Next() => Math.Min(0.999999, Math.Max(1e-6, random.NextDouble()));   // keep R away from 0 and 1
        var list = new List<Customer>();
        int time = 0;
        for (int i = 1; i <= n; i++)
        {
            double ra = Next();
            int gap = i == 1 ? 0 : TimeMaker.Draw(arrivalKind, true, ra, s, table);
            time += gap;
            double rs = Next();
            int service = TimeMaker.Draw(serviceKind, false, rs, s, table);
            int priorityNo = priority ? 1 + (int)Math.Floor(random.NextDouble() * 3) : 0;   // 1, 2 or 3 at random
            list.Add(new Customer
            {
                Id = i, RanArrival = ra, InterArrival = gap, Arrival = time,
                RanService = rs, Service = service, Priority = priorityNo
            });
        }
        return list;
    }

    // keeps infinity / not-a-number out of the answer
    private static double Safe(double v) => double.IsFinite(v) ? v : 1e9;
}
