using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Mindmap;

public sealed class MindmapPixelTests {
    [Fact]
    public void Mermaid13_DefaultMindmapMatchesReferenceGeometry() {
        const string source = "mindmap\n  root((Project))\n    Design\n      Data[Data model]\n      Interface(Interface)\n      Review{{Review}}\n    Build\n      Backend[Backend]\n    Test\n      Unit[Unit tests]\n      Integration(Integration tests)\n    Release";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        var drawing = new PixelSceneBuilder();
        Vector2 size = graph.Draw(drawing, null);
        Assert.InRange(size.X, 665.5, 666.5);
        Assert.InRange(size.Y, 258, 259);
        Assert.All(drawing.Labels, label => Assert.Equal(14, label.FontSize));
        // Mermaid's mindmap `padding` (10) around the label; a rounded node pads more than a rectangle.
        Assert.True(graph.Boxes[2].Size.Y >= graph.Boxes[2].Text.Size.Y + (2 * 10), $"rectangle {graph.Boxes[2].Size}");
        Assert.True(graph.Boxes[3].Size.Y > graph.Boxes[2].Size.Y, $"rounded {graph.Boxes[3].Size} beside rectangle {graph.Boxes[2].Size}");
        Assert.Equal(20, graph.Graph.Items[3].Top - graph.Graph.Items[2].Bottom, 2);
        Assert.Equal(40, graph.Graph.Items[2].Left - graph.Graph.Items[1].Right, 2);
    }

