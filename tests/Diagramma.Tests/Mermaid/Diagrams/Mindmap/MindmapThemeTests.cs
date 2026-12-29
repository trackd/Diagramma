using Diagramma.Imaging;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams.Mindmap;

/// <summary>Mermaid 13's mindmap theme table (packages/diagram-mindmap/src/theme/table.ts, render/paint.ts) and layout config.</summary>
[Collection(SerialImaging.Name)]
public sealed class MindmapThemeTests {
    private const string Tree = "mindmap\n  root((Root))\n    A[Alpha]\n      A1\n    B(Beta)\n      B1\n    C))Gamma((\n    D";

    private static PixelGraph Arrange(string variables, DiagramTheme? theme = null, string tree = Tree) {
        string source = variables.Length == 0 ? tree : $"---\nconfig:\n  themeVariables:\n{variables}---\n{tree}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        string? caption = null;
        return MindmapLowering.Arrange(document, new PixelLayoutOptions { Theme = theme ?? DiagramTheme.Mermaid13 }, ref caption)!;
    }

    [Fact]
    public void SectionVariables_PaintTheirSlotAndTheRootUnderTheTint() {
        PixelGraph graph = Arrange("    mindmapSectionFill1: '#ffe4e6'\n    mindmapSectionBorder1: '#e11d48'\n    mindmapSectionFill2: '#dcfce7'\n" +
            "    mindmapSectionBorder2: '#16a34a'\n    mindmapRootStrokeWidth: 6\n    mindmapRootFontWeight: 400\n");
        // Alpha and its child are section 1, Beta and its child section 2.
        Assert.Equal(0xffe4e6, graph.Boxes[1].Fill);
        Assert.Equal(0xe11d48, graph.Boxes[1].Stroke);
        Assert.Equal(0xffe4e6, graph.Boxes[2].Fill);
        Assert.Equal(0xdcfce7, graph.Boxes[3].Fill);
        Assert.Equal(0x16a34a, graph.Boxes[4].Stroke);
        // Section 3 keeps its tint.
        Assert.Equal(DiagramTheme.Mermaid13.SlotStyle(3).Fill.Rgb, graph.Boxes[5].Fill);
        Assert.Equal((byte)6, graph.Boxes[0].Style.StrokeWidth);
        Assert.Equal(DiagramTheme.Mermaid13.Line, graph.Boxes[0].Stroke);
        Assert.Null(graph.Boxes[0].Style.Decoration);
        Assert.All(graph.Boxes, box => Assert.Equal(DiagramTheme.Mermaid13.NodeText, box.Color));

        PixelGraph plain = Arrange("");
        Assert.Equal((byte)3, plain.Boxes[0].Style.StrokeWidth);
        Assert.Equal(LabelDecoration.Bold, plain.Boxes[0].Style.Decoration);
        Assert.Equal(DiagramTheme.Mermaid13.SlotStyle(1).Fill.Rgb, plain.Boxes[1].Fill);
        Assert.Equal(DiagramTheme.Mermaid13.SlotStyle(1).Stroke.Rgb, plain.Boxes[1].Stroke);
        Assert.All(plain.Lines, line => Assert.Equal(DiagramTheme.Mermaid13.Line, line.Stroke));
    }

    [Fact]
    public void ClassicThemes_ReadNoTintVariables() {
        PixelGraph graph = Arrange("    mindmapSectionFill1: '#ffe4e6'\n    mindmapRootStrokeWidth: 6\n", DiagramTheme.Classic);
        Assert.Equal(DiagramTheme.Classic.Scale[1], graph.Boxes[1].Fill);
        Assert.Equal(DiagramTheme.Classic.Git[0], graph.Boxes[0].Fill);
        Assert.Equal(PixelShapes.MindmapClassicCircle, graph.Boxes[0].Shape);
    }

