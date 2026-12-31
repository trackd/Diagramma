using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Families;

public sealed class AdditionalFamilyTests {
    [Theory]
    [InlineData("satisfies")]
    [InlineData("contains")]
    [InlineData("copies")]
    [InlineData("derives")]
    [InlineData("verifies")]
    [InlineData("refines")]
    [InlineData("traces")]
    public void Requirements_PreserveFieldsAndBothRelationshipDirections(string relation) {
        string declarations = "requirementDiagram\nrequirement req {\nid: 42\ntext: Must work\nrisk: high\nverifymethod: test\n}\nelement service {\ntype: simulation\ndocref: manual\n}\n";
        TextScene forward = MermaidDiagram.ArrangeText(declarations + "service - " + relation + " -> req", new TextLayoutOptions { Width = 100 })!;
        TextScene reverse = MermaidDiagram.ArrangeText(declarations + "req <- " + relation + " - service", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(forward);
        Assert.NotNull(reverse);
        Assert.Equal(forward.ToText(), reverse.ToText());
        SceneShape[] shapes = forward.Shapes.ToArray();
        Link link = Assert.Single(forward.Links.ToArray());
        Assert.Equal("service", shapes[link.From].Id);
        Assert.Equal("req", shapes[link.To].Id);
        Assert.Contains("Must work", forward.ToText());
        Assert.Contains("Risk: High", forward.ToText()); // Mermaid 13 writes the key and the risk as its SVG does
        Assert.Contains("manual", forward.ToText());
        Assert.Equal(relation != "contains", link.Dotted);
    }

    [Theory]
    [InlineData(40)]
    [InlineData(100)]
    public void Journey_PreservesTaskOrderSectionsScoresAndActors(int width) {
        TextScene scene = MermaidDiagram.ArrangeText("journey\ntitle Working day\nsection Work\nMake tea: 5: Me\nCode: 1: Me, Cat\nsection Home\nRest: 3: Me", new TextLayoutOptions { Width = width })!;
        Assert.NotNull(scene);
        // Mermaid 13's taskRow text: a title, each section's name over its tasks, and a score column after the widest task name.
        Assert.Equal("Working day\n\nWork\nMake tea  5  ●●●●●  Me\nCode      1  ●  Me, Cat\n\nHome\nRest      3  ●●●  Me", scene.ToText());
        Assert.Equal(2, scene.Shapes.ToArray().Count(shape => shape.Id.StartsWith("$section", StringComparison.Ordinal)));
        Assert.Equal(2, scene.Links.Length);
        Assert.All(scene.ToText().Split('\n'), row => Assert.InRange(TerminalCells.Measure(row), 0, width));
    }

    [Fact]
    public void Packet_PreservesAbsoluteRelativeAndMultirowBitRanges() {
        TextScene scene = MermaidDiagram.ArrangeText("packet\ntitle UDP\n+16: \"Source Port\"\n+16: \"Destination Port\"\n32-95: \"Data\"", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        Assert.Contains("UDP", scene.ToText());
        Assert.Contains("0-15", scene.ToText());
        Assert.Contains("16-31", scene.ToText());
        Assert.Contains("32-63", scene.ToText());
        Assert.Contains("64-95", scene.ToText());
        Assert.Equal(4, scene.Shapes.Length);
        Assert.All(scene.Shapes.ToArray(), shape => Assert.InRange(shape.X + shape.Width, 1, scene.Width));
        Assert.NotEmpty(scene.Rasterize(4, 8).ToSixel());
    }

    [Theory]
    [InlineData(25)]
    [InlineData(40)]
    [InlineData(80)]
    public void Packet_AdaptsRowsAndKeepsSingleBitFieldsWithNativeLegend(int width) {
        TextScene scene = MermaidDiagram.ArrangeText("packet\n0-3: \"Version\"\n4-7: \"Header\"\n8: \"Flag\"\n9-31: \"Payload\"", new TextLayoutOptions { Width = width })!;
        Assert.NotNull(scene);
        Assert.Contains("Flag", scene.ToText());
        Assert.Contains(scene.Shapes.ToArray(), shape => shape.Id == "$bits8");
        Assert.All(scene.ToText().Split('\n'), row => Assert.InRange(TerminalCells.Measure(row), 0, width));
        Assert.DoesNotContain(scene.Labels.ToArray(), label => label.Text.Any(char.IsControl));
    }

    [Theory]
    [InlineData("requirementDiagram\nrequirement r {\nrisk: extreme\n}")]
    [InlineData("requirementDiagram\nrequirement r {\ntext: missing close")]
    [InlineData("packet\n+0: \"Empty\"")]
    [InlineData("packet\n0-15: \"A\"\n8-31: \"Overlap\"")]
    [InlineData("packet\n0-5000: \"Too large\"")]
    [InlineData("packet\n5-2: \"Reversed\"")]
    public void MalformedAdditionalFamilies_RetainSourceFallback(string source) => Assert.False(MermaidDiagram.TryArrangeText(source, out _, new TextLayoutOptions { Width = 100 }));

    [Theory]
    [InlineData("requirementDiagram\nrequirement r {\nid: First\nid: Second\n}", "First", "Second")]
    [InlineData("requirementDiagram\nelement e {\ntype: software\n}\ne - satisfies -> missing", "software", "missing")]
    public void RecoverableRequirements_KeepFirstFieldsAndKnownBoxes(string source, string retained, string omitted) {
        TextScene scene = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 }));
        Assert.Contains(retained, scene.ToText());
        Assert.DoesNotContain(omitted, scene.ToText());
    }
}
