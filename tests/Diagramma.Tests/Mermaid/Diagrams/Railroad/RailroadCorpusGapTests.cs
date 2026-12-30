using System.Globalization;
using Diagramma.Imaging;
using Diagramma.Layout;

namespace Diagramma.Tests.Mermaid.Diagrams.Railroad;

/// <summary>
/// Railroad statements the Mermaid 13 corpus has no accepted case for, probed with 13.0.0: each is accepted there, and
/// here keeps its accessible text and its rule.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class RailroadCorpusGapTests {
    [Theory]
    [InlineData("railroad-abnf-beta\naccTitle: Grammar\naccDescr: About it\na = \"x\" ;", "Grammar", "About it")]
    [InlineData("railroad-peg-beta\naccTitle: Grammar\naccDescr: About it\na <- \"x\" ;", "Grammar", "About it")]
    [InlineData("railroad-peg-beta\naccTitle: Grammar\naccDescr {\nmulti\n}\na <- \"x\" ;", "Grammar", "multi")]
    public void AccessibleText_IsKeptInEveryNotation(string source, string title, string description) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(title, scene.AccessibleTitle);
        Assert.Equal(description, scene.AccessibleDescription);
    }

    /// <summary>Stacked loops are drawn one around the other, and a string is one line whose blanks take their room (13.0.0's sizes, rounded up).</summary>
    [Theory]
    [InlineData("railroad-ebnf-beta\na = b*+? c+* ;", 360, 165)]
    [InlineData("railroad-ebnf-beta\na = b ? ? ;", 203, 125)]
    [InlineData("railroad-ebnf-beta\na = [b]? , {c}+ , (d*)* ;", 438, 165)]
    [InlineData("railroad-ebnf-beta\na = c - b*? ;", 275, 145)]
    [InlineData("railroad-peg-beta\na <- \"x\ny\" ;", 133, 87)]
    [InlineData("railroad-ebnf-beta\na = \"  x   y  \" , \"\\n\\tz\" ;", 201, 87)]
    [InlineData("railroad-ebnf\ngreeting = \"Hello\" \" \" \"World\" ;", 291, 87)]
    public void Canvas_IsMermaid13s(string source, int width, int height) =>
        Assert.Equal((width, height), MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }).GetSize());

    /// <summary>Past 32 stacked postfixes the loops so far are taken together: what the rule matches stays.</summary>
    [Fact]
    public void ManyStackedPostfixes_StillDraw() =>
        Assert.NotNull(MermaidDiagram.Arrange("railroad-ebnf-beta\na = b" + new string('?', 200) + "* ;"));

    /// <summary>
    /// Whole tracks lie on one another, so painting them grew with the square of the pieces: 5 s for 511. Past 64 each one starts
    /// where it leaves the one before it, and the uprights still have no gap.
    /// </summary>
    [Theory]
    [InlineData(64, false)]
    [InlineData(65, true)]
    [InlineData(1_000, true)]
    public void A_choice_of_many_paints_its_uprights_once(int pieces, bool once) {
        string source = "railroad-ebnf-beta\na = b" + string.Concat(Enumerable.Repeat(" | b", pieces - 1)) + " ;";
        string svg = FlatSvg.Of(new ImageRenderer().RenderSvg(MermaidDiagram.Arrange(source)));
        List<(float X, float Top, float Bottom)> uprights = [];
        foreach (string[] path in svg.Split("<path d=\"").Skip(1).Select(static path => path.Split('"')).Where(static path => path[2] == "none")) {
            float[][] points = [.. path[0].Split(' ').Where(static point => point.Contains(',')).Select(static point =>
                point.TrimStart('M', 'C', 'L').Split(',').Select(static number => float.Parse(number, CultureInfo.InvariantCulture)).ToArray())];
            for (int i = 1; i < points.Length; i++)
                if (points[i][0] == points[i - 1][0])
                    uprights.Add((points[i][0], MathF.Min(points[i][1], points[i - 1][1]), MathF.Max(points[i][1], points[i - 1][1])));
        }
        float height = uprights.Max(static line => line.Bottom) - uprights.Min(static line => line.Top);
        Assert.True(height > pieces * 20);
        Assert.Equal(once, uprights.Sum(static line => line.Bottom - line.Top) < height * 3); // two uprights, and what they share
        foreach (IGrouping<float, (float X, float Top, float Bottom)> upright in uprights.GroupBy(static line => line.X).Where(static lines => lines.Count() > 30)) {
            int gaps = 0;
            float reached = float.NegativeInfinity;
            foreach ((_, float top, float bottom) in upright.OrderBy(static line => line.Top)) {
                gaps += reached > float.NegativeInfinity && top > reached ? 1 : 0;
                reached = MathF.Max(reached, bottom);
            }
            Assert.Equal(1, gaps); // the choice's own track, between the tracks up and those down
        }
    }

    [Fact]
    public void EbnfDefine_IsAnEquals() {
        using MermaidDocument document = SceneParser.Parse("railroad-ebnf-beta\na ::= \"x\" ;");
        Assert.Empty(document.Diagnostics.ToArray());
        RailroadRule rule = Assert.Single(Rules(document));
        Assert.Equal("a", rule.Name.ToString());
    }

    private static List<RailroadRule> Rules(MermaidDocument document) {
        var list = new List<RailroadRule>();
        foreach (RailroadRule rule in document.Descendants<RailroadRule>())
            list.Add(rule);
        return list;
    }

    /// <summary>
    /// Nested choices double the rows of the text every few levels. All of them were painted, twice, before the size was looked at:
    /// 24 levels took 3 seconds and 32 did not end; no more is painted than the limit now.
    /// </summary>
    [Theory]
    [InlineData("(b, {", "} | d)")]
    [InlineData("(b | ", ")")]
    [InlineData("(b | [", "])")]
    public void Nested_choices_are_drawn_or_refused_without_painting_them_all(string open, string close) {
        static string Nested(string open, string close, int levels) =>
            $"railroad-ebnf-beta\na = {string.Concat(Enumerable.Repeat(open, levels))}c{string.Concat(Enumerable.Repeat(close, levels))} ;\n";
        Assert.True(MermaidDiagram.TryArrangeText(Nested(open, close, 8), out _));
        foreach (int levels in (ReadOnlySpan<int>)[32, 50, 100]) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(Nested(open, close, levels));
            long before = GC.GetAllocatedBytesForCurrentThread();
            Assert.Null(OrNull.ArrangeText(document));
            Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 400_000_000);
            Assert.Contains(document.Diagnostics.ToArray(), static d => d.Severity == DiagnosticSeverity.Error);
        }
    }
}
