// Program.cs - starts the desktop program: one Windows Forms window (Desktop/MainForm.cs).
// The window calls the logic classes (src/Analysis.cs and src/Logic) directly.
using System;
using System.Windows.Forms;

namespace QueueingModel;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new Desktop.MainForm());
    }
}
