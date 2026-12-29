// The engine as a JavaScript module: render(source) is what a page calls, the SVG handed over as UTF-8 for its TextDecoder (NetWasm copies a
// .NET string in pieces with String.fromCharCode, which takes 0.13 ms for 50 KB, 30 times as long); measure(source, n) times n renders inside the module, without that hand-over, and gives {firstMs, warmMedianMs, n, outputLength} as JSON.
using System.Diagnostics;
using System.Runtime.InteropServices.JavaScript;

namespace Diagramma.Benchmarks;

public static partial class Program {
    private static readonly Engine Drawer = Engine.All[0];

    public static void Main() { }

    [JSExport("render")]
    public static byte[] Render(string source) => System.Text.Encoding.UTF8.GetBytes(Drawer.Render(source).Svg ?? "");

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
