using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Layout.Pixels;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

/// <summary>
/// Gantt's statements, drawn as Mermaid 13.0.0 draws them in Edge (probed with diagram-gantt 13.0.0 at 800 px, in UTC with
/// <c>now</c> pinned to 2026-01-07, as the Exporter pins <see cref="PixelLayoutOptions.Now"/>): bars at the same x and
/// width, the same tick labels, the same shaded days and the same rejections.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class GanttSyntaxRowTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Head = "gantt\ndateFormat YYYY-MM-DD\n";

    /// <summary>
    /// `dateFormat` reads the task dates, `inclusiveEndDates` takes an end date's whole day, and `excludes` (days, a date,
    /// `weekends`), `includes` and `weekend friday|saturday` push ends past the days they skip: each bar's x and width.
    /// </summary>
    [Theory]
    [InlineData("gantt\ndateFormat DD.MM.YYYY\nsection S\nA :a, 01.01.2026, 3d\nB :after a, 2d", "75 390|465 260")]
    [InlineData(Head + "inclusiveEndDates\nsection S\nA :a, 2026-01-01, 2026-01-03\nB :b, after a, 2026-01-06", "75 325|400 325")]
    [InlineData(Head + "section S\nA :a, 2026-01-01, 2026-01-03\nB :b, after a, 2026-01-06", "75 260|335 390")]
    [InlineData(Head + "excludes weekends, 2026-01-06\nsection S\nA :a, 2026-01-01, 5d\nB :after a, 3d", "75 400|475 250")]
    [InlineData(Head + "excludes weekends\nincludes 2026-01-03\nsection S\nA :a, 2026-01-01, 5d", "75 650")]
    [InlineData(Head + "excludes weekends\nweekend friday\nsection S\nA :a, 2026-01-01, 5d", "75 650")]
    [InlineData(Head + "excludes weekends\nweekend saturday\nsection S\nA :a, 2026-01-01, 5d", "75 650")]
    public void Dates_PlaceTheBarsAsMermaid13Does(string source, string bars) => Assert.Equal(bars, Bars(Draw(source)));

    /// <summary>`weekend friday` shades Friday and Saturday, `weekend saturday` (the default) Saturday and Sunday.</summary>
    [Theory]
    [InlineData("friday", 2)]
    [InlineData("saturday", 3)]
    public void Weekend_ShadesItsTwoDays(string weekend, int first) {
        XElement svg = Draw(Head + "excludes weekends\nweekend " + weekend + "\nsection S\nA :a, 2026-01-01, 5d");
        // The plot runs from 2026-01-01 to 2026-01-08 over 650 px, so a day is 650 / 7 px wide.
        float day = 650f / 7, x = 75 + ((first - 1) * day);
        Assert.Contains(svg.Descendants(Svg + "rect"), rect => Near(rect, "x", x) && Near(rect, "width", 2 * day));
    }

    /// <summary>
    /// `tickInterval` spaces the ticks, `weekday` starts week ticks on its day (2026-01-01 is a Thursday), and `topAxis`
    /// draws the labels above the chart too.
    /// </summary>
    [Theory]
    [InlineData("tickInterval 2day\n", "9d", "2026-01-01 2026-01-03 2026-01-05 2026-01-07 2026-01-09")]
    [InlineData("tickInterval 1week\n", "30d", "2026-01-04 2026-01-11 2026-01-18 2026-01-25")]
    [InlineData("tickInterval 1week\nweekday monday\n", "30d", "2026-01-05 2026-01-12 2026-01-19 2026-01-26")]
    [InlineData("tickInterval 1week\nweekday tuesday\n", "30d", "2026-01-06 2026-01-13 2026-01-20 2026-01-27")]
    [InlineData("tickInterval 1week\nweekday wednesday\n", "30d", "2026-01-07 2026-01-14 2026-01-21 2026-01-28")]
    [InlineData("tickInterval 1week\nweekday thursday\n", "30d", "2026-01-01 2026-01-08 2026-01-15 2026-01-22 2026-01-29")]
    [InlineData("tickInterval 1week\nweekday friday\n", "30d", "2026-01-02 2026-01-09 2026-01-16 2026-01-23 2026-01-30")]
    [InlineData("tickInterval 1week\nweekday saturday\n", "30d", "2026-01-03 2026-01-10 2026-01-17 2026-01-24 2026-01-31")]
    [InlineData("tickInterval 1week\nweekday sunday\n", "30d", "2026-01-04 2026-01-11 2026-01-18 2026-01-25")]
    [InlineData("axisFormat %d.%m %Y\n", "4d", "01.01 2026 01.01 2026 02.01 2026 02.01 2026 03.01 2026 03.01 2026 04.01 2026 04.01 2026 05.01 2026")]
    public void Ticks_AreMermaid13s(string settings, string length, string ticks) {
        XElement svg = Draw(Head + settings + "section S\nA :a, 2026-01-01, " + length);
        Assert.Equal(ticks, string.Join(' ', Texts(svg).Where(static text => text.Any(char.IsDigit))));
    }

    [Fact]
    public void TopAxis_LabelsEveryTickAboveAndBelow() {
        string[] below = [.. Texts(Draw(Head + "section S\nA :a, 2026-01-01, 9d")).Where(static text => text.StartsWith("2026", StringComparison.Ordinal))];
        string[] both = [.. Texts(Draw(Head + "topAxis\nsection S\nA :a, 2026-01-01, 9d")).Where(static text => text.StartsWith("2026", StringComparison.Ordinal))];
        Assert.Equal(below.Length * 2, both.Length);
        Assert.Equal([.. below.Concat(below).Order(StringComparer.Ordinal)], both.Order(StringComparer.Ordinal));
    }

    /// <summary>`todayMarker off` hides the today line; `todayMarker <style>` styles it (13.0.0: 5 px, #00f, opacity 0.5).</summary>
    [Fact]
    public void TodayMarker_HidesOrStylesTheLine() {
        const string body = "section S\nA :a, 2026-01-01, 12d";
        // The today line, not the grid line of the 2026-01-07 tick under it.
        static XElement[] Today(XElement svg) => [.. svg.Descendants(Svg + "line").Where(static line => Near(line, "x1", 400) && Near(line, "x2", 400) && (string?)line.Attribute("stroke") != "#d3d3d3")];
        Assert.Single(Today(Draw(Head + body)));
        Assert.Empty(Today(Draw(Head + "todayMarker off\n" + body)));
        XElement styled = Assert.Single(Today(Draw(Head + "todayMarker stroke-width:5px,stroke:#00f,opacity:0.5\n" + body)));
        Assert.Equal("#0000ff", (string?)styled.Attribute("stroke"));
        Assert.Equal("5", (string?)styled.Attribute("stroke-width"));
    }

    /// <summary>`title` is drawn; `accTitle`, `accDescr:` and `accDescr { … }` are the SVG's title and description only.</summary>
    [Theory]
    [InlineData("accTitle: The plan\naccDescr: Who does what\n", "The plan", "Who does what")]
    [InlineData("accTitle: The plan\naccDescr {\n  Who does\n  what\n}\n", "The plan", "Who does\nwhat")]
    public void Accessibility_IsTheTitleAndDescription(string acc, string title, string description) {
        XElement svg = Draw("gantt\n" + acc + "dateFormat YYYY-MM-DD\nsection S\nA :a, 2026-01-01, 3d");
        Assert.Equal(title, svg.Element(Svg + "title")?.Value);
        Assert.Equal(description, svg.Element(Svg + "desc")?.Value);
        Assert.DoesNotContain(Texts(svg), static text => text.Contains("plan", StringComparison.Ordinal) || text.Contains("Who", StringComparison.Ordinal));
        Assert.Contains("A plan", Texts(Draw("gantt\ntitle A plan\ndateFormat YYYY-MM-DD\nsection S\nA :a, 2026-01-01, 3d")));
    }

    [Fact]
    public void Sections_AreDrawnInOrder() =>
        Assert.Equal(["One", "Two", "Three"], Texts(Draw(Head + "section One\nA :a, 2026-01-01, 3d\nsection Two\nB :after a, 2d\nsection Three\nC :after a, 1d"))
            .Where(static text => text is "One" or "Two" or "Three"));

    /// <summary>
    /// Mermaid 13 rejects these where it reports them: `accDescription` (lexed, but no statement takes it) at its line, a task
    /// with `:` and no data at the `:`, a `:` alone at its line, and a `click` with no action at the `click`.
    /// </summary>
    [Theory]
    [InlineData("gantt\n^accDescription Who\ndateFormat YYYY-MM-DD\nsection S\nA :a, 2026-01-01, 3d")]
    [InlineData(Head + "section S\nA :a, 2026-01-01, 3d\nB ^:")]
    [InlineData(Head + "section S\nA :a, 2026-01-01, 3d\n^:")]
    [InlineData(Head + "section S\nA :a, 2026-01-01, 3d\n^click a")]
    public void Malformed_IsRejectedWhereMermaid13Reports(string marked) {
        string source = marked.Replace("^", "", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Diagnostic error = document.Diagnostics.ToArray().First(static d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(marked.IndexOf('^', StringComparison.Ordinal), error.Span.Start);
        Assert.False(MermaidDiagram.TryArrange(source, out _));
    }

    /// <summary>
    /// `click … href`, `call f()`, `call f(args)` and both in one statement link and call the tasks they name, whose labels
    /// Mermaid 13 draws bold in #003163 in every theme (diagram-gantt render/paint.ts labelColour, layout/bars.ts labelOf),
    /// a milestone's italic too. In a dark theme it is a light blue here, as #003163 cannot be read on one.
    /// </summary>
    [Theory]
    [InlineData("click a href \"https://example.com\"", "https://example.com", null, null)]
    [InlineData("click a call doIt()", null, "doIt", null)]
    [InlineData("click a call doIt(\"x\", 2)", null, "doIt", "\"x\", 2")]
    [InlineData("click a,b call doIt() href \"https://example.com\"", "https://example.com", "doIt", null)]
    public void Clicks_LinkAndCallTheirTasks_AndBoldTheirLabels(string click, string? link, string? call, string? arguments) {
        string source = Head + "section S\nA :a, 2026-01-01, 3d\nB :b, after a, 2d\nC :c, after b, 1d\n" + click;
        foreach (DiagramTheme theme in new[] { DiagramTheme.Mermaid13, DiagramTheme.Classic, DiagramTheme.Mermaid13Dark }) {
            PixelScene scene = Arrange(source, theme);
            ScenePart a = scene.Parts.Single(static part => part.Id == "a");
            Assert.Equal(link, a.Link?.Url);
            Assert.Equal(call, a.Callbacks.SingleOrDefault()?.Name);
            Assert.Equal(arguments, a.Callbacks.SingleOrDefault()?.Arguments);
            XElement[] labels = [.. Xml(scene).Descendants(Svg + "text")];
            XElement label = labels.Single(static text => text.Value == "A");
            string colour = theme.IsDark == true ? "#b0dcff" : "#003163";
            Assert.Equal(colour, (string?)label.Attribute("fill"));
            Assert.Equal("bold", (string?)label.Attribute("font-weight"));
            Assert.Null(labels.Single(static text => text.Value == "C").Attribute("font-weight"));
            Assert.NotEqual(colour, (string?)labels.Single(static text => text.Value == "C").Attribute("fill"));
        }
        string[] clickedMilestone = [.. Xml(Arrange(Head + "section S\nD :milestone, m, 2026-01-05, 0d\nE :e, 2026-01-01, 6d\nclick m call go()", DiagramTheme.Mermaid13))
            .Descendants(Svg + "text").Where(static text => text.Value == "D").Select(static text => $"{(string?)text.Attribute("font-weight")} {(string?)text.Attribute("font-style")} {(string?)text.Attribute("fill")}")];
        Assert.Equal(["bold italic #003163"], clickedMilestone);
    }

    /// <summary>
    /// In every dark theme a clickable task's name can be read (4.5:1) on the page, on the section stripes and in its bar, whatever its state;
    /// 13.0.0's #003163 is at most 2:1 there (deliberate-differences.json).
    /// </summary>
    [Theory]
    [InlineData("dark")]
    [InlineData("classic-dark")]
    [InlineData("redux-dark")]
    [InlineData("neo-dark")]
    public void ClickableNames_CanBeReadInADarkTheme(string name) {
        string source = "%%{init: {\"theme\": \"" + name + "\"}}%%\n" + Head + "section A\nPlain :a, 2026-01-01, 9d\nDone :done, b, 2026-01-01, 9d\nsection B\nBeside its bar :c, 2026-01-01, 1d\nBeside done :done, d, 2026-01-01, 1d\nsection C\nBeside third :e, 2026-01-01, 1d\nsection D\nBeside fourth :f, 2026-01-01, 1d\n"
            + "click a,b,c,d,e,f href \"https://example.com\"";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, UseSourceTheme = true, AvailableWidth = 300 }));
        XElement svg = Xml(scene);
        XElement[] rects = [.. svg.Descendants(Svg + "rect").Where(static rect => ((string?)rect.Attribute("fill"))?.StartsWith('#') == true)];
        foreach (XElement text in svg.Descendants(Svg + "text").Where(static text => (string?)text.Attribute("font-weight") == "bold")) {
            float x = F(text, "x") + 1, y = F(text, "y") - 3;
            int ground = 0;
            foreach (XElement rect in rects) {
                bool whole = ((string?)rect.Attribute("width"))?.EndsWith('%') == true;
                if (!whole && !(F(rect, "x") <= x && x <= F(rect, "x") + F(rect, "width") && F(rect, "y") <= y && y <= F(rect, "y") + F(rect, "height")))
                    continue;
                int fill = Convert.ToInt32(((string)rect.Attribute("fill")!)[1..], 16);
                ground = ThemeVariables.Mix(fill, ground, rect.Attribute("fill-opacity") is { } alpha ? double.Parse(alpha.Value, CultureInfo.InvariantCulture) : 1);
            }
            int ink = Convert.ToInt32(((string)text.Attribute("fill")!)[1..], 16);
            Assert.True(PixelChart.ContrastRatio(ink, ground) >= 4.5, $"{text.Value}: #{ink:x6} on #{ground:x6}");
        }
        Assert.NotEmpty(svg.Descendants(Svg + "text").Where(static text => (string?)text.Attribute("font-weight") == "bold"));
    }

    /// <summary>
    /// Limits: Mermaid 13 refuses a source over maxTextSize (50,000 characters) before reading it, so its cap of 10,000
    /// sections and tasks is out of reach at the defaults (10,000 one-day tasks take 287,818 characters; probed in Node).
    /// Diagramma's text drawing refuses the same source as too large (SVG and PNG read any length, a recorded deliberate
    /// difference), and past a host's node budget a chart stops at the first task over it, with TooManyNodes.
    /// </summary>
    [Fact]
    public void Limits_RefuseTooLargeSourcesAndTasksPastTheBudget() {
        var text = new System.Text.StringBuilder(Head + "section S\n");
        for (int i = 0; text.Length <= 50_000; i++)
            text.Append(CultureInfo.InvariantCulture, $"T{i} :t{i}, 2026-01-01, 1d\n");
        using var context = new MermaidParserContext();
        MermaidDocument large = context.Parse(text.ToString());
        Assert.Null(MermaidDiagram.ArrangeText(large));
        Assert.Contains(large.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.SourceTooLarge);
        string four = Head + "section S\nA :a, 2026-01-01, 1d\nB :b, 2026-01-02, 1d\nC :c, 2026-01-03, 1d\nD :d, 2026-01-04, 1d";
        MermaidDocument document = context.Parse(four);
        Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { MaxNodes = 4 }));
        Diagnostic over = Assert.Single(document.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.TooManyNodes);
        // Sections and tasks count together, as Mermaid 13's checkNodes counts them (diagram-gantt parser/limits.ts): the section
        // and three tasks fill a budget of 4, and the fourth task is the first past it.
        Assert.Equal(four.IndexOf("D :d", StringComparison.Ordinal), over.Span.Start);
        Assert.NotNull(MermaidDiagram.Arrange(context.Parse(four), new PixelLayoutOptions { MaxNodes = 5 }));
        // A section past the budget is refused at the section.
        string two = four + "\nsection T\nE :e, 2026-01-05, 1d";
        MermaidDocument sections = context.Parse(two);
        Assert.Null(MermaidDiagram.Arrange(sections, new PixelLayoutOptions { MaxNodes = 5 }));
        over = Assert.Single(sections.Diagnostics.ToArray(), static d => d.Code == DiagnosticCode.TooManyNodes);
        Assert.Equal(two.IndexOf("section T", StringComparison.Ordinal), over.Span.Start);
    }

    private static PixelScene Arrange(string source, DiagramTheme theme) => Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
        new PixelLayoutOptions { Theme = theme, AvailableWidth = 800, Now = new DateTime(2026, 1, 7) }));
    // LineWidth 1 draws strokes at the scene's widths, as Mermaid writes them (the host default thickens them by 1.25).
    private static XElement Xml(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions { LineWidth = 1 })).Root!;
    private static XElement Draw(string source) => Xml(Arrange(source, DiagramTheme.Mermaid13));
    private static IEnumerable<string> Texts(XElement svg) => svg.Descendants(Svg + "text").Select(static text => text.Value);
    private static float F(XElement element, string name) => float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);
    private static bool Near(XElement element, string name, float value) => element.Attribute(name) is not null && MathF.Abs(F(element, name) - value) < 0.6f;

    /// <summary>Each task bar's x and width, as <c>x width</c> joined by <c>|</c>; a bar's fill and outline are one bar.</summary>
    private static string Bars(XElement svg) => string.Join('|', svg.Descendants(Svg + "rect").Where(static rect => (string?)rect.Attribute("rx") == "3")
        .Select(static rect => $"{F(rect, "x").ToString(CultureInfo.InvariantCulture)} {F(rect, "width").ToString(CultureInfo.InvariantCulture)}").Distinct());
}
