// Theme.cs - colours, fonts and sizes used by the whole desktop UI.
using System;
using System.Drawing;
using QueueSim.Logic;

namespace QueueingModel.Desktop;

internal static class Theme
{
    // ---- screen scaling: every pixel size in the UI goes through S(), so the window looks the same on 100%, 125%, 150% ... screens ----
    private static float scale;
    public static float Scale
    {
        get
        {
            if (scale <= 0f)
            {
                try { using var g = Graphics.FromHwnd(IntPtr.Zero); scale = Math.Max(1f, g.DpiX / 96f); }
                catch { scale = 1f; }
            }
            return scale;
        }
    }
    public static int S(double pixels) => (int)Math.Round(pixels * Scale);

    // ---- colours ----
    public static readonly Color Navy = Color.FromArgb(24, 34, 52);        // side bar
    public static readonly Color NavyHover = Color.FromArgb(39, 53, 75);
    public static readonly Color Accent = Color.FromArgb(15, 118, 110);
    public static readonly Color Canvas = Color.FromArgb(244, 246, 249);   // page background
    public static readonly Color Text = Color.FromArgb(27, 36, 48);
    public static readonly Color Muted = Color.FromArgb(102, 112, 133);
    public static readonly Color Line = Color.FromArgb(225, 229, 234);
    public static readonly Color Good = Color.FromArgb(22, 163, 74);
    public static readonly Color Warn = Color.FromArgb(217, 119, 6);
    public static readonly Color Bad = Color.FromArgb(220, 38, 38);

    // the four chart colours: standard / priority 1 / priority 2 / priority 3
    public static readonly Color[] Series =
    {
        Color.FromArgb(59, 130, 246), Color.FromArgb(239, 68, 68), Color.FromArgb(245, 158, 11), Color.FromArgb(34, 197, 94)
    };

    // ---- fonts ----
    public static readonly Font Body = new Font("Segoe UI", 9.5f);
    public static readonly Font Small = new Font("Segoe UI", 8.5f);
    public static readonly Font Bold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font Heading = new Font("Segoe UI", 11.5f, FontStyle.Bold);
    public static readonly Font Title = new Font("Segoe UI", 19f, FontStyle.Bold);
    public static readonly Font Big = new Font("Segoe UI", 14f, FontStyle.Bold);
    public static readonly Font Mono = new Font("Consolas", 9.5f);
}

// Number text, rounded exactly like the logic does (Stats.F).
internal static class Fmt
{
    public static string F(double v, int decimals = 2) => Stats.F(v, decimals);
}
