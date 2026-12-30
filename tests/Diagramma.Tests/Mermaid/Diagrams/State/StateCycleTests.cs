using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Diagrams.State;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

/// <summary>
/// State breaks a cycle as Mermaid 13's layered engine does (`orient`, layered.ts, #1215 D717): the walk starts from the states
/// nothing leads into, in the order of their first transition, so a state written before the transition into it does not
/// become the top of its cycle.
/// </summary>
public sealed class StateCycleTests {
    [Fact]
    public void CycleIsBrokenFromTheStart_NotFromTheStateWrittenFirst() {
        const string source = """
            stateDiagram-v2
              state check <<choice>>
              [*] --> Idle
              Idle --> check : request
              check --> Idle : invalid
              check --> Done : valid
            """;
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        PixelGraph graph = Assert.IsType<PixelGraph>(StateLowering.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        float Y(string id) => graph.Graph.Items[IndexOf(graph, id)].Center.Y;
        // Mermaid 13: [*], then Idle, then the choice, then Done; the transition back to Idle runs against the ranks.
        Assert.True(Y("Idle") < Y("check"));
        Assert.True(Y("check") < Y("Done"));
    }

    private static int IndexOf(PixelGraph graph, string id) {
        for (int i = 0; i < graph.Boxes.Count; i++) {
            if (graph.Boxes[i].Id == id)
                return i;
        }
        return -1;
    }
}
