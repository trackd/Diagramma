using Diagramma.Layout;
using Diagramma.Rendering;
using Diagramma.Imaging;
using Diagramma.Tests.Mermaid.Parsing.Styles;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Radar;

public sealed class RadarTests {
    [Fact]
    public void Mermaid13_RadarUsesReferenceCanvasAxesAndLegend() {
        const string source = "radar-beta\ntitle Comparison\naxis speed[\"Speed\"], memory[\"Memory\"], usability[\"Usability\"]\ncurve a[\"First\"]{8,6,9}, b[\"Second\"]{6,9,7}\nmax 10";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(svg).Root!;
        Assert.Equal("700", (string?)root.Attribute("width"));
        Assert.Equal("700", (string?)root.Attribute("height"));
        Assert.Contains(root.Descendants(ns + "circle"), circle => (string?)circle.Attribute("r") == "300" && (string?)circle.Attribute("fill") == "#dedede");
        Assert.Equal(3, root.Descendants(ns + "line").Count(line => (string?)line.Attribute("stroke") == "#1f2240" && (string?)line.Attribute("stroke-width") == "2"));
        Assert.Contains(root.Descendants(ns + "text"), text => text.Value == "Speed" && (string?)text.Attribute("font-size") == "12");
        Assert.Contains(root.Descendants(ns + "text"), text => text.Value == "Comparison" && (string?)text.Attribute("font-size") == "14");
        Assert.Contains("fill=\"#f4a8ff\" fill-opacity=\"0.5\"", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid13_LabelsLegendAndTitleSitWhereMermaid13PutsThem() {
        // Rendered with 13.0.0 (diagram-radar layout.ts): an axis label is anchored at 300 · 1.05 + 4 = 319 px from the centre,
        // standing on it above, hanging from it below, starting or ending there at the sides; the legend at (612.5, 87.5),
        // its names hanging from their rows; the title hung from the top. Mermaid writes each label's baseline (y) and its
        // middle (x); here the label's left end and the middle of its line, whose baseline is 0.905 em below its top.
        const string source = "radar-beta\n  title Grades\n  axis m[\"Math\"], s[\"Science\"], e[\"English\"]\n  axis h[\"History\"], g[\"Geography\"], a[\"Art\"]\n"
            + "  curve a[\"Alice\"]{85, 90, 80, 70, 75, 90}\n  curve b[\"Bob\"]{70, 75, 85, 80, 90, 85}\n  max 100\n  min 0";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(RadarLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out var size));
        Assert.Equal(new System.Numerics.Vector2(700, 700), size);
        (string Text, float MiddleX, float Baseline)[] expected = [
            ("Math", 350, 31), ("Science", 647.61f, 190.5f), ("English", 645.94f, 520.36f), ("History", 350, 679.86f),
            ("Geography", 44.06f, 520.36f), ("Art", 66.07f, 190.5f), ("Alice", 628.5f, 98.36f), ("Bob", 628.5f, 118.36f), ("Grades", 350, 12.67f),
        ];
        foreach ((string text, float middleX, float baseline) in expected) {
            var label = Assert.Single(scene.Labels, label => label.Value == text);
            float x = text is "Alice" or "Bob" ? label.Left : label.Left + (label.Width / 2);
            Assert.InRange(x, middleX - 0.05f, middleX + 0.05f);
            Assert.InRange(label.Y - (label.LineHeight / 2) + (label.FontSize * 0.905f), baseline - 0.05f, baseline + 0.05f);
        }
    }

    [Theory]
    [InlineData("radar")]
    [InlineData("radar:")]
    [InlineData("radar :")]
    [InlineData("radar-beta:")]
    public void Headers_DrawTheChartRadarBetaDraws(string header) {
        // Each spelling Mermaid 13 accepts starts the same chart (diagram-radar docs.ts T.Radar, T.RadarBetaColon).
        const string body = "\naxis a[\"Speed\"], b[\"Quality\"], c[\"Cost\"]\ncurve x[\"Current\"]{4,10,2}\nmax 10";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        using MermaidDocument document = SceneParser.Parse(header + body);
        Assert.False(document.HasErrors);
        Assert.Equal(FlatSvg.EncodeToString(MermaidDiagram.Arrange("radar-beta" + body, options), new RasterOptions()),
            FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, options), new RasterOptions()));
    }

    [Fact]
    public void AxesAndCurves_CountTogetherAgainstTheNodeBudget() {
        // diagram-radar limits.spec.ts: four entries fit a budget of 4, and the fifth (the curve d) is refused at its entry;
        // a budget of 1 refuses the second axis.
        const string chart = "radar-beta\naxis A, B, C\ncurve c{1,2,3}\ncurve d{1,2,3}\n";
        foreach ((int budget, string at) in new[] { (5, ""), (4, "d{"), (1, "B") }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(chart);
            PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = budget });
            if (at.Length == 0) {
                Assert.NotNull(scene);
                continue;
            }
            Assert.Null(scene);
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
            Assert.Equal(chart.IndexOf(at, StringComparison.Ordinal), error.Span.Start);
        }
    }

    [Fact]
    public void ManyAxesAndKeyedCurves_DrawUpToMermaidsNodeLimit() {
        // Mermaid 13 takes 10,000 axes and curves (core maxNodes); the 10,001st is refused. Keyed entries resolve in one pass.
        var source = new System.Text.StringBuilder("radar-beta\n");
        for (int i = 0; i < 9_998; i++)
            source.Append("axis a").Append(i).Append('\n');
        source.Append("curve x{");
        for (int i = 9_997; i >= 0; i--)
            source.Append('a').Append(i).Append(": ").Append(i % 10).Append(i == 0 ? "}\n" : ", ");
        source.Append("curve y{");
        for (int i = 0; i < 9_998; i++)
            source.Append(i % 7).Append(i == 9_997 ? "}\n" : ", ");
        using (MermaidDocument document = SceneParser.Parse(source.ToString())) {
            Assert.True(RadarLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 10_000 }, null, out PixelSceneBuilder scene, out _));
            Assert.False(document.HasErrors);
            Assert.Equal(9_998, scene.Labels.Count(label => label.Value.StartsWith('a')));
        }
        source.Append("curve z{1}\n");
        using (MermaidDocument over = SceneParser.Parse(source.ToString())) {
            Assert.False(RadarLayout.Arrange(over, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 10_000 }, null, out _, out _));
            Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(over.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Code);
        }
    }

    [Fact]
    public void Mermaid13_LongRadarLabelsExpandCanvasInsteadOfClipping() {
        const string source = "radar-beta\naxis A[\"Top\"], B[\"An exceptionally long axis label that needs room\"], C[\"Other\"]\ncurve a[\"An exceptionally long legend label\"]{1,2,3}";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(RadarLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out var size));
        Assert.True(size.X >= 700 && size.Y >= 700);
        Assert.True(size.X > 700);
        Assert.All(scene.Labels, label => {
            Assert.True(label.Left >= 0 && label.Left + label.Width <= size.X);
            Assert.True(label.Y - (label.FontSize / 2) >= 0 && label.Y + (label.FontSize / 2) <= size.Y);
        });
    }

    [Fact]
    public void Mermaid13_RadarHonorsSourceAxisAndGraticuleColors() {
        const string source = "%%{init: {'theme': 'dark', 'themeVariables': {'radarAxisColor': '#123456', 'radarGraticuleColor': '#abcdef'}}}%%\nradar-beta\naxis A,B,C\ncurve a{1,2,3}";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("stroke=\"#123456\"", svg, StringComparison.Ordinal);
        Assert.Contains("fill=\"#abcdef\" fill-opacity=\"0.3\"", svg, StringComparison.Ordinal);
        Assert.Contains("stroke=\"#abcdef\"", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid13_DarkRadarKeepsTheLightCurvePalette() {
        const string source = "%%{init: {'theme': 'dark'}}%%\nradar-beta\naxis A,B,C\ncurve a{1,2,3}, b{3,2,1}";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Contains("fill=\"#f4a8ff\" fill-opacity=\"0.5\"", svg, StringComparison.Ordinal);
        Assert.Contains("fill=\"#46ecd5\" fill-opacity=\"0.5\"", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid13_RadarReadsItsSizeAndOpacityTokens() {
        const string source = "%%{init: {'themeVariables': {'radarAxisStrokeWidth': 5, 'radarCurveStrokeWidth': 6, 'radarCurveOpacity': 0.9, 'radarGraticuleOpacity': 0.6, "
            + "'radarGraticuleStrokeWidth': 4, 'radarLegendBoxSize': 30, 'radarAxisLabelFontSize': 20, 'radarLegendFontSize': 22}}}%%\n"
            + "radar-beta\naxis A[\"Speed\"],B,C\ncurve a[\"Alpha\"]{1,2,3}";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(svg).Root!;
        Assert.Equal(3, root.Descendants(ns + "line").Count(line => (string?)line.Attribute("stroke-width") == "5"));
        Assert.Contains(root.Descendants(ns + "circle"), circle => (string?)circle.Attribute("stroke") == "#dedede" && (string?)circle.Attribute("stroke-width") == "4");
        Assert.Contains("fill=\"#dedede\" fill-opacity=\"0.6\"", svg, StringComparison.Ordinal);
        Assert.Contains("fill=\"#f4a8ff\" fill-opacity=\"0.9\"", svg, StringComparison.Ordinal);
        Assert.Contains(root.Descendants(ns + "polygon"), shape => (string?)shape.Attribute("stroke") == "#f4a8ff" && (string?)shape.Attribute("stroke-width") == "6");
        Assert.Contains(root.Descendants(ns + "rect"), rect => (string?)rect.Attribute("width") == "30" && (string?)rect.Attribute("stroke") == "#f4a8ff");
        Assert.Contains(root.Descendants(ns + "text"), text => text.Value == "Speed" && (string?)text.Attribute("font-size") == "20");
        Assert.Contains(root.Descendants(ns + "text"), text => text.Value == "Alpha" && (string?)text.Attribute("font-size") == "22");
    }

    [Fact]
    public void Mermaid13_UnreadableRadarTokenWarnsAndKeepsTheDefault() {
        const string source = "%%{init: {'themeVariables': {'radarCurveOpacity': 3}}}%%\nradar-beta\naxis A,B,C\ncurve a{1,2,3}";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(RadarLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.ThemeVariableDropped);
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.FillPolygon && command.Ink.Rgb == 0xf4a8ff && command.Ink.Alpha == 128);
    }

    [Fact]
    public void Mermaid13_RoundedRadarCurveHasSmoothOutline() {
        const string source = "radar-beta\naxis A,B,C\ncurve a{8,6,9}\nmax 10";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(RadarLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand curve = Assert.Single(scene.Commands.Where(command => command.Kind == PixelCommandKind.FillPolygon && command.Ink.Alpha == 128));
        var points = scene.Points.Skip(curve.First).Take(curve.Count).ToArray();
        float maxTurn = 0;
        for (int i = 0; i < points.Length; i++) {
            var before = System.Numerics.Vector2.Normalize(points[i] - points[(i + points.Length - 1) % points.Length]);
            var after = System.Numerics.Vector2.Normalize(points[(i + 1) % points.Length] - points[i]);
            maxTurn = MathF.Max(maxTurn, MathF.Acos(Math.Clamp(System.Numerics.Vector2.Dot(before, after), -1, 1)));
        }
        Assert.True(maxTurn < 0.3f, $"Polygon turn angle {maxTurn} is visibly angular.");
    }

    [Theory]
    [InlineData("circle", 96)]
    [InlineData("polygon", 3)]
    public void PixelRadar_UsesMermaidFilledGraticuleAndCurveGeometry(string graticule, int points) {
        // The classic theme draws Mermaid 13's one radar layout too: its rounded curve has 32 steps a side.
        string source = $"radar-beta\naxis A,B,C\ncurve a{{1,2,3}}\ngraticule {graticule}";
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.True(RadarLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }, null, out PixelSceneBuilder scene, out _));
        PixelCommand curve = Assert.Single(scene.Commands.Where(command => command.Kind == PixelCommandKind.FillPolygon && command.Ink.Rgb == 0x8686ff));
        Assert.Equal(128, curve.Ink.Alpha);
        Assert.Equal(points, curve.Count);
        Assert.Equal(5, scene.Commands.Count(command => command.Ink.Rgb != 0x8686ff && command.Kind is PixelCommandKind.FillEllipse or PixelCommandKind.FillPolygon));
    }

    [Fact]
    public void RadarPixelSeries_UseThemeScaleRatherThanXyChartPalette() {
        const string source = "radar-beta\naxis A,B,C\ncurve a{1,2,3}, b{3,2,1}";
        var theme = DiagramTheme.Classic with { Scale = [0x123456, 0xabcdef], Series = [0x654321, 0xfedcba] };
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = theme });
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("fill=\"#123456\"", svg);
        Assert.Contains("fill=\"#abcdef\"", svg);
        Assert.DoesNotContain("#654321", svg);
        Assert.DoesNotContain("#fedcba", svg);
    }

    [Fact]
    public void RadarPixelSeries_RespectSourceScaleColors() {
        const string source = "%%{init: {'theme': 'default', 'themeVariables': {'cScale0': '#123456'}}}%%\nradar-beta\naxis A,B,C\ncurve a{1,2,3}";
        PixelScene scene = MermaidDiagram.Arrange(source);
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("fill=\"#123456\"", svg);
    }

    [Theory]
    [InlineData(40, "polygon")]
    [InlineData(80, "circle")]
    [InlineData(120, "polygon")]
    public void Radar_TableKeepsAxisOrderKeyedValuesAndDomain(int width, string graticule) {
        string source = "radar-beta\naxis a[\"Alpha\"], b[\"Beta\"], c[\"Gamma\"], d[\"Delta\"]\ncurve x[\"First\"]{10,20,30,40}, y[\"Second\"]{d:40,b:20,a:10,c:30}\nmax 40\nticks 4\ngraticule " + graticule;
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = width });
        // Keyed values land on their axes, so both curves read the same; the bars share the 0..40 range. The graticule is the pixel chart's.
        Assert.Equal("Axis   First          Second\nAlpha  10 ███         10 ███\nBeta   20 █████       20 █████\nGamma  30 ████████    30 ████████\nDelta  40 ██████████  40 ██████████", scene.ToText(CellCharset.Unicode));
        Raster raster = scene.Rasterize(4, 8);
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(raster.ToSixel(), raster.Width, raster.Height));
    }

    [Fact]
    public void Radar_TableClipsBarsAndWritesValuesAsWritten() {
        TextScene scene = MermaidDiagram.ArrangeText("---\ntitle: Radar\n---\nradar-beta\naxis A,B,C\ncurve a{200,0,50}, b{100,0,50}\nmax 100\nmin 0\nshowLegend false");
        // A value over max is written whole and its bar stops at the maximum; the front matter title heads the table.
        Assert.Equal("Radar\nAxis  a               b\nA     200 ██████████  100 ██████████\nB     0               0\nC     50  █████       50  █████", scene.ToText(CellCharset.Unicode));
    }

    [Fact]
    public void Radar_TableNarrowsItsBarsToTheAskedWidth() {
        TextScene scene = MermaidDiagram.ArrangeText("radar-beta\naxis A,B\ncurve a{1,2}, b{2,1}, c{2,2}", new TextLayoutOptions { Width = 24 });
        Assert.Equal("Axis  a     b     c\nA     1 █   2 ██  2 ██\nB     2 ██  1 █   2 ██", scene.ToText(CellCharset.Unicode));
    }

    [Theory]
    [InlineData("axis A,B,C\ncurve a{A:1,A:2,C:3}")]
    [InlineData("axis A,B,C\ncurve a{D:1,B:2,C:3}")]
    [InlineData("axis A,B,C\ncurve a{A:1,2,C:3}")]
    [InlineData("axis A,B,C\ncurve a{1,NaN,3}")]
    [InlineData("axis A,B,C\ncurve a{1,-2,3}")]
    [InlineData("axis A,B,C\ncurve a{1,2,3}\ngraticule triangle")]
    public void InvalidRadarData_RetainsSourceFallback(string body) => Assert.False(MermaidDiagram.TryArrangeText("radar-beta\n" + body, out _));

    /// <summary>Mermaid draws these: an empty range at the centre, no rings, clamped rings, an inverted range on the outer ring.</summary>
    [Theory]
    [InlineData("axis A,B,C\ncurve a{1,2,3}\nmin 5\nmax 5")]
    [InlineData("axis A,B,C\ncurve a{0,0,0}")]
    [InlineData("axis A,B,C\ncurve a{1,2,3}\nticks 0")]
    [InlineData("axis A,B,C\ncurve a{1,2,3}\nticks 40")]
    [InlineData("axis A,B,C\ncurve a{1,2,3}\nmin 50")]
    [InlineData("axis A,B\ncurve a{1,2}")]
    [InlineData("axis A,B,C")]
    public void DegenerateRadarOptions_AreDrawn(string body) => Assert.NotNull(MermaidDiagram.ArrangeText("radar-beta\n" + body));

    /// <summary>13.0.0 (diagram-radar layout.ts) leaves a curve with too few values out of the circle and keeps its legend row and colour.</summary>
    [Fact]
    public void Mermaid13_ACurveLeftOut_KeepsItsLegendRow() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("radar-beta\naxis A,B,C\ncurve a{1,2,3}\ncurve b{1}\ncurve c{2,1,1}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Equal(["A", "B", "C", "a", "b", "c"], svg.Descendants().Where(static element => element.Name.LocalName == "text").Select(static element => element.Value));
        Assert.Contains("70,236,213", svg.ToString().Replace("#46ecd5", "70,236,213", StringComparison.OrdinalIgnoreCase), StringComparison.Ordinal);
        Assert.Equal(["a", "c"], scene.Parts.Where(static part => part.Kind == ScenePartKind.Group && part.Id?.Length == 0).Select(static part => part.Text));
    }

    /// <summary>A curve whose name is empty keeps its row in the legend (diagram-radar layout.ts).</summary>
    [Fact]
    public void CurveWithAnEmptyName_KeepsItsLegendRow() {
        static int Boxes(string name) => XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange($"radar-beta\naxis a, b, c\ncurve x[\"{name}\"]{{1, 2, 3}}\n", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!
            .Descendants().Count(static element => element.Name.LocalName == "rect");
        Assert.Equal(Boxes("One"), Boxes(string.Empty));
    }

    /// <summary>A value between -1 and 1 keeps the zeros after its point in the text's table.</summary>
    [Theory]
    [InlineData("0.0001")]
    [InlineData("0.05")]
    [InlineData("0.5")]
    [InlineData("1000")]
    [InlineData("12.345")]
    public void TextTable_WritesTheValue(string value) =>
        Assert.Contains($"a     {value} ", MermaidDiagram.ArrangeText($"radar-beta\naxis a, b, c\ncurve x{{{value}, 2, 3}}", new TextLayoutOptions { Width = 160 })!.ToText(CellCharset.Unicode), StringComparison.Ordinal);
}
