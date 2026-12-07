// Recommendations.cs - turns the numbers into short advice (a title and one or two sentences).
using static QueueSim.Logic.Stats;
namespace QueueSim.Logic;

public static class Recommendations
{
    public static List<Advice> Build(List<Customer> cs, int servers, double utilization, int peak, double rho,
                                     List<SweepPoint> sweep, bool priority, bool preemptive, int stops)
    {
        var list = new List<Advice>();
        double avgService = Average(cs, c => c.Service), avgWait = Average(cs, c => c.Wait);
        var more = sweep.FirstOrDefault(p => p.Servers == servers + 1);   // result with one more server
        var fewer = sweep.FirstOrDefault(p => p.Servers == servers - 1);  // result with one server less

        // 1. servers
        if (utilization >= 0.85 || avgWait > avgService)
            list.Add(new Advice
            {
                Title = "Consider adding a server",
                Text = more != null
                    ? $"With {servers + 1} servers the average wait would fall from {F(avgWait)} to {F(more.Wait)} min ({(avgWait > 0 ? F((1 - more.Wait / avgWait) * 100, 0) : "0")}% lower) and utilization would be {F(more.Utilization * 100, 1)}%."
                    : "The maximum of 10 servers is already used, so reduce service time instead."
            });
        else if (utilization < 0.5 && servers > 1 && fewer != null)
            list.Add(new Advice
            {
                Title = "A server may be spare",
                Text = $"Utilization is only {F(utilization * 100, 1)}%. With {servers - 1} servers the average wait would be {F(fewer.Wait)} min (now {F(avgWait)}) at {F(fewer.Utilization * 100, 1)}% utilization."
            });
        else
            list.Add(new Advice
            {
                Title = "Servers look adequate",
                Text = $"Utilization {F(utilization * 100, 1)}% and average wait {F(avgWait)} min are acceptable for {servers} server(s)."
            });

        // 2. target numbers
        list.Add(new Advice
        {
            Title = "Target metrics",
            Text = $"Utilization 75 to 85% (now {F(utilization * 100, 1)}%). Average wait at most the average service time of {F(avgService)} min (now {F(avgWait)} min). Peak queue at most 3 customers (now {peak})."
        });

        // 3. faster service
        if (utilization >= 0.85 || avgWait > 2 * avgService)
            list.Add(new Advice
            {
                Title = "Reduce service time",
                Text = $"A 10% faster service (for example an express lane for short jobs) lowers ρ from {F(rho * 100, 1)}% to {F(rho * 90, 1)}%."
            });

        // 4. priority
        if (priority)
        {
            var w = new double[3];
            for (int p = 1; p <= 3; p++) w[p - 1] = Average(cs.Where(c => c.Priority == p), c => c.Wait);
            string text = $"Average wait is {F(w[0])} min for priority 1, {F(w[1])} for priority 2 and {F(w[2])} for priority 3.";
            if (w[0] > 0 && w[2] > 2 * w[0]) text += " Priority 3 waits much longer, so consider an extra server.";
            if (preemptive) text += $" There were {stops} preemptions, and each one delays the interrupted customer.";
            list.Add(new Advice { Title = "Priority impact", Text = text });
        }
        return list;
    }
}
