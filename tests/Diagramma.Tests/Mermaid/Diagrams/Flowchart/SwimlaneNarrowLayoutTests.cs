using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

[Collection(SerialAllocations.Name)]
public sealed class SwimlaneNarrowLayoutTests {
    private const string Body = "\nsubgraph Customer\na[Choose the products for the order] --> b[Confirm the delivery address]\nend\nsubgraph Store\nc[Review the submitted order] --> d[Reserve the available stock]\nend\nsubgraph Delivery\ne[Prepare the parcel for delivery] --> f[Send the tracking information]\nend\nb --> c\nd --> e";

    /// <summary>Lanes close up as far as the width asks for and no further: a little less width gives a little closer lanes.</summary>
    [Fact]
    public void NarrowHints_CloseLanesUpNoFurtherThanTheWidthNeeds() {
        const string Source = "swimlane-beta TB\nsubgraph One\nA --> B\nend\nsubgraph Two\nC --> D\nend\nsubgraph Three\nE --> F\nend\nsubgraph Four\nG --> H\nend\nB --> C\nD --> E\nF --> G";
        float natural = Render(Source, true, null).Size.X, last = natural;
        for (float share = 0.95f; share > 0.6f; share -= 0.1f) {
            float width = natural * share, drawn = Render(Source, true, width).Size.X;
            Assert.InRange(drawn, width * 0.85f, width);
            Assert.True(drawn < last);
            last = drawn;
        }
    }

