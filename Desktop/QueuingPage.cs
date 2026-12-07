// QueuingPage.cs - the "Queuing model analysis" page.
// Loads the patient data, calls Analysis.Run (the original analyzer, Steps 1-5) and shows the result.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using static QueueingModel.Desktop.Theme;

namespace QueueingModel.Desktop;

internal sealed class QueuingPage
{
    public VStack Root { get; } = new VStack(S(24), S(14));

    private readonly Action<double, double, double> openSimulator;     // lambda, mu, start time
    private string csvPath = DataFiles.BuiltIn();
    private AnalysisResult? result;

    private readonly Button builtInButton, chooseButton, runButton;
    private readonly WrapLabel pathLabel, errorLabel;
    private readonly Card dataCard;
    private readonly VStack results = new VStack(0, S(12));

    public QueuingPage(Action<double, double, double> openSimulator)
    {
        this.openSimulator = openSimulator;

        Root.Add(new WrapLabel("Distribution tests (chi-square) and M/M/1, M/G/1 or G/G/1 formulas. Times are in minutes.", Theme.Body, Muted));

        dataCard = new Card("Data");
        builtInButton = Ui.MakeButton("Use the built-in data (130 patients)", true, (_, _) => { csvPath = DataFiles.BuiltIn(); Analyze(); });
        chooseButton = Ui.MakeButton("Choose CSV file...", false, (_, _) => ChooseFile());
        runButton = Ui.MakeButton("Analyze chosen file", false, (_, _) => Analyze());
        var buttons = new Flow(0, S(10), S(8));
        buttons.Add(builtInButton); buttons.Add(chooseButton); buttons.Add(runButton);
        dataCard.Add(buttons);
        pathLabel = dataCard.Add(new WrapLabel("File: " + csvPath, Theme.Small, Muted));
        dataCard.Add(new WrapLabel("CSV headers must contain \"arrival (min)\", \"service start (min)\" and \"service end (min)\".", Theme.Small, Muted));
        errorLabel = dataCard.Add(new WrapLabel("", Theme.Body, Bad));
        dataCard.SetShown(errorLabel, false);
        Root.Add(dataCard);
        Root.Add(results);
    }

