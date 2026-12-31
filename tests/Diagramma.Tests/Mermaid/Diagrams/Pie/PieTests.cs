using System.Xml.Linq;
using Diagramma.Tests.Mermaid.Parsing.Styles;

namespace Diagramma.Tests.Mermaid.Diagrams.Pie;

public sealed class PieTests {
    /// <summary>
    /// Under <c>redux</c> and <c>neo</c> a slice is the theme's series colour at 0.7 with black outlines, and under
    /// <c>redux-color</c> its Tailwind-300 <c>cScale</c> (diagram-pie theme/table.ts); an author's <c>pie&lt;n&gt;</c> keeps its slot.
    /// Pie text is drawn at weight 400 in every family (diagram-pie layout/metrics.ts).
    /// </summary>
    [Theory]
    [InlineData("redux", "#ececfe", "#e9e9f1")]
    [InlineData("neo", "#ececfe", "#e9e9f1")]
    [InlineData("redux-color", "#f4a8ff", "#46ecd5")]
    public void ReduxAndNeo_PaintTheThemesSeriesColours(string theme, string first, string second) {
        static XElement Render(string source) {
            return XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        }

        XNamespace svg = "http://www.w3.org/2000/svg";
        const string body = "pie title Pets\n\"Dogs\" : 386\n\"Cats\" : 85";
        XElement root = Render("%%{init: {\"theme\": \"" + theme + "\"}}%%\n" + body);
        Assert.Contains(root.Descendants(svg + "path"), path => (string?)path.Attribute("fill") == first && (string?)path.Attribute("fill-opacity") == "0.7");
        Assert.Contains(root.Descendants(svg + "path"), path => (string?)path.Attribute("fill") == second);
        Assert.DoesNotContain(root.Descendants(svg + "text"), static text => text.Attribute("font-weight") is not null);
        XElement own = Render("%%{init: {\"theme\": \"" + theme + "\", \"themeVariables\": {\"pie1\": \"#123456\"}}}%%\n" + body);
        Assert.Contains(own.Descendants(svg + "path"), static path => (string?)path.Attribute("fill") == "#123456");
        Assert.Contains(own.Descendants(svg + "path"), path => (string?)path.Attribute("fill") == second);
    }

    [Fact]
    public void Mermaid13_PieFollowsTheIndigoSlotsShowsNarrowSharesAndReadsOpacity() {
        static XElement Render(string source) {
            return XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        }

        const string body = "pie\n\"Dogs\" : 386\n\"Cats\" : 85\n\"Rats\" : 15\n\"Fish\" : 40";
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement light = Render(body);
        // Slot 3 is purple-400, not the border palette's cyan; a 3 % slice still shows its share.
        Assert.Contains(light.Descendants(svg + "path"), path => (string?)path.Attribute("fill") == "#c084fc");
        Assert.Contains(light.Descendants(svg + "text"), text => text.Value == "3%");
        XElement dark = Render("%%{init: {\"theme\": \"dark\"}}%%\n" + body);
        Assert.Contains(dark.Descendants(svg + "path"), path => (string?)path.Attribute("fill") == "#e879f9" && (string?)path.Attribute("fill-opacity") == "0.42");
        XElement faint = Render("%%{init: {\"themeVariables\": {\"pieOpacity\": 0.3}}}%%\n" + body);
        Assert.Contains(faint.Descendants(svg + "path"), path => (string?)path.Attribute("fill") == "#e879f9" && (string?)path.Attribute("fill-opacity") == "0.15");
        XElement neutral = Render("%%{init: {\"theme\": \"neutral\"}}%%\n" + body);
        Assert.Equal("#333333", (string?)Assert.Single(neutral.Descendants(svg + "text"), text => text.Value == "Dogs").Attribute("fill"));
        // The classic look outlines a legend swatch in its own colour.
        Assert.DoesNotContain(neutral.Descendants(svg + "rect"), rect => (string?)rect.Attribute("stroke") == "#000000");
    }

