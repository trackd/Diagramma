namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>
/// Config keys Mermaid 13's renderers read that the config-gaps lane honours (tools/mermaid-comparison/config-key-gaps.txt).
/// Each expectation is the change Mermaid 13.0.0 draws for the key, measured from its SVG's viewBox with the triage
/// harness (Arial, the default theme): the same diagram with and without the key.
/// </summary>
public sealed class ConfigGapKeyTests {
    [Theory]
    // Mermaid: classDiagram 139 -> 174, stateDiagram-v2 99 -> 134, erDiagram 133 -> 168, gitGraph 123 -> 158.
    [InlineData("class", "classDiagram\nclass A")]
    [InlineData("state", "stateDiagram-v2\nA --> B")]
    [InlineData("er", "erDiagram\nA ||--o{ B : has")]
    [InlineData("gitGraph", "gitGraph\ncommit")]
    public void TitleTopMargin_RaisesTheTitleAndGrowsTheDrawingByTheDifferenceFromTwentyFive(string section, string body) {
        string titled = "---\ntitle: Hello\n---\n" + body;
        (float Width, float Height) plain = Arrange(titled);
        (float Width, float Height) raised = Arrange("%%{init:{\"" + section + "\":{\"titleTopMargin\":60}}}%%\n" + titled);
        Assert.Equal(plain.Width, raised.Width, 0.5f);
        Assert.Equal(35, raised.Height - plain.Height, 0.5f);
    }

    [Fact]
    public void ClassSpacing_SeparatesSiblingsAcrossAndRanksAlongTheFlow() {
        // Mermaid: 135 x 219 -> 205 x 259 with nodeSpacing 120 and rankSpacing 90 (defaults 50).
        const string body = "classDiagram\nA <|-- B\nA <|-- C";
        (float Width, float Height) plain = Arrange(body);
        (float Width, float Height) spaced = Arrange("%%{init:{\"class\":{\"nodeSpacing\":120,\"rankSpacing\":90}}}%%\n" + body);
        Assert.Equal(70, spaced.Width - plain.Width, 0.5f);
        Assert.Equal(40, spaced.Height - plain.Height, 0.5f);
    }

    [Fact]
    public void EntityWrappingWidth_WrapsTheNameOfAnEntityWithoutAttributes() {
        // Mermaid draws this entity 143 x 183 at er.wrappingWidth 60: seven lines, one or two words each.
        (float Width, float Height) wrapped = Arrange("%%{init:{\"er\":{\"wrappingWidth\":60}}}%%\nerDiagram\nA[\"a fairly long entity name that wraps somewhere\"]");
        Assert.Equal(143, wrapped.Width, 1f);
        Assert.Equal(183, wrapped.Height, 1f);
        // An entity with attributes keeps its name on one line.
        const string table = "erDiagram\nA[\"a fairly long entity name\"] {\nint id\n}";
        Assert.Equal(Arrange(table).Width, Arrange("%%{init:{\"er\":{\"wrappingWidth\":60}}}%%\n" + table).Width, 0.5f);
    }

    [Fact]
    public void UsecaseNodeSpacing_SeparatesTheActorsAcrossTheFlow() {
        // Mermaid: 323 -> 423 high with nodeSpacing 150 (default 50).
        const string body = "usecase\nactor User\nusecase(Sign in to the very long named system)\nUser --> usecase\nactor Other\nOther --> usecase";
        (float Width, float Height) plain = Arrange(body);
        (float Width, float Height) spaced = Arrange("%%{init:{\"usecase\":{\"nodeSpacing\":150}}}%%\n" + body);
        Assert.Equal(100, spaced.Height - plain.Height, 0.5f);
    }

    [Fact]
    public void UsecaseWrappingWidth_WrapsActorAndUseCaseLabels() {
        // Mermaid wraps the use case's label onto five lines at wrappingWidth 60 (two at the default 120).
        const string body = "usecase\nactor User\nusecase(Sign in to the very long named system)\nUser --> usecase";
        string narrow = Svg("%%{init:{\"usecase\":{\"wrappingWidth\":60}}}%%\n" + body);
        Assert.Equal(5, Lines(narrow, "Sign in to the very long named system"));
    }

