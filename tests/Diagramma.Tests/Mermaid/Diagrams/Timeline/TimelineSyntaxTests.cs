using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Timeline;

public sealed class TimelineSyntaxTests {
    [Fact]
    public void Mermaid13_HorizontalTimelineUsesPastelBoxesAndDashedArrows() {
        const string source = "timeline\n2025 : Design\n2026 : Build : Ship";
        static string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        string svg = Render(DiagramTheme.Default);
        foreach (string fill in new[] { "#fdf4ff", "#f0fdfa" })
            Assert.Contains($"fill=\"{fill}\"", svg);
        Assert.Contains("stroke-dasharray=\"5 5\"", svg);
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement[] boxes = XDocument.Parse(svg).Descendants(ns + "rect").Where(rect => (string?)rect.Attribute("fill") == "#fdf4ff").ToArray();
        Assert.All(boxes, rect => Assert.Null(rect.Attribute("fill-opacity")));
        Assert.Equal(190, float.Parse(boxes[0].Attribute("width")!.Value, CultureInfo.InvariantCulture));
        Assert.DoesNotContain("fill=\"#ff91ff\"", Render(DiagramTheme.Classic));
    }

    [Fact]
    public void Mermaid13_SectionsShareColorsAndPeriodBeforeSectionUsesFirstColor() {
        const string source = "timeline\nBefore : X\nsection S\nA : Y\nB : Z\nsection T\nC : W";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        string[] fills = XDocument.Parse(svg).Descendants(ns + "rect").Select(rect => (string?)rect.Attribute("fill") ?? "").ToArray();
        Assert.Contains("#fdf4ff", fills);
        Assert.True(fills.Count(fill => fill == "#fdf4ff") >= 4);
        Assert.True(fills.Count(fill => fill == "#f0fdfa") >= 2);
    }

    [Fact]
    public void Mermaid13_EventColorsRoundLikeReferencePalette() {
        const string source = "timeline\nA : a\nB : b\nC : c\nD : d\nE : e\nF : f\nG : g\nH : h\nI : i\nJ : j\nK : k\nL : l";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        foreach (string fill in new[] { "#fdf4ff", "#f0fdfa", "#fff7ed", "#ecfeff", "#f0fdf4", "#f5f3ff", "#fef2f2", "#fefce8", "#eef2ff", "#f7fee7", "#f0f9ff", "#fff1f2" })
            Assert.Contains($"fill=\"{fill}\"", svg);
    }

    [Fact]
    public void Mermaid13_DarkTimelineKeepsTintedSurfacesAndColoredOutlines() {
        const string source = "%%{init: {'theme': 'dark'}}%%\ntimeline\n2025 : Design\n2026 : Build";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        foreach (string fill in new[] { "#352442", "#173339" })
            Assert.Contains($"fill=\"{fill}\"", svg);
        Assert.Contains("stroke=\"#e879f9\"", svg);
        Assert.Contains("stroke=\"#2dd4bf\"", svg);
        Assert.DoesNotContain("fill=\"#e879f9\"", svg);
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement label = Assert.Single(XDocument.Parse(svg).Descendants(ns + "text"), text => text.Value == "Design");
        Assert.Equal("#e8e9f7", label.Attribute("fill")!.Value);
        Assert.Equal("bold", label.Attribute("font-weight")!.Value);
    }

    [Fact]
    public void Mermaid13_DarkTimelinePreservesSeparateAuthoredLabelAndLineColors() {
        const string source = "%%{init: {'theme': 'dark', 'themeVariables': {'scaleLabelColor': '#408080', 'lineColor': '#ff0000'}}}%%\ntimeline\n2025 : Design";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement label = Assert.Single(XDocument.Parse(svg).Descendants(ns + "text"), text => text.Value == "2025");
        Assert.Equal("#408080", label.Attribute("fill")!.Value);
        Assert.Contains("stroke=\"#ff0000\"", svg);
    }