    [Fact]
    public void PixelPie_UsesMermaidSliceOpacity() {
        using MermaidDocument document = SceneParser.Parse("pie\n\"A\": 1\n\"B\": 2");
        Assert.True(PieLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] slices = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillSector)];
        Assert.Equal(2, slices.Length);
        Assert.All(slices, slice => Assert.Equal(179, slice.Ink.Alpha));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HighlightSlice_ScalesTheNamedSliceAndDrawsItOpaque(bool modern) {
        // Mermaid 13: the slice `highlightSlice` names is drawn scale(1.05) about the centre at opacity 1; the others keep
        // their radius and pieOpacity (0.7 in the classic look).
        using MermaidDocument document = SceneParser.Parse("---\nconfig:\n  theme: neutral\n  pie:\n    highlightSlice: B\n---\npie\n\"A\": 1\n\"B\": 2\n\"C\": 3");
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.True(PieLayout.Arrange(document, options, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] slices = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillSector)];
        Assert.Equal(3, slices.Length);
        Assert.Equal(slices[0].B.X * 1.05f, slices[1].B.X, 3);
        Assert.Equal(slices[0].B.X, slices[2].B.X);
        Assert.Equal(slices[0].A, slices[1].A);
        Assert.Equal(255, slices[1].Ink.Alpha);
        Assert.Equal(179, slices[0].Ink.Alpha);
        Assert.Equal(179, slices[2].Ink.Alpha);
        // Its own outline follows it out of the circle.
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokeArc && Math.Abs(command.B.X - slices[1].B.X) < 0.01f);
    }

    [Fact]
    public void Mermaid13_PieUsesReferenceGeometryAndDarkThemeColors() {
        const string source = "%%{init: {\"theme\": \"dark\"}}%%\npie showData title Requests\n\"Accepted\": 62\n\"Review\": 28\n\"Rejected\": 10";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.Equal(450, scene.GetSize().Height);
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { LineWidth = 1 })).Root!;
        XElement outer = Assert.Single(root.Descendants(svg + "circle"), circle => (string?)circle.Attribute("r") == "186");
        Assert.Equal("225", outer.Attribute("cx")!.Value);
        Assert.Equal("225", outer.Attribute("cy")!.Value);
        Assert.Equal("#000000", outer.Attribute("stroke")!.Value);
        XElement title = Assert.Single(root.Descendants(svg + "text"), label => label.Value == "Requests");
        Assert.Equal("25", title.Attribute("font-size")!.Value);
        Assert.Equal("#e8e9f7", title.Attribute("fill")!.Value);
        Assert.Null(title.Attribute("font-weight"));
        XElement percent = Assert.Single(root.Descendants(svg + "text"), label => label.Value == "62%");
        Assert.Equal("17", percent.Attribute("font-size")!.Value);
        Assert.Equal("#e8e9f7", percent.Attribute("fill")!.Value);
        XElement legend = Assert.Single(root.Descendants(svg + "text"), label => label.Value == "Accepted [62]");
        Assert.Equal("#e8e9f7", legend.Attribute("fill")!.Value);
        Assert.Contains(root.Descendants(svg + "rect"), rect => (string?)rect.Attribute("x") == "441" && (string?)rect.Attribute("width") == "18");
        // Mermaid 13 has one pie layout: without a theme it is drawn alike, in the host's colours.
        Assert.Equal(450, MermaidDiagram.Arrange(source).GetSize().Height);
    }

    [Fact]
    public void Mermaid13_PieHonorsSourceTextAndStrokeColors() {
        const string source = "%%{init: {\"themeVariables\": {\"pieStrokeColor\": \"#123456\", \"pieOuterStrokeColor\": \"#654321\", \"pieTitleTextColor\": \"#112233\", \"pieLegendTextColor\": \"#334455\", \"pieSectionTextColor\": \"#556677\"}}}%%\npie title Data\n\"A\": 1\n\"B\": 1";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(svg + "circle"), circle => (string?)circle.Attribute("stroke") == "#654321");
        Assert.Contains(root.Descendants(svg + "line"), line => (string?)line.Attribute("stroke") == "#123456");
        Assert.Equal("#112233", Assert.Single(root.Descendants(svg + "text"), label => label.Value == "Data").Attribute("fill")!.Value);
        Assert.Equal("#334455", Assert.Single(root.Descendants(svg + "text"), label => label.Value == "A").Attribute("fill")!.Value);
        Assert.All(root.Descendants(svg + "text").Where(label => label.Value == "50%"), label => Assert.Equal("#556677", label.Attribute("fill")!.Value));
    }

    [Fact]
    public void Mermaid13_PieReadsSlotOutlinesAndLegendStrokeWidth() {
        static XElement Render(string source) {
            return XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        }

        XNamespace svg = "http://www.w3.org/2000/svg";
        // Indigo: slot 2's own outline outlines its slice and swatch; pieLegendStrokeWidth sets every swatch's width.
        XElement indigo = Render("%%{init: {\"themeVariables\": {\"pieStroke2\": \"#ff0000\", \"pieLegendStrokeWidth\": \"3px\"}}}%%\npie\n\"A\": 1\n\"B\": 1");
        Assert.Contains(indigo.Descendants(svg + "path"), path => (string?)path.Attribute("stroke") == "#ff0000");
        XElement[] swatches = [.. indigo.Descendants(svg + "rect").Where(rect => rect.Attribute("stroke") is not null && (string?)rect.Attribute("width") == "18")];
        Assert.Equal(2, swatches.Length);
        Assert.Equal("#ff0000", (string?)swatches[1].Attribute("stroke"));
        Assert.NotEqual("#ff0000", (string?)swatches[0].Attribute("stroke"));
        Assert.All(swatches, rect => Assert.Equal("3", (string?)rect.Attribute("stroke-width")));
        // Classic: only a slot with an outline of its own takes pieLegendStrokeWidth; the others keep their fill at 1 px.
        XElement classic = Render("%%{init: {\"theme\": \"neutral\", \"themeVariables\": {\"pieStroke1\": \"#00ff00\", \"pieLegendStrokeWidth\": 4}}}%%\npie\n\"A\": 1\n\"B\": 1");
        Assert.Contains(classic.Descendants(svg + "path").Concat(classic.Descendants(svg + "line")), mark => (string?)mark.Attribute("stroke") == "#00ff00");
        XElement[] classicSwatches = [.. classic.Descendants(svg + "rect").Where(rect => rect.Attribute("stroke") is not null && (string?)rect.Attribute("width") == "18")];
        Assert.Equal(2, classicSwatches.Length);
        Assert.Equal(("#00ff00", "4"), ((string?)classicSwatches[0].Attribute("stroke"), (string?)classicSwatches[0].Attribute("stroke-width")));
        Assert.Equal((string?)((XElement)classicSwatches[1].PreviousNode!).Attribute("fill"), (string?)classicSwatches[1].Attribute("stroke"));
        Assert.Equal("1", (string?)classicSwatches[1].Attribute("stroke-width"));
    }

    [Fact]
    public void Mermaid13_EmptyPieDrawsItsOuterCircleInTheEmptyStrokeColor() {
        PixelScene? scene = MermaidDiagram.Arrange("pie\n\"A\": 0", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.NotNull(scene);
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(svg + "circle"), circle => (string?)circle.Attribute("stroke") == "#6a6fdc" && circle.Attribute("stroke-opacity") is null);
        scene = MermaidDiagram.Arrange("%%{init: {\"themeVariables\": {\"pieEmptyStrokeColor\": \"#abcdef\"}}}%%\npie\n\"A\": 0", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(svg + "circle"), circle => (string?)circle.Attribute("stroke") == "#abcdef");
    }

    [Fact]
    public void Mermaid13_PieOmitsSubOnePercentSlicesButKeepsLegend() {
        const string source = "pie\n\"Large\": 1000\n\"Small\": 1";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Single(root.Descendants().Where(element => element.Attribute("fill-opacity") is not null && element.Name.LocalName != "rect"));
        Assert.Contains(root.Descendants(svg + "text"), label => label.Value == "Small");
        XElement percent = Assert.Single(root.Descendants(svg + "text"), label => label.Value == "100%");
        Assert.True(float.Parse(percent.Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture) > 225);
        Assert.DoesNotContain(root.Descendants(svg + "text"), label => label.Value == "0%");
    }

    [Fact]
    public void Mermaid13_DonutSourceOptionsControlHoleAndTextPosition() {
        const string source = "---\nconfig:\n  pie:\n    donutHole: 0.5\n    textPosition: 0.6\n---\npie\n\"A\": 1\n\"B\": 1";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        // A slice of the ring is two arcs, as d3's arc writes Mermaid's.
        Assert.Equal(2, root.Descendants(svg + "path").Count(element => (string?)element.Attribute("fill-opacity") == "0.5"
            && element.Attribute("d")!.Value.Split(" A").Length == 3));
        Assert.Empty(root.Descendants(svg + "polygon"));
        Assert.Contains(root.Descendants(svg + "path"), path => (string?)path.Attribute("stroke") == "#e879f9");
        Assert.Null(scene.Chart!.HitTest(new System.Numerics.Vector2(225, 225)));
        Assert.NotNull(scene.Chart.HitTest(new System.Numerics.Vector2(350, 225)));
        XElement first = root.Descendants(svg + "text").First(text => text.Value == "50%");
        Assert.InRange(float.Parse(first.Attribute("x")!.Value, System.Globalization.CultureInfo.InvariantCulture), 315, 335);
    }

    [Fact]
    public void Mermaid13_InvalidDonutOptionsWarnAndUseDefaults() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'pie': {'donutHole': 2, 'textPosition': '0.6'}}}%%\npie\n\"A\": 1");
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.NotNull(scene.Chart!.HitTest(new System.Numerics.Vector2(225, 225)));
        Assert.Equal(2, document.Diagnostics.ToArray().Count(diagnostic => diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Severity == DiagnosticSeverity.Warning));
    }

    [Fact]
    public void Mermaid13_PieInitOverridesFrontMatterPerOption() {
        const string source = "---\nconfig:\n  pie:\n    donutHole: 0.5\n    textPosition: 0.6\n---\n%%{init: {'pie': {'donutHole': 0.25}}}%%\npie\n\"A\": 1\n\"B\": 1";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(svg + "path"), path => path.Attribute("d")!.Value.Contains("46.25", StringComparison.Ordinal));
        XElement first = root.Descendants(svg + "text").First(text => text.Value == "50%");
        Assert.InRange(float.Parse(first.Attribute("x")!.Value, System.Globalization.CultureInfo.InvariantCulture), 315, 335);
    }

    [Theory]
    [InlineData("top", 40, 494)]
    [InlineData("bottom", 432, 494)]
    [InlineData("center", 203, 450)]
    [InlineData("right", 203, 450)]
    [InlineData("left", 203, 450)]
    public void Mermaid13_PieLegendPositionArrangesChartAndLegend(string position, int legendY, int height) {
        string source = $"%%{{init: {{'pie': {{'legendPosition': '{position}'}}}}}}%%\npie\n\"A\": 1\n\"B\": 1";
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        XElement outer = root.Descendants(svg + "circle").First(circle => (string?)circle.Attribute("r") == "186");
        float cx = float.Parse(outer.Attribute("cx")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        float cy = float.Parse(outer.Attribute("cy")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(position == "left" ? cx > 225 : cx == 225);
        Assert.Equal(position == "top" ? 291 : 225, cy);
        Assert.Contains(root.Descendants(svg + "rect"), rect => (string?)rect.Attribute("y") == legendY.ToString(System.Globalization.CultureInfo.InvariantCulture)
            && (string?)rect.Attribute("width") == "18");
        Assert.Equal(height, scene.GetSize().Height);
    }

    [Fact]
    public void Mermaid13_InvalidPieLegendPositionWarnsAndUsesRight() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'pie': {'legendPosition': 'diagonal'}}}%%\npie\n\"A\": 1");
        PixelScene scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Contains(root.Descendants(svg + "rect"), rect => (string?)rect.Attribute("x") == "441" && (string?)rect.Attribute("width") == "18");
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Severity == DiagnosticSeverity.Warning);
    }

    [Theory]
    [InlineData("pie title Pets")]
    [InlineData("pie showData title Pets")]
    public void PieHeader_AcceptsInlineTitleAndOptionalShowData(string header) {
        TextScene scene = MermaidDiagram.ArrangeText(header + "\n\"Dogs\": 3\n\"Cats\": 1", new TextLayoutOptions { Width = 60 })!;
        Assert.NotNull(scene);
        Assert.Contains("Pets", scene.ToText());
        Assert.Equal(2, scene.Sectors.Length);
    }
    [Fact]
    public void PieSectors_PreserveValuesAnglesColorsTitleAndDataLabels() {
        const string source = "pie showData\ntitle Distribution\n\"First\": 1\n\"Second\": 3\n\"Zero\": 0";
        TextScene scene = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 60 })!;
        Assert.NotNull(scene);
        Assert.Equal(source, scene.Source);
        Sector[] sectors = scene.Sectors.ToArray();
        Assert.Equal(3, sectors.Length);
        Assert.Equal(1, sectors[0].Value);
        Assert.Equal(3, sectors[1].Value);
        Assert.Equal(Math.PI / 2, sectors[0].SweepAngle, 10);
        Assert.Equal(Math.PI * 1.5, sectors[1].SweepAngle, 10);
        Assert.Equal(0, sectors[2].SweepAngle);
        Assert.Equal(Math.Tau, sectors.Sum(sector => sector.SweepAngle), 10);
        Assert.Contains("Distribution", scene.ToText());
        Assert.Contains("First: 1", scene.ToText());
        Assert.Contains("25%", scene.ToText());
        Assert.Contains("75%", scene.ToText());
        Sector first = sectors[0];
        int cx = first.X + ((first.Width - 1) / 2);
        int cy = first.Y + ((first.Height - 1) / 2);
        Assert.Equal(first.Color.Rgb, scene.CellStyle(cx + 2, cy - 1, TextStyle.Plain).Foreground.Rgb);
        Assert.Equal(sectors[1].Color.Rgb, scene.CellStyle(cx - 2, cy + 1, TextStyle.Plain).Foreground.Rgb);
        Raster raster = scene.Rasterize(4, 8);
        Assert.Equal(0, raster.Pixels.Span[(((first.Y * 8) + 4) * raster.Width) + (first.X * 4) + 2]);
        byte pixel = raster.Pixels.Span[((((cy - 1) * 8) + 4) * raster.Width) + ((cx + 2) * 4) + 2];
        Assert.Equal(first.Color.Rgb, raster.Palette.Span[pixel]);
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(raster.ToSixel(), raster.Width, raster.Height));
    }

    [Theory]
    [InlineData(16)]
    [InlineData(30)]
    [InlineData(40)]
    [InlineData(80)]
    public void PieLayout_FitsNarrowAndWideWidthsWithoutSplittingLabels(int width) {
        TextScene scene = MermaidDiagram.ArrangeText("pie\n\"漢字 👩‍💻\": 2\n\"Other\": 1", new TextLayoutOptions { Width = width })!;
        Assert.NotNull(scene);
        Assert.All(scene.ToText().Split('\n'), row => Assert.InRange(TerminalCells.Measure(row), 0, width));
        Assert.Contains(scene.Labels.ToArray(), label => label.Text.Contains("👩‍💻", StringComparison.Ordinal));
        Assert.Equal(2, scene.Sectors.Length);
    }

    [Fact]
    public void PieValues_NormalizeLargeFiniteValuesWithoutOverflow() {
        string value = "1" + new string('0', 308);
        TextScene scene = MermaidDiagram.ArrangeText($"pie\n\"A\": {value}\n\"B\": {value}", new TextLayoutOptions { Width = 60 })!;
        Assert.NotNull(scene);
        Assert.All(scene.Sectors.ToArray(), sector => Assert.Equal(Math.PI, sector.SweepAngle, 10));
        // Nothing to share out: the slices are listed without a circle.
        Assert.Empty(MermaidDiagram.ArrangeText("pie\n\"A\": 0\n\"B\": 0", new TextLayoutOptions { Width = 60 })!.Sectors.ToArray());
    }

    [Theory]
    [InlineData("pie\n\"A\": -1")]
    [InlineData("pie\n\"A\": NaN")]
    [InlineData("pie\n\"A\": Infinity")]
    [InlineData("pie\nA: 2")]
    [InlineData("pie\n\"A\": bad")]
    public void InvalidPieData_RetainsSourceFallback(string source) => Assert.False(MermaidDiagram.TryArrangeText(source, out _));

    [Fact]
    public void TextLegend_WritesWhatATaggedLabelReadsAs() {
        // Mermaid 13's text and Diagramma's SVG read the tags; the text writes their text, not the tags.
        string text = MermaidDiagram.ArrangeText("pie\n\"<b class=\"x\">bold</b>\": 1\n\"<i a=\"1\" b=\"2\">\": 2")!.ToText(CellCharset.Unicode);
        Assert.Contains("■ bold (33%)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<", text, StringComparison.Ordinal);
    }

    // The legend rows and the view 13.0.0 draws for the same sources: *bold*, /italic/, and the text's own row.
    [Theory]
    [InlineData("pie\n\"`**Bold** and *it*`\" : 40\n\"B\" : 60\n", "*Bold*| and |/it/|B", "0 0 597 450", "Bold and it")]
    [InlineData("pie showData\n\"`**Bold** and *it*`\" : 40\n\"B\" : 60\n", "*Bold*| and |/it/| [40]|B [60]", "0 0 630 450", "Bold and it")]
    [InlineData("pie\n\"<b>x</b> y\" : 40\n\"B\" : 60\n", "*x*| y|B", "0 0 535 450", "x y")]
    [InlineData("---\nconfig:\n  markdownAlwaysOn: true\n---\npie\n\"**Bold** x\" : 40\n\"B\" : 60\n", "*Bold*| x|B", "0 0 563 450", "Bold x")]
    [InlineData("pie\n\"`a `b` c`\" : 40\n\"`c **d**`\" : 60\n", "`a `b` c`|c |*d*", "0 0 572 450", "`a `b` c`")]
    [InlineData("pie\n\"**as written**\" : 40\n", "**as written**", null, "**as written**")]
    public void Mermaid13_AMarkdownSliceLabel_DrawsItsRunsInTheLegend(string source, string legend, string? view, string text) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Equal(legend, string.Join('|', svg.Descendants().Where(element => element.Name.LocalName == "text" && !element.Value.EndsWith('%')).Select(element =>
            (string?)element.Attribute("font-weight") == "bold" ? $"*{element.Value}*" : (string?)element.Attribute("font-style") == "italic" ? $"/{element.Value}/" : element.Value)));
        if (view is not null)
            Assert.Equal(view, (string?)svg.Root!.Attribute("viewBox"));
        Assert.True(MermaidDiagram.TryArrangeText(source, out TextScene? cells));
        Assert.Contains("■ " + text, cells!.ToText(CellCharset.Unicode), StringComparison.Ordinal);
    }

    /// <summary>13.0.0's label layout: a run of spaces is one, and none starts or ends a line; the legend's width follows.</summary>
    [Theory]
    [InlineData("' c '", "c", 0)]
    [InlineData("\"a    b\"", "a b", 0)]
    [InlineData("\"a    b\"", "a b [1]", 560)]
    [InlineData("' x  \\n y'", "x|y [1]", 545)]
    public void Mermaid13_ALegendLabelsSpaces_AreCollapsed(string label, string legend, int width) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"pie{(width > 0 ? " showData" : "")}\n{label}: 1", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Equal(legend, string.Join('|', svg.Descendants().Where(static element => element.Name.LocalName == "text" && !element.Value.EndsWith('%')).Select(static element => element.Value)));
        if (width > 0)
            Assert.Equal(width, scene.GetSize().Width);
    }
}
