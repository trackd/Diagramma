using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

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
        var options = new PixelLayoutOptions { DefaultTheme = dark ? DiagramTheme.Dark : DiagramTheme.Default, Width = 300 };
        // Labels reflow into the narrow host only where they wrap: `wrap: true`, as Mermaid 13 wraps no label without it.
        const string source = "%%{init:{\"wrap\":true}}%%\n" + Source;
        PixelScene narrow = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options with { Width = 600 }));
        Assert.True(narrow.GetSize().Width < baseline.GetSize().Width);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(narrow, new RasterOptions()));
        float width = narrow.GetSize().Width;
        foreach (XElement? text in svg.Descendants().Where(element => element.Name.LocalName == "text"))
            Assert.True(float.Parse(text.Attribute("font-size")!.Value, CultureInfo.InvariantCulture) * MathF.Min(1, 300 / width) >= 8, $"Width {width}; text {text.Value}; font {text.Attribute("font-size")!.Value}");
        Assert.Equal(baseline.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.Directed, part.SourceSpan)),
            narrow.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To, part.Directed, part.SourceSpan)));
        foreach (int index in Enumerable.Range(0, narrow.Parts.Count)) {
            (Vector2 Min, Vector2 Max) bounds = narrow.PartBounds(index);
            Assert.InRange(bounds.Min.X, 0, width);
            Assert.InRange(bounds.Max.X, bounds.Min.X, width);
        }
    }

    [Theory]
    [InlineData("actorMargin", 50)]
    [InlineData("diagramMarginX", 30)]
    public void AuthoredSpacing_DisablesImplicitPacking(string property, int value) {
        string source = $"%%{{init:{{\"sequence\":{{\"{property}\":{value}}}}}}}%%\n" + Source;
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 };
        Assert.Equal(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions()),
            FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options with { Width = 600 }), new RasterOptions()));
    }

    [Fact]
    public void AuthoredParticipantWidth_RemainsIntactWhenMarginsAreReclaimed() {
        string source = "%%{init:{\"sequence\":{\"width\":180}}}%%\n" + Source;
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 300 }));
        int index = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "api" && scene.Parts[index].Kind == ScenePartKind.Node);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(index);
        Assert.Equal(180, bounds.Max.X - bounds.Min.X, 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SideNoteReflow_PreservesRichRunsAndAuthoredNoWrap(bool noWrap) {
        string source = $"%%{{init:{{\"sequence\":{{\"wrap\":{(noWrap ? "false" : "true")}}}}}}}%%\n"
            + Source.Replace("Choose an order", "Choose <b>an</b> order");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder? natural, out _));
        Assert.True(SequencePixelLayout.Arrange(document, options with { Width = 300 }, null, out PixelSceneBuilder? narrow, out _));
        GeometryLabel before = Assert.Single(natural.Labels, label => label.Value == "an");
        GeometryLabel after = Assert.Single(narrow.Labels, label => label.Value == "an");
        Assert.Equal(before.FontSize, after.FontSize);
        Assert.Equal(before.Decoration, after.Decoration);
        GeometryLabel[] noteLabels = narrow.Labels.Where(label => label.Value.Trim() is "Choose" or "an" or "order").ToArray();
        Assert.True(noteLabels.Length >= 2);
        Assert.Equal(!noWrap, noteLabels.Select(label => label.Y).Distinct().Count() > 1);
    }
}
