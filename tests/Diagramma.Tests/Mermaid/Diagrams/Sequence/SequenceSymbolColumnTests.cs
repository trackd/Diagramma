using Diagramma.Mermaid;
using System.Numerics;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

/// <summary>
/// Participant symbols as Mermaid 13.0.0 lays them out (diagram-sequence layout/columns.ts measureColumns, bandStack,
/// layout/layout.ts labels, layout/rows.ts lifelineOffset, render/symbols.ts): every kind takes a 150 px column, every row the
/// tallest one's height, and the redux family's symbols stand on the actorGlyphBand.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class SequenceSymbolColumnTests {
    private const string Kinds = "sequenceDiagram\nactor U as User\nparticipant P\nparticipant B@{ \"type\": \"boundary\" }\n"
        + "participant C@{ \"type\": \"control\" }\nparticipant E@{ \"type\": \"entity\" }\nparticipant D@{ \"type\": \"database\" }\n"
        + "participant L@{ \"type\": \"collections\" }\nparticipant Q@{ \"type\": \"queue\" }\nU->>P: hi\nP->>Q: go\n";

    /// <summary>13.0.0 draws the eight kinds 1650 px wide in both families: eight 150 px columns, 50 apart, 50 each side.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EveryKind_TakesAParticipantColumn(bool classic) {
        SequencePixelLayout chart = Arrange(Kinds, classic ? DiagramTheme.Classic : DiagramTheme.Default, out Vector2 size);
        Assert.All(chart.Columns, static column => Assert.Equal(150, column.Size.X));
        for (int i = 1; i < chart.Columns.Count; i++)
            Assert.Equal(200, chart.Columns[i].X - chart.Columns[i - 1].X, 1);
        Assert.Equal(1650, size.X, 1);
        // Every row is the tallest one's height: 72 on the 44 px band (44 + 6 + 16 + 6), 65 in classic.
        Assert.All(chart.Columns, column => Assert.InRange(column.Size.Y, (classic ? 65 : 72) - 0.5f, (classic ? 65 : 72) + 0.5f));
    }

    /// <summary>
    /// actorGlyphBand: every row max(65, band + 6 + name + 6) tall, so 13.0.0 draws the kinds 297, 285 and 331 px tall at 0, 30
    /// and 60, against 299 unset; 0 turns the redux family to the classic symbols, whose names hang below the row.
    /// </summary>
    [Theory]
    [InlineData(null, 72, 299)]
    [InlineData(0, 65, 297)]
    [InlineData(30, 65, 285)]
    [InlineData(60, 88, 331)]
    public void GlyphBand_SetsTheRow(int? band, float row, float height) {
        string source = band is null ? Kinds : "%%{init: {\"themeVariables\": {\"actorGlyphBand\": " + band + "}}}%%\n" + Kinds;
        SequencePixelLayout chart = Arrange(Kinds, DiagramTheme.Default with { SequenceGlyphBand = band }, out Vector2 size);
        Assert.All(chart.Columns, column => Assert.InRange(column.Size.Y, row - 0.5f, row + 0.5f));
        Assert.InRange(size.Y, height - 1.5f, height + 1.5f);
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.InRange(scene.GetSize().Height, height - 2, height + 2);
    }

    /// <summary>The theme reads actorGlyphBand into the layout, and leaves it unset otherwise (null keeps the family's own).</summary>
    [Fact]
    public void GlyphBand_IsReadFromThemeVariables() {
        Assert.Equal(30, ThemeVariables.ModernLight(new Dictionary<string, string> { ["actorGlyphBand"] = "30" }).SequenceGlyphBand);
        Assert.Equal(0, ThemeVariables.Calculate("default", new Dictionary<string, string> { ["actorGlyphBand"] = "0px" })!.SequenceGlyphBand);
        Assert.Null(DiagramTheme.Default.SequenceGlyphBand);
        Assert.Null(DiagramTheme.Classic.SequenceGlyphBand);
    }

    /// <summary>
    /// Classic, no footers, a box: 13.0.0 ends the drawing boxMargin.y and diagramMarginY below its last row, or where the lifelines
    /// end (2 boxMargin below it) when that is lower, so an authored 30 makes it 45 px taller than 0 (472 and 517 px; the box
    /// reaches 5 px above a top margin of 0).
    /// </summary>
    [Fact]
    public void BoxedDrawingWithoutFooters_EndsBoxMarginAndTheMarginBelowItsRows() {
        const string body = "sequenceDiagram\nbox Aqua Group\nparticipant A\nparticipant B\nend\nparticipant C\nA->>+B: hi\nloop every\nB->>C: go\nend\n"
            + "Note right of C: side\nNote over A,B: spanning\nC->>C: self\nB-->>-A: done\n";
        int Height(int margin) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "%%{init: {\"sequence\": {\"diagramMarginY\": " + margin + ", \"mirrorActors\": false}}}%%\n" + body,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic })).GetSize().Height;
        Assert.InRange(Height(30) - Height(0), 44, 46);
    }

    private static SequencePixelLayout Arrange(string source, DiagramTheme theme, out Vector2 size) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out _, out size,
            out SequencePixelLayout chart));
        Assert.Empty(document.Diagnostics.ToArray());
        return chart;
    }
}
