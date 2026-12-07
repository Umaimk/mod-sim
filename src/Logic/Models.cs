// Models.cs - plain data classes. They only hold values, they do no calculation.
using System.Text.Json.Serialization;
namespace QueueSim.Logic;

// Everything the user types on the page. The page sends this to the program.
public class Settings
{
    public string Model { get; set; } = "MM";           // MM, MG or GG
    public bool Priority { get; set; }                   // false = FIFO, true = priority
    public bool Preemptive { get; set; }                 // only matters when Priority is true
    public int Servers { get; set; } = 1;
    public double ServerStart { get; set; }              // minute when the servers start working
    public double ArrivalRate { get; set; } = 0.4558;    // M arrivals (also used as the Poisson mean)
    public double ServiceRate { get; set; } = 0.4906;    // M service
    public string ArrivalDist { get; set; } = "U";       // G arrivals: U = Uniform, N = Normal
    public string ServiceDist { get; set; } = "N";       // G service:  U = Uniform, N = Normal
    public double ArrivalMin { get; set; } = 1;
    public double ArrivalMax { get; set; } = 5;
    public double ArrivalMean { get; set; } = 3;
    public double ArrivalStd { get; set; } = 1;
    public double ServiceMin { get; set; } = 1;
    public double ServiceMax { get; set; } = 5;
    public double ServiceMean { get; set; } = 2;
    public double ServiceStd { get; set; } = 0.5;
    public int Customers { get; set; } = 30;             // only used when arrivals are G (max 150)
}

// One customer (one row of the result table).
public class Customer
{
    // ---- values made when the customer is generated ----
    public int Id { get; set; }
    public double RanArrival { get; set; }   // random number used for the inter-arrival time
    public int InterArrival { get; set; }
    public int Arrival { get; set; }
    public double RanService { get; set; }   // random number used for the service time
    public int Service { get; set; }
    public int Priority { get; set; }        // 1 = highest ... 3 = lowest, 0 when FIFO

    // ---- values filled in by the Scheduler ----
    public int Start { get; set; }           // first time the customer gets a server
    public int End { get; set; }
    public int Wait { get; set; }            // time spent waiting in the queue
    public int Turnaround { get; set; }      // End - Arrival
    public int Response { get; set; }        // Start - Arrival
    public int LastServer { get; set; }      // server (0, 1, 2 ...) that finished the customer
    [JsonIgnore] public List<int> Servers { get; } = new();                  // every server used (a stopped customer can use two)
    public List<int> ServersUsed => Servers.Distinct().ToList();

    // ---- working values used only inside the preemptive Scheduler (not sent to the page) ----
    [JsonIgnore] public int Remaining { get; set; }   // service time still left
    [JsonIgnore] public int SegStart { get; set; }    // when the current piece of service started
    [JsonIgnore] public int SegEnd { get; set; }      // when the current piece will finish
    [JsonIgnore] public bool Ran { get; set; }        // has it already received some service?
    [JsonIgnore] public bool Fresh { get; set; }      // just arrived (only a fresh customer may stop another one)

    // A clean copy with only the generated values (so the same customers can be scheduled again).
    public Customer Copy() => new Customer
    {
        Id = Id, RanArrival = RanArrival, InterArrival = InterArrival, Arrival = Arrival,
        RanService = RanService, Service = Service, Priority = Priority
    };
}

// One bar on the Gantt chart: a customer using a server from Start to End.
public class Segment
{
    [JsonIgnore] public Customer Customer { get; }
    public int Id => Customer.Id;
    public int Server { get; }
    public int Start { get; }
    public int End { get; }
    public Segment(Customer customer, int server, int start, int end)
    { Customer = customer; Server = server; Start = start; End = end; }
}

// ---------- answers sent back to the page ----------
public class Preview
{
    public double ArrivalRate { get; set; }
    public double ServiceRate { get; set; }
    public double MeanService { get; set; }
    public int Servers { get; set; }
    public double ServerStart { get; set; }
    public double Utilization { get; set; }    // rho, 0.93 means 93 %
    public int Customers { get; set; }         // how many customers will be generated
    public string Stability { get; set; } = "ok";   // ok, warn or bad
}

public class RunSummary
{
    public int TotalCustomers { get; set; }
    public double AvgInterArrival { get; set; }
    public double AvgService { get; set; }
    public double AvgWait { get; set; }
    public double AvgTurnaround { get; set; }
    public double AvgResponse { get; set; }
    public int MaxWait { get; set; }
    public int PeakQueue { get; set; }
    public double AvgQueueLength { get; set; }
    public double SystemUtilization { get; set; }
    public int CustomersWaited { get; set; }
    public double PercentWaited { get; set; }
}

public class ServerRow
{
    public int Served { get; set; }
    public int Priority1 { get; set; }
    public int Priority2 { get; set; }
    public int Priority3 { get; set; }
    public int Busy { get; set; }
    public double Idle { get; set; }
    public double Utilization { get; set; }
}

public class TableAverages
{
    public double InterArrival { get; set; }
    public double Arrival { get; set; }
    public double Service { get; set; }
    public double Start { get; set; }
    public double End { get; set; }
    public double Wait { get; set; }
    public double Turnaround { get; set; }
    public double Response { get; set; }
}

public class SweepPoint { public int Servers { get; set; } public double Wait { get; set; } public double Utilization { get; set; } }
public class Advice { public string Title { get; set; } = ""; public string Text { get; set; } = ""; }

public class RunResult
{
    public int Servers { get; set; }
    public int ServerStart { get; set; }
    public int Span { get; set; }                        // minute when the last customer leaves
    public List<Customer> Customers { get; set; } = new();
    public List<Segment> Segments { get; set; } = new();
    public RunSummary Summary { get; set; } = new();
    public List<ServerRow> ServerRows { get; set; } = new();
    public ServerRow Total { get; set; } = new();
    public TableAverages Averages { get; set; } = new();
    public List<PoissonRow>? PoissonTable { get; set; }  // only for M arrivals
    public List<int[]> Queue { get; set; } = new();      // [time, customers waiting] points
    public List<SweepPoint> Sweep { get; set; } = new(); // average wait for 1, 2, 3 ... servers
    public List<Advice> Recommendations { get; set; } = new();
    public List<string> PreemptionLog { get; set; } = new();
}