    [Fact]
    public void UsecaseFontFamilies_SetTheActorAndUseCaseLabels() {
        // Mermaid writes font-family="Courier New" on both actor labels and the use case's label.
        const string body = "usecase\nactor User\nusecase(Sign in)\nUser --> usecase";
        string svg = Svg("%%{init:{\"usecase\":{\"actorFontFamily\":\"Courier New\",\"usecaseFontFamily\":\"Courier New\"}}}%%\n" + body);
        string plain = Svg(body);
        Assert.DoesNotContain("monospace", plain);
        Assert.Equal(2, svg.Split("font-family=\"ui-monospace").Length - 1);
    }

    [Fact]
    public void TimelineLeftMarginAndPadding_MoveTheFirstColumnAndTheRoomAround() {
        // Mermaid: 990 x 465; leftMargin 60 (default 150) 810 wide; padding 10 (default 50) 910 x 385.
        const string body = "timeline\n2020 : a : b\n2021 : c\n2022 : d";
        (float Width, float Height) plain = Arrange(body);
        (float Width, float Height) left = Arrange("%%{init:{\"timeline\":{\"leftMargin\":60}}}%%\n" + body);
        (float Width, float Height) padded = Arrange("%%{init:{\"timeline\":{\"padding\":10}}}%%\n" + body);
        Assert.Equal(-180, left.Width - plain.Width, 0.5f);
        Assert.Equal(plain.Height, left.Height, 0.5f);
        Assert.Equal(-80, padded.Width - plain.Width, 0.5f);
        Assert.Equal(-80, padded.Height - plain.Height, 0.5f);
    }

    [Fact]
    public void TimelineDisableMulticolor_PutsEveryPeriodOfAnUnsectionedTimelineInSlotZero() {
        // Mermaid: three period fills (tlf0, tlf1, tlf2) become seven tlf0 boxes, two colours fewer.
        const string body = "timeline\n2020 : a : b\n2021 : c\n2022 : d";
        Assert.Equal(2, Fills(Svg(body)) - Fills(Svg("%%{init:{\"timeline\":{\"disableMulticolor\":true}}}%%\n" + body)));
        // A timeline with sections keeps its sections' colours.
        const string sectioned = "timeline\nsection S1\n2020 : a\nsection S2\n2021 : b";
        Assert.Equal(Svg(sectioned), Svg("%%{init:{\"timeline\":{\"disableMulticolor\":true}}}%%\n" + sectioned));
    }

    [Fact]
    public void GitDiagramPadding_GrowsTheRoomOnEverySide() {
        // Mermaid: 203 x 91 -> 267 x 155 with diagramPadding 40 (default 8).
        const string body = "gitGraph\ncommit\ncommit";
        (float Width, float Height) plain = Arrange(body);
        (float Width, float Height) padded = Arrange("%%{init:{\"gitGraph\":{\"diagramPadding\":40}}}%%\n" + body);
        Assert.Equal(64, padded.Width - plain.Width, 0.5f);
        Assert.Equal(64, padded.Height - plain.Height, 0.5f);
    }

