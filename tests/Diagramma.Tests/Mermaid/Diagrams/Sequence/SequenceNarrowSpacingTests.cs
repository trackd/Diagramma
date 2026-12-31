using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceNarrowSpacingTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowFrameOverhang_ReclaimsImplicitOutsideMarginsWithoutMovingLifelines(bool dark) {
        const string source = "sequenceDiagram\nactor caller\nparticipant service\nloop For each request\ncaller->>service: Read\nopt Cache miss\nservice->>service: Refresh the whole cached entry and index\nend\nservice-->>caller: Result\nend\ncaller->>service: Complete";
        var options = new PixelLayoutOptions { DefaultTheme = dark ? DiagramTheme.Dark : DiagramTheme.Default, Width = 300 };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        PixelScene wide = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options with { Width = 600 }));
        float width = scene.GetSize().Width;
        Assert.True(300 * 14 / width >= 8);
        Assert.True(width < wide.GetSize().Width);
        (Vector2 Min, Vector2 Max) first = scene.PartBounds(0);
        (Vector2 Min, Vector2 Max) second = scene.PartBounds(1);
        (Vector2 Min, Vector2 Max) wideFirst = wide.PartBounds(0);
        (Vector2 Min, Vector2 Max) wideSecond = wide.PartBounds(1);
        Assert.Equal(wideSecond.Min.X - wideFirst.Min.X, second.Min.X - first.Min.X);
        Assert.Equal(scene.Parts.Select(part => part.SourceSpan), wide.Parts.Select(part => part.SourceSpan));
        foreach (PixelLayoutOptions? constrained in new[] {
            options with { Margin = 19 }, options with { NodeSpacing = 73 },
        }) {
            PixelScene narrow = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, constrained));
            PixelScene ordinary = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, constrained with { Width = 600 }));
            Assert.Equal(FlatSvg.EncodeToString(ordinary, new RasterOptions()), FlatSvg.EncodeToString(narrow, new RasterOptions()));
        }
    }

    internal const string Source = "sequenceDiagram\nparticipant Client\nparticipant API\nparticipant DB\nClient->>API: Read\nAPI->>DB: Find\nDB-->>API: Result\nAPI-->>Client: Order";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowModernDefaults_KeepFittedTextReadableAndEndpointsInOrder(bool dark) {
        DiagramTheme theme = dark ? DiagramTheme.Dark : DiagramTheme.Default;
        PixelScene narrow = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, new PixelLayoutOptions { DefaultTheme = theme, Width = 300 }));
        PixelScene ordinary = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, new PixelLayoutOptions { DefaultTheme = theme, Width = 600 }));
        Assert.True(narrow.GetSize().Width < ordinary.GetSize().Width);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(narrow, new RasterOptions()));
        float width = float.Parse(svg.Root!.Attribute("viewBox")!.Value.Split(' ')[2], CultureInfo.InvariantCulture);
        foreach (XElement? label in svg.Descendants().Where(element => element.Name.LocalName == "text"))
            Assert.True(float.Parse(label.Attribute("font-size")!.Value, CultureInfo.InvariantCulture) * 300 / width >= 8);
        Assert.Equal(ordinary.Parts.Select(part => (part.Id, part.Text, part.Kind, part.From, part.To, part.SourceSpan)),
            narrow.Parts.Select(part => (part.Id, part.Text, part.Kind, part.From, part.To, part.SourceSpan)));
    }

    [Theory]
    [InlineData("""%%{init: {"sequence":{"actorMargin":50,"diagramMarginX":50}}}%%""" + "\n")]
    [InlineData("""%%{init: {"sequence":{"actorMargin":24}}}%%""" + "\n")]
    [InlineData("""%%{init: {"sequence":{"diagramMarginX":30}}}%%""" + "\n")]
    public void AuthoredSpacing_RemainsAuthoritativeAtNarrowWidths(string prefix) {
        var narrow = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 };
        PixelLayoutOptions ordinary = narrow with { Width = 600 };
        PixelScene first = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(prefix + Source, narrow));
        PixelScene second = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(prefix + Source, ordinary));
        Assert.Equal(FlatSvg.EncodeToString(second, new RasterOptions()), FlatSvg.EncodeToString(first, new RasterOptions()));
    }

    [Fact]
    public void UnusedNoteFont_DoesNotChangeGeometry() {
        const string prefix = """%%{init: {"sequence":{"noteFontSize":2}}}%%""" + "\n";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 400 };
        PixelScene first = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, options));
        PixelScene second = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(prefix + Source, options));
        Assert.Equal(FlatSvg.EncodeToString(first, new RasterOptions()), FlatSvg.EncodeToString(second, new RasterOptions()));
    }

    [Fact]
    public void HostSpacing_IsNotCompacted() {
        // Participants are Mermaid 13's 150 × 65 in every theme, so the classic appearance is compacted like the modern one.
        foreach (PixelLayoutOptions? options in new[] {
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300, NodeSpacing = 73 },
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300, Margin = 19 },
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic, Width = 300, NodeSpacing = 73 },
        }) {
            PixelScene first = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, options));
            PixelScene second = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Source, options with { Width = 600 }));
            Assert.Equal(FlatSvg.EncodeToString(second, new RasterOptions()), FlatSvg.EncodeToString(first, new RasterOptions()));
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
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }));
        XElement label = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants().Single(element => element.Name.LocalName == "text" && element.Value == "Hello Donald");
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
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }));
        XElement[] shapes = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants()];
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
        MermaidDocument document = context.ParseReused(SequenceNarrowSpacingTests.Source);
        Assert.False(document.HasErrors);
        var ordinary = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 600 };
        PixelLayoutOptions narrow = ordinary with { Width = 300 };
        PixelScene? last = null;
        long baseline = Allocations.Measure(() => last = OrNull.Arrange(document, ordinary), warmup: 256);
        long actual = Allocations.Measure(() => last = OrNull.Arrange(document, narrow), warmup: 256);
        Assert.Equal(baseline, actual);
        GC.KeepAlive(last);
    }
}
