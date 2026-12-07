// SimulatorPage.cs - the "Simulator" page.
// UI only: this page draws. All calculations are done by the C# files in the src/Logic folder.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using QueueSim.Logic;
using static QueueingModel.Desktop.Theme;

namespace QueueingModel.Desktop;

internal sealed class SimulatorPage
{
    public VStack Root { get; } = new VStack(S(24), S(14));

    // one number box with its label; Active = the box is on screen for the chosen model
    private sealed class NumField
    {
        public TextBox Box = null!;
        public string Label = "";
        public bool Active = true;
    }

    private readonly Dictionary<string, NumField> num = new Dictionary<string, NumField>();
    private readonly List<(Field Wrapper, NumField? Num, Func<bool> Rule)> rules = new List<(Field, NumField?, Func<bool>)>();
    private readonly Flow fields = new Flow(S(236), S(14), S(8));
    private readonly Card mechanismCard, modelCard;
    private readonly VStack preemptiveRadios = new VStack(0, S(4));
    private readonly ComboBox arrivalDist, serviceDist;
    private readonly WrapLabel sourceNote, stabilityLabel, errorLabel;
    private readonly Flow metricTiles = new Flow(S(190), S(8), S(8));
    private readonly Card metricsCard;
    private readonly VStack results = new VStack(0, S(12));

    private string model = "MM";
    private bool priority, preemptive;
    private bool loading = true;
    private Preview? preview;
    private bool runPriority, runPreemptive;

    private readonly RadioButton fifoRadio, priorityRadio, nonPreRadio, preRadio, mmRadio, mgRadio, ggRadio;

    public SimulatorPage()
    {
        Root.Add(new WrapLabel("General discrete-event simulator: FIFO or priority, M/M/c, M/G/c and G/G/c with any number of servers. Times are in minutes.", Theme.Body, Muted));

        // ---- 1. mechanism ----
        mechanismCard = new Card("1. Mechanism");
        var mech = new VStack(0, S(4));
        fifoRadio = mech.Add(Ui.MakeRadio("Standard (FIFO)", true, () => { priority = false; preemptive = false; Changed(); }));
        priorityRadio = mech.Add(Ui.MakeRadio("Priority (1 highest, 2 medium, 3 lowest, assigned randomly)", false, () => { priority = true; Changed(); }));
        mechanismCard.Add(mech);
        nonPreRadio = preemptiveRadios.Add(Ui.MakeRadio("Non-preemptive (a started service is never interrupted)", true, () => { preemptive = false; Changed(); }));
        preRadio = preemptiveRadios.Add(Ui.MakeRadio("Preemptive resume (a higher priority customer takes the server, the interrupted one continues later)", false, () => { preemptive = true; Changed(); }));
        mechanismCard.Add(preemptiveRadios);
        Root.Add(mechanismCard);

        // ---- 2. queue model ----
        modelCard = new Card("2. Queue model");
        var modelRow = new Flow(0, S(22), S(8));
        mmRadio = modelRow.Add(Ui.MakeRadio("M/M/c", true, () => { model = "MM"; Changed(); }));
        mgRadio = modelRow.Add(Ui.MakeRadio("M/G/c", false, () => { model = "MG"; Changed(); }));
        ggRadio = modelRow.Add(Ui.MakeRadio("G/G/c", false, () => { model = "GG"; Changed(); }));
        modelRow.Add(Ui.MakeButton("Hospital example", false, (_, _) => HospitalExample()));
        modelCard.Add(modelRow);

        arrivalDist = Ui.MakeCombo(new[] { "Uniform", "Normal" }, "Uniform");
        serviceDist = Ui.MakeCombo(new[] { "Uniform", "Normal" }, "Normal");
        AddNum("servers", "Servers (c, 1 to 10)", "1", () => true);
        AddNum("serverStart", "Servers start at (min, 0 = start)", "0", () => true);
        AddNum("arrivalRate", "Arrival rate λ (customers/min)", "0.4558", () => model != "GG");
        AddNum("serviceRate", "Service rate μ (customers/min)", "0.4906", () => model == "MM");
        AddCombo("Arrival distribution", arrivalDist, () => model == "GG");
        AddNum("arrivalMin", "Arrival minimum (a)", "1", () => model == "GG" && ArrivalKind() == "U");
        AddNum("arrivalMax", "Arrival maximum (b)", "5", () => model == "GG" && ArrivalKind() == "U");
        AddNum("arrivalMean", "Arrival mean", "3", () => model == "GG" && ArrivalKind() == "N");
        AddNum("arrivalStd", "Arrival std deviation", "1", () => model == "GG" && ArrivalKind() == "N");
        AddCombo("Service distribution", serviceDist, () => model != "MM");
        AddNum("serviceMin", "Service minimum (a)", "1", () => model != "MM" && ServiceKind() == "U");
        AddNum("serviceMax", "Service maximum (b)", "5", () => model != "MM" && ServiceKind() == "U");
        AddNum("serviceMean", "Service mean", "2", () => model != "MM" && ServiceKind() == "N");
        AddNum("serviceStd", "Service std deviation", "0.5", () => model != "MM" && ServiceKind() == "N");
        AddNum("customers", "Customers to generate (max 150)", "30", () => model == "GG");
        modelCard.Add(fields);
        sourceNote = modelCard.Add(new WrapLabel("", Theme.Small, Muted));
        Root.Add(modelCard);

        // ---- utilization and basic metrics ----
        metricsCard = new Card("Utilization and basic metrics");
        metricsCard.Add(metricTiles);
        stabilityLabel = metricsCard.Add(new WrapLabel("", Theme.Bold, Good));
        errorLabel = metricsCard.Add(new WrapLabel("", Theme.Body, Bad));
        var runRow = new Flow();
        runRow.Add(Ui.MakeButton("Run simulation", true, (_, _) => Run()));
        metricsCard.Add(runRow);
        Root.Add(metricsCard);
        Root.Add(results);

        loading = false;
        Changed();
    }

