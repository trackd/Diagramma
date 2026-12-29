using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Sequence;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceImplicitHeaderPackingTests {
    internal const string Source = """
        sequenceDiagram
        actor client as Client
        box rgb(238,244,255) Backend
        participant api as Order API
        end
        box rgb(233,247,238) Persistence
        participant database@{"type":"database"} as Orders
        end
        Note left of client: Choose an order
        client->>api: Read(id)
        activate api
        alt Order cached
        api-->>client: Cached order
        else Cache miss
        rect rgb(239,245,255)
        Note over api,database: Use the same order ID
        api-)database: Find(id)
        database-->>api: Order
        end
        break Order not found
        api-->>client: Not found
        end
        api-->>client: Order
        end
        deactivate api
        create participant worker@{"type":"control"} as Archive worker
        api->>worker: Archive order
        worker->>database: Save audit record
        database-->>worker: Saved
        destroy worker
        worker->>api: Archived
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowBoxedLifecycle_ReclaimsImplicitHeaderRoomWithoutChangingTextOrOwnership(bool dark) {
        var options = new PixelLayoutOptions { Theme = dark ? DiagramTheme.Mermaid13Dark : DiagramTheme.Mermaid13, AvailableWidth = 300 };
        // Labels reflow into the narrow host only where they wrap: `wrap: true`, as Mermaid 13 wraps no label without it.
        const string source = "%%{init:{\"wrap\":true}}%%\n" + Source;
        var narrow = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        var baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options with { AvailableWidth = 600 }));
        Assert.True(narrow.GetSize().Width < baseline.GetSize().Width);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(narrow, new RasterOptions()));
        float width = narrow.GetSize().Width;
        foreach (var text in svg.Descendants().Where(element => element.Name.LocalName == "text"))
            Assert.True(float.Parse(text.Attribute("font-size")!.Value, CultureInfo.InvariantCulture) * MathF.Min(1, 300 / width) >= 8, $"Width {width}; text {text.Value}; font {text.Attribute("font-size")!.Value}");
        Assert.Equal(baseline.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.Directed, part.SourceSpan)),
            narrow.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.Directed, part.SourceSpan)));
        foreach (int index in Enumerable.Range(0, narrow.Parts.Count)) {
            var bounds = narrow.PartBounds(index);
            Assert.InRange(bounds.Min.X, 0, width);
            Assert.InRange(bounds.Max.X, bounds.Min.X, width);
        }
    }

    [Theory]
    [InlineData("actorMargin", 50)]
    [InlineData("diagramMarginX", 30)]
    public void AuthoredSpacing_DisablesImplicitPacking(string property, int value) {
        string source = $"%%{{init:{{\"sequence\":{{\"{property}\":{value}}}}}}}%%\n" + Source;
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = 300 };
        Assert.Equal(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions()),
            SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, options with { AvailableWidth = 600 }), new RasterOptions()));
    }

    [Fact]
    public void AuthoredParticipantWidth_RemainsIntactWhenMarginsAreReclaimed() {
        string source = "%%{init:{\"sequence\":{\"width\":180}}}%%\n" + Source;
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, AvailableWidth = 300 }));
        int index = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "api" && scene.Parts[index].Kind == ScenePartKind.Node);
        var bounds = scene.PartBounds(index);
        Assert.Equal(180, bounds.Max.X - bounds.Min.X, 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SideNoteReflow_PreservesRichRunsAndAuthoredNoWrap(bool noWrap) {
        string source = $"%%{{init:{{\"sequence\":{{\"wrap\":{(noWrap ? "false" : "true")}}}}}}}%%\n"
            + Source.Replace("Choose an order", "Choose <b>an</b> order");
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        Assert.False(document.HasErrors);
        var options = ThemeReader.Apply(document, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 });
        Assert.True(SequencePixelLowering.Lower(document, options, null, out var natural, out _));
        Assert.True(SequencePixelLowering.Lower(document, options with { AvailableWidth = 300 }, null, out var narrow, out _));
        var before = Assert.Single(natural.Labels, label => label.Value == "an");
        var after = Assert.Single(narrow.Labels, label => label.Value == "an");
        Assert.Equal(before.FontSize, after.FontSize);
        Assert.Equal(before.Decoration, after.Decoration);
        var noteLabels = narrow.Labels.Where(label => label.Value.Trim() is "Choose" or "an" or "order").ToArray();
        Assert.True(noteLabels.Length >= 2);
        Assert.Equal(!noWrap, noteLabels.Select(label => label.Y).Distinct().Count() > 1);
    }
}
