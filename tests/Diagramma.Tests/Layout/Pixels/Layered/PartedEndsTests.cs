using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>
/// Deliberate (deliberate-differences.json, Layered edges): where the ends on one side of an oval, circle or other shape that is
/// not a rectangle do not fit in the part of it Mermaid 13 spreads them along, 13.0.0 draws them into one point, their marks on top
/// of each other. Here they take most of the side, each with its own place.
/// </summary>
public sealed partial class PartedEndsTests {
    private const string OperatorsLabelled = "usecase-beta\nA -- label --> B\nA <-- label -- B\nA o-- label -- B\nA x-- label -- B\nA -- label --o B\nA -- label --x B\nA -- label -- B\n";

    [Theory]
    [InlineData("((Text))", 7, 6.5)]
    [InlineData("([Text])", 7, 5)]
    [InlineData("{{Text}}", 7, 5)]
    [InlineData("[/Text/]", 3, 7.5)]
    public void EndsWithMarks_OnAShapeThatNarrows_KeepTheirOwnPlaces(string shape, int count, double least) {
        string source = "flowchart LR\n" + string.Concat(Enumerable.Range(0, count).Select(i => $"S{i} {(i % 3 == 0 ? "-->" : i % 3 == 1 ? "--o" : "--x")} T{shape}\n"));
        AssertApart(Lines(source).Select(static line => line[^1].Y), count, least);
    }

    [Theory]
    [InlineData(5, 10.5)]
    [InlineData(7, 7.5)]
    public void EndsWithMarks_OnAnOval_KeepTheirOwnPlaces(int count, double least) {
        string source = "usecase-beta\n" + string.Concat(Enumerable.Range(0, count).Select(i => $"S{i} {(i % 3 == 0 ? "-->" : i % 3 == 1 ? "--o" : "--x")} T\n"));
        AssertApart(Lines(source).Select(static line => line[^1].Y), count, least);
    }

    /// <summary>The corpus' operators-labelled: ends with a mark at the second oval, which 13.0.0 draws into one point with the four without.</summary>
    [Fact]
    public void SevenLinksBetweenTwoOvals_EndApart() {
        List<(float X, float Y)[]> lines = Lines(OperatorsLabelled);
        float middle = lines.SelectMany(static line => line).Average(static point => point.X);
        List<float> ends = [.. lines.Select(static line => line[0].X > line[^1].X ? line[0] : line[^1]).Where(point => point.X > middle).Select(static point => point.Y)];
        AssertApart(ends, 7, 3.5);
    }

    /// <summary>Ends that fit stay where 13.0.0 has them: three on a use case's oval, in the middle half of its side.</summary>
    [Fact]
    public void Mermaid13_EndsThatFit_StayInTheMiddle() {
        List<float> ends = [.. Lines("usecase-beta\nS0 --> T\nS1 --> T\nS2 --> T\n").Select(static line => line[^1].Y).Order()];
        Assert.Equal([143.1f, 150.7f, 158.3f], ends.Select(static y => MathF.Round(y, 1)));
    }

    private static void AssertApart(IEnumerable<float> places, int count, double least) {
        List<float> ends = [.. places.Order()];
        Assert.Equal(count, ends.Count);
        for (int i = 1; i < ends.Count; i++)
            Assert.True(ends[i] - ends[i - 1] >= least, string.Join(" ", ends.Select(static y => y.ToString("0.0", CultureInfo.InvariantCulture))));
    }

    // Links are the open curves and rounded steps; a cross or a head has no curve in it.
    private static List<(float X, float Y)[]> Lines(string source) {
        using var context = new MermaidParserContext();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.Parse(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        List<(float X, float Y)[]> lines = [];
        foreach (XElement path in svg.Descendants().Where(static e => e.Name.LocalName == "path" && (string?)e.Attribute("fill") == "none" && ((string)e.Attribute("d")!).Contains('C'))) {
            float[] values = [.. NumberPattern().Matches((string)path.Attribute("d")!).Select(static m => float.Parse(m.Value, CultureInfo.InvariantCulture))];
            var points = new (float X, float Y)[values.Length / 2];
            for (int i = 0; i < points.Length; i++)
                points[i] = (values[2 * i], values[(2 * i) + 1]);
            if (points.Max(static p => p.X) - points.Min(static p => p.X) > 25)
                lines.Add(points);
        }
        return lines;
    }

    [GeneratedRegex(@"-?\d+(?:\.\d+)?(?:e-?\d+)?")]
    private static partial Regex NumberPattern();
}