    [Fact]
    public void TintedNodesOff_OutlinesEachSectionInItsScaleWithNodeBorderEdges() {
        DiagramTheme theme = DiagramTheme.Mermaid13;
        PixelGraph graph = Arrange("    mindmapTintedNodes: false\n");
        Assert.Equal(theme.Scale[1], graph.Boxes[1].Fill);
        Assert.Equal(theme.Scale[1], graph.Boxes[1].Stroke);
        Assert.Equal(theme.Scale[2], graph.Boxes[3].Fill);
        // The rounded root: mainBkg in cScale0 with nodeBorder text.
        Assert.Equal(theme.NodeFill, graph.Boxes[0].Fill);
        Assert.Equal(theme.Scale[0], graph.Boxes[0].Stroke);
        Assert.Equal(theme.NodeStroke, graph.Boxes[0].Color);
        Assert.All(graph.Lines, line => Assert.Equal(theme.NodeStroke, line.Stroke));
        Assert.Equal(PixelShapes.MindmapRounded, graph.Boxes[2].Shape);
    }

    [Fact]
    public void BorderEdgesOff_DrawsEdgesInTheirSectionScale() {
        DiagramTheme theme = DiagramTheme.Mermaid13;
        PixelGraph graph = Arrange("    mindmapTintedNodes: false\n    mindmapBorderEdges: false\n");
        Assert.Equal(theme.Scale[1], graph.Lines[0].Stroke);
        Assert.Contains(graph.Lines, line => line.Stroke == theme.Scale[2]);
        // Under the tint, edges stay lineColor whatever the flag.
        PixelGraph tinted = Arrange("    mindmapBorderEdges: false\n");
        Assert.All(tinted.Lines, line => Assert.Equal(theme.Line, line.Stroke));
    }

    [Fact]
    public void OutlinedNodesOff_DrawsTheFilledLookWithGitZeroRoot() {
        DiagramTheme theme = DiagramTheme.Mermaid13;
        PixelGraph graph = Arrange("    mindmapOutlinedNodes: false\n");
        // The theme's own shapes, without an outline (layout/metrics.ts `themed`).
        Assert.Equal(PixelShapes.MindmapCircle, graph.Boxes[0].Shape);
        Assert.Equal(PixelShapes.MindmapRounded, graph.Boxes[2].Shape);
        Assert.Equal(0, (int)graph.Boxes[0].Style.StrokeWidth!.Value);
        // specs/redux.ts: git0 is #7373f8.
        Assert.Equal(0x7373f8, graph.Boxes[0].Fill);
        Assert.Equal(theme.Scale[1], graph.Boxes[1].Fill);
        Assert.Equal(theme.Scale[1], graph.Lines[0].Stroke);
        // The filled look's edge widths: 14 − 3d.
        Assert.Equal(11, (int)graph.Lines[0].Style.StrokeWidth!.Value);
        Assert.Equal(0xffffff, Arrange("    mindmapOutlinedNodes: false\n", DiagramTheme.Mermaid13Dark).Boxes[0].Fill);
        Assert.Equal(0x123456, Arrange("    mindmapOutlinedNodes: false\n    git0: '#123456'\n").Boxes[0].Fill);
    }

    [Fact]
    public void RoundedNodesOff_DrawsPlainNodesSquareWithTheirRule() {
        PixelGraph graph = Arrange("    mindmapRoundedNodes: false\n");
        Assert.Equal(PixelShapes.MindmapFlatDefault, graph.Boxes[2].Shape);
        Assert.Equal(0x7373f8, graph.Boxes[0].Fill);
        Assert.Equal(DiagramTheme.Mermaid13.Scale[1], graph.Boxes[2].Fill);
    }