    [Fact]
    public void Mermaid13_NamedThemesKeepHostFontSizeAndExplicitSpacing() {
        const string source = "---\nconfig:\n  theme: base\n---\nmindmap\n  Root\n    Parent\n      First\n      Second";
        var options = new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
            Font = new LabelFont { Size = 20 },
            NodeSpacing = 27,
            RankSpacing = 42,
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, ThemeReader.Apply(document, options), ref caption)!;
        var drawing = new PixelSceneBuilder();
        graph.Draw(drawing, null);
        Assert.All(drawing.Labels, label => Assert.Equal(20, label.FontSize));
        Assert.Equal(27, graph.Graph.Items[3].Top - graph.Graph.Items[2].Bottom, 2);
        Assert.Equal(42, graph.Graph.Items[2].Left - graph.Graph.Items[1].Right, 2);
    }

    [Fact]
    public void Mermaid13_NamedThemeUsesClassicShapesAndBranchColors() {
        const string source = "---\nconfig:\n  theme: base\n---\nmindmap\n  root((Project))\n    Design\n      Data[Data model]\n      Interface(Interface)\n      Review{{Review}}\n    Build\n      Backend[Backend]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, options, ref caption)!;
        var drawing = new PixelSceneBuilder();
        Vector2 size = graph.Draw(drawing, null);
        Assert.InRange(size.X, 642, 643);
        Assert.InRange(size.Y, 185, 186);
        Assert.Equal(PixelShapes.MindmapClassicCircle, graph.Boxes[0].Shape);
        Assert.Equal(PixelShapes.MindmapClassicDefault, graph.Boxes[1].Shape);
        Assert.Equal(PixelShapes.MindmapClassicRounded, graph.Boxes[3].Shape);
        Assert.Equal(PixelShapes.MindmapClassicHexagon, graph.Boxes[4].Shape);
        Assert.Equal(options.Theme!.Scale[0].Rgb, graph.Boxes[0].Fill);
        Assert.Equal(options.Theme.Scale[1], graph.Lines[0].Stroke);
        Assert.Equal([11, 5, 5, 5, 11, 5], graph.Lines.Select(line => (int)line.Style.StrokeWidth!.Value));
        Assert.DoesNotContain(drawing.Commands, command => command.Kind is PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokeEllipse or PixelCommandKind.StrokePolygon);
        Assert.Contains(drawing.Commands, command => command.Kind == PixelCommandKind.StrokeLine && command.Ink.Rgb == (options.Theme.Scale[1].Rgb ^ 0xffffff));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    public void Mermaid13_ShapesUseReferencePaddingAndRoundedCorners(float padding) {
        const string source = "mindmap\n  root((Project))\n    Rounded(Design)\n      Hex{{Review}}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Padding = padding };
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, options, ref caption)!;
        PixelGraph.Box circle = graph.Boxes[0], rounded = graph.Boxes[1], hex = graph.Boxes[2];
        // Mermaid 13 pads its theme shapes by fixed px (layout/metrics.ts), whatever the padding.
        Assert.Equal(circle.Text.Size.Length() + 32, circle.Size.X, 3);
        Assert.Equal(rounded.Text.Size.X + 30, rounded.Size.X, 3);
        Assert.Equal(rounded.Text.Size.Y + 30, rounded.Size.Y, 3);
        Assert.Equal(hex.Text.Size.Y + 32, hex.Size.Y, 3);
        Assert.Equal(hex.Text.Size.X + 70 + (2 * hex.Size.Y / 3.5f), hex.Size.X, 3);
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Contains(XDocument.Parse(svg).Descendants(ns + "rect"), rect => (string?)rect.Attribute("rx") == "12");
    }

    /// <summary>The box round Mermaid's arcs and where the label is from its middle: outlineBox of cloudOutline and bangOutline in 13.0.0.</summary>
    [Theory]
    [InlineData(40, 20, 10, false, 76.762f, 54.033f, -0.815f, -0.736f)]
    [InlineData(40, 20, 10, true, 112.5f, 75, -2.25f, -1.5f)]
    [InlineData(200, 20, 10, false, 262.5f, 130.937f, -5.25f, -3.092f)]
    [InlineData(200, 20, 10, true, 312.5f, 75, -6.25f, -1.5f)]
    [InlineData(40, 20, 0, false, 53.731f, 39.226f, -0.892f, -0.589f)]
    [InlineData(40, 20, 0, true, 75, 50, -1.5f, -1)]
    [InlineData(30, 60, 2, false, 76.506f, 77.381f, -0.44f, -0.471f)]
    [InlineData(30, 60, 2, true, 62.5f, 100, -1.25f, -2)]
    public void Mermaid13_CloudsAndBangs_HaveItsOutline(float width, float height, float padding, bool bang, float wide, float high, float x, float y) {
        ShapeKind kind = bang ? PixelShapes.MindmapBang : PixelShapes.MindmapCloud;
        Vector3 frame = PixelShapes.ArcFrame(kind, new(width, height), padding)!.Value;
        (Vector2 size, Vector2 offset) = PixelShapes.ArcBox(kind, frame);
        Near(new(wide, high), size);
        Near(new(x, y), offset);
        // The outline is centred on its box and goes round the label.
        Span<Vector2> points = stackalloc Vector2[PixelShapes.MaxPoints];
        points = points[..PixelShapes.ArcOutline(kind, new(500, 300), frame, points)];
        Vector2 min = points[0], max = min;
        foreach (Vector2 point in points) {
            (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
            var from = Vector2.Abs(point - new Vector2(500, 300) - offset);
            // With little padding a tall label is under Mermaid's own spikes.
            Assert.False(padding >= 10 && from.X < (width / 2) - 0.1f && from.Y < (height / 2) - 0.1f, $"{point} is inside the label.");
        }
        Near(new(500, 300), (min + max) / 2);
        Near(size, max - min);

        static void Near(Vector2 expected, Vector2 actual) {
            Assert.True(Vector2.Distance(expected, actual) < 0.1f, $"{actual} is not {expected}.");
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n    ::icon(fa fa-nothing)")]
    public void CloudsAndBangs_AreDrawnAsLargeAsTheyAreLaidOut(string icon) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"mindmap\n  root((Root))\n    ))Bang(({icon}\n    )Cloud({icon}");
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        var drawing = new PixelSceneBuilder();
        Vector2 page = graph.Draw(drawing, null, keep: true);
        drawing.Build(page.X, page.Y);
        for (int i = 1; i <= 2; i++) {
            PixelGraph.Box box = graph.Boxes[i];
            Assert.Equal(i == 1 ? PixelShapes.MindmapBang : PixelShapes.MindmapCloud, box.Shape);
            Vector3 frame = box.ArcFrame!.Value;
            // The slot for an icon shown as written is 50 px, its frame at least 60 px tall.
            if (icon.Length > 0)
                Assert.True(frame.Y >= 60 && frame.X > box.LabelSize.X + 50);
            Vector2 min = box.Outline[0], max = min;
            foreach (Vector2 point in box.Outline)
                (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
            Assert.Equal(graph.Graph.Items[i].Width, max.X - min.X, 0.01f);
            Assert.Equal(graph.Graph.Items[i].Height, max.Y - min.Y, 0.01f);
        }
    }

    [Fact]
    public void Branches_AreSplitAroundRootWithDescendantsOnTheirOwnSide() {
        const string source = "mindmap\n  Root\n    First\n      FirstLeaf\n    Second\n      SecondLeaf\n    Third\n      ThirdLeaf";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        float root = items[0].X;
        Assert.True(items[1].X > root && items[2].X > items[1].X);
        // Of two cuts as even as each other, the one Mermaid 13.0.0 draws: two branches right, one left.
        Assert.True(items[3].X > root && items[4].X > items[3].X);
        Assert.True(items[5].X < root && items[6].X < items[5].X);
        var scene = new PixelSceneBuilder();
        Vector2 size = graph.Draw(scene, null, keep: true);
        PixelScene built = scene.Build(size.X, size.Y);
        Assert.Equal(6, graph.Drawn.Count);
        Assert.All(graph.Drawn, line => Assert.NotEmpty(line.Route));
        Assert.Contains(built.Parts, part => part.Kind == ScenePartKind.Edge && part.From == 0 && part.To == 5);
    }

    [Theory]
    [InlineData(3, 2, 1)]
    [InlineData(3, 0, 2)]
    [InlineData(5, 0, 2)]
    public void BranchSplit_BetweenEvenCutsIsMermaids(int branches, int leaves, int right) {
        // Two cuts are equally even: 13.0.0's choice, which its sums of doubles make (core/src/layout/tree/tree.ts split).
        var source = new System.Text.StringBuilder("mindmap\nroot\n");
        for (int branch = 1; branch <= branches; branch++) {
            source.Append("  child").Append(branch).Append('\n');
            for (int leaf = 1; leaf <= leaves; leaf++)
                source.Append("      grandchild ").Append((2 * (branch - 1)) + leaf).Append('\n');
        }
        using var context = new MermaidParserContext();
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(MindmapLayout.Arrange(context.ParseReused(source.ToString()), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref title, out _));
        float root = graph.Graph.Items[0].Center.X;
        Assert.Equal(right, Enumerable.Range(0, branches).Count(branch => graph.Graph.Items[1 + (branch * (leaves + 1))].Center.X > root));
    }

    [Fact]
    public void BranchSplit_BalancesSubtreeHeightsRatherThanBranchCount() {
        const string source = "mindmap\n  Root\n    Large\n      A\n      B\n      C\n    Small1\n    Small2\n    Small3";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!;
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        Assert.True(items[1].X > items[0].X);
        Assert.True(items[5].X < items[0].X && items[6].X < items[0].X && items[7].X < items[0].X);
    }

    [Fact]
    public void ModernTheme_UsesLavenderRootAndPastelBranches() {
        const string source = "mindmap\n  root((Project))\n    Design\n      Model";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("fill=\"#ffffff\"", svg);
        Assert.Contains("fill=\"#f0f1fe\"", svg);
        Assert.Contains("fill=\"#f0fdfa\"", svg);
        Assert.Contains("stroke=\"#1f2240\"", svg);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        Assert.Equal([8, 4], graph.Lines.Select(line => (int)line.Style.StrokeWidth!.Value));
    }

    [Fact]
    public void ModernTheme_BranchCurvesConnectAtNodeCenters() {
        const string source = "mindmap\n  Root\n    Right\n      A\n      B\n    Left\n      C\n      D";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, ref caption)!;
        var drawing = new PixelSceneBuilder();
        Vector2 size = graph.Draw(drawing, null, keep: true);
        PixelScene scene = drawing.Build(size.X, size.Y);
        for (int i = 0; i < graph.Drawn.Count; i++) {
            LayeredGraph.Edge edge = graph.Graph.Edges[i];
            Vector2[] curve = graph.Drawn[i].Curve;
            Assert.Equal(4, curve.Length);
            Assert.Equal(graph.Graph.Items[edge.From].Center.Y, curve[0].Y, 3);
            Assert.Equal(graph.Graph.Items[edge.To].Center.Y, curve[3].Y, 3);
            Assert.Equal(curve[1].X, curve[2].X, 3);
            Assert.Equal(curve[0].Y, curve[1].Y, 3);
            Assert.Equal(curve[3].Y, curve[2].Y, 3);
        }
        Assert.Equal(6, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Vector2[] first = graph.Drawn[0].Curve;
        Vector2 midpoint = (first[0] + (3 * first[1]) + (3 * first[2]) + first[3]) / 8;
        Assert.Equal(ScenePartKind.Edge, scene.Parts[scene.HitTest(midpoint, 2)].Kind);
    }

    [Fact]
    public void ModernTheme_AlignsTreeLevelsAndCentersParentsOverChildren() {
        const string source = "mindmap\n  Root\n    Right\n      Short\n      A longer child label\n    Left one\n      Leaf\n    Left two\n      Upper\n      Lower\n    Left three";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, NodeSpacing = 24, RankSpacing = 40 }, ref caption)!;
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        Assert.Equal(items[2].Left, items[3].Left, 3);
        Assert.Equal(items[6].Right, items[9].Right, 3);
        Assert.Equal((items[2].Y + items[3].Y) / 2, items[1].Y, 3);
        Assert.Equal((items[7].Y + items[8].Y) / 2, items[6].Y, 3);
        Assert.True(items[2].Bottom + 24 <= items[3].Top + 0.001f);
        Assert.True(items[7].Bottom + 24 <= items[8].Top + 0.001f);
        Assert.True(items[0].Left >= 8 && items[0].Top >= 8);
        Assert.True(items[3].Right <= graph.Graph.Width - 8 + 0.001f);
    }

    [Fact]
    public void ModernTheme_SingleNodeAndVertexLimitAreHandled() {
        const string source = "mindmap\n  Root";
        Assert.NotNull(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxVertices = 1 }));
        Assert.False(MermaidDiagram.TryArrange(source + "\n    Child", out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxVertices = 1 }));
    }

    [Fact]
    public void ModernTheme_AsymmetricBranchesDoNotOverlap() {
        const string source = "mindmap\n  Root\n    First\n      A\n        One\n        Two\n        Three\n      A much longer label that wraps across multiple lines\n    Second\n      C\n        Four\n      D\n    Third\n      E\n      F";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
            WrapWidth = 75,
            NodeSpacing = 10,
            RankSpacing = 30,
        }, ref caption)!;
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        for (int i = 0; i < items.Length; i++) {
            for (int j = i + 1; j < items.Length; j++) {
                bool overlap = items[i].Left < items[j].Right - 0.001f && items[j].Left < items[i].Right - 0.001f
                    && items[i].Top < items[j].Bottom - 0.001f && items[j].Top < items[i].Bottom - 0.001f;
                Assert.False(overlap, $"Nodes {i} and {j} overlap.");
            }
        }
    }

    private const string Source = "mindmap\n  root((Project))\n    Design\n      Model\n      Layout\n    Build\n      Tests";

    [Fact]
    public void ThemedTree_UsesRootAndBranchPaletteForShapesAndEdges() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        string? caption = null;
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic };
        PixelGraph graph = MindmapLayout.Arrange(document, options, ref caption)!;

        // The classic family's shapes, with its own padding (core/src/theme/specs/classic-geometry.ts).
        Assert.Equal(PixelShapes.MindmapClassicCircle, graph.Boxes[0].Shape);
        Assert.All(graph.Boxes.Skip(1), box => Assert.Equal(PixelShapes.MindmapClassicDefault, box.Shape));
        int[] fills = [DiagramTheme.Classic.Git[0].Rgb, DiagramTheme.Classic.Scale[1].Rgb, DiagramTheme.Classic.Scale[1].Rgb,
            DiagramTheme.Classic.Scale[1].Rgb, DiagramTheme.Classic.Scale[2].Rgb, DiagramTheme.Classic.Scale[2].Rgb];
        Assert.Equal(fills, graph.Boxes.Select(box => box.Fill!.Value));
        Assert.Equal(0xffffff, graph.Boxes[0].Color);
        Assert.Equal(0x000000, graph.Boxes[1].Color); // cScaleLabel1
        Assert.Equal(fills.Skip(1), graph.Lines.Select(line => line.Stroke));
        // Mermaid 13 sizes an edge by its parent's raw indent past the root's (14 − 3d, d = level + 1): 0 → 11, 2 → 5.
        Assert.Equal([11, 5, 5, 11, 5], graph.Lines.Select(line => (int)line.Style.StrokeWidth!.Value));

        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Source, options), new RasterOptions());
        Assert.Contains($"fill=\"#{fills[0]:x6}\"", svg);
        Assert.Contains($"fill=\"#{fills[1]:x6}\"", svg);
        Assert.Contains($"stroke=\"#{fills[2]:x6}\"", svg);
    }

    [Fact]
    public void BranchColors_WrapAfterElevenAndRespectHostPalette() {
        string source = "mindmap\n  Root\n" + string.Concat(Enumerable.Range(0, 12).Select(i => $"    Branch{i}\n      Leaf{i}\n"));
        RgbaColor[] colors = [.. Enumerable.Range(0, 12).Select(i => (RgbaColor)(0x101010 + i))];
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic with { Git = [0x345678], Scale = colors } };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, options, ref caption)!;

        Assert.Equal(0x345678, graph.Boxes[0].Fill);
        for (int i = 0; i < 12; i++) {
            int expected = colors[(i % 11) + 1].Rgb;
            Assert.Equal(expected, graph.Boxes[(i * 2) + 1].Fill);
            Assert.Equal(expected, graph.Boxes[(i * 2) + 2].Fill);
            Assert.Equal(expected, graph.Lines[i * 2].Stroke);
            Assert.Equal(expected, graph.Lines[(i * 2) + 1].Stroke);
        }
    }

    [Fact]
    public void UnthemedTree_DrawsTheDefaultThemesTree() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, ref caption)!;
        // Without a theme a mindmap is drawn as in the default theme.
        string? themedCaption = null;
        PixelGraph themed = MindmapLayout.Arrange(context.ParseReused(Source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }, ref themedCaption)!;
        Assert.Equal(themed.Boxes.Select(box => (box.Shape, box.Fill)), graph.Boxes.Select(box => (box.Shape, box.Fill)));
        Assert.Equal(themed.Lines.Select(line => line.Stroke), graph.Lines.Select(line => line.Stroke));
        Assert.NotNull(MermaidDiagram.ArrangeText(Source));
    }

    [Fact]
    public void SourceTheme_ColorsExplicitAndBareShapes() {
        const string source = "%%{init: {'theme': 'default', 'themeVariables': {'git0': '#123456', 'cScale0': '#334455', 'cScale1': '#abcdef'}}}%%\n" +
            "mindmap\n  [Root]\n    (Rounded)\n      Bare";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("fill=\"#123456\"", svg);
        Assert.Contains("fill=\"#abcdef\"", svg);
        Assert.Contains("stroke=\"#abcdef\"", svg);
        Assert.DoesNotContain("fill=\"#334455\"", svg);
        Assert.False(document.HasErrors);
    }

    [Fact]
    public void HostTheme_CanOverrideSourceGitAndScaleColors() {
        const string source = "%%{init: {'theme': 'default', 'themeVariables': {'git0': '#123456', 'cScale1': '#abcdef'}}}%%\n" +
            "mindmap\n  Root\n    Branch";
        DiagramTheme theme = DiagramTheme.Classic with { Git = [0x345678], Scale = [0x111111, 0x56789a] };
        var options = new PixelLayoutOptions { Theme = theme };
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions());
        Assert.Contains("fill=\"#345678\"", svg);
        Assert.Contains("fill=\"#56789a\"", svg);
        Assert.Contains("stroke=\"#56789a\"", svg);
        Assert.DoesNotContain("fill=\"#123456\"", svg);
        Assert.DoesNotContain("fill=\"#abcdef\"", svg);
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("classic-dark")]
    [InlineData("forest")]
    [InlineData("neutral")]
    [InlineData("base")]
    public void BuiltInTheme_UsesGitForRootAndScaleForBranch(string name) {
        DiagramTheme theme = DiagramTheme.FromMermaid(name)!;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("mindmap\n  Root\n    Branch");
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, ref caption)!;
        Assert.Equal(theme.Git[0].Rgb, graph.Boxes[0].Fill);
        Assert.Equal(theme.Scale[1].Rgb, graph.Boxes[1].Fill);
        Assert.Equal(theme.Scale[1], graph.Lines[0].Stroke);
    }

    [Fact]
    public void DeepAndShortPaletteTree_RemainsDrawable() {
        string source = "mindmap\n  Root\n" + string.Concat(Enumerable.Range(1, 8).Select(i => new string(' ', (i + 1) * 2) + $"Node{i}\n"));
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic with { Git = [0x345678], Scale = [0x123456] } };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, options, ref caption)!;
        Assert.Equal(0x345678, graph.Boxes[0].Fill);
        Assert.All(graph.Boxes.Skip(1), box => Assert.Equal(0x123456, box.Fill));
        Assert.All(graph.Lines, line => Assert.True(line.Style.StrokeWidth >= 1));
        Assert.NotNull(MermaidDiagram.Arrange(document, options));
    }

    /// <summary>Mermaid cuts a directive before it reads the diagram, so the text of an unknown icon doesn't show one.</summary>
    [Fact]
    public void ADirectiveInAnUnknownIcon_IsNotDrawn() {
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("mindmap\nroot\n  ::icon(a %%{init: {}}%% b)", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XElement icon = Assert.Single(XDocument.Parse(svg).Descendants(), element => element.Name.LocalName == "text" && element.Value.StartsWith('a'));
        Assert.Equal(["a", "b"], icon.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
