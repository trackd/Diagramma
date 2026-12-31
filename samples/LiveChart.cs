#:project ../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/LiveChart.cs                draws this program's memory for ten seconds in a terminal with sixel support
// dotnet run samples/LiveChart.cs -- memory.svg  writes the last chart to a file instead
using System.Buffers;
using System.Diagnostics;
using Diagramma;
using Diagramma.Charts;
using Diagramma.Imaging;
using Diagramma.Mermaid;

string? file = args.Length > 0 ? args[0] : null;

// Another thread adds a sample five times a second. A history can be added to while a chart draws it.
var memory = new TimeSeries(window: TimeSpan.FromSeconds(10));
using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(file is null ? 10 : 2));
Task sampling = Task.Run(async () => {
    using Process self = Process.GetCurrentProcess();
    while (!stop.IsCancellationRequested) {
        self.Refresh();
        memory.Add(DateTimeOffset.UtcNow, self.WorkingSet64 / 1e6);
        await Task.Delay(200);
    }
});

var chart = new ChartModel { Title = "Memory" };
chart.YAxis.Unit = "MB";
chart.YAxis.Minimum = 0;
chart.Add(ChartKind.Area, null, memory);

// The chart is laid out once, then updated in the same memory; only what changed is sent to the terminal.
ChartView view = chart.Arrange(new ChartOptions { Width = 800, Height = 240, Theme = DiagramTheme.Dark, TimeZone = TimeZoneInfo.Local });
var frames = new FrameRenderer();
var output = new ArrayBufferWriter<char>();
long drawn = -1;
if (file is null)
    Console.Write("\e[2J");
while (!stop.IsCancellationRequested) {
    if (memory.Version is var version && version != drawn) {
        drawn = version;
        view.Update();
        output.Clear();
        if (file is null && frames.Render(view.Scene, column: 0, row: 0, output))
            Console.Out.Write(output.WrittenSpan);
    }
    Thread.Sleep(50);
}
await sampling;
if (file is not null)
    File.WriteAllText(file, new ImageRenderer().RenderSvg(view.Scene));
