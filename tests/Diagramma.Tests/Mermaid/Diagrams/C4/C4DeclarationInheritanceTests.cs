using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4DeclarationInheritanceTests {
    [Theory]
    [InlineData("Container(a,\"Second\",,,)", "a", "Second", "")]
    [InlineData("Container(a,\"Second\",,,,)", "a", "Second", "", "")]
    [InlineData("Container(a,\"Second\",,,,\"New\")", "a", "Second", "", "", "New")]
    public void EmptyArgumentTokens_ConsumeCommaPairs(string call, params string[] expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Container\n" + call);
        var values = new List<string>();
        foreach (C4Argument argument in document.Descendants<C4Argument>())
            values.Add(argument.Value.ToString());
        Assert.Equal(expected, values);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("UpdateElementStyle(a)")]
    public void NoopStyleCalls_DoNotRequireFictitiousEmptyArguments(string call) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem(a, \"A\")\n" + call);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("A\n[Software System]", Assert.Single(scene.Parts).Text);
        Assert.False(document.HasErrors);
    }

    [Theory]
    [InlineData("Rel(a,b,)")]
    [InlineData("Rel(a,b)")]
    [InlineData("RelIndex(1,a,b)")]
    public void RelationshipsWithoutALabel_AreDroppedAsInMermaid(string call) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\n" + call);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(["A\n[Software System]", "B\n[Software System]"], scene.Parts.Select(static part => part.Text));
        Diagnostic dropped = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.NotRendered, call), (dropped.Code, document.Text(dropped.Span).ToString()));
    }

    [Fact]
    public void CallsWithoutArguments_AreRejected() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem(a, \"A\")\nUpdateLayoutConfig()");
        Assert.Equal(DiagnosticCode.InvalidArguments, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedDeclarations_KeepFirstDeclarationOrderAndLatestMembership(bool nested) {
        string source = "C4Context\nSystem(a, \"First\")\nSystem(b, \"B\")\n"
            + (nested ? "System_Boundary(group, \"Later boundary\") {\nSystem(a, \"Second\")\n}\n" : "System(a, \"Second\")\n")
            + "Rel(a, b, \"Calls\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(new[] { "a", "b" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id));
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("a", scene.Parts[edge.From].Id);
        Assert.Equal("b", scene.Parts[edge.To].Id);
        Assert.Contains("Second", scene.Parts[edge.From].Text, StringComparison.Ordinal);
        if (nested) {
            int parent = scene.Parts.ToList().FindIndex(part => part.Id == "group");
            (Vector2 Min, Vector2 Max) group = scene.PartBounds(parent);
            (Vector2 Min, Vector2 Max) node = scene.PartBounds(edge.From);
            Assert.Equal(node.Min, Vector2.Clamp(node.Min, group.Min, group.Max));
            Assert.Equal(node.Max, Vector2.Clamp(node.Max, group.Min, group.Max));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void LongDeclarationChains_KeepOriginalValueSpansAndOneEffectiveNode() {
        string source = "C4Container\nContainer(a, \"First\", \"T\", \"D\")\n"
            + string.Join('\n', Enumerable.Range(0, 1000).Select(index => $"Container(a, \"Name {index}\")"));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        C4Element last = default;
        foreach (C4Element element in document.Descendants<C4Element>())
            last = element;
        Span<SourceSpan> fields = stackalloc SourceSpan[(int)C4Arguments.Role.Count];
        Assert.True(C4Arguments.Read(document, last.Node.Index, fields, out bool extra, out _));
        Assert.False(extra);
        Assert.Equal("\"T\"", document.Text(fields[(int)C4Arguments.Role.Technology]).ToString());
        Assert.Equal(source.IndexOf("\"T\"", StringComparison.Ordinal), fields[(int)C4Arguments.Role.Technology].Start);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxNodes = 1 }));
        Assert.Equal("Name 999\n[Container: T]\nD", Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
        MermaidDocument next = context.ParseReused("C4Container\nContainer(a, \"Fresh\")");
        PixelScene fresh = Assert.IsType<PixelScene>(OrNull.Arrange(next));
        Assert.Equal("Fresh\n[Container]", Assert.Single(fresh.Parts).Text);
        Assert.Equal("Name 999\n[Container: T]\nD", Assert.Single(scene.Parts).Text);
    }

    [Theory]
    [InlineData("Container(a, \"First\", \"T\", \"D\")\nContainer(a, \"Second\")", "Second\n[Container: T]\nD", "box")]
    [InlineData("Container(a, \"First\", \"T\", \"D\")\nContainer(a, \"Second\", \"\", \"\")", "Second\n[Container]", "box")]
    [InlineData("Container(a, \"First\", \"T\", \"D\")\nContainer(a, \"Second\", $descr=\"New description\")", "Second\n[Container: T]\nNew description", "box")]
    [InlineData("Person(a, \"First\", \"D\", \"queue\")\nPerson(a, \"Second\")", "Second\n[Person]\nD", "queue")]
    [InlineData("Person(a, \"First\", \"D\", \"queue\")\nPerson(a, \"Second\", \"\", \"\")", "Second\n[Person]", "person")]
    [InlineData("Container(a, \"First\", \"T\", \"D\")\nContainer(a, \"Second\",,)", "Second\n[Container]\nD", "box")]
    [InlineData("Container(a, \"First\", \"T\", \"D\")\nContainer(a, \"Second\",,\"New\")", "Second\n[Container]\nNew", "box")]
    [InlineData("Container(a, \"First\", \"T\", \"D\")\nContainer(a, \"Second\",\"\",)", "Second\n[Container]\nD", "box")]
    [InlineData("Person(a, \"First\", \"D\", \"queue\")\nPerson(a, \"Second\",,)", "Second\n[Person]", "queue")]
    [InlineData("Person(a, \"First\", \"D\", \"queue\")\nPerson(a, \"Second\",,\"db\")", "Second\n[Person]", "cylinder")]
    [InlineData("Container(a, \"First\", \"T\", \"D\")\nContainer(a, \"Second\",,,)", "Second\n[Container]\nD", "box")]
    [InlineData("Container(a, \"First\", \"T\", \"D\", \"queue\")\nContainer(a, \"Second\",,,,)", "Second\n[Container]", "queue")]
    public void RepeatedDeclarations_InheritOmittedFieldsAndClearExplicitEmptyValues(string body, string expected, string shape) {
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            string source = "C4Container\n" + body;
            MermaidDocument document = context.ParseReused(source);
            string? caption = null;
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, options, ref caption));
            PixelGraph.Box box = Assert.Single(graph.Boxes);
            Assert.Equal(shape switch { "queue" => PixelShapes.C4Queue, "person" => PixelShapes.C4Person, "cylinder" => PixelShapes.Mermaid13Cylinder, _ => PixelShapes.C4Box }, box.Shape);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
            ScenePart node = Assert.Single(scene.Parts);
            Assert.Equal(expected, node.Text);
            Assert.Equal(body[(body.IndexOf('\n') + 1)..], document.Text(node.SourceSpan!.Value).ToString());
            var calls = new List<C4Element>();
            foreach (C4Element element in document.Descendants<C4Element>())
                calls.Add(element);
            Assert.Equal(2, calls.Count);
            Assert.False(calls[0].IsEffective);
            Assert.True(calls[1].IsEffective);
            Assert.Empty(document.Diagnostics.ToArray());
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            Assert.DoesNotContain("First", string.Join(' ', svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value)));
            Assert.Equal(source, document.SourceText);
        }
    }
}
