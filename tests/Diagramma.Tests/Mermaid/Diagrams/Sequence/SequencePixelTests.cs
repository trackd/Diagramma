using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Sequence;

[Collection(SerialImaging.Name)]
public sealed class SequencePixelTests {
    private static readonly Dictionary<string, string> s_samples = new() {
        ["basic"] = "sequenceDiagram\nautonumber\nactor User\nparticipant API\nparticipant DB as Orders database\nUser->>+API: Place order\nNote over User,API: Request in progress\nAPI->>+DB: Insert rows\nDB-->>-API: ok\nAPI->>API: Validate totals\nalt in stock\nAPI-->>-User: Confirmed\nelse sold out\nAPI--xUser: Rejected\nloop every minute\nAPI-)DB: Poll\nend\nend\nNote right of DB: Nightly backup",
        ["boxes"] = "sequenceDiagram\ntitle Checkout\nbox rgba(80,120,220,0.2) Front end\nparticipant U as Blåbär\nparticipant W as Web\nend\nbox Back end\nparticipant S as Service\nend\nU->>W: Click\nactivate W\nactivate W\nW->>S: Start\nrect rgb(40,60,40)\ncreate participant J as Job\nS->>J: spawn\nJ<<->>S: negotiate\ndestroy J\nJ->>S: done\nend\ndeactivate W\nW->>W: render\ndeactivate W\nNote left of U: waits\npar one\nS->>U: push a longer message across everything\nand two\nS-->>W: reload\nend",
        ["wide"] = "sequenceDiagram\nA->>B: a message that is considerably longer than the boxes it runs between\nB->>B: and a self message that is long as well\nC->>A: from far away\nNote over B: a note over one participant that is wide\nNote left of B: left\nNote right of A: right",
        ["nested"] = "sequenceDiagram\nloop a\nopt b\ncritical c\nA->>B: deep\noption d\nB-->>A: up\nend\nend\nbreak e\nA->>A: stop\nend\nend",
        ["empty-blocks"] = "sequenceDiagram\nparticipant A\nparticipant B\nloop nothing\nend\nA->>B:\nactivate A",
        ["one"] = "sequenceDiagram\nparticipant Solo\nNote over Solo: alone\nloop a label that is wider than the only participant\nSolo->>Solo: x\nend",
    };

    public static TheoryData<string> Names() => [.. s_samples.Keys];

    [Theory]
    [InlineData("loop Retry\nend", "Retry")]
    [InlineData("alt Successful\nelse Failed\nend", "Successful", "Failed")]
    [InlineData("rect rgb(200, 220, 240)\nend")]
    public void FramesWithoutParticipants_KeepTheirLabelsAndFiniteGeometry(string body, params string[] labels) {
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("sequenceDiagram\n" + body);
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.DoesNotContain(scene.Parts, part => part.Kind is ScenePartKind.Node or ScenePartKind.Edge);
            var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
            string text = string.Join(' ', svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
            foreach (string label in labels)
                // Mermaid 13 breaks a caption in an empty fragment at labelBoxWidth, inside its word (layout/rows.ts titleOf).
                Assert.Contains(label, text.Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);
            (int Width, int Height) size = scene.GetSize();
            Assert.InRange(size.Width, 1, 2000);
            Assert.InRange(size.Height, 1, 2000);
            Assert.DoesNotContain("Infinity", svg.ToString(), StringComparison.Ordinal);
            Assert.DoesNotContain("NaN", svg.ToString(), StringComparison.Ordinal);
            var raster = new RgbaRaster();
            scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
            Assert.Equal(size, (raster.Width, raster.Height));
        }
    }

