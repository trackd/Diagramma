using System.Numerics;
using System.Security.Cryptography;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialImaging.Name)]
public sealed class ClassCardinalityTests {
    [Theory]
    [InlineData("one or more", "one or more")]
    [InlineData("1,2 / ?", "1,2 / ?")]
    [InlineData("", "")]
    [InlineData("1 &amp; 2", "1 & 2")]
    [InlineData("&#42;", "*")]
    [InlineData("&#128512;", "\U0001F600")]
    [InlineData("<b>many</b>", "many")]
    [InlineData("`**many**`", "many")]
    public void QuotedEndpointText_DecodesWithoutChangingRawPresenceOrSpans(string authored, string expected) {
        string source = Source("-->", authored, "zero or one");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (ClassRelation relation in document.Descendants<ClassRelation>()) {
            Assert.True(relation.HasFromCardinality);
            Assert.True(relation.HasToCardinality);
            Assert.Equal(authored, relation.FromCardinality.ToString());
            Assert.Equal(source.IndexOf('"') + 1, relation.FromCardinalitySpan.Start);
            Assert.Equal(authored.Length, relation.FromCardinalitySpan.Length);
        }
        foreach (bool modern in new[] { false, true }) {
            Assert.True(ClassLayout.Arrange(document, Options(modern), null, out PixelSceneBuilder? builder, out Vector2 size));
            PixelScene scene = builder.Build(size.X, size.Y);
            Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
            Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
            if (expected.Length > 0)
                Assert.Contains(builder.Labels, label => label.Value == expected);
            Assert.Contains(builder.Labels, label => label.Value == "zero or one");
        }
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("-->")]
    [InlineData("<--")]
    [InlineData("<|--")]
    [InlineData("--|>")]
    [InlineData("*--")]
    [InlineData("--*")]
    [InlineData("<-->")]
    [InlineData("--()")]
    [InlineData("()--")]
    public void EndpointStyles_FollowTheirAuthoredClassThroughMarkerAndRankingReversal(string arrow) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(arrow, "<b>from</b>", "<i>to</i>"));
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, Options(true)));
        PixelGraph.Line line = Assert.Single(graph.Lines);
        bool fromFirst = graph.Boxes[graph.Graph.Edges[0].From].Label == "A";
        Assert.Equal(fromFirst ? "from" : "to", line.StartText);
        Assert.Equal(fromFirst ? "to" : "from", line.EndText);
        Assert.NotNull(graph.TerminalLabels(0).Start);
        Assert.NotNull(graph.TerminalLabels(0).End);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, null, keep: true);
        Assert.True((Assert.Single(builder.Labels, label => label.Value == "from").Decoration & LabelDecoration.Bold) != 0);
        Assert.True((Assert.Single(builder.Labels, label => label.Value == "to").Decoration & LabelDecoration.Italic) != 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DecodedEndpointBudgets_ReportTheOriginalSideAndRemainRetriable(bool to) {
        const string authored = "&#65;&#66;&#10;&#67;&#68;";
        string source = Source("<-->", to ? "1" : authored, to ? authored : "1");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, Options(true) with { MaxLabelLength = 4 }));
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TextTooLong, error.Code);
            Assert.Equal(authored, document.Text(error.Span).ToString());
            Assert.Equal(source.IndexOf(authored, StringComparison.Ordinal), error.Span.Start);
        }
        Assert.True(ClassLayout.Arrange(document, Options(true) with { MaxLabelLength = 5 }, null, out PixelSceneBuilder? builder, out _));
        Assert.Contains(builder.Labels, label => label.Value == "AB");
        Assert.Contains(builder.Labels, label => label.Value == "CD");
        Assert.Single(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DecodedEndpointControls_AreDroppedAsMermaidDrawsThem(bool to) {
        const string authored = "bad&#7;text";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("--()", to ? "1" : authored, to ? authored : "1"));
        for (int retry = 0; retry < 2; retry++)
            Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("TB", false)]
    [InlineData("BT", false)]
    [InlineData("LR", false)]
    [InlineData("RL", false)]
    [InlineData("TB", true)]
    [InlineData("BT", true)]
    [InlineData("LR", true)]
    [InlineData("RL", true)]
    public void MultilineEndpoints_StayInsideTheCanvasAndOutsideClassBoxes(string direction, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\ndirection " + direction + "\nA \"one<br/>or more\" --> \"zero<br/>or one\" B");
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, Options(modern)));
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(2, graph.EndLabels.Count);
        Vector2 from = graph.EndLabels[0].Center, to = graph.EndLabels[1].Center;
        Assert.True(direction switch {
            "TB" => from.Y < to.Y,
            "BT" => from.Y > to.Y,
            "LR" => from.X < to.X,
            _ => from.X > to.X,
        });
        foreach ((Vector2 Center, Vector2 Size) end in graph.EndLabels) {
            Vector2 min = end.Center - (end.Size / 2), max = end.Center + (end.Size / 2);
            Assert.InRange(min.X, 0, size.X);
            Assert.InRange(min.Y, 0, size.Y);
            Assert.InRange(max.X, 0, size.X + 0.1f);
            Assert.InRange(max.Y, 0, size.Y + 0.1f);
            for (int node = 0; node < 2; node++) {
                (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(node);
                Assert.True(max.X <= bounds.Min.X || min.X >= bounds.Max.X || max.Y <= bounds.Min.Y || min.Y >= bounds.Max.Y,
                    $"End {min}..{max} intersects class {node}: {bounds.Min}..{bounds.Max}; size={size}; graph={graph.Graph.Width},{graph.Graph.Height}; route={string.Join(';', graph.Drawn[0].Route)}");
            }
        }
        Assert.Equal(new[] { "one", "or more", "zero", "or one" }, builder.Labels.Where(label => label.Value is not ("A" or "B")).Select(label => label.Value));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LongEndpointWords_WrapAtGraphemeBoundariesAndRemainComplete(bool modern) {
        string authored = string.Concat(Enumerable.Repeat("a\u0301", 280));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("-->", authored, "1"));
        PixelLayoutOptions options = Options(modern) with { WrapWidth = 100 };
        Assert.True(ClassLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel[] rows = builder.Labels.Where(label => label.Value is not ("A" or "B" or "1")).ToArray();
        Assert.True(rows.Length > 2);
        Assert.Equal(authored, string.Concat(rows.Select(label => label.Value)));
        Assert.All(rows, label => {
            Assert.StartsWith("a\u0301", label.Value, StringComparison.Ordinal);
            Assert.InRange(label.Width, 0, 100.1f);
            Assert.InRange(label.Left, 0, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X + 0.1f);
        });
    }

    [Fact]
    public void EndpointStyles_ReachSvgAndCpuPaintingWithTheSameVisibleText() {
        PixelScene styled = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source("-->", "<b>many</b>", "1"), Options(true)));
        PixelScene plain = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source("-->", "many", "1"), Options(true)));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(styled, new RasterOptions()));
        XElement text = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "many");
        Assert.Equal("bold", (string?)text.Attribute("font-weight"));
        var first = new RgbaRaster();
        var second = new RgbaRaster();
        styled.Rasterize(first, new RasterOptions { Labels = RasterLabels.Bake });
        plain.Rasterize(second, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.False(SHA256.HashData(first.Pixels.Span).AsSpan().SequenceEqual(SHA256.HashData(second.Pixels.Span)));
    }

    [Fact]
    public void OrdinaryCardinalities_KeepThePlainDrawingPath() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("-->", "1..*", "0..1"));
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, new PixelLayoutOptions()));
        Assert.Single(graph.Lines);
        Assert.Null(graph.TerminalLabels(0).Start);
        Assert.Null(graph.TerminalLabels(0).End);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StyledEntityBreaks_PreservePhysicalLinesAndEveryRunDecoration(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("-->", "<b>AB&#10;CD</b>", "<i>zero<br/>one</i>"));
        Assert.True(ClassLayout.Arrange(document, Options(modern), null, out PixelSceneBuilder? builder, out _));
        foreach (string value in new[] { "AB", "CD" })
            Assert.True((Assert.Single(builder.Labels, label => label.Value == value).Decoration & LabelDecoration.Bold) != 0);
        foreach (string value in new[] { "zero", "one" })
            Assert.True((Assert.Single(builder.Labels, label => label.Value == value).Decoration & LabelDecoration.Italic) != 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void RichHeadersMembersRelationAndEndpoints_KeepIndependentSparseMetadata() {
        const string source = "classDiagram\nclass A[\"`**Name**`\"] {\ncount$\n}\nA \"<i>from</i>\" --> \"<b>to</b>\" B : <b>link</b>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ClassLayout.Arrange(document, Options(true), null, out PixelSceneBuilder? builder, out _));
        Assert.True((Assert.Single(builder.Labels, label => label.Value == "Name").Decoration & LabelDecoration.Bold) != 0);
        Assert.True((Assert.Single(builder.Labels, label => label.Value == "count").Decoration & LabelDecoration.Underline) != 0);
        Assert.True((Assert.Single(builder.Labels, label => label.Value == "from").Decoration & LabelDecoration.Italic) != 0);
        Assert.True((Assert.Single(builder.Labels, label => label.Value == "to").Decoration & LabelDecoration.Bold) != 0);
        Assert.True((Assert.Single(builder.Labels, label => label.Value == "link").Decoration & LabelDecoration.Bold) != 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("one or more", "one or more")]
    [InlineData("", "")]
    [InlineData("1 &amp; 2", "1 & 2")]
    public void CellCardinality_IsAnyText(string authored, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("-->", authored, "1"));
        Assert.True(ClassLayout.Arrange(document, 80, out TextScene? scene));
        Assert.Contains(expected, scene!.ToText(CellCharset.Unicode), StringComparison.Ordinal);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static string Source(string arrow, string from, string to) => "classDiagram\nA \"" + from + "\" " + arrow + " \"" + to + "\" B";
    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
}
