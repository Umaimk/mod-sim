# Queue Analysis & Simulation (Windows desktop, pure C#)

A native Windows Forms app, with all the UI written in C# code. There is no Razor, HTML, JavaScript or browser.

## Run
Requires Windows and the .NET 10 SDK.

    cd Simulation
    dotnet run

The left sidebar switches between **Simulator** and **Queuing model analysis**.

## Structure
- `src/` and `src/Logic/`: analysis and simulation logic (unchanged).
- `Desktop/Theme.cs`: colours, fonts and DPI scaling.
- `Desktop/Layout.cs`: layout containers and the scrolling page host.
- `Desktop/Controls.cs`: tiles, legend, nav items and table helpers.
- `Desktop/Charts.cs`: native-drawn Gantt chart and line charts.
- `Desktop/QueuingPage.cs`: CSV load, chi-square tests, M/M/1, M/G/1, G/G/1 and the report.
- `Desktop/SimulatorPage.cs`: inputs, simulation, tables, charts and recommendations.
- `Desktop/MainForm.cs`: sidebar and window.
- `data/patients_130.csv`: built-in sample data.
