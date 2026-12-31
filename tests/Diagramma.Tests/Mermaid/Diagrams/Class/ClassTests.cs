using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassTests {
    [Theory]
    [InlineData("<|--", RelationKind.Inheritance, true, false, true)]
    [InlineData("--|>", RelationKind.Inheritance, true, false, false)]
    [InlineData("<|..", RelationKind.Realization, true, true, true)]
    [InlineData("..|>", RelationKind.Realization, true, true, false)]
    [InlineData("*--", RelationKind.Composition, false, false, false)]
    [InlineData("--*", RelationKind.Composition, false, false, true)]
    [InlineData("o--", RelationKind.Aggregation, false, false, false)]
    [InlineData("--o", RelationKind.Aggregation, false, false, true)]
    [InlineData("-->", RelationKind.Association, true, false, false)]
    [InlineData("<--", RelationKind.Association, true, false, true)]
    [InlineData("..>", RelationKind.Dependency, true, true, false)]
    [InlineData("<..", RelationKind.Dependency, true, true, true)]
    [InlineData("--", RelationKind.Association, false, false, false)]
    [InlineData("..", RelationKind.Association, false, true, false)]
    public void ClassRelations_PreserveKindsDirectionsAndNativeMarkers(string operation, object kindCase, bool directed, bool dotted, bool reverse) {
        var kind = (RelationKind)kindCase;
        TextScene scene = MermaidDiagram.ArrangeText("classDiagram\nA " + operation + " B: relation")!;
        Assert.NotNull(scene);
        Link link = Assert.Single(scene.Links.ToArray());
        Assert.Equal(kind, link.Relation);
        Assert.Equal(directed, link.Directed);
        Assert.Equal(dotted, link.Dotted);
        // As Mermaid 13 draws it (diagram-class's ascii/edges.ts): A over B, each end's marker at its own box, pointing into it.
        Assert.Equal("A", scene.Shapes.Span[link.From].Id);
        Assert.Equal("B", scene.Shapes.Span[link.To].Id);
        Assert.Equal(directed && reverse, link.FromArrow);
        string mark = kind switch {
            RelationKind.Inheritance or RelationKind.Realization => reverse ? "△" : "▽",
            RelationKind.Composition => "◆",
            RelationKind.Aggregation => "◇",
            _ when directed => reverse ? "▲" : "▼",
            _ => "",
        };
        Assert.Contains(mark, scene.ToText());
    }

    [Fact]
    public void ClassMembers_AliasesAnnotationsAndDividerRemainInTheScene() {
        const string source = "classDiagram\nclass Animal[\"Creature\"] {\n<<interface>>\n+int age\n+Speak() string\n}\nAnimal : +bool alive";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 60 })!;
        Assert.NotNull(scene);
        SceneShape shape = Assert.Single(scene.Shapes.ToArray());
        Assert.Equal(ShapeKind.Class, shape.Kind);
        Assert.Equal("Animal", shape.Id);
        Assert.True(shape.HeaderRows > 0);
        Assert.Matches("«interface» *│\n *│ *Creature ", scene.ToText());
        Assert.Contains("+int age", scene.ToText());
        Assert.Contains("+Speak() : string", scene.ToText());
        Assert.Contains("+bool alive", scene.ToText());
        Assert.Contains('├', scene.ToText());
        Raster raster = scene.Rasterize(4, 8);
        int y = ((shape.Y + shape.HeaderRows + 1) * 8) + 4;
        Assert.Equal(1, raster.Pixels.Span[(y * raster.Width) + ((shape.X + 1) * 4) + 2]);
    }

    [Fact]
    public void ClassMethods_RenderReturnTypeSeparatelyFromSignature() {
        const string source = "classDiagram\nclass A {\n+make() List~T~\n+reset()\n}\nA : +ready() bool";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.Contains("+make() : List<T>", scene.ToText());
        Assert.Contains("+reset()", scene.ToText());
        Assert.Contains("+ready() : bool", scene.ToText());
        string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source), new RasterOptions());
        Assert.Contains("+make() : List&lt;T&gt;", svg);
        Assert.Contains("+ready() : bool", svg);
    }

    [Theory]
    [InlineData("class A {\n+field")]
    public void UnsupportedClassConstructs_RetainSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("classDiagram\n" + body, out _));
}
