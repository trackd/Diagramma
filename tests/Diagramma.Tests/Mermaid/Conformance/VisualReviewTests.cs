using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Conformance;

public sealed class VisualReviewTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    [Fact]
    public void Flowchart_GroupPalettePreservesHostAndAuthoredPaint() {
        const string source = "flowchart TB\nsubgraph GROUP\nA[ALPHA] --> B[BETA]\nend";
        Assert.Contains(Render(source).Descendants(Svg + "rect"), rect => (string?)rect.Attribute("fill") == "#fdf4ff");
        DiagramTheme host = DiagramTheme.Default with { ClusterFill = 0x112233, ClusterStroke = 0x445566 };
        XElement custom = Render(source, host);
        Assert.Contains(custom.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("fill") == "#112233");
        Assert.Contains(custom.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("stroke") == "#445566");
        XElement authored = Render(source + "\nstyle GROUP fill:#aabbcc,stroke:#ccddee", host);
        Assert.Contains(authored.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("fill") == "#aabbcc");
        Assert.Contains(authored.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("stroke") == "#ccddee");
    }

    [Fact]
    public void Flowchart_TransferLabelHasAnEnclosingBorder() {
        XElement root = Render("flowchart LR\nA[ALPHA] -->|TRANSFER| B[BETA]");
        XElement text = Assert.Single(root.Descendants(Svg + "text"), text => text.Value == "TRANSFER");
        float x = Number(text, "x"), y = Number(text, "y");
        Assert.Contains(root.Descendants(Svg + "rect"), rect => rect.Attribute("rx") is not null && rect.Attribute("stroke") is not null
            && Number(rect, "x") < x && Number(rect, "x") + Number(rect, "width") > x
            && Number(rect, "y") < y && Number(rect, "y") + Number(rect, "height") > y);
    }

    [Fact]
    public void CompositeState_SeparatesHeaderAndOutlinesStartWithRoomForChildren() {
        const string source = "stateDiagram-v2\n[*] --> Active\nstate Active {\n[*] --> Idle\nIdle --> Busy: START\n}\nActive --> [*]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Assert.IsType<PixelGraph>(StateLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        int group = graph.Boxes.ToList().FindIndex(box => box.Id == "Active");
        int child = graph.Boxes.ToList().FindIndex(box => box.Id == "Idle");
        Assert.True(group >= 0 && child >= 0);
        Assert.True(graph.Graph.Items[group].Width >= graph.Graph.Items[child].Width + 40);
        Assert.Equal(group, graph.Boxes[child].Parent);
        XElement root = Render(source);
        Assert.Contains(root.Descendants(Svg + "rect"), rect => rect.Attribute("rx") is null && (string?)rect.Attribute("stroke") == "#6a6fdc");
        Assert.Contains(root.Descendants(Svg + "circle"), circle => (string?)circle.Attribute("r") == "7" && (string?)circle.Attribute("stroke") == "#1f2240");
        Assert.Contains(root.Descendants(Svg + "rect"), rect => (string?)rect.Attribute("fill") == "#f0f1fe");
    }

    [Fact]
    public void Class_EmptySubclassRetainsBothMemberCompartments() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass Account {\n+String name\n+save() bool\n}\nAccount <|-- Admin");
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        PixelGraph.Box admin = Assert.Single(graph.Boxes, box => box.Id == "Admin");
        Assert.Equal(2, admin.Sections.Count);
        Assert.All(admin.Sections, Assert.Empty);
        Assert.True(admin.Size.Y > admin.Text.Size.Y + 40);
        Assert.NotNull(admin.SourceSpan);
        Assert.Contains(graph.Lines, line => line.Start == EdgeMarker.Triangle || line.End == EdgeMarker.Triangle);
    }

    [Fact]
    public void Entity_TableDividesColumnsAndKeepsRelationshipEnclosureAndCardinalities() {
        const string source = "erDiagram\nCUSTOMER ||--o{ ORDER : places\nCUSTOMER {\nstring name\n}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Assert.IsType<PixelGraph>(EntityLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(EdgeMarker.ExactlyOne, graph.Lines[0].Start);
        Assert.Equal(EdgeMarker.ZeroOrMore, graph.Lines[0].End);
        XElement root = Render(source);
        Assert.Contains(root.Descendants(Svg + "line"), line => line.Attribute("x1")?.Value == line.Attribute("x2")?.Value && (string?)line.Attribute("stroke") == "#e879f9");
        XElement label = Assert.Single(root.Descendants(Svg + "text"), text => text.Value == "places");
        float x = Number(label, "x"), y = Number(label, "y");
        Assert.Contains(root.Descendants(Svg + "rect"), rect => rect.Attribute("rx") is not null && rect.Attribute("stroke") is not null
            && Number(rect, "x") < x && Number(rect, "x") + Number(rect, "width") > x
            && Number(rect, "y") < y && Number(rect, "y") + Number(rect, "height") > y);
        XElement header = Assert.Single(root.Descendants(Svg + "text"), text => text.Value == "ORDER");
        Assert.Null(header.Attribute("font-weight"));
        Assert.Equal("14", (string?)header.Attribute("font-size"));
    }

    [Fact]
    public void FrontMatterTitle_UsesNormalWeightInEveryTheme() {
        const string source = "---\ntitle: DOCUMENTTITLE\n---\nflowchart LR\nA[ALPHA] --> B[BETA]";
        XElement modern = Assert.Single(Render(source).Descendants(Svg + "text"), text => text.Value == "DOCUMENTTITLE");
        XElement classic = Assert.Single(Render(source, DiagramTheme.Classic).Descendants(Svg + "text"), text => text.Value == "DOCUMENTTITLE");
        Assert.Null(modern.Attribute("font-weight"));
        Assert.Equal("18", (string?)modern.Attribute("font-size"));
        // Mermaid 13's classic themes set fontWeight normal too (core/src/theme/specs/classic.ts, forest.ts, neutral.ts).
        Assert.Null(classic.Attribute("font-weight"));
        Assert.Equal("18", (string?)classic.Attribute("font-size"));
    }

    [Fact]
    public void Sequence_LoopCaptionFitsItsReachAndLeavesClearRoomAboveMessages() {
        const string source = "sequenceDiagram\nparticipant A\nparticipant B\nparticipant C\nloop RETRY UNTIL COMPLETE\nA->>C: REQUEST\nend";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(SequencePixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out _, out _, out SequencePixelLayout? sequence));
        SequencePixelLayout.Frame frame = Assert.Single(sequence.Frames);
        // Mermaid 13 keeps it on one line: the A to C message gives the loop a 400 px reach (layout/rows.ts titleOf).
        Assert.Single(frame.Label!.Lines.ToArray());
        Assert.Equal(35, frame.TagHeight);
        SequencePixelLayout.Item message = Assert.Single(sequence.Items, item => item.Kind == SequencePixelLayout.ItemKind.Message);
        Assert.True(message.Min.Y >= frame.Top + 5 + frame.Label.Size.Y + 5);
        XElement root = Render(source);
        XElement caption = Assert.Single(root.Descendants(Svg + "text"), text => text.Value.StartsWith("[RETRY", StringComparison.Ordinal));
        float captionY = Number(caption, "y");
        float middleColumn = sequence.Columns[1].X;
        Assert.DoesNotContain(root.Descendants(Svg + "line"), line => line.Attribute("x1")?.Value == line.Attribute("x2")?.Value
            && MathF.Abs(Number(line, "x1") - middleColumn) < 0.1f && Number(line, "y1") < captionY && Number(line, "y2") > captionY);
    }

    [Fact]
    public void Flowchart_GeneratedEdgeIdsTakeMetadata() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA --> B\nB --> D\nB --> D\nL_B_D_0@{ animation: fast }\nL_B_D_2@{ animate: true }");
        int nodes = 0;
        foreach (SyntaxRow row in document.Rows)
            nodes += row.Kind == SyntaxKind.FlowchartNode ? 1 : 0;
        Assert.Equal(3, nodes);
        foreach (Diagnostic diagnostic in document.Diagnostics)
            Assert.NotEqual(DiagnosticSeverity.Error, diagnostic.Severity);
    }

    [Fact]
    public void Mindmap_HostPaletteRemainsAuthoritative() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("mindmap\n  root((Root))\n    Child");
        DiagramTheme theme = DiagramTheme.Default with { Scale = [0x112233, 0xabcdef], NodeText = 0x123456 };
        string? caption = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, ref caption));
        // The tinted root is ringed in lineColor (render/paint.ts); a section takes the host's cScale.
        Assert.Equal(theme.Line, graph.Boxes[0].Stroke);
        Assert.Equal(0xabcdef, graph.Boxes[1].Fill);
        Assert.Equal(0x123456, graph.Boxes[1].Color);
    }

    [Theory]
    [InlineData("flowchart TB\nsubgraph P\na\nb\nend\nP --> a\nP --> b")]
    [InlineData("flowchart TB\nsubgraph O\nsubgraph J\nz\nend\nend\nO --> J\nz --> O")]
    public void Flowchart_EdgesBetweenASubgraphAndItsOwnMembersAreDrawn(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(FlowchartPixelLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default },
            null, true, out _, out _, out FlowchartPixelLayout? layout));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        Assert.Equal(2, layout.Drawn.Count);
        Assert.All(layout.Drawn, static edge => Assert.True(edge.Route.Length >= 2));
    }

    /// <summary>
    /// Mermaid 13.0.0's sizes and where its lines start: a line out to its group goes on to the group's last side, one under the title
    /// starts below it, and one beside it at the frame. A state's keeps touching the header's rule, where 13 leaves 20 px between.
    /// </summary>
    [Theory]
    [InlineData("flowchart TB\nsubgraph G [Group]\na --> b --> c\nend\nG --> b\nc --> G", 264, 349, "M48.5,8 ", "M104,300.4 ")]
    [InlineData("flowchart BT\nsubgraph G [Group]\na --> b\nend\nG --> a\nb --> G", 208, 259, "M104,250.3 ", "M104,80.1 ")]
    [InlineData("flowchart LR\nsubgraph G [Group]\na --> b\nend\nG --> a\nb --> G", 450, 109, "M8,60.15 ", "M402,60.15 ")]
    [InlineData("flowchart TB\nsubgraph G [A longer title of the group]\na & b & c\nend\nG --> a & b & c\nb --> G", 612, 169, "M104,8 ", "M306,40.1 ")]
    [InlineData("flowchart TB\nsubgraph G [Group]\nn0 --> n1\nend\nn1 --> G\no --> n1", 299, 329, "M84,48.1 ", "M139.5,280.4 ")]
    [InlineData("c4-beta\nlegend off\ngroup g \"Group\" {\ncontainer a \"Alpha\"\ncontainer b \"Beta\"\n}\na --> b\ng --> a\nb --> g", 336, 375, "M168,52.4 ", "M168,294.75 ")]
    [InlineData("stateDiagram-v2\nstate G {\na --> b\n}\nG --> a\nb --> G", 192, 259, "M96,36.1 ", "M96,210.3 ")]
    public void LinksOfAGroupToItsOwnMembers_RunAsInMermaid13(string source, int width, int height, string into, string outOf) {
        using var context = new MermaidParserContext();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 1_000_000 }));
        string svg = FlatSvg.Of(new ImageRenderer().RenderSvg(scene));
        Assert.Contains(FormattableString.Invariant($"viewBox=\"0 0 {width} {height}\""), svg, StringComparison.Ordinal);
        Assert.Contains($"d=\"{into}", svg, StringComparison.Ordinal);
        Assert.Contains($"d=\"{outOf}", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("---\nconfig:\n  gantt:\n    axisFormat: '%d %b'\n---\ngantt\n  dateFormat YYYY-MM-DD\n  One :a1, 2024-01-02, 4d", @"^\d\d Jan$")]
    [InlineData("%%{init: {\"gantt\": {\"axisFormat\": \"%d %b\"}}}%%\ngantt\n  dateFormat YYYY-MM-DD\n  axisFormat %m/%d\n  One :a1, 2024-01-02, 4d", @"^\d\d/\d\d$")]
    [InlineData("gantt\n  dateFormat D\n  One :a1, 2, 4d", @"^\d\d$")]
    public void Gantt_AxisLabelsFollowTheStatementThenConfiguration(string source, string label) {
        // Gantt dates are culture-free; the culture is set to show it does not matter.
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try {
            string[] texts = [.. Render(source).Descendants(Svg + "text").Select(static text => text.Value)];
            Assert.True(texts.Any(text => System.Text.RegularExpressions.Regex.IsMatch(text, label)), string.Join("|", texts));
        }
        finally {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Git_DrawsTheLastTitleAndTextAsWritten() {
        XElement root = Render("gitGraph\ntitle First\ntitle Release flow\ncommit id: \"a<b>=c\" tag: \"fa:fa-car\"\nbranch \"x<br>y\"\ncommit id: \"#35;1\"");
        string[] texts = [.. root.Descendants(Svg + "text").Select(static text => text.Value)];
        Assert.Contains("Release flow", texts);
        Assert.DoesNotContain("First", texts);
        Assert.Contains("a<b>=c", texts);
        Assert.Contains("fa:fa-car", texts);
        Assert.Contains("x<br>y", texts);
        Assert.Contains("#1", texts);
    }

    [Fact]
    public void Requirement_NameWithoutMarkdownAlwaysOnIsAPlainLabel() {
        const string source = "---\nconfig:\n  markdownAlwaysOn: false\n---\nrequirementDiagram\n  requirement \"`reqName **bold**`\" {\n    id: 1\n  }\n"
            + "  element \"a <b>tag</b><br>next\" {\n    type: x\n  }";
        string[] texts = [.. Render(source).Descendants(Svg + "text").Select(static text => text.Value)];
        Assert.DoesNotContain(texts, static text => text.Contains('`', StringComparison.Ordinal) || text.Contains("<b>", StringComparison.Ordinal));
        Assert.Contains(texts, static text => text.Contains("reqName", StringComparison.Ordinal) && !text.Contains("**", StringComparison.Ordinal));
        Assert.Contains(texts, static text => text.Contains("next", StringComparison.Ordinal));
    }

    [Fact]
    public void Treemap_PastTwentyLeavesSmallLeavesKeepTheirLabels() {
        var source = new System.Text.StringBuilder("treemap\n  \"All\"\n");
        for (int i = 1; i <= 20; i++)
            source.Append(CultureInfo.InvariantCulture, $"    \"big{i}\": 100\n");
        for (int i = 1; i <= 5; i++)
            source.Append(CultureInfo.InvariantCulture, $"    \"smallish{i}\": 5\n");
        string[] texts = [.. Render(source.ToString()).Descendants(Svg + "text").Select(static text => text.Value)];
        Assert.Contains("big1", texts);
        // Too wide at 4 px, it is cut with Mermaid's `...`.
        Assert.Contains(texts, static text => text.StartsWith("sm", StringComparison.Ordinal) && text.EndsWith("...", StringComparison.Ordinal));
    }

    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    private static XElement Render(string source, DiagramTheme? theme = null) => XDocument.Parse(FlatSvg.EncodeToString(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme ?? DiagramTheme.Default, Width = 800 }), new RasterOptions())).Root!;
}
