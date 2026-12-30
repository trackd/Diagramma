using Diagramma.Layout;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4ArgumentBindingTests {
    [Fact]
    public void ResolvedArgumentTextAndShape_SurviveParserContextReuse() {
        const string source = "C4Container\nContainer(a, \"Gateway\", $descr=\"first\", \"Retained description\", $tags=\"db\")";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        var node = Assert.Single(scene.Parts);
        Assert.Equal("Gateway\n[Container]\nRetained description", node.Text);
        context.Parse("C4Context\nPerson(a, \"Replacement\")");
        Assert.Equal(svg, SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal("Gateway\n[Container]\nRetained description", node.Text);
    }

    [Theory]
    [InlineData("C4Context\nPerson(a, \"The \\\"A\\\"\", \"Says \\\"Hello\\\"\")", "The \"A\"", "Says \"Hello\"")]
    [InlineData("C4Context\nPerson(a, $label=\"\\\"A\\\"\", $descr=\"\\\"Hello\\\" he says\")", "\"A\"", "\"Hello\" he says")]
    [InlineData("C4Context\nPerson(a, \"A\", \"Says \\\"Hello\\\"\nand \\\"bye\\\"\")", "A", "Says \"Hello\"\nand \"bye\"")]
    // Any other backslash stays, and so does one before the quote that closes the argument or in an argument without quotes.
    [InlineData("C4Context\nPerson(a, \"C:\\temp\", \"C:\\temp\\\", \"x\")", "C:\\temp", "C:\\temp\\")]
    [InlineData("C4Context\nPerson(a, Says \\\"x\\\", \"C:\\\")", "Says \\\"x\\\"", "C:\\")]
    // The escapes of c4-beta are Mermaid 13's own: a backslash is written twice.
    [InlineData("c4-beta\nlegend off\nperson a \"The \\\"A\\\"\" \"Says \\\"Hello\\\"\"", "The \"A\"", "Says \"Hello\"")]
    [InlineData("c4-beta\nlegend off\nperson a \"C:\\\\temp\" \"C:\\\\temp\\\\\"", "C:\\temp", "C:\\temp\\")]
    public void EscapedQuotes_AreQuotesInEveryOutput(string source, string name, string description) {
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        Assert.Equal($"{name}\n[Person]\n{description}", Assert.Single(scene.Parts).Text);
        string text = MermaidDiagram.ArrangeText(document)!.ToText(CellCharset.Unicode);
        foreach (string line in $"{name}\n{description}".Split('\n'))
            Assert.Contains(line, text, StringComparison.Ordinal);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    // Mermaid 13 fails at the closing quote of an empty value, and at a `=` that no quote follows.
    [InlineData("$sprite=\"\"", 2)]
    [InlineData("$descr=", 0)]
    [InlineData("$tags=\"\"", 2)]
    public void EmptyNamedValues_ReportWhereMermaidFailsAndKeepFollowingStatements(string argument, int fromEquals) {
        string source = "C4Context\nPerson(a, \"A\", " + argument + ")\nSystem(b, \"B\")";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var diagnostic = Assert.Single(document.Diagnostics.ToArray(), item => item.Code == DiagnosticCode.InvalidArguments);
        int equals = source.IndexOf(argument, StringComparison.Ordinal) + argument.IndexOf('=');
        Assert.Equal(equals + fromEquals, diagnostic.Span.Start);
        Assert.Equal(1, diagnostic.Span.Length);
        var elements = new List<C4Element>();
        foreach (var element in document.Descendants<C4Element>())
            elements.Add(element);
        var following = Assert.Single(elements, item => item.Alias.SequenceEqual("b"));
        Assert.Equal("System(b, \"B\")", document.Text(following.Node.Span).ToString());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("Person(a, \"A\", $sprite=\"queue\")", "queue", false)]
    [InlineData("Person(a, \"A\", $tags=\"db\", \"queue\")", "queue", false)]
    [InlineData("Person(a, \"A\", $shape=\"unknown\", $sprite=\"queue\", $tags=\"db\")", "queue", false)]
    [InlineData("Person(a, \"A\", $shape=\"db\", $sprite=\"queue\", $tags=\"person\")", "cylinder", false)]
    [InlineData("Person(a, \"A\", $sprite=\"unknown\", $tags=\"unknown, COMPONENT, db\")", "component", false)]
    [InlineData("Person(a, \"A\", $sprite=\" DB \")", "cylinder", false)]
    [InlineData("Person(a, \"A\", $tags=\" DB \")", "cylinder", false)]
    [InlineData("Person(a, \"A\", \"Description\", \"PiPe\")", "queue", false)]
    [InlineData("Person(a, \"A\", $shape=\"rounded\")", "box", false)]
    public void BuiltInShapeFields_KeepPriorityAndTheAuthoredMacroMeaning(string call, string expected, bool omitted) {
        foreach (var theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            var document = context.Parse("C4Context\n" + call);
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string? caption = null;
            var graph = Assert.IsType<PixelGraph>(C4Lowering.Arrange(document, options, ref caption));
            var box = Assert.Single(graph.Boxes);
            ShapeKind kind = expected switch {
                "queue" => PixelShapes.C4Queue,
                "cylinder" => PixelShapes.Mermaid13Cylinder,
                "component" => ShapeKind.Subroutine,
                "box" => PixelShapes.C4Box,
                _ => PixelShapes.C4Person,
            };
            Assert.Equal(kind, box.Shape);
            Assert.Equal(C4Palette.Fill(theme == DiagramTheme.Default, "person", false), box.Fill);
            Assert.Contains("[Person]", box.Label, StringComparison.Ordinal);
            if (expected != "person")
                Assert.InRange(graph.Graph.Items[0].Height, 1, 200);
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
            var node = Assert.Single(scene.Parts);
            Assert.Contains("[Person]", node.Text, StringComparison.Ordinal);
            Assert.Equal(call, document.Text(node.SourceSpan!.Value).ToString());
            var diagnostics = document.Diagnostics.ToArray();
            Assert.Equal(omitted ? 1 : 0, diagnostics.Length);
            if (omitted)
                Assert.Equal(DiagnosticCode.NotRendered, diagnostics[0].Code);
            string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
            Assert.DoesNotContain("NaN", svg, StringComparison.Ordinal);
            Assert.DoesNotContain("Infinity", svg, StringComparison.Ordinal);
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
            Assert.Equal("C4Context\n" + call, document.SourceText);
        }
    }

    [Theory]
    [InlineData("Container(a, \"A\", $descr=\"D\", \"P\")", "A\n[Container]\nP")]
    [InlineData("Container(a, \"A\", \"T\", $techn=\"Later\")", "A\n[Container: Later]")]
    [InlineData("Person(a, \"A\", $descr=\"first\", $descr=\"last\")", "A\n[Person]\nlast")]
    [InlineData("Person(a, \"A\", $label=\"Renamed\")", "Renamed\n[Person]")]
    [InlineData("Person(a, \"A\", $techn=\"HTTP\")", "A\n[Person: HTTP]")]
    [InlineData("System(a, \"A\", $techn=\"SQL\")", "A\n[Software System: SQL]")]
    [InlineData("Container(a, \"A\", $descr=\"D\", \"\")", "A\n[Container]")]
    public void MixedOptionalArguments_KeepAuthoredSlotsAndLastAssignment(string call, string expected) {
        foreach (var theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            var document = context.Parse("C4Container\n" + call);
            var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            var node = Assert.Single(scene.Parts);
            Assert.Equal(expected, node.Text);
            Assert.Equal(call, document.Text(node.SourceSpan!.Value).ToString());
            Assert.Empty(document.Diagnostics.ToArray());
            var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
            Assert.DoesNotContain("$", string.Join(' ', svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value)));
            Assert.Equal("C4Container\n" + call, document.SourceText);
        }
    }

    [Theory]
    [InlineData("$descr=\"D\", \"P\"", "Uses")]
    [InlineData("$descr=\"first\", $descr=\"last\"", "Uses")]
    [InlineData("\"HTTP\", $techn=\"Queue\"", "Uses [Queue]")]
    public void RelationshipArguments_UseTheSameSlotAndAssignmentRules(string arguments, string expected) {
        using var context = new MermaidParserContext();
        var document = context.Parse("C4Context\nPerson(a, \"A\")\nSystem(b, \"B\")\nRel(a, b, \"Uses\", " + arguments + ")");
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document));
        var edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal(expected, edge.Text);
        Assert.Equal("a", scene.Parts[edge.From].Id);
        Assert.Equal("b", scene.Parts[edge.To].Id);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
