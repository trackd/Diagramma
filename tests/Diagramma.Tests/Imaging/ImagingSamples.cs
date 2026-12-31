using Diagramma.Mermaid;
using System.Text;
using System.Globalization;

namespace Diagramma.Tests.Imaging;

internal static class ImagingSamples {
    public const string Flowchart = "flowchart TD\n A[Start] --> B{Choice}\n B -->|yes| C(Done)\n B -.-> D((Retry))";
    public const string Pie = "pie showData title Work\n \"Build\" : 40\n \"Test\" : 25\n \"Docs\" : 10";
    public const string XyChart = "xychart\n x-axis [jan, feb, mar]\n bar [3, 5, 2]\n line [1, 4, 6]";

    public static string LargeFlowchart(int nodes = 200, int perRank = 4) {
        var builder = new StringBuilder("flowchart TD\n");
        for (int i = 0; i < nodes; i++)
            builder.Append(CultureInfo.InvariantCulture, $"    N{i}[Node {i}]\n");
        for (int i = perRank; i < nodes; i++)
            builder.Append(CultureInfo.InvariantCulture, $"    N{i - perRank} --> N{i}\n");
        return builder.ToString();
    }

    public static TextScene Parse(string source, int width = 80) => MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width });

    public static IEnumerable<string> FixtureBlocks() {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mermaid.md")).ReplaceLineEndings("\n");
        int index = 0;
        while ((index = text.IndexOf("```mermaid\n", index, StringComparison.Ordinal)) >= 0) {
            int start = index + "```mermaid\n".Length;
            int end = text.IndexOf("\n```", start, StringComparison.Ordinal);
            yield return text[start..end];
            index = end + 4;
        }
    }

    /// <summary>Alpha of pixel (x, y).</summary>
    public static byte Alpha(RgbaRaster raster, int x, int y) => raster.Pixels.Span[(((y * raster.Width) + x) * 4) + 3];

    public static int Rgb(RgbaRaster raster, int x, int y) {
        ReadOnlySpan<byte> p = raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 3);
        return (p[0] << 16) | (p[1] << 8) | p[2];
    }
}
