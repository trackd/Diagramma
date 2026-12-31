using System.Globalization;
using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassRichWidthTests {
    [Theory]
    [InlineData("header", false)]
    [InlineData("header", true)]
    [InlineData("namespace", false)]
    [InlineData("namespace", true)]
    [InlineData("relation", false)]
    [InlineData("relation", true)]
    [InlineData("endpoint", false)]
    [InlineData("endpoint", true)]
    public void RichLongWords_WrapWithoutLosingStylesSemanticTextOrSourceSpans(string role, bool modern) {
        string first = new('M', 50), last = new('n', 50), text = first + last;
        string label = "<b>" + first + "</b><i>" + last + "</i>";
        string statement = role switch {
            "header" => "class A[\"" + label + "\"]",
            "namespace" => "namespace N[\"" + label + "\"] { class A }",
            "relation" => "A --> B : " + label,
            _ => "A \"" + label + "\" --> B",
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + statement);
        // A namespace title breaks at the host's width only, as Mermaid 13 lays it out on one line.
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 140, Width = role == "namespace" ? 180 : 140, DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value.Length > 0 && label.Value.All(character => character is 'M' or 'n')).ToArray();
        Assert.True(labels.Length > 2);
        Assert.Equal(text, string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => {
            Assert.InRange(label.Width, 0, 140.1f);
            Assert.InRange(label.Left, -0.1f, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X + 0.1f);
            Assert.InRange(label.Y - (label.LineHeight / 2), -0.1f, size.Y);
            Assert.InRange(label.Y + (label.LineHeight / 2), 0, size.Y + 0.1f);
            Assert.True((label.Decoration & (label.Value[0] == 'M' ? LabelDecoration.Bold : LabelDecoration.Italic)) != 0);
        });
        PixelScene scene = builder.Build(size.X, size.Y);
        ScenePart part = Assert.Single(scene.Parts, part => role switch {
            "header" => part.Kind == ScenePartKind.Node,
            "namespace" => part.Kind == ScenePartKind.Group,
            _ => part.Kind == ScenePartKind.Edge,
        });
        if (role == "endpoint") {
            PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 140 })!;
            Assert.Equal(text, Assert.Single(graph.Lines).StartText);
        }
        else {
            Assert.Contains(text, part.Text);
        }

        Assert.NotNull(part.SourceSpan);
        Assert.Contains(role == "header" ? "A" : statement, document.Text(part.SourceSpan.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void StyledWordSplits_KeepCrossRunGraphemesAndMonospaceRunsTogether() {
        string tail = string.Concat(Enumerable.Repeat("a\u0301👩‍💻", 12));
        List<PixelTextLine> runs = [new([new("a", LabelDecoration.Bold), new("\u0301" + tail, LabelDecoration.Italic, true)])];
        string original = "a\u0301" + tail;
        LabelFont font = new PixelLayoutOptions().Font;
        var text = new PixelText(runs, font, 90, false, breakLongWords: true);
        Assert.True(text.Lines.Count > 2);
        Assert.Equal(original, string.Concat(text.Lines.ToArray().Select(line => line.Text)));
        var boundaries = StringInfo.ParseCombiningCharacters(original).Append(original.Length).ToHashSet();
        int offset = 0;
        foreach ((string Text, float Width) line in text.Lines) {
            offset += line.Text.Length;
            Assert.Contains(offset, boundaries);
            Assert.InRange(line.Width, 0, 90.1f);
        }
        var builder = new PixelSceneBuilder();
        text.Draw(builder, text.Size / 2, 0, LabelDecoration.None);
        Assert.Contains(builder.Labels, label => (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(builder.Labels, label => (label.Decoration & LabelDecoration.Italic) != 0 && label.FontFamily.Contains("mono", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void WrappedStyledHeaders_KeepUnobstructedTwoNodeConnectionsStraight(string direction) {
        string label = "<i>" + new string('W', 80) + "</i>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\ndirection " + direction + "\nclass A[\"" + label + "\"]\nclass B[\"" + label + "\"]\nA --> B");
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 140 })!;
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, null, keep: true);
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        Assert.True(route.Length >= 2);
        Assert.All(route, point => Assert.InRange(MathF.Abs(direction is "TB" or "BT" ? point.X - route[0].X : point.Y - route[0].Y), 0, 0.01f));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void FittingRichText_OptInKeepsTheSameOutputAndAllocationCost() {
        List<PixelTextLine> runs = [new([new("Readable", LabelDecoration.Italic), new(" label", LabelDecoration.Bold)])];
        LabelFont font = new PixelLayoutOptions().Font;
        var baseline = new PixelText(runs, font, 300, false);
        var bounded = new PixelText(runs, font, 300, false, breakLongWords: true);
        Assert.Equal(baseline.Lines.ToArray(), bounded.Lines.ToArray());
        Assert.Equal(Allocations.Measure(() => _ = new PixelText(runs, font, 300, false)), Allocations.Measure(() => _ = new PixelText(runs, font, 300, false, breakLongWords: true)));
    }

    [Fact]
    public void FittingSingleRun_ReusesItsExistingTextInsteadOfConcatenating() {
        string value = new('W', 10);
        List<PixelTextLine> runs = [new([new(value, LabelDecoration.Italic)])];
        var text = new PixelText(runs, new PixelLayoutOptions().Font, 300, false, breakLongWords: true);
        Assert.Same(value, Assert.Single(text.Lines.ToArray()).Text);
    }

    [Fact]
    public void DefaultRichTextPolicy_LeavesOversizedWordsWholeForOtherConsumers() {
        string value = new('W', 100);
        List<PixelTextLine> runs = [new([new(value, LabelDecoration.Italic)])];
        var text = new PixelText(runs, new PixelLayoutOptions().Font, 100, false);
        Assert.Equal(value, Assert.Single(text.Lines.ToArray()).Text);
        Assert.True(text.Size.X > 100);
    }

    [Fact]
    public void LongBulletWords_KeepOneMarkerAndHangingContinuationWidth() {
        string value = new('W', 80);
        List<PixelTextLine> runs = [new([new(value, LabelDecoration.Italic)], 0)];
        var text = new PixelText(runs, new PixelLayoutOptions().Font, 100, false, breakLongWords: true);
        Assert.StartsWith("• ", text.Lines[0].Text);
        Assert.Equal(value, string.Concat(text.Lines.ToArray().Select(line => line.Text)).Replace("• ", "", StringComparison.Ordinal));
        Assert.Single(text.Lines.ToArray(), line => line.Text.Contains('•'));
        Assert.InRange(text.Size.X, 0, 100.1f);
    }

    [Theory]
    [InlineData("a\u0301")]
    [InlineData("👩‍💻")]
    public void AClusterWiderThanTheLimit_RemainsWholeAndMakesProgress(string value) {
        List<PixelTextLine> runs = [new([new(value, LabelDecoration.Italic)])];
        var text = new PixelText(runs, new PixelLayoutOptions().Font, 1, false, breakLongWords: true);
        Assert.Equal(value, Assert.Single(text.Lines.ToArray()).Text);
        Assert.True(text.Size.X > 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappedHeaders_KeepAuthoredInkBordersAndInlineStyles(bool modern) {
        string value = new('W', 80);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A[\"<i>" + value + "</i>\"]\nstyle A fill:#fff8df,color:#123456,stroke:#445566,stroke-width:3px");
        var options = new PixelLayoutOptions { Width = 140, DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelGraph graph = ClassLayout.Arrange(document, options)!;
        PixelGraph.Box box = Assert.Single(graph.Boxes);
        Assert.Equal(0x445566, box.Style.Stroke.Rgb);
        Assert.Equal((byte?)3, box.Style.StrokeWidth);
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null);
        Assert.True(builder.Labels.Count > 1);
        Assert.All(builder.Labels, label => {
            Assert.Equal(0x123456, label.Color);
            Assert.True((label.Decoration & LabelDecoration.Italic) != 0);
        });
        string svg = SvgEncoder.EncodeToString(builder.Build(size.X, size.Y), new RasterOptions(), new SvgOptions());
        Assert.Contains("#fff8df", svg);
        Assert.Contains("font-style=\"italic\"", svg);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void WrappedNamespaceRoutes_AvoidUnrelatedClassInteriors(string direction) {
        string label = "<b>" + new string('W', 60) + "</b>";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\ndirection " + direction
            + "\nnamespace Left[\"" + label + "\"] { class A }\nnamespace Right[\"" + label + "\"] { class B }"
            + "\nclass Obstacle\nA --> Obstacle\nObstacle --> B\nA --> B");
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 140 })!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        PixelScene scene = builder.Build(size.X, size.Y);
        int obstacle = scene.Parts.ToList().FindIndex(part => part.Id == "Obstacle");
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(obstacle);
        Vector2[] route = graph.Drawn[2].Route;
        for (int segment = 1; segment < route.Length; segment++) {
            for (int sample = 0; sample <= 100; sample++) {
                var point = Vector2.Lerp(route[segment - 1], route[segment], sample / 100f);
                Assert.False(point.X > bounds.Min.X + 0.1f && point.X < bounds.Max.X - 0.1f && point.Y > bounds.Min.Y + 0.1f && point.Y < bounds.Max.Y - 0.1f);
            }
        }
        Assert.All(builder.Labels, label => {
            Assert.InRange(label.Left, -0.1f, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X + 0.1f);
        });
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
