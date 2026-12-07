// Controls.cs - small controls drawn by the UI: number tiles, chart legend, side bar item, buttons and tables.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using static QueueingModel.Desktop.Theme;

namespace QueueingModel.Desktop;

// A big number with a small caption under it.
internal sealed class Tile : Control
{
    private readonly string value, caption;

    public Tile(string value, string caption, Color? valueColor = null)
    {
        this.value = value;
        this.caption = caption;
        DoubleBuffered = true;
        Height = S(78);
        BackColor = Canvas;
        ForeColor = valueColor ?? Theme.Text;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Canvas);
        int pad = S(10);
        float avail = Width - 2 * pad;
        using var vb = new SolidBrush(ForeColor);
        using var cb = new SolidBrush(Muted);
        // the biggest font in which the value fits on one line; a very long value is wrapped in the smallest font
        Font font = Theme.Big;
        foreach (var f in new[] { Theme.Big, Theme.Heading, Theme.Bold })
        {
            font = f;
            if (g.MeasureString(value, f).Width <= avail) break;
        }
        bool wrapped = g.MeasureString(value, font).Width > avail;
        float valueHeight = wrapped ? font.GetHeight(g) * 2 : S(28);
        using var vfmt = new StringFormat { Trimming = wrapped ? StringTrimming.Word : StringTrimming.EllipsisCharacter };
        if (!wrapped) vfmt.FormatFlags = StringFormatFlags.NoWrap;
        g.DrawString(value, font, vb, new RectangleF(pad, S(7), avail, valueHeight), vfmt);
        float captionTop = S(7) + (wrapped ? valueHeight : S(30));
        using var wrap = new StringFormat { Trimming = StringTrimming.EllipsisWord };
        g.DrawString(caption, Theme.Small, cb, new RectangleF(pad, captionTop, avail, Math.Max(S(14), Height - captionTop - S(3))), wrap);
    }
}

// Coloured squares with a name each, shown above a chart.
internal sealed class LegendBar : Control, IAutoHeight
{
    private readonly List<(Color Color, string Name)> items;

    public LegendBar(IEnumerable<(Color, string)> items)
    {
        this.items = items.ToList();
        DoubleBuffered = true;
        Height = S(22);
    }

    public int MeasureHeight(int width) => S(22);
    public void Arrange() { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        int x = 0;
        using var tb = new SolidBrush(Muted);
        foreach (var (color, name) in items)
        {
            using var b = new SolidBrush(color);
            g.FillRectangle(b, x, S(5), S(11), S(11));
            x += S(16);
            g.DrawString(name, Theme.Small, tb, x, S(3));
            x += (int)Math.Ceiling(g.MeasureString(name, Theme.Small).Width) + S(14);
        }
    }
}

// One entry of the left side bar: a title and a short hint; highlighted when its page is open.
internal sealed class NavItem : Control
{
    private bool active, hover;
    private readonly string title, hint;

    public NavItem(string title, string hint)
    {
        this.title = title;
        this.hint = hint;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public bool Active
    {
        get => active;
        set { active = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Navy);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Round(rect, S(8)))
        using (var bg = new SolidBrush(active ? Accent : hover ? NavyHover : Navy))
            g.FillPath(bg, path);
        using var white = new SolidBrush(Color.White);
        using var soft = new SolidBrush(active ? Color.FromArgb(215, 240, 237) : Color.FromArgb(150, 165, 186));
        using var bold = new Font("Segoe UI", 11f, FontStyle.Bold);
        g.DrawString(title, bold, white, S(14), S(9));
        using var small = new Font("Segoe UI", 8.25f);
        g.DrawString(hint, small, soft, new RectangleF(S(14), S(33), Width - S(26), Height - S(36)));
    }

    private static GraphicsPath Round(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

internal static class Ui
{
    // A flat button. primary = filled with the accent colour, otherwise white with a thin border.
    public static Button MakeButton(string text, bool primary, EventHandler click)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat,
            Font = Theme.Bold,
            Padding = new Padding(S(10), S(4), S(10), S(4)),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            BackColor = primary ? Accent : Color.White,
            ForeColor = primary ? Color.White : Text,
            Margin = new Padding(0)
        };
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.BorderColor = Line;
        b.FlatAppearance.MouseOverBackColor = primary ? ControlPaint.Dark(Accent, 0.08f) : Color.FromArgb(238, 243, 247);
        b.FlatAppearance.MouseDownBackColor = primary ? ControlPaint.Dark(Accent, 0.2f) : Color.FromArgb(220, 228, 236);
        b.Click += click;
        return b;
    }

    public static RadioButton MakeRadio(string text, bool isChecked, Action chosen)
    {
        var r = new RadioButton { Text = text, AutoSize = true, Font = Theme.Body, ForeColor = Text, BackColor = Color.Transparent, Checked = isChecked, Margin = new Padding(0) };
        r.CheckedChanged += (_, _) => { if (r.Checked) chosen(); };
        return r;
    }

    public static TextBox MakeBox(string text) =>
        new TextBox { Text = text, Font = Theme.Body, BorderStyle = BorderStyle.FixedSingle };

    public static ComboBox MakeCombo(string[] values, string selected)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body, FlatStyle = FlatStyle.Standard };
        c.Items.AddRange(values);
        c.SelectedItem = selected;
        return c;
    }

    // ---- tables (a ListView in "details" mode) ----
    public static ListView MakeTable(string[] headers, IList<string[]> rows, string[]? footer = null, int maxRows = 12)
    {
        var lv = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            Font = Theme.Body,
            BorderStyle = BorderStyle.FixedSingle,
            HideSelection = true,
            MultiSelect = false,
            Scrollable = true,
            BackColor = Color.White,
            ForeColor = Text
        };

        var widths = headers.Select(h => Measure(h, Theme.Bold)).ToArray();
        var all = footer == null ? rows : rows.Concat(new[] { footer }).ToList();
        foreach (var r in all)
            for (int i = 0; i < headers.Length && i < r.Length; i++)
                widths[i] = Math.Max(widths[i], Measure(r[i], Theme.Body));
        for (int i = 0; i < headers.Length; i++)
            lv.Columns.Add(headers[i], widths[i] + S(24), i == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right);

        foreach (var r in rows) lv.Items.Add(MakeItem(r, null));
        if (footer != null) lv.Items.Add(MakeItem(footer, Theme.Bold));

        int visible = Math.Min(maxRows, Math.Max(1, all.Count));
        int rowHeight = Theme.Body.Height + S(3);
        lv.Height = S(27) + visible * rowHeight + S(18);   // header + rows + room for a horizontal scroll bar
        return lv;
    }

    private static ListViewItem MakeItem(string[] cells, Font? font)
    {
        var item = new ListViewItem(cells.Length > 0 ? cells[0] : "");
        for (int i = 1; i < cells.Length; i++) item.SubItems.Add(cells[i]);
        if (font != null) { item.Font = font; item.BackColor = Canvas; }
        return item;
    }

    private static int Measure(string text, Font font) =>
        System.Windows.Forms.TextRenderer.MeasureText(text ?? "", font).Width;
}
