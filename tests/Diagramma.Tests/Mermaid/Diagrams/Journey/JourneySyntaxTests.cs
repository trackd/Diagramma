using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

public sealed class JourneySyntaxTests {
    private static string[] Nodes(string source) =>
        [.. Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source)).Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Text ?? "")];

    private static string[] Groups(string source) =>
        [.. Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source)).Parts.Where(part => part.Kind == ScenePartKind.Group).Select(part => part.Text ?? "")];

    [Theory]
    // Mermaid's `accTitle\s*:\s*` takes a blank value's next line, in any case.
    [InlineData("journey\naccTitle:\nsection A\nT: 1", "", "T: 1")]
    [InlineData("journey\nACCTITLE: a\nAccDescr:\n\n  x\nT: 1", "", "T: 1")]
    // A section keeps its `%%`; a task's is dropped.
    [InlineData("journey\nsection A%%x\nW: 1 %% c", "A%%x", "W: 1")]
    // A person named twice is drawn twice.
    [InlineData("journey\nD: 5: b, a, b", "", "D: 5 (b, a, b)")]
    public void Statements_ReadAsMermaid13Does(string source, string section, string task) {
        Assert.Equal(section.Length == 0 ? [] : [section], Groups(source));
        Assert.Equal([task], Nodes(source));
    }

    [Theory]
    // Statements need no separator, so the header's line may go on.
    [InlineData("journey title x\nT: 1", "T: 1")]
    [InlineData("journey\naccDescr { d }title t\naccDescr {y}T: 1: A", "T: 1 (A)")]
    // `title\s` and `section\s` take a line break as their blank.
    [InlineData("journey\ntitle\nfoo\nsection\nbar\nT: 1", "T: 1")]
    // `[^\}]%%` is a comment only where a token starts.
    [InlineData("journey\nMake%% tea: 5\nM%%x: 1", "Make%% tea: 5")]
    [InlineData("journey\nMake %%{init: {}}%%tea: 5", "Make tea: 5")]
    public void Lines_ReadAsMermaid13sLexerDoes(string source, string task) => Assert.Equal([task], Nodes(source));

    [Theory]
    [InlineData("  ", 0)]
    [InlineData(" 0x10", 16)]
    [InlineData(" 0b11", 3)]
    [InlineData(" 1e1", 10)]
    [InlineData(" -2", -2)]
    [InlineData(" Infinity", double.PositiveInfinity)]
    [InlineData(" 2rem", double.NaN)]
    [InlineData(" 5 5", double.NaN)]
    public void Scores_AreJavaScriptNumbers(string score, double value) {
        using MermaidDocument document = Parse("journey\nT:" + score + "\nU: 1");
        Assert.Equal(value, All<JourneyTask>(document)[0].Score);
        // JOURNEY_SCORE: no number, or past 0 to 5.
        Assert.Equal(value is not (>= 0 and <= 5) ? [DiagnosticCode.InvalidValue] : [], Codes(document));
        Assert.False(document.HasErrors);
    }

    [Fact]
    public void UnreadableScore_DrawsTheMiddleFace() {
        foreach (DiagramTheme theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            var options = new PixelLayoutOptions { DefaultTheme = theme };
            string Render(string source) {
                return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions());
            }
            // Only the score's own text differs from a task scored 3.
            Assert.Equal(Render("journey\nT: 3\nU: 5").Replace("T: 3", "T: NaN", StringComparison.Ordinal).Replace(">3<", ">NaN<", StringComparison.Ordinal).Length, Render("journey\nT: bad\nU: 5").Length);
            Assert.DoesNotContain("\"NaN", Render("journey\nT: bad\nU: 5"), StringComparison.Ordinal);
        }
        Assert.Equal("T  3  ●●●", MermaidDiagram.ArrangeText("journey\nT: bad")!.ToText());
    }

    private static (string? View, string[] Texts, DiagnosticCode[] Codes) Probe(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        return ((string?)svg.Attribute("viewBox"), [.. svg.Descendants().Where(static element => element.Name.LocalName == "text").Select(static element => element.Value)],
            [.. document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code)]);
    }

    /// <summary>13.0.0 warns JOURNEY_SCORE for a score below 0 or above 5 (layout.ts badScore), and draws it at the nearest end.</summary>
    [Theory]
    [InlineData("0", false, "0  ○")]
    [InlineData("5", false, "5  ●●●●●")]
    [InlineData("3.5", false, "3.5  ●●●●")]
    [InlineData("-1", true, "0  ○")]
    [InlineData("6", true, "5  ●●●●●")]
    public void Mermaid13_Scores_WarnPastTheEnds(string score, bool warns, string cells) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"journey\nA: {score}: Me");
        Assert.Equal(warns ? [DiagnosticCode.InvalidValue] : [], document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code));
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.Equal((DiagnosticSeverity.Warning, score), (diagnostic.Severity, document.Text(diagnostic.Span).ToString())));
        Assert.Equal($"A  {cells}  Me", MermaidDiagram.ArrangeText($"journey\nA: {score}: Me")!.ToText());
    }

    /// <summary>A <c>%%</c> in the people is text in 13.0.0 (its lexer ends task data at <c>#</c>, <c>;</c> or the line only).</summary>
    [Theory]
    [InlineData("A: 3: Me %% trailing", "A: 3 (Me %% trailing)")]
    [InlineData("A: 3: Me, You%% x", "A: 3 (Me, You%% x)")]
    [InlineData("A: 4 %% c: Me", "A: 4 (Me)")]
    public void Mermaid13_CommentMarksAfterTheScore_AreText(string task, string read) => Assert.Equal([read], Nodes("journey\n" + task));

    /// <summary>
    /// The view is the union of what is drawn plus the margins (layout/extent.ts drawnRects), in 13.0.0's own numbers: the top is the
    /// title's, else a section's band, else the first legend dot, else the tasks; a journey with no task is its activity line.
    /// </summary>
    [Theory]
    [InlineData("title T\nsection S\nA: 3: Me", "0 0 438 471")]
    [InlineData("section S\nA: 3: Me\nB: 4: You", "0 0 638 420")]
    [InlineData("section S\nA: 3\nB: 4", "0 0 500 420")]
    [InlineData("A: 3: Me", "0 0 438 418")]
    [InlineData("A: 0: Me", "0 0 438 434")]
    [InlineData("A: 3\nB: 4", "0 0 500 360")]
    [InlineData("", "0 0 150 36")]
    [InlineData("section S", "0 0 150 36")]
    [InlineData("A: 3: a,b,c,d,e,f,g\nB: 3: h,i,j,k,l,m,n\nC: 3: o,p,q,r,s,t,u", "0 0 838 438")]
    public void Mermaid13_Bounds_AreTheDrawnBoxes(string body, string view) => Assert.Equal(view, Probe("journey\n" + body).View);

    /// <summary>No 13.0.0 code reads <c>journey.textPlacement</c>: any value gives the unset drawing, without a warning.</summary>
    [Theory]
    [InlineData("fo")]
    [InlineData("tspan")]
    [InlineData("old")]
    [InlineData("nosuch")]
    [InlineData("3")]
    [InlineData("null")]
    public void Mermaid13_TextPlacement_ChangesNothing(string value) {
        const string body = "journey\ntitle Heading\nsection Work\nPlan: 3: Me\n";
        (string? view, string[] texts, DiagnosticCode[] codes) = Probe($"---\nconfig:\n  journey:\n    textPlacement: {value}\n---\n{body}");
        (string? unset, string[] expected, _) = Probe(body);
        Assert.Equal((unset, "0 0 438 471"), (view, view));
        Assert.Equal(expected, texts);
        Assert.Empty(codes);
    }

    /// <summary>13.0.0's view under a task or title family; a family with no table is named in the SVG and measured by the default face, without a word.</summary>
    [Theory]
    [InlineData("task", "Arial")]
    [InlineData("task", "Courier New")]
    [InlineData("task", "Verdana")]
    [InlineData("task", "Georgia")]
    [InlineData("title", "Arial")]
    [InlineData("title", "Georgia")]
    public void Mermaid13_FontFamilies_KeepTheView(string part, string family) {
        (string? view, _, DiagnosticCode[] codes) = Probe($"---\nconfig:\n  journey:\n    {part}FontFamily: \"{family}\"\n---\njourney\ntitle Heading\nsection Work\nPlan: 3: Me\n");
        Assert.Equal("0 0 438 471", view);
        Assert.Empty(codes);
    }

    /// <summary>The header is <c>journey</c> in that case only; the statements' keywords are read in any case.</summary>
    [Theory]
    [InlineData("journey\nTITLE T\nSECTION S\nA: 3", true)]
    [InlineData("journey\nTitle T\nSection S\nA: 3", true)]
    public void Mermaid13_KeywordsAndHeader_AreRead(string source, bool read) {
        if (read)
            Assert.Equal("0 0 300 471", Probe(source).View);
        else
            Assert.False(MermaidDiagram.TryArrange(source, out _));
    }

    /// <summary>A journey has no click or link statement: 13.0.0 reads such a line as a task.</summary>
    [Fact]
    public void Mermaid13_ClickAndLink_AreTasks() {
        (string? view, _, DiagnosticCode[] codes) = Probe("journey\nA: 3: Me\nclick A href \"https://x.y\"");
        Assert.Equal("0 0 638 418", view);
        Assert.Equal([DiagnosticCode.InvalidValue], codes);
        Assert.Equal(["A: 3 (Me)", "link A: 3"], Nodes("journey\nA: 3: Me\nlink A: 3"));
    }

    [Fact]
    public void JourneyKeyword_StartsNoTask() => Assert.False(MermaidDiagram.TryArrange("journey\nT: 1\nJOURNEY: 3", out _));

    [Fact]
    public void Mermaid13_UsesSectionActorAndFaceColorsWithoutNumericScoreLabels() {
        const string source = "journey\nsection Work\nPlan: 5: User\nBuild: 2: Other\nsection Home\nRest: 3: User";
        static string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        string modern = Render(DiagramTheme.Default);
        foreach (string color in new[] { "#fdf4ff", "#f0fdfa", "#8fbc8f", "#7cfc00", "#fff8dc" })
            Assert.Contains($"fill=\"{color}\"", modern);
        Assert.Contains("stroke=\"#666666\"", modern);
        Assert.Contains("stroke=\"#999999\"", modern);
        XNamespace ns = "http://www.w3.org/2000/svg";
        string[] labels = XDocument.Parse(modern).Descendants(ns + "text").Select(text => text.Value).ToArray();
        Assert.DoesNotContain("5", labels);
        Assert.DoesNotContain("2", labels);
        // Every theme draws Mermaid 13's faces without the score written.
        Assert.DoesNotContain("5", XDocument.Parse(Render(DiagramTheme.Classic)).Descendants(ns + "text").Select(text => text.Value));
    }

    [Fact]
    public void Mermaid13_PlacesScoresBelowActivityArrow() {
        const string source = "journey\nsection Work\nBest: 5\nMiddle: 3\nWorst: 0";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        var document = XDocument.Parse(svg);
        static float Number(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }

        XElement axis = document.Descendants(ns + "line").Single(line => (string?)line.Attribute("stroke") == "#1f2240");
        float axisY = Number(axis, "y1");
        XElement[] faces = document.Descendants(ns + "circle").Where(circle => (string?)circle.Attribute("fill") == "#fff8dc").ToArray();
        Assert.Equal(3, faces.Length);
        Assert.Equal([100f, 160f, 250f], faces.Select(face => Number(face, "cy") - axisY));
        Assert.All(faces, face => Assert.Equal(15f, Number(face, "r")));
        XElement[] taskLines = document.Descendants(ns + "path").Where(path => path.Attribute("stroke-dasharray") is not null).ToArray();
        Assert.Equal(3, taskLines.Length);
        Assert.All(taskLines, path => Assert.Equal("4 2", (string?)path.Attribute("stroke-dasharray")));
    }

    [Fact]
    public void Mermaid13_UsesReferenceTaskGridAndSideLegend() {
        const string source = "journey\ntitle Working day\nsection Work\nPlan: 4: User\nBuild: 3: Other";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        var document = XDocument.Parse(svg);
        static float Number(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }

        XElement[] boxes = document.Descendants(ns + "rect").Where(rect => (string?)rect.Attribute("fill") == "#fdf4ff").ToArray();
        Assert.Equal(3, boxes.Length);
        Assert.Equal([350f, 150f, 150f], boxes.Select(box => Number(box, "width")));
        Assert.All(boxes, box => Assert.Equal(50f, Number(box, "height")));
        Assert.Equal(200f, Number(boxes[2], "x") - Number(boxes[1], "x"));
        Assert.Equal(60f, Number(boxes[1], "y") - Number(boxes[0], "y"), 2);
        XElement[] legend = document.Descendants(ns + "text").Where(text => text.Value is "User" or "Other").ToArray();
        Assert.Equal(2, legend.Length);
        Assert.True(Number(legend[0], "x") < Number(boxes[0], "x"));
        Assert.Equal(20f, Number(legend[1], "y") - Number(legend[0], "y"));
        Assert.Equal("28", (string?)document.Descendants(ns + "text").Single(text => text.Value == "Working day").Attribute("font-size"));
        Assert.Equal("0 0 638 471", (string?)document.Root!.Attribute("viewBox"));
    }

    [Fact]
    public void Mermaid13_WidensLongWordsAndAvoidsClippingManyActors() {
        string actorList = string.Join(", ", Enumerable.Range(1, 20).Select(i => "Actor" + i));
        string source = $"journey\nsection Work\nSupercalifragilisticexpialidocious: 5: {actorList}\nNext: 4";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        var document = XDocument.Parse(svg);
        static float Number(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }

        XElement[] boxes = document.Descendants(ns + "rect").Where(rect => (string?)rect.Attribute("fill") == "#fdf4ff").ToArray();
        Assert.True(Number(boxes[1], "width") > 150);
        Assert.True(Number(boxes[2], "x") >= Number(boxes[1], "x") + Number(boxes[1], "width") + 50);
        float canvasWidth = float.Parse(document.Root!.Attribute("width")!.Value, CultureInfo.InvariantCulture);
        Assert.All(document.Descendants(ns + "circle"), circle => Assert.True(Number(circle, "cx") + Number(circle, "r") <= canvasWidth));
    }

    [Fact]
    public void Mermaid13_GrowsTallTasksWithoutOverlappingArrow() {
        const string source = "journey\nsection Work\nA long task label with many words that need multiple wrapped lines for the box: 4\nShort: 3";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        var document = XDocument.Parse(svg);
        static float Number(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }

        XElement[] boxes = document.Descendants(ns + "rect").Where(rect => (string?)rect.Attribute("fill") == "#fdf4ff").ToArray();
        XElement axis = document.Descendants(ns + "line").Single(line => (string?)line.Attribute("stroke") == "#1f2240");
        Assert.True(Number(boxes[1], "height") > 50);
        Assert.Equal(50f, Number(boxes[2], "height"));
        Assert.True(Number(axis, "y1") > Number(boxes[1], "y") + Number(boxes[1], "height"));
    }

    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static JourneyDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<JourneyDiagram>() : default;

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static List<SyntaxKind> Kinds(SyntaxNode node) {
        var kinds = new List<SyntaxKind>();
        foreach (SyntaxNode child in node.Children())
            kinds.Add(child.Kind);
        return kinds;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    [Fact]
    public void Tree_HoldsTitleSectionsTasksAndActors() {
        const string source = "%% c\njourney\ntitle Working day\nBefore: 2\nsection Work\n  Make tea: 5: Me\n  Code: 1 %% note: Me, Cat\nsection Home\nRest: 3.5";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        JourneyDiagram diagram = Diagram(document);
        Assert.Equal("journey", Text(document, diagram.KeywordSpan));
        Assert.Equal(2, diagram.Node.Line);
        Assert.Contains(JourneyParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.Title, SyntaxKind.JourneyTask, SyntaxKind.JourneySection, SyntaxKind.JourneySection], Kinds(diagram.Node));
        Assert.Equal("Working day", All<Title>(document).Single().Text.ToString());

        List<JourneySection> sections = All<JourneySection>(document);
        Assert.Equal(["Work", "Home"], sections.Select(section => section.Name.ToString()));
        Assert.Equal("section Work\n  Make tea: 5: Me\n  Code: 1 %% note: Me, Cat", sections[0].Node.Text.ToString());
        Assert.Equal([SyntaxKind.JourneyTask, SyntaxKind.JourneyTask], Kinds(sections[0].Node));

        List<JourneyTask> tasks = All<JourneyTask>(document);
        Assert.Equal(["Before", "Make tea", "Code", "Rest"], tasks.Select(task => task.Name.ToString()));
        Assert.Equal([2, 5, 1, 3.5], tasks.Select(task => task.Score));
        Assert.Equal("1", Text(document, tasks[2].ScoreSpan));
        Assert.Equal("Me, Cat", Text(document, tasks[2].ActorsSpan));
        Assert.True(tasks[3].ActorsSpan.IsEmpty);
        Assert.Equal(["Me", "Cat"], All<JourneyActor>(document).Skip(1).Select(actor => actor.Name.ToString()));
        Assert.Equal(sections[0].Node, tasks[1].Node.Parent);
        Assert.Equal(diagram.Node, tasks[0].Node.Parent);
    }

    [Theory]
    [InlineData("journey\nTask", DiagnosticCode.InvalidTask)]
    [InlineData("journey\n: 3", DiagnosticCode.InvalidTask)]
    [InlineData("journey\nTask:", DiagnosticCode.InvalidValue)]
    [InlineData("journey extra\nA: 1", DiagnosticCode.InvalidTask)]
    [InlineData("journey\nsection A: b\nT: 1", DiagnosticCode.InvalidSection)]
    [InlineData("journey\nT: 1; U: 2", DiagnosticCode.UnexpectedToken)]
    [InlineData("journeyX\nA: 1", DiagnosticCode.ExpectedHeader)]
    public void MalformedLines_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\nLater: 4", JourneyParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Contains(All<JourneyTask>(document), task => task.Name is "Later");
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    [InlineData("journey\naccTitle: T", DiagnosticCode.EmptyDiagram)]
    public void Layout_ReportsRendererLimits(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, JourneyParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(JourneyLayout.Arrange(document, 80, null, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Fact]
    public void Layout_CapsNodesAtTheSharedLimit() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("journey\n" + string.Concat(Enumerable.Range(0, MermaidLimits.MaxNodes + 1).Select(i => $"T{i}: 3\n")), JourneyParser.Instance);
        Assert.False(JourneyLayout.Arrange(document, 80, null, out _));
        Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(Codes(document)));
    }

    private static string Large(int count) {
        var builder = new StringBuilder("journey\ntitle Big\n");
        for (int i = 0; i < count; i++) {
            if (i % 10 == 0)
                builder.Append(CultureInfo.InvariantCulture, $"section S{i}\n");
            builder.Append(CultureInfo.InvariantCulture, $"  Task {i}: {(i % 5) + 1}: Me, You\n");
        }
        return builder.ToString();
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        string source = Large(100);
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(0, allocated);
        Assert.Equal(100, All<JourneyTask>(document).Count);
        Assert.Equal(10, All<JourneySection>(document).Count);
        Assert.Equal(200, All<JourneyActor>(document).Count);
    }
}
