using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Mindmap;

public sealed class MindmapNarrowLayoutTests {
    private const string Nested = "mindmap\n  root[Project delivery]\n    plan[Plan the work with the team]\n      scope[Agree the project scope]\n      design[Review the proposed design]\n    build[Build and validate the changes]\n      test[Run the independent tests]\n      publish[Prepare the release notes]";
    private const string Circle = "mindmap\n  root((A central topic with a deliberately long description that should remain readable in a narrow terminal panel))\n    first[Discuss the first important point]\n    second[Discuss the next important point]";
    private const string Deep = "mindmap\n  root[Root]\n    one[The first planning task]\n      two[The second implementation task]\n        three[The third validation task]\n          four[The final release task]";

    [Theory]
    [InlineData("nested", false)]
    [InlineData("nested", true)]
    [InlineData("circle", false)]
    [InlineData("circle", true)]
    [InlineData("deep", false)]
    [InlineData("deep", true)]
    public void NarrowBudget_ReducesWidthWithoutShrinkingFontsOrChangingMeaning(string id, bool modern) {
        string source = id switch { "nested" => Nested, "circle" => Circle, _ => Deep };
        (PixelGraph Graph, PixelScene Scene, Vector2 Size) baseline = Render(source, modern, null);
        foreach (int width in new[] { 300, 600, 1200 }) {
            (PixelGraph Graph, PixelScene Scene, Vector2 Size) actual = Render(source, modern, width);
            Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
            Assert.All(actual.Graph.Boxes, box => Assert.Equal(modern ? 14 : 16, box.Text.Font.Size));
            for (int i = 1; i < actual.Graph.Boxes.Count; i++) {
                float before = baseline.Graph.Graph.Items[i].X - baseline.Graph.Graph.Items[0].X;
                float after = actual.Graph.Graph.Items[i].X - actual.Graph.Graph.Items[0].X;
                Assert.Equal(MathF.Sign(before), MathF.Sign(after));
            }
            AssertNoNodeOverlap(actual.Scene);
            if (width == 300) {
                Assert.True(actual.Size.X < baseline.Size.X * 0.8f);
                Assert.True((modern ? 14 : 16) * MathF.Min(1, width / actual.Size.X) >= 8);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GenerousBudget_KeepsTheOriginalDrawing(bool modern) {
        const string source = "mindmap\n  root[Project]\n    a[Plan]\n    b[Ship]";
        (PixelGraph Graph, PixelScene Scene, Vector2 Size) baseline = Render(source, modern, null);
        (PixelGraph Graph, PixelScene Scene, Vector2 Size) actual = Render(source, modern, 1200);
        Assert.Equal(SvgEncoder.EncodeToString(baseline.Scene, new RasterOptions()), SvgEncoder.EncodeToString(actual.Scene, new RasterOptions()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnbreakableTokens_RemainCompleteAndCanOverflowTheHint(bool modern) {
        const string token = "https://example.test/aDeliberatelyLongUnbreakableResourceNameThatMustNotDisappear";
        (PixelGraph Graph, PixelScene Scene, Vector2 Size) actual = Render("mindmap\nroot[Root]\n  a[" + token + "]\n  b[Other content]", modern, 100);
        Assert.True(actual.Size.X > 100);
        PixelGraph.Box node = Assert.Single(actual.Graph.Boxes, box => box.Id == "a");
        Assert.Equal(token, node.Label);
        Assert.Equal(token, Assert.Single(node.Text.Lines.ToArray()).Text);
        Assert.Equal(modern ? 14 : 16, node.Text.Font.Size);
    }

    /// <summary>A hyphen is a place to break, as in Mermaid 13, and nothing of the token is lost at it.</summary>
    [Fact]
    public void HyphenatedTokens_WrapAtTheirHyphensAndStayComplete() {
        const string token = "https://example.test/a-deliberately-long-unbreakable-resource-name-that-must-not-disappear";
        PixelGraph.Box node = Assert.Single(Render("mindmap\nroot[Root]\n  a[" + token + "]\n  b[Other content]", true, 100).Graph.Boxes, box => box.Id == "a");
        Assert.Equal(token, node.Label);
        Assert.True(node.Text.Lines.Count > 1);
        Assert.Equal(token, string.Concat(node.Text.Lines.ToArray().Select(static line => line.Text)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitRankSpacing_RemainsAuthoritativeDuringWrapping(bool modern) {
        (PixelGraph Graph, PixelScene Scene, Vector2 Size) actual = Render(Deep, modern, 300, rankSpacing: 85);
        for (int i = 1; i < actual.Graph.Graph.Items.Length; i++) {
            LayeredGraph.Item previous = actual.Graph.Graph.Items[i - 1];
            LayeredGraph.Item current = actual.Graph.Graph.Items[i];
            float gap = MathF.Abs(current.X - previous.X) - ((previous.Width + current.Width) / 2);
            Assert.InRange(gap, 84.9f, 85.1f);
        }
        Assert.All(actual.Graph.Boxes, box => Assert.Equal(modern ? 14 : 16, box.Text.Font.Size));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredMaximumWidth_RemainsAnUpperBoundAndPartsKeepRawSpans(bool modern) {
        string source = "%%{init:{'mindmap':{'maxNodeWidth':120}}}%%\r\n" + Nested.Replace("\n", "\r\n", StringComparison.Ordinal);
        (PixelGraph Graph, PixelScene Scene, Vector2 Size) actual = Render(source, modern, 300);
        Assert.All(actual.Graph.Boxes, box => {
            // A word wider than the cap is retained, as in ordinary text wrapping.
            Assert.All(box.Text.Lines.ToArray(), line => Assert.True(line.Width <= 120 || !line.Text.Contains(' ', StringComparison.Ordinal)));
            Assert.Contains(box.Id + "[", box.SourceSpan!.Value.Of(source).ToString(), StringComparison.Ordinal);
        });
        AssertNoNodeOverlap(actual.Scene);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostClassesAndIcons_KeepTheirMeasuredTypographyUnderTheHint(bool modern) {
        string source = Nested.Replace("plan[Plan the work with the team]", "plan[Plan the work with the team]\n    :::emphasis\n    ::icon(host logo)", StringComparison.Ordinal);
        var host = new HostAssets();
        (PixelGraph Graph, PixelScene Scene, Vector2 Size) actual = Render(source, modern, 300, assets: host);
        PixelGraph.Box plan = Assert.Single(actual.Graph.Boxes, box => box.Id == "plan");
        Assert.Equal("Plan the work with the team", plan.Label);
        Assert.Equal("+", plan.IconGlyph);
        Assert.Same(host.Face, plan.IconFace);
        Assert.Equal(LabelDecoration.Bold, plan.Style.Decoration);
        Assert.Equal(modern ? 14 : 16, plan.Text.Font.Size);
        Assert.All(plan.Text.Lines.ToArray(), line => Assert.Equal(plan.Text.Font.Measure(line.Text, true), line.Width));
        AssertNoNodeOverlap(actual.Scene);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1f)]
    [InlineData(40f)]
    public void TinyHints_RetainAllNodesAndFiniteGeometry(float width) {
        (PixelGraph Graph, PixelScene Scene, Vector2 Size) actual = Render(Nested, true, width);
        Assert.Equal(7, actual.Graph.Boxes.Count);
        Assert.True(float.IsFinite(actual.Size.X) && actual.Size.X > 0);
        Assert.True(float.IsFinite(actual.Size.Y) && actual.Size.Y > 0);
        Assert.All(actual.Graph.Boxes, box => Assert.Equal(14, box.Text.Font.Size));
        AssertNoNodeOverlap(actual.Scene);
    }

    [Fact]
    public void GenerousHint_DoesNotAddArrangementAllocations() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("mindmap\nroot[Project]\n  a[Plan]\n  b[Ship]");
        var original = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelLayoutOptions hinted = original with { Width = 1200 };
        PixelScene? last = OrNull.Arrange(document, original);
        long baseline = Allocations.Measure(() => last = OrNull.Arrange(document, original));
        long actual = Allocations.Measure(() => last = OrNull.Arrange(document, hinted));
        Assert.Equal(baseline, actual);
        Assert.Equal(5, last!.Parts.Count);
    }

    private static (PixelGraph Graph, PixelScene Scene, Vector2 Size) Render(string source, bool modern, float? width, float rankSpacing = 50, HostAssets? assets = null) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = width,
            RankSpacing = rankSpacing,
            ClassResolver = assets,
            IconResolver = assets,
        });
        string? caption = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(MindmapLayout.Arrange(document, options, ref caption));
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, caption, keep: true);
        PixelScene scene = builder.Build(size.X, size.Y, theme: options.Theme);
        Assert.Empty(document.Diagnostics.ToArray());
        return (graph, scene, size);
    }

    private static void AssertNoNodeOverlap(PixelScene scene) {
        int[] nodes = Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Node).ToArray();
        for (int i = 0; i < nodes.Length; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(nodes[i]);
            Assert.Equal(nodes[i], scene.HitTest((min + max) / 2, 0));
            for (int j = i + 1; j < nodes.Length; j++) {
                (Vector2 otherMin, Vector2 otherMax) = scene.PartBounds(nodes[j]);
                Assert.True(max.X <= otherMin.X || otherMax.X <= min.X || max.Y <= otherMin.Y || otherMax.Y <= min.Y);
            }
        }
    }

    private sealed class HostAssets : IDiagramClassResolver, IDiagramIconResolver {
        internal readonly IconFace Face = new();
        public bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style) {
            style = new() { Decoration = LabelDecoration.Bold };
            return name.SequenceEqual("emphasis");
        }
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            icon = new() { Glyph = "+", Face = Face };
            return reference.SequenceEqual("host logo");
        }
    }

    private sealed class IconFace : ILabelFontFace {
        public string Family => "Narrow test icon";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => size;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) => coverage.Fill(255);
    }
}
