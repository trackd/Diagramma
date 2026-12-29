// The engine as a JavaScript module: render(source) is what a page calls, the SVG handed over as a JavaScript string;
// measure(source, n) times n renders inside the module, without that hand-over, and gives {firstMs, warmMedianMs, n, outputLength} as JSON.
using System.Diagnostics;
using System.Runtime.InteropServices.JavaScript;

namespace Diagramma.Benchmarks;

public static partial class Program {
    private static readonly Engine Drawer = Engine.All[0];

    public static void Main() { }

    [JSExport("render")]
    public static string Render(string source) => Drawer.Render(source).Svg ?? "";

    [JSExport("measure")]
    public static string Measure(string source, int n) {
        long start = Stopwatch.GetTimestamp();
        RenderOutput output = Drawer.Render(source);
        double first = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        var times = new double[n];
        for (int i = 0; i < n; i++) {
            long t = Stopwatch.GetTimestamp();
            GC.KeepAlive(Drawer.Render(source));
            times[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        }
        Array.Sort(times);
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{{\"firstMs\":{first:F3},\"warmMedianMs\":{(n > 0 ? times[n / 2] : 0):F3},\"n\":{n},\"outputLength\":{output.Svg?.Length ?? output.Pixels}}}");
    }
}
