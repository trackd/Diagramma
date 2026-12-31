namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialAllocations.Name)]
public sealed class C4SemanticKindTests {
    [Fact]
    public void EffectiveKind_UsesOriginalStyleSpanAndNoWarmedTemporaryStrings() {
        const string source = "C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,$typeC4Shape=\"external_component_queue\")";
        using var context = new MermaidParserContext();
        SourceSpan span = default;
        C4ElementKind kind = default;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            int row = document.FindId("a");
            Span<SourceSpan> fields = stackalloc SourceSpan[(int)C4Arguments.Role.Count];
            C4Arguments.Read(document, row, fields, out _, out _, includeStyles: true);
            span = fields[(int)C4Arguments.Role.ElementKind];
            kind = C4Arguments.Kind(document, row, fields);
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal(C4ElementKind.ComponentQueueExt, kind);
        MermaidDocument parsed = context.ParseReused(source);
        Assert.Equal("\"external_component_queue\"", parsed.Text(span).ToString());
        Assert.Empty(parsed.Diagnostics.ToArray());
        int declarations = 0;
        foreach (C4Element syntax in parsed.Descendants<C4Element>()) {
            declarations++;
            Assert.Equal(C4ElementKind.System, syntax.Kind);
        }
        Assert.Equal(1, declarations);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangedKind_UsesItsConfiguredFontRoleWithoutChangingOtherElements(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"c4\":{\"personFontSize\":28,\"systemFontSize\":11,\"personFontFamily\":\"monospace\"}}}%%\nC4Context\nSystem(a,\"Target\")\nSystem(b,\"Other\")\nUpdateElementStyle(a,$typeC4Shape=\"person\")");
        PixelGraph graph = Arrange(document, modern);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, null);
        GeometryLabel target = Assert.Single(builder.Labels, label => label.Value == "Target");
        GeometryLabel other = Assert.Single(builder.Labels, label => label.Value == "Other");
        Assert.Equal(28, target.FontSize);
        Assert.Equal(LabelFont.MonospaceFamily, target.FontFamily);
        Assert.Equal(11, other.FontSize);
        Assert.Equal(LabelFont.SansFamily, other.FontFamily);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    public static TheoryData<string, bool> Kinds() {
        var data = new TheoryData<string, bool>();
        string[] names = ["person", "system", "system_db", "system_queue", "container", "container_db", "container_queue", "component", "component_db", "component_queue"];
        foreach (string name in names) {
            data.Add(name, false);
            data.Add("external_" + name, true);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void SemanticKind_ChangesTypePaletteAndDefaultOutline(string value, bool external) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"Target\",\"Details\")\nUpdateElementStyle(a,$typeC4Shape=\"" + value + "\")");
            PixelGraph.Box box = Assert.Single(Arrange(document, modern).Boxes);
            string kind = external ? value[9..] : value;
            string family = kind.Split('_')[0];
            string stereotype = family switch { "person" => "Person", "system" => "Software System", "container" => "Container", _ => "Component" };
            int fill = C4Palette.Fill(modern, family, external);
            ShapeKind shape = family == "person" ? PixelShapes.C4Person : kind.EndsWith("_db", StringComparison.Ordinal) ? PixelShapes.Mermaid13Cylinder : kind.EndsWith("_queue", StringComparison.Ordinal) ? PixelShapes.C4Queue : PixelShapes.C4Box;
            Assert.Equal("Target\n[" + stereotype + "]\nDetails", box.Label);
            Assert.Equal(fill, box.Fill);
            Assert.Equal(shape, box.Shape);
            Assert.Equal("System(a,\"Target\",\"Details\")", document.Text(box.SourceSpan!.Value).ToString());
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData("UpdateElementStyle(a,$typeC4Shape=\"person\")\nSystem(a,\"Latest\")", "Latest\n[Software System]", "box")]
    [InlineData("UpdateElementStyle(a,$typeC4Shape=\"person\")\nSystem(a,\"Latest\")\nUpdateElementStyle(a,$typeC4Shape=\"component_db\")", "Latest\n[Component]", "database")]
    [InlineData("UpdateElementStyle(a,$shape=\"queue\",$typeC4Shape=\"person\")", "Target\n[Person]", "queue")]
    public void KindResetsAndOutlineOverrides_FollowIndependentSourceFields(string tail, string label, string shape) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"Target\")\n" + tail);
            PixelGraph.Box box = Assert.Single(Arrange(document, modern).Boxes);
            Assert.Equal(label, box.Label);
            Assert.Equal(shape == "queue" ? PixelShapes.C4Queue : shape == "database" ? PixelShapes.Mermaid13Cylinder : PixelShapes.C4Box, box.Shape);
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData("Person")]
    [InlineData("unknown")]
    public void InvalidFinalKind_KeepsPriorValidKindAndReportsItsValueSpan(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,$typeC4Shape=\"person\")\nUpdateElementStyle(a,$typeC4Shape=\"" + value + "\")");
        PixelGraph.Box box = Assert.Single(Arrange(document, true).Boxes);
        Assert.Equal(PixelShapes.C4Person, box.Shape);
        Assert.Equal("Target\n[Person]", box.Label);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(value, document.Text(warning.Span).ToString());
    }

    [Fact]
    public void KindStylesBeforeDeclaration_DoNotAffectLaterElements() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nUpdateElementStyle(a,$typeC4Shape=\"person\")\nSystem(a,\"Target\")");
        PixelGraph.Box box = Assert.Single(Arrange(document, true).Boxes);
        Assert.Equal(PixelShapes.C4Box, box.Shape);
        Assert.Equal("Target\n[Software System]", box.Label);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ColorResets_UseEffectiveKindDefaultsAndPreserveExplicitOutline(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,$typeC4Shape=\"person\",$shape=\"queue\",$bgColor=\"red\",$fontColor=\"lime\",$borderColor=\"blue\")\nUpdateElementStyle(a,\"\",\"\",\"\")");
        PixelGraph.Box box = Assert.Single(Arrange(document, modern).Boxes);
        Assert.Equal(PixelShapes.C4Queue, box.Shape);
        Assert.Equal("Target\n[Person]", box.Label);
        Assert.Equal(C4Palette.Fill(modern, "person", false), box.Fill);
        Assert.Equal(C4Palette.Stroke(modern, "person", false), box.Stroke);
        Assert.Equal(modern ? C4Palette.IndigoText : 0xffffff, box.Color);
    }

    private static PixelGraph Arrange(MermaidDocument document, bool modern) {
        string? title = null;
        return Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
    }
}
