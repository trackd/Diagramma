using System.Globalization;
using System.Text.RegularExpressions;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>
/// A self message's label, the frame around it and the room after its column, and the bottom margin of a drawing without
/// footers, each against Mermaid 13.0.0's drawing of the same source (probed with tools/mermaid-comparison).
/// </summary>
public sealed partial class SequenceSelfMessageGeometryTests {
    private static string Svg(string source, DiagramTheme theme) =>
        SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = theme })), new RasterOptions());

    private static (float Width, float Height) ViewBox(string svg) {
        Match box = ViewBoxPattern().Match(svg);
        return (float.Parse(box.Groups[1].Value, CultureInfo.InvariantCulture), float.Parse(box.Groups[2].Value, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void SelfLabel_IsCentredWhereTheLoopLeavesTheLifeline() {
        // layout/rows.ts messageLabel and env.ts alignX: the label is centred on startx, the lifeline's 1 px half width.
        string svg = Svg("sequenceDiagram\nloop Every minute\n  A->>A: check\nend", DiagramTheme.Mermaid13);
        Match loop = LoopPattern().Match(svg);
        Match label = LabelPattern().Match(svg);
        Assert.True(loop.Success && label.Success);
        Assert.Equal(loop.Groups[1].Value, label.Groups[1].Value);
        Assert.Equal("middle", label.Groups[2].Value);
    }

    [Theory]
    // 13.0.0: a loop around a lone self call is 170 px wide (boundMessage: half the participant width either side), 270 in all.
    [InlineData("sequenceDiagram\nloop Every minute\n  A->>A: check\nend", 270)]
    // The gap after a self column is half the padded label (layout/columns.ts selfRoom), not the whole label.
    [InlineData("sequenceDiagram\nparticipant A\nparticipant B\nA->>B: hello\nB->>B: a rather long self call label here\nB->>A: done", 474)]
    // A long label on the first column reaches left of the drawing's margin.
    [InlineData("sequenceDiagram\nA->>A: first self call on the left edge\nA->>B: next", 461)]
    // A self call starts at its activation bar's edge, which carries its half-participant bound past the column (13.0.0: 455).
    [InlineData("sequenceDiagram\nparticipant A\nparticipant B\nA->>+B: go\nB->>B: self call\nB-->>-A: back", 455)]
    // Without a bar it starts at the lifeline's 1 px half width, so it still reaches 1 px past the box (13.0.0: 451).
    [InlineData("sequenceDiagram\nparticipant A\nparticipant B\nA->>B: hi\nB->>B: self", 451)]
    // One with a head at each end starts messageEndGap (3 px) further out.
    [InlineData("sequenceDiagram\nparticipant A\nparticipant B\nA->>B: hi\nB<<->>B: self", 454)]
    // A title wider than the drawing with its margins widens the page to its own ends (layout/layout.ts enclose).
    [InlineData("sequenceDiagram\ntitle: A label long enough that it has to wrap somewhere, or run past the box it was written for\nA->>B: x", 544)]
    public void SelfMessage_TakesMermaid13sWidth(string source, float width) =>
        Assert.Equal(width, ViewBox(Svg(source, DiagramTheme.Mermaid13)).Width);

    [Theory]
    // 13.0.0 classic without footers: diagramMarginY below the rows, which end 2 boxMargin above the lifelines' ends
    // (layout/layout.ts viewBox and enclose).
    [InlineData("", 189)]
    [InlineData(",\"diagramMarginY\":0", 179)]
    [InlineData(",\"diagramMarginY\":30", 219)]
    [InlineData(",\"diagramMarginY\":50", 259)]
    public void ClassicWithoutFooters_ClosesDiagramMarginYBelowTheRows(string margin, float height) {
        string source = "%%{init: {\"sequence\":{\"mirrorActors\":false" + margin + "}}}%%\nsequenceDiagram\nA->>B: hi\nB-->>A: back";
        Assert.Equal(height, ViewBox(Svg(source, DiagramTheme.Classic)).Height);
    }

    [GeneratedRegex("viewBox=\"[-\\d.]+ [-\\d.]+ ([\\d.]+) ([\\d.]+)\"")]
    private static partial Regex ViewBoxPattern();

    [GeneratedRegex("<path d=\"M([\\d.]+),[\\d.]+ C[\\d.]+,[\\d.]+ [\\d.]+,[\\d.]+ \\1,[\\d.]+\" fill=\"none\" stroke=\"[^\"]+\" stroke-width=\"[\\d.]+\"/>")]
    private static partial Regex LoopPattern();

    [GeneratedRegex("<text x=\"([\\d.]+)\"[^>]*text-anchor=\"(\\w+)\"[^>]*>check<")]
    private static partial Regex LabelPattern();

    /// <summary>
    /// Between two participants, 13.0.0 measures a line from the edge of a lifeline to where the arrowhead's room starts
    /// (layout/geometry.ts messageX), centres its label there and wraps a fragment's caption to it; and a note beside a participant
    /// is as wide as the participant's box (noteX).
    /// </summary>
    [Theory]
    [InlineData("sequenceDiagram\npar A label long enough that it has to wrap somewhere, or run past the box it was written for\nB->>C: x\nNote right of B: SQL\nend", 450, 436)]
    [InlineData("sequenceDiagram\nactor A as a long name of this actor\nNote left of A: Stock", 385, 262)]
    [InlineData("sequenceDiagram\nparticipant A as https://a.example/b?c=d&e=f\nNote left of A: Stock", 423, 262)]
    [InlineData("sequenceDiagram\nA->>B: wrap: A label long enough that it has to wrap somewhere, or run past the box", 450, 290)]
    public void MessageLineAndSideNote_HaveMermaid13sSize(string source, float width, float height) {
        (float drawnWidth, float drawnHeight) = ViewBox(Svg(source, DiagramTheme.Mermaid13));
        Assert.Equal((width, height), (MathF.Round(drawnWidth), MathF.Round(drawnHeight)));
    }

    /// <summary>The middle of the label in 13.0.0's drawing, right of its first lifeline at 75.</summary>
    [Theory]
    [InlineData("A->>B: x", 172)]
    [InlineData("A->B: x", 175)]
    [InlineData("A-->B: x", 173.5f)]
    [InlineData("A<<->>B: x", 175)]
    [InlineData("B->>A: x", 178)]
    public void MessageLabel_IsCentredOnItsLine(string message, float middle) {
        string svg = Svg("sequenceDiagram\nparticipant A\nparticipant B\n" + message, DiagramTheme.Mermaid13);
        Match label = MessagePattern().Match(svg);
        Assert.True(label.Success);
        Assert.Equal(middle + 50, float.Parse(label.Groups[1].Value, CultureInfo.InvariantCulture), 0.1f);
    }

    [GeneratedRegex("<text x=\"([0-9.]+)\"[^>]*>x<")]
    private static partial Regex MessagePattern();
}
