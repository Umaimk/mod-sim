// Scheduler.cs - decides WHICH customer uses WHICH server and WHEN.
// It knows nothing about the page or about random numbers, so it can be reused anywhere.
namespace QueueSim.Logic;

public class ScheduleResult
{
    public List<Customer> Customers { get; set; } = new();   // customers with Start, End, Wait ... filled in
    public List<Segment> Segments { get; set; } = new();     // the bars of the Gantt chart
}

public static class Scheduler
{
    // customers  : already generated (arrival and service time known)
    // priority   : false = FIFO, true = priority (1 is served first)
    // preemptive : true = a new higher priority customer can stop a running one
    // log        : (optional) a list that receives a short sentence for every stop / resume
    // serverStart: minute when all servers start working
    public static ScheduleResult Run(List<Customer> customers, int servers, bool priority,
                                     bool preemptive, List<string>? log, int serverStart)
    {
        var work = customers.Select(c => c.Copy()).ToList();   // work on copies, the input stays untouched
        var segments = new List<Segment>();

        if (preemptive) RunWithInterrupts(work, servers, serverStart, segments, log);
        else RunWithoutInterrupts(work, servers, priority, serverStart, segments);

        // note which servers each customer used, then fill the simple formulas
        foreach (var s in segments) s.Customer.Servers.Add(s.Server);
        foreach (var c in work)
        {
            c.LastServer = c.Servers.Last();
            c.Turnaround = c.End - c.Arrival;
            c.Response = c.Start - c.Arrival;
            c.Wait = c.Turnaround - c.Service;
        }
        return new ScheduleResult { Customers = work, Segments = segments };
    }

    // ---------- FIFO, or priority where nobody is ever stopped ----------
    private static void RunWithoutInterrupts(List<Customer> cs, int servers, bool priority,
                                             int serverStart, List<Segment> segments)
    {
        int n = cs.Count, next = 0, done = 0, now = 0;
        var freeAt = new int[servers];                  // time when each server becomes free
        Array.Fill(freeAt, serverStart);
        var waiting = new List<Customer>();

        while (done < n)
        {
            int t = Math.Max(freeAt.Min(), now);                              // next moment a server is free
            while (next < n && cs[next].Arrival <= t) waiting.Add(cs[next++]); // everybody who has arrived waits
            if (waiting.Count == 0)                                           // nobody waiting: jump to next arrival
            {
                t = cs[next].Arrival;
                while (next < n && cs[next].Arrival <= t) waiting.Add(cs[next++]);
            }
            now = t;

            int server = Array.FindIndex(freeAt, f => f <= t);               // first free server
            int pick = 0;                                                     // FIFO: the one who waited longest
            if (priority)                                                     // priority: best priority number first
                for (int j = 1; j < waiting.Count; j++)
                    if (waiting[j].Priority < waiting[pick].Priority) pick = j;

            var c = waiting[pick];
            waiting.RemoveAt(pick);
            c.Start = t;
            c.End = t + c.Service;
            freeAt[server] = c.End;
            segments.Add(new Segment(c, server, c.Start, c.End));
            done++;
        }
    }

    // ---------- priority where a new higher priority customer can stop a running one ----------
    // Rules (as told in class):
    //  1. If a server is idle, the new customer simply takes it.
    //  2. If all servers are busy, the new customer stops the FIRST server that runs a lower priority customer.
    //  3. The stopped customer goes back to waiting and continues (with the time it has left) on whichever server frees first.
    //  4. Only a customer who has just arrived can stop someone.
    private static void RunWithInterrupts(List<Customer> cs, int servers, int serverStart,
                                          List<Segment> segments, List<string>? log)
    {
        const int Never = int.MaxValue;
        int n = cs.Count, next = 0, done = 0, time = 0;
        bool started = serverStart <= 0;                 // have the servers started working yet?
        var running = new Customer?[servers];            // who is on each server (null = idle)
        var waiting = new List<Customer>();

        // close the piece of service that was running on a server
        void StopPiece(int server, Customer c)
        {
            if (time > c.SegStart)
            {
                segments.Add(new Segment(c, server, c.SegStart, time));
                c.Ran = true;
            }
        }

        // is a better to serve first than b?  (priority, then arrival time, then id)
        bool IsBetter(Customer a, Customer b) =>
            a.Priority < b.Priority ||
            a.Priority == b.Priority && (a.Arrival < b.Arrival || a.Arrival == b.Arrival && a.Id < b.Id);

        // give waiting customers to servers as long as it is possible
        void Dispatch()
        {
            for (;;)
            {
                if (!started || waiting.Count == 0) return;
                int idle = Array.FindIndex(running, r => r == null);

                int best = -1;                                      // best waiting customer
                for (int j = 0; j < waiting.Count; j++)
                {
                    var a = waiting[j];
                    if (idle < 0 && !a.Fresh) continue;             // all busy: only a fresh customer may stop someone
                    if (best < 0 || IsBetter(a, waiting[best])) best = j;
                }
                if (best < 0) return;
                var b = waiting[best];

                int server = idle;
                if (server < 0)                                     // no idle server: try to stop someone
                {
                    int w = Array.FindIndex(running, r => r!.Priority > b.Priority);   // first server with lower priority
                    if (w < 0) return;                                                  // nobody to stop, so b waits
                    var stopped = running[w]!;
                    stopped.Fresh = false;
                    StopPiece(w, stopped);
                    stopped.Remaining = stopped.SegEnd - time;      // time still left
                    waiting.Add(stopped);
                    server = w;
                    log?.Add($"t={time}: C{b.Id} (priority {b.Priority}) stops C{stopped.Id} (priority {stopped.Priority}) on Server {w + 1}");
                }

                waiting.Remove(b);
                b.SegStart = time;
                b.SegEnd = time + b.Remaining;
                if (b.Ran) log?.Add($"t={time}: C{b.Id} resumes on Server {server + 1} with {b.Remaining} min left");
                running[server] = b;
            }
        }

        while (done < n)
        {
            int nextArrival = next < n ? cs[next].Arrival : Never;
            int nextFinish = Never, finishing = -1;                 // the running customer that ends first
            for (int i = 0; i < servers; i++)
                if (running[i] != null && running[i]!.SegEnd < nextFinish) { nextFinish = running[i]!.SegEnd; finishing = i; }

            if (!started && serverStart <= Math.Min(nextArrival, nextFinish))   // event 1: servers start working
            {
                time = serverStart; started = true;
                if (nextArrival > time) Dispatch();                 // if someone arrives at the same minute, handle that first
            }
            else if (nextFinish <= nextArrival)                     // event 2: a customer finishes
            {
                time = nextFinish;
                var c = running[finishing]!;
                StopPiece(finishing, c);
                c.End = time;
                running[finishing] = null;
                done++;
                if (nextArrival > time) Dispatch();
            }
            else                                                    // event 3: customer(s) arrive
            {
                time = nextArrival;
                while (next < n && cs[next].Arrival == time)
                {
                    var v = cs[next++];
                    v.Remaining = v.Service; v.Fresh = true;
                    waiting.Add(v);
                }
                Dispatch();
                foreach (var v in cs) v.Fresh = false;
            }
        }

        // the first start is the start of the first piece
        foreach (var c in cs) c.Start = segments.Where(g => g.Customer == c).Min(g => g.Start);
    }
}
