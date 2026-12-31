using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassNarrowLayoutTests {
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    public void SingleClassAndNestedContainers_UseAvailableInnerWidthWithoutShrinkingFonts(bool modern, int depth) {
        string value = new('W', 80);
        string body = "class A[\"" + value + "\"] { +" + value + " }";
        for (int level = 0; level < depth; level++)
            body = "namespace N" + level + " { " + body + " }";
        string source = "classDiagram\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions { Width = 160, WrapWidth = 500, DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.InRange(size.X, 1, 160.1f);
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(value + "\n+" + value, Assert.Single(scene.Parts, part => part.Id == "A").Text);
        Assert.All(builder.Labels, label => {
            Assert.InRange(label.Left, -0.1f, size.X);
            Assert.InRange(label.Left + label.Width, 0, size.X + 0.1f);
            // Mermaid 13.0.0 sets class text and namespace titles in the theme's fontSize: 14 px on its default theme.
            Assert.Equal(modern ? 14f : 16f, label.FontSize);
        });
        Assert.Equal(source, document.SourceText);
        Assert.Equal("A", document.Text(Assert.Single(scene.Parts, part => part.Id == "A").SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("rich")]
    [InlineData("namespace")]
    [InlineData("note")]
    [InlineData("relation")]
    [InlineData("endpoint")]
    public void NarrowLabelRoles_RespectTheInnerBudgetAndRetainSemanticContent(string role) {
        string value = new('W', 80), rich = "<i>" + value + "</i>";
        string body = role switch {
            "rich" => "class A[\"" + rich + "\"]",
            "namespace" => "namespace N[\"" + rich + "\"] { class A }",
            "note" => "class A\nnote \"" + value + "\"",
            "relation" => "A --> B : " + rich,
            _ => "A \"" + rich + "\" --> B",
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + body);
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 160, WrapWidth = 500 }, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value.Contains('W')).ToArray();
        Assert.True(labels.Length > 1);
        Assert.Equal(value, string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => Assert.InRange(label.Width, 0, 144.1f));
        Assert.Equal(body, document.SourceText[13..]);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WrapWidth_DoesNotBreakClassTextAndWideHostsKeepIntrinsicLayout() {
        // Mermaid 13 never wraps class text (diagram-class layout/box.ts `layoutLabel(…, Infinity)`); only the host width does.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A[\"" + new string('W', 60) + "\"]\nclass B {\n  +aVeryLongMethodName(int firstArgument, string secondArgument) List~String~\n}\nnote for B \"a note that is longer than the wrap width of eighty\"");
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, WrapWidth = 80 }, null, out PixelSceneBuilder? unwrapped, out _));
        Assert.Contains(unwrapped.Labels, label => label.Value == new string('W', 60) && label.Width > 80);
        Assert.Contains(unwrapped.Labels, label => label.Value.StartsWith("+aVeryLongMethodName(", StringComparison.Ordinal) && label.Value.EndsWith("List<String>", StringComparison.Ordinal));
        Assert.Contains(unwrapped.Labels, label => label.Value == "a note that is longer than the wrap width of eighty");
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 180 }, null, out PixelSceneBuilder? narrow, out _));
        Assert.All(narrow.Labels, label => Assert.InRange(label.Width, 0, 180.1f));
        PixelGraph unconstrained = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, WrapWidth = 200 })!;
        PixelGraph wide = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 4000, WrapWidth = 200 })!;
        Assert.Equal(unconstrained.Graph.Width, wide.Graph.Width);
        Assert.Equal(unconstrained.Graph.Height, wide.Graph.Height);
    }

    [Fact]
    public void CompoundCaption_MovesToClearHeaderSpaceWithoutChangingSourceMapping() {
        const string source = "classDiagram\ndirection BT\nnamespace N { class A[\"Readable wide class header\"] }\nclass X\nA --> X";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == "N");
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        Assert.True(route.All(point => MathF.Abs(point.X - route[0].X) < 0.01f));
        Assert.True(label.Left + label.Width < route[0].X || label.Left > route[0].X);
        ScenePart group = Assert.Single(builder.Build(size.X, size.Y).Parts, part => part.Kind == ScenePartKind.Group);
        Assert.Equal("namespace N { class A[\"Readable wide class header\"] }", document.Text(group.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void NarrowTwoClassRoutes_StayStraightAfterReflow(string direction) {
        string value = new('W', 60);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\ndirection " + direction + "\nclass A[\"" + value + "\"]\nclass B[\"" + value + "\"]\nA --> B");
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 160, WrapWidth = 500 })!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        Assert.InRange(size.X, 1, 160.1f);
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        Assert.True(route.All(point => MathF.Abs(point.X - route[0].X) < 0.01f) || route.All(point => MathF.Abs(point.Y - route[0].Y) < 0.01f));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WideHostBudget_DoesNotAddAllocationsToUnconstrainedLayout() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A { +field }");
        var baseline = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal };
        PixelLayoutOptions wide = baseline with { Width = 1000 };
        Assert.Equal(Allocations.Measure(() => ClassLayout.Arrange(document, baseline)), Allocations.Measure(() => ClassLayout.Arrange(document, wide)));
    }

    [Fact]
    public void ImpossibleNarrowWidth_KeepsTheWholeGraphemeAndReadableFont() {
        const string value = "👩‍💻";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A[\"" + value + "\"]");
        Assert.True(ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 32, WrapWidth = 500 }, null, out PixelSceneBuilder? builder, out Vector2 size));
        GeometryLabel label = Assert.Single(builder.Labels);
        Assert.Equal(value, label.Value);
        Assert.Equal(16, label.FontSize);
        Assert.True(size.X > 32);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