    // ---------------------------------------------------------------- actions
    private void ChooseFile()
    {
        using var dlg = new OpenFileDialog { Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*", Title = "Select patient data" };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        csvPath = dlg.FileName;
        pathLabel.Text = "File: " + csvPath;
        AutoPanel.Reflow(Root);
        Analyze();
    }

    private void SetError(string? message)
    {
        errorLabel.Text = message ?? "";
        dataCard.SetShown(errorLabel, !string.IsNullOrEmpty(message));
    }

    private void SetBusy(bool busy)
    {
        builtInButton.Enabled = chooseButton.Enabled = runButton.Enabled = !busy;
        if (busy) SetError(null);
        Root.Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    private async void Analyze()
    {
        pathLabel.Text = "File: " + csvPath;
        if (!File.Exists(csvPath)) { SetError("Cannot find the file: " + csvPath); AutoPanel.Reflow(Root); return; }
        SetBusy(true);
        string path = csvPath;
        try
        {
            // the analyzer is the original code (Analysis.cs), unchanged; it runs in the background so the window stays responsive
            result = await Task.Run(() => Analysis.Run(path));
            ShowResult();
        }
        catch (Exception ex)
        {
            result = null;
            results.Clear();
            SetError("The analysis failed: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
            AutoPanel.Reflow(Root);
        }
    }

    // ---------------------------------------------------------------- values from the analyzer
    private Dictionary<string, object?> Key => result?.Key ?? new Dictionary<string, object?>();
    private bool Has(string k) => Key.ContainsKey(k) && Key[k] != null;
    private double Num(string k) => Has(k) ? Convert.ToDouble(Key[k], CultureInfo.InvariantCulture) : 0;
    private string Str(string k) => Has(k) ? Convert.ToString(Key[k], CultureInfo.InvariantCulture) ?? "" : "";

    // ---------------------------------------------------------------- result
    private void ShowResult()
    {
        results.Clear();
        if (result == null) return;

        var card = new Card("Result");
        var tiles = new Flow(S(170), S(8), S(8));
        foreach (var (value, label) in Cards()) tiles.Add(new Tile(value, label));
        card.Add(tiles);

        string verdict; Color color = Theme.Text;
        if (!result.Ok) { verdict = "The analysis stopped with an error. See the report below."; color = Bad; }
        else if (Num("rho") >= 1) { verdict = "ρ ≥ 1: the queue is unstable, so Lq, Wq, W and L cannot be calculated."; color = Bad; }
        else verdict = $"Selected {Str("model")} because {Str("rule")}.{WaitingNote()}";
        card.Add(new WrapLabel(verdict, Theme.Body, color));

        if (Has("lambda"))
        {
            var row = new Flow();
            row.Add(Ui.MakeButton("Open in Simulator with these values", false, (_, _) => openSimulator(Num("lambda"), Num("mu"), Num("serverStart"))));
            card.Add(row);
        }
        results.Add(card);

        var report = new Card("Full step-by-step report");
        foreach (var sec in Split(result.Text)) report.Add(new Section(sec.Title, sec.Body, sec.Open));
        results.Add(report);
    }

    private sealed class Part
    {
        public string Title = "", Body = ""; public bool Open;
    }

    // split the text report at the "=====\nTitle\n=====" headings into collapsible sections
    private static List<Part> Split(string text)
    {
        var parts = Regex.Split(text.Replace("\r\n", "\n"), "\n={70}\n(.+)\n={70}\n");
        var list = new List<Part>();
        if (parts[0].Trim().Length > 0) list.Add(new Part { Title = "Report", Body = Clean(parts[0]), Open = true });
        for (int i = 1; i < parts.Length; i += 2)
        {
            string title = parts[i], body = i + 1 < parts.Length ? parts[i + 1] : "";
            list.Add(new Part { Title = title, Body = Clean(body), Open = i <= 1 || title.Contains("RESULTS") || title.Contains("ERROR") });
        }
        if (parts.Length == 1 && list.Count == 0) list.Add(new Part { Title = "Report", Body = Clean(text), Open = true });
        return list;
    }

    private static string Clean(string s) => Regex.Replace(Regex.Replace(s, "^\n+", ""), @"\s+$", "");

    private List<(string, string)> Cards()
    {
        var c = new List<(string, string)>();
        if (Has("lambda"))
        {
            c.Add((Str("patients"), "Patients"));
            c.Add((Fmt.F(Num("meanInterArrival"), 4) + " min", "Mean inter-arrival"));
            c.Add((Fmt.F(Num("meanService"), 4) + " min", "Mean service time"));
            c.Add((Fmt.F(Num("lambda"), 4) + "/min", "λ arrival rate"));
            c.Add((Fmt.F(Num("mu"), 4) + "/min", "μ service rate"));
            c.Add((Fmt.F(Num("rho"), 4), "ρ utilisation"));
        }
        if (Has("model"))
        {
            c.Add((Str("model"), "Selected model"));
            c.Add((Str("arrivalDist"), "Arrival distribution"));
            c.Add((Str("serviceDist"), "Service distribution"));
        }
        if (Has("lq"))
        {
            c.Add((Fmt.F(Num("idle"), 4), "Idle time (1 − ρ)"));
            c.Add((Fmt.F(Num("lq"), 4), "Lq (in queue)"));
            c.Add((Fmt.F(Num("wq"), 4) + " min", "Wq (wait in queue)"));
            c.Add((Fmt.F(Num("w"), 4) + " min", "W (time in system)"));
            c.Add((Fmt.F(Num("l"), 4), "L (in system)"));
        }
        if (Has("observedWait")) c.Add((Fmt.F(Num("observedWait"), 4) + " min", "Observed average wait in the data"));
        return c;
    }

    private string WaitingNote() => Num("waitingAtOpening") > 0
        ? $" {Str("waitingAtOpening")} patients were already waiting when service started, so the observed wait is higher than the steady-state formula Wq."
        : "";
}

// A collapsible part of the text report: a clickable heading and the monospaced text under it.
internal sealed class Section : AutoPanel
{
    private readonly Button header;
    private readonly TextBox body;
    private readonly string title;
    private bool open;

    public Section(string title, string text, bool open)
    {
        this.title = title;
        this.open = open;
        header = new Button
        {
            FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.Bold, ForeColor = Theme.Text,
            BackColor = Canvas, UseVisualStyleBackColor = false, Cursor = Cursors.Hand, Height = S(32), Padding = new Padding(S(10), 0, 0, 0)
        };
        header.FlatAppearance.BorderColor = Line;
        header.Click += (_, _) => { this.open = !this.open; Refresh2(); Reflow(this); };
        body = new TextBox
        {
            Multiline = true, ReadOnly = true, WordWrap = false, ScrollBars = ScrollBars.Horizontal, Font = Theme.Mono,
            BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, ForeColor = Theme.Text,
            Text = text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine)
        };
        body.TabStop = false;
        Controls.Add(header);
        Controls.Add(body);
        Refresh2();
    }

    private void Refresh2()
    {
        header.Text = (open ? "−   " : "+   ") + title;
        body.Visible = open;
    }

    private int BodyHeight() => body.Lines.Length * Theme.Mono.Height + S(16) + S(20);   // text + room for a sideways scroll bar

    public override int MeasureHeight(int width) => S(32) + (open ? S(2) + BodyHeight() : 0);

    public override void Arrange()
    {
        header.SetBounds(0, 0, Width, S(32));
        if (open) body.SetBounds(0, S(34), Width, BodyHeight());
    }
}

// Finds the built-in data file, wherever the program is started from.
internal static class DataFiles
{
    public static string BuiltIn()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "data", "patients_130.csv");
                if (File.Exists(p)) return p;
            }
        return Path.Combine(AppContext.BaseDirectory, "data", "patients_130.csv");
    }
}
