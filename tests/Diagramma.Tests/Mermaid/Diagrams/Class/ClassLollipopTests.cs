using Diagramma.Mermaid;
using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

/// <summary>The interface at the end of a lollipop belongs to its relation, as Mermaid 13's parse model has it: no class and no other lollipop shares it.</summary>
public sealed class ClassLollipopTests {
    private static PixelGraph Arrange(string body, DiagramTheme? theme = null, params DiagnosticCode[] warnings) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\n" + body);
        Assert.False(document.HasErrors);
        PixelGraph? graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme ?? DiagramTheme.Terminal });
        Assert.NotNull(graph);
        Assert.Equal(warnings, document.Diagnostics.ToArray().Select(static item => item.Code));
        return graph;
    }

    private static string Names(PixelGraph graph, ShapeKind shape) =>
        string.Join(',', graph.Boxes.Where(box => box.Shape == shape && !box.IsNote).Select(static box => box.Label).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("Class01 --() bar\nClass02 --() bar", "Class01,Class02", "bar,bar")]
    [InlineData("bar ()-- Class01", "Class01", "bar")]
    [InlineData("A ..() bar", "A", "bar")]
    // A class of the same name is another node, whether it is declared before or after.
    [InlineData("class bar\nA --() bar", "A,bar", "bar")]
    [InlineData("A --() bar\nclass bar", "A,bar", "bar")]
    [InlineData("A --() bar\nbar --> C", "A,C,bar", "bar")]
    [InlineData("A --() A", "A", "A")]
    // A marker at the other end, another lollipop too, leaves both ends classes.
    [InlineData("A ()--() B", "A,B", "")]
    [InlineData("A ()--> B", "A,B", "")]
    [InlineData("A <--() B", "A,B", "")]
    // The name is drawn as written: a generic type keeps its tildes, words without backticks join.
    [InlineData("A --() bar~T~", "A", "bar~T~")]
    [InlineData("A --() `my bar`~T~", "A", "my bar~T~")]
    [InlineData("A --() `my bar`", "A", "my bar")]
    [InlineData("A --() my bar", "A", "mybar")]
    public void EachLollipop_HasItsOwnInterface(string body, string classes, string interfaces) {
        PixelGraph graph = Arrange(body);
        Assert.Equal(classes, Names(graph, ShapeKind.Class));
        Assert.Equal(interfaces, Names(graph, ShapeKind.Text));
    }

    [Theory]
    [InlineData("A \"1\" --() \"0..*\" bar : uses", "1", "0..*", (int)EdgeMarker.None, (int)EdgeMarker.Circle)]
    [InlineData("bar \"1\" ()-- \"0..*\" A : uses", "1", "0..*", (int)EdgeMarker.Circle, (int)EdgeMarker.None)]
    public void LabelsAndCardinalities_StayAtTheirEnds(string body, string from, string to, int start, int end) {
        PixelGraph.Line line = Assert.Single(Arrange(body).Lines);
        Assert.Equal((from, to, "uses", start, end), (line.StartText, line.EndText, line.Label, (int)line.Start, (int)line.End));
    }

    [Fact]
    public void Interface_IsInTheNamespaceOfItsClass() {
        PixelGraph graph = Arrange("namespace N {\nclass A\nclass bar\n}\nA --() bar\nB --() bar");
        PixelGraph.Box[] interfaces = [.. graph.Boxes.Where(static box => box.Shape == ShapeKind.Text)];
        Assert.Equal(2, interfaces.Length);
        Assert.True(graph.Boxes[interfaces[0].Parent].IsCluster);
        Assert.Equal(-1, interfaces[1].Parent);
    }

    [Fact]
    public void StylesNotesAndLinks_AreForTheClassOfThatNameOnly() {
        const string body = "A --() bar\nclassDef default fill:#102030\nstyle bar stroke:#405060\nnote for bar \"hi\"";
        PixelGraph alone = Arrange(body, warnings: DiagnosticCode.InvalidNote);
        PixelGraph.Box name = Assert.Single(alone.Boxes, static box => box.Shape == ShapeKind.Text);
        Assert.True(name.Style.Fill.IsDefault);
        Assert.True(name.Style.Stroke.IsDefault);
        // Without such a class the note floats.
        Assert.DoesNotContain(alone.Lines, static line => line.OfNote);
        PixelGraph both = Arrange(body + "\nclass bar");
        Assert.Equal(0x405060, Assert.Single(both.Boxes, static box => box.Id == "bar").Style.Stroke.Rgb);
        Assert.True(Assert.Single(both.Boxes, static box => box.Shape == ShapeKind.Text).Style.Stroke.IsDefault);

        using var context = new MermaidParserContext();
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused("classDiagram\nA --() bar\nclass bar\nclick bar href \"https://example.com\"")));
        Assert.Equal("bar", Assert.Single(scene.Parts, static part => part.Link is not null).Id);
    }

    [Fact]
    public void LinkOnAnInterface_IsForNothing() {
        using var context = new MermaidParserContext();
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused("classDiagram\nA --() bar\nclick bar href \"https://example.com\"")));
        Assert.DoesNotContain(scene.Parts, static part => part.Link is not null);
    }

    [Theory]
    [InlineData("A --() bar\n<<interface>> bar", true)]
    [InlineData("A --() bar\nclass bar\n<<interface>> bar", false)]
    public void Annotation_NeedsAClass(string body, bool error) {
        using var context = new MermaidParserContext();
        Assert.Equal(error, context.ParseReused("classDiagram\n" + body).HasErrors);
    }

    [Fact]
    public void GenericType_ComesFromTheFirstMentionOfTheClass() =>
        Assert.Contains("bar<U>", Names(Arrange("A --() bar~T~\nclass bar~U~"), ShapeKind.Class));

    [Theory]
    [InlineData("TB")]
    [InlineData("LR")]
    public void ManyLollipops_DoNotOverlap(string direction) {
        string body = $"direction {direction}\n" + string.Join('\n', Enumerable.Range(0, 8).Select(static i => $"C{i % 3} --() service"));
        PixelGraph graph = Arrange(body, DiagramTheme.Default);
        Assert.Equal(11, graph.Boxes.Count);
        for (int i = 0; i < graph.Boxes.Count; i++) {
            for (int j = 0; j < i; j++) {
                Vector2 apart = Vector2.Abs(graph.Graph.Items[i].Center - graph.Graph.Items[j].Center), room = (graph.Boxes[i].Size + graph.Boxes[j].Size) / 2;
                Assert.True(apart.X >= room.X || apart.Y >= room.Y, $"{i} and {j}");
            }
        }
    }

    /// <summary>13.0.0 draws this with <c>limits.maxNodes</c> 1, and refuses it with <c>limits.maxEdges</c> 2.</summary>
    [Fact]
    public void InterfacesCountAsRelationsOnly() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nA --() x\nA --() x\nA --() x");
        Assert.NotNull(ClassLayout.Arrange(document, new PixelLayoutOptions { MaxNodes = 1 }));
        Assert.Null(ClassLayout.Arrange(document, new PixelLayoutOptions { MaxEdges = 2 }));
        Assert.Equal(DiagnosticCode.TooManyEdges, Assert.Single(document.Diagnostics.ToArray()).Code);
    }
}
