using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams;

/// <summary>
/// No two link labels cover each other, in every accepted corpus drawing of a type with links, laid out by each engine whose
/// links share trunks. The drawings where they do are listed with the number of pairs, so that each can only improve: seven links
/// between two boxes, and links boxed in by the next region or by a frame.
/// </summary>
public sealed class LinkLabelCorpusTests {
    [Theory]
    [InlineData("tidy-tree", 300, "")]
    [InlineData("compass", 300, """
        er-v12-specs/v12-docs/entityRelationshipDiagram.md#19 1
        usecase-cases/usecase-cases/operators-labelled 8
        """)]
    [InlineData("swimlane", 300, "")]
    public void Labels_KeepClearOfEachOther(string engine, int least, string known) {
        using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance", "mermaid13-corpus.json")));
        SortedDictionary<string, int> covered = new(StringComparer.Ordinal);
        int labels = 0;
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            string source = entry.GetProperty("source").GetString()!;
            if (entry.GetProperty("module").GetString() is not ("agentflow" or "class" or "er" or "flowchart" or "requirement" or "state" or "usecase")
                || !entry.GetProperty("accepted").GetBoolean())
                continue;
            using var context = new MermaidParserContext();
            if (MermaidDiagram.Arrange(context.Parse(WithEngine(source, engine)), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }) is not { } scene)
                continue;
            List<(float Left, float Top, float Right, float Bottom)> pills = Pills(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!);
            labels += pills.Count;
            int pairs = 0;
            for (int i = 0; i < pills.Count; i++)
                for (int j = 0; j < i; j++)
                    pairs += MathF.Min(pills[i].Right, pills[j].Right) - MathF.Max(pills[i].Left, pills[j].Left) > 0.5f
                        && MathF.Min(pills[i].Bottom, pills[j].Bottom) - MathF.Max(pills[i].Top, pills[j].Top) > 0.5f ? 1 : 0;
            if (pairs > 0)
                covered[entry.GetProperty("id").GetString()!] = pairs;
        }
        Assert.Equal(known.ReplaceLineEndings("\n"), string.Join('\n', covered.Select(static pair => $"{pair.Key} {pair.Value}")));
        Assert.True(labels >= least, $"only {labels} labels found");
    }

    // The engine as a directive, after the front matter where there is some.
    private static string WithEngine(string source, string engine) {
        int at = 0;
        if (source.TrimStart().StartsWith("---", StringComparison.Ordinal) && source.IndexOf("\n---", StringComparison.Ordinal) is var end and > 0)
            at = source.IndexOf('\n', end + 1) is var line and > 0 ? line + 1 : 0;
        return source.Insert(at, $"%%{{init: {{\"layout\": \"{engine}\"}}}}%%\n");
    }

    // A label's background: a filled rectangle and its outline, one after the other.
    private static List<(float Left, float Top, float Right, float Bottom)> Pills(XElement svg) {
        List<(float, float, float, float)> pills = [];
        XElement? before = null;
        foreach (XElement rect in svg.Descendants().Where(static e => e.Name.LocalName == "rect")) {
            if (before is not null && (string?)rect.Attribute("fill") == "none" && rect.Attribute("stroke") is not null && before.Attribute("stroke") is null
                && (string?)rect.Attribute("rx") == "6" && new[] { "x", "y", "width", "height", "rx" }.All(name => (string?)rect.Attribute(name) == (string?)before.Attribute(name))) {
                (float x, float y) = (Number(rect, "x"), Number(rect, "y"));
                pills.Add((x, y, x + Number(rect, "width"), y + Number(rect, "height")));
            }
            before = rect;
        }
        return pills;
    }

    private static float Number(XElement element, string name) => float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);
}