    [Fact]
    public void Mermaid13_LifelinesStayContinuousBehindNotesAndUseActorBorder() {
        const string source = "sequenceDiagram\nparticipant A\nparticipant B\nA->>B: Hello\nNote over A,B: Waiting\nB->>A: Done";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default with { ActorStroke = 0xff0000 } }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { LineWidth = 1 }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement[] lifelines = svg.Descendants(ns + "line").Where(line => (string?)line.Attribute("stroke-width") == "1.6"
            && line.Attribute("x1")?.Value == line.Attribute("x2")?.Value).ToArray();
        Assert.Equal(2, lifelines.Length);
        Assert.All(lifelines, line => Assert.Equal("#ff0000", (string?)line.Attribute("stroke")));
    }

    [Fact]
    public void Mermaid13_ParticipantBoxesUseReferenceMinimumSize() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nparticipant A\nparticipant B\nA->>B: Hello");
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out _, out _, out SequencePixelLayout chart));
        Assert.All(chart.Columns, column => {
            // Mermaid's actor `width` (150) and, at least, its `height` (65).
            Assert.Equal(150, column.Size.X, 2);
            Assert.True(column.Size.Y >= 65, $"header height {column.Size.Y}");
        });
        SequencePixelLayout.Item message = Assert.Single(chart.Items);
        // The message runs below the headers, past Mermaid's `boxMargin` (10).
        Assert.True(message.Y > chart.Columns[0].Top + 10, $"message at {message.Y}, headers end at {chart.Columns[0].Top}");
    }

    [Fact]
    public void Mermaid13_MessageRowsAndMixedHeadersFollowReferenceSpacing() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nactor A\nparticipant B\nA->>B: Hello\nB->>A: Reply");
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out _, out _, out SequencePixelLayout chart));
        Assert.Equal(chart.Columns[0].Size.Y, chart.Columns[1].Size.Y, 2);
        Assert.True(chart.Columns[0].Size.Y >= 65, $"header height {chart.Columns[0].Size.Y}");
        Assert.True(chart.Items[0].Y > chart.Columns[0].Top + 10, "the first message runs below the headers");
        // The second row is one message (its label line and Mermaid's `boxMargin`) further down.
        Assert.True(chart.Items[1].Y - chart.Items[0].Y > chart.Items[0].Text!.Size.Y + 10, $"rows at {chart.Items[0].Y} and {chart.Items[1].Y}");
    }

    [Theory]
    [InlineData(true, 50)]
    [InlineData(false, 50)]
    // Mermaid 13's `actorMargin` 50 in every theme (diagram-sequence layout/metrics.ts).
    public void ParticipantColumns_UseMermaidSpacingInEveryTheme(bool modern, float gap) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nparticipant A\nparticipant B\nA->>B: hi");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out _, out _, out SequencePixelLayout chart));
        Assert.Equal(gap, chart.Columns[1].X - chart.Columns[0].X - ((chart.Columns[0].Size.X + chart.Columns[1].Size.X) / 2), 2);
    }

    [Fact]
    public void Mermaid13_SequenceGeometryHonorsSourceDimensionsAndDirectivePrecedence() {
        const string source = "---\nconfig:\n  sequence:\n    width: 180\n    height: 80\n    actorMargin: 35\n    wrapPadding: 15\n---\n"
            + "%%{init: {'sequence': {'width': 220}}}%%\nsequenceDiagram\nparticipant A\nparticipant B\nA->>B: hi";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default },
            null, out _, out _, out SequencePixelLayout chart));
        Assert.All(chart.Columns, column => Assert.Equal(new Vector2(220, 80), column.Size));
        Assert.Equal(255, chart.Columns[1].X - chart.Columns[0].X, 2);
    }

    [Fact]
    public void Mermaid13_SequenceWidthAndPaddingControlWrappedAliases() {
        const string source = "%%{init: {'sequence': {'width': 100, 'wrapPadding': 20}}}%%\n"
            + "sequenceDiagram\nparticipant A as wrap: one two three four five\nA->>A: hi";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default },
            null, out _, out _, out SequencePixelLayout chart));
        Assert.True(chart.Columns[0].Text.Lines.Count > 1);
        Assert.All(chart.Columns[0].Text.Lines.ToArray(), line => Assert.True(line.Width <= 60));
    }

    [Fact]
    public void Mermaid13_WrappedParticipantsUseTheirWidthAndCompactLineSpacing() {
        const string source = "%%{init: {'theme': 'neutral', 'sequence': {'wrap': true, 'mirrorActors': false}}}%%\nsequenceDiagram\n"
            + "actor Client as wrap: External client application\nparticipant Worker as Background worker\nparticipant API as nowrap: Public API gateway";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
        Assert.True(SequencePixelLayout.Arrange(document, options,
            null, out PixelSceneBuilder scene, out _, out SequencePixelLayout chart));
        Assert.Equal(["External client", "application"], chart.Columns[0].Text.Lines.ToArray().Select(line => line.Text));
        Assert.Equal(["Background", "worker"], chart.Columns[1].Text.Lines.ToArray().Select(line => line.Text));
        Assert.Equal("Public API gateway", Assert.Single(chart.Columns[2].Text.Lines.ToArray()).Text);
        GeometryLabel first = Assert.Single(scene.Labels, label => label.Value == "Background");
        GeometryLabel second = Assert.Single(scene.Labels, label => label.Value == "worker");
        // Compact: the wrapped lines sit closer than 1.2 em apart, and do not overlap.
        Assert.InRange(second.Y - first.Y, first.FontSize, first.FontSize * 1.2f);

        // A classic host theme wraps the same names: one layout in every theme.
        MermaidDocument classic = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(classic, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic },
            null, out _, out _, out SequencePixelLayout classicChart));
        Assert.Equal(["Background", "worker"], classicChart.Columns[1].Text.Lines.ToArray().Select(line => line.Text));
    }

    [Fact]
    public void Mermaid13_ClassicActorGlyphDoesNotExpandParticipantRow() {
        const string prefix = "%%{init: {'theme': 'dark', 'sequence': {'wrap': true, 'mirrorActors': false}}}%%\nsequenceDiagram\n";
        using var context = new MermaidParserContext();
        float Position(string kind) {
            MermaidDocument document = context.ParseReused(prefix + $"{kind} A as External client application\nparticipant B\nA->>B: Hello");
            LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
            Assert.True(SequencePixelLayout.Arrange(document, options, null, out _, out _, out SequencePixelLayout chart));
            return Assert.Single(chart.Items).Y;
        }
        Assert.Equal(Position("participant"), Position("actor"), 2);
    }

    [Fact]
    public void Mermaid13_ClassicSequenceKeepsReferenceMessageAndFragmentSpacing() {
        const string source = "%%{init: {'theme': 'neutral', 'sequence': {'wrap': true, 'mirrorActors': false}}}%%\n"
            + "sequenceDiagram\ntitle Request validation\nautonumber\n"
            + "actor Client as wrap: External client application\nparticipant API as nowrap: Public API gateway\n"
            + "box rgb(245,245,255) Storage\nparticipant Worker as Background worker\nparticipant DB as Primary database\nend\n"
            + "Client->>API: wrap: Submit a request with several identifying fields\nalt request is valid\n"
            + "API->>Worker: Validate and persist the submitted record\nWorker-->>DB: Store the normalized record\n"
            + "DB-->>Worker: Return the assigned record identifier\nWorker-->>API: Complete processing\n"
            + "else request is invalid\nAPI-->>Client: nowrap: Return a detailed validation error\nend\n"
            + "Note over Client,DB: wrap: The response includes the record status and the next action";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder scene, out Vector2 size, out SequencePixelLayout chart));
        float[] lines = [.. chart.Items.Where(item => item.Kind == SequencePixelLayout.ItemKind.Message).Select(item => item.Y)];
        Assert.Equal(6, lines.Length);
        Geometry.Increasing(lines, 20);
        // Entering the `alt` and crossing `else` each add a fragment header to the plain message step.
        float plain = lines[2] - lines[1];
        Assert.True(lines[1] - lines[0] > plain, "the alt header adds room");
        Assert.True(lines[5] - lines[4] > plain, "the else separator adds room");
        // The closing note fits below the last message.
        Assert.True(size.Y > lines[5] + 40, $"height {size.Y} after the last message at {lines[5]}");
        // The actor's lifeline starts 15 below a participant's, under its wrapped label of 1.15 em lines, as Mermaid 13's does.
        // 13.0.0 starts it at 158.4 below the 40 px title band and the box label.
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokeLine
            && MathF.Abs(command.A.X - chart.Columns[0].X) < 0.01f
            && MathF.Abs(command.A.Y - 158.4f) < 0.01f);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("'100px'")]
    [InlineData("{}")]
    public void Mermaid13_InvalidSequenceGeometryReportsWarningAndUsesDefault(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'sequence': {{'width': {value}}}}}}}%%\nsequenceDiagram\nparticipant A");
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default },
            null, out _, out _, out SequencePixelLayout chart));
        Assert.Equal(150, chart.Columns[0].Size.X);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void SequenceGeometry_ReportsUnsupportedInCells() {
        const string source = "%%{init: {'sequence': {'width': 220}}}%%\nsequenceDiagram\nparticipant A\nA->>A: hi";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequenceTextLayout.Arrange(document, 80, out _));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Mermaid13_WrappedNoteAcrossParticipantsUsesTheirSpanAndKeepsExplicitBreaks() {
        const string source = "sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\n"
            + "Note over A,C: wrap: The response includes the record status and the next action<br/>Second line";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, WrapWidth = 80 },
            null, out _, out _, out SequencePixelLayout chart));
        SequencePixelLayout.Item note = Assert.Single(chart.Items);
        Assert.Equal(["The response includes the record status and the next action", "Second line"], note.Text!.Lines.ToArray().Select(line => line.Text));
        Assert.Equal(chart.Columns[2].X - chart.Columns[0].X + 50, note.Max.X - note.Min.X, 2);
    }

    [Fact]
    public void Mermaid13_NoWrapNoteAcrossParticipantsKeepsExplicitBreaks() {
        const string source = "sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\n"
            + "Note over A,B: nowrap: One two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen<br/>Second line";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, WrapWidth = 30 },
            null, out _, out _, out SequencePixelLayout chart));
        SequencePixelLayout.Item note = Assert.Single(chart.Items);
        Assert.Equal(["One two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen", "Second line"],
            note.Text!.Lines.ToArray().Select(line => line.Text));
        Assert.Equal(chart.Columns[1].X - chart.Columns[0].X + 50, note.Max.X - note.Min.X, 2);
        Assert.True(note.Text.Size.X > note.Max.X - note.Min.X);
        // The unwrapped first line pushes A and B further apart than the default actor `width` plus `actorMargin` (150 + 50).
        Assert.True(chart.Columns[1].X - chart.Columns[0].X > 150 + 50 + 1, $"gap {chart.Columns[1].X - chart.Columns[0].X}");
    }

    [Theory]
    [InlineData("over", 0, "wrap")]
    [InlineData("right of", 1, "wrap")]
    [InlineData("left of", -1, "wrap")]
    [InlineData("over", 0, "nowrap")]
    [InlineData("right of", 1, "nowrap")]
    [InlineData("left of", -1, "nowrap")]
    public void Mermaid13_SingleParticipantNotesUseReferenceWidthAndPlacement(string placement, int side, string wrap) {
        string text = wrap == "wrap" ? "A note with several words that need wrapping" : "A brief note";
        string source = $"sequenceDiagram\nparticipant A\nNote {placement} A: {wrap}: {text}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default },
            null, out _, out _, out SequencePixelLayout chart));
        SequencePixelLayout.Item note = Assert.Single(chart.Items);
        Assert.Equal(150, note.Max.X - note.Min.X, 2);
        Assert.Equal(wrap == "wrap", note.Text!.Lines.Count > 1);
        float center = chart.Columns[0].X;
        if (side > 0)
            Assert.Equal(center + 25, note.Min.X, 2);
        else if (side < 0)
            Assert.Equal(center - 25, note.Max.X, 2);
        else
            Assert.Equal(center, (note.Min.X + note.Max.X) / 2, 2);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public void Mermaid13_NoteTextUsesCompactScaledLinesAndFitsItsBox(float fontSize) {
        const string source = "sequenceDiagram\nparticipant A\nNote right of A: wrap: A note to the right of a participant with several words";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = new LabelFont { Size = fontSize }, Padding = fontSize * 0.625f };
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out PixelSceneBuilder scene, out _, out SequencePixelLayout chart));
        SequencePixelLayout.Item note = Assert.Single(chart.Items);
        Assert.Equal(["A note to the right of", "a participant with", "several words"], note.Text!.Lines.ToArray().Select(line => line.Text));
        float lineHeight = fontSize * 0.875f * 1.15f;
        Assert.Equal((lineHeight * 3) + (options.Padding * 2), note.Max.Y - note.Min.Y, 2);
        GeometryLabel[] lines = [.. scene.Labels.Where(label => label.Value is "A note to the right of" or "a participant with" or "several words")];
        Assert.Equal(3, lines.Length);
        Assert.All(lines, label => Assert.Equal(fontSize * 0.875f, label.FontSize, 2));
        Assert.Equal(lineHeight, lines[1].Y - lines[0].Y, 2);
        Assert.True(lines[0].Y > note.Min.Y && lines[^1].Y < note.Max.Y);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("dark")]
    [InlineData("base")]
    public void Mermaid13_SourceThemesUseHostFontForNotesAndParticipants(string theme) {
        string source = $"%%{{init: {{'theme': '{theme}', 'sequence': {{'mirrorActors': false}}}}}}%%\n"
            + "sequenceDiagram\nparticipant A as Example\nNote over A: first<br/>second";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement[] texts = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(ns + "text")];
        foreach (string value in new[] { "Example", "first", "second" })
            Assert.Equal(theme == "base" ? "16" : "14", Assert.Single(texts, text => text.Value == value).Attribute("font-size")!.Value);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("dark")]
    [InlineData("base")]
    public void Mermaid13_SourceThemesKeepReferenceSequenceSideMargins(string theme) {
        string source = $"%%{{init: {{'theme': '{theme}'}}}}%%\nsequenceDiagram\nparticipant A\nparticipant B\nA->>B: Hello";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal("450", root.Attribute("width")!.Value);
    }

    [Fact]
    public void Mermaid13_UnmirroredDiagramUsesReferenceCanvasHeight() {
        const string source = "---\nconfig:\n  sequence:\n    width: 220\n    height: 80\n    actorMargin: 35\n    wrapPadding: 15\n    wrap: true\n    mirrorActors: false\n---\n"
            + "sequenceDiagram\nparticipant A as A long participant name that wraps\nparticipant B\n"
            + "A->>B: Hello\nNote over A,B: An explanatory note spanning both participants";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal((575, 243), scene.GetSize());
    }

    [Fact]
    public void Mermaid13_UnmirroredSmallFontKeepsLifelinesInsideCanvas() {
        const string source = "%%{init: {'sequence': {'mirrorActors': false}}}%%\nsequenceDiagram\nparticipant A\nA->>A: Hi";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = new LabelFont { Size = 1 } };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        float bottom = scene.GetSize().Height;
        XElement lifeline = Assert.Single(root.Descendants(ns + "line"), line => (string?)line.Attribute("stroke-width") == "2");
        Assert.True(float.Parse(lifeline.Attribute("y2")!.Value, CultureInfo.InvariantCulture) < bottom);
    }

    [Fact]
    public void Mermaid13_FirstNoteHasOneGapBelowParticipants() {
        const string source = "%%{init: {'sequence': {'mirrorActors': false}}}%%\nsequenceDiagram\nparticipant A\nNote over A: first\nNote over A: second";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default },
            null, out _, out _, out SequencePixelLayout chart));
        float bottom = chart.Columns[0].HeadY + (chart.Columns[0].Size.Y / 2);
        Assert.Equal(10, chart.Items[0].Min.Y - bottom, 2);
        Assert.Equal(10, chart.Items[1].Min.Y - chart.Items[0].Max.Y, 2);
    }

    [Fact]
    public void Mermaid13_AlignsActorAndParticipantHeadersAtTop() {
        const string source = "%%{init: {'theme': 'dark'}}%%\nsequenceDiagram\nactor A\nparticipant B\nA->>B: Hello";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out _, out _, out SequencePixelLayout chart));
        Assert.Equal(chart.Columns[0].HeadY - (chart.Columns[0].Size.Y / 2),
            chart.Columns[1].HeadY - (chart.Columns[1].Size.Y / 2), 2);
    }

    [Fact]
    public void Mermaid13_DefaultPaletteUsesCompactParticipantText() {
        const string source = "sequenceDiagram\nparticipant A as Example";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement text = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()))
            .Descendants(ns + "text").First(element => element.Value == "Example");
        Assert.Equal("14", text.Attribute("font-size")!.Value);
    }

    [Theory]
    [InlineData("", 14f, 16.1f)]
    [InlineData("%%{init: {'theme': 'dark'}}%%\n", 14f, 16.1f)]
    public void Mermaid13_MessageTextUsesThemeFontAndLineSpacing(string config, float fontSize, float lineHeight) {
        string source = config + "sequenceDiagram\nparticipant A\nparticipant B\nA->>B: first<br/>second";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
        Assert.True(SequencePixelLayout.Arrange(document, options, null, out _, out _, out SequencePixelLayout chart));
        PixelText text = Assert.IsType<PixelText>(Assert.Single(chart.Items).Text);
        Assert.Equal(lineHeight * 2, text.Size.Y, 2);
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement line = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()))
            .Descendants(ns + "text").First(element => element.Value == "first");
        Assert.Equal(fontSize.ToString(CultureInfo.InvariantCulture), line.Attribute("font-size")!.Value);
    }

    [Fact]
    public void Mermaid13_WrappedMessagesUseAvailableParticipantSpan() {
        const string source = "%%{init: {'sequence': {'wrap': true}}}%%\nsequenceDiagram\n"
            + "participant A\nparticipant B\nparticipant C\n"
            + "A->>B: Submit a request with several identifying fields\n"
            + "A->>C: Submit a request with several identifying fields\n"
            + "A->>A: Submit a request with several identifying fields";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, WrapWidth = 500 },
            null, out _, out _, out SequencePixelLayout chart));
        Assert.True(chart.Items[0].Text!.Lines.Count > 1);
        Assert.Single(chart.Items[1].Text!.Lines.ToArray());
        Assert.True(chart.Items[2].Text!.Lines.Count > 1);
        Assert.Contains(chart.Items[2].Text!.Lines.ToArray(), line => line.Text.Contains("several", StringComparison.Ordinal));
    }

    [Fact]
    public void Mermaid13_NoWrapMessageExpandsParticipantSpacing() {
        const string source = "%%{init: {'sequence': {'wrap': true}}}%%\nsequenceDiagram\n"
            + "participant A\nparticipant B\nA->>B: nowrap: Submit a request with several identifying fields";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, WrapWidth = 500 },
            null, out _, out _, out SequencePixelLayout chart));
        Assert.Single(Assert.Single(chart.Items).Text!.Lines.ToArray());
        Assert.Equal(chart.Items[0].Text!.Size.X + 70, chart.Columns[1].X - chart.Columns[0].X, 2);
    }

    [Fact]
    public void Mermaid13_GroupEntryAndExitUseReferenceMargins() {
        const string source = "sequenceDiagram\nparticipant A\nbox Group\nparticipant B\nend\nparticipant C\nA->>C: Hi";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default },
            null, out _, out _, out SequencePixelLayout chart));
        Assert.Equal(205, chart.Columns[1].X - chart.Columns[0].X, 2);
        Assert.Equal(215, chart.Columns[2].X - chart.Columns[1].X, 2);
    }

    [Theory]
    // Mermaid 13 stands the box boxMargin.y/2 above where the participants would start without it (layout/layout.ts
    // boxLayoutsOf): 5 px into the drawing, 3 above the host margin.
    [InlineData(true, 25f, -3f)]
    [InlineData(false, 25f, -3f)]
    public void ParticipantGroup_UsesMermaidFramePaddingInEveryTheme(bool modern, float padding, float topOffset) {
        const string source = "sequenceDiagram\nbox Group\nparticipant A\nparticipant B\nend\nA->>B: Hi";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        int group = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Group);
        int first = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Id == "A");
        int last = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Id == "B");
        (Vector2 min, Vector2 max) = scene.PartBounds(group);
        Assert.Equal(padding, scene.PartBounds(first).Min.X - min.X, 2);
        Assert.Equal(padding, max.X - scene.PartBounds(last).Max.X, 2);
        Assert.Equal(((LayoutSettings)options).Margin + topOffset, min.Y, 2);
        (int width, _) = scene.GetSize();
        Assert.True(min.X > 0 && max.X < width);
    }

    [Fact]
    public void Mermaid13_ParticipantGroupFitsWithSmallHostMarginAndFont() {
        const string source = "sequenceDiagram\nbox Group\nparticipant A\nend\nA->>A: Hi";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Margin = 8, Font = new LabelFont { Size = 1 } };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        int group = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Group);
        (Vector2 min, Vector2 max) = scene.PartBounds(group);
        (int width, _) = scene.GetSize();
        Assert.True(min.X >= 0.299f && max.X <= width - 0.299f, $"Group spans {min.X} to {max.X} in width {width}.");
    }

    [Fact]
    public void Mermaid13_LongNonAdjacentMessageDoesNotWidenColumnGaps() {
        const string source = "sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\nA->>C: nowrap: This long message spans several participants and stays on one line";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default },
            null, out _, out _, out SequencePixelLayout chart));
        Assert.Equal(200, chart.Columns[1].X - chart.Columns[0].X, 2);
        Assert.Equal(200, chart.Columns[2].X - chart.Columns[1].X, 2);
    }

    [Fact]
    public void Mermaid13_WrappedMessageRespectsHostWidthLimit() {
        const string source = "%%{init: {'sequence': {'wrap': true}}}%%\nsequenceDiagram\n"
            + "participant A\nparticipant B\nparticipant C\nA->>C: Submit a request with several identifying fields";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, WrapWidth = 90 },
            null, out _, out _, out SequencePixelLayout chart));
        Assert.True(Assert.Single(chart.Items).Text!.Lines.Count > 1);
    }

    [Fact]
    public void Mermaid13_SequenceSignalColorsApplyToMessagesAndBadges() {
        const string body = "sequenceDiagram\nautonumber\nparticipant A\nparticipant B\nA->>B: Hello\nA->>A: Self";
        const string init = "%%{init: {'theme': 'default', 'themeVariables': {'signalColor': '#123456', 'signalTextColor': '#456789', 'sequenceNumberColor': '#abcdef'}}}%%\n";
        DiagramTheme theme = DiagramTheme.Default with { SequenceSignal = 0x123456, SequenceSignalText = 0x456789, SequenceNumber = 0xabcdef };
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Check(init + body, options);
        Check(body, options with { Theme = theme });
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange(body, options with { DefaultTheme = theme with { SequenceSignal = -1 } }));

        static void Check(string source, PixelLayoutOptions options) {
            XNamespace ns = "http://www.w3.org/2000/svg";
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions())).Root!;
            Assert.Contains(root.Descendants(ns + "line"), element => (string?)element.Attribute("stroke") == "#123456");
            Assert.Contains(root.Descendants(ns + "polygon"), element => (string?)element.Attribute("fill") == "#123456");
            Assert.Contains(root.Descendants(ns + "circle"), element => (string?)element.Attribute("fill") == "#123456");
            foreach (string text in new[] { "Hello", "Self" })
                Assert.Equal("#456789", (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == text).Attribute("fill"));
            foreach (string text in new[] { "1", "2" })
                Assert.Equal("#abcdef", (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == text).Attribute("fill"));
        }

    }

    [Theory]
    [InlineData("->>")]
    [InlineData("-->>")]
    [InlineData("<<->>")]
    public void Mermaid13_SelfMessageUsesCurvedHittableRoute(string arrow) {
        string source = $"sequenceDiagram\nparticipant A\nA{arrow}A: self";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default },
            null, out PixelSceneBuilder builder, out Vector2 size, out SequencePixelLayout chart));
        SequencePixelLayout.Item item = Assert.Single(chart.Items);
        (Vector2 from, Vector2 to) = chart.Ends(item);
        Assert.Equal(20, to.Y - from.Y, 2);
        PixelScene scene = builder.Build(size.X, size.Y);
        int edge = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Kind == ScenePartKind.Edge);
        Assert.Equal(edge, scene.HitTest(new Vector2(from.X + 45, (from.Y + to.Y) / 2)));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(ns + "path"), path => ((string?)path.Attribute("d"))?.Contains('C') == true);
    }

    [Fact]
    public void Mermaid13_DarkThemeUsesReferenceSignalColors() {
        const string source = "---\nconfig:\n  theme: dark\n---\nsequenceDiagram\nA->>B: Hello";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(svg).Root!;
        Assert.Contains(root.Descendants(ns + "line"), element => (string?)element.Attribute("stroke") == "#ffffff");
        Assert.DoesNotContain(root.Descendants(ns + "line"), element => (string?)element.Attribute("stroke") == "#e8e9f7");
        Assert.Equal("#e8e9f7", (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == "Hello").Attribute("fill"));
    }

    [Fact]
    public void Mermaid13_SequenceFragmentAndLifelineColorsRespectSourceAndHost() {
        const string body = "sequenceDiagram\nparticipant A\nparticipant B\nalt success\nA->>B: Hello\nelse retry\nB->>A: Again\nend";
        const string init = "%%{init: {'theme': 'default', 'themeVariables': {'actorLineColor': '#112233', 'labelBoxBorderColor': '#223344', "
            + "'labelBoxBkgColor': '#334455', 'labelTextColor': '#445566', 'loopTextColor': '#556677'}}}%%\n";
        DiagramTheme theme = DiagramTheme.Default with {
            SequenceActorLine = 0x112233,
            SequenceFragmentBorder = 0x223344,
            SequenceFragmentFill = 0x334455,
            SequenceFragmentLabel = 0x445566,
            SequenceFragmentText = 0x556677
        };
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Check(init + body, options);
        Check(body, options with { Theme = theme });

        static void Check(string source, PixelLayoutOptions options) {
            XNamespace ns = "http://www.w3.org/2000/svg";
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions())).Root!;
            Assert.Contains(root.Descendants(ns + "line"), element => (string?)element.Attribute("stroke") == "#112233");
            Assert.Contains(root.Descendants(ns + "line"), element => (string?)element.Attribute("stroke") == "#223344");
            Assert.Contains(root.Descendants(ns + "polygon"), element => (string?)element.Attribute("fill") == "#334455");
            Assert.Equal("#445566", (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == "alt").Attribute("fill"));
            foreach (string text in new[] { "[success]", "[retry]" })
                Assert.Equal("#556677", (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == text).Attribute("fill"));
        }
    }

    [Fact]
    public void Mermaid13_ActorAndParticipantLabelsUseActorTextColor() {
        const string source = "%%{init: {'theme': 'default', 'themeVariables': {'actorTextColor': '#123456'}, 'sequence': {'mirrorActors': false}}}%%\n"
            + "sequenceDiagram\nactor A as Alice\nparticipant B as Box\nA->>B: Hello";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(svg).Root!;
        foreach (string text in new[] { "Alice", "Box" })
            Assert.Equal("#123456", (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == text).Attribute("fill"));
    }

    [Fact]
    public void Mermaid13_ActorUsesReferenceFigureAndMirrorsIt() {
        const string source = "sequenceDiagram\nactor A\nparticipant B\nA->>B: Hello";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(450, scene.GetSize().Width);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { LineWidth = 1 }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Equal(2, svg.Descendants(ns + "circle").Count(element => (string?)element.Attribute("r") == "10.15" && (string?)element.Attribute("fill") == "#fdf4ff"));
        Assert.Contains(svg.Descendants(ns + "line"), line => (string?)line.Attribute("stroke-width") == "1.6"
            && MathF.Abs(float.Parse(line.Attribute("x2")!.Value, CultureInfo.InvariantCulture) - float.Parse(line.Attribute("x1")!.Value, CultureInfo.InvariantCulture) - 24.37f) < 0.02f);
    }

    [Fact]
    public void Mermaid13_ParticipantAndActivationColorsFollowReferenceSlots() {
        const string source = "sequenceDiagram\nactor A\nparticipant B\nA->>+B: Hello\nB-->>-A: Done";
        static string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions { LineWidth = 1 });
        }

        string svg = Render(DiagramTheme.Default);
        Assert.Contains("fill=\"#fdf4ff\"", svg, StringComparison.Ordinal);
        Assert.Contains("stroke=\"#e879f9\"", svg, StringComparison.Ordinal);
        Assert.Contains("fill=\"#f0fdfa\"", svg, StringComparison.Ordinal);
        Assert.Contains("stroke=\"#2dd4bf\"", svg, StringComparison.Ordinal);
        Assert.Contains("rx=\"6\"", svg, StringComparison.Ordinal);
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Contains(XDocument.Parse(svg).Descendants(ns + "rect"), rect =>
            (string?)rect.Attribute("width") == "10" && (string?)rect.Attribute("fill") == "#f0fdfa");
        DiagramTheme customized = DiagramTheme.Default with { ActorFill = 0x123456, ActorStroke = 0xabcdef, ActivationFill = 0x234567, ActivationStroke = 0xbcdef0 };
        string custom = Render(customized);
        foreach (string color in new[] { "#123456", "#abcdef", "#234567", "#bcdef0" })
            Assert.Contains(color, custom, StringComparison.Ordinal);
        string dark = FlatSvg.EncodeToString(MermaidDiagram.Arrange("%%{init: {'theme': 'dark'}}%%\n" + source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.DoesNotContain("fill=\"#fdf4ff\"", dark, StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid13_AutonumbersUseSeparateCirclesAndPreserveEdgeText() {
        const string source = "sequenceDiagram\nautonumber 3 2\nA->>B: Hello\nB->>B: Again\nautonumber off\nB->>A: Done";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { LineWidth = 1 }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Equal(2, svg.Descendants(ns + "circle").Count(element => (string?)element.Attribute("r") == "12"));
        Assert.Contains(svg.Descendants(ns + "text"), element => element.Value == "3");
        Assert.Contains(svg.Descendants(ns + "text"), element => element.Value == "5");
        Assert.Contains(svg.Descendants(ns + "text"), element => element.Value == "Hello");
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "3. Hello");
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "Done");
    }

    [Fact]
    public void Mermaid13_FragmentLabelsAndDashedBordersMatchReferenceStyle() {
        const string source = "sequenceDiagram\nalt accepted\nA-->>B: yes\nelse rejected\nB-->>B: no\nend";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { LineWidth = 1 }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Contains(svg.Descendants(ns + "text"), element => element.Value == "[accepted]");
        Assert.Contains(svg.Descendants(ns + "text"), element => element.Value == "[rejected]");
        Assert.Equal(4, svg.Descendants(ns + "path").Count(element => (string?)element.Attribute("stroke-dasharray") == "2 2"));
        Assert.Equal(3, svg.Descendants(ns + "path").Count(element => (string?)element.Attribute("stroke-dasharray") == "3 3"));
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Group && part.Text == "alt accepted");
    }

    [Fact]
    public void Mermaid13_MultilineFragmentLabelPreservesLinesAndClearsMessage() {
        const string source = "sequenceDiagram\nalt first<br/>second\nA->>B: message\nend";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _, out SequencePixelLayout chart));
        Assert.Contains(scene.Labels, label => label.Value == "[first");
        Assert.Contains(scene.Labels, label => label.Value == "second]");
        Assert.True(chart.Items.Single(item => item.Kind == SequencePixelLayout.ItemKind.Message).Min.Y >= chart.Frames[0].Top + chart.Frames[0].Label!.Size.Y);
    }

    [Theory]
    [InlineData("default", "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))")]
    [InlineData("redux", "drop-shadow(4px 4px 0 rgb(0 0 0 / 0.06))")]
    [InlineData("dark", "drop-shadow(4px 4px 0 rgb(255 255 255 / 0.06))")]
    [InlineData("neo", "drop-shadow(0 1px 2px rgb(0 0 0 / 0.25))")]
    [InlineData("neo-dark", "drop-shadow(1px 2px 2px rgb(185 185 185 / 0.2))")]
    [InlineData("classic", null)]
    [InlineData("default\n  themeVariables:\n    dropShadow: none", null)]
    public void DropShadow_FallsFromBoxesTagsNotesAndEveryParticipantButTheFigure(string theme, string? filter) {
        // Mermaid 13.0.0 (diagram-sequence render.ts, symbols.ts): one filter each, none on bars, frames or the actor.
        string source = "---\nconfig:\n  theme: " + theme + "\n---\n" + """
            sequenceDiagram
              box rgb(220,240,255) Filled
              participant A
              participant S@{ "type": "collections" }
              end
              box Plain
              participant Q@{ "type": "queue" }
              participant D@{ "type": "database" }
              end
              actor U
              participant C@{ "type": "control" }
              A->>+S: hello
              Note right of S: a note
              loop every
                S-->>-A: back
              end
              create participant N
              U->>N: make
            """;
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] cast = [.. XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Attribute("filter") is not null)];
        // Two boxes, a tag, a note, and A, S, Q, D, C and N in the header (N where it is created) and the footer.
        Assert.Equal(filter is null ? 0 : 2 + 1 + 1 + (6 * 2), cast.Length);
        Assert.All(cast, element => Assert.Equal(filter, (string?)element.Attribute("filter")));
        Assert.Equal(filter is null ? 0 : 1, cast.Count(element => (string?)element.Attribute("fill") == "none"));
        // A raster draws the same shadow unblurred, moved down by the filter's offset: under the created N, beside its lifeline.
        XElement box = cast.LastOrDefault(element => element.Name.LocalName == "rect")!;
        if (filter is null)
            return;
        float Number(string name) {
            return float.Parse((string)box.Attribute(name)!, CultureInfo.InvariantCulture);
        }

        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        int down = theme switch { "neo" => 1, "neo-dark" => 2, _ => 4 };
        int x = (int)Number("x") + 20;
        float bottom = Number("y") + Number("height") + (Number("stroke-width") / 2);
        int Green(float y) {
            return raster.Pixels.Span[((((int)y * raster.Width) + x) * 4) + 1];
        }

        Assert.NotEqual(Green(bottom + down + 1.5f), Green(bottom + down - 0.5f));
        Assert.Equal(Green(bottom + down + 2.5f), Green(bottom + down + 1.5f));
    }

    [Fact]
    public void Mermaid13_GroupAndFragmentUseThemeBorderAndTextColors() {
        const string source = "sequenceDiagram\nbox Storage\nparticipant A\nparticipant B\nend\nalt accepted\nA->>B: yes\nelse rejected\nB->>A: no\nend";
        DiagramTheme theme = DiagramTheme.Default with { NodeStroke = 0xff0000, ActorStroke = 0x00aa00, ActorText = 0x0000ff };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { LineWidth = 1 }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Single(svg.Descendants(ns + "rect"), rect => (string?)rect.Attribute("stroke") == "#ff0000");
        Assert.True(svg.Descendants(ns + "path").Count(path => (string?)path.Attribute("stroke") == "#00aa00" && path.Attribute("stroke-dasharray") is not null) >= 5);
        Assert.All(svg.Descendants(ns + "text").Where(text => text.Value is "[accepted]" or "[rejected]"),
            text => Assert.Equal("#0000ff", (string?)text.Attribute("fill")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    // Mermaid 13 in every theme: a regular-weight title in the page's textColor (diagram-sequence render/paint.ts `title`).
    public void SequenceHeadingsUseMermaidWeightAndInkInEveryTheme(bool modern) {
        const string source = "sequenceDiagram\ntitle Overview\nbox Storage\nparticipant A\nend\nA->>A: ping";
        DiagramTheme theme = (modern ? DiagramTheme.Default : DiagramTheme.Classic) with { Text = 0x123456, Title = 0xabcdef };
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement title = Assert.Single(svg.Descendants(ns + "text"), text => text.Value == "Overview");
        XElement group = Assert.Single(svg.Descendants(ns + "text"), text => text.Value == "Storage");
        Assert.Equal("#123456", (string?)title.Attribute("fill"));
        Assert.Null((string?)title.Attribute("font-weight"));
        Assert.Null((string?)group.Attribute("font-weight"));
    }

    [Theory]
    [InlineData("A->>B:")]
    [InlineData("A->>A:")]
    [InlineData("Note over A,B:")]
    [InlineData("Note left of A:")]
    [InlineData("Note right of B:")]
    public void TextWrap_PrefixControlsAutomaticWrapping(string statement) {
        const string text = "a message with enough words to wrap across multiple lines";
        SequencePixelLayout normal = Arrange($"sequenceDiagram\n{statement} {text}", out _, out _);
        SequencePixelLayout wrap = Arrange($"sequenceDiagram\n{statement} wrap: {text}", out _, out _);
        SequencePixelLayout nowrap = Arrange($"sequenceDiagram\n{statement} nowrap: {text}", out PixelSceneBuilder scene, out Vector2 size);
        // Without `wrap` set, Mermaid 13 leaves a label on one line (diagram-sequence layout/env.ts autoWrapOf); `wrap:` wraps
        // it at Mermaid 13's width (layout/geometry.ts).
        Assert.Equal(text, Assert.Single(normal.Items.Single().Text!.Lines.ToArray()).Text);
        Assert.True(wrap.Items.Single().Text!.Lines.Count > 1);
        Assert.Equal(text, string.Join(' ', wrap.Items.Single().Text!.Lines.ToArray().Select(line => line.Text)));
        Assert.Equal(text, Assert.Single(nowrap.Items.Single().Text!.Lines.ToArray()).Text);
        GeometryLabel label = Assert.Single(scene.Labels.Where(label => label.Value == text));
        Assert.True(label.Left >= 0 && label.Left + label.Width <= size.X);
    }

    [Theory]
    [InlineData("A->>B:")]
    [InlineData("Note over A:")]
    public void NoWrap_PreservesExplicitLineBreaks(string statement) {
        SequencePixelLayout chart = Arrange($"sequenceDiagram\n{statement} nowrap: first line<br/>second line", out _, out _);
        Assert.Equal(["first line", "second line"], chart.Items.Single().Text!.Lines.ToArray().Select(line => line.Text));
    }

    [Fact]
    public void Wrap_UsesHostWidth_AndNoWrapOverridesIt() {
        const string text = "one two three four";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"sequenceDiagram\nA->>B: wrap: {text}\nB->>A: nowrap: {text}");
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 30 }, null, out _, out _, out SequencePixelLayout chart));
        Assert.True(chart.Items[0].Text!.Lines.Count > 1);
        Assert.Equal(text, Assert.Single(chart.Items[1].Text!.Lines.ToArray()).Text);
    }

    [Theory]
    [InlineData(false, "wrap:", "nowrap:")]
    [InlineData(true, "nowrap:", "wrap:")]
    public void ParticipantAliasWrap_OverridesGlobalConfiguration(bool global, string first, string second) {
        const string text = "one two three four";
        string source = $"%%{{init: {{'sequence': {{'wrap': {global.ToString().ToLowerInvariant()}}}}}}}%%\n" +
            $"sequenceDiagram\nparticipant A as {first} {text}\nactor B as {second} {text}\nA->>B: hi";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 30 }, null, out PixelSceneBuilder scene, out Vector2 size, out SequencePixelLayout chart));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(!global, chart.Columns[0].Text.Lines.Count > 1);
        Assert.Equal(global, chart.Columns[1].Text.Lines.Count > 1);
        Assert.DoesNotContain(scene.Labels, label => label.Value.Contains("wrap:", StringComparison.Ordinal));
        Assert.All(scene.Labels, label => Assert.True(label.Left >= 0 && label.Left + label.Width <= size.X));
    }

    [Fact]
    public void ParticipantAliasWrap_PublicSceneShowsCleanAlias() {
        const string source = "sequenceDiagram\nparticipant A as nowrap: A very long name\nA->>B: hi";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { WrapWidth = 30 }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Equal(2, svg.Descendants().Count(element => element.Name.LocalName == "text" && element.Value == "A very long name"));
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Node && part.Id == "A" && part.Text == "A very long name");
    }

    [Fact]
    public void ParticipantAliasWrap_EmptyAliasDoesNotFallBackToIdInPixels() {
        SequencePixelLayout chart = Arrange("sequenceDiagram\nparticipant A as nowrap:\nA->>B: hi", out PixelSceneBuilder scene, out _);
        Assert.Equal("", chart.Columns[0].Text.Whole);
        Assert.DoesNotContain(scene.Labels, label => label.Value == "A");
    }

    [Theory]
    [InlineData("---\nconfig:\n  sequence:\n    wrap: false\n---\n", false)]
    [InlineData("---\nconfig: { sequence: { wrap: true } }\n---\n", true)]
    [InlineData("%%{init: { 'sequence': { 'wrap': false } }}%%\n", false)]
    [InlineData("%%{init: { 'wrap': true, 'sequence': { 'wrap': false } }}%%\n", true)]
    [InlineData("---\nconfig:\n  wrap: false\n  sequence:\n    wrap: true\n---\n", true)]
    [InlineData("---\nconfig:\n  sequence:\n    wrap: true\n---\n%%{init: { 'sequence': { 'wrap': false } }}%%\n", false)]
    [InlineData("---\nconfig:\n  wrap: true\n---\n%%{init: { 'sequence': { 'wrap': false } }}%%\n", true)]
    public void GlobalWrap_AppliesToMessagesNotesAndParticipants(string config, bool wrap) {
        const string text = "one two three four five six";
        string source = config + $"sequenceDiagram\nparticipant A as {text}\nA->>B: {text}\nNote over A: {text}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 30, Theme = DiagramTheme.Default }, null, out _, out _, out SequencePixelLayout chart));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(wrap, chart.Columns[0].Text.Lines.Count > 1);
        Assert.All(chart.Items, item => Assert.Equal(wrap, item.Text!.Lines.Count > 1));
    }

    [Theory]
    [InlineData(false, "wrap:", "nowrap:")]
    [InlineData(true, "nowrap:", "wrap:")]
    public void TextWrapPrefixes_OverrideGlobalWrap(bool setting, string first, string second) {
        const string text = "one two three four five six";
        string source = $"%%{{init: {{'sequence': {{'wrap': {setting.ToString().ToLowerInvariant()}}}}}}}%%\nsequenceDiagram\nA->>B: {first} {text}\nNote over A: {second} {text}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 30 }, null, out _, out _, out SequencePixelLayout chart));
        Assert.Equal(!setting, chart.Items[0].Text!.Lines.Count > 1);
        Assert.Equal(setting, chart.Items[1].Text!.Lines.Count > 1);
    }

    [Fact]
    public void GlobalWrap_AppliesToBoxTitles() {
        const string source = "%%{init: {'sequence': {'wrap': true}}}%%\nsequenceDiagram\nbox one two three four\nparticipant A\nend\nA->>A: hi";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 30 }, null, out PixelSceneBuilder scene, out _, out _));
        Assert.Contains(scene.Labels, label => label.Value == "one");
        Assert.DoesNotContain(scene.Labels, label => label.Value == "one two three four");
    }

    [Theory]
    [InlineData("", "wrap:", false, true)]
    [InlineData("rgb(1,2,3) ", ":wrap:", false, true)]
    [InlineData("Aqua\t", "nowrap:", true, false)]
    [InlineData("transparent ", ":nowrap:", true, false)]
    public void BoxTitleWrap_OverridesGlobalConfiguration(string color, string prefix, bool global, bool wrapped) {
        const string text = "one two three four";
        string source = $"%%{{init: {{'sequence': {{'wrap': {global.ToString().ToLowerInvariant()}}}}}}}%%\n" +
            $"sequenceDiagram\nbox {color}{prefix} {text}\nparticipant A\nend\nA->>A: hi";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { WrapWidth = 30 }));
        Assert.Empty(document.Diagnostics.ToArray());
        ScenePart group = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
        Assert.Equal(text, group.Text);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        IEnumerable<string> labels = svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value);
        Assert.Equal(!wrapped, labels.Contains(text));
        if (wrapped)
            Assert.Contains("one", labels);
        Assert.DoesNotContain(labels, label => label.Contains("wrap:", StringComparison.Ordinal));
        if (color.StartsWith("Aqua", StringComparison.Ordinal))
            Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("fill") == "#00ffff");
        if (color.StartsWith("rgb", StringComparison.Ordinal))
            Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("fill") == "#010203");
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("wrap: ", true)]
    [InlineData("nowrap: ", false)]
    public void BoxTitleWrap_WithoutGlobalConfiguration(string prefix, bool wrapped) {
        string source = $"sequenceDiagram\nbox {prefix}one two three four\nparticipant A\nend\nA->>A: hi";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 30 }, null, out PixelSceneBuilder scene, out _, out _));
        Assert.Equal(!wrapped, scene.Labels.Any(label => label.Value == "one two three four"));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void BoxTitleWrap_EmptyAndExplicitLineBreaks() {
        const string source = "sequenceDiagram\nbox wrap:\nparticipant A\nend\nbox nowrap: first<br/>second\nparticipant B\nend\nA->>B: hi";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { WrapWidth = 30 }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(["", "first second"], scene.Parts.Where(part => part.Kind == ScenePartKind.Group).Select(part => part.Text));
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains(">first</text>", svg);
        Assert.Contains(">second</text>", svg);
    }

    [Fact]
    public void BoxTitleWrap_PrefixAfterNonColorRemainsLiteral() {
        const string text = "Servers nowrap: one two";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"sequenceDiagram\nbox {text}\nparticipant A\nend\nA->>A: hi"));
        Assert.Equal(text, Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group).Text);
    }

    [Theory]
    [InlineData("'maybe'")]
    [InlineData("{}")]
    public void InvalidGlobalWrap_ReportsWarningAndKeepsDefault(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'sequence': {{'wrap': {value}}}}}}}%%\nsequenceDiagram\nA->>B: one two three four");
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { WrapWidth = 30 }, null, out _, out _, out SequencePixelLayout chart));
        // The default: one line, as Mermaid 13 draws a label while `wrap` is unset.
        Assert.Single(chart.Items[0].Text!.Lines.ToArray());
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.NotRendered, DiagnosticSeverity.Warning), (diagnostic.Code, diagnostic.Severity));
    }

    [Fact]
    public void GlobalWrap_IsAppliedThroughPublicPixelRenderer() {
        const string text = "one two three four five six";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"---\nconfig:\n  sequence:\n    wrap: false\n---\nsequenceDiagram\nA->>B: {text}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { WrapWidth = 30 }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == text);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("---\nconfig:\n  sequence:\n    mirrorActors: false\n---\n", false)]
    [InlineData("---\nconfig: { sequence: { mirrorActors: true } }\n---\n", true)]
    [InlineData("%%{init: {'sequence': {'mirrorActors': false}}}%%\n", false)]
    [InlineData("---\nconfig:\n  sequence:\n    mirrorActors: false\n---\n%%{init: {'sequence': {'mirrorActors': true}}}%%\n", true)]
    public void MirrorActors_ControlsPixelFooters(string config, bool mirror) {
        const string body = "sequenceDiagram\nactor A as Alice\nparticipant B as Bob\nA->>+B: hello\nNote over A,B: note\nB-->>-A: reply";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(config + body);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size, out SequencePixelLayout chart));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(mirror ? 2 : 1, scene.Labels.Count(label => label.Value == "Alice"));
        Assert.Equal(mirror ? 2 : 1, scene.Labels.Count(label => label.Value == "Bob"));
        Assert.All(chart.Bars, bar => Assert.True(bar.Bottom < size.Y));
        Assert.All(scene.Labels, label => Assert.InRange(label.Y, 0, size.Y));
    }

    // 13.0.0 (box probe): a box ends boxMargin.y below the bounds, which mirrored participants took a footer row and boxMargin.y
    // further down, or boxMargin.y below the rows without them, and the drawing grows to hold it at a small diagramMarginY
    // (layout/layout.ts boxLayoutsOf, enclose).
    [Theory]
    [InlineData(true, true, 0, 343.8f, 344f)]
    [InlineData(true, true, 5, 343.8f, 344f)]
    [InlineData(false, true, 0, 341.9f, 363f)]
    [InlineData(true, false, 0, 248.8f, 259f)]
    [InlineData(false, false, 10, 239.8f, 285f)]
    public void Box_EndsWhere13EndsIt(bool classic, bool mirror, int marginY, float boxHeight, float height) {
        string source = "%%{init: {\"sequence\":{\"mirrorActors\":" + (mirror ? "true" : "false") + ",\"diagramMarginY\":" + marginY.ToString(CultureInfo.InvariantCulture)
            + "}}}%%\nsequenceDiagram\nbox Aqua Group\nparticipant A\nparticipant B\nend\nparticipant C\nA->>B: hello\nB-->>C: reply\nC->>A: back";
        string svg = FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions());
        var root = XElement.Parse(svg);
        XElement box = root.Descendants().First(element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "#00ffff");
        Assert.Equal(boxHeight, float.Parse((string)box.Attribute("height")!, CultureInfo.InvariantCulture), 0.05f);
        Assert.Equal(height, float.Parse(((string)root.Attribute("viewBox")!).Split(' ')[3], CultureInfo.InvariantCulture), 0.5f);
    }

    [Fact]
    public void MirrorActorsFalse_LeavesDestroyedAndCreatedParticipantsIntact() {
        const string body = "sequenceDiagram\nparticipant A as Alice\ncreate participant B as Bob\nA->>B: create\ndestroy B\nA-xB: destroy";
        SequencePixelLayout chart = Arrange("%%{init: {'sequence': {'mirrorActors': false}}}%%\n" + body, out PixelSceneBuilder scene, out Vector2 size);
        Assert.Single(scene.Labels, label => label.Value == "Alice");
        Assert.Single(scene.Labels, label => label.Value == "Bob");
        Assert.True(float.IsFinite(chart.Columns[1].Bottom));
        Assert.True(chart.Columns[1].Bottom < size.Y);
        Assert.Equal(chart.Items[1].Y, chart.Columns[1].Bottom, 2);
    }

    [Theory]
    [InlineData("'no'")]
    [InlineData("{}")]
    public void InvalidMirrorActors_ReportsWarningAndKeepsFooters(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'sequence': {{'mirrorActors': {value}}}}}}}%%\nsequenceDiagram\nA->>B: hi");
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder scene, out _, out _));
        Assert.Equal(2, scene.Labels.Count(label => label.Value == "A"));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.NotRendered, DiagnosticSeverity.Warning), (diagnostic.Code, diagnostic.Severity));
    }

    [Fact]
    public void MirrorActorsFalse_PublicSceneOmitsFooterAndItsHitArea() {
        const string body = "sequenceDiagram\nparticipant A as Alice\nparticipant B as Bob\nA->>B: hello";
        PixelScene mirrored = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body));
        PixelScene single = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {'sequence': {'mirrorActors': false}}}%%\n" + body));
        Assert.True(single.GetSize().Height < mirrored.GetSize().Height);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(single, new RasterOptions()));
        Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Alice");
        int index = Enumerable.Range(0, single.Parts.Count).Single(i => single.Parts[i].Id == "A");
        (Vector2 min, Vector2 max) = single.PartBounds(index);
        Assert.Equal(index, single.HitTest(new Vector2((min.X + max.X) / 2, min.Y + 1)));
        Assert.True(max.Y < mirrored.PartBounds(index).Max.Y);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("---\nconfig:\n  sequence:\n    showSequenceNumbers: true\n---\n", true)]
    [InlineData("---\nconfig: {sequence: {showSequenceNumbers: false}}\n---\n", false)]
    [InlineData("%%{init: {'sequence': {'showSequenceNumbers': true}}}%%\n", true)]
    [InlineData("---\nconfig:\n  sequence:\n    showSequenceNumbers: true\n---\n%%{init: {'sequence': {'showSequenceNumbers': false}}}%%\n", false)]
    public void ShowSequenceNumbers_ConfiguresPixelMessages(string config, bool show) {
        const string body = "sequenceDiagram\nA->>B: first\nNote over A: note\nB->>B: second";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(config + body);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default }, null, out _, out _, out SequencePixelLayout chart));
        Assert.Empty(document.Diagnostics.ToArray());
        // Mermaid 13 draws each number in its own badge, beside the label (diagram-sequence render/arrows.ts `sequenceNumber`).
        SequencePixelLayout.Item[] messages = chart.Items.Where(item => item.Kind == SequencePixelLayout.ItemKind.Message).ToArray();
        Assert.Equal(["first", "second"], messages.Select(item => item.Text!.Whole));
        Assert.Equal(show ? ["1", "2"] : [null, null], messages.Select(item => item.Number));
        Assert.Equal("note", chart.Items.Single(item => item.Kind == SequencePixelLayout.ItemKind.Note).Text!.Whole);
    }

    [Theory]
    [InlineData(true, "1", "2", "10", "15")]
    [InlineData(false, null, null, "10", null)]
    public void ShowSequenceNumbers_CombinesWithAutonumberStatements(bool show, string? first, string? second, string? third, string? fourth) {
        string source = $"%%{{init: {{'sequence': {{'showSequenceNumbers': {show.ToString().ToLowerInvariant()}}}}}}}%%\n" +
            "sequenceDiagram\nA->>B: first\nautonumber off\nA->>B: second\nautonumber 10 5\nA->>B: third\nautonumber off\nA->>B: fourth";
        SequencePixelLayout chart = Arrange(source, out _, out _);
        Assert.Equal(["first", "second", "third", "fourth"], chart.Items.Select(item => item.Text!.Whole));
        Assert.Equal([first, second, third, fourth], chart.Items.Select(item => item.Number));
    }

    [Theory]
    [InlineData("'bad'")]
    [InlineData("{}")]
    public void InvalidShowSequenceNumbers_WarnsAndLeavesMessagesUnnumbered(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'sequence': {{'showSequenceNumbers': {value}}}}}}}%%\nsequenceDiagram\nA->>B: hi");
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions(), null, out _, out _, out SequencePixelLayout chart));
        Assert.Equal("hi", Assert.Single(chart.Items).Text!.Whole);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticCode.NotRendered, DiagnosticSeverity.Warning), (diagnostic.Code, diagnostic.Severity));
    }

    [Fact]
    public void ShowSequenceNumbers_PublicPixelSceneRendersNumbers() {
        const string source = "%%{init: {'sequence': {'showSequenceNumbers': true}}}%%\nsequenceDiagram\nA->>B: hello";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "1");
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "hello");
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "1. hello");
    }

    private static SequencePixelLayout Arrange(string source, out PixelSceneBuilder scene, out Vector2 size) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions(), null, out scene, out size, out SequencePixelLayout layout));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.NotRendered);
        return layout;
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void EverySample_KeepsTheGeometryInvariants(string name) {
        SequencePixelLayout chart = Arrange(s_samples[name], out PixelSceneBuilder scene, out Vector2 size);
        foreach (GeometryLabel label in scene.Labels) {
            Assert.True(float.IsFinite(label.X + label.Y));
            Assert.True(label.Left >= -0.01f && label.Left + label.Width <= size.X + 0.01f && label.Y - 8 >= 0 && label.Y + 8 <= size.Y, $"'{label.Value}' leaves the drawing");
        }
        for (int i = 0; i < scene.Labels.Count; i++) {
            for (int j = 0; j < i; j++) {
                GeometryLabel a = scene.Labels[i], b = scene.Labels[j];
                bool overlap = a.Left < b.Left + b.Width - 1 && b.Left < a.Left + a.Width - 1 && MathF.Abs(a.Y - b.Y) < 15;
                Assert.False(overlap, $"'{a.Value}' overlaps '{b.Value}'");
            }
        }
        for (int i = 1; i < chart.Columns.Count; i++) {
            SequencePixelLayout.Column left = chart.Columns[i - 1], right = chart.Columns[i];
            Assert.True(left.X + (left.Size.X / 2) < right.X - (right.Size.X / 2), $"participants {i - 1} and {i} overlap");
        }
        float y = 0;
        foreach (SequencePixelLayout.Item item in chart.Items) {
            if (item.Kind == SequencePixelLayout.ItemKind.Message) {
                Assert.True(item.Y > y, "messages run down the page");
                Assert.True(item.Max.Y <= item.Y, "the text is above its arrow");
                if (!item.IsSelf) {
                    (Vector2 from, Vector2 to) = chart.Ends(item);
                    Assert.True(item.Min.X >= MathF.Min(from.X, to.X) - 0.1f && item.Max.X <= MathF.Max(from.X, to.X) + 0.1f, $"'{item.Text?.Lines[0].Text}' is wider than its arrow");
                }
                y = item.Y;
            }
            else if (item.Kind == SequencePixelLayout.ItemKind.Note) {
                Assert.True(item.Min.Y > y);
                y = item.Max.Y;
            }
        }
        foreach (SequencePixelLayout.Frame frame in chart.Frames) {
            Assert.True(frame.Top < frame.Bottom && frame.Left < frame.Right && frame.Left >= 0 && frame.Right <= size.X);
            foreach (SequencePixelLayout.Frame inner in chart.Frames) {
                if (inner.Depth > frame.Depth && inner.Top > frame.Top && inner.Bottom < frame.Bottom)
                    Assert.True(inner.Left > frame.Left && inner.Right < frame.Right, "a nested frame leaves its frame");
            }
        }
        foreach (SequencePixelLayout.Bar bar in chart.Bars)
            Assert.True(bar.Bottom > bar.Top && bar.Top >= chart.Columns[bar.Column].Top && bar.Bottom < size.Y);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void EverySample_RendersToEveryOutput_WithoutAllocating(string name) {
        PixelScene? scene = MermaidDiagram.Arrange(s_samples[name]);
        Assert.NotNull(scene);
        Assert.Null(scene.Cells);
        Assert.NotNull(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root);
        var renderer = new ImageRenderer();
        foreach (ImageProtocol protocol in (ImageProtocol[])[ImageProtocol.Sixel, ImageProtocol.Kitty, ImageProtocol.ITerm2])
            Assert.StartsWith("\e", renderer.RenderTerminal(scene, new ImageOptions { Protocol = protocol }), StringComparison.Ordinal);
        var raster = new RgbaRaster();
        Assert.Equal(0, Allocations.Measure(() => scene.Rasterize(raster)));
    }

    [Fact]
    public void Arrows_MeetTheirBars() {
        SequencePixelLayout chart = Arrange("sequenceDiagram\nA->>+B: in\nB->>+B: self\nB-->>-A: out\nA->>B: again", out _, out _);
        float b = chart.Columns[1].X;
        Assert.Equal(b - 5, chart.Ends(chart.Items[0]).To.X, 2);
        Assert.Equal(b + 5, chart.Ends(chart.Items[1]).From.X, 2);
        Assert.Equal(b + 10, chart.Ends(chart.Items[1]).To.X, 2);
        Assert.Equal(b - 5, chart.Ends(chart.Items[2]).From.X, 2);
        Assert.Equal(chart.Columns[0].X, chart.Ends(chart.Items[2]).To.X, 2);
        Assert.Equal(b - 5, chart.Ends(chart.Items[3]).To.X, 2);
    }

    /// <summary>A bar that ends in a frame widens it, as in Mermaid 13, also where no message of the frame reaches its lifeline.</summary>
    [Fact]
    public void Frame_HoldsTheBarsThatEndInIt() {
        SequencePixelLayout chart = Arrange("sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\nopt x\nloop y\nactivate A\nB->>C: z\ndeactivate A\nend\nend", out _, out _);
        Assert.Equal(chart.Columns[0].X - 5 - 10, chart.Frames.Max(static frame => frame.Left), 2);
        Assert.Equal(chart.Columns[0].X - 5 - 20, chart.Frames.Min(static frame => frame.Left), 2);
        SequencePixelLayout after = Arrange("sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\nactivate A\nloop y\nB->>C: z\nend\ndeactivate A", out _, out _);
        Assert.True(after.Frames[0].Left > after.Columns[0].X);
    }

    [Fact]
    public void ActivateAfterTheMessage_IsLikeThePlusSign() {
        SequencePixelLayout plus = Arrange("sequenceDiagram\nA->>+B: in\nB-->>-A: out", out _, out _);
        SequencePixelLayout statement = Arrange("sequenceDiagram\nA->>B: in\nactivate B\nB-->>A: out\ndeactivate B", out _, out _);
        Assert.Equal(plus.Ends(plus.Items[0]), statement.Ends(statement.Items[0]));
        Assert.Equal((plus.Bars[0].Top, plus.Bars[0].Bottom), (statement.Bars[0].Top, statement.Bars[0].Bottom));
    }

    [Fact]
    public void CreatedParticipants_StartAtTheirMessage_AndDestroyedOnesEndAtTheirs() {
        SequencePixelLayout chart = Arrange(s_samples["boxes"], out PixelSceneBuilder scene, out _);
        SequencePixelLayout.Column job = chart.Columns[3];
        SequencePixelLayout.Item spawn = chart.Items.Single(static item => item.Text?.Lines[0].Text == "spawn"), done = chart.Items.Single(static item => item.Text?.Lines[0].Text == "done");
        Assert.Equal(spawn.Y, job.HeadY, 2);
        Assert.Equal(job.X - (job.Size.X / 2) - 3, chart.Ends(spawn).To.X, 2); // createGap.
        // Mermaid 13 (rows.ts lifecycle) draws its bottom box on the destroying message, which starts at the box.
        Assert.Equal(done.Y, job.FootY, 2);
        Assert.Equal(done.Y - (job.Size.Y / 2), job.Bottom, 2);
        Assert.Equal(job.X - (job.Size.X / 2), chart.Ends(done).From.X, 2);
        Assert.Equal(2, scene.Labels.Count(static label => label.Value == "Job"));
        Assert.Equal(2, scene.Labels.Count(static label => label.Value == "Service"));
    }

    /// <summary>Mermaid 13's canvas, one row for each rule of its rows and columns (diagram-sequence layout/rows.ts, columns.ts).</summary>
    [Theory]
    [InlineData("A->>B: x\ncreate actor C\nA->>C: y\nB->>C: z", 725, 378)] // Half a created box more before it.
    [InlineData("A->>B: x\ndestroy B\ncreate participant C\nA->>C: y\nB->>A: z", 725, 414)] // The message after the creating one destroys.
    [InlineData("A->>B: x\ndestroy B\nloop L\nA->>B: y\nend", 456, 401)]
    [InlineData("A->>B: x\nloop L\ncreate participant C\nB->>C: y\nend", 731, 401)]
    [InlineData("A->>B: x\nalt one\nA->>B: y\nelse two\nend\nA->>B: w", 450, 433)] // An empty section ends below its caption.
    [InlineData("A->>B: x\nloop L\nend", 450, 303)] // An empty frame keeps no margin.
    [InlineData("participant A as ", 250, 201)] // A blank name takes no line.
    [InlineData("Alice-->>Bob:Hello Bob, how are you?\nBob-->>Alice:Hello Alice, I'm fine and  you?", 501, 300)] // Runs of spaces are one.
    public void Canvas_IsMermaids(string body, int width, int height) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("sequenceDiagram\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal((width, height), scene.GetSize());
    }

    [Theory]
    [InlineData(null, 0xe0ddbf)] // The inverse of the line colour, #1f2240.
    [InlineData(0x808080, 0x000000)] // A mid grey's inverse does not read on it.
    public void Number_HasTheLineColoursInverseWhereItReads(int? signal, int ink) {
        var scene = new PixelSceneBuilder();
        using var context = new MermaidParserContext();
        Assert.True(SequencePixelLayout.Arrange(context.ParseReused("sequenceDiagram\nautonumber\nA->>B: x"), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default with { SequenceSignal = signal } }, null, out scene, out _, out _));
        Assert.Equal(ink, Assert.Single(scene.Labels, label => label.Value == "1").Color);
    }

    [Fact]
    public void DestroyingMessage_KeepsItsLabelOffTheBox() {
        SequencePixelLayout chart = Arrange("sequenceDiagram\nA->>B: x\ndestroy B\nB->>A: a rather long message about the end of everything", out _, out _);
        Assert.True(chart.Items[^1].Max.X < chart.Columns[1].X - (chart.Columns[1].Size.X / 2));
    }

    [Fact]
    public void DestroyedParticipants_GetTheirBottomBoxWhereTheyEnd() {
        // sequenceDiagram.md's create and destroy example: Bob and Carl are named again where they are destroyed.
        const string source = "sequenceDiagram\nAlice->>Bob: Hello\nBob->>Alice: Fine\ncreate participant Carl\nAlice->>Carl: Hi Carl!\n"
            + "create actor D as Donald\nCarl->>D: Hi!\ndestroy Carl\nAlice-xCarl: We are too many\ndestroy Bob\nBob->>Alice: I agree";
        SequencePixelLayout chart = Arrange(source, out PixelSceneBuilder scene, out Vector2 size);
        Assert.Equal(2, scene.Labels.Count(static label => label.Value == "Bob"));
        Assert.Equal(2, scene.Labels.Count(static label => label.Value == "Carl"));
        SequencePixelLayout.Item last = chart.Items[^1];
        Assert.Equal(last.Y, chart.Columns[1].FootY, 2);
        Assert.True(last.Y + (chart.Columns[1].Size.Y / 2) < size.Y);
    }

    [Theory]
    [InlineData("#ff8000", 0xff8000, 255)]
    [InlineData("rgb(1, 2, 3)", 0x010203, 255)]
    [InlineData("rgba(0,0,255,0.2)", 0x0000ff, 51)]
    [InlineData("RGBA(0,0,255,.5)", 0x0000ff, 128)]
    [InlineData("Aqua", 0x00ffff, 255)]
    // Read as CSS since the shared reader: out-of-range channels and alpha clamp, and hsl() is a color.
    [InlineData("rgb(1,2,300)", 0x0102ff, 255)]
    [InlineData("rgba(1,2,3,2)", 0x010203, 255)]
    [InlineData("hsl(120,50%,50%)", 0x40bf40, 255)]
    [InlineData("rgb(1 2 3 / 50%)", 0x010203, 128)]
    [InlineData("#0000ff80", 0x0000ff, 128)]
    [InlineData("transparent", 0x000000, 0)]
    public void Colors(string text, int rgb, byte alpha) {
        Assert.True(Diagramma.Styling.CssColor.TryRead(text, out RgbaColor ink));
        Assert.Equal(new RgbaColor(rgb, alpha), ink);
    }

    [Theory]
    [InlineData("")]
    [InlineData("rgb(1,2)")]
    [InlineData("rgba(1,2,3,x)")]
    [InlineData("Servers")]
    [InlineData("ActiveBorder")]
    public void NotColors(string text) => Assert.False(Diagramma.Styling.CssColor.TryRead(text, out _));

    [Fact]
    public void RectAndBoxFills_KeepTheirOpacity() {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(s_samples["boxes"]), new RasterOptions());
        Assert.Contains("#283c28", svg, StringComparison.Ordinal);
        Assert.Contains("#5078dc", svg, StringComparison.Ordinal);
        Assert.Contains("fill-opacity", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void NamedBoxColors_AreNotPartOfTheLabel() {
        Arrange("sequenceDiagram\nbox Aqua Servers\nparticipant A\nend\nA->>A: x", out PixelSceneBuilder scene, out _);
        Assert.Contains(scene.Labels, static label => label.Value == "Servers");
        Arrange("sequenceDiagram\nbox Servers\nparticipant A\nend\nA->>A: x", out scene, out _);
        Assert.Contains(scene.Labels, static label => label.Value == "Servers");
    }

    [Fact]
    public void UnreadColors_AreReported_AndStillDrawn() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nrect rgb(1,2)\nA->>B: x\nend");
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Contains(document.Diagnostics.ToArray(), static d => d is { Code: DiagnosticCode.NotRendered, Severity: DiagnosticSeverity.Warning });
    }

    /// <summary><c>hsl()</c> is read like the browser reads it, so it draws without a warning.</summary>
    [Fact]
    public void HslColors_AreDrawn() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("sequenceDiagram\nrect hsl(1,2%,3%)\nA->>B: x\nend");
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void DeactivatingAnInactiveParticipant_Fails() =>
        Assert.False(MermaidDiagram.TryArrange("sequenceDiagram\nA->>B: x\ndeactivate B", out _));

    [Fact]
    public void Limits_Apply() {
        Assert.False(MermaidDiagram.TryArrange("sequenceDiagram\nA->>B: x", out _, new PixelLayoutOptions { MaxNodes = 1 }));
        Assert.False(MermaidDiagram.TryArrange("sequenceDiagram\nA->>B: x\nA->>B: y", out _, new PixelLayoutOptions { MaxEdges = 1 }));
    }

    [Fact]
    public void ManyMessages_AreNotLimitedToTheCellPathsCount() {
        string source = "sequenceDiagram\n" + string.Concat(Enumerable.Range(0, 1000).Select(static i => $"A->>B: message {i}\n"));
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
        Assert.NotNull(MermaidDiagram.Arrange(source));
    }

    [Fact]
    public void TitleIsTheCaption() {
        Arrange("sequenceDiagram\ntitle Sign in\nA->>B: x", out PixelSceneBuilder scene, out _);
        Assert.Contains(scene.Labels, static label => label.Value == "Sign in");
    }
}
