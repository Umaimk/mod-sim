// Statistics.cs - all the calculations on the finished schedule (averages, utilization, queue length ...).
// No random numbers and no page code here, so every method can be reused alone.
using System.Globalization;
namespace QueueSim.Logic;

public static class Stats
{
    // average of anything, 0 when the list is empty
    public static double Average(IEnumerable<Customer> list, Func<Customer, double> pick)
    {
        var a = list.ToList();
        return a.Count == 0 ? 0 : a.Sum(pick) / a.Count;
    }

    // Number as text with fixed decimals. It rounds exactly like the old page did (toFixed):
    // when the next digit is 5 or more we round UP (C# alone would round 81.25 to 81.2, we want 81.3).
    public static string F(double v, int decimals = 2)
    {
        if (!double.IsFinite(v)) return v.ToString(CultureInfo.InvariantCulture);
        string exact = Math.Abs(v).ToString("F30", CultureInfo.InvariantCulture);   // exact digits of the number
        int dot = exact.IndexOf('.');
        var digits = (exact.Substring(0, dot) + exact.Substring(dot + 1, decimals)).ToCharArray();
        bool roundUp = exact[dot + 1 + decimals] >= '5';
        string prefix = "";
        if (roundUp)
        {
            int i = digits.Length - 1;
            while (i >= 0) { if (digits[i] == '9') { digits[i] = '0'; i--; } else { digits[i]++; break; } }
            if (i < 0) prefix = "1";                                                // 99.99 -> 100.00
        }
        string all = prefix + new string(digits);
        string text = decimals == 0 ? all : all.Substring(0, all.Length - decimals) + "." + all.Substring(all.Length - decimals);
        return v < 0 ? "-" + text : text;
    }

    // minute when the last customer leaves
    public static int Span(List<Customer> cs) => cs.Max(c => c.End);

    // the time servers can work = from the server start until the last customer leaves (at least 1)
    public static int Window(int span, int serverStart) => Math.Max(1, span - serverStart);

    // total minutes a server was busy (adds up all its Gantt bars)
    public static int BusyTime(List<Segment> segments, int server) =>
        segments.Where(g => g.Server == server).Sum(g => g.End - g.Start);

    // overall utilization: all busy time / (servers x window). It can never be more than 100 %.
    public static double SystemUtilization(List<Segment> segments, int servers, int window) =>
        segments.Sum(g => g.End - g.Start) / (double)(servers * window);

    // queue length over time as points [time, customers waiting], and the peak
    public static (List<int[]> Points, int Peak) QueueSeries(List<Customer> cs, List<Segment> segments)
    {
        var events = new List<(int Time, int Change)>();
        foreach (var c in cs) events.Add((c.Arrival, +1));                       // arrives: queue grows
        foreach (var g in segments)
        {
            events.Add((g.Start, -1));                                           // gets a server: queue shrinks
            if (g.End < g.Customer.End) events.Add((g.End, +1));                 // was stopped: goes back to the queue
        }
        int length = 0, peak = 0;
        var points = new List<int[]> { new[] { 0, 0 } };
        // All changes of the same minute are added together first, so the queue never shows a wrong
        // in-between value (for example a customer who arrives and starts at the same minute).
        foreach (var minute in events.GroupBy(e => e.Time).OrderBy(g => g.Key))
        {
            length += minute.Sum(e => e.Change);
            peak = Math.Max(peak, length);
            points.Add(new[] { minute.Key, length });
        }
        return (points, peak);
    }

    // numbers for the summary cards
    public static RunSummary Summary(List<Customer> cs, int span, double utilization, int peak)
    {
        int n = cs.Count, waited = cs.Count(c => c.Wait > 0);
        return new RunSummary
        {
            TotalCustomers = n,
            AvgInterArrival = n > 1 ? cs.Sum(c => c.InterArrival) / (double)(n - 1) : 0,   // customer 1 arrives at 0, so skip it
            AvgService = Average(cs, c => c.Service),
            AvgWait = Average(cs, c => c.Wait),
            AvgTurnaround = Average(cs, c => c.Turnaround),
            AvgResponse = Average(cs, c => c.Response),
            MaxWait = cs.Max(c => c.Wait),
            PeakQueue = peak,
            AvgQueueLength = cs.Sum(c => c.Wait) / (double)span,
            SystemUtilization = utilization,
            CustomersWaited = waited,
            PercentWaited = waited / (double)n * 100
        };
    }

    // averages shown at the bottom of the result table
    public static TableAverages Averages(List<Customer> cs) => new TableAverages
    {
        InterArrival = cs.Count > 1 ? cs.Sum(c => c.InterArrival) / (double)(cs.Count - 1) : 0,
        Arrival = Average(cs, c => c.Arrival),
        Service = Average(cs, c => c.Service),
        Start = Average(cs, c => c.Start),
        End = Average(cs, c => c.End),
        Wait = Average(cs, c => c.Wait),
        Turnaround = Average(cs, c => c.Turnaround),
        Response = Average(cs, c => c.Response)
    };

    // one row of the server-wise table (one server, or all servers together when server = -1)
    public static ServerRow ServerRow(List<Customer> cs, List<Segment> segments, int server, int servers, int window)
    {
        var mine = server < 0 ? cs : cs.Where(c => c.LastServer == server).ToList();
        int busy = server < 0 ? segments.Sum(g => g.End - g.Start) : BusyTime(segments, server);
        int slots = server < 0 ? servers * window : window;
        return new ServerRow
        {
            Served = mine.Count,
            Priority1 = mine.Count(c => c.Priority == 1),
            Priority2 = mine.Count(c => c.Priority == 2),
            Priority3 = mine.Count(c => c.Priority == 3),
            Busy = busy,
            Idle = slots - busy,
            Utilization = busy / (double)slots
        };
    }

    // "What if we had 1, 2, 3 ... servers?" Same customers, only the number of servers changes.
    public static List<SweepPoint> ServerSweep(List<Customer> customers, int servers, ScheduleResult current,
                                               bool priority, bool preemptive, int serverStart)
    {
        var points = new List<SweepPoint>();
        int most = Math.Min(10, Math.Max(servers + 3, 5));
        for (int k = 1; k <= most; k++)
        {
            var r = k == servers ? current : Scheduler.Run(customers, k, priority, preemptive, null, serverStart);
            int span = Math.Max(1, Span(r.Customers) - serverStart);
            points.Add(new SweepPoint
            {
                Servers = k,
                Wait = Average(r.Customers, c => c.Wait),
                Utilization = r.Customers.Sum(c => c.Service) / (double)(k * span)
            });
        }
        return points;
    }
}