    [Theory]
    [InlineData("class", "titleTopMargin", "\"60\"", "classDiagram\nclass A")]
    [InlineData("er", "wrappingWidth", "-1", "erDiagram\nA")]
    [InlineData("timeline", "disableMulticolor", "\"yes\"", "timeline\n2020 : a")]
    [InlineData("usecase", "actorFontFamily", "7", "usecase\nactor User")]
    public void UnreadableValues_WarnAtTheValueAndKeepTheDefault(string section, string key, string value, string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"" + section + "\":{\"" + key + "\":" + value + "}}}%%\n" + body);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
    }

    private const string Fan = "agentflow-beta TD\nA --> B\nA --> C\nA --> D";

    [Fact]
    public void AgentflowCurve_IsLinkStyleThenItsOwnKeyThenTheTopLevelOneAndNeverFlowcharts() {
        // Mermaid: A to B is M260,54.1 L260,74.1 A5,5 … L83,90.6 (two arcs); agentflow.curve step M260,54.1 L260,79.1 L83,79.1 L83,90.6
        // on the same route; curve linear one straight line; flowchart.curve step and agentflow.curve rounded the default SVG.
        string plain = Svg(Fan);
        string step = Svg("%%{init:{\"agentflow\":{\"curve\":\"step\"}}}%%\n" + Fan);
        Assert.Equal(5, Segments(plain));
        Assert.Equal(3, Segments(step));
        Assert.Equal(1, Segments(Svg("%%{init:{\"curve\":\"linear\"}}%%\n" + Fan)));
        Assert.Equal(plain, Svg("%%{init:{\"flowchart\":{\"curve\":\"step\"}}}%%\n" + Fan));
        Assert.Equal(plain, Svg("%%{init:{\"agentflow\":{\"curve\":\"rounded\"}}}%%\n" + Fan));
        Assert.Equal(step, Svg("%%{init:{\"curve\":\"linear\",\"agentflow\":{\"curve\":\"step\"}}}%%\n" + Fan));
        Assert.Equal(step, Svg("%%{init:{\"agentflow\":{\"curve\":\"linear\"}}}%%\n" + Fan + "\nlinkStyle default interpolate step"));
    }

    private const string Frames = "eventmodeling\ntf 01 ui Screen\ntf 02 cmd Start\ntf 03 evt Started ->> 02\ntf 04 evt Other ->> 01";

    [Theory]
    // Mermaid's relation 01 to 02 (M316.67,115 L313.33,155 unset) and 01 to 04 (M270,115 L270,275 L430,275 L430,295 unset), moved by
    // the 30 px padding: the path stops at the head's base, 10 short of the tip, and the head points the way it arrives.
    [InlineData("step", "M346.67,145 C346.67,151.67 346.67,158.33 346.67,165 345.56,165 344.44,165 343.33,165 343.33,168.33 343.33,171.67 343.33,175", "343.33,185 339.83,175 346.83,175")]
    [InlineData("stepBefore", "M300,145 C300,149 300,153 300,157 353.33,157 406.67,157 460,157 460,209.67 460,262.33 460,315", "343.33,185 339.83,175 346.83,175")]
    [InlineData("linear", "M346.67,145 C345.83,155.01 345,165.02 344.16,175.03", "343.33,185 340.68,174.74 347.65,175.33")]
    [InlineData("rounded", "300,300 300,302.76 302.24,305 305,305 355,305 405,305 455,305 457.76,305 460,307.24 460,310", "343.33,185 340.68,174.74 347.65,175.33")]
    [InlineData("basis", "M346.67,145 C346.67,157 343.33,157 343.33,169 343.33,171 343.33,173 343.33,175", "343.33,185 339.83,175 346.83,175")]
    public void EventModelingCurve_DrawsEveryRelationWithTheSharedRoutePath(string curve, string path, string head) {
        string plain = Drawn(Frames);
        Assert.DoesNotContain("<path d=\"M346.67,145", plain);
        string own = Drawn("%%{init:{\"eventmodeling\":{\"curve\":\"" + curve + "\"}}}%%\n" + Frames);
        Assert.Contains(path, own);
        Assert.Contains("<polygon points=\"" + head + "\"", own);
        // The top-level key is read under the type's own, and flowchart's key not at all.
        Assert.Equal(own, Drawn("%%{init:{\"curve\":\"" + curve + "\"}}%%\n" + Frames));
        Assert.Equal(own, Drawn("%%{init:{\"curve\":\"natural\",\"eventmodeling\":{\"curve\":\"" + curve + "\"}}}%%\n" + Frames));
        Assert.Equal(plain, Drawn("%%{init:{\"flowchart\":{\"curve\":\"" + curve + "\"}}}%%\n" + Frames));
    }

    [Fact]
    public void EventModelingCurve_DrawsAnUnknownNameRoundedAndWarns() {
        // Mermaid: CURVE_UNKNOWN, and the paths of curve rounded.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"eventmodeling\":{\"curve\":\"wobbly\"}}}%%\n" + Frames);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        using var other = new MermaidParserContext();
        MermaidDocument known = other.ParseReused("%%{init:{\"eventmodeling\":{\"curve\":\"rounded\"}}}%%\n" + Frames);
        Assert.NotNull(MermaidDiagram.Arrange(known, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(known.Diagnostics.ToArray().Length + 1, document.Diagnostics.ToArray().Length);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning && document.Text(diagnostic.Span).Contains("wobbly", StringComparison.Ordinal));
        Assert.Equal(Drawn("%%{init:{\"eventmodeling\":{\"curve\":\"rounded\"}}}%%\n" + Frames), FlatSvg.Of(new ImageRenderer().RenderSvg(scene)));
    }

    private const string Rule = "railroad-beta\nlist = sequence(terminal(\"[\"), optional(nonterminal(\"item\")), terminal(\"]\"));";

    [Theory]
    // Mermaid: 261.53 x 104.1; fontSize 24 (the theme's is 14) and "24px" 309.05 x 115.6; fontFamily Courier New 295.8 wide.
    [InlineData("\"fontSize\":24", 47.5f, 11.5f)]
    [InlineData("\"fontSize\":\"24px\"", 47.5f, 11.5f)]
    [InlineData("\"fontFamily\":\"Courier New\"", 34.3f, 0)]
    public void RailroadFont_IsTheSectionsSizeAndFamilyOverTheThemes(string setting, float wider, float taller) {
        (float Width, float Height) plain = Arrange(Rule);
        (float Width, float Height) set = Arrange("%%{init:{\"railroad\":{" + setting + "}}}%%\n" + Rule);
        Assert.Equal(wider, set.Width - plain.Width, 1f);
        Assert.Equal(taller, set.Height - plain.Height, 1f);
    }

    [Fact]
    public void RailroadFont_KeepsTheThemesWhereTheSectionsIsUnusable() {
        // Mermaid: RAILROAD_CONFIG_INVALID names both keys, and the drawing is the default's.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"railroad\":{\"fontSize\":-3,\"fontFamily\":\"a;b{\"}}}%%\n" + Rule);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(2, document.Diagnostics.ToArray().Length);
        Assert.Equal(Svg(Rule), FlatSvg.Of(new ImageRenderer().RenderSvg(scene)));
    }

    [Fact]
    public void MarkdownAutoWrap_OffBreaksAFlowchartsMarkdownLabelOnlyWhereItsSourceDoes() {
        // Mermaid: 370 x 121 -> 665 x 105; the markdown label is one line, the plain one still wraps at 200 px.
        const string body = "flowchart TD\nA[\"`this is a fairly long markdown label that would normally be wrapped`\"]\nB[\"this is a fairly long plain label that would normally be wrapped too\"]";
        (float Width, float Height) plain = Arrange(body);
        (float Width, float Height) unwrapped = Arrange("%%{init:{\"markdownAutoWrap\":false}}%%\n" + body);
        Assert.Equal(370, plain.Width, 1f);
        Assert.Equal(665, unwrapped.Width, 1f);
        Assert.Equal(-16, unwrapped.Height - plain.Height, 1f);
        Assert.Equal(Svg(body), Svg("%%{init:{\"markdownAutoWrap\":true}}%%\n" + body));
    }

    [Fact]
    public void StepDuration_ChangesNothingInAStillDrawing() {
        // Mermaid reads flowchart.stepDuration only for the dur of the step animation (render/step.ts stepTiming): with 5,
        // dur="2" becomes dur="10" on the <animate> and <animateMotion> elements and nothing else in the SVG changes.
        const string body = "flowchart LR\nA --> B\nB --> C";
        Assert.Equal(Svg(body), Svg("%%{init:{\"flowchart\":{\"stepDuration\":5}}}%%\n" + body));
    }

    [Fact]
    public void TreeViewDefaultIconPack_NamesThePackOfAnIconWrittenWithoutOne() {
        // Mermaid names the icons it cannot draw in ICON_NOT_RENDERED: "mermaid-treeview:home", "mdi:star" without the key and
        // "mdi:home", "mdi:star" with treeView.defaultIconPack mdi; file and folder stay its own, and the SVG is the same.
        const string body = "treeView-beta\n  src/\n    app.ts icon(home)\n    b.md icon(mdi:star)\n    c.txt icon(file)\n    d.txt icon(folder)";
        Assert.Equal(["home", "mdi:star", "file", "folder"], AskedIcons(body));
        Assert.Equal(["mdi:home", "mdi:star", "file", "folder"], AskedIcons("---\nconfig:\n  treeView:\n    defaultIconPack: mdi\n---\n" + body));
        // A file's mapped icon takes the pack too; a value that is not a string is no pack.
        Assert.Equal(["mdi:markdown"], AskedIcons("%%{init:{\"treeView\":{\"defaultIconPack\":\"mdi\",\"showIcons\":true,\"extensionIcons\":{\"md\":\"markdown\"}}}}%%\ntreeView-beta\n  b.md"));
        Assert.Equal(["home"], AskedIcons("%%{init:{\"treeView\":{\"defaultIconPack\":5}}}%%\ntreeView-beta\n  app.ts icon(home)"));
        Assert.Equal(Drawn(body), Drawn("%%{init:{\"treeView\":{\"defaultIconPack\":\"mdi\"}}}%%\n" + body));
    }

    /// <summary>The references a tree view asks its host's icon resolver for, in order.</summary>
    private static List<string> AskedIcons(string source) {
        using var context = new MermaidParserContext();
        var asked = new AskedIconResolver();
        Assert.NotNull(MermaidDiagram.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, IconResolver = asked }));
        return asked.References;
    }

    private sealed class AskedIconResolver : IDiagramIconResolver {
        internal List<string> References { get; } = [];
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon) {
            References.Add(reference.ToString());
            icon = default;
            return false;
        }
    }

    /// <summary>How many cubic segments the first drawn path has: a line is one, a rounded corner one more.</summary>
    private static int Segments(string svg) {
        int start = svg.IndexOf("<path d=\"M", StringComparison.Ordinal), curve = svg.IndexOf(" C", start, StringComparison.Ordinal);
        string points = svg[(curve + 2)..svg.IndexOf('"', curve)];
        return points.Split(' ').Length / 3;
    }

    /// <summary>The SVG of a source whose warnings are not this test's matter.</summary>
    private static string Drawn(string source) {
        using var context = new MermaidParserContext();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        return FlatSvg.Of(new ImageRenderer().RenderSvg(scene));
    }

    /// <summary>The drawing's size, from its SVG's viewBox as Mermaid's is read.</summary>
    private static (float Width, float Height) Arrange(string source) {
        string[] box = System.Xml.Linq.XDocument.Parse(Svg(source)).Root!.Attribute("viewBox")!.Value.Split(' ');
        return (float.Parse(box[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(box[3], System.Globalization.CultureInfo.InvariantCulture));
    }

    private static string Svg(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        return FlatSvg.Of(new ImageRenderer().RenderSvg(scene));
    }

    /// <summary>How many lines of text the drawing sets for a label's words.</summary>
    private static int Lines(string svg, string label) {
        int lines = 0;
        foreach (string word in label.Split(' ')) {
            if (svg.Contains(">" + word, StringComparison.Ordinal))
                lines++;
        }

        return lines;
    }

    /// <summary>How many distinct fills the drawing paints.</summary>
    private static int Fills(string svg) => System.Xml.Linq.XDocument.Parse(svg).Descendants()
        .Select(element => element.Attribute("fill")?.Value).Where(fill => fill is not null).Distinct(StringComparer.Ordinal).Count();
}
