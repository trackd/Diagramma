using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Families;

public sealed class TreeTests {
    [Fact]
    public void Mindmap_PreservesIndentationHierarchyLabelsAndShapes() {
        const string source = "mindmap\n  root((Root))\n    a[First]\n      b{{Child}}\n    Second branch";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        Assert.Equal(source, scene.Source);
        Assert.Equal(4, scene.Shapes.Length);
        Assert.Equal(3, scene.Links.Length);
        SceneShape[] shapes = scene.Shapes.ToArray();
        // Mermaid 13 draws a mindmap as an outline of labels (diagram-mindmap ascii.ts): no shape has a border.
        Assert.All(shapes, shape => Assert.Equal(ShapeKind.Text, shape.Kind));
        Assert.Equal("Root\n├── First\n│   └── Child\n└── Second branch", scene.ToText());
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "root" && shapes[link.To].Id == "a");
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "a" && shapes[link.To].Id == "b");
        Assert.All(scene.Links.ToArray(), link => Assert.False(link.Directed));
        Assert.Contains("Second branch", scene.ToText());
    }

    [Theory]
    [InlineData("mindmap\n A\n B")]
    [InlineData("mindmap\n A\n  &#27;[2J")]
    public void InvalidOrUnsupportedMindmapConstructs_RetainSourceFallback(string source) => Assert.False(MermaidDiagram.TryArrangeText(source, out _));

    [Fact]
    public void Timeline_PreservesSectionsTitlePeriodsEventsAndContinuation() {
        const string source = "timeline\ntitle History\nsection First\n2000 : One : Two\n : Three\nsection Second\n2010 : Four";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        Assert.Equal(source, scene.Source);
        // Mermaid 13's timeline text (diagram-timeline ascii.ts): sections over their periods, events hung from them.
        Assert.Equal("History\n\nFirst\n2000\n├─ One\n├─ Two\n└─ Three\n\nSecond\n2010\n└─ Four", scene.ToText());
        Assert.Equal(2, scene.Shapes.ToArray().Count(shape => shape.Id.StartsWith("$section", StringComparison.Ordinal)));
        Assert.Single(scene.Links.ToArray());
        SceneShape[] shapes = scene.Shapes.ToArray();
        Link edge = scene.Links.Span[0];
        Assert.StartsWith("$time", shapes[edge.From].Id);
        Assert.StartsWith("$time", shapes[edge.To].Id);
    }

    [Theory]
    [InlineData("timeline\n: no period")]
    [InlineData("timeline\n2000:")]
    [InlineData("timeline\n2000: first:")]
    public void InvalidTimelineConstructs_RetainSourceFallback(string source) => Assert.False(MermaidDiagram.TryArrangeText(source, out _));

    [Fact]
    public void TimelineContinuation_AfterSectionRemainsWithItsPeriod() {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText("timeline\n2000: first\nsection New\n: continued"));
        Assert.Contains("first", scene.ToText());
        Assert.Contains("continued", scene.ToText());
    }
}
