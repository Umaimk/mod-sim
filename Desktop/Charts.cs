// Charts.cs - the line charts and the Gantt chart, drawn with GDI+ (no browser, no SVG).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using QueueSim.Logic;
using static QueueingModel.Desktop.Theme;

namespace QueueingModel.Desktop;

// One line on a chart: a colour and its (x, y) points.
internal sealed class PlotSeries
{
    public Color Color { get; }
    public List<(double X, double Y)> Points { get; }
    public PlotSeries(Color color, List<(double X, double Y)> points) { Color = color; Points = points; }
}

internal sealed class LineChart : Control
{
    private readonly List<PlotSeries> series;
    private readonly string xLabel, yLabel;
    private readonly bool step;
    private readonly List<double>? xTicks;

    // step = true draws a staircase line (queue length); xTicks = fixed x labels (for example 1, 2, 3 servers)
    public LineChart(List<PlotSeries> series, string xLabel, string yLabel, bool step = false, List<double>? xTicks = null)
    {
        this.series = series; this.xLabel = xLabel; this.yLabel = yLabel; this.step = step; this.xTicks = xTicks;
        DoubleBuffered = true;
        Height = S(270);
        BackColor = Color.White;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float W = Width, H = Height, ML = S(54), MR = S(18), MT = S(10), MB = S(44);

        var xs = new List<double> { 0 };
        var ys = new List<double> { 0 };
        foreach (var s in series) foreach (var p in s.Points) { xs.Add(p.X); ys.Add(p.Y); }
        double x1 = Math.Max(xs.Max(), 1), y1 = Math.Max(ys.Max(), 1);
        float Sx(double x) => (float)(ML + x / x1 * (W - ML - MR));
        float Sy(double y) => (float)(H - MB - y / y1 * (H - MT - MB));

        using var grid = new Pen(Line);
        using var muted = new SolidBrush(Muted);
        using var center = new StringFormat { Alignment = StringAlignment.Center };
        using var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };

        var ticks = xTicks ?? Enumerable.Range(0, 5).Select(i => x1 * i / 4).ToList();
        foreach (var xv in ticks)
        {
            g.DrawLine(grid, Sx(xv), MT, Sx(xv), H - MB);
            g.DrawString(Fmt.F(xv, 0), Theme.Small, muted, Sx(xv), H - MB + S(4), center);
        }
        for (int i = 0; i <= 4; i++)
        {
            double yv = y1 * i / 4;
            g.DrawLine(grid, ML, Sy(yv), W - MR, Sy(yv));
            g.DrawString(Fmt.F(yv, y1 < 10 ? 1 : 0), Theme.Small, muted, new RectangleF(0, Sy(yv) - S(9), ML - S(6), S(18)), right);
        }

        g.DrawString(xLabel, Theme.Small, muted, (ML + W - MR) / 2f, H - S(18), center);
        var state = g.Save();
        g.TranslateTransform(S(12), (MT + H - MB) / 2f);
        g.RotateTransform(-90);
        g.DrawString(yLabel, Theme.Small, muted, 0, 0, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
        g.Restore(state);

        foreach (var s in series)
        {
            if (s.Points.Count == 0) continue;
            var pts = new List<PointF>();
            for (int i = 0; i < s.Points.Count; i++)
            {
                var p = s.Points[i];
                if (step && i > 0) pts.Add(new PointF(Sx(p.X), Sy(s.Points[i - 1].Y)));
                pts.Add(new PointF(Sx(p.X), Sy(p.Y)));
            }
            using var pen = new Pen(s.Color, 1.8f);
            if (pts.Count > 1) g.DrawLines(pen, pts.ToArray());
            if (!step && s.Points.Count <= 150)
            {
                using var dot = new SolidBrush(s.Color);
                foreach (var p in s.Points) g.FillEllipse(dot, Sx(p.X) - 2.5f, Sy(p.Y) - 2.5f, 5f, 5f);
            }
        }
    }
}

// The Gantt chart: one row per server, one bar per piece of service.
internal sealed class GanttChart : Control
{
    private readonly RunResult result;
    private readonly bool priority;
    private readonly double pm;                 // pixels per minute
    private const int RowPx = 36, LeftPx = 70;
    private readonly List<(RectangleF Rect, string Tip)> bars = new List<(RectangleF, string)>();
    private readonly ToolTip tip = new ToolTip();
    private string lastTip = "";

