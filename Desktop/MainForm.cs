// MainForm.cs - the window: a side bar on the left to choose the tool, and the chosen page on the right.
using System;
using System.Drawing;
using System.Windows.Forms;
using static QueueingModel.Desktop.Theme;

namespace QueueingModel.Desktop;

public sealed class MainForm : Form
{
    private readonly PageHost host = new PageHost();
    private readonly Label pageTitle = new Label();
    private readonly NavItem navSimulator, navModels;
    private readonly SimulatorPage simulator;
    private readonly QueuingPage queuing;
    private WheelFilter? wheel;

    public MainForm()
    {
        Text = "Queue Analysis & Simulation";
        AutoScaleMode = AutoScaleMode.None;
        Font = Theme.Body;
        BackColor = Canvas;
        StartPosition = FormStartPosition.CenterScreen;
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 768);
        MinimumSize = new Size(Math.Min(S(980), area.Width), Math.Min(S(620), area.Height));
        ClientSize = new Size(Math.Min(S(1400), area.Width - S(40)), Math.Min(S(880), area.Height - S(90)));

        simulator = new SimulatorPage();
        queuing = new QueuingPage(OpenSimulatorWith);

        // ---- side bar ----
        var sidebar = new Panel { Dock = DockStyle.Left, Width = S(256), BackColor = Navy };
        sidebar.Controls.Add(new Label
        {
            Text = "Queue Analysis\n& Simulation", ForeColor = Color.White, Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            AutoSize = true, UseMnemonic = false, Location = new Point(S(20), S(22)), BackColor = Color.Transparent
        });
        sidebar.Controls.Add(new Label
        {
            Text = "CHOOSE A TOOL", ForeColor = Color.FromArgb(150, 165, 186), Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            AutoSize = true, Location = new Point(S(22), S(104)), BackColor = Color.Transparent
        });
        navSimulator = new NavItem("Simulator", "Generate customers, FIFO or priority, one or more servers, Gantt chart, graphs and advice")
        { Location = new Point(S(12), S(130)), Size = new Size(S(232), S(84)) };
        navModels = new NavItem("Queuing model analysis", "Load the patient data, chi-square tests, and M/M/1, M/G/1 or G/G/1 results")
        { Location = new Point(S(12), S(224)), Size = new Size(S(232), S(84)) };
        navSimulator.Click += (_, _) => ShowSimulator();
        navModels.Click += (_, _) => ShowModels();
        sidebar.Controls.Add(navSimulator);
        sidebar.Controls.Add(navModels);
        var footer = new Label
        {
            Text = "Single-server and multi-server queues", ForeColor = Color.FromArgb(120, 135, 158), Font = Theme.Small,
            AutoSize = true, Anchor = AnchorStyles.Bottom | AnchorStyles.Left, BackColor = Color.Transparent
        };
        footer.Location = new Point(S(20), sidebar.Height - S(40));
        sidebar.Controls.Add(footer);

        // ---- title bar ----
        var top = new Panel { Dock = DockStyle.Top, Height = S(64), BackColor = Color.White };
        pageTitle.Font = Theme.Title;
        pageTitle.ForeColor = Navy;
        pageTitle.AutoSize = true;
        pageTitle.Location = new Point(S(26), S(10));
        top.Controls.Add(pageTitle);
        top.Paint += (_, e) => { using var p = new Pen(Line); e.Graphics.DrawLine(p, 0, top.Height - 1, top.Width, top.Height - 1); };

        host.Dock = DockStyle.Fill;
        Controls.Add(host);       // order matters: Fill first, then Top, then Left
        Controls.Add(top);
        Controls.Add(sidebar);

        ShowSimulator();
    }

    internal void ShowSimulator()
    {
        navSimulator.Active = true; navModels.Active = false;
        pageTitle.Text = "Simulator";
        host.ShowPage(simulator.Root);
    }

    internal void ShowModels()
    {
        navSimulator.Active = false; navModels.Active = true;
        pageTitle.Text = "Queuing model analysis";
        host.ShowPage(queuing.Root);
    }

    // "Open in Simulator with these values" on the analysis page
    private void OpenSimulatorWith(double lambda, double mu, double serverStart)
    {
        simulator.ApplyFromAnalysis(lambda, mu, serverStart);
        ShowSimulator();
    }

    internal SimulatorPage SimulatorPage => simulator;
    internal QueuingPage QueuingPage => queuing;
    internal PageHost Host => host;

    // paint the whole window through one off-screen buffer: removes flicker while scrolling and resizing
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x02000000; return cp; }   // WS_EX_COMPOSITED
    }

    // keyboard: Ctrl+1 / Ctrl+2 switch tool, F5 runs the simulation, PageUp/PageDown/Home/End scroll the page
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        bool typing = ActiveControl is TextBox;
        switch (keyData)
        {
            case Keys.Control | Keys.D1: ShowSimulator(); return true;
            case Keys.Control | Keys.D2: ShowModels(); return true;
            case Keys.F5: if (navSimulator.Active) simulator.Run(); return true;
            case Keys.PageDown when !typing: host.ScrollBy(-120 * 8); return true;
            case Keys.PageUp when !typing: host.ScrollBy(120 * 8); return true;
            case Keys.Home when !typing: host.ScrollTo(0); return true;
            case Keys.End when !typing: host.ScrollTo(int.MaxValue / 2); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // the mouse wheel scrolls the page wherever the pointer is on it (text boxes and tables would otherwise swallow it)
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (wheel == null) { wheel = new WheelFilter(host); Application.AddMessageFilter(wheel); }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (wheel != null) { Application.RemoveMessageFilter(wheel); wheel = null; }
        base.OnFormClosed(e);
    }

    private sealed class WheelFilter : IMessageFilter
    {
        private const int WM_MOUSEWHEEL = 0x020A;
        private readonly PageHost host;
        public WheelFilter(PageHost host) { this.host = host; }

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WM_MOUSEWHEEL) return false;
            var target = Control.FromHandle(m.HWnd);
            if (target == null || target is ComboBox) return false;          // drop-down lists keep their own wheel
            if (!host.Visible || !host.RectangleToScreen(host.ClientRectangle).Contains(Control.MousePosition)) return false;
            int delta = (short)(((long)m.WParam >> 16) & 0xFFFF);
            host.ScrollBy(delta);
            return true;
        }
    }
}
