using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams;

/// <summary>
/// Mermaid 13's <c>clearTitles</c> (core/src/layout/layered/titles.ts) moves a group's title only where a route runs through
/// it. Every accepted corpus drawing of a type with group titles is checked for a title that moved with nothing across it;
/// an edge that ends on the frame does not cross the title.
/// </summary>
public sealed partial class GroupTitleCorpusTests {
    /// <summary>A module and the fewest titles its corpus cases show, so that a type whose titles are not found fails.</summary>
    [Theory]
    [InlineData("flowchart", 60)]
    [InlineData("agentflow", 60)]
    [InlineData("class", 40)]
    [InlineData("er", 30)]
    [InlineData("state", 60)]
    public void Title_MovesOnlyWhereARouteRunsThroughIt(string module, int least) {
        using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance", "mermaid13-corpus.json")));
        List<string> wrong = [];
        int titles = 0;
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            string source = entry.GetProperty("source").GetString()!;
            // A chosen title position has another default place.
            if (entry.GetProperty("module").GetString() != module || !entry.GetProperty("accepted").GetBoolean() || source.Contains("itlePosition", StringComparison.Ordinal))
                continue;
            if (Arrange(source) is not { } scene || !scene.Parts.Any(static part => part.Kind == ScenePartKind.Group && part.Text.Length > 0))
                continue;
            XElement svg = Svg(scene);
            List<Vector2[]> lines = [.. svg.Descendants().Where(static e => e.Name.LocalName == "path" && (string?)e.Attribute("fill") == "none").Select(static e => Points((string)e.Attribute("d")!))];
            for (int i = 0; i < scene.Parts.Count; i++) {
                if (scene.Parts[i].Kind != ScenePartKind.Group || scene.Parts[i].Text.Length == 0)
                    continue;
                (Vector2 min, Vector2 max) = scene.PartBounds(i);
                if (Title(svg, scene.Parts[i].Text, min, max) is not { } title)
                    continue;
                titles++;
                float middle = (min.X + max.X) / 2;
                if (MathF.Abs(title.X - middle) <= 1)
                    continue;
                // By an average glyph, with a fifth more for wide ones.
                float half = (scene.Parts[i].Text.Length * title.Size * 0.33f) + 2, top = title.Y - (title.Size * 0.8f), bottom = title.Y + (title.Size * 0.2f);
                if (!lines.Any(line => Crosses(line, new(middle - half, top), new(middle + half, bottom))))
                    wrong.Add($"{entry.GetProperty("id").GetString()}: {scene.Parts[i].Text} is {title.X - middle:0.#} px off the middle of its frame");
            }
        }
        Assert.Empty(wrong);
        Assert.True(titles >= least, $"only {titles} titles found");
    }

    /// <summary>13.0.0's title places (probes of the corpus cases). None is crossed, although an edge ends on each of these frames.</summary>
    [Theory]
    [InlineData("stateDiagram-v2\n    [*] --> First\n\n    state First {\n        [*] --> Second\n\n        state Second {\n            [*] --> second\n            second --> Third\n\n            state Third {\n                [*] --> third\n                third --> [*]\n            }\n        }\n    }\n", "First=136 Second=136 Third=136")]
    [InlineData("erDiagram\n    subgraph title1\n        A1 ||--|| A2 : links\n    end\n\n    subgraph title2\n        B1 ||--|| B2 : links\n    end\n\n    subgraph title3\n        C1 ||--|| C2 : links\n    end\n\n    title1 ||--|| title2 : links\n    title2 ||--|| title3 : links\n    title2 ||--|| C2 : links\n", "title1=90 title2=90 title3=119")]
    // Lines run through these titles, which stand beside them.
    [InlineData("flowchart TB\nA[Plain] --> B[Filled]\nA --> C[Bold text here]\nsubgraph S [Styled group]\n  B --> D{Direct}\nend\n", "Styled group=67.3")]
    [InlineData("flowchart BT\nsubgraph build [Build]\n    A[Read source] --> B[Compile]\nend\nB -->|artifact| C[Publish]\n", "Build=82.43")]
    public void Mermaid13_TitlePlaces(string source, string places) {
        PixelScene scene = Arrange(source)!;
        XElement svg = Svg(scene);
        foreach (Match place in PlacePattern().Matches(places)) {
            string text = place.Groups[1].Value;
            int part = scene.Parts.ToList().FindIndex(part => part.Kind == ScenePartKind.Group && part.Text == text);
            (Vector2 min, Vector2 max) = scene.PartBounds(part);
            Assert.InRange(Title(svg, text, min, max)!.Value.X - float.Parse(place.Groups[2].Value, CultureInfo.InvariantCulture), -0.6f, 0.6f);
        }
    }

    private static PixelScene? Arrange(string source) {
        using var context = new MermaidParserContext();
        return MermaidDiagram.Arrange(context.Parse(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
    }

    private static XElement Svg(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;

    private static (float X, float Y, float Size)? Title(XElement svg, string text, Vector2 min, Vector2 max) {
        foreach (XElement element in svg.Descendants()) {
            if (element.Name.LocalName != "text" || (string?)element.Attribute("text-anchor") != "middle" || element.Value != text)
                continue;
            float x = Number(element, "x"), y = Number(element, "y");
            if (x > min.X && x < max.X && y > min.Y && y < max.Y)
                return (x, y, Number(element, "font-size"));
        }
        return null;
    }

    private static bool Crosses(Vector2[] line, Vector2 min, Vector2 max) {
        for (int i = 1; i < line.Length; i++) {
            for (int step = 0; step <= 64; step++) {
                Vector2 at = line[i - 1] + ((line[i] - line[i - 1]) * (step / 64f));
                if (at.X > min.X && at.X < max.X && at.Y > min.Y && at.Y < max.Y)
                    return true;
            }
        }
        return false;
    }

    private static Vector2[] Points(string d) {
        float[] values = [.. NumberPattern().Matches(d).Select(static m => float.Parse(m.Value, CultureInfo.InvariantCulture))];
        var points = new Vector2[values.Length / 2];
        for (int i = 0; i < points.Length; i++)
            points[i] = new(values[2 * i], values[(2 * i) + 1]);
        return points;
    }

    private static float Number(XElement element, string name) => float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"-?\d+(?:\.\d+)?(?:e-?\d+)?")]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"(\S.*?)=([\d.]+)")]
    private static partial Regex PlacePattern();
}
