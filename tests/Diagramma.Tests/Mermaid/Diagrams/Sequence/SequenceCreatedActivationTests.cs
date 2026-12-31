using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

public sealed class SequenceCreatedActivationTests {
    [Theory]
    [InlineData("actor", false)]
    [InlineData("actor", true)]
    [InlineData("boundary", false)]
    [InlineData("boundary", true)]
    [InlineData("control", false)]
    [InlineData("control", true)]
    [InlineData("entity", false)]
    [InlineData("entity", true)]
    public void CreatedFigure_ActivationStartsBelowItsName(string shape, bool modern) {
        string declaration = shape == "actor" ? "actor B" : "participant B@{\"type\":\"" + shape + "\"}";
        string source = "sequenceDiagram\nparticipant A\ncreate " + declaration + " as Created participant\nA->>B: Start\nactivate B\nB-->>A: Ready\ndeactivate B";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }, null, out PixelSceneBuilder? scene, out _, out SequencePixelLayout? layout));
        SequencePixelLayout.Bar bar = Assert.Single(layout.Bars);
        // The name's last line, which a classic theme's 16 px name may wrap to under the host's automatic wrap.
        string last = layout.Columns[1].Text.Lines[^1].Text;
        GeometryLabel name = scene.Labels.Where(label => label.Value == last).OrderBy(label => label.Y).First();
        Assert.True(bar.Top >= name.Y + (name.LineHeight / 2) + 2,
            $"Activation top {bar.Top}; name center {name.Y}, line height {name.LineHeight}; header bottom {layout.Columns[1].Top}.");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("sequenceDiagram\nA-xB: cross", "├──────────✕")]
    [InlineData("sequenceDiagram\nA-)B: async", "├──────────)")]
    [InlineData("sequenceDiagram\nA<<->>B: bi", "├◀─────────▶")]
    [InlineData("sequenceDiagram\nA ()->>() B: c", "●─────────▶●")]
    [InlineData("sequenceDiagram\nA->>B: x\nrect rgb(0,0,0)\nB->>A: y\nend", "◀──────────┤")]
    [InlineData("sequenceDiagram\nbox Aqua G\nparticipant A\nparticipant B\nend\nA->>B: x", "│        G         │")]
    public void Text_DrawsWhatMermaid13sTextDraws(string source, string row) {
        // Cross, async, bidirectional and central ends, rect and box: text refused them (NotRendered).
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        TextScene scene = Assert.IsType<TextScene>(OrNull.ArrangeText(document));
        Assert.False(document.HasErrors);
        Assert.Contains(row, scene.ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }

    [Fact]
    public void Text_DrawsACreatedHeaderAndADestroyedFooterAtTheirMessages() {
        const string source = "sequenceDiagram\nA->>B: x\ncreate participant C\nB->>C: hi\ndestroy B\nB->>A: z";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string text = Assert.IsType<TextScene>(OrNull.ArrangeText(document)).ToText(CellCharset.Unicode);
        Assert.False(document.HasErrors);
        string[] lines = text.Split('\n');
        // C's header stands on the row of the message that creates it; B's footer on the row of the message after destroy B.
        Assert.Contains(lines, line => line.Contains("├───────▶│ C │", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("◀────────│ B │", StringComparison.Ordinal));
        // B has no footer below: its box is written twice (header and where it ends), C's twice, A's twice.
        Assert.Equal(2, lines.Count(line => line.Contains("│ B │", StringComparison.Ordinal)));
        Assert.Equal(2, lines.Count(line => line.Contains("│ C │", StringComparison.Ordinal)));
    }

    [Fact]
    public void Text_BoxesAnActorsNameCreatedOrNot() {
        // Mermaid 13's text draws an actor as its name in a rounded box, where the SVG draws the figure.
        const string source = "sequenceDiagram\nA->>B: x\ncreate actor D as Donald\nB->>D: hi\nactor E\nE->>A: y";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string[] lines = Assert.IsType<TextScene>(OrNull.ArrangeText(document)).ToText(CellCharset.Unicode).Split('\n');
        Assert.Contains(lines, line => line.Contains("├────────▶│Donald│", StringComparison.Ordinal));
        // E's header, Donald's at its creation, and the footer row with both.
        Assert.Equal(3, lines.Count(line => line.Contains("╭──────╮", StringComparison.Ordinal)));
        Assert.DoesNotContain(lines, line => line.Contains('○'));
    }

    [Theory]
    // sequenceDiagram.md#22: a note right of the last column; alias-boundaries#metadata-plain: a header wider than 20 cells.
    // Both were refused at every width (DrawingTooLarge); Mermaid 13's text draws them.
    [InlineData("sequenceDiagram\nparticipant John\nNote right of John: Text in note", "│Text in note│")]
    [InlineData("sequenceDiagram\nparticipant target as Value @{type:actor}\nclient->>target: Read", "│Value @{type:actor}│")]
    public void Text_DrawsARightNoteAndAWideHeaderWhole(string source, string row) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        string text = Assert.IsType<TextScene>(OrNull.ArrangeText(document)).ToText(CellCharset.Unicode);
        Assert.Contains(row, text, StringComparison.Ordinal);
    }

    // The second fragment's label over the column, below the destroyed participant, drew its lifeline on.
    [Fact]
    public void DestroyedLifeline_StaysEnded_BelowAFragmentsLabel() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "sequenceDiagram\nparticipant A\ncreate participant N\nA->>N: Start\nA->>C: Next\ndestroy N\nN-xC: Done\nalt Several words over the middle column\n  A->>C: More\nend\nalt And as many below it here\n  A->>C: More\nend\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] lines = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants("{http://www.w3.org/2000/svg}line").ToArray();
        XElement[] columns = lines.Where(line => (string?)line.Attribute("x1") == (string?)line.Attribute("x2") && (string?)line.Attribute("stroke-width") == "2").ToArray();
        Assert.All(columns, line => Assert.True((double)line.Attribute("y2")! > (double)line.Attribute("y1")!));
        Assert.Equal(3, columns.Select(line => (string?)line.Attribute("x1")).Distinct().Count());
        Assert.Single(columns.GroupBy(line => (string?)line.Attribute("x1")).ElementAt(1));
    }

    [Theory]
    [InlineData("N-xA: Done", -1)]
    [InlineData("N-xC: Done", 1)]
    public void NumberOfADestroyedSender_StandsBesideItsBox(string message, int side) {
        using var context = new MermaidParserContext();
        Assert.True(SequencePixelLayout.Arrange(context.ParseReused(
            $"sequenceDiagram\nautonumber\nparticipant A\ncreate participant N as Name\nA->>N: Start\nA->>C: Next\ndestroy N\n{message}\n"),
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? scene, out _, out _));
        GeometryLabel name = scene.Labels.Where(label => label.Value == "Name").MaxBy(label => label.Y);
        GeometryLabel number = Assert.Single(scene.Labels, label => label.Value == "3");
        Assert.Equal(name.Y, number.Y, 1f);
        Assert.Equal(75 + 12, side * (number.X - name.X), 1f);
    }
}
