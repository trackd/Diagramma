// The page (wwwroot/main.js) calls Bench.Render(source) through [JSExport]; output is the engine's SVG (or, for the
// raster-only CanvasNet, the pixel count as text).
using System.Runtime.InteropServices.JavaScript;
using Diagramma.Benchmarks;

Console.WriteLine("ready");

public static partial class Bench {
    private static readonly Engine Instance = Engine.All[0];

    [JSExport]
    public static string Render(string source) {
        RenderOutput output = Instance.Render(source);
        return output.Svg ?? output.Pixels.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    [JSExport]
    public static string Name() => Instance.Name;
}
