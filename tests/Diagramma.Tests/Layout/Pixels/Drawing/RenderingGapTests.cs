using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Layout.Pixels.Drawing;

/// <summary>What pixel layout draws, or leaves out with a diagnostic, instead of giving up on the diagram.</summary>
[Collection(SerialImaging.Name)]
public sealed class RenderingGapTests {
    private static PixelSceneBuilder Scene(string source, int reported = 0) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        int before = document.Diagnostics.Length;
        Assert.True(((IPixelLayout)document.Parser!).Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder scene, out Vector2 _),
            string.Join("; ", document.Diagnostics.ToArray().Select(d => $"{d.Code}: {document.Text(d.Span)}")));
        Assert.False(document.HasErrors);
        Assert.Equal(reported, document.Diagnostics.Length - before);
        Assert.Null(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Cells);
        return scene;
    }

    private static List<string> Labels(string source, int reported = 0) => [.. Scene(source, reported).Labels.Select(static label => label.Value)];

    private static Vector2 Place(string source, string label, int reported = 0) {
        var found = Scene(source, reported).Labels.Single(item => item.Value == label);
        return new(found.X, found.Y);
    }

    private static string Svg(string source) => FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions());

    // ----- class

    private static PixelGraph Class(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        return ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })!;
    }

    [Theory]
    [InlineData("<|--|>", (int)EdgeMarker.Triangle, (int)EdgeMarker.Triangle, false)]
    [InlineData("<|..|>", (int)EdgeMarker.Triangle, (int)EdgeMarker.Triangle, true)]
    [InlineData("*--*", (int)EdgeMarker.Diamond, (int)EdgeMarker.Diamond, false)]
    [InlineData("o--o", (int)EdgeMarker.HollowDiamond, (int)EdgeMarker.HollowDiamond, false)]
    [InlineData("<-->", (int)EdgeMarker.Arrow, (int)EdgeMarker.Arrow, false)]
    [InlineData("()--", (int)EdgeMarker.Circle, (int)EdgeMarker.None, false)]
    [InlineData("--()", (int)EdgeMarker.None, (int)EdgeMarker.Circle, false)]
    public void ClassEnds(string mark, int start, int end, bool dotted) {
        PixelGraph.Line line = Assert.Single(Class($"classDiagram\nA {mark} B : x").Lines);
        Assert.Equal((start, end, dotted), ((int)line.Start, (int)line.End, line.Dotted));
        Scene($"classDiagram\nA \"1\" {mark} \"*\" B : x");
    }

    [Theory]
    [InlineData("A ()-- B", 1, 0)]
    [InlineData("A ()-- B\nA : +int x", 1, 1)]
    [InlineData("class A\nA ()-- B", 1, 1)]
    [InlineData("A ()-- B\nA --> C", 1, 1)]
    [InlineData("A ()-- B\nA ()-- C", 2, 0)]
    public void Lollipops_AreNamesBesideAClassOfThatName(string body, int names, int classes) {
        PixelGraph graph = Class("classDiagram\n" + body);
        Assert.Equal((names, classes), (graph.Boxes.Count(static box => box.Label == "A" && box.Shape == ShapeKind.Text), graph.Boxes.Count(static box => box.Id == "A" && box.Shape == ShapeKind.Class)));
    }

    [Fact]
    public void FloatingNotes_AreDrawnOnTheirOwn() {
        Assert.Contains("floats", Labels("classDiagram\nA --> B\nnote \"floats\""));
        Assert.Single(Class("classDiagram\nA --> B\nnote \"floats\"").Lines);
    }

    // ----- styles

    [Theory]
    [InlineData("stroke-dasharray: 5 5 5")]
    [InlineData("rx:10px,fill:#123456")]
    [InlineData("fill:none")]
    [InlineData("stroke-width:1.5px")]
    [InlineData("stroke-width:40px")]
    [InlineData("fill:#123456 !important")]
    public void CssThatIsNotDrawn_IsSkipped(string css) {
        foreach (string source in new[] {
            $"flowchart TD\nA --> B\nstyle A {css}", $"flowchart TD\nA\nclassDef c {css}", $"stateDiagram-v2\nA --> B\nstyle A {css}", $"classDiagram\nA --> B\nstyle A {css}",
            $"block\na\nstyle a {css}", $"treemap\n\"a\": 1\nclassDef cc {css}" })
            Scene(source);
        // Mermaid's requirement and ER styles are words and a few marks only (`:#-;`, ER also `,*`).
        if (!css.AsSpan().ContainsAny('.', '!')) {
            Scene($"requirementDiagram\nrequirement a {{\n}}\nstyle a {css}");
            Scene($"erDiagram\nA ||--o{{ B : x\nstyle A {css}");
        }
        if (css.Contains("#123456", StringComparison.Ordinal))
            Assert.Contains("#123456", Svg($"flowchart TD\nA\nstyle A {css}"), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("A[Box]")]
    [InlineData("A(-Ellipse-)")]
    [InlineData("A{Decision}")]
    [InlineData("A[(Cylinder)]")]
    [InlineData("A[[Subroutine]]")]
    public void NodeDashArray_DrawsAcrossShapes(string node) {
        string source = $"flowchart TD\n{node}\nstyle A stroke-dasharray: 7 3";
        PixelSceneBuilder scene = Scene(source);
        Assert.Contains(scene.Commands, command => command.Dotted && command.Pattern == (7f, 3f));
        Assert.Contains("stroke-dasharray=\"7 3\"", Svg(source));
    }

    [Theory]
    [InlineData("5", "5 5")]
    [InlineData("5px 2px", "5 2")]
    [InlineData("5 3 2", "5 3 2 5 3 2")]
    public void NodeDashArray_ParsesCssLengths(string value, string expected) =>
        Assert.Contains($"stroke-dasharray=\"{expected}\"", Svg($"flowchart TD\nA\nstyle A stroke-dasharray:{value}"));

    // Mermaid 13 keeps an escaped comma as a comma in a flowchart classDef only (shared/src/parser/flow-model.ts addClass).
    [Fact]
    public void NodeDashArray_EscapedCommasSeparateLengthsInAClassDefOnly() {
        Assert.Contains("stroke-dasharray=\"5 2\"", Svg("flowchart TD\nA:::c\nclassDef c stroke-dasharray:5\\, 2"));
        Assert.DoesNotContain("stroke-dasharray=", Svg("flowchart TD\nA\nstyle A stroke-dasharray:5\\, 2"));
    }

    [Fact]
    public void NodeDashArray_DirectStyleOverridesClassAndCanReset() {
        const string prefix = "flowchart TD\nA:::dashed\nclassDef dashed stroke-dasharray:9 3\n";
        Assert.Contains("stroke-dasharray=\"9 3\"", Svg(prefix));
        Assert.Contains("stroke-dasharray=\"4 2\"", Svg(prefix + "style A stroke-dasharray:4 2"));
        Assert.DoesNotContain("stroke-dasharray=", Svg(prefix + "style A stroke-dasharray:none"));
        Assert.DoesNotContain("stroke-dasharray=", Svg(prefix + "style A stroke-dasharray:0"));
    }

    [Fact]
    public void NodeDashArray_ScalesWithTheScene() {
        PixelScene scene = MermaidDiagram.Arrange("flowchart TD\nA\nstyle A stroke-dasharray:7 3", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions { Scale = 2 });
        Assert.Contains("stroke-dasharray=\"14 6\"", svg);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void NodeDashArray_RasterizesVisibleGaps(int scale) {
        const string source = "flowchart TD\nA[Long enough label]\nstyle A stroke-dasharray:8 6";
        PixelCommand border = Assert.Single(Scene(source).Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && command.Pattern is not null);
        var raster = new RgbaRaster();
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Rasterize(raster, new RasterOptions { Scale = scale, Labels = RasterLabels.Overlay });
        int x = (int)(border.A.X * scale), y = (int)(border.A.Y * scale);
        Assert.True(ImagingSamples.Alpha(raster, x + (3 * scale), y) > 0);
        Assert.Equal(0, ImagingSamples.Alpha(raster, x + (10 * scale), y));
        Assert.True(ImagingSamples.Alpha(raster, x + (17 * scale), y) > 0);
    }

    [Theory]
    [InlineData("stateDiagram-v2\nA --> B\nstyle A stroke-dasharray:7 3")]
    [InlineData("classDiagram\nA --> B\nstyle A stroke-dasharray:7 3")]
    [InlineData("erDiagram\nA ||--o{ B : x\nstyle A stroke-dasharray:7 3")]
    [InlineData("block\na\nstyle a stroke-dasharray:7 3")]
    [InlineData("flowchart TD\nsubgraph G [Group]\nA\nend\nstyle G stroke-dasharray:7 3")]
    public void NodeDashArray_AppliesToGraphFamilies(string source) =>
        Assert.Contains("stroke-dasharray=\"7 3\"", Svg(source));

    [Theory]
    [InlineData("5\\,")]
    [InlineData("5 -1")]
    [InlineData("-3% 5")]
    [InlineData("0% 0vw")]
    [InlineData("3q")]
    public void NodeDashArray_UnsupportedPatternsAreNotDrawn(string value) =>
        Assert.DoesNotContain("stroke-dasharray=", Svg($"flowchart TD\nA\nstyle A stroke-dasharray:{value}"));

    [Fact]
    public void LinkStyles() {
        string svg = Svg("flowchart LR\nA --> B\nB -- text --> C\nlinkStyle default stroke:#111213\nlinkStyle 1 stroke:#212223,color:#313233");
        foreach (string color in new[] { "#111213", "#212223", "#313233" })
            Assert.Contains(color, svg, StringComparison.OrdinalIgnoreCase);
        svg = Svg("flowchart LR\nA --> B\nlinkStyle 0 stroke:#212223\nlinkStyle default stroke:#111213");
        Assert.DoesNotContain("#111213", svg, StringComparison.OrdinalIgnoreCase);
        // Mermaid 13 rejects a style for a link that does not exist.
        using (var context = new MermaidParserContext())
            Assert.Equal(DiagnosticCode.InvalidLinkStyle, Assert.Single(context.Parse("flowchart LR\nA --> B\nlinkStyle 7 stroke:#212223").Diagnostics.ToArray()).Code);
        // An opacity is drawn, and one of the stroke alone; a corner a line does not have is not.
        Scene("flowchart LR\nA --> B\nlinkStyle 0 interpolate basis stroke:#212223,opacity:0.5", reported: 0);
        Scene("flowchart LR\nA --> B\nlinkStyle 0 interpolate basis stroke:#212223,stroke-opacity:0.5", reported: 0);
        Scene("flowchart LR\nA --> B\nlinkStyle 0 interpolate basis stroke:#212223,rx:5", reported: 1);
        // Mermaid 13 draws every d3 curve name; an unknown one is reported.
        Scene("flowchart LR\nA --> B\nlinkStyle 0 interpolate cardinal stroke:#212223", reported: 0);
        Scene("flowchart LR\nA --> B\nlinkStyle 0 interpolate bogus stroke:#212223", reported: 1);
    }

    [Theory]
    [InlineData("flowchart LR", "7 3", "7 3")]
    [InlineData("swimlane-beta LR", "5px", "5 5")]
    [InlineData("flowchart LR", "9 4 1", "9 4 1 9 4 1")]
    public void LinkDashArray_RendersRequestedPattern(string header, string value, string expected) {
        string source = $"{header}\nA --> B\nlinkStyle 0 stroke-dasharray:{value}";
        PixelCommand edge = Assert.Single(Scene(source).Commands, static command => command.Kind == PixelCommandKind.StrokeBezier);
        Assert.True(edge.Dotted);
        Assert.Contains($"stroke-dasharray=\"{expected}\"", Svg(source));
        string scaled = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions { Scale = 2 });
        Assert.Contains($"stroke-dasharray=\"{string.Join(' ', expected.Split(' ').Select(static length => int.Parse(length, System.Globalization.CultureInfo.InvariantCulture) * 2))}\"", scaled);
    }

    [Theory]
    [InlineData("flowchart LR", "none")]
    [InlineData("flowchart LR", "0")]
    [InlineData("swimlane-beta LR", "none")]
    [InlineData("swimlane-beta LR", "0")]
    public void LinkDashArray_OverridesAndResets(string header, string reset) {
        string source = $"{header}\nA -.-> B\nB --> C\nC --> D\nlinkStyle default stroke-dasharray:8 3\nlinkStyle 0 stroke-dasharray:{reset}\nlinkStyle 1 stroke-dasharray:2 6";
        PixelCommand[] edges = [.. Scene(source).Commands.Where(static command => command.Kind == PixelCommandKind.StrokeBezier)];
        Assert.Equal(3, edges.Length);
        Assert.False(edges[0].Dotted);
        Assert.Null(edges[0].Pattern);
        Assert.Equal((2f, 6f), edges[1].Pattern);
        Assert.Equal((8f, 3f), edges[2].Pattern);
    }

    [Theory]
    [InlineData("8 3 9\\, 4")]
    [InlineData("9\\, 4")]
    public void LinkDashArray_UnsupportedPatternReportsAndKeepsPreviousStyle(string value) {
        string source = $"flowchart LR\nA --> B\nlinkStyle default stroke-dasharray:8 3\nlinkStyle 0 stroke-dasharray:{value}";
        PixelCommand edge = Assert.Single(Scene(source, reported: 1).Commands, static command => command.Kind == PixelCommandKind.StrokeBezier);
        Assert.Equal((8f, 3f), edge.Pattern);
    }

    // 13.0.0 writes a negative length, which a browser does not draw as a pattern: the line is solid, the dotted one too.
    [Theory]
    [InlineData("A --> B")]
    [InlineData("A -.-> B")]
    public void LinkDashArray_NegativeLengthsAreASolidLine(string edge) {
        PixelCommand line = Assert.Single(Scene($"flowchart LR\n{edge}\nlinkStyle default stroke-dasharray:8 3\nlinkStyle 0 stroke-dasharray:5 -1").Commands, static command => command.Kind == PixelCommandKind.StrokeBezier);
        Assert.False(line.Dotted);
        Assert.Null(line.Pattern);
    }

    [Fact]
    public void LinkDashArray_UnsupportedPatternReportsDeclarationAndKeepsDottedEdge() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart LR\nA -.-> B\nlinkStyle 0 stroke-dasharray:9\\, 4");
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered && document.Text(diagnostic.Span) is "stroke-dasharray:9\\, 4");
        PixelCommand edge = Assert.Single(Scene("flowchart LR\nA -.-> B\nlinkStyle 0 stroke-dasharray:9\\, 4", reported: 1).Commands, static command => command.Kind == PixelCommandKind.StrokeBezier);
        Assert.True(edge.Dotted);
        Assert.Equal((2f, 2f), edge.Pattern);
    }

    // ----- quadrant

    [Fact]
    public void QuadrantPointStyles() {
        string svg = Svg("quadrantChart\nA: [0.1, 0.2] color: #102030, radius: 20, stroke-color: #405060, stroke-width: 3px\nB:::c: [0.5, 0.5]\nclassDef c color: #708090");
        foreach (string color in new[] { "#102030", "#405060", "#708090" })
            Assert.Contains(color, svg, StringComparison.OrdinalIgnoreCase);
        // A point's own style wins over its class's.
        svg = Svg("quadrantChart\nB:::c: [0.5, 0.5] color: #102030\nclassDef c color: #708090");
        Assert.DoesNotContain("#708090", svg, StringComparison.OrdinalIgnoreCase);
    }

    // ----- gantt

    private const string Gantt = "gantt\ndateFormat YYYY-MM-DD\naxisFormat %m-%d\n";

    [Fact]
    public void GanttInclusiveEndDates_AddADay() {
        Assert.DoesNotContain("01-06", Labels(Gantt + "tickInterval 1day\nA: a, 2026-01-01, 2026-01-05"));
        Assert.Contains("01-06", Labels(Gantt + "tickInterval 1day\ninclusiveEndDates\nA: a, 2026-01-01, 2026-01-05"));
    }

    // 2026-01-09 is a Friday.
    [Theory]
    [InlineData("excludes weekends", "01-13")]
    [InlineData("excludes weekends\nweekend friday", "01-12")] // the start on an excluded Friday stays; Saturday pushes the end
    [InlineData("excludes weekends\nincludes 2026-01-10", "01-12")]
    [InlineData("excludes weekends\nincludes 2026-01-10, 2026-01-11", "01-11")]
    public void GanttExcludedDays(string settings, string end, string start = "01-09") {
        List<string> labels = Labels(Gantt + "tickInterval 1day\n" + settings + "\nA: a, 2026-01-09, 2d");
        Assert.Equal(end, labels.Where(static label => label.Length == 5).Max(StringComparer.Ordinal));
        Assert.Equal(start, labels.Where(static label => label.Length == 5).Min(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("1day", "01-02", true)]
    [InlineData("1week", "01-04", true)] // a Sunday, Mermaid's gantt.weekday
    [InlineData("1week", "01-05", false)]
    [InlineData("1week\nweekday monday", "01-05", true)]
    [InlineData("1week\nweekday monday", "01-04", false)]
    [InlineData("1month", "02-01", true)]
    [InlineData("1month", "01-05", false)]
    public void GanttTickInterval(string setting, string label, bool shown) =>
        Assert.Equal(shown, Labels(Gantt + $"tickInterval {setting}\nA: a, 2026-01-01, {(setting == "1day" ? 4 : 40)}d").Contains(label));

    // Mermaid 13 takes the statement, else `gantt.tickInterval`; the statement's weekday, else `gantt.weekday` (diagram-gantt
    // layout/parts.ts ticksFor). Configuration is a string that is not empty; a weekday it doesn't know (case too) is Sunday.
    [Theory]
    [InlineData("---\nconfig:\n  gantt:\n    tickInterval: 1week\n---\n", "", "01-04", true)]
    [InlineData("---\nconfig:\n  gantt:\n    tickInterval: 1week\n    weekday: monday\n---\n", "", "01-05", true)]
    [InlineData("---\nconfig:\n  gantt:\n    tickInterval: 1week\n    weekday: monday\n---\n", "", "01-04", false)]
    [InlineData("---\nconfig:\n  gantt:\n    tickInterval: 1week\n    weekday: Monday\n---\n", "", "01-04", true)]
    [InlineData("---\nconfig:\n  gantt:\n    tickInterval: 1week\n    weekday: monday\n---\n", "weekday wednesday\n", "01-07", true)]
    [InlineData("%%{init: {\"gantt\": {\"tickInterval\": \"1month\"}}}%%\n", "", "02-01", true)]
    [InlineData("%%{init: {\"gantt\": {\"tickInterval\": \"1month\"}}}%%\n", "", "01-11", false)] // automatic ticks would be weekly
    [InlineData("%%{init: {\"gantt\": {\"tickInterval\": \"1month\"}}}%%\n", "tickInterval 1week\n", "01-04", true)]
    [InlineData("%%{init: {\"gantt\": {\"tickInterval\": \"1month\"}}}%%\n", "tickInterval sometimes\n", "01-11", true)] // the statement wins: automatic ticks
    [InlineData("%%{init: {\"gantt\": {\"tickInterval\": \"01month\"}}}%%\n", "", "01-11", true)]
    [InlineData("%%{init: {\"gantt\": {\"tickInterval\": 7, \"weekday\": \"monday\"}}}%%\n", "tickInterval 1week\n", "01-05", true)]
    public void GanttTickInterval_FromConfiguration(string configuration, string statements, string label, bool shown) =>
        Assert.Equal(shown, Labels(configuration + Gantt + statements + "A: a, 2026-01-01, 40d", statements.StartsWith("tickInterval s", StringComparison.Ordinal) ? 1 : 0).Contains(label));

    [Theory]
    [InlineData("tickInterval 1millisecond", 0)] // too many: the ticks that fit
    [InlineData("tickInterval 999999999week", 0)]
    [InlineData("tickInterval sometimes", 1)]
    [InlineData("includes never", 1)]
    [InlineData("todayMarker stroke-width:5px", 0)]
    [InlineData("click a href \"https://x\"", 0)] // kept as a link on task a
    public void GanttSettings_NeverStopTheDrawing(string setting, int reported) =>
        Assert.Contains("A task", Labels(Gantt + "A task: a, 2026-01-01, 4d\n" + setting, reported));

    [Fact]
    public void GanttTopAxis_RepeatsTheLabels() =>
        Assert.Equal(2, Labels(Gantt + "topAxis\ntickInterval 1day\nA: a, 2026-01-01, 4d").Count(static label => label == "01-01"));

    /// <summary>The top axis writes its dates in the room over the rows, which stay where they are (13.0.0 layout/parts.ts axesOf).</summary>
    [Fact]
    public void GanttTopAxis_KeepsTheRowsInPlace() {
        const string Task = "tickInterval 1day\nA: a, 2026-01-01, 4d";
        Assert.Equal(Place(Gantt + Task, "A").Y, Place(Gantt + "topAxis\n" + Task, "A").Y);
    }

    /// <summary>13.0.0 packs by start, and a milestone's label that fits its square leaves the line free (layout/rows.ts, bars.ts).</summary>
    [Fact]
    public void GanttCompact_PacksByStartAndSharesAMilestonesLine() {
        const string Source = "%%{init: {\"gantt\": {\"displayMode\": \"compact\"}}}%%\n" + Gantt +
            "C: c, 2026-01-20, 4d\nA: a, 2026-01-01, 4d\n0: milestone, m, 2026-01-12, 0d\nB: b, 2026-01-02, 4d";
        float line = Place(Source, "A").Y;
        Assert.Equal(line, Place(Source, "0").Y);
        Assert.Equal(line, Place(Source, "C").Y);
        Assert.True(Place(Source, "B").Y > line);
    }

    /// <summary>A name of three lines does not raise its row; names that would cover each other part (deliberate).</summary>
    [Fact]
    public void GanttSectionNames_KeepRowsUnlessTheyWouldTouch() {
        const string Tail = "section S\nB: b, 2026-01-02, 1d";
        float Pitch(string source) => Place(Gantt + source, "B").Y - Place(Gantt + source, "A").Y;
        Assert.Equal(24, Pitch("section L1<br>L2<br>L3\nA: a, 2026-01-01, 4d\n" + Tail), 0.1f);
        const string Both = "section L1<br>L2<br>L3\nA: a, 2026-01-01, 4d\nsection M1<br>M2<br>M3\nB: b, 2026-01-02, 1d";
        Assert.True(Place(Gantt + Both, "M1").Y - Place(Gantt + Both, "L3").Y >= 11);
    }

    [Fact]
    public void GanttCompact_SharesLines() {
        const string Tasks = "A: a, 2026-01-01, 4d\nB: b, after a, 4d\nC: c, 2026-01-02, 4d";
        Assert.NotEqual(Place(Gantt + Tasks, "A").Y, Place(Gantt + Tasks, "B").Y);
        // Mermaid 13 has no `displayMode` statement: the mode is configuration.
        const string Compact = "%%{init: {\"gantt\": {\"displayMode\": \"compact\"}}}%%\n" + Gantt;
        Assert.Equal(Place(Compact + Tasks, "A").Y, Place(Compact + Tasks, "B").Y);
        Assert.NotEqual(Place(Compact + Tasks, "A").Y, Place(Compact + Tasks, "C").Y);
    }

    // ----- the rest

    [Theory]
    [InlineData("architecture-beta\nservice a(logos:aws-s3)[S3]", "S3", 1)]
    [InlineData("architecture-beta\ngroup g(cloud)[G]\nservice a(server)[A] in g\nservice b(disk)[B]\na{group}:R --> L:b", "B", 0)]
    [InlineData("architecture-beta\nservice a(server)[A]\nservice b(disk)[B]\na{group}:R --> L:b{group}", "B", 0)]
    [InlineData("kanban\n  t[Todo]@{ ticket: X }\n    a[Card]@{ colour: red }", "Card", 2)]
    [InlineData("mindmap\n  r)Cloud(\n    a))Bang((\n", "Bang", 0)]
    [InlineData("mindmap\n  r[\"a [b] {c}\"]\n", "a [b] {c}", 0)]
    [InlineData("mindmap\n  r[R]\n  ::icon(fa fa-nothing)\n  :::big", "R", 2)]
    [InlineData("C4Context\nPerson(a, \"Anna\", \"Buys\", \"sprite\", \"tag\", \"link\")", "Anna", 1)]
    [InlineData("C4Context\nPerson(a, \"Anna\", $link=\"x\", $descr=\"Buys\")", "Buys", 1)]
    [InlineData("C4Context\nPerson(a, \"Anna\")\nUpdateLayoutConfig($c4ShapeInRow=\"3\")", "Anna", 0)]
    [InlineData("C4Context\nPerson(a, \"Anna\")\nPerson(b, \"Ben\")\nRel(a, b, \"Knows\", $techn=\"HTTP\", $tags=\"x\")", "Knows", 1)]
    [InlineData("C4Context\nPerson(a, \"Anna\")\nPerson(b, \"Ben\")\nRel(a, b, \"Knows\", $techn=\"HTTP\", $tags=\"x\")", "[HTTP]", 1)]
    public void IsDrawn(string source, string label, int reported) => Assert.Contains(label, Labels(source, reported));

    [Fact]
    public void C4NamedArguments_GoToTheirPlaces() =>
        Assert.Equal(["DB", "[Container: SQL]", "Keeps"], Labels("C4Container\nContainerDb(d, \"DB\", $descr=\"Keeps\", $techn=\"SQL\")"));

    [Fact]
    public void C4Styles() {
        const string Source = "C4Context\nPerson(a, \"Anna\")\nBoundary(s, \"S\") {\nPerson(b, \"Ben\")\n}\nRel(a, b, \"Knows\")\n";
        string svg = Svg(Source + "UpdateRelStyle(a, b, $textColor=\"#102030\", $lineColor=\"#405060\")\nUpdateElementStyle(s, $borderColor=\"#708090\")\nUpdateElementStyle(b, \"#a0b0c0\")");
        foreach (string color in new[] { "#102030", "#405060", "#708090", "#a0b0c0" })
            Assert.Contains(color, svg, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Svg(Source), Svg(Source + "UpdateRelStyle(a, nobody, $lineColor=\"red\")"));
    }

    // ----- shapes

    [Theory]
    [InlineData(201)]
    [InlineData(202)]
    public void CloudsAndBangs_ContainTheirLabels(int kind) {
        Span<Vector2> points = stackalloc Vector2[PixelShapes.MaxPoints];
        foreach (Vector2 label in new[] { new Vector2(4, 8), new(60, 18), new(400, 18), new(30, 300), new(900, 500) }) {
            Vector2 size = PixelShapes.Size((ShapeKind)kind, label, 8), half = label / 2;
            Span<Vector2> outline = points[..PixelShapes.Outline((ShapeKind)kind, Vector2.Zero, size, points)];
            foreach (Vector2 point in outline)
                Assert.True(MathF.Abs(point.X) <= (size.X / 2) + 0.1f && MathF.Abs(point.Y) <= (size.Y / 2) + 0.1f, $"{point} is outside {size}.");
            for (int i = 0; i < outline.Length; i++) {
                Vector2 next = outline[(i + 1) % outline.Length];
                for (int step = 0; step < 4; step++) {
                    Vector2 point = Vector2.Lerp(outline[i], next, step / 4f);
                    Assert.False(MathF.Abs(point.X) < half.X && MathF.Abs(point.Y) < half.Y, $"{point} is inside the label {label}.");
                }
            }
        }
    }
    [Fact]
    public void GanttClicks_LinkTheLatestEarlierTaskWithTheId() {
        PixelScene scene = MermaidDiagram.Arrange("""
            gantt
            dateFormat YYYY-MM-DD
            click a1 href "/early"
            a :a1, 2024-01-01, 1d
            b :b1, 2024-01-02, 1d
            click a1,zz href "/a"
            click b1 call go(1)
            c :c1, 2024-01-03, 1d
            click c1 href "/c"
            """, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        ScenePart a = scene.Parts.Single(static part => part.Id == "a1"), b = scene.Parts.Single(static part => part.Id == "b1");
        Assert.Equal("/a", a.Link?.Url);
        Assert.Null(a.Link?.Target);
        Assert.Null(b.Link);
        Assert.Equal("go", Assert.Single(b.Callbacks).Name);
        Assert.Equal("/c", scene.Parts.Single(static part => part.Id == "c1").Link?.Url);
        Assert.Equal("1", b.Callbacks[0].Arguments);
    }

    [Theory]
    [InlineData("pie\n", "pie title Own\n")]
    [InlineData("radar-beta\naxis a, b, c\n", "radar-beta\ntitle Own\naxis a, b, c\n")]
    public void ChartHeading_FallsBackToTheFrontMatterTitle(string body, string titled) {
        Assert.Equal("Front", MermaidDiagram.Arrange("---\ntitle: Front\n---\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Heading);
        Assert.Equal("Own", MermaidDiagram.Arrange("---\ntitle: Front\n---\n" + titled, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Heading);
    }

    private static string[] Texts(string source, ScenePartKind kind) =>
        [.. MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Parts.Where(part => part.Kind == kind).Select(static part => part.Text)];

    [Fact]
    public void SequenceText_EndsAtAHashThatStartsNoEntity() {
        PixelScene scene = MermaidDiagram.Arrange("sequenceDiagram\nA#b->>B: x # y\nNote over A#b: n # z\nopt q # c\nA#b->>B: e #35; f\nend", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(["x", "e # f"], scene.Parts.Where(static part => part.Kind == ScenePartKind.Edge).Select(static part => part.Text));
        Assert.Equal("n", Assert.Single(scene.Parts, static part => part.Kind == ScenePartKind.Note).Text);
        Assert.Equal("opt q", Assert.Single(scene.Parts, static part => part.Kind == ScenePartKind.Group).Text);
        Assert.Contains(scene.Parts, static part => part.Kind == ScenePartKind.Node && part.Text == "A#b");
    }

    [Fact]
    public void RequirementRiskAndVerification_AreDrawnAsMermaidSpellsThem() {
        string label = Texts("requirementDiagram\nREQUIREMENT A {\nID: 1\nRISK: HIGH\nVERIFYMETHOD: DEMONSTRATION\n}\nrequirement \"c #9829; d\" {\n}", ScenePartKind.Node)[0];
        Assert.EndsWith("Risk: High\nVerification: Demonstration", label);
        Assert.Equal("<<Requirement>>\nc ♥ d", Texts("requirementDiagram\nrequirement \"c #9829; d\" {\n}", ScenePartKind.Node)[0]);
    }

    [Fact]
    public void TimelineHashComments_EndAPeriodAndABareTitleTakesTheNextLine() {
        PixelScene scene = MermaidDiagram.Arrange("timeline\n# a whole line\n2002 # after : x\n2003 : #tag : y#\ntitle\nfoo", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(["2002", "2003", "#tag", "y#"], scene.Parts.Where(static part => part.Kind == ScenePartKind.Node).Select(static part => part.Text));
        Assert.Equal("foo", scene.Heading);
    }

    [Fact]
    public void JourneyPeople_EndAtTheNextColon() =>
        Assert.Equal(["E: 5 (a)", "F: 5"], Texts("journey\nE: 5: a: b: c\nF: 5::x", ScenePartKind.Node));

    [Fact]
    public void C4Relations_NumberDynamicDiagramsAndLeaveDescriptionsOut() {
        Assert.Equal(["1: x", "2: back [HTTP]"], Texts("C4Dynamic\nPerson(a, \"A\")\nPerson(b, \"B\")\nBiRel(a, b, \"x\", $descr=\"d\")\nRelIndex(7, b, a, \"back\", \"HTTP\", \"how\")", ScenePartKind.Edge));
        Assert.Equal(["uses"], Texts("C4Context\nPerson(a, \"A\")\nPerson(b, \"B\")\nRel(a, b, \"uses\", $descr=\"how\")", ScenePartKind.Edge));
        Assert.Equal(["A\n[Person]"], Texts("C4Context\nPerson(a, \"A\", $=\"v\")", ScenePartKind.Node));
    }

    [Fact]
    public void RadarQuotedLabels_TakeEscapes() =>
        Assert.Equal(["a\"b", "c'd", "e\nf", "g\\", "x\"]y"],
            Texts("radar-beta\naxis A[\"a\\\"b\"], B['c\\'d'], C[\"e\\nf\"], D[\"g\\\\\"], E[\"x\\\"]y\"]", ScenePartKind.Group));

    [Theory]
    [InlineData("timeline")]
    [InlineData("timeline TD")]
    public void TimelineSectionsWithoutPeriods_KeepAnEmptyColumn(string header) {
        PixelScene scene = MermaidDiagram.Arrange(header + "\nsection A\nsection B\n2002 : b\nsection C",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        ScenePart[] groups = [.. scene.Parts.Where(static part => part.Kind == ScenePartKind.Group)];
        Assert.Equal(["A", "B", "C"], groups.Select(static part => part.Text));
        Assert.Equal(["2002", "b"], scene.Parts.Where(static part => part.Kind == ScenePartKind.Node).Select(static part => part.Text));
    }

    private static string[] SvgTexts(string source) =>
        [.. System.Xml.Linq.XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions()))
            .Descendants().Where(static element => element.Name.LocalName == "text").Select(static element => element.Value)];

    [Fact]
    public void QuadrantAxesAndLabels_ReadAsMermaidReadsThem() {
        string[] texts = SvgTexts("quadrantChart\nx-axis A ---> B\nx-axis C -->\ny-axis D ------> E\ny-axis F\nquadrant-1 \"a\" b\nquadrant-2 \"`md`\" tail\n");
        Assert.Contains("C ⟶", texts);
        Assert.Contains("B", texts);
        Assert.Contains("F", texts);
        Assert.Contains("E", texts);
        Assert.Contains("a b", texts);
        Assert.Contains("md tail", texts);
        Assert.DoesNotContain(texts, static text => text.Contains('-') || text.Contains('"'));
    }

    [Fact]
    public void KanbanRepeatedColumnIds_ShareOneColumn() {
        PixelScene scene = MermaidDiagram.Arrange("kanban\ndocs\n  a@{ label: 'it''s' }\ndocs\n  b\nx[docs]\n  \uFEFFc", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(["docs", "x"], scene.Parts.Where(static part => part.Kind == ScenePartKind.Group).Select(static part => part.Id));
        Assert.Equal(["it's", "b", "c"], scene.Parts.Where(static part => part.Kind == ScenePartKind.Node).Select(static part => part.Text));
    }

    [Fact]
    public void KanbanRepeatedColumnWithAShape_TakesTheLastLabel() {
        // e2e kanban/pr-check/columns-only-multiple-sections.mmd (Mermaid 13 D855): the column stays where it was first
        // written and takes the label of the last definition with a shape; a bare repeat keeps it.
        PixelScene scene = MermaidDiagram.Arrange("kanban\n  id1[Todo]\n  docs[Create Documentation]\n  id2\n  docs[Create Blog about the new diagram]\n  id1", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(["Todo", "Create Blog about the new diagram", "id2"], scene.Parts.Where(static part => part.Kind == ScenePartKind.Group).Select(static part => part.Text));
    }

    [Fact]
    public void MindmapIndentation_CountsTabsAsOneColumnAndTakesByteOrderMarks() {
        PixelScene scene = MermaidDiagram.Arrange("mindmap\nroot\n  a\n\tb\n\t\tc\n \uFEFFd", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        ScenePart[] parts = [.. scene.Parts];
        int Index(string text) => Array.FindIndex(parts, part => part.Kind == ScenePartKind.Node && part.Text == text);
        (int, int)[] edges = [.. parts.Where(static part => part.Kind == ScenePartKind.Edge).Select(static part => (part.From, part.To))];
        Assert.Equal([(Index("root"), Index("a")), (Index("root"), Index("b")), (Index("b"), Index("c")), (Index("b"), Index("d"))], edges);
    }

    [Fact]
    public void PacketLabels_TakeLangiumEscapes() =>
        Assert.Equal(["0-0: a\"b", "1-1: c'd", "2-2: e\\", "3-3: f\ng h", "4-4: ij", "5-5: xq", "6-6: k l mn"],
            Texts("packet\n0: \"a\\\"b\"\n1: 'c\\'d'\n2: \"e\\\\\"\n3: \"f\\ng\\th\"\n4: \"i\\bj\"\n5: \"\\x\\q\"\n6: \"k\\vl\\fm\\0n\"", ScenePartKind.Node));

    // Mermaid 13 reads these labels by its label rule: a \n escape and a written \n (\\n in the string) both break the line.
    [Theory]
    [InlineData("radar-beta\naxis A[\"Lo\\nng\"], B, C\ncurve c[\"Cu\\\\nrve\"]{1, 2, 3}", "Lo|ng|Cu|rve")]
    [InlineData("packet\n0-15: \"Source\\nPort\"\n16-31: \"Dest\\\\nAddr\"", "Source|Port|Dest|Addr")]
    [InlineData("wardley-beta\ncomponent \"Cu\\np\" [0.5, 0.6]\nnote \"No\\\\nte\" [0.3, 0.3]", "Cu|p|No|te")]
    public void Mermaid13_LabelsBreakAtAWrittenLineBreak(string source, string lines) {
        string[] texts = [.. System.Xml.Linq.XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions()))
            .Descendants().Where(static element => element.Name.LocalName == "text").Select(static element => element.Value)];
        Assert.All(lines.Split('|'), line => Assert.Contains(line, texts));
        Assert.DoesNotContain(texts, static text => text.Contains('\n') || text.Contains('\\'));
    }

    [Fact]
    public void StateDescriptions_EndAtASemicolonThatClosesNoEntity() =>
        Assert.Equal(["mystyle:#1 here", "a # b & c"],
            Texts("stateDiagram-v2\nA : mystyle:#1 here;\nB : a #35; b &amp; c", ScenePartKind.Node));

    [Theory]
    [InlineData("radar-beta\naxis A")]
    [InlineData("radar-beta\naxis A\ncurve c{A 1}")]
    [InlineData("radar-beta\naxis A, B\ncurve c{1, 2}")]
    public void RadarWithFewerThanThreeAxes_IsDrawn(string source) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.DoesNotContain("NaN", FlatSvg.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        Assert.NotEmpty(scene.Parts.Where(static part => part.Kind == ScenePartKind.Group));
    }

    [Theory]
    [InlineData("radar-beta\naxis A, B, C\ncurve c{C: 3, A: 1, B: 2, A: 9}")]
    [InlineData("radar-beta\naxis ax1, ax1\ncurve c{ax1 1, ax2 2}")]
    [InlineData("radar-beta\naxis A, B\ncurve c{1, 2}\nticks 0")]
    [InlineData("radar-beta\naxis A, B\ncurve c{1, 2}\nticks 40")]
    [InlineData("radar-beta\naxis A, B\ncurve c{1, 2}\nmax 3\nmin 3")]
    [InlineData("radar-beta\naxis A, B\ncurve c{1, 2}\nmin 50")]
    [InlineData("radar-beta\naxis A, B\nmax 1\nmin 5")]
    [InlineData("radar-beta\ncurve c{1, 2}")]
    [InlineData("radar-beta\nticks 32")]
    public void RadarOptionsAndCurves_AreDrawnAsMermaidDrawsThem(string source) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.DoesNotContain("NaN", FlatSvg.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    [Fact]
    public void RadarWithManyCurves_IsDrawn() {
        string source = "radar-beta\naxis A, B" + string.Concat(Enumerable.Range(0, 14).Select(static i => $"\ncurve c{i}{{1, 2}}"));
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(16, scene.Parts.Count(static part => part.Kind == ScenePartKind.Group));
    }

    [Theory]
    [InlineData(5, 0, 10, 0.5)]
    [InlineData(200, 10, 100, 1)]
    [InlineData(0, 10, 100, 0)]
    [InlineData(1, 3, 3, 0)]
    [InlineData(1, 5, 1, 1)]
    [InlineData(9, 5, 1, 1)]
    public void RadarShare_FollowsMermaidsRelativeRadius(double value, double minimum, double maximum, double expected) =>
        Assert.Equal(expected, Diagramma.Charts.ChartView.RadarShare(value, minimum, maximum));

    [Theory]
    [InlineData("requirementDiagram")]
    [InlineData("requirementDiagram\na - traces -> b")]
    [InlineData("requirementDiagram\nstyle a fill:red\ndirection LR")]
    public void RequirementDiagramWithNoBoxes_IsAnEmptyDrawing(string source) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.DoesNotContain(scene.Parts, static part => part.Kind is ScenePartKind.Node or ScenePartKind.Edge);
    }

    [Theory]
    [InlineData("journey")]
    [InlineData("journey\ntitle x")]
    [InlineData("journey\ntitle a b\nsection S")]
    public void JourneyWithNoTasks_IsItsTitleAlone(string source) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.DoesNotContain(scene.Parts, static part => part.Kind is ScenePartKind.Node or ScenePartKind.Edge);
    }

    [Theory]
    [InlineData("block\n  classDef DEFAULTS fill:red")]
    [InlineData("ishikawa\n")]
    [InlineData("kanban\n")]
    [InlineData("mindmap\n   \n\n  ")]
    public void DiagramWithNothingInIt_IsAnEmptyDrawing(string source) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.DoesNotContain(scene.Parts, static part => part.Kind is ScenePartKind.Node or ScenePartKind.Edge);
    }

    [Fact]
    public void GitGraphWithNoCommit_DrawsItsBranches() =>
        Assert.Equal(["main", "new"], Texts("gitGraph:\nbranch new\ncheckout new\n", ScenePartKind.Group));

    [Theory]
    [InlineData("treemap\n\"Root\"", new[] { "Root" })]
    [InlineData("treemap\n\"s\"\n\"t\"\n  \"u\"\n  \"a\": 4\n\"b\": 2", new[] { "s", "t", "u" })]
    public void TreemapSectionWithNoItem_IsAnEmptySection(string source, string[] sections) {
        Assert.Equal(sections, Texts(source, ScenePartKind.Group));
        Assert.DoesNotContain("NaN", FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("treemap\nclassDef big\n\"a\": 1\n\"b\": 2", new[] { "b" })]
    [InlineData("treemap\n\"a\": 1\nclassDef big", new[] { "a" })]
    [InlineData("treemap\nclassDef big;\n\"a\": 1", new[] { "a" })]
    public void TreemapClassDefWithNoStyles_TakesTheNextLineAsMermaidDoes(string source, string[] items) =>
        Assert.Equal(items, Texts(source, ScenePartKind.Node));

    [Theory]
    [InlineData("a\tb", "a b")]
    [InlineData("a\vb\fc", "a b c")]
    [InlineData("a\u0085b", "a b")]
    [InlineData("a\r\nb", "a\nb")]
    [InlineData("a&#9;b", "a b")]
    [InlineData("plain", "plain")]
    public void WhiteSpaceControls_DecodeToASpace(string text, string expected) {
        Assert.Equal(expected, MermaidText.Decode(text));
        var writer = new System.Buffers.ArrayBufferWriter<char>();
        MermaidText.Decode(text, writer);
        Assert.Equal(expected, writer.WrittenSpan.ToString());
    }

    [Theory]
    [InlineData("pie\n\"a\tb\": 1", "a b")]
    [InlineData("cynefin-beta\ntitle a\t\tb")]
    [InlineData("treeView-beta\n  a\tb", "a b")]
    public void TabsInLabels_AreDrawnAsSpaces(string source, string? label = null) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        if (label is not null)
            Assert.Contains(scene.Parts, part => part.Text == label);
    }

    [Theory]
    [InlineData("pie\n\"&#27;[2J\": 1", "[2J")]
    [InlineData("flowchart TD\nA[\"&#27;[2J\"] --> B", "[2J")]
    [InlineData("flowchart TD\nA[\"a&#0;b&#127;c&#x9f;d\"] --> B", "a\uFFFDbcd")]
    public void Controls_AreDroppedAsMermaidDrawsThem(string source, string label) =>
        Assert.Contains(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Parts, part => part.Text == label);

    [Theory]
    [InlineData("class a, b,c ,d e", new[] { "a", "b", "c", "d" }, new[] { "e" })]
    [InlineData("class a, c", new[] { "a" }, new[] { "c" })]
    [InlineData("class a,b, e", new[] { "a", "b" }, new[] { "e" })]
    [InlineData("class CUSTOMER first, second, third", new[] { "CUSTOMER" }, new[] { "first", "second", "third" })]
    public void ClassLists_MaySpaceTheirCommas(string line, string[] ids, string[] classes) {
        var registry = new StyleDirectives.StyleRegistry(lenient: true);
        foreach (string name in classes)
            Assert.True(registry.Parse($"classDef {name} fill:#123456"));
        Assert.True(registry.Parse(line));
        foreach (string id in ids)
            Assert.False(registry.Resolve(id, null).Fill.IsDefault, id);
        Assert.True(registry.Resolve("other", null).Fill.IsDefault);
    }

    [Fact]
    public void QuotedStyleIds_AreUnquoted() {
        var registry = new StyleDirectives.StyleRegistry(lenient: true);
        Assert.True(registry.Parse("style \"a b\",c fill:#123456"));
        Assert.False(registry.Resolve("a b", null).Fill.IsDefault);
        Assert.False(registry.Resolve("c", null).Fill.IsDefault);
        Assert.False(registry.Parse("style \"\" fill:#123456"));
    }

    [Theory]
    [InlineData("style A fill#969")]
    [InlineData("style A red,fill:#123456")]
    public void DeclarationsWithNoColon_AreSkippedWhenDrawing(string line) {
        Assert.True(new StyleDirectives.StyleRegistry(lenient: true).Parse(line));
        Assert.False(new StyleDirectives.StyleRegistry().Parse(line));
    }

    [Theory]
    [InlineData("stateDiagram-v2\n  note left of A : one #semi; two\n", new[] { "A", "one ; two" })]
    [InlineData("stateDiagram-v2\n  note right of A\n  a\n  END NOTE\n", new[] { "A", "a" })]
    public void NoteOnAStateNothingElseNames_DrawsTheState(string source, string[] texts) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        foreach (string text in texts)
            Assert.Contains(scene.Parts, part => part.Text == text);
    }

    [Theory]
    [InlineData("a #semi; b", "a ; b")]
    [InlineData("&lpar;x&rpar; &colon; #lsqb;y#rsqb;", "(x) : [y]")]
    [InlineData("#Tab;x &copy2 &amp &#65 &#x1F600;", "#Tab;x \u00A92 & A \U0001F600")]
    [InlineData("#amp;lt; &amp;", "&lt; &")]
    [InlineData("#unknown; &unknown; &alpha;", "#unknown; &unknown; &alpha;")]
    public void EntityNames_AreDecodedAsMermaid13Does(string text, string expected) => Assert.Equal(expected, MermaidText.Decode(text));

    [Theory]
    [InlineData("xychart\ntitle a; bar [1]", "a")]
    [InlineData("xychart\ntitle \"a; b\"\nbar [1]", "a; b")]
    [InlineData("xychart\ntitle \"a #35; b\"\nbar [1]", "a # b")]
    public void XyChartSemicolon_EndsAStatement(string source, string title) =>
        Assert.Equal(title, MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Heading);

    [Theory]
    [InlineData("block-beta\n  columns 1\n  A:1\n  B:2\n  C:3")]
    [InlineData("block\n  a\n  class a #35;c")]
    public void BlockQuirks_AreDrawn(string source) => Assert.NotNull(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));

    [Theory]
    [InlineData("pie\ntitle style a:#f00;\n\"A\": 1", "pie\ntitle style a:#f00 \n\"A\": 1")]
    [InlineData("x style a:#123; classDef y:#abc;", "x style a:#123; classDef y:#abc ")]
    [InlineData("style a:#1;b;c", "style a:#1;b c")]
    [InlineData("style a: #1;", null)]
    [InlineData("%% style a:#1;", null)]
    [InlineData("a %%{init: {\"a\":\"style\"}}%% :#y;", null)]
    [InlineData("eventmodeling\nstyle a:#1;", null)]
    [InlineData("graph TD\nstyle a b:#1;", "graph TD\nstyle a b:#1 ")]
    [InlineData("graph TD\nstyle a b:#1;c", null)]
    [InlineData("graph TD\na[style x:#1;y]", "graph TD\na[style x:#1 y]")]
    [InlineData("graph TD\na[\"style x:#1;y\"]", "graph TD\na[\"style x:#1 y\"]")]
    public void StyleLineSemicolons_AreDroppedAsMermaidsLexerSeesThem(string source, string? view) {
        char[]? actual = StyleSemicolons.View(source);
        Assert.Equal(view, actual is null ? null : new string(actual));
        using var context = new MermaidParserContext();
        Assert.Equal(source, context.Parse(source).Source);
    }

    /// <summary>Mermaid drops the last <c>;</c> of such a line and refuses it; see deliberate-differences.json.</summary>
    [Theory]
    [InlineData("flowchart TD\na;style a fill:#f96;b-->c")]
    [InlineData("flowchart TD\na;style a fill:#f96,stroke-width:3px;b-->c")]
    [InlineData("flowchart TD\na;classDef k fill:#123456;b-->c")]
    [InlineData("flowchart TD\na;linkStyle default stroke:#f96;b-->c")]
    [InlineData("flowchart TD;a;style a fill:#f96;b;style b fill:#a1b2c3;b-->c")]
    [InlineData("swimlane-beta TB\na;style a fill:#f96;b-->c")]
    [InlineData("agentflow\na;style a fill:#f96;b-->c")]
    [InlineData("agentflow\na;classDef k fill:#f96,stroke-width:3px;b-->c")]
    public void AStatementBehindAStyleWithAColour_IsRead(string source) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(["a", "b", "c"], scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Text).Order());
    }

    /// <summary>Mermaid paints the title above a drawing with <c>textColor</c>; a host's own <see cref="DiagramTheme.Title"/> wins.</summary>
    [Theory]
    [InlineData("flowchart TD\na")]
    [InlineData("swimlane-beta TB\na")]
    [InlineData("agentflow\na")]
    [InlineData("stateDiagram-v2\na")]
    [InlineData("classDiagram\nclass a")]
    [InlineData("erDiagram\na")]
    [InlineData("requirementDiagram\nelement a {\n}")]
    [InlineData("usecase-beta\na(\"a\")")]
    [InlineData("gitGraph\ncommit")]
    [InlineData("gantt\nsection s\nx: 2024-01-01, 1d", "#00ff00", 0x333333)]
    [InlineData("venn-beta\nset A", "#00ff00", 0x333333)]
    public void TitleAboveADrawing_HasMermaidsColour(string source, string authored = "#ff0000", int neutral = 0) {
        static string Ink(string source, DiagramTheme theme) {
            XElement svg = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions())).Root!;
            XElement title = svg.Descendants().Last(element => element.Name.LocalName is "text" or "tspan" && element.Value == "Zq");
            return title.AncestorsAndSelf().Select(element => (string?)element.Attribute("fill")).First(fill => fill is not null)!;
        }
        Assert.Equal(authored, Ink("---\ntitle: Zq\nconfig:\n  themeVariables:\n    textColor: '#ff0000'\n    titleColor: '#00ff00'\n---\n" + source, DiagramTheme.Default));
        Assert.Equal($"#{neutral:x6}", Ink("---\ntitle: Zq\nconfig:\n  theme: neutral\n---\n" + source, DiagramTheme.Default));
        if (neutral == 0)
            Assert.Equal("#123456", Ink("---\ntitle: Zq\n---\n" + source, DiagramTheme.Neutral with { Title = 0x123456 }));
    }

    [Fact]
    public void StyleLinesInLabels_KeepTheirCodesAsText() =>
        Assert.Equal("style x:#fff", MermaidDiagram.Arrange("architecture-beta\nservice a[style x:#fff;]", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Parts[0].Text);

    [Theory]
    [InlineData("kanban\n  a\n    b@{ shape: 0, label: '', ticket: false, assigned: 0, icon: null }", "b")]
    [InlineData("kanban\n  a\n    b[x]@{ label: \"\", priority: ~, ticket: 0.0e1 }", "x")]
    [InlineData("kanban\n  a\n    b@{ label: '0' }", "0")]
    public void FalsyKanbanData_ChangesNothing(string source, string card) =>
        Assert.Equal(card, MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Parts[1].Text);

    [Fact]
    public void EmptyGitTags_AreNotDrawn() {
        PixelScene scene = MermaidDiagram.Arrange("gitGraph\n  commit id: \"a\" tag: \"\"\n  commit id: \"b\" tag: \"v1\" tag: \"\" tag: \"v2\"", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal(["a", "b\nv1\nv2"], scene.Parts.Take(2).Select(p => p.Text));
    }

    [Fact]
    public void GitMainBranchName_RenamesTheFirstBranch() {
        const string front = "---\nconfig:\n  gitGraph:\n    mainBranchName: trunk\n---\ngitGraph\n  commit\n  branch dev\n  commit\n";
        Assert.Contains(MermaidDiagram.Arrange(front + "  checkout trunk\n  merge dev", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Parts, p => p.Text == "trunk");
        Assert.False(MermaidDiagram.TryArrange(front + "  checkout main", out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
    }

    [Fact]
    public void CssClassTargets_LoseTheirGenericPart() {
        string svg = Svg("classDiagram\nclass C1~T~\nclass C2~U~\nclassDef hot fill:#123456\ncssClass \"C1~T~,C2~U~\" hot");
        Assert.Equal(2, svg.Split("#123456", StringSplitOptions.None).Length - 1);
    }

    [Theory]
    [InlineData("erDiagram\n Blo*rf", "Blo*rf")]
    [InlineData("erDiagram\n Blo.rf", "Blo.rf")]
    [InlineData("erDiagram\n Blo\u20ACrf", "Blo\u20ACrf")]
    [InlineData("erDiagram extra", "extra")]
    [InlineData("erDiagram\nCUSTOMER:::a,b", "CUSTOMER")]
    public void EntityNames_FollowMermaidsLexer(string source, string name) =>
        Assert.Equal(name, MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).Parts[0].Text);

    [Fact]
    public void EntityAttributeLines_MayCloseTheBody() {
        PixelScene scene = MermaidDiagram.Arrange("erDiagram\nBOOK{\nstring *title}\nBOOK ||--o{ X : y", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.Equal("BOOK\nstring *title", scene.Parts[0].Text);
        Assert.Contains(scene.Parts, p => p.Text == "X");
    }

    [Theory]
    [InlineData("erDiagram\n A+B")]
    [InlineData("erDiagram\n A:::a,,b")]
    public void EntityNamesOutsideMermaidsLexer_AreRefused(string source) => Assert.False(MermaidDiagram.TryArrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));

    [Theory]
    [InlineData("requirementDiagram\nrequirement myReq {\n}\nclassDef hot fill:#123456\nmyReq:::hot", true)]
    // Mermaid 13.0.0 gives a class to the boxes defined before the statement only (diagram-requirement parser/builder.ts, D433).
    [InlineData("requirementDiagram\nclassDef hot fill:#123456\nmyReq:::other,hot\nrequirement myReq {\n}", false)]
    [InlineData("requirementDiagram\nrequirement myReq:::other,hot {\n}\nclassDef hot fill:#123456", true)]
    public void RequirementClassLists_AreAssigned(string source, bool assigned) =>
        Assert.Equal(assigned, Svg(source).Contains("#123456", StringComparison.OrdinalIgnoreCase));

    [Theory]
    [InlineData("requirementDiagram\ndirection lr\nrequirement a {\n}")]
    [InlineData("requirementDiagram\ndirection\tRL # c\nrequirement a {\n}")]
    [InlineData("requirementDiagram\n% c\nrequirement a { # c\n  risk: high # c\n  text: \"x\" % c\n} # c")]
    public void RequirementCommentsAndDirections_FollowMermaidsLexer(string source) => Assert.NotNull(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));

    [Theory]
    [InlineData("requirementDiagram\ndirection TD\nrequirement a {\n}")]
    [InlineData("requirementDiagram\ndirection LRx\nrequirement a {\n}")]
    public void RequirementDirectionsMermaidRefuses_AreRefused(string source) => Assert.False(MermaidDiagram.TryArrange(source, out _, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
}
