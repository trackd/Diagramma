using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

/// <summary>
/// Agentflow text output: Mermaid 13 draws agentflow's own model in cells (diagram-agentflow's ascii.ts), a collapsed flow as one
/// card marked <c>+</c> after its top left corner (<c>collapsedGroup</c> in shared/src/ascii/forms.ts) that stands in for what it
/// holds, an edge to or from a hidden node redirected to the card.
/// </summary>
public sealed class AgentflowTextOutputTests {
    private const string Collapsed = "agentflow-beta\nflow pay[Payment]@{ view: collapsed }\nCharge --> Refund\nend\nStart --> pay\nRefund --> Done";

    private static string Draw(string source, CellCharset charset) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors);
        return Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 160 })).ToText(charset);
    }

    [Fact]
    public void CollapsedFlow_IsOneCardMarkedPlus_StandingInForWhatItHolds() {
        Assert.Equal("""
             ╭───────╮
             │ Start │
             ╰───────╯
                 │
                 │
                 ▼
            ┌+────────┐
            │ Payment │
            └─────────┘
                 │
                 │
                 ▼
              ╭──────╮
              │ Done │
              ╰──────╯
            """, Draw(Collapsed, CellCharset.Unicode));
    }

    [Fact]
    public void CollapsedFlow_InAscii_KeepsItsPlusMark() {
        Assert.Equal("""
             +-------+
             | Start |
             +-------+
                 |
                 |
                 v
            ++--------+
            | Payment |
            +---------+
                 |
                 |
                 v
              +------+
              | Done |
              +------+
            """, Draw(Collapsed, CellCharset.Ascii));
    }
}