    public GanttChart(RunResult result, bool priority)
    {
        this.result = result;
        this.priority = priority;
        DoubleBuffered = true;
        BackColor = Color.White;
        int span = Math.Max(1, result.Span);
        pm = Math.Max(900.0 / span, 4) * Theme.Scale;
        Size = new Size((int)Math.Ceiling(S(LeftPx) + span * pm + S(20)), result.Servers * S(RowPx) + S(32));
    }

    protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        string text = "";
        for (int i = bars.Count - 1; i >= 0; i--)
            if (bars[i].Rect.Contains(e.Location)) { text = bars[i].Tip; break; }
        if (text != lastTip) { lastTip = text; tip.SetToolTip(this, text); }
        base.OnMouseMove(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bars.Clear();
        var r = result;
        int c = r.Servers, span = Math.Max(1, r.Span), t0 = r.ServerStart;
        float L = S(LeftPx), row = S(RowPx), chartH = c * row;

        int tk = 1;                                   // spacing of the time labels
        foreach (var s in new[] { 1, 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000 })
        {
            tk = s;
            if ((double)span / tk <= 22) break;
        }

        using var grid = new Pen(Line);
        using var muted = new SolidBrush(Muted);
        using var center = new StringFormat { Alignment = StringAlignment.Center };
        using var middle = new StringFormat { LineAlignment = StringAlignment.Center };

        if (t0 > 0)
        {
            using var shade = new SolidBrush(Color.FromArgb(150, Line));
            g.FillRectangle(shade, L, 0, (float)(t0 * pm), chartH);
            g.DrawString("Servers not started", Theme.Small, muted, L + S(4), S(2));
        }
        for (int v = 0; v <= span; v += tk)
        {
            float x = (float)(L + v * pm);
            g.DrawLine(grid, x, 0, x, chartH);
            g.DrawString(v + "m", Theme.Small, muted, x, chartH + S(5), center);
        }
        for (int s = 0; s < c; s++)
        {
            g.DrawString("Server " + (s + 1), Theme.Small, muted, new RectangleF(S(4), s * row, L - S(6), row), middle);
            g.DrawLine(grid, L, s * row + S(30), Width - S(10), s * row + S(30));
        }

        foreach (var seg in r.Segments)
        {
            var u = seg.Customer;
            float x = (float)(L + seg.Start * pm), w = (float)((seg.End - seg.Start) * pm);
            bool resumed = seg.Start > u.Start;       // a piece that starts after the first start = resumed after preemption
            var color = Series[priority ? Math.Clamp(u.Priority, 0, 3) : 0];
            var rect = new RectangleF(x, seg.Server * row + S(6), Math.Max(1, w - 1), S(24));
            using (var fill = new SolidBrush(color)) g.FillRectangle(fill, rect);
            if (resumed)
                using (var dash = new Pen(Theme.Text, 1.5f) { DashStyle = DashStyle.Dash }) g.DrawRectangle(dash, rect.X, rect.Y, rect.Width, rect.Height);
            if (w > S(20))
            {
                using var white = new SolidBrush(Color.White);
                using var small = new Font("Segoe UI", 8f, FontStyle.Bold);
                g.DrawString("C" + u.Id + (resumed ? "*" : ""), small, white, rect, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
            }
            bars.Add((rect, $"C{u.Id}: {seg.Start} to {seg.End} min" + (priority ? $", priority {u.Priority}" : "") + (resumed ? ", resumed" : "")));
        }
    }
}

// Holds the Gantt chart and scrolls it sideways when it is wider than the window.
internal sealed class GanttHost : Panel, IAutoHeight
{
    private readonly GanttChart chart;

    public GanttHost(GanttChart chart)
    {
        this.chart = chart;
        AutoScroll = true;
        BackColor = Color.White;
        Controls.Add(chart);
        chart.Location = new Point(0, 0);
    }

    public int MeasureHeight(int width) => chart.Height + S(22);   // room for the sideways scroll bar
    public void Arrange() { AutoScrollMinSize = chart.Size; }
}
