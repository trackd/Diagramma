using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagrams.EventModeling;

/// <summary>
/// Event modeling text output: Mermaid 13 stacks the frames as boxes (diagram-eventmodeling's ascii.ts) with each relation on a rail
/// at the left, leaving its source's box by a tee and entering its target's by an arrowhead, crossing another rail with <c>╪</c>.
/// In ASCII Diagramma writes that crossing <c>=</c>, as every cell drawing writes it, where Mermaid 13 writes <c>#</c> (a deliberate difference).
/// </summary>
public sealed class EventModelingTextOutputTests {
    private const string Crossing = "eventmodeling\ntf 1 evt OrderPlaced tf 2 evt OrderCancelled tf 3 rmo Orders ->> 1 ->> 2";

    private static string Draw(string source, CellCharset charset) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        return Assert.IsType<TextScene>(OrNull.ArrangeText(document, new TextLayoutOptions { Width = 160 })).ToText(charset);
    }

    [Fact]
    public void Relations_RunOnRails_CrossingEachOther() {
        Assert.Equal("""
                 ┌───────────────────┐
            ┌────┤ 1 evt OrderPlaced │
            │    │ Events            │
            │    └───────────────────┘
            │
            │    ┌──────────────────────┐
            │ ┌──┤ 2 evt OrderCancelled │
            │ │  │ Events               │
            │ │  └──────────────────────┘
            │ │
            │ │  ┌────────────────────┐
            │ │  │ 3 rmo Orders       │
            └─╪─►┤ Command/Read Model │
              └─►┤                    │
                 └────────────────────┘
            """, Draw(Crossing, CellCharset.Unicode));
    }

    [Fact]
    public void Relations_InAscii_CrossWithAnEqualsSign() {
        Assert.Equal("""
                 +-------------------+
            +----+ 1 evt OrderPlaced |
            |    | Events            |
            |    +-------------------+
            |
            |    +----------------------+
            | +--+ 2 evt OrderCancelled |
            | |  | Events               |
            | |  +----------------------+
            | |
            | |  +--------------------+
            | |  | 3 rmo Orders       |
            +-=->+ Command/Read Model |
              +->+                    |
                 +--------------------+
            """, Draw(Crossing, CellCharset.Ascii));
    }
}
