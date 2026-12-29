using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceNarrowSpacingTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowFrameOverhang_ReclaimsImplicitOutsideMarginsWithoutMovingLifelines(bool dark) {
        const string source = "sequenceDiagram\nactor caller\nparticipant service\nloop For each request\ncaller->>service: Read\nopt Cache miss\nservice->>service: Refresh the whole cached entry and index\nend\nservice-->>caller: Result\nend\ncaller->>service: Complete";
        var options = new PixelLayoutOptions { Theme = dark ? DiagramTheme.Mermaid13Dark : DiagramTheme.Mermaid13, AvailableWidth = 300 };
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        var wide = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options with { AvailableWidth = 600 }));
        float width = scene.GetSize().Width;
        Assert.True(300 * 14 / width >= 8);
        Assert.True(width < wide.GetSize().Width);
        var first = scene.PartBounds(0);
        var second = scene.PartBounds(1);
        var wideFirst = wide.PartBounds(0);
        var wideSecond = wide.PartBounds(1);
        Assert.Equal(wideSecond.Min.X - wideFirst.Min.X, second.Min.X - first.Min.X);
        Assert.Equal(scene.Parts.Select(part => part.SourceSpan), wide.Parts.Select(part => part.SourceSpan));
        foreach (var constrained in new[] {
            options with { Margin = 19 }, options with { NodeSpacing = 73 },
        }) {
            var narrow = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, constrained));
            var ordinary = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, constrained with { AvailableWidth = 600 }));
            Assert.Equal(SvgEncoder.EncodeToString(ordinary, new RasterOptions()), SvgEncoder.EncodeToString(narrow, new RasterOptions()));
        }
    }

    internal const string Source = "sequenceDiagram\nparticipant Client\nparticipant API\nparticipant DB\nClient->>API: Read\nAPI->>DB: Find\nDB-->>API: Result\nAPI-->>Client: Order";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowModernDefaults_KeepFittedTextReadableAndEndpointsInOrder(bool dark) {
        var theme = dark ? DiagramTheme.Mermaid13Dark : DiagramTheme.Mermaid13;
        var narrow = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, new PixelLayoutOptions { Theme = theme, AvailableWidth = 300 }));
        var ordinary = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, new PixelLayoutOptions { Theme = theme, AvailableWidth = 600 }));
        Assert.True(narrow.GetSize().Width < ordinary.GetSize().Width);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(narrow, new RasterOptions()));
        float width = float.Parse(svg.Root!.Attribute("viewBox")!.Value.Split(' ')[2], CultureInfo.InvariantCulture);
        foreach (var label in svg.Descendants().Where(element => element.Name.LocalName == "text"))
            Assert.True(float.Parse(label.Attribute("font-size")!.Value, CultureInfo.InvariantCulture) * 300 / width >= 8);
        Assert.Equal(ordinary.Parts.Select(part => (part.Id, part.Text, part.Kind, part.From, part.To, part.SourceSpan)),
            narrow.Parts.Select(part => (part.Id, part.Text, part.Kind, part.From, part.To, part.SourceSpan)));
    }

    [Theory]
    [InlineData("""%%{init: {"sequence":{"actorMargin":50,"diagramMarginX":50}}}%%""" + "\n")]
    [InlineData("""%%{init: {"sequence":{"actorMargin":24}}}%%""" + "\n")]
    [InlineData("""%%{init: {"sequence":{"diagramMarginX":30}}}%%""" + "\n")]
    public void AuthoredSpacing_RemainsAuthoritativeAtNarrowWidths(string prefix) {
        var narrow = new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = 300 };
        var ordinary = narrow with { AvailableWidth = 600 };
        var first = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(prefix + Source, narrow));
        var second = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(prefix + Source, ordinary));
        Assert.Equal(SvgEncoder.EncodeToString(second, new RasterOptions()), SvgEncoder.EncodeToString(first, new RasterOptions()));
    }

    [Fact]
    public void UnusedNoteFont_DoesNotChangeGeometry() {
        const string prefix = """%%{init: {"sequence":{"noteFontSize":2}}}%%""" + "\n";
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = 400 };
        var first = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, options));
        var second = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(prefix + Source, options));
        Assert.Equal(SvgEncoder.EncodeToString(first, new RasterOptions()), SvgEncoder.EncodeToString(second, new RasterOptions()));
    }

    [Fact]
    public void HostSpacing_IsNotCompacted() {
        // Participants are Mermaid 13's 150 × 65 in every theme, so the classic appearance is compacted like the modern one.
        foreach (var options in new[] {
            new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = 300, NodeSpacing = 73 },
            new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = 300, Margin = 19 },
            new PixelLayoutOptions { Theme = DiagramTheme.Classic, AvailableWidth = 300, NodeSpacing = 73 },
        }) {
            var first = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, options));
            var second = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, options with { AvailableWidth = 600 }));
            Assert.Equal(SvgEncoder.EncodeToString(second, new RasterOptions()), SvgEncoder.EncodeToString(first, new RasterOptions()));
        }
    }

    /// <summary>
    /// Columns closer than Mermaid 13's bring a lifeline under the middle of a long message: its label stands between two lifelines
    /// instead, and in the middle, as in 13.0.0, where the host has the room.
    /// </summary>
    [Theory]
    [InlineData(300, true)]
    [InlineData(1200, false)]
    public void NarrowColumns_KeepAMessageLabelOffTheLifelinesItPasses(int width, bool moved) {
        const string source = "sequenceDiagram\nparticipant a as Alice\nparticipant b\nparticipant c as Donald\na->>b: Hello Bob?\na->>c: Hello Donald";
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = width }));
        XElement label = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Single(element => element.Name.LocalName == "text" && element.Value == "Hello Donald");
        float wide = new LabelFont { Size = float.Parse(label.Attribute("font-size")!.Value, CultureInfo.InvariantCulture) }.Measure("Hello Donald");
        float left = float.Parse(label.Attribute("x")!.Value, CultureInfo.InvariantCulture) - (label.Attribute("text-anchor") is null ? 0 : wide / 2), right = left + wide;
        float[] lines = [.. Enumerable.Range(0, 3).Select(part => (scene.PartBounds(part).Min.X + scene.PartBounds(part).Max.X) / 2)];
        if (moved)
            Assert.DoesNotContain(lines, line => line > left && line < right);
        else
            Assert.Equal(((lines[0] + lines[2]) / 2) - 3, (left + right) / 2, 1f); // The line ends 6 px short of its target.
    }

    /// <summary>A queue's name stays clear of the open end of its cylinder, however narrow the header.</summary>
    [Fact]
    public void NarrowQueue_KeepsItsNameOffItsOpenEnd() {
        const string source = "sequenceDiagram\nactor lead-actor@{ \"type\" : \"database\" }\nparticipant order-svc@{ \"type\" : \"queue\" }\nactor kebab-case@{ \"type\" : \"control\" } as Kebab-Cased\nparticipant web-ui@{ \"type\" : \"entity\" } as Web UI";
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = 300 }));
        XElement[] shapes = [.. XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants()];
        XElement label = shapes.First(element => element.Name.LocalName == "text" && element.Value == "order-svc");
        Assert.Equal("middle", label.Attribute("text-anchor")!.Value);
        float name = new LabelFont { Size = float.Parse(label.Attribute("font-size")!.Value, CultureInfo.InvariantCulture) }.Measure("order-svc");
        float right = float.Parse(label.Attribute("x")!.Value, CultureInfo.InvariantCulture) + (name / 2);
        // The open end is the whole ellipse at the cylinder's right: `M x,bottom A rx,ry 0 1 1 x,top`.
        string[] end = shapes.Last(element => element.Name.LocalName == "path" && element.Attribute("stroke")?.Value == "#2dd4bf" && element.Attribute("fill")?.Value == "none").Attribute("d")!.Value.Split('M', 'A', ',', ' ');
        Assert.True(right < float.Parse(end[1], CultureInfo.InvariantCulture) - float.Parse(end[4], CultureInfo.InvariantCulture), $"{right}: {string.Join('|', end)}");
    }
}

[Collection(SerialAllocations.Name)]
public sealed class SequenceNarrowSpacingAllocationTests {
    [Fact]
    public void ImplicitSpacingCompaction_DoesNotAddArrangementAllocations() {
        using var context = new MermaidParserContext();
        var document = context.Parse(SequenceNarrowSpacingTests.Source);
        Assert.False(document.HasErrors);
        var ordinary = new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = 600 };
        var narrow = ordinary with { AvailableWidth = 300 };
        PixelScene? last = null;
        long baseline = Allocations.Measure(() => last = MermaidDiagram.Arrange(document, ordinary), warmup: 256);
        long actual = Allocations.Measure(() => last = MermaidDiagram.Arrange(document, narrow), warmup: 256);
        Assert.Equal(baseline, actual);
        GC.KeepAlive(last);
    }
}