    [Theory]
    [InlineData(false, "LR", "\n")]
    [InlineData(true, "LR", "\n")]
    [InlineData(false, "RL", "\n")]
    [InlineData(true, "RL", "\n")]
    [InlineData(false, "LR", "\r\n")]
    [InlineData(true, "LR", "\r\n")]
    [InlineData(false, "RL", "\r\n")]
    [InlineData(true, "RL", "\r\n")]
    public void NarrowHints_WrapPlainLabelsWithoutChangingDirectionMeaningOrFonts(bool modern, string direction, string newline) {
        string source = ("%% 😀\nswimlane-beta " + direction + Body).Replace("\n", newline, StringComparison.Ordinal);
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 600);
        Assert.True(actual.Size.X < baseline.Size.X * 0.9f);
        Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
        Assert.Equal(baseline.Builder.Labels.Select(label => label.FontSize).Distinct(), actual.Builder.Labels.Select(label => label.FontSize).Distinct());
        for (int i = 0; i < actual.Graph.Boxes.Count; i++) {
            Assert.Equal(baseline.Graph.Boxes[i].Label, actual.Graph.Boxes[i].Label);
            Assert.Equal(baseline.Graph.Boxes[i].Style, actual.Graph.Boxes[i].Style);
        }
        foreach ((string? first, string? last) in new[] { ("a", "b"), ("c", "d"), ("e", "f") }) {
            float delta = Center(actual.Scene, last).X - Center(actual.Scene, first).X;
            Assert.True(direction == "LR" ? delta > 0 : delta < 0);
        }
        foreach ((string? first, string? last) in new[] { ("b", "c"), ("d", "e") }) {
            float before = Center(baseline.Scene, last).X - Center(baseline.Scene, first).X;
            float after = Center(actual.Scene, last).X - Center(actual.Scene, first).X;
            if (MathF.Abs(before) < 0.1f)
                Assert.InRange(after, -0.1f, 0.1f);
            else
                Assert.Equal(MathF.Sign(before), MathF.Sign(after));
        }
        AssertContained(actual.Scene, "Customer", "a", "b");
        AssertContained(actual.Scene, "Store", "c", "d");
        AssertContained(actual.Scene, "Delivery", "e", "f");
        AssertNoNodeOverlap(actual.Scene);
        Assert.True(actual.Builder.Labels.Min(label => label.FontSize) * MathF.Min(1, 600 / actual.Size.X) >= 8);
    }

    [Theory]
    [InlineData(false, "LR")]
    [InlineData(true, "LR")]
    [InlineData(false, "RL")]
    [InlineData(true, "RL")]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void NestedLanes_KeepTheirChildrenContainedAfterWrapping(bool modern, string direction) {
        string source = "swimlane-beta " + direction + "\nsubgraph Client\nsubgraph Browser\na[Choose the products for the order] --> b[Confirm the delivery address]\nend\nc[Review the submitted order]\nend\nsubgraph Delivery\nd[Send the tracking information]\nend\nb --> c --> d";
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 300);
        Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
        AssertContained(actual.Scene, "Browser", "a", "b");
        AssertContained(actual.Scene, "Client", "Browser", "c");
        AssertContained(actual.Scene, "Delivery", "d");
        AssertNoNodeOverlap(actual.Scene);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ParallelNodes_KeepSeparateShapesAfterWrapping(bool modern) {
        string source = "swimlane-beta LR\nsubgraph Team\na[one two three four five six seven eight] --> c[Complete]\nb[one two three four five six seven eight] --> c\nend\nsubgraph Delivery\nd[Send the final tracking information]\nend\nc --> d";
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 300);
        AssertNoNodeOverlap(actual.Scene);
        AssertContained(actual.Scene, "Team", "a", "b", "c");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TallAuthoredParallelNodes_AlsoRemainSeparateWithoutAHint(bool modern) {
        string source = "swimlane-beta LR\nsubgraph Team\na[\"one<br/>two<br/>three<br/>four<br/>five\"] --> c[Complete]\nb[\"one<br/>two<br/>three<br/>four<br/>five\"] --> c\nend\nsubgraph Delivery\nd[Send]\nend\nc --> d";
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, null);
        AssertNoNodeOverlap(actual.Scene);
        AssertContained(actual.Scene, "Team", "a", "b", "c");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredMinimumWidths_RemainAuthoritative(bool modern) {
        string source = "%%{init:{'flowchart':{'minNodeWidth':240}}}%%\nswimlane-beta LR" + Body;
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 100);
        // The boxes stand closer, and stay as wide.
        Assert.True(actual.Size.X < baseline.Size.X);
        Assert.All(actual.Graph.Graph.Items.ToArray().Where(item => item.Kind == LayeredGraph.ItemKind.Node), node => Assert.True(node.Width >= 240));
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void VerticalAuthoredConstraints_RemainAuthoritative(bool modern, string direction) {
        string source = "%%{init:{'flowchart':{'minNodeWidth':240,'rankSpacing':108,'nodeSpacing':70}}}%%\nswimlane-beta " + direction + Body;
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 300);
        Assert.Equal(Svg(baseline.Scene), Svg(actual.Scene));
        Assert.All(actual.Graph.Graph.Items.ToArray().Where(item => item.Kind == LayeredGraph.ItemKind.Node), node => Assert.True(node.Width >= 240));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredWrappingAndRankSpacing_RemainUpperAndLowerBounds(bool modern) {
        string source = "%%{init:{'flowchart':{'wrappingWidth':40,'rankSpacing':108}}}%%\nswimlane-beta LR\nsubgraph Team\na[one two three four five] --> b[one two three four five]\nend";
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 300);
        foreach (FlowchartPixelLayout.Box box in actual.Graph.Boxes) {
            if (!box.IsCluster)
                Assert.True(box.Text.Size.X <= 40.01f);
        }

        (Vector2 Min, Vector2 Max) a = Bounds(actual.Scene, "a");
        (Vector2 Min, Vector2 Max) b = Bounds(actual.Scene, "b");
        Assert.True(b.Min.X - a.Max.X >= 107.99f);
        AssertNoNodeOverlap(actual.Scene);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RichLabels_RetainTheirOriginalMeasurementAndDecoration(bool modern) {
        string source = "swimlane-beta LR\nsubgraph Team\na[Choose the products for the order] --> b[\"`A **strong** final review`\"] --> c[Send the tracking information]\nend";
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 300);
        int node = Enumerable.Range(0, actual.Graph.Boxes.Count).Single(i => actual.Graph.Boxes[i].Label.Contains("strong", StringComparison.Ordinal));
        Assert.True(actual.Graph.Boxes[node].Text.IsStyled);
        Assert.Equal(baseline.Graph.Graph.Items[node].Width, actual.Graph.Graph.Items[node].Width);
        Assert.Equal(baseline.Graph.Graph.Items[node].Height, actual.Graph.Graph.Items[node].Height);
        Assert.Equal(baseline.Builder.Labels.Where(label => label.Value.Contains("strong", StringComparison.Ordinal)).Select(label => (label.Value, label.FontSize, label.Decoration)),
            actual.Builder.Labels.Where(label => label.Value.Contains("strong", StringComparison.Ordinal)).Select(label => (label.Value, label.FontSize, label.Decoration)));
        Assert.Contains(actual.Builder.Labels, label => label.Value.Contains("strong", StringComparison.Ordinal) && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void VerticalDirections_WrapWithinLanesWithoutChangingOrderOrMeaning(bool modern, string direction) {
        string source = "swimlane-beta " + direction + Body;
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        foreach (float width in new[] { 300f, 600f }) {
            (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, width);
            // The classic family's 16 px labels wrap to wider lines than the redux family's 14 px.
            Assert.True(actual.Size.X <= (baseline.Size.X * (modern ? 0.9f : 0.92f)) + 0.01f, $"{direction}, modern={modern}, hint={width}: {actual.Size.X} versus {baseline.Size.X}");
            Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
            Assert.Equal(baseline.Builder.Labels.Select(label => label.FontSize).Distinct(), actual.Builder.Labels.Select(label => label.FontSize).Distinct());
            foreach ((string? first, string? last) in new[] { ("a", "b"), ("c", "d"), ("e", "f") }) {
                float delta = Center(actual.Scene, last).Y - Center(actual.Scene, first).Y;
                Assert.True(direction == "TB" ? delta > 0 : delta < 0);
            }
            foreach ((string? first, string? last) in new[] { ("b", "c"), ("d", "e") }) {
                float before = Center(baseline.Scene, last).Y - Center(baseline.Scene, first).Y;
                float after = Center(actual.Scene, last).Y - Center(actual.Scene, first).Y;
                if (MathF.Abs(before) < 0.1f)
                    Assert.InRange(after, -0.1f, 0.1f);
                else
                    Assert.Equal(MathF.Sign(before), MathF.Sign(after));
            }
            AssertContained(actual.Scene, "Customer", "a", "b");
            AssertContained(actual.Scene, "Store", "c", "d");
            AssertContained(actual.Scene, "Delivery", "e", "f");
            AssertNoNodeOverlap(actual.Scene);
            Assert.True(actual.Builder.Labels.Min(label => label.FontSize) * MathF.Min(1, 600 / actual.Size.X) >= 8);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GenerousHint_KeepsTheOriginalDrawing(bool modern) {
        string source = "swimlane-beta LR" + Body;
        Assert.Equal(Svg(Render(source, modern, null).Scene), Svg(Render(source, modern, 10000).Scene));
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void VerticalGenerousHint_KeepsTheOriginalDrawing(bool modern, string direction) {
        string source = "swimlane-beta " + direction + Body;
        Assert.Equal(Svg(Render(source, modern, null).Scene), Svg(Render(source, modern, 10000).Scene));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TinyHintsAndUnbreakableWords_KeepAllDataAndAllowOverflow(bool modern) {
        string source = "swimlane-beta LR\nsubgraph Team\na[https://example.test/aVeryLongUnbreakableReference] --> b[Finish]\nend";
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) baseline = Render(source, modern, null);
        (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) actual = Render(source, modern, 0.5f);
        Assert.True(actual.Size.X > 0.5f);
        Assert.Equal(baseline.Scene.Parts, actual.Scene.Parts);
        Assert.Contains(actual.Builder.Labels, label => label.Value == "https://example.test/aVeryLongUnbreakableReference");
        AssertNoNodeOverlap(actual.Scene);
    }

    [Fact]
    public void GenerousHint_DoesNotAddArrangementAllocations() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("swimlane-beta LR" + Body);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelLayoutOptions hinted = options with { Width = 10000 };
        PixelScene? last = null;
        long baseline = Allocations.Measure(() => last = OrNull.Arrange(document, options));
        long actual = Allocations.Measure(() => last = OrNull.Arrange(document, hinted));
        Assert.Equal(baseline, actual);
        Assert.Equal(14, last!.Parts.Count);
    }

    /// <summary>
    /// What Arrange allocates stays the same while the JIT tiers its methods up. LINQ over a list (Enumerable.Sum of the lanes'
    /// breadths) boxed the list's enumerator, which tier-1 code with dynamic PGO keeps off the heap at some times and not at others:
    /// two measurements a moment apart differed by 120 bytes a call, alone as in a full run. Run alone, this fails within its rounds.
    /// </summary>
    [Fact]
    public void Arrangement_AllocatesTheSameWhileTheJitTiersUp() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("swimlane-beta LR" + Body);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelLayoutOptions hinted = options with { Width = 10000 };
        long first = Allocations.Measure(() => OrNull.Arrange(document, options));
        for (int round = 0; round < 96; round++) {
            Assert.Equal(first, Allocations.Measure(() => OrNull.Arrange(document, options)));
            Assert.Equal(first, Allocations.Measure(() => OrNull.Arrange(document, hinted)));
        }
    }

    [Fact]
    public void AuthoredMinimum_DoesNotAllocateSpeculativeWrappedLabels() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{'flowchart':{'minNodeWidth':240}}}%%\nswimlane-beta LR" + Body);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelLayoutOptions hinted = options with { Width = 100 };
        PixelScene? last = null;
        long baseline = Allocations.Measure(() => last = OrNull.Arrange(document, options));
        long actual = Allocations.Measure(() => last = OrNull.Arrange(document, hinted));
        // One more layout, with the boxes closer, and no text wrapped again.
        Assert.InRange(actual, baseline, baseline * 13 / 10);
        Assert.Equal(14, last!.Parts.Count);
    }

    private static (FlowchartPixelLayout Graph, PixelScene Scene, PixelSceneBuilder Builder, Vector2 Size) Render(string source, bool modern, float? width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, true, out PixelSceneBuilder? builder, out Vector2 size, out FlowchartPixelLayout? graph));
        PixelScene scene = builder.Build(size.X, size.Y, theme: options.Theme);
        Assert.Empty(document.Diagnostics.ToArray());
        return (graph, scene, builder, size);
    }
    private static string Svg(PixelScene scene) => SvgEncoder.EncodeToString(scene, new RasterOptions());
    private static int Index(PixelScene scene, string id) => Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Id == id);
    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string id) => scene.PartBounds(Index(scene, id));
    private static Vector2 Center(PixelScene scene, string id) {
        (Vector2 min, Vector2 max) = Bounds(scene, id);
        return (min + max) / 2;
    }
    private static void AssertContained(PixelScene scene, string group, params string[] children) {
        (Vector2 min, Vector2 max) = Bounds(scene, group);
        foreach (string child in children) {
            (Vector2 a, Vector2 b) = Bounds(scene, child);
            Assert.True(a.X >= min.X - 0.01f && a.Y >= min.Y - 0.01f && b.X <= max.X + 0.01f && b.Y <= max.Y + 0.01f, child + " protrudes from " + group);
        }
    }
    private static void AssertNoNodeOverlap(PixelScene scene) {
        int[] nodes = Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Node).ToArray();
        for (int i = 0; i < nodes.Length; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(nodes[i]);
            Assert.Equal(nodes[i], scene.HitTest((min + max) / 2, 0));
            for (int j = i + 1; j < nodes.Length; j++) {
                (Vector2 a, Vector2 b) = scene.PartBounds(nodes[j]);
                Assert.True(max.X <= a.X || b.X <= min.X || max.Y <= a.Y || b.Y <= min.Y);
            }
        }
    }
}
