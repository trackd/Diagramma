using Diagramma.Mermaid;
using Diagramma.Tests.Mermaid.Parsing.Styles;

namespace Diagramma.Tests.Mermaid.Parsing.Tokens;

public sealed class CommonSyntaxTests {
    /// <summary>Mermaid 13 clamps a score to 0..5 and draws ceil(score) marks, or one hollow mark for 0 (diagram-journey ascii.ts).</summary>
    [Theory]
    [InlineData("0", "Task  0  ○  Customer")]
    [InlineData("3.5", "Task  3.5  ●●●●  Customer")]
    [InlineData("7", "Task  5  ●●●●●  Customer")]
    [InlineData("1e+100", "Task  5  ●●●●●  Customer")]
    public void JourneyScores_AreClampedToTheFivePointRange(string value, string expected) {
        TextScene scene = MermaidDiagram.ArrangeText("journey\nTask: " + value + ": Customer")!;
        Assert.NotNull(scene);
        Assert.Equal(expected, scene.ToText());
    }
    [Fact]
    public void ConcurrentStates_KeepIndependentRegionsMarkersAndNestedScope() {
        const string source = "stateDiagram-v2\nstate Active {\n[*] --> Playing\nPlaying --> Paused\n--\n[*] --> Screen\nstate Screen {\n[*] --> Bright\nBright --> Dim\n}\nScreen --> Off\n}\nActive --> [*]";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 160 })!;
        Assert.NotNull(scene);
        Assert.Equal(3, scene.Shapes.ToArray().Count(shape => shape.Kind == ShapeKind.InitialState));
        Assert.Equal(2, scene.Shapes.ToArray().Count(shape => shape.Id.StartsWith("$region", StringComparison.Ordinal)));
        SceneShape[] shapes = scene.Shapes.ToArray();
        SceneShape screen = Assert.Single(shapes, shape => shape.Id == "Screen");
        SceneShape off = Assert.Single(shapes, shape => shape.Id == "Off");
        Assert.False(off.X > screen.X && off.X < screen.X + screen.Width && off.Y > screen.Y && off.Y < screen.Y + screen.Height);
        Assert.Contains(scene.Links.ToArray(), link => shapes[link.From].Id == "Screen" && shapes[link.To].Id == "Off");
    }

    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    public void StateNotes_PreserveBothSidesMultilineTextAndAssociation(string side) {
        TextScene scene = MermaidDiagram.ArrangeText("stateDiagram-v2\nA --> B\nnote " + side + " of A\nFirst line\nSecond line\nend note", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        SceneShape note = Assert.Single(scene.Shapes.ToArray(), shape => shape.Id.StartsWith("$note", StringComparison.Ordinal));
        SceneShape target = Assert.Single(scene.Shapes.ToArray(), shape => shape.Id == "A");
        Assert.Equal(side == "left", note.X < target.X);
        Assert.Contains("First line", scene.ToText());
        Assert.Contains("Second line", scene.ToText());
        Assert.Contains(scene.Links.ToArray(), link => link.Dotted && !link.Directed);
        Assert.Equal(scene.Rasterize(4, 8).Pixels.ToArray(), StyleTests.Decode(scene.Rasterize(4, 8).ToSixel(), scene.Width * 4, scene.Height * 8));
    }

    [Fact]
    public void Classes_RetainGenericsMultiplicitiesAndMultilineNotes() {
        TextScene scene = MermaidDiagram.ArrangeText("classDiagram\nclass Box~T~ {\n+List~T~ values\n}\nBox \"1\" --> \"0..*\" Item: contains\nnote for Box \"Generic container\nwith many items\"", new TextLayoutOptions { Width = 140 })!;
        Assert.NotNull(scene);
        Assert.Contains("Box<T>", scene.ToText());
        Assert.Contains("+List<T> values", scene.ToText());
        Assert.Contains("Generic container", scene.ToText());
        Assert.Contains("with many items", scene.ToText());
        Link relation = Assert.Single(scene.Links.ToArray(), link => link.Directed);
        Assert.Equal("1", relation.FromMultiplicity);
        Assert.Equal("0..*", relation.ToMultiplicity);
        Assert.Contains("contains", relation.Label);
    }

    [Fact]
    public void MindmapAndFlowchartIcons_NeedNoFont() {
        TextScene mindmap = MermaidDiagram.ArrangeText("mindmap\nroot((Trip))\n  Books\n    ::icon(fa fa-book)\n  Budget\n    ::icon(fa fa-wallet)", new TextLayoutOptions { Width = 100 })!;
        TextScene flowchart = MermaidDiagram.ArrangeText("flowchart TD\nA[fa:fa-car Car]", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(mindmap);
        Assert.NotNull(flowchart);
        Assert.Equal(3, mindmap.Shapes.Length);
        Assert.Equal(2, mindmap.Links.Length);
        // Mermaid 13's mindmap outline leaves icons out; a flowchart label shows the reference as written.
        Assert.Equal("Trip\n├── Books\n└── Budget", mindmap.ToText());
        Assert.Contains("fa:fa-car Car", flowchart.ToText());
        Assert.DoesNotContain("::icon", mindmap.ToText());
    }

    [Fact]
    public void FrontMatterTitle_PreservesOriginalSourceMetadataAndSchedule() {
        const string source = "---\ntitle: \"My schedule\"\n---\ngantt\nTask: 2026-11-20, 1d";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        Assert.Equal(source, scene.Source);
        Assert.Equal("My schedule", scene.AccessibleTitle);
        Assert.Contains("My schedule", scene.ToText());
        Assert.Single(scene.Schedule.ToArray());
        Assert.Equal(new DateTime(2026, 11, 21), scene.Schedule.Span[0].End);
        Assert.NotNull(MermaidDiagram.ArrangeText("---\nconfig:\n  unimplemented: true\n---\nflowchart TD\nA --> B"));
    }
}