    [Fact]
    public void Mermaid13_DefaultNamedTimelineUsesReferenceScaleRulesAndLabels() {
        const string source = "%%{init: {'theme': 'default'}}%%\ntimeline\n2025 : Design\n2026 : Build";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        // Mermaid 13 draws a named default on its modern slot palette.
        foreach (string fill in new[] { "#fdf4ff", "#f0fdfa" })
            Assert.Contains($"fill=\"{fill}\"", svg);
        Assert.Contains("stroke=\"#e879f9\"", svg);
        Assert.Contains("stroke=\"#2dd4bf\"", svg);
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement[] labels = [.. XDocument.Parse(svg).Descendants(ns + "text")];
        Assert.Equal("#1f2240", Assert.Single(labels, text => text.Value == "2025").Attribute("fill")!.Value);
        Assert.Equal("#1f2240", Assert.Single(labels, text => text.Value == "2026").Attribute("fill")!.Value);
    }

    [Fact]
    public void Mermaid13_DefaultTimelineHonorsScaleLabelOverride() {
        const string source = "%%{init: {'theme': 'default', 'themeVariables': {'cScaleLabel0': '#123456', 'cScaleInv0': '#654321'}}}%%\ntimeline\n2025 : Design";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement label = Assert.Single(XDocument.Parse(svg).Descendants(ns + "text"), text => text.Value == "2025");
        Assert.Equal("#123456", label.Attribute("fill")!.Value);
        // The modern palette keeps its slot outline; Mermaid 13 does not read cScaleInv0 there.
        Assert.Contains("stroke=\"#e879f9\"", svg);
        Assert.DoesNotContain("stroke=\"#654321\"", svg);
    }

    [Fact]
    public void Mermaid13_WrappedLabelsAndPeriodsWithoutEventsRender() {
        const string source = "timeline\nsection A very long section heading that wraps onto several lines\nA period with a long label and no event\nAnother period : An event with a long label that should wrap correctly";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        string text = string.Join(" ", XDocument.Parse(svg).Descendants(ns + "text").Select(element => element.Value));
        Assert.Contains("no event", text);
        Assert.Contains("wrap correctly", text);
    }

    [Theory]
    [InlineData("timeline\ntitle Release\n2025 : Design\n2026 : Build : Ship", "895", "521", "205", "105.34", "64.9")]
    [InlineData("%%{init: {'theme': 'dark'}}%%\ntimeline\n2025 : Design\n2026 : Build", "790", "410", "100", "50", "64.9")]
    public void Mermaid13_TimelineCanvasAndPeriodBoundsFollowReference(string source, string width, string height, string x, string y, string periodHeight) {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XElement root = XDocument.Parse(svg).Root!;
        Assert.Equal(width, root.Attribute("width")!.Value);
        Assert.Equal(height, root.Attribute("height")!.Value);
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement box = root.Descendants(ns + "rect").First(rect => (string?)rect.Attribute("width") == "190" && rect.Attribute("fill-opacity") is null);
        Assert.Equal(x, box.Attribute("x")!.Value);
        Assert.Equal(y, box.Attribute("y")!.Value);
        Assert.Equal(periodHeight, box.Attribute("height")!.Value);
    }

