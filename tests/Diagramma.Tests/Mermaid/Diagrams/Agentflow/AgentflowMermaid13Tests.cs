using Diagramma.Mermaid;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

/// <summary>
/// What Mermaid 13.0.0 draws of each source: accepted or refused, its warnings, the view, every box with its paints and every
/// link with its ends (Fixtures/Agentflow/mermaid13.json, read from the SVG that 13.0.0 renders in Node).
/// </summary>
public sealed partial class AgentflowMermaid13Tests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "mermaid13.json")));

    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    [GeneratedRegex(@"-?\d+(\.\d+)?")]
    private static partial Regex Numbers();

    [Theory]
    [MemberData(nameof(Cases))]
    public void Drawing_IsMermaid13s(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(item => item.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        PixelScene? scene = document.HasErrors ? null : OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        if (entry.GetProperty("error").GetBoolean()) {
            // Read here alone: a `;` ends a style with a `#` colour too (deliberate-differences.json).
            Assert.Equal(id != "cl11", Refusal.In(document));
            return;
        }
        Assert.NotNull(scene);
        Assert.Equal(entry.GetProperty("warnings").EnumerateArray().Select(item => item.GetString()!),
            document.Diagnostics.ToArray().Select(item => item.Code.ToString().ToLowerInvariant().Replace("agentflow", "", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        float[] view = Read((string)root.Attribute("viewBox")!);
        JsonElement expectedView = entry.GetProperty("view");
        Assert.Equal(expectedView[0].GetSingle(), view[2], 1f);
        Assert.Equal(expectedView[1].GetSingle(), view[3], 1f);

        var boxes = new List<(float X, float Y, float Width, float Height, string Fill, string Stroke, bool Dashed)>();
        foreach (XElement element in root.Descendants()) {
            string stroke = (string?)element.Attribute("stroke") ?? "none";
            if (element.Name.LocalName is not ("rect" or "polygon") || (string?)element.Attribute("width") == "100%")
                continue;
            float[] at = element.Name.LocalName == "rect"
                ? [(float)element.Attribute("x")!, (float)element.Attribute("y")!, (float)element.Attribute("width")!, (float)element.Attribute("height")!]
                : Bounds(Read((string)element.Attribute("points")!));
            string fill = (string?)element.Attribute("fill") ?? "none";
            // The classic themes' boxes are a fill and then an outline of the same size.
            if (fill == "none")
                fill = boxes.LastOrDefault(item => item.X == at[0] && item.Y == at[1] && item.Width == at[2] && item.Height == at[3]).Fill ?? fill;
            boxes.Add((at[0], at[1], at[2], at[3], fill, stroke, element.Attribute("stroke-dasharray") is not null));
        }
        foreach (JsonElement box in entry.GetProperty("boxes").EnumerateArray())
            Assert.Contains(boxes, item => Near(item.X, box[0]) && Near(item.Y, box[1]) && Near(item.Width, box[2]) && Near(item.Height, box[3])
                && Same(item.Fill, box[4]) && Same(item.Stroke, box[5]) && item.Dashed == box[6].GetBoolean());

        var links = new List<(float[] At, string Stroke, bool Dashed)>();
        foreach (XElement element in root.Descendants().Where(element => element.Name.LocalName == "path" && (string?)element.Attribute("fill") == "none")) {
            float[] at = Read((string)element.Attribute("d")!);
            links.Add(([at[0], at[1], at[^2], at[^1]], (string)element.Attribute("stroke")!, element.Attribute("stroke-dasharray") is not null));
        }
        // 13.0.0 ends a line inside its head, Diagramma at the head's other side.
        foreach (JsonElement link in entry.GetProperty("links").EnumerateArray())
            Assert.Contains(links, item => Near(item.At[0], link[0]) && Near(item.At[1], link[1]) && Near(item.At[2], link[2], 8) && Near(item.At[3], link[3], 8)
                && Same(item.Stroke, link[4]) && item.Dashed == link[5].GetBoolean());
    }

    private static float[] Read(string text) => Numbers().Matches(text).Select(match => float.Parse(match.Value, CultureInfo.InvariantCulture)).ToArray();

    private static float[] Bounds(float[] points) {
        float[] xs = points.Where((_, index) => index % 2 == 0).ToArray(), ys = points.Where((_, index) => index % 2 == 1).ToArray();
        return [xs.Min(), ys.Min(), xs.Max() - xs.Min(), ys.Max() - ys.Min()];
    }

    private static bool Near(float actual, JsonElement expected, float by = 1) => MathF.Abs(actual - expected.GetSingle()) <= by;

    /// <summary>An empty colour is one that 13.0.0 leaves to the browser (a <c>color()</c> or a mix).</summary>
    private static bool Same(string actual, JsonElement expected) => expected.GetString() is { } colour && (colour.Length == 0 || colour == actual);
}
