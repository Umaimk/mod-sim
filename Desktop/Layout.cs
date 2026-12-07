// Layout.cs - the small layout toolkit of the desktop UI.
// Windows Forms has its own auto-sizing panels, but they behave differently from one Windows setup to another.
// These few classes do the layout in plain code instead, so the window looks the same everywhere:
//   VStack  puts its children one under the other, each as wide as the stack
//   Flow    puts its children side by side and wraps to the next line (equal cells, or natural sizes)
//   Card    a white VStack with a border and a heading
//   PageHost the scrolling area on the right that shows one page
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static QueueingModel.Desktop.Theme;

namespace QueueingModel.Desktop;

// Anything that can tell its height for a given width and place its own children.
internal interface IAutoHeight
{
    int MeasureHeight(int width);
    void Arrange();
}

internal abstract class AutoPanel : Panel, IAutoHeight
{
    private readonly HashSet<Control> hidden = new HashSet<Control>();

    protected AutoPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.Transparent;
    }

    public abstract int MeasureHeight(int width);
    public abstract void Arrange();

    // Show or hide a child. (Control.Visible is false for everything on a page that is not on screen,
    // so the layout keeps its own list of the children that are hidden on purpose.)
    public void SetShown(Control c, bool shown)
    {
        if (shown) hidden.Remove(c); else hidden.Add(c);
        c.Visible = shown;
    }

    public T Add<T>(T c) where T : Control { Controls.Add(c); return c; }

    protected List<Control> Items()
    {
        var list = new List<Control>();
        foreach (Control c in Controls) if (!hidden.Contains(c)) list.Add(c);
        return list;
    }

    public static int HeightOf(Control c, int width) => c is IAutoHeight a ? a.MeasureHeight(width) : c.Height;

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (!(Parent is IAutoHeight)) Arrange();      // a parent that is an AutoPanel arranges its children itself
    }

    // Ask the page that contains this control to lay everything out again (after content or visibility changed).
    public static void Reflow(Control from)
    {
        for (Control? p = from; p != null; p = p.Parent)
            if (p is PageHost h) { h.Reflow(); return; }
    }

    public void Clear()
    {
        foreach (Control c in Controls.Cast<Control>().ToList()) { Controls.Remove(c); c.Dispose(); }
        hidden.Clear();
    }
}

// One under the other.
internal class VStack : AutoPanel
{
    public int Pad, Gap;
    private bool arranging;

    public VStack(int pad = 0, int gap = 0) { Pad = pad; Gap = gap; }

    public override int MeasureHeight(int width)
    {
        int inner = Math.Max(10, width - 2 * Pad), y = Pad, n = 0;
        foreach (var c in Items())
        {
            if (n++ > 0) y += Gap;
            y += HeightOf(c, inner);
        }
        return y + Pad;
    }

    public override void Arrange()
    {
        if (arranging) return;
        arranging = true;
        try
        {
            int inner = Math.Max(10, Width - 2 * Pad), y = Pad, n = 0;
            foreach (var c in Items())
            {
                if (n++ > 0) y += Gap;
                int h = HeightOf(c, inner);
                c.SetBounds(Pad, y, inner, h);
                if (c is IAutoHeight a) a.Arrange();
                y += h;
            }
        }
        finally { arranging = false; }
    }
}

// Side by side, wrapping to the next line.
//   MinCell > 0 : equal-width cells, at least MinCell wide (tiles, input fields); each child keeps its own Height
//   MinCell = 0 : every child keeps its natural size (button rows, radio buttons)
internal class Flow : AutoPanel
{
    public int MinCell, Gap, RowGap;

    public Flow(int minCell = 0, int gap = 0, int rowGap = 0) { MinCell = minCell; Gap = gap; RowGap = rowGap; }

    private static Size Natural(Control c)
    {
        if (c.AutoSize) { var p = c.GetPreferredSize(Size.Empty); return new Size(p.Width, p.Height); }
        return c.Size;
    }

    private int Place(int width, bool apply)
    {
        var items = Items();
        if (items.Count == 0) return 0;
        int y = 0, x = 0, rowH = 0;
        if (MinCell > 0)
        {
            int cols = Math.Max(1, (width + Gap) / (MinCell + Gap));
            int cell = (width - (cols - 1) * Gap) / cols;
            for (int i = 0; i < items.Count; i++)
            {
                int col = i % cols;
                if (col == 0 && i > 0) { y += rowH + RowGap; rowH = 0; }
                var c = items[i];
                if (apply) c.SetBounds(col * (cell + Gap), y, cell, c.Height);
                rowH = Math.Max(rowH, c.Height);
            }
            return y + rowH;
        }
        foreach (var c in items)
        {
            var sz = Natural(c);
            if (x > 0 && x + sz.Width > width) { x = 0; y += rowH + RowGap; rowH = 0; }
            if (apply) c.SetBounds(x, y, sz.Width, sz.Height);
            x += sz.Width + Gap;
            rowH = Math.Max(rowH, sz.Height);
        }
        return y + rowH;
    }

