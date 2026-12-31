using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyConfigurationTests {
    private const string Body = "journey\nsection Work\nPlan: 5: User\nBuild: 2: Other";
    private static string Init(string settings, string body = Body) => "%%{init:{\"journey\":{" + settings + "}}}%%\n" + body;
    private static (PixelScene Scene, XElement Svg) Render(string source, bool modern) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        return (scene, XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!);
    }
    private static float Number(XElement element, string key) => float.Parse(element.Attribute(key)!.Value, CultureInfo.InvariantCulture);
    private static XElement[] Boxes(XElement svg) => svg.Descendants().Where(element => element.Name.LocalName == "rect" && element.Attribute("fill") is { Value: not "none" } && (string?)element.Attribute("width") != "100%").ToArray();
    private static void Near(float expected, float actual) => Assert.InRange(MathF.Abs(expected - actual), 0, 0.02f);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TaskDimensionsAndSpacing_ControlCardsAndSectionSpan(bool modern) {
        (PixelScene Scene, XElement Svg) actual = Render(Init("\"width\":220,\"height\":80,\"taskMargin\":30"), modern);
        XElement[] boxes = Boxes(actual.Svg);
        Assert.Equal(3, boxes.Length);
        Near(470, Number(boxes[0], "width"));
        foreach (XElement? task in boxes.Skip(1)) {
            Near(220, Number(task, "width"));
            Near(80, Number(task, "height"));
        }
        Near(250, Number(boxes[2], "x") - Number(boxes[1], "x"));
        Assert.Equal(new[] { "Plan: 5 (User)", "Build: 2 (Other)" }, actual.Scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Text));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OuterMargins_ExpandCanvasAndShiftContentWithoutChangingCardWidth(bool modern) {
        (PixelScene Scene, XElement Svg) small = Render(Init("\"diagramMarginX\":20,\"diagramMarginY\":15"), modern);
        (PixelScene Scene, XElement Svg) large = Render(Init("\"diagramMarginX\":40,\"diagramMarginY\":35"), modern);
        XElement before = Boxes(small.Svg)[0];
        XElement after = Boxes(large.Svg)[0];
        Near(20, Number(after, "x") - Number(before, "x"));
        Assert.True(Number(after, "y") > Number(before, "y"));
        Near(40, Number(large.Svg, "width") - Number(small.Svg, "width"));
        Near(Number(before, "width"), Number(after, "width"));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("10001")]
    [InlineData("\"24\"")]
    [InlineData("{}")]
    public void InvalidLengths_WarnAtTheirSourceAndRetainFallback(string value) {
        foreach (string key in new[] { "width", "height", "taskMargin", "diagramMarginX", "diagramMarginY", "leftMargin", "maxLabelWidth", "boxTextMargin" }) {
            using var context = new MermaidParserContext();
            string source = Init("\"" + key + "\":" + value);
            MermaidDocument document = context.ParseReused(source);
            Assert.Equal(default, JourneyConfiguration.JourneyGeometry(document));
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
            Assert.Equal(value, source[warning.Span.Start..warning.Span.End]);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.5f)]
    [InlineData(10000)]
    public void NumericBoundaries_AreAcceptedForEveryLength(float value) {
        using var context = new MermaidParserContext();
        string number = value.ToString(CultureInfo.InvariantCulture);
        MermaidDocument document = context.ParseReused(Init(string.Join(',', new[] { "width", "height", "taskMargin", "diagramMarginX", "diagramMarginY", "leftMargin", "maxLabelWidth", "boxTextMargin" }.Select(key => "\"" + key + "\":" + number))));
        Assert.Equal(new JourneyConfiguration.JourneyMetrics(value, value, value, value, value, value, value, value), JourneyConfiguration.JourneyGeometry(document));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>
    /// Mermaid 13 keeps the faces at y 300 whatever the task height (diagram-journey layout/faces.ts faceY): height 90 moves the
    /// tasks and the activity line down but not the faces, which still clear the tasks; a height that would bring the tasks to
    /// the faces moves them down below the tasks.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TallTasks_KeepTheFacesWhereTheyClearTheTasks(bool modern) {
        float Top(string settings) {
            XElement svg = Render(Init(settings), modern).Svg;
            XElement task = Boxes(svg).Last();
            float bottom = Number(task, "y") + Number(task, "height");
            // The score-5 face is the highest circle of radius 15.
            float face = svg.Descendants().Where(static e => e.Name.LocalName == "circle" && (string?)e.Attribute("r") == "15").Min(e => Number(e, "cy"));
            Assert.True(face - 15 > bottom, settings);
            return face - bottom;
        }
        float plain = Top("\"height\":50"), tall = Top("\"height\":90");
        // The tasks move 2 × 40 down and grow 40; the faces stay.
        Near(plain - 120, tall);
        Assert.InRange(Top("\"height\":200"), 15, 25);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void FrontMatterAndDirectives_MergeIndependentlyAndPreserveSource(string newline) {
        string source = ("---\nconfig:\n  journey:\n    width: 220\n    height: 70\n---\n"
            + Init("\"width\":null,\"taskMargin\":25,\"diagramMarginX\":30,\"diagramMarginY\":15")).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(new JourneyConfiguration.JourneyMetrics(220, 70, 25, 30, 15), JourneyConfiguration.JourneyGeometry(document));
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TinyCards_KeepLabelsActorsScoresAndCpuRendering(bool modern) {
        string actors = string.Join(", ", Enumerable.Range(1, 12).Select(i => "Actor" + i));
        (PixelScene Scene, XElement Svg) actual = Render(Init("\"width\":0,\"height\":0,\"taskMargin\":0", "journey\nsection Work\nA long task label requiring wrapping: 5: " + actors + "\nRest: 0: Actor1"), modern);
        XElement[] boxes = Boxes(actual.Svg);
        Assert.All(boxes, box => Assert.True(Number(box, "width") > 0 && Number(box, "height") > 0));
        Assert.True(Number(boxes[2], "x") >= Number(boxes[1], "x") + Number(boxes[1], "width") - 0.02f);
        Assert.Contains(actual.Scene.Parts, part => part.Text == "Rest: 0 (Actor1)");
        Assert.Contains(actual.Scene.Parts, part => part.Text.StartsWith("A long task label requiring wrapping: 5 (Actor1, Actor2", StringComparison.Ordinal));
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Width > 0 && raster.Height > 0);
    }

    [Fact]
    public void TallCards_KeepNativeScoreLevelsAcrossTheActivityLine() {
        (PixelScene Scene, XElement Svg) actual = Render(Init("\"height\":80"), true);
        XElement axis = Assert.Single(actual.Svg.Descendants(), element => element.Name.LocalName == "line" && (string?)element.Attribute("stroke-width") == "4");
        XElement[] faces = actual.Svg.Descendants().Where(element => element.Name.LocalName == "circle" && (string?)element.Attribute("fill") == "#fff8dc").ToArray();
        Assert.Equal(2, faces.Length);
        Near(-20, Number(faces[0], "cy") - Number(axis, "y1"));
        Near(70, Number(faces[1], "cy") - Number(axis, "y1"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeftMargin_ShiftsTasksWithoutChangingActorAssociations(bool modern) {
        (PixelScene Scene, XElement Svg) small = Render(Init("\"leftMargin\":200"), modern);
        (PixelScene Scene, XElement Svg) large = Render(Init("\"leftMargin\":300"), modern);
        Near(100, Number(Boxes(large.Svg)[1], "x") - Number(Boxes(small.Svg)[1], "x"));
        Assert.Equal(small.Scene.Parts, large.Scene.Parts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegendTextMargin_MovesActorLabelsAndKeepsTaskSizes(bool modern) {
        const string body = "journey\nsection Work\nPlan: 5: User\nBuild: 2: User";
        (PixelScene Scene, XElement Svg) small = Render(Init("\"boxTextMargin\":2", body), modern);
        (PixelScene Scene, XElement Svg) large = Render(Init("\"boxTextMargin\":12", body), modern);
        static XElement Label(XElement svg) {
            return Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "User");
        }

        Near(20, Number(Label(large.Svg), "x") - Number(Label(small.Svg), "x"));
        Near(Number(Boxes(small.Svg)[1], "width"), Number(Boxes(large.Svg)[1], "width"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappedActorNames_StayReadableAndDoNotOverlapFollowingRows(bool modern) {
        const string body = "journey\nsection Work\nPlan: 5: Customer success representative, Quality assurance reviewer\nBuild: 2";
        (PixelScene Scene, XElement Svg) wide = Render(Init("\"maxLabelWidth\":400", body), modern);
        (PixelScene Scene, XElement Svg) narrow = Render(Init("\"maxLabelWidth\":60", body), modern);
        XElement[] labels = narrow.Svg.Descendants().Where(element => element.Name.LocalName == "text").ToArray();
        Assert.Contains(labels, label => label.Value == "Customer");
        Assert.Contains(labels, label => label.Value == "representative");
        Assert.Contains(labels, label => label.Value == "reviewer");
        Assert.Equal(wide.Scene.Parts.Select(part => part with { SourceSpan = null }),
            narrow.Scene.Parts.Select(part => part with { SourceSpan = null }));
        if (modern) {
            XElement last = Assert.Single(labels, label => label.Value == "representative");
            XElement next = Assert.Single(labels, label => label.Value == "Quality");
            Assert.True(Number(next, "y") - Number(last, "y") >= Number(last, "font-size"));
        }
        foreach (XElement? label in labels) {
            float half = Number(label, "font-size") / 2;
            Assert.True(Number(label, "y") - half >= 0);
            Assert.True(Number(label, "y") + half <= Number(narrow.Svg, "height"));
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ZeroLegendMetrics_KeepTasksReadableWithAndWithoutActors(bool modern, bool actors) {
        (PixelScene Scene, XElement Svg) actual = Render(Init("\"leftMargin\":0,\"maxLabelWidth\":0,\"boxTextMargin\":0",
            "journey\nsection Work\nPlan: 5" + (actors ? ": Customer success representative" : "")), modern);
        Assert.Equal(2, Boxes(actual.Svg).Length);
        Assert.Contains(actual.Svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Plan");
        Assert.Equal(actors ? "Plan: 5 (Customer success representative)" : "Plan: 5", Assert.Single(actual.Scene.Parts, part => part.Kind == ScenePartKind.Node).Text);
        Assert.True(Number(actual.Svg, "width") > 0 && Number(actual.Svg, "height") > 0);
        if (modern && actors) {
            XElement label = Assert.Single(actual.Svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "representative");
            var font = new LabelFont { Size = Number(label, "font-size") };
            float right = Number(label, "x") + font.Measure(label.Value);
            Assert.True(Number(Boxes(actual.Svg)[1], "x") - right >= (font.Size / 2) - 0.02f);
        }
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Width > 0 && raster.Height > 0);
        bool ink = false;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 4; i < pixels.Length && !ink; i += 4)
            ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
        Assert.True(ink);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void LegendSettings_MergeNullsWithoutReplacingEarlierValues(string newline) {
        string source = ("---\nconfig:\n  journey:\n    leftMargin: 300\n    maxLabelWidth: 80\n    boxTextMargin: 10\n---\n"
            + Init("\"leftMargin\":null,\"maxLabelWidth\":60,\"boxTextMargin\":null")).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(new JourneyConfiguration.JourneyMetrics(null, null, null, null, null, 300, 60, 10), JourneyConfiguration.JourneyGeometry(document));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void WrappedLegend_LargeHostFontKeepsRowsSeparateAndInsideCanvas() {
        string source = Init("\"maxLabelWidth\":80", "journey\nsection Work\nPlan: 5: Customer success representative, Quality assurance reviewer");
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = new LabelFont { Size = 32 } });
        Assert.NotNull(scene);
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement[] labels = svg.Descendants().Where(element => element.Name.LocalName == "text").ToArray();
        XElement last = Assert.Single(labels, label => label.Value == "representative");
        XElement next = Assert.Single(labels, label => label.Value == "Quality");
        Assert.True(Number(next, "y") - Number(last, "y") >= Number(last, "font-size"));
        Assert.All(labels, label => Assert.True(Number(label, "y") - (Number(label, "font-size") / 2) >= 0));
    }

    /// <summary>The lines as wide as 13.0.0's: a dot, a card, a task line and a level mouth 1 px, a smile (its band and outline) 1.68, a face 2, the axis 4 (layout/metrics.ts).</summary>
    [Fact]
    public void Lines_AreAsWideAsMermaids() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("journey\ntitle T\nsection S\nTea: 5: Me\nUp: 3: Me", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(["1", "1.68", "2", "4"], root.Descendants().Select(static element => (string?)element.Attribute("stroke-width")).OfType<string>().Distinct().Order(StringComparer.Ordinal));
    }
}