    // ================================================================ fields
    private void AddNum(string key, string label, string initial, Func<bool> rule)
    {
        var f = new NumField { Label = label, Box = Ui.MakeBox(initial) };
        f.Box.TextChanged += (_, _) => { if (!loading) Sync(); };
        f.Box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Run(); } };
        num[key] = f;
        var wrapper = new Field(label, f.Box);
        fields.Add(wrapper);
        rules.Add((wrapper, f, rule));
    }

    private void AddCombo(string label, ComboBox combo, Func<bool> rule)
    {
        combo.SelectedIndexChanged += (_, _) => { if (!loading) Changed(); };
        var wrapper = new Field(label, combo);
        fields.Add(wrapper);
        rules.Add((wrapper, null, rule));
    }

    private string ArrivalKind() => arrivalDist.SelectedItem?.ToString() == "Normal" ? "N" : "U";
    private string ServiceKind() => serviceDist.SelectedItem?.ToString() == "Normal" ? "N" : "U";

    private void SetText(string key, string text) => num[key].Box.Text = text;

    // the model, mechanism or a distribution changed: show the right fields, then refresh the preview
    private void Changed()
    {
        if (loading) return;
        preemptive = priority && preemptive;
        mechanismCard.SetShown(preemptiveRadios, priority);
        foreach (var (wrapper, field, rule) in rules)
        {
            bool on = rule();
            fields.SetShown(wrapper, on);
            if (field != null) field.Active = on;
        }
        Sync();
    }

    // ================================================================ settings
    private static bool TryNumber(string text, out double value) =>
        double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private Settings ReadSettings(List<string> problems)
    {
        var d = new Settings();
        double Get(string key, double fallback)
        {
            var f = num[key];
            if (TryNumber(f.Box.Text, out var v) && !double.IsNaN(v) && !double.IsInfinity(v)) return v;
            if (f.Active) problems.Add(f.Label + " must be a number.");
            return fallback;
        }
        int GetInt(string key, int fallback)
        {
            double v = Get(key, fallback);
            if (v != Math.Floor(v) && num[key].Active) { problems.Add(num[key].Label + " must be a whole number."); return fallback; }
            return (int)Math.Max(int.MinValue / 2, Math.Min(int.MaxValue / 2, v));
        }
        return new Settings
        {
            Model = model,
            Priority = priority,
            Preemptive = priority && preemptive,
            Servers = GetInt("servers", d.Servers),
            ServerStart = Get("serverStart", d.ServerStart),
            ArrivalRate = Get("arrivalRate", d.ArrivalRate),
            ServiceRate = Get("serviceRate", d.ServiceRate),
            ArrivalDist = ArrivalKind(),
            ServiceDist = ServiceKind(),
            ArrivalMin = Get("arrivalMin", d.ArrivalMin), ArrivalMax = Get("arrivalMax", d.ArrivalMax),
            ArrivalMean = Get("arrivalMean", d.ArrivalMean), ArrivalStd = Get("arrivalStd", d.ArrivalStd),
            ServiceMin = Get("serviceMin", d.ServiceMin), ServiceMax = Get("serviceMax", d.ServiceMax),
            ServiceMean = Get("serviceMean", d.ServiceMean), ServiceStd = Get("serviceStd", d.ServiceStd),
            Customers = GetInt("customers", d.Customers)
        };
    }

    // returns the settings, or null (with the message shown on the page) when something is wrong
    private Settings? Valid(out string? error)
    {
        var problems = new List<string>();
        var s = ReadSettings(problems);
        if (problems.Count == 0) problems.AddRange(Validator.Check(s));
        error = problems.Count > 0 ? "Please fix: " + string.Join(" ", problems) : null;
        return problems.Count == 0 ? s : null;
    }

    // ---- refresh the preview (numbers shown before the run); old results are cleared ----
    private void Sync()
    {
        results.Clear();
        preview = null;
        string? error = null;
        var s = Valid(out error);
        if (s != null)
        {
            try { preview = Simulator.GetPreview(s); }
            catch (Exception ex) { error = ex.Message; }
        }
        ShowPreview(s, error);
        AutoPanel.Reflow(Root);
    }

    private void ShowPreview(Settings? s, string? error)
    {
        metricTiles.Clear();
        if (preview != null)
        {
            foreach (var (value, label) in Metrics(preview)) metricTiles.Add(new Tile(value, label));
            string text; Color color;
            if (preview.Stability == "ok") { text = "Stable: ρ < 1, the queue stays under control."; color = Good; }
            else if (preview.Stability == "warn") { text = "Stable but congested: ρ is close to 1, long waits are expected."; color = Warn; }
            else { text = "Unstable: ρ ≥ 1, the queue keeps growing while customers arrive."; color = Bad; }
            stabilityLabel.Text = text;
            stabilityLabel.ForeColor = color;
        }
        metricsCard.SetShown(stabilityLabel, preview != null);
        metricsCard.SetShown(metricTiles, preview != null);
        errorLabel.Text = error ?? "";
        metricsCard.SetShown(errorLabel, error != null);
        sourceNote.Text = s != null ? SourceNote(s) : "";
        modelCard.SetShown(sourceNote, s != null);
    }

    private static IEnumerable<(string, string)> Metrics(Preview p)
    {
        yield return (Fmt.F(p.ArrivalRate, 4) + "/min", "Arrival rate λ");
        yield return (Fmt.F(p.ServiceRate, 4) + "/min", "Service rate μ per server");
        yield return (Fmt.F(p.MeanService) + " min", "Mean service time");
        yield return (p.Servers.ToString(), "Servers c");
        yield return (Fmt.F(p.ServerStart, 0).TrimEnd('.') + " min", "Servers start at");
        yield return (Fmt.F(p.Utilization * 100, 1) + "%", "Utilization ρ = arrival rate ÷ (c × service rate)");
        yield return (p.Customers.ToString(), "Customers generated");
    }

    private string SourceNote(Settings s)
    {
        string k1 = ModelInfo.ArrivalKind(s), k2 = ModelInfo.ServiceKind(s);
        int nc = preview?.Customers ?? 0;
        string Formula(string k) => k == "U" ? "Uniform, x = a + (b−a)·R" : "Normal, z = Φ⁻¹(R) and x = mean + σ·z";
        string arrivals = k1 == "M"
            ? $"Arrivals: Poisson cumulative table, P(x) = e^−λ·λ^x / x! with λ = {Fmt.F(s.ArrivalRate, 4)}. Lookup = previous cumulative probability + 0.00001 (first row 0). A random number is searched in the lookup column to give the minutes between arrivals, and customer 1 arrives at time 0. Generation stops when the cumulative probability reaches 1, giving {nc} rows, so {nc} customers are generated and then their service times are generated."
            : $"Arrivals: {Formula(k1)}. You choose how many customers to generate.";
        string service = k2 == "M"
            ? "Service: x = ROUNDUP(−(1/μ)·ln(R)), where 1/μ is the mean service time."
            : $"Service: {Formula(k2)}.";
        return arrivals + Environment.NewLine + service;
    }

    // ================================================================ buttons
    private void HospitalExample()
    {
        loading = true;
        model = "MM"; priority = false; preemptive = false;
        mmRadio.Checked = true; fifoRadio.Checked = true; nonPreRadio.Checked = true;
        SetText("servers", "1"); SetText("serverStart", "120"); SetText("arrivalRate", "0.4558"); SetText("serviceRate", "0.4906");
        loading = false;
        Changed();
    }

    // called by the Queuing model analysis page ("Open in Simulator with these values")
    public void ApplyFromAnalysis(double lambda, double mu, double serverStart)
    {
        if (lambda <= 0) return;
        loading = true;
        SetText("arrivalRate", lambda.ToString("R", CultureInfo.InvariantCulture));
        if (mu > 0) SetText("serviceRate", mu.ToString("R", CultureInfo.InvariantCulture));
        SetText("serverStart", serverStart.ToString("R", CultureInfo.InvariantCulture));
        loading = false;
        Changed();
    }

    public void Run()
    {
        var s = Valid(out var error);
        if (s == null) { ShowPreview(null, error); AutoPanel.Reflow(Root); return; }
        RunResult res;
        try { res = Simulator.Run(s); }
        catch (Exception ex) { ShowPreview(s, ex.Message); AutoPanel.Reflow(Root); return; }
        runPriority = s.Priority;
        runPreemptive = s.Priority && s.Preemptive;
        BuildResults(res);
        AutoPanel.Reflow(Root);
        for (Control? p = Root; p != null; p = p.Parent)
            if (p is PageHost h) { h.ScrollToTopOf(results); break; }
    }

    // ================================================================ results
    private void BuildResults(RunResult res)
    {
        results.Clear();

        // summary
        var summary = new Card("Simulation summary");
        var tiles = new Flow(S(170), S(8), S(8));
        foreach (var (value, label) in SummaryCards(res.Summary)) tiles.Add(new Tile(value, label));
        summary.Add(tiles);
        results.Add(summary);

        // server-wise performance
        var serverCard = new Card("Server-wise performance");
        var head = new List<string> { "Server", "Customers served" };
        if (runPriority) head.AddRange(new[] { "Priority 1", "Priority 2", "Priority 3" });
        head.AddRange(new[] { "Busy (min)", "Idle (min)", "Utilization" });
        var rows = new List<string[]>();
        for (int i = 0; i < res.ServerRows.Count; i++) rows.Add(ServerLine(res.ServerRows[i], "Server " + (i + 1)));
        serverCard.Add(Ui.MakeTable(head.ToArray(), rows, ServerLine(res.Total, "All servers")));
        results.Add(serverCard);

        // Gantt chart
        var gantt = new Card("Server Gantt chart");
        gantt.Add(new LegendBar(LegendItems()));
        gantt.Add(new GanttHost(new GanttChart(res, runPriority)));
        if (runPreemptive)
        {
            string note = res.PreemptionLog.Count == 0
                ? "No preemption happened in this run."
                : "* = resumed after preemption (dashed outline)" + Environment.NewLine + "Preemption log" + Environment.NewLine +
                  string.Join(Environment.NewLine, res.PreemptionLog.Take(40)) +
                  (res.PreemptionLog.Count > 40 ? Environment.NewLine + $"... and {res.PreemptionLog.Count - 40} more" : "");
            gantt.Add(new WrapLabel(note, Theme.Small, Muted));
        }
        results.Add(gantt);

        // Poisson table
        if (res.PoissonTable != null)
        {
            var poisson = new Card("Poisson cumulative probability table (arrival lookup)");
            var prow = res.PoissonTable.Select(w => new[] { w.X.ToString(), Fmt.F(w.P, 5), Fmt.F(w.Cumulative, 5), Fmt.F(w.Lookup, 5) }).ToList();
            poisson.Add(Ui.MakeTable(new[] { "No. of mins between arrivals (x)", "P(x) = e^-λ·λ^x / x!", "Cumulative probability = Σ P(x)", "Cumulative probability LOOKUP" }, prow, null, 12));
            results.Add(poisson);
        }

        // result table
        var tableCard = new Card("Result table");
        var h2 = new List<string> { "Customer", "Ran# (interarrival)", "Interarrival time", "Arrival" };
        if (runPriority) h2.Add("Priority");
        h2.AddRange(new[] { "Ran# (service)", "Service", "Start", "End", "Wait", "Turnaround", "Response", "Server" });
        var crow = new List<string[]>();
        foreach (var u in res.Customers)
        {
            var cells = new List<string> { u.Id.ToString(), Fmt.F(u.RanArrival), u.InterArrival.ToString(), u.Arrival.ToString() };
            if (runPriority) cells.Add(u.Priority.ToString());
            cells.AddRange(new[] { Fmt.F(u.RanService), u.Service.ToString(), u.Start.ToString(), u.End.ToString(), u.Wait.ToString(), u.Turnaround.ToString(), u.Response.ToString(),
                                   string.Join(", ", u.ServersUsed.Select(sv => sv + 1)) });
            crow.Add(cells.ToArray());
        }
        var a = res.Averages;
        var foot = new List<string> { "Average", "", Fmt.F(a.InterArrival), Fmt.F(a.Arrival) };
        if (runPriority) foot.Add("");
        foot.AddRange(new[] { "", Fmt.F(a.Service), Fmt.F(a.Start), Fmt.F(a.End), Fmt.F(a.Wait), Fmt.F(a.Turnaround), Fmt.F(a.Response), "" });
        tableCard.Add(Ui.MakeTable(h2.ToArray(), crow, foot.ToArray(), 14));
        results.Add(tableCard);

        // charts
        ChartCard("Time vs number of arrivals", null, new LineChart(ArrivalSeries(res), "Number of arrivals", "Time (min)"));
        ChartCard("Waiting time in queue vs customer number", LegendItems(), new LineChart(ByPriority(res, u => u.Wait), "Customer number", "Wait in queue (min)"));
        ChartCard("Turnaround time (departure minus arrival) vs customer number", LegendItems(), new LineChart(ByPriority(res, u => u.Turnaround), "Customer number", "Departure minus arrival (min)"));
        ChartCard("Queue length over time", null, new LineChart(QueueSeries(res), "Time (min)", "Customers waiting", true));
        ChartCard("Waiting time vs number of servers",
                  null,
                  new LineChart(SweepSeries(res), "Number of servers", "Avg wait in queue (min)", false, res.Sweep.Select(x => (double)x.Servers).ToList()),
                  "Same customers and same random numbers, only the number of servers changes, so you can see how much each extra server helps.");

        // recommendations
        var rec = new Card("Recommendations");
        foreach (var advice in res.Recommendations)
        {
            var box = new VStack(S(10), S(3)) { BackColor = Canvas };
            box.Add(new WrapLabel(advice.Title, Theme.Bold, Theme.Text));
            box.Add(new WrapLabel(advice.Text, Theme.Body, Theme.Text));
            rec.Add(box);
        }
        results.Add(rec);
    }

    private void ChartCard(string title, List<(Color, string)>? legend, LineChart chart, string? note = null)
    {
        var card = new Card(title);
        if (note != null) card.Add(new WrapLabel(note, Theme.Small, Muted));
        if (legend != null) card.Add(new LegendBar(legend));
        card.Add(chart);
        results.Add(card);
    }

    private string[] ServerLine(ServerRow x, string name)
    {
        var cells = new List<string> { name, x.Served.ToString() };
        if (runPriority) cells.AddRange(new[] { x.Priority1.ToString(), x.Priority2.ToString(), x.Priority3.ToString() });
        cells.AddRange(new[] { x.Busy.ToString(), Fmt.F(x.Idle, 0).TrimEnd('.'), Fmt.F(x.Utilization * 100, 1) + "%" });
        return cells.ToArray();
    }

    private static IEnumerable<(string, string)> SummaryCards(RunSummary m)
    {
        yield return (m.TotalCustomers.ToString(), "Total customers");
        yield return (Fmt.F(m.AvgInterArrival), "Avg inter-arrival");
        yield return (Fmt.F(m.AvgService), "Avg service");
        yield return (Fmt.F(m.AvgWait), "Avg wait in queue");
        yield return (Fmt.F(m.AvgTurnaround), "Avg turnaround");
        yield return (Fmt.F(m.AvgResponse), "Avg response");
        yield return (m.MaxWait.ToString(), "Max wait");
        yield return (m.PeakQueue.ToString(), "Peak queue length");
        yield return (Fmt.F(m.AvgQueueLength), "Avg queue length");
        yield return (Fmt.F(m.SystemUtilization * 100, 1) + "%", "System utilization");
        yield return (m.CustomersWaited + " (" + Fmt.F(m.PercentWaited, 0) + "%)", "Customers who waited");
    }

    // colour key above the charts
    private List<(Color, string)> LegendItems()
    {
        if (!runPriority) return new List<(Color, string)> { (Series[0], "Standard (no priority)") };
        return new List<(Color, string)> { (Series[1], "Priority 1"), (Series[2], "Priority 2"), (Series[3], "Priority 3") };
    }

    // ================================================================ chart data
    private static List<PlotSeries> ArrivalSeries(RunResult res) =>
        new List<PlotSeries> { new PlotSeries(Series[0], res.Customers.Select((u, i) => ((double)(i + 1), (double)u.Arrival)).ToList()) };

    // one line per priority (or a single line for FIFO): customer number against the chosen value
    private List<PlotSeries> ByPriority(RunResult res, Func<Customer, int> pick)
    {
        var cs = res.Customers;
        if (!runPriority)
            return new List<PlotSeries> { new PlotSeries(Series[0], cs.Select(u => ((double)u.Id, (double)pick(u))).ToList()) };
        return new[] { 1, 2, 3 }
            .Select(p => new PlotSeries(Series[p], cs.Where(u => u.Priority == p).Select(u => ((double)u.Id, (double)pick(u))).ToList()))
            .ToList();
    }

    private static List<PlotSeries> QueueSeries(RunResult res) =>
        new List<PlotSeries> { new PlotSeries(Series[0], res.Queue.Select(q => ((double)q[0], (double)q[1])).ToList()) };

    private static List<PlotSeries> SweepSeries(RunResult res) =>
        new List<PlotSeries> { new PlotSeries(Series[0], res.Sweep.Select(x => ((double)x.Servers, x.Wait)).ToList()) };
}