    // Mermaid 13.0.0 (render/paint.ts filled and outlinedNode; core/src/theme/specs): the root's ink and outline, the first and
    // third branches' ink, the rule or outline of a plain node, and the first link.
    [Theory]
    [InlineData("classic", 0xffffff, 0x0000ec, 0x000000, 0xffffff, 0xababff, 0xffff78)]
    [InlineData("classic-dark", 0x2c2c2c, 0x797d7d, 0xd3d3d3, 0xd3d3d3, 0xf4ffff, 0x0b0000)]
    [InlineData("forest", 0xffffff, 0x9bc834, 0x000000, 0x000000, 0xd27fff, 0xacff7f)]
    [InlineData("neutral", 0x333333, 0xb4b4b4, 0x333333, 0x333333, 0x0b0b0b, 0xf4f4f4)]
    [InlineData("redux", 0x28253d, 0x28253d, 0x28253d, 0x28253d, 0x28253d, 0x28253d)]
    [InlineData("redux-dark", 0xffffff, 0xffffff, 0xffffff, 0xffffff, 0xffffff, 0xffffff)]
    public void NamedThemes_InkAndOutlineAs13(string theme, int root, int ring, int first, int third, int rule, int link) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse($"---\nconfig:\n  theme: {theme}\n---\nmindmap\n  root((Center))\n    A\n    B\n    C\n");
        string? caption = null;
        PixelGraph graph = MindmapLowering.Arrange(document, Diagramma.Mermaid.Parsing.ThemeReader.Apply(document, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 }), ref caption)!;
        Assert.Equal((root, ring, first, third, rule, link), (graph.Boxes[0].Color, graph.Boxes[0].Stroke, graph.Boxes[1].Color, graph.Boxes[3].Color, graph.Boxes[1].Stroke, graph.Lines[0].Stroke));
    }

    // neo's plain node is flat-bottomed and its rounded one takes the theme's 3 px radius (render/shapes.ts plainPath, paint.ts flat).
    [Fact]
    public void NeoPlainNode_RoundsItsTopCornersOnly() {
        Span<System.Numerics.Vector2> points = stackalloc System.Numerics.Vector2[PixelShapes.MaxPoints];
        points = points[..PixelShapes.Outline(PixelShapes.MindmapFlatDefault, new(50, 20), new(100, 40), points)];
        Assert.Contains(new System.Numerics.Vector2(0, 40), points.ToArray());
        Assert.Contains(new System.Numerics.Vector2(100, 40), points.ToArray());
        Assert.DoesNotContain(new System.Numerics.Vector2(0, 0), points.ToArray());
        Assert.DoesNotContain(new System.Numerics.Vector2(100, 0), points.ToArray());
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("---\nconfig:\n  theme: neo\n---\nmindmap\n  root\n    A\n    B(Round)\n", new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, UseSourceTheme = true }), new RasterOptions());
        Assert.Contains("rx=\"3\"", svg);
        Assert.Contains("<polygon", svg);
    }

    [Fact]
    public void UnreadableValues_KeepTheThemeTable() {
        PixelGraph graph = Arrange("    mindmapSectionFill1: notacolor\n    mindmapSectionFill0: '#ff0000'\n    mindmapSectionFill12: '#ff0000'\n" +
            "    mindmapTintedNodes: maybe\n    mindmapRootStrokeWidth: wide\n");
        PixelGraph plain = Arrange("");
        Assert.Equal(plain.Boxes.Select(box => (box.Fill, box.Stroke, box.Style.StrokeWidth)), graph.Boxes.Select(box => (box.Fill, box.Stroke, box.Style.StrokeWidth)));
        Assert.Equal(plain.Lines.Select(line => line.Stroke), graph.Lines.Select(line => line.Stroke));
    }

    [Theory]
    [InlineData(60, 120)]
    [InlineData(300, 300)]
    [InlineData(5000, 1200)]
    public void MaxNodeWidth_IsClampedTo120Through1200(int authored, int width) {
        string label = string.Join(' ', Enumerable.Repeat("word", 80));
        string source = $"---\nconfig:\n  mindmap:\n    maxNodeWidth: {authored}\n---\nmindmap\n  root\n    {label}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        string? caption = null;
        PixelGraph graph = MindmapLowering.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 }, ref caption)!;
        Assert.InRange(graph.Boxes[1].Text.Size.X, width * 0.75f, width);
    }

    [Fact]
    public void Padding_ReachesTheClassicPaddedShapesButNotRoundedOnes() {
        const string tree = "mindmap\n  root((Root))\n    A(Alpha)\n    B";
        PixelGraph Padded(int padding, DiagramTheme theme) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse($"---\nconfig:\n  mindmap:\n    padding: {padding}\n---\n{tree}");
            string? caption = null;
            return MindmapLowering.Arrange(document, new PixelLayoutOptions { Theme = theme }, ref caption)!;
        }
        PixelGraph narrow = Padded(10, DiagramTheme.Mermaid13), wide = Padded(30, DiagramTheme.Mermaid13);
        Assert.Equal(narrow.Boxes[1].Size, wide.Boxes[1].Size);
        Assert.Equal(narrow.Boxes[0].Size, wide.Boxes[0].Size);
        PixelGraph classicNarrow = Padded(10, DiagramTheme.Classic), classicWide = Padded(30, DiagramTheme.Classic);
        // The classic rounded shape pads 15 a side; the default node and the circle grow by mindmap.padding.
        Assert.Equal(classicNarrow.Boxes[1].Size, classicWide.Boxes[1].Size);
        Assert.Equal(classicNarrow.Boxes[2].Size.X + 80, classicWide.Boxes[2].Size.X, 2);
        Assert.Equal(classicNarrow.Boxes[0].Size.X + 40, classicWide.Boxes[0].Size.X, 2);
    }

    [Theory]
    [InlineData("elk")]
    [InlineData("tidy-tree")]
    [InlineData("cose-bilkent")]
    public void LayoutAlgorithm_ChangesNothing(string algorithm) {
        // Mermaid 13 keeps mindmap.layoutAlgorithm in its schema (config-defaults.ts: "cose-bilkent") but no code reads it:
        // the mindmap draws the same, without a warning, whatever it names.
        const string body = "mindmap\n  root((Plan))\n    a[Books]\n      b\n    d(Music)\n";
        static string Svg(string source, out int diagnostics) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(source);
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 }));
            diagnostics = document.Diagnostics.Length;
            return Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions());
        }
        string expected = Svg(body, out _);
        Assert.Equal(expected, Svg($"---\nconfig:\n  mindmap:\n    layoutAlgorithm: {algorithm}\n---\n{body}", out int count));
        Assert.Equal(0, count);
    }

    /// <summary>
    /// A gradient outlines every node, filled as a box: under neo, and with useGradient in a theme that otherwise tints its nodes
    /// (diagram-mindmap render/paint.ts outlinedNode).
    /// </summary>
    [Theory]
    [InlineData("theme: neo")]
    [InlineData("themeVariables:\n    useGradient: true")]
    public void Mermaid13_Gradient_OutlinesEveryNode(string config) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  " + config + "\n---\n" + Tree, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 }));
        Assert.Equal(7, Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions()).Split("stroke=\"url(#").Length - 1);
    }

    /// <summary>The dark theme tints each branch with its outline's colour, 16 % over the background, as mindmapSectionFill1 to 3 in 13.0.0's drawing.</summary>
    [Fact]
    public void Mermaid13Dark_TintsEachBranch() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("mindmap\n  root((Root))\n    A\n    B\n    C", new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13Dark }));
        string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions());
        foreach (string branch in (string[])["fill=\"#173339\" stroke=\"#2dd4bf\"", "fill=\"#382824\" stroke=\"#fb923c\"", "fill=\"#153340\" stroke=\"#22d3ee\""])
            Assert.Contains(branch, svg, StringComparison.Ordinal);
    }

    /// <summary>
    /// Base and forest darken an author's cScale slot as they do their own before they take its inverse, the rule under a plain node
    /// (core theme/specs/base-scales.ts <c>darkenedScale</c>); measured from 13.0.0.
    /// </summary>
    [Theory]
    [InlineData("base", "#0034a2", "#be6b03")]
    [InlineData("forest", "#9070d9", "#fdcb8d")]
    public void PlainNodes_AreRuledInTheirSlotsInverse(string theme, string root, string rule) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  theme: " + theme + "\n  themeVariables:\n    cScale1: '#bfdbfe'\n---\nmindmap\n  root\n    A", new PixelLayoutOptions { UseSourceTheme = true }));
        string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("stroke=\"" + root + "\"", svg, StringComparison.Ordinal);
        Assert.Contains("stroke=\"" + rule + "\"", svg, StringComparison.Ordinal);
    }
}
