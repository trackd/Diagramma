using Diagramma.Layout;
using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class CrossingPortsTests {
    /// <summary>A box has a port for every link, those across a subgraph's frame too, so that each finds a way.</summary>
    [Theory]
    [InlineData(12)]
    [InlineData(40)]
    public void HubLinkedAcrossLanes_HasAPortForEachLink(int boxes) {
        var source = new StringBuilder("swimlane-beta TB\n");
        for (int lane = 0; lane < 3; lane++) {
            source.Append("subgraph L").Append(lane).Append('\n');
            for (int box = lane; box < boxes; box += 3)
                source.Append("  N").Append(box).Append('\n');
            source.Append("end\n");
        }
        for (int box = 1; box < boxes; box++)
            source.Append("N0 --> N").Append(box).Append('\n');
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source.ToString());
        TextScene? scene = OrNull.ArrangeText(document, new TextLayoutOptions { Width = 160 });
        Assert.NotNull(scene);
        Assert.False(document.HasErrors);
        SceneShape hub = Assert.Single(scene.Shapes.ToArray(), static shape => shape.Id == "N0");
        Assert.True(hub.Width >= (2 * (boxes - 1)) + 1, $"{hub.Width} columns for {boxes - 1} links\n{scene.ToText()}");
    }

    /// <summary>Where a box with a port for each link takes more columns than asked, one for the links of its own subgraph stays.</summary>
    [Fact]
    public void HubTooWideForTheWidth_KeepsTheSmallerBox() {
        const string source = "flowchart TD\nsubgraph One\nA\nend\nsubgraph Two\nB --> C --> D --> E --> F --> G --> H\nend\nA --> B\nA --> C\nA --> D\nA --> E\nA --> F\nA --> G\nA --> H";
        using var context = new MermaidParserContext();
        Assert.True(Hub(160) >= 15);
        Assert.InRange(Hub(20), 1, 14);

        int Hub(int width) {
            TextScene? scene = OrNull.ArrangeText(context.Parse(source), new TextLayoutOptions { Width = width });
            Assert.NotNull(scene);
            return Assert.Single(scene.Shapes.ToArray(), static shape => shape.Id == "A").Width;
        }
    }
}