    [Fact]
    public void Mermaid13_TimelineRespectsCustomHostMargins() {
        // Mermaid 13's timeline pads 50; a margin the host sets wins, 8 included (it is no longer read as "not set").
        const string source = "timeline\n2025 : Design";
        string Render(float? margin) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, margin is float set
            ? new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Margin = set } : new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        }

        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement standard = XDocument.Parse(Render(null)).Root!;
        float Position(XElement root) {
            return float.Parse(root.Descendants(ns + "rect").First(rect => (string?)rect.Attribute("width") == "190").Attribute("y")!.Value, CultureInfo.InvariantCulture);
        }

        Assert.Equal(30, Position(XDocument.Parse(Render(80)).Root!) - Position(standard), 2);
        Assert.Equal(-42, Position(XDocument.Parse(Render(8)).Root!) - Position(standard), 2);
        Assert.Equal(0, Position(XDocument.Parse(Render(50)).Root!) - Position(standard), 2);
    }

    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static TimelineDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<TimelineDiagram>() : default;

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
    public void Tree_HoldsSectionsPeriodsAndEvents() {
        const string source = "timeline\ntitle History\n1990 : Web\nsection Social %% c\n  2004 : Facebook : \"Google: Gmail\"\n       : Flickr\n  2006 : Twitter";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        TimelineDiagram diagram = Diagram(document);
        Assert.Equal("timeline", Text(document, diagram.KeywordSpan));
        Assert.Contains(TimelineParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.Title, SyntaxKind.TimelinePeriod, SyntaxKind.TimelineSection], Kinds(diagram.Node));
        Assert.Equal("History", All<Title>(document).Single().Text.ToString());
        TimelineSection section = All<TimelineSection>(document).Single();
        Assert.Equal("Social %% c", section.Name.ToString()); // Mermaid's `section\s[^:\n]+` keeps a `%%`
        Assert.Equal([SyntaxKind.TimelinePeriod, SyntaxKind.TimelinePeriod], Kinds(section.Node));
        List<TimelinePeriod> periods = All<TimelinePeriod>(document);
        Assert.Equal(["1990", "2004", "2006"], periods.Select(period => period.Text.ToString()));
        Assert.Equal("2004 : Facebook : \"Google: Gmail\"\n       : Flickr", periods[1].Node.Text.ToString());
        Assert.Equal(["Facebook", "\"Google", "Gmail\"", "Flickr"], periods[1].Node.Children().Cast().Select(node => node.Text.ToString()));
        Assert.Equal(periods[1].Node, All<TimelineEvent>(document)[4].Owner.Node);
        Assert.Equal(6, All<TimelineEvent>(document).Count);
    }

    private static string[] Parts(string source, ScenePartKind kind) =>
        [.. Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source)).Parts.Where(part => part.Kind == kind).Select(part => part.Text ?? "")];

    [Theory]
    // `%` comments only where a line's first token starts; a later `%%` is text.
    [InlineData("timeline\n%abc : x\na%%b : x\nab%%c : y\n}%%\n2002 : z %% w", "ab%%c|y|}%%|2002|z %% w")]
    // jison's `accTitle\s*:\s*`, in any case: a blank value takes the next line.
    [InlineData("timeline\naccTitle:\n\nT\nACCDESCR: d\naccDescr\n{\n y \n}\n2002 : x", "2002|x")]
    // `title\s[^\n]+`: one blank after `title`, or an empty next line, leaves it a period.
    [InlineData("timeline\ntitle \n2002 : x\ntitle", "title|2002|x|title")]
    [InlineData("timeline\ntitle\r%% c\n\nfoo", "title|foo")]
    [InlineData("timeline\ntitle\n%% c\nfoo\n2002 : x", "2002|x")]
    // `section\s[^:\n]+`: the events after a `:` continue the period before the section.
    [InlineData("timeline\n2002 : x\nsection S : y", "2002|x|y")]
    // A direction is a whole word; anything else after `timeline` is a period.
    [InlineData("timeline\n20%%{init: {}}%%02 : x", "2002|x")]
    [InlineData("timeline TDx\n2002 : one", "TDx|2002|one")]
    public void Lines_ReadAsMermaid13sLexerDoes(string source, string entries) => Assert.Equal(entries.Split('|'), Parts(source, ScenePartKind.Node));

    [Fact]
    public void SectionsWithoutPeriods_AreDrawn() {
        Assert.Equal(["abc-123"], Parts("timeline\n    section abc-123", ScenePartKind.Group));
        Assert.Equal(["abc-123"], Parts("timeline TD\n    section abc-123", ScenePartKind.Group));
        PixelScene modern = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("timeline\n    section abc-123", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Contains(modern.Parts, part => part.Kind == ScenePartKind.Group && part.Text == "abc-123");
    }

    /// <summary>`timeline TD` as 13.0.0 lays it out (layout/td.ts): 210 px periods, 310 px events, a section over both; its size in two themes.</summary>
    [Fact]
    public void Downward_IsMermaids() {
        const string source = "timeline TD\ntitle T\nsection One\n a : b : c\nsection Two\n d : e";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal((745, 413), scene.GetSize());
        Assert.Equal(["One 105 105 590 30", "Two 105 255 590 30", "a 105 155 210 30", "b 385 155 310 30", "c 385 195 310 30", "d 105 305 210 30", "e 385 305 310 30"],
            Enumerable.Range(0, scene.Parts.Count).Select(part => {
                (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(part);
                return FormattableString.Invariant($"{scene.Parts[part].Text} {min.X:0} {min.Y:0} {max.X - min.X:0} {max.Y - min.Y:0}");
            }).Order(StringComparer.Ordinal));
        Assert.Equal((745, 428), Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  theme: classic\n---\n" + source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })).GetSize());
    }

    [Theory]
    [InlineData("timeline\n: orphan", DiagnosticCode.InvalidEvent)]
    [InlineData("timeline\nsection\n2002 : x", DiagnosticCode.InvalidEvent)]
    [InlineData("timeline\n2002 : x\ntimeline", DiagnosticCode.UnexpectedToken)]
    [InlineData("timeline\ntimeline TD : y", DiagnosticCode.UnexpectedToken)]
    public void MalformedLines_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\n2030: later", TimelineParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("2030", All<TimelinePeriod>(document).Last().Text.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Fact]
    public void Continuation_AfterSectionKeepsThePreviousPeriod() {
        using MermaidDocument document = new MermaidParserContext().ParseReused("timeline\n2020: a\nsection S\n: b", TimelineParser.Instance);
        Assert.Empty(Codes(document));
        Assert.Equal(2, All<TimelineEvent>(document).Count);
    }

    [Theory]
    [InlineData("timeline\n2020:")]
    [InlineData("timeline\n2020: a:")]
    public void TerminalEventSeparators_ContinueOnNextLineAndRejectAtEndOfInput(string source) {
        using var context = new MermaidParserContext();
        Assert.True(context.ParseReused(source).HasErrors);
        MermaidDocument document = context.ParseReused(source + "\n2030: later");
        Assert.False(document.HasErrors);
        Assert.Single(All<TimelinePeriod>(document));
        Assert.Equal("later", All<TimelineEvent>(document).Last().Text.ToString());
    }

    [Theory]
    [InlineData("timeline\n2020: \"\"", DiagnosticCode.InvalidEvent)]
    [InlineData("timeline\naccTitle: T", DiagnosticCode.EmptyDiagram)]
    public void Layout_ReportsRendererLimits(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, TimelineParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(TimelineLayout.Arrange(document, 80, null, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Fact]
    public void PeriodsNeedNoEvents() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("timeline\nsection S\n2002\n2003 : a\n2004");
        Assert.False(document.HasErrors);
        List<TimelinePeriod> periods = All<TimelinePeriod>(document);
        Assert.Equal(["2002", "2003", "2004"], periods.Select(static period => period.Text.ToString()));
        Assert.Single(All<TimelineEvent>(document));
        Assert.NotNull(MermaidDiagram.ArrangeText(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("timeline\ntitle Big\n");
        for (int i = 0; i < 60; i++) {
            if (i % 10 == 0)
                builder.Append(CultureInfo.InvariantCulture, $"section S{i}\n");
            builder.Append(CultureInfo.InvariantCulture, $"  {2000 + i} : a{i} : b{i}\n    : c{i}\n");
        }
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(60, All<TimelinePeriod>(document).Count);
        Assert.Equal(180, All<TimelineEvent>(document).Count);
    }
}

internal static class ChildrenExtensions {
    internal static List<SyntaxNode> Cast(this SyntaxChildren children) {
        var list = new List<SyntaxNode>();
        foreach (SyntaxNode child in children)
            list.Add(child);
        return list;
    }
}