    public override int MeasureHeight(int width) => Place(Math.Max(10, width), false);
    public override void Arrange() => Place(Math.Max(10, Width), true);
}

// A white box with a border and a heading.
internal class Card : VStack
{
    public Card(string heading) : base(S(16), S(10))
    {
        BackColor = Color.White;
        if (!string.IsNullOrEmpty(heading)) Controls.Add(new WrapLabel(heading, Theme.Heading, Theme.Text));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Line);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

// A label that wraps its text and tells its own height for any width.
internal class WrapLabel : Label, IAutoHeight
{
    private static readonly Bitmap probeBitmap = new Bitmap(1, 1);
    private static readonly Graphics probe = Graphics.FromImage(probeBitmap);

    public WrapLabel(string text, Font? font = null, Color? color = null)
    {
        AutoSize = false;
        UseCompatibleTextRendering = true;       // the same text engine is used to measure and to draw
        BackColor = Color.Transparent;
        Font = font ?? Theme.Body;
        ForeColor = color ?? Theme.Text;
        Text = text;
    }

    public int MeasureHeight(int width)
    {
        if (string.IsNullOrEmpty(Text)) return 0;
        var size = probe.MeasureString(Text, Font, Math.Max(20, width));
        return (int)Math.Ceiling(size.Height) + S(5);
    }

    public void Arrange() { }
}

// A label above an input control (text box or drop-down).
internal sealed class Field : Panel
{
    private readonly Label caption = new Label();
    public Control Input { get; }

    public Field(string label, Control input)
    {
        Input = input;
        Height = S(56);
        caption.Text = label;
        caption.Font = Theme.Small;
        caption.ForeColor = Muted;
        caption.AutoSize = false;
        caption.AutoEllipsis = true;
        caption.BackColor = Color.Transparent;
        Controls.Add(caption);
        Controls.Add(input);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        caption.SetBounds(0, 0, Width, S(18));
        Input.SetBounds(0, S(21), Width, Input.Height);
    }
}

// The scrolling area on the right. It shows one page (a VStack) at a time and scrolls it up and down with its own scroll bar
// (the built-in auto-scroll of Panel can show a sideways bar by mistake, so the scrolling is done here).
internal sealed class PageHost : Panel
{
    private readonly VScrollBar bar = new VScrollBar { Dock = DockStyle.Right, Visible = false };
    private VStack? current;
    private int offset;
    private bool busy;

    public PageHost()
    {
        BackColor = Canvas;
        Controls.Add(bar);
        bar.ValueChanged += (_, _) => SetOffset(bar.Value);
        var tick = new System.Windows.Forms.Timer { Interval = 16 };
        tick.Tick += (_, _) => { tick.Stop(); Reflow(); };
        Resize += (_, _) => { tick.Stop(); tick.Start(); };        // many resize events in a row -> one re-layout
    }

    public void ShowPage(VStack page)
    {
        if (current != null) { current.Visible = false; Controls.Remove(current); }
        current = page;
        Controls.Add(page);
        page.Visible = true;
        offset = 0;
        Reflow();
    }

    public void Reflow()
    {
        if (current == null || busy) return;
        busy = true;
        try
        {
            int viewW = ClientSize.Width, viewH = ClientSize.Height;
            int w = viewW;
            int h = current.MeasureHeight(w);
            bool need = h > viewH;
            if (need)
            {
                w = Math.Max(50, viewW - bar.Width);                 // the scroll bar takes some width, so the page is narrower
                h = current.MeasureHeight(w);
            }
            bar.Visible = need;
            if (need)
            {
                bar.Minimum = 0;
                bar.SmallChange = S(48);
                bar.LargeChange = Math.Max(1, viewH);
                bar.Maximum = Math.Max(1, h - 1 + 0);               // the largest value the bar can reach is Maximum - LargeChange + 1
                offset = Math.Max(0, Math.Min(offset, h - viewH));
                if (bar.Value != offset) bar.Value = offset;
            }
            else offset = 0;
            current.SetBounds(0, -offset, w, h);
            current.Arrange();
        }
        finally { busy = false; }
    }

    private void SetOffset(int value)
    {
        if (current == null || busy) return;
        int max = Math.Max(0, current.Height - ClientSize.Height);
        offset = Math.Max(0, Math.Min(value, max));
        current.Top = -offset;
        if (bar.Visible && bar.Value != offset) { busy = true; bar.Value = offset; busy = false; }
    }

    // mouse wheel: positive = up
    public void ScrollBy(int wheelDelta) => SetOffset(offset - wheelDelta / 120 * S(64));

    public void ScrollToTopOf(Control c) => SetOffset(c.Top - S(8));

    public int Offset => offset;
    public void ScrollTo(int value) => SetOffset(value);
}
