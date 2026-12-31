
using System.Globalization;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;
using Diagramma.Tests.Mermaid.Parsing.Styles;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

[Collection(SerialImaging.Name)]
public sealed class GanttTests {
    private const string MarkerSource = "gantt\nTask: 2026-01-01, 10d\n";
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    [Fact]
    public void PixelGantt_UsesV13DefaultDateFormatUnlessSourceOverridesIt() {
        static string[] Labels(string source) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
            return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "text").Select(x => x.Value).ToArray();
        }
        Assert.Contains("2026-01-01", Labels(MarkerSource + "todayMarker off\n"));
        Assert.Contains("01.01", Labels(MarkerSource + "axisFormat %d.%m\ntodayMarker off\n"));
    }

    /// <summary>A schedule shorter than a second fills the plot as any other does.</summary>
    [Fact]
    public void ScheduleOfMilliseconds_FillsThePlot() {
        static float[] Bars(string format, string unit) {
            return [.. XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            $"gantt\ndateFormat {format}\ntodayMarker off\nA :a, 0, 30{unit}\nB :after a, 20{unit}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })), new RasterOptions()))
            .Descendants(Svg + "rect").Where(static x => x.Attribute("width") is not null).Select(static x => (float)x.Attribute("width")!)];
        }

        float[] seconds = Bars("X", "s");
        Assert.NotEmpty(seconds);
        Assert.Equal(seconds, Bars("x", "ms"));
    }

    [Fact]
    public void CriticalDoneTask_IsFilledAsDoneWithTheCriticalBorder() {
        // Mermaid 13's gantt paint.ts: `doneCrit` takes doneTaskBkgColor and critBorderColor (docs/syntax/gantt.md#2).
        DiagramTheme theme = DiagramTheme.Default;
        string Drawn(string tags) {
            return FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            $"gantt\ndateFormat YYYY-MM-DD\nT :{tags}a1, 2024-01-01, 3d", new PixelLayoutOptions { DefaultTheme = theme })), new RasterOptions());
        }

        static string Hex(int rgb) {
            return "#" + rgb.ToString("x6", CultureInfo.InvariantCulture);
        }

        Assert.Contains(Hex(theme.TaskCritical.Rgb), Drawn("crit, "));
        string both = Drawn("crit, done, ");
        Assert.Contains(Hex(theme.TaskDone.Rgb), both);
        Assert.DoesNotContain(Hex(theme.TaskCritical.Rgb), both);
        Assert.Contains(Hex(theme.GanttCriticalBorder!.Value.Rgb), both);
    }

    [Fact]
    public void ClickThenTaskOnOneLine_ReadsBothAsMermaidDoes() {
        // Mermaid's lexer ends a click after its `href "…"`, so the rest of the line is a task.
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "gantt\ndateFormat YYYY-MM-DD\na :a1, 2024-01-01, 1d\nclick a1 href \"u\" c :2024-01-03, 1d", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        string[] labels = svg.Descendants(Svg + "text").Select(x => x.Value).ToArray();
        Assert.Contains("c", labels);
        Assert.DoesNotContain(labels, label => label.Contains("click", StringComparison.Ordinal));
        Assert.Contains(svg.Descendants(Svg + "a"), link => link.Attributes().Any(attribute => attribute.Value == "u"));
    }

    [Fact]
    public void Width_ChangesTimelineGeometryWithoutChangingDefault() {
        const string source = "gantt\n  dateFormat YYYY-MM-DD\n  todayMarker off\n  Compile: 2026-01-01, 2d\n  Test: 2026-01-03, 3d";
        PixelScene baseline = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        PixelScene narrow = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 300 });
        PixelScene wide = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = 1200 });
        Assert.Equal(300, narrow.GetSize().Width);
        Assert.Equal(1200, wide.GetSize().Width);
        Assert.Equal(baseline.GetSize(), MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }).GetSize());
        static float BarWidth(PixelScene scene) {
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
            // The bar's fill, not its outline (Mermaid 13 strokes a bar with its border colour).
            XElement bar = Assert.Single(root.Descendants(Svg + "rect"), e => (string?)e.Attribute("rx") == "3" && (string?)e.Attribute("fill") is { } fill && fill != "none" && e.Attribute("x") is not null
                && root.Descendants(Svg + "text").Any(t => t.Value == "Compile" && float.Parse((string)t.Attribute("y")!, CultureInfo.InvariantCulture) >= float.Parse((string)e.Attribute("y")!, CultureInfo.InvariantCulture)
                    && float.Parse((string)t.Attribute("y")!, CultureInfo.InvariantCulture) <= float.Parse((string)e.Attribute("y")!, CultureInfo.InvariantCulture) + float.Parse((string)e.Attribute("height")!, CultureInfo.InvariantCulture)));
            return float.Parse((string)bar.Attribute("width")!, CultureInfo.InvariantCulture);
        }
        Assert.True(BarWidth(wide) > BarWidth(narrow));
    }

    [Fact]
    public void Mermaid13_DefaultWidthMatchesReferenceInEveryThemeAndHostBudgetWins() {
        // Mermaid 13's gantt is 1200 px wide without useWidth or availableWidth (diagram-gantt layout/metrics.ts width), in
        // every theme: the theme sets only colours and fonts.
        foreach (PixelLayoutOptions options in (PixelLayoutOptions[])[new(), new() { DefaultTheme = DiagramTheme.Default }, new() { DefaultTheme = DiagramTheme.Classic },
            new() { DefaultTheme = DiagramTheme.Forest }, new() { DefaultTheme = DiagramTheme.Neutral }, new() { DefaultTheme = DiagramTheme.Base }, new() { DefaultTheme = DiagramTheme.ClassicDark }]) {
            Assert.Equal(1200, Assert.IsType<PixelScene>(MermaidDiagram.Arrange(MarkerSource, options)).GetSize().Width);
            Assert.Equal(300, Assert.IsType<PixelScene>(MermaidDiagram.Arrange(MarkerSource, options with { Width = 300 })).GetSize().Width);
        }
        foreach (string theme in (string[])["default", "forest", "neutral", "base", "dark"])
            Assert.Equal(1200, Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"%%{{init: {{'theme': '{theme}'}}}}%%\n" + MarkerSource, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal })).GetSize().Width);
    }

    [Fact]
    public void Mermaid13_DefaultWidthFitsDailyTicksForElevenDaySchedule() {
        const string source = "%%{init: {\"theme\": \"dark\"}}%%\ngantt\naxisFormat %m-%d\ntodayMarker off\nTask: 2026-01-05, 11d";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        string[] labels = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "text").Select(x => x.Value).ToArray();
        for (int day = 5; day <= 16; day++)
            Assert.Contains($"01-{day:00}", labels);
    }

    [Fact]
    public void Mermaid13_UsesReferencePlotPaddingAndRowPitch() {
        const string source = "gantt\ntitle Schedule\ntodayMarker off\nFirst: 2026-01-05, 2d\nSecond: 2026-01-07, 2d";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] bars = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "rect")
            .Where(rect => (string?)rect.Attribute("rx") == "3" && (string?)rect.Attribute("fill") != "none").ToArray();
        Assert.Equal(2, bars.Length);
        Assert.Equal(75, float.Parse(bars[0].Attribute("x")!.Value, CultureInfo.InvariantCulture), 2);
        Assert.Equal(50, float.Parse(bars[0].Attribute("y")!.Value, CultureInfo.InvariantCulture), 2);
        Assert.Equal(24, float.Parse(bars[1].Attribute("y")!.Value, CultureInfo.InvariantCulture) - float.Parse(bars[0].Attribute("y")!.Value, CultureInfo.InvariantCulture), 2);
        Assert.Equal(20, float.Parse(bars[0].Attribute("height")!.Value, CultureInfo.InvariantCulture), 2);
    }

    [Fact]
    public void Mermaid13_GridUsesReferenceExtentsColorAndLayerOrder() {
        const string source = "%%{init: {\"themeVariables\": {\"gridColor\": \"#123456\"}}}%%\n"
            + "gantt\ntitle Schedule\ntodayMarker off\nsection Work\nFirst: 2026-01-05, 2d\nSecond: 2026-01-07, 2d";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { LineWidth = 1 })).Root!;
        XElement[] elements = root.Descendants().ToArray();
        XElement[] lines = elements.Where(element => element.Name == Svg + "line").ToArray();
        Assert.NotEmpty(lines);
        Assert.All(lines, line => {
            Assert.Equal(line.Attribute("x1")!.Value, line.Attribute("x2")!.Value);
            Assert.Equal("35", line.Attribute("y1")!.Value);
            Assert.Equal("98", line.Attribute("y2")!.Value);
            Assert.Equal("#123456", line.Attribute("stroke")!.Value);
            Assert.Equal("0.8", line.Attribute("stroke-opacity")!.Value);
        });
        XElement band = Assert.Single(elements, element => element.Name == Svg + "rect" && (string?)element.Attribute("fill-opacity") == "0.2");
        Assert.True(Array.IndexOf(elements, lines[^1]) < Array.IndexOf(elements, band));
    }

    [Fact]
    public void Mermaid13_MilestoneUsesReferenceDiamondAndAccurateHitArea() {
        const string source = "gantt\ntitle Schedule\ntodayMarker off\nFirst: 2026-01-05, 2d\nFinish: milestone, 2026-01-07, 0d";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(148, scene.GetSize().Height);
        XElement diamond = Assert.Single(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "polygon"), polygon => (string?)polygon.Attribute("fill") != "none");
        // The square's 3 px corners (rx/ry, scaled 0.8 with it) take the top point 2.4 × (√2 - 1) below the sharp 72.69.
        Assert.Contains("1125,73.68", diamond.Attribute("points")!.Value);
        Assert.Equal(20, diamond.Attribute("points")!.Value.Split(' ').Length);
        Assert.NotNull(scene.Chart!.HitTest(new System.Numerics.Vector2(1125, 84)));
        Assert.Null(scene.Chart.HitTest(new System.Numerics.Vector2(1115, 74)));
    }

    [Fact]
    public void Mermaid13_SectionBandsUseReferenceColorsAndSourceOverrides() {
        const string body = "gantt\ntodayMarker off\nsection One\nA: 2026-01-05, 1d\nsection Two\nB: 2026-01-06, 1d\nsection Three\nC: 2026-01-07, 1d";
        const string preamble = "%%{init: {\"theme\": \"dark\", \"themeVariables\": {\"sectionBkgColor\": \"#123456\", \"altSectionBkgColor\": \"#abcdef\", \"sectionBkgColor2\": \"#654321\"}}}%%\n";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(preamble + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        string[] colors = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "rect")
            .Where(rect => (string?)rect.Attribute("fill-opacity") == "0.2").Select(rect => rect.Attribute("fill")!.Value).ToArray();
        Assert.Equal(["#123456", "#abcdef", "#654321"], colors);

        PixelScene dark = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {\"theme\": \"dark\"}}%%\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        string[] defaults = XDocument.Parse(FlatSvg.EncodeToString(dark, new RasterOptions())).Descendants(Svg + "rect")
            .Where(rect => (string?)rect.Attribute("fill-opacity") == "0.2").Select(rect => rect.Attribute("fill")!.Value).ToArray();
        // Mermaid 13's indigo dark band: the box border 80% over the page; its alternate band white (diagram-gantt theme/table.ts).
        Assert.Equal(["#7276ca", "#ffffff", "#7276ca"], defaults);
    }

    [Fact]
    public void Mermaid13_UnsectionedTasksHaveReferenceSectionBand() {
        const string source = "gantt\ntodayMarker off\nFirst: 2026-01-05, 2d\nSecond: 2026-01-07, 2d";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement band = Assert.Single(XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "rect"),
            rect => (string?)rect.Attribute("fill-opacity") == "0.2");
        Assert.Equal("48", (string?)band.Attribute("height"));
    }

    [Fact]
    public void Mermaid13_DarkThemeUsesReferenceTaskColorsAndHonorsOverrides() {
        const string body = "gantt\ntodayMarker off\nPlain: 2026-01-05, 1d\nDone: done, 2026-01-06, 1d\nActive: active, 2026-01-07, 1d\nCritical: crit, 2026-01-08, 1d";
        static string[] Colors(string source) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "rect")
                .Where(rect => (string?)rect.Attribute("rx") == "3" && (string?)rect.Attribute("fill") != "none").Select(rect => rect.Attribute("fill")!.Value).ToArray();
        }
        Assert.Equal(["#1f2020", "#3d4181", "#595c5c", "#ff0000"], Colors("%%{init: {\"theme\": \"dark\"}}%%\n" + body));
        Assert.Equal(["#123456", "#abcdef", "#654321", "#ff00ff"], Colors("%%{init: {\"theme\": \"dark\", \"themeVariables\": {\"taskBkgColor\": \"#123456\", \"doneTaskBkgColor\": \"#abcdef\", \"activeTaskBkgColor\": \"#654321\", \"critBkgColor\": \"#ff00ff\"}}}%%\n" + body));
    }

    [Fact]
    public void Mermaid13_TaskBordersHonorSourceOverrides() {
        const string source = "%%{init: {\"theme\": \"dark\", \"themeVariables\": {\"taskBorderColor\": \"#123456\", \"doneTaskBorderColor\": \"#abcdef\", \"activeTaskBorderColor\": \"#654321\", \"critBorderColor\": \"#ff00ff\"}}}%%\n"
            + "gantt\ntodayMarker off\nPlain: 2026-01-05, 1d\nDone: done, 2026-01-06, 1d\nActive: active, 2026-01-07, 1d\nCritical: crit, 2026-01-08, 1d";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        string[] colors = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "rect")
            .Where(rect => (string?)rect.Attribute("rx") == "3" && (string?)rect.Attribute("fill") == "none")
            .Select(rect => rect.Attribute("stroke")!.Value).ToArray();
        Assert.Equal(["#123456", "#abcdef", "#654321", "#ff00ff"], colors);
    }

    [Fact]
    public void Mermaid13_TaskLabelColorsHonorSourceOverridesAndMilestonesAreItalic() {
        const string source = "%%{init: {'themeVariables': {'taskTextColor': '#123456', 'taskTextDarkColor': '#abcdef', 'critTextColor': '#654321', 'taskTextOutsideColor': '#ff00ff'}}}%%\n"
            + "gantt\ntodayMarker off\nPlain: 2026-01-05, 1d\nDone: done, 2026-01-06, 1d\nActive: active, 2026-01-07, 1d\nCritical: crit, 2026-01-08, 1d\nRelease: milestone, 2026-01-09, 0d";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] labels = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "text").ToArray();
        foreach ((string text, string color) in new[] { ("Plain", "#123456"), ("Done", "#abcdef"), ("Active", "#abcdef"), ("Critical", "#654321"), ("Release", "#ff00ff") })
            Assert.Equal(color, (string?)Assert.Single(labels, label => label.Value == text).Attribute("fill"));
        Assert.Equal("italic", (string?)Assert.Single(labels, label => label.Value == "Release").Attribute("font-style"));
    }

    [Fact]
    public void Mermaid13_TextOverridesRetainReduxTaskFills() {
        const string body = "gantt\ntodayMarker off\nPlain: 2026-01-05, 1d\nDone: done, 2026-01-06, 1d\nActive: active, 2026-01-07, 1d";
        const string settings = "---\nconfig:\n  themeVariables:\n    taskTextColor: \"#123456\"\n    taskTextDarkColor: \"#abcdef\"\n---\n";
        foreach (string source in new[] { body, settings + body }) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            string[] fills = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "rect")
                .Where(rect => (string?)rect.Attribute("rx") == "3" && (string?)rect.Attribute("fill") != "none")
                .Select(rect => rect.Attribute("fill")!.Value).ToArray();
            Assert.Equal(["#cccccc", "#d3d3d3", "#ffffff"], fills);
        }
    }

    [Fact]
    public void Mermaid13_UsesReferenceTaskSectionAndDateFontSizes() {
        const string source = "gantt\ntitle Schedule\naxisFormat %m-%d\ntodayMarker off\nsection Work\nTask: 2026-01-05, 2d";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] labels = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "text").ToArray();
        Assert.Equal("11", Assert.Single(labels, label => label.Value == "Task").Attribute("font-size")!.Value);
        XElement section = Assert.Single(labels, label => label.Value == "Work");
        Assert.Equal("11", section.Attribute("font-size")!.Value);
        Assert.Null(section.Attribute("font-weight"));
        // Mermaid 13 labels every tick: ticks six hours apart repeat the date.
        Assert.Contains(labels, static label => label.Value == "01-05");
        Assert.All(labels.Where(static label => label.Value == "01-05"), static label => Assert.Equal("10", label.Attribute("font-size")!.Value));
        XElement title = Assert.Single(labels, label => label.Value == "Schedule");
        Assert.Equal("18", title.Attribute("font-size")!.Value);
        Assert.Null(title.Attribute("font-weight"));
    }

    [Fact]
    public void Mermaid13_DarkThemeUsesTaskAndSectionTextColors() {
        const string source = "%%{init: {\"theme\": \"dark\"}}%%\ngantt\naxisFormat %m-%d\ntodayMarker off\nsection Work\nTask: 2026-01-05, 2d\nDone: done, 2026-01-07, 2d";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] labels = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "text").ToArray();
        Assert.Equal("#e8e9f7", Assert.Single(labels, label => label.Value == "Task").Attribute("fill")!.Value);
        Assert.Equal("#e8e9f7", Assert.Single(labels, label => label.Value == "Done").Attribute("fill")!.Value);
        Assert.Equal("#e8e9f7", Assert.Single(labels, label => label.Value == "Work").Attribute("fill")!.Value);
        Assert.Contains(labels, static label => label.Value == "01-05");
        Assert.All(labels.Where(static label => label.Value == "01-05"), static label => Assert.Equal("#e8e9f7", label.Attribute("fill")!.Value));
    }

    private static XElement[] Texts800(string source) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = 800 }));
        return XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "text").ToArray();
    }

    // Mermaid 13 labels every tick, so ticks six hours apart repeat their date (diagram-gantt layout/ticks.ts tickLabel); the
    // last one reaches into the right padding, as Mermaid's does.
    [Fact]
    public void Mermaid13_Axis_LabelsEveryTick() {
        string[] labels = [.. Texts800("gantt\ndateFormat YYYY-MM-DD\nsection Build\nCode :crit, a1, 2024-01-01, 3d").Select(static text => text.Value)];
        Assert.Equal(4, labels.Count(static label => label == "2024-01-01"));
        Assert.Equal(4, labels.Count(static label => label == "2024-01-03"));
        Assert.Contains("2024-01-04", labels);
    }

    // A label that would overlap the one before is left out, only where Mermaid's overlap too: daily ticks 46 pixels apart.
    [Fact]
    public void Mermaid13_Axis_LeavesOutOverlappingLabels() {
        string[] labels = [.. Texts800("gantt\ndateFormat YYYY-MM-DD\nA: a, 2024-01-01, 14d").Select(static text => text.Value)];
        Assert.Contains("2024-01-01", labels);
        Assert.DoesNotContain("2024-01-02", labels);
    }

    // Right of its bar unless it would pass the chart's width less half the left padding, else left (diagram-gantt
    // layout/bars.ts labelOf): whole, not cut short at the axis's end.
    [Theory]
    [InlineData("Create tests for renderer", true)]
    [InlineData("Add to mermaid", true)]
    [InlineData("Release", false)]
    public void Mermaid13_TaskLabel_RightOfItsBarIntoThePadding(string label, bool right) {
        const string Source = "gantt\ndateFormat YYYY-MM-DD\nA: a, 2014-01-06, 18d\nCreate tests for renderer: b, 2014-01-19, 2d\n" +
            "Add to mermaid: c, after b, 1d\nRelease: milestone, 2014-01-24, 0d";
        XElement text = Assert.Single(Texts800(Source), text => text.Value == label);
        // On an axis from 75 to 725 over 18 days the bars end on days 15, 16 and 18.
        float end = 75 + (650 / 18f * (label[0] switch { 'C' => 15, 'A' => 16, _ => 18 }));
        Assert.Equal(right, float.Parse(text.Attribute("x")!.Value, CultureInfo.InvariantCulture) > end);
    }

    [Theory]
    [InlineData(300.1f, 301)]
    [InlineData(50000f, 16384)]
    public void Width_RoundsAndCapsTimelineWidth(float available, int expected) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(MarkerSource, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Width = available }));
        Assert.Equal(expected, scene.GetSize().Width);
    }

    private static (PixelScene Scene, XElement? Marker) Marker(string source, DateTime now, int scale = 1) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Now = now }));
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions { Scale = scale, LineWidth = 1 });
        XElement root = XDocument.Parse(svg).Root!;
        return (scene, root.Descendants(Svg + "line").SingleOrDefault(static line => (string?)line.Attribute("stroke") is "#ff0000" or "#123456"));
    }

    [Fact]
    public void TodayMarker_UsesCurrentTimeAndRespectsOffAndRange() {
        DateTime start = new(2026, 1, 1), midpoint = start.AddDays(5), end = start.AddDays(10);
        float x0 = X(Marker(MarkerSource, start).Marker);
        float x1 = X(Marker(MarkerSource, midpoint).Marker);
        float x2 = X(Marker(MarkerSource, end).Marker);
        Assert.Equal((x0 + x2) / 2, x1, 1f);
        Assert.Null(Marker(MarkerSource, start.AddTicks(-1)).Marker);
        Assert.Null(Marker(MarkerSource, end.AddTicks(1)).Marker);
        Assert.Null(Marker(MarkerSource + "todayMarker off", midpoint).Marker);
        Assert.NotNull(Marker(MarkerSource + "todayMarker off\ntodayMarker stroke:#123456", midpoint).Marker);

        static float X(XElement? marker) {
            return float.Parse(Assert.IsType<XElement>(marker).Attribute("x1")!.Value, CultureInfo.InvariantCulture);
        }
    }

    [Fact]
    public void TodayMarker_StylesSvgAndRasterAndScales() {
        const string source = MarkerSource + "todayMarker stroke-width:5px,stroke:rgb(18,52,86),opacity:0.5";
        (PixelScene scene, XElement? element) = Marker(source, new DateTime(2026, 1, 6, 7, 7, 0), 2);
        XElement marker = Assert.IsType<XElement>(element);
        Assert.Equal("10", (string?)marker.Attribute("stroke-width"));
        Assert.Equal("0.5", (string?)marker.Attribute("stroke-opacity"));
        int x = (int)float.Parse(marker.Attribute("x1")!.Value, CultureInfo.InvariantCulture);
        int y = (int)float.Parse(marker.Attribute("y1")!.Value, CultureInfo.InvariantCulture) + 2;
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Scale = 2, LineWidth = 1, Labels = RasterLabels.Overlay });
        Assert.InRange(ImagingSamples.Alpha(raster, x, y), 120, 136);
        Assert.Equal(0x123456, ImagingSamples.Rgb(raster, x, y));
        (_, XElement? combined) = Marker(source + ",stroke-opacity:0.5", new DateTime(2026, 1, 6), 2);
        Assert.Equal("0.25", (string?)combined!.Attribute("stroke-opacity"));
    }

    [Theory]
    [InlineData("---\nconfig:\n  themeVariables:\n    todayLineColor: '#123456'\n---\n")]
    [InlineData("%%{init: {'theme': 'base', 'themeVariables': {'todayLineColor': '#123456'}}}%%\n")]
    public void TodayMarker_SourceThemeColorsSvgAndRaster(string config) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(config + MarkerSource);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Now = new DateTime(2026, 1, 6, 7, 7, 0) }));
        Assert.False(document.HasErrors);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { LineWidth = 1 })).Root!;
        XElement marker = Assert.Single(root.Descendants(Svg + "line"), static line => (string?)line.Attribute("stroke") == "#123456");
        int x = (int)float.Parse(marker.Attribute("x1")!.Value, CultureInfo.InvariantCulture);
        int y = (int)float.Parse(marker.Attribute("y1")!.Value, CultureInfo.InvariantCulture) + 2;
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { LineWidth = 1, Labels = RasterLabels.Overlay });
        Assert.Equal(0x123456, ImagingSamples.Rgb(raster, x, y));
    }

    /// <summary>
    /// Each of the nineteen gantt theme variables, set to its own colour, takes the role Mermaid 13.0.0 gives it in Edge
    /// (classic): section, exclude and task fills on bars, borders on their outlines, the grid and today lines, the vert
    /// marker's line and label, and the four task text inks.
    /// </summary>
    [Theory]
    [InlineData("sectionBkgColor", "rect", "fill")]
    [InlineData("altSectionBkgColor", "rect", "fill")]
    [InlineData("sectionBkgColor2", "rect", "fill")]
    [InlineData("excludeBkgColor", "rect", "fill")]
    [InlineData("gridColor", "line", "stroke")]
    [InlineData("todayLineColor", "line", "stroke")]
    [InlineData("vertLineColor", "line", "stroke")]
    [InlineData("taskBkgColor", "rect", "fill")]
    [InlineData("taskBorderColor", "rect", "stroke")]
    [InlineData("activeTaskBkgColor", "rect", "fill")]
    [InlineData("activeTaskBorderColor", "rect", "stroke")]
    [InlineData("doneTaskBkgColor", "rect", "fill")]
    [InlineData("doneTaskBorderColor", "rect", "stroke")]
    [InlineData("critBkgColor", "rect", "fill")]
    [InlineData("critBorderColor", "rect", "stroke")]
    [InlineData("taskTextColor", "text", "fill")]
    [InlineData("critTextColor", "text", "fill")]
    [InlineData("taskTextOutsideColor", "text", "fill")]
    [InlineData("taskTextDarkColor", "text", "fill")]
    public void ThemeVariables_TakeTheirMermaid13Roles(string variable, string element, string attribute) {
        const string body = "gantt\ndateFormat YYYY-MM-DD\nexcludes weekends\nsection A\nDone task :done, d1, 2026-12-11, 3d\nActive task :active, a1, after d1, 3d\n"
            + "section B\nCritical task :crit, c1, 2026-12-12, 4d\nPlain task :p1, 2026-12-13, 2d\nA very very long task name that spills outside :p2, 2026-12-14, 1d\n"
            + "section C\nVert :vert, v1, 2026-12-15, 0d\nDone crit :done, crit, dc, 2026-12-16, 2d\nSpan :sp, 2026-12-19, 10d\n";
        string source = "---\nconfig:\n  theme: default\n  themeVariables:\n    " + variable + ": '#13579b'\n---\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Now = new DateTime(2026, 12, 22) }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(Svg + element), item => (string?)item.Attribute(attribute) == "#13579b");
    }

    [Fact]
    public void TodayMarker_SourceAndStrokePrecedenceAndHostThemeOptOut() {
        const string prefix = "---\nconfig:\n  themeVariables:\n    todayLineColor: '#123456'\n---\n%%{init: {'themeVariables': {'todayLineColor': '#abcdef'}}}%%\n";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Now = new DateTime(2026, 1, 6) };
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(prefix + MarkerSource, options), new RasterOptions());
        Assert.Contains("stroke=\"#abcdef\"", svg);
        svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(prefix + MarkerSource + "todayMarker stroke:#123456", options), new RasterOptions());
        Assert.Contains("stroke=\"#123456\"", svg);
        Assert.DoesNotContain("stroke=\"#abcdef\"", svg);
        options = options with { Theme = DiagramTheme.Classic with { GanttToday = 0x456789 } };
        svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(prefix + MarkerSource, options), new RasterOptions());
        Assert.Contains("stroke=\"#456789\"", svg);
        Assert.DoesNotContain("stroke=\"#abcdef\"", svg);
        svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(prefix + MarkerSource + "todayMarker off", options), new RasterOptions());
        Assert.DoesNotContain("stroke=\"#456789\"", svg);
    }

    [Fact]
    public void TodayMarker_BuiltInThemesAndInvalidVariableHaveDefaults() {
        Assert.Equal(0xff0000, DiagramTheme.Classic.GanttToday);
        Assert.Equal(0xff0000, DiagramTheme.Base.GanttToday);
        Assert.Equal(0xff0000, DiagramTheme.Forest.GanttToday);
        Assert.Equal(0xdb5757, DiagramTheme.ClassicDark.GanttToday);
        Assert.Equal(0xdd4422, DiagramTheme.Neutral.GanttToday);
        Assert.Equal(DiagramTheme.ClassicDark.GanttToday, DiagramTheme.FromMermaid("dark", new Dictionary<string, string> { ["todayLineColor"] = "not-a-color" })!.GanttToday);
        Assert.Equal(0xfa7a7a, DiagramTheme.FromMermaid("base", new Dictionary<string, string> { ["todayLineColor"] = "rgba(255,0,0,0.5)" })!.GanttToday);
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange(MarkerSource, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic with { GanttToday = -1 } }));
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(MarkerSource, new PixelLayoutOptions { Theme = DiagramTheme.ClassicDark, Now = new DateTime(2026, 1, 6) }), new RasterOptions());
        Assert.Contains("stroke=\"#db5757\"", svg);
        svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange("%%{init: {'theme': 'dark'}}%%\n" + MarkerSource, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Now = new DateTime(2026, 1, 6) }), new RasterOptions());
        Assert.Contains("stroke=\"#db5757\"", svg);
        svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(MarkerSource, new PixelLayoutOptions { Theme = DiagramTheme.Classic with { GanttToday = null }, Now = new DateTime(2026, 1, 6) }), new RasterOptions());
        Assert.Contains("stroke=\"#ff0000\"", svg);
    }

    [Fact]
    public void TodayMarker_DefaultsToLocalClock() {
        DateTime date = DateTime.Today;
        string start = date.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange($"gantt\nTask: {start}, 3d", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions());
        Assert.Contains("stroke=\"#ff0000\"", svg, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("todayMarker stroke:#123456,filter:url(x)")]
    [InlineData("todayMarker stroke-width:-1")]
    [InlineData("todayMarker opacity:2")]
    public void TodayMarker_ReportsUnsupportedStyle(string style) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(MarkerSource + style);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Now = new DateTime(2026, 1, 6) }));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Theory]
    [InlineData("excludes weekends", "2026-01-09", 0.2, 0.4)]
    [InlineData("excludes weekends\nincludes 2026-01-10", "2026-01-09", 0.5, 0.25)]
    [InlineData("excludes weekends\nweekend friday", "2026-01-08", 0.2, 0.4)]
    [InlineData("excludes 2026-01-10", "2026-01-09", 0.25, 0.25)]
    public void ExcludedDays_ShadeResolvedDates(string settings, string start, double offset, double fraction) {
        (PixelScene? scene, XElement? root) = ExclusionScene($"gantt\ntodayMarker off\n{settings}\nTask: {start}, 3d");
        XElement shade = Assert.Single(Shades(root));
        (double left, double right) = Plot(root);
        double width = right - left;
        Assert.Equal(left + (width * offset), Number(shade, "x"), 1);
        Assert.Equal(width * fraction, Number(shade, "width"), 1);
        Assert.True(shade.ElementsAfterSelf().Any(element => element.Name == Svg + "line"));

        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { LineWidth = 1, Labels = RasterLabels.Overlay });
        int x = (int)(Number(shade, "x") + (Number(shade, "width") * 0.37));
        int y = (int)Number(shade, "y") + 1;
        Assert.InRange(ImagingSamples.Alpha(raster, x, y), 40, 56);
    }

    [Theory]
    [InlineData("---\nconfig:\n  themeVariables:\n    excludeBkgColor: '#123456'\n---\n")]
    [InlineData("%%{init: {'theme': 'base', 'themeVariables': {'excludeBkgColor': '#123456'}}}%%\n")]
    public void ExcludedDays_SourceThemeColorsSvgAndRaster(string config) {
        const string body = "gantt\ntodayMarker off\nexcludes weekends\nTask: 2026-01-09, 3d";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(config + body);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.False(document.HasErrors);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement shade = Assert.Single(root.Descendants(Svg + "rect"), static element => (string?)element.Attribute("fill") == "#123456");
        Assert.Null(shade.Attribute("fill-opacity"));
        Assert.True(Number(shade, "x") >= Plot(root).Left);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { LineWidth = 1, Labels = RasterLabels.Overlay });
        int x = (int)(Number(shade, "x") + (Number(shade, "width") * 0.37));
        int y = (int)Number(shade, "y") + 1;
        Assert.Equal(0x123456, ImagingSamples.Rgb(raster, x, y));
        Assert.Equal(255, ImagingSamples.Alpha(raster, x, y));
    }

    [Fact]
    public void ExcludedDays_SourcePrecedenceAndHostThemeOptOut() {
        const string source = "---\nconfig:\n  themeVariables:\n    excludeBkgColor: '#123456'\n---\n%%{init: {'themeVariables': {'excludeBkgColor': '#abcdef'}}}%%\ngantt\ntodayMarker off\nexcludes weekends\nTask: 2026-01-09, 3d";
        PixelScene sourceTheme = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains("fill=\"#abcdef\"", FlatSvg.EncodeToString(sourceTheme, new RasterOptions()));
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Classic with { GanttExcluded = 0x456789 } };
        PixelScene hostTheme = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        Assert.Contains("fill=\"#456789\"", FlatSvg.EncodeToString(hostTheme, new RasterOptions()));
        Assert.DoesNotContain("fill=\"#abcdef\"", FlatSvg.EncodeToString(hostTheme, new RasterOptions()));
    }

    /// <summary>A label beside its bar can stand over a day left out: Mermaid 13.0.0's #eeeeee hides the dark theme's light text.</summary>
    [Fact]
    public void ExcludedDays_DarkBandKeepsTheLabelsReadable() {
        const string body = "gantt\nexcludes weekends\nA task with a long name: 2026-01-09, 1d\nB: 2026-01-12, 1d";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange("---\nconfig:\n  theme: dark\n---\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#353642");
        Assert.Equal(0xeeeeee, DiagramTheme.Default.GanttExcluded);
    }

    [Fact]
    public void ExcludedDays_BuiltInThemesAndInvalidVariableHaveDefaults() {
        Assert.Equal(0xeeeeee, DiagramTheme.Classic.GanttExcluded);
        Assert.NotEqual(DiagramTheme.Classic.GanttExcluded, DiagramTheme.ClassicDark.GanttExcluded);
        Assert.Equal(DiagramTheme.Classic.GanttExcluded, DiagramTheme.FromMermaid("default", new Dictionary<string, string> { ["excludeBkgColor"] = "not-a-color" })!.GanttExcluded);
        Assert.Equal(0x123456, DiagramTheme.FromMermaid("base", new Dictionary<string, string> { ["excludeBkgColor"] = "#123456" })!.GanttExcluded);
        Assert.Equal(0xff8080, DiagramTheme.FromMermaid("default", new Dictionary<string, string> { ["excludeBkgColor"] = "rgba(255,0,0,0.5)" })!.GanttExcluded);
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange("gantt\nA: 2026-01-01, 1d", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic with { GanttExcluded = -1 } }));
    }

    [Fact]
    public void ExcludedDays_ClipPartialDaysAndHandleMaximumDate() {
        const string prefix = "gantt\ntodayMarker off\ndateFormat YYYY-MM-DD HH:mm\n";
        (PixelScene _, XElement? root) = ExclusionScene(prefix + "excludes 2026-01-02\nA: milestone, 2026-01-02 12:00, 0d\nB: milestone, 2026-01-03 12:00, 0d");
        XElement shade = Assert.Single(Shades(root));
        (double left, double right) = Plot(root);
        Assert.Equal(left, Number(shade, "x"), 1);
        Assert.Equal((right - left) / 2, Number(shade, "width"), 1);

        // Mermaid 13 draws a run only once a day after it is not excluded: a run still open at the chart's end is not drawn.
        (_, root) = ExclusionScene(prefix + "excludes 9999-12-31\nA: milestone, 9999-12-30 12:00, 0d\nB: milestone, 9999-12-31 23:59, 0d");
        Assert.Empty(Shades(root));
        (_, root) = ExclusionScene(prefix + "excludes 9999-12-30\nA: milestone, 9999-12-30 12:00, 0d\nB: milestone, 9999-12-31 23:59, 0d");
        shade = Assert.Single(Shades(root));
        Assert.Equal(Plot(root).Left, Number(shade, "x"), 1);
    }

    [Fact]
    public void ExcludedDays_LongRangeReportsOmittedShading() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\nexcludes weekends\nA: milestone, 2020-01-01, 0d\nB: milestone, 2026-01-01, 0d");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Empty(Shades(root));
    }

    [Fact]
    public void ExcludedDays_MultipleRangesAndIncludedExceptions() {
        (PixelScene _, XElement? root) = ExclusionScene("gantt\ntodayMarker off\nexcludes weekends\nTask: 2026-01-09, 10d");
        Assert.Equal(2, Shades(root).Count());

        (_, root) = ExclusionScene("gantt\ntodayMarker off\nexcludes weekends\nincludes 2026-01-10, 2026-01-11\nTask: 2026-01-09, 3d");
        Assert.Empty(Shades(root));
    }

    [Fact]
    public void ExcludedDays_FiveYearsIsSupported() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\nexcludes weekends\nA: milestone, 2020-01-01, 0d\nB: milestone, 2025-01-01, 0d");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.True(Shades(root).Count() > 200);
    }

    private static (PixelScene Scene, XElement Root) ExclusionScene(string source) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        return (scene, XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!);
    }

    private static IEnumerable<XElement> Shades(XElement root) =>
        root.Descendants(Svg + "rect").Where(static element => element.Attribute("fill-opacity") is { } opacity
            && Math.Abs(double.Parse(opacity.Value, CultureInfo.InvariantCulture) - (48d / 255)) < 0.005);

    // Mermaid 13's time axis has no line of its own; its plot runs leftPadding 75 in from the left to rightPadding 75 in from
    // the right of the chart's width (diagram-gantt layout/chart.ts plotWidth, metrics.ts defaults).
    private static (double Left, double Right) Plot(XElement root) => (75, Number(root, "width") - 75);

    // Excluded days sit under the grid, from gridLineStartPadding 35 to the bottom axis (diagram-gantt layout/parts.ts excludesOf).
    [Fact]
    public void ExcludedDays_SpanTheGridUnderItsLines() {
        (PixelScene _, XElement? root) = ExclusionScene("gantt\ntodayMarker off\nexcludes weekends\nTask: 2026-01-09, 3d");
        XElement shade = Assert.Single(Shades(root));
        Assert.Equal(35, Number(shade, "y"), 1);
        // One row: the chart is 2 topPaddings and a 24 px row tall, and the bottom axis is a topPadding above its foot.
        Assert.Equal(50 + 24 - 35, Number(shade, "height"), 1);
        XElement tick = root.Descendants(Svg + "line").First(static line => (string?)line.Attribute("x1") == (string?)line.Attribute("x2"));
        Assert.Equal(35, Number(tick, "y1"), 1);
        Assert.Equal(50 + 24, Number(tick, "y2"), 1);
        Assert.True(shade.IsBefore(tick));
    }

    // Mermaid 13 reads gantt.barHeight, barGap, topPadding, gridLineStartPadding, leftPadding, rightPadding and useWidth
    // (diagram-gantt layout/env.ts:115-180): the grid starts gridLineStartPadding down and ends topPadding above a chart of two
    // topPaddings and a row of barHeight + barGap, and the plot runs from leftPadding to useWidth less rightPadding.
    [Fact]
    public void Configuration_SetsTheBarsPaddingsAndWidth() {
        (PixelScene _, XElement? root) = ExclusionScene("%%{init: {\"gantt\": {\"barHeight\": 30, \"barGap\": 10, \"topPadding\": 60, \"gridLineStartPadding\": 20, "
            + "\"leftPadding\": 100, \"rightPadding\": 40, \"useWidth\": 900}}}%%\ngantt\ntodayMarker off\nexcludes weekends\nTask: 2026-01-09, 3d");
        Assert.Equal(900, Number(root, "width"), 1);
        XElement shade = Assert.Single(Shades(root));
        Assert.Equal(20, Number(shade, "y"), 1);
        Assert.Equal(60 + 40 - 20, Number(shade, "height"), 1);
        XElement bar = root.Descendants(Svg + "rect").First(static rect => (string?)rect.Attribute("rx") is not null and not "0");
        Assert.Equal(30, Number(bar, "height"), 1);
        Assert.Equal(100, Number(bar, "x"), 1);
        Assert.Equal(900 - 40, Number(bar, "x") + Number(bar, "width"), 1);
    }

    [Fact]
    public void Configuration_ValuesMermaidIgnoresKeepTheDefaults() {
        (PixelScene _, XElement? plain) = ExclusionScene("gantt\ntodayMarker off\nTask: 2026-01-09, 3d");
        (PixelScene _, XElement? ignored) = ExclusionScene("%%{init: {\"gantt\": {\"barHeight\": -3, \"topPadding\": \"60\", \"numberSectionStyles\": 0, \"fontSize\": 0}}}%%\n"
            + "gantt\ntodayMarker off\nTask: 2026-01-09, 3d");
        Assert.Equal(Number(plain, "height"), Number(ignored, "height"), 1);
    }

    private static double Number(XElement element, string name) =>
        double.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData(40)]
    [InlineData(100)]
    public void Gantt_ResolvesDependenciesDurationsStatusesAndMilestones(int width) {
        const string source = "gantt\ntitle Release\ndateFormat YYYY-MM-DD\nsection Build\nCompile :done, a, 2026-11-20, 2d\nTest :crit, active, b, after a, 3d\nsection Ship\nRelease :milestone, m, after b, 0d\nFollowup :after b a, 1d";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width })!;
        Assert.NotNull(scene);
        Assert.Contains("Release", scene.ToText());
        Assert.Contains("Build", scene.ToText());
        Assert.Contains("Ship", scene.ToText());
        Assert.Equal(4, scene.Schedule.Length);
        Assert.Equal("a", scene.Schedule.Span[0].Id);
        Assert.Equal(new DateTime(2026, 11, 20), scene.Schedule.Span[0].Start);
        Assert.Equal(new DateTime(2026, 11, 22), scene.Schedule.Span[0].End);
        Assert.Equal(scene.Schedule.Span[0].End, scene.Schedule.Span[1].Start);
        Assert.Equal(new DateTime(2026, 11, 25), scene.Schedule.Span[1].End);
        Assert.Equal(new DateTime(2026, 11, 25), scene.Schedule.Span[2].Start);
        Assert.Equal(scene.Schedule.Span[2].Start, scene.Schedule.Span[2].End);
        Assert.Equal(ScheduleTaskStatus.Critical | ScheduleTaskStatus.Active, scene.Schedule.Span[1].Status);
        // The text is Mermaid 13's: each status in brackets after the label, a milestone as a diamond, the bars left to right.
        string[] rows = scene.ToText().Split('\n');
        string compile = Assert.Single(rows, static row => row.StartsWith("Compile [done]", StringComparison.Ordinal));
        string test = Assert.Single(rows, static row => row.StartsWith("Test [active, critical]", StringComparison.Ordinal));
        Assert.Contains(rows, static row => row.StartsWith("Release [milestone]", StringComparison.Ordinal));
        Assert.Contains('◆', scene.ToText());
        if (width == 100)
            Assert.True(compile.IndexOf('█', StringComparison.Ordinal) < test.IndexOf('█', StringComparison.Ordinal));
        Raster raster = scene.Rasterize(4, 8);
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(raster.ToSixel(), raster.Width, raster.Height));
    }

    [Fact]
    public void Gantt_ExcludesWeekendsAndDatesAndUsesImplicitPreviousEnd() {
        TextScene scene = MermaidDiagram.ArrangeText("gantt\nexcludes weekends, 2026-11-23\nTask :a, 2026-11-20, 2d\nNext :1d", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        Assert.Equal(new DateTime(2026, 11, 20), scene.Schedule.Span[0].Start);
        Assert.Equal(new DateTime(2026, 11, 25), scene.Schedule.Span[0].End);
        Assert.Equal(scene.Schedule.Span[0].End, scene.Schedule.Span[1].Start);
        Assert.Equal(new DateTime(2026, 11, 26), scene.Schedule.Span[1].End);
    }

    [Theory]
    [InlineData("2026-01-09, 86400005ms", "2026-01-09 00:00", "2026-01-12 00:00:00.005")]
    [InlineData("2026-01-09, 1d\nNext :1ms", "2026-01-12 00:00", "2026-01-12 00:00:00.001")]
    [InlineData("2026-01-09, 129600001ms", "2026-01-09 00:00", "2026-01-12 12:00:00.001")]
    public void Gantt_SubDayRemainderOnExcludedDaySkipsWholeDays(string task, string start, string end) {
        // Mermaid 13 adds the duration, then pushes the end a whole day per excluded day (schedule.ts pushEnd).
        foreach (bool pixels in new[] { false, true }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("gantt\ntodayMarker off\nexcludes weekends\nTask :" + task);
            if (pixels) {
                Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
                Assert.False(document.HasErrors, string.Join('\n', document.Diagnostics.ToArray()));
                continue;
            }
            TextScene scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 100 });
            Assert.False(document.HasErrors, string.Join('\n', document.Diagnostics.ToArray()));
            ScheduleTask last = scene.Schedule.Span[^1];
            Assert.Equal(DateTime.Parse(start, CultureInfo.InvariantCulture), last.Start);
            Assert.Equal(DateTime.Parse(end, CultureInfo.InvariantCulture), last.End);
        }
    }

    [Fact]
    public void Gantt_ResolvesForwardReferencesAndUntilWithoutUsingCurrentDate() {
        TextScene scene = MermaidDiagram.ArrangeText("gantt\nFirst :a, after b, 1d\nSecond :b, 2026-11-20, 1d\nUntil :c, 2026-11-19, until b", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        Assert.Equal(new DateTime(2026, 11, 21), scene.Schedule.Span[0].Start);
        Assert.Equal(new DateTime(2026, 11, 22), scene.Schedule.Span[0].End);
        Assert.Equal(new DateTime(2026, 11, 19), scene.Schedule.Span[2].Start);
        Assert.Equal(new DateTime(2026, 11, 20), scene.Schedule.Span[2].End);
    }

    [Fact]
    public void Gantt_ParsesAlternateDatesAndSubdayDurations() {
        TextScene scene = MermaidDiagram.ArrangeText("gantt\ndateFormat DD/MM/YYYY\nTask :20/11/2026, 90m\nNext :1.5h", new TextLayoutOptions { Width = 100 })!;
        Assert.NotNull(scene);
        Assert.Equal(new DateTime(2026, 11, 20, 1, 30, 0), scene.Schedule.Span[0].End);
        Assert.Equal(new DateTime(2026, 11, 20, 3, 0, 0), scene.Schedule.Span[1].End);
    }

    [Theory]
    [InlineData("Task :1d")]
    [InlineData("Task :a, after b, 1d\nOther :b, after a, 1d")]
    [InlineData("excludes monday,tuesday,wednesday,thursday,friday,saturday,sunday\nTask :2026-11-20, 1d")]
    [InlineData("Task :9999-12-31, 2d")]
    [InlineData("Task :a, 2026-11-20, 1d, 2d")]
    [InlineData("Task :a, 2026-13-45x, 1d")]
    public void InvalidGanttSchedules_RetainSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("gantt\n" + body, out _, new TextLayoutOptions { Width = 100 }));

    [Theory]
    [InlineData("gantt\ndateFormat yyyy-mm-dd\nsection Documentation")]
    [InlineData("gantt\nsection Empty\nsection Work\nTask: 2026-01-01, 1d")]
    public void SectionsWithoutTasks_DrawNoBand(string source) {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }), new RasterOptions());
        Assert.DoesNotContain("Documentation", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(">Empty<", svg, StringComparison.Ordinal);
    }

    private static XElement Mermaid13(string source) => XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange("gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\n" + source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;

    private static XElement Label(XElement svg, string text) => svg.Descendants().Single(element => element.Name.LocalName == "text" && element.Value == text);

    /// <summary>A label keeps its breaks and styles, its lines centred on the bar together (diagram-gantt layout/bars.ts labelOf).</summary>
    [Fact]
    public void TaskLabel_KeepsItsBreaksAndStyles() {
        XElement svg = Mermaid13("<b>one</b><br>two :2024-01-01, 10d\nx :2024-01-01, 12d\n");
        XElement one = Label(svg, "one"), two = Label(svg, "two"), bar = svg.Descendants().First(static element => (string?)element.Attribute("rx") == "3");
        Assert.Equal("bold", (string?)one.Attribute("font-weight"));
        Assert.Null(two.Attribute("font-weight"));
        Assert.Equal((float)bar.Attribute("y")! + 10, ((float)one.Attribute("y")! + (float)two.Attribute("y")!) / 2, 0.02f);
        Assert.InRange((float)two.Attribute("y")! - (float)one.Attribute("y")!, 12.6f, 12.7f);
    }

    /// <summary>A label stands in a bar it is no wider than, else 5 px right of it, or left of it past the right edge, and the canvas grows for one with room on neither side.</summary>
    [Fact]
    public void TaskLabel_StandsWhereItHasRoom() {
        XElement svg = Mermaid13("Mail :a, 2024-01-01, 2d\nz :2024-01-01, 90d\n");
        Assert.InRange((float)Label(svg, "Mail").Attribute("x")!, 75, 98.4f);
        svg = Mermaid13("Search index :a, 2024-01-01, 2d\nz :2024-01-01, 90d\nPayment provider :2024-03-29, 2d\n");
        Assert.Equal(75 + (1050f * 2 / 90) + 5, (float)Label(svg, "Search index").Attribute("x")!, 0.02f);
        Assert.True((float)Label(svg, "Payment provider").Attribute("x")! < 75 + (1050f * 88 / 90) - 5);
        string name = new('W', 100);
        svg = Mermaid13($"{name} :2024-02-14, 1d\nz :2024-01-01, 90d\n");
        Assert.True((float)svg.Attribute("width")! > 1200);
        Assert.Equal(name, Label(svg, name).Value);
    }

    /// <summary>A task that starts past the axis, at whose end it has already stopped, still shows its name.</summary>
    [Fact]
    public void TaskThatEndsBeforeItStarts_ShowsItsName() =>
        Assert.NotNull(Label(Mermaid13("Audit :t0, 2024-01-01, 10d\nAPI gateway :2024-03-28, until t1\nb :t1, 2024-01-05, 1d\n"), "API gateway"));

    private static XElement AtWidth(string source, float width) => XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange("gantt\ndateFormat YYYY-MM-DD\ntodayMarker off\n" + source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width }), new RasterOptions())).Root!;

    /// <summary>In a chart narrower than Mermaid 13's own every name keeps on the canvas, whole, in letters of 8 px or more, and right of its section's name.</summary>
    [Theory]
    [InlineData(300)]
    [InlineData(420)]
    [InlineData(600)]
    public void NarrowChart_KeepsEveryNameReadable(float width) {
        const string Names = "Create tests for the renderer of all remaining customers|Add another diagram to the demo page|Internationalization|Review|A name with so many words in it that no two lines of a narrow chart can hold all of them even in its smallest letters, so its row is higher";
        string[] names = Names.Split('|');
        var source = new System.Text.StringBuilder("title Adding GANTT diagram functionality to the documentation of mermaid\nsection Documentation of everything\n");
        for (int i = 0; i < names.Length; i++)
            source.Append(names[i]).Append(" :2024-0").Append(i + 1).Append("-10, ").Append(i % 2 == 0 ? 3 : 25).Append("d\n");
        XElement svg = AtWidth(source.ToString(), width);
        Assert.Equal(width, (float)svg.Attribute("width")!);
        XElement[] texts = [.. svg.Descendants().Where(static element => element.Name.LocalName == "text")];
        string all = string.Join(' ', texts.Select(static text => text.Value));
        Assert.All(names, name => Assert.Contains(name, all, StringComparison.Ordinal));
        Assert.All(texts, text => Assert.True(float.Parse(((string)text.Attribute("font-size")!).Replace("px", "", StringComparison.Ordinal), CultureInfo.InvariantCulture) >= 8, text.ToString()));
    }

    /// <summary>A grid line stops at a name beside its bar in a narrow chart, and only there.</summary>
    [Fact]
    public void NarrowChart_GridLeavesNamesFree() {
        const string Source = "section S\nCompleted task :2024-01-01, 2d\nz :2024-01-01, 40d\n";
        static int Lines(XElement svg) {
            return svg.Descendants().Count(static element => element.Name.LocalName is "line" or "path" && (string?)element.Attribute("stroke-opacity") is not null);
        }

        int whole = Lines(AtWidth(Source, 1200)), broken = Lines(AtWidth(Source, 300));
        Assert.True(broken > whole, $"{broken} pieces, {whole} lines");
        Assert.Equal(whole, Lines(Mermaid13(Source)));
    }

    /// <summary>A host as wide as Mermaid 13's own chart, or wider, gets its places.</summary>
    [Fact]
    public void WideHost_DrawsAsWithoutAWidth() {
        const string Source = "section Documentation of it\nAdd another diagram to demo page :2024-01-01, 2d\nz :2024-01-01, 90d\n";
        Assert.Equal(Mermaid13(Source).ToString(), AtWidth(Source, 1200).ToString());
    }
}
