using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

public sealed class C4KindColorConfigurationTests {
    private static readonly (string Key, string Macro)[] Kinds = [
        ("person", "Person"),
        ("external_person", "Person_Ext"),
        ("system", "System"),
        ("external_system", "System_Ext"),
        ("system_db", "SystemDb"),
        ("external_system_db", "SystemDb_Ext"),
        ("system_queue", "SystemQueue"),
        ("external_system_queue", "SystemQueue_Ext"),
        ("container", "Container"),
        ("external_container", "Container_Ext"),
        ("container_db", "ContainerDb"),
        ("external_container_db", "ContainerDb_Ext"),
        ("container_queue", "ContainerQueue"),
        ("external_container_queue", "ContainerQueue_Ext"),
        ("component", "Component"),
        ("external_component", "Component_Ext"),
        ("component_db", "ComponentDb"),
        ("external_component_db", "ComponentDb_Ext"),
        ("component_queue", "ComponentQueue"),
        ("external_component_queue", "ComponentQueue_Ext"),
    ];

    public static TheoryData<string, string, bool> Cases() {
        var data = new TheoryData<string, string, bool>();
        foreach ((string Key, string Macro) kind in Kinds) {
            foreach (bool modern in new[] { false, true })
                data.Add(kind.Key, kind.Macro, modern);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void KindFillAndBorder_ReachTheCorrectMacroWithoutChangingItsIdentity(string key, string macro, bool modern) {
        string source = "%%{init:{\"c4\":{\"" + key + "_bg_color\":\"#123456\",\"" + key
            + "_border_color\":\"#c03050\"}}}%%\nC4Context\n" + macro + "(a,\"Readable\")";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Scene(document, modern);
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart node = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node);
        Assert.Equal("a", node.Id);
        Assert.StartsWith("Readable\n", node.Text, StringComparison.Ordinal);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("fill") == "#123456");
        Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("stroke") == "#c03050");
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredElementStyle_OverridesConfiguredKindColors(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"c4\":{\"person_bg_color\":\"#123456\",\"person_border_color\":\"#c03050\"}}}%%\nC4Context\nPerson(a,\"A\")\nUpdateElementStyle(a,$bgColor=\"#f0e0d0\",$borderColor=\"#405060\")");
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(Scene(document, modern), new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("fill") == "#f0e0d0");
        Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("stroke") == "#405060");
        Assert.DoesNotContain(svg.Descendants(), element => (string?)element.Attribute("fill") == "#123456" || (string?)element.Attribute("stroke") == "#c03050");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void DisabledSourceTheme_IgnoresConfiguredKindColors() {
        const string prefix = "%%{init:{\"c4\":{\"person_bg_color\":\"#123456\"}}}%%\n";
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Default };
        string baseline = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("C4Context\nPerson(a,\"A\")", options), new RasterOptions());
        string configured = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(prefix + "C4Context\nPerson(a,\"A\")", options), new RasterOptions());
        Assert.Equal(baseline, configured);
    }

    [Fact]
    public void InvalidKindColor_WarnsAtItsOriginalValueWithoutPreventingRender() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"c4\":{\"person_bg_color\":\"var(--missing)\"}}}%%\nC4Context\nPerson(a,\"A\")");
        Scene(document, true);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("var(--missing)", document.Text(warning.Span).ToString(), StringComparison.Ordinal);
    }

    private static PixelScene Scene(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
}
