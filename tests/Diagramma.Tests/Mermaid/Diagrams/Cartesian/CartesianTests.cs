using System.Numerics;
using Diagramma.Charts;
using Diagramma.Tests.Mermaid.Parsing.Styles;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

public sealed class CartesianTests {
    [Theory]
    [InlineData("0", "100", "10", "90")]
    [InlineData("0", "14", "1", "13")]
    [InlineData("-0.4", "0.4", "-0.3", "0.3")]
    public void Mermaid13_PixelChartUsesReferenceSizeAndValueTicks(string minimum, string maximum, string firstExpected, string secondExpected) {
        string source = $"xychart\nx-axis [A,B]\ny-axis {minimum} --> {maximum}\nline [0,1]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size));
        Assert.Equal(new Vector2(700, 500), size);
        Assert.Contains(scene.Labels, label => label.Value == firstExpected);
        Assert.Contains(scene.Labels, label => label.Value == secondExpected);
    }

    [Fact]
    public void Mermaid13_PixelChartSizeIsTheReferenceInEveryTheme() {
        // Mermaid 13's xychart is 700 by 500 without width or height config (diagram-xychart's defaults), in every theme.
        const string source = "xychart\nx-axis [A,B]\ny-axis 0 --> 100\nline [0,1]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (DiagramTheme? theme in (DiagramTheme?[])[null, DiagramTheme.Classic, DiagramTheme.Forest, DiagramTheme.Neutral, DiagramTheme.Base, DiagramTheme.ClassicDark, DiagramTheme.Default]) {
            Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out _, out Vector2 size));
            Assert.Equal(new Vector2(700, 500), size);
        }
    }

    [Fact]
    public void Mermaid13_ChartTitleUsesReferenceFont() {
        const string source = "xychart\ntitle Sales\nx-axis [A,B]\ny-axis 0 --> 100\nline [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        GeometryLabel title = Assert.Single(scene.Labels, label => label.Value == "Sales");
        Assert.Equal(20, title.FontSize);
        Assert.Equal(LabelDecoration.None, title.Decoration);
    }

    [Theory]
    [InlineData(true, 43)]
    [InlineData(false, 0)]
    public void Mermaid13_PlotStartsAfterReferenceTitleSpace(bool hasTitle, float top) {
        string source = $"xychart\n{(hasTitle ? "title Sales\n" : "")}x-axis [A,B]\ny-axis 0 --> 100\nline [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand axis = scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine && command.A.X == command.B.X)
            .MaxBy(command => MathF.Abs(command.B.Y - command.A.Y));
        Assert.Equal(top, MathF.Min(axis.A.Y, axis.B.Y), 3);
        if (hasTitle)
            Assert.InRange(Assert.Single(scene.Labels, label => label.Value == "Sales").Y, 0, top);
    }

    [Fact]
    public void Mermaid13_ConfiguredPlotMatchesReferenceBarGeometry() {
        const string source = "%%{init: {\"xyChart\": {\"width\": 480, \"height\": 320}}}%%\n"
            + "xychart\ntitle Traffic\nx-axis [Mon,Tue,Wed]\ny-axis Requests 0 --> 100\nbar [30,60,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] bars = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
        Assert.Equal(3, bars.Length);
        // Inside the configured 480 x 320 canvas, left to right, equally wide and spaced, on one baseline.
        foreach (PixelCommand bar in bars)
            Geometry.Inside((bar.A, bar.B), (Vector2.Zero, new Vector2(480, 320)));
        Geometry.Increasing([bars[0].A.X, bars[0].B.X, bars[1].A.X, bars[1].B.X, bars[2].A.X, bars[2].B.X]);
        Geometry.EquallySpaced([bars[0].A.X, bars[1].A.X, bars[2].A.X], 0.01f);
        Assert.All(bars, bar => Assert.Equal(bars[0].B.X - bars[0].A.X, bar.B.X - bar.A.X, 2));
        Assert.All(bars, bar => Assert.Equal(bars[0].B.Y, bar.B.Y, 2));
        // Heights follow the linear 0 to 100 axis: the same rise per unit from 30 to 60 as from 60 to 80.
        float Height(int i) {
            return bars[i].B.Y - bars[i].A.Y;
        }

        Assert.True(Height(0) > 0);
        Assert.Equal((Height(1) - Height(0)) / 30, (Height(2) - Height(1)) / 20, 2);
    }

    [Theory]
    [InlineData("xychart")]
    [InlineData("xychart horizontal")]
    public void Mermaid13_ChartTitleCentersOnPlot(string header) {
        string source = $"{header}\ntitle Sales\nx-axis Month [A,B]\ny-axis Value 0 --> 100\nline [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        GeometryLabel title = Assert.Single(scene.Labels, label => label.Value == "Sales");
        PixelCommand axis = scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine && command.A.Y == command.B.Y)
            .MaxBy(command => MathF.Abs(command.B.X - command.A.X));
        Assert.Equal((axis.A.X + axis.B.X) / 2, title.Left + (title.Width / 2), 3);
    }

    [Fact]
    public void Mermaid13_LongChartTitleStaysInsideCanvas() {
        const string titleText = "Long chart title across the drawing area";
        string source = $"xychart\ntitle \"{titleText}\"\nx-axis [A,B]\ny-axis Value 0 --> 100\nline [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size));
        GeometryLabel title = Assert.Single(scene.Labels, label => label.Value == titleText);
        Assert.InRange(title.Left, 0, size.X);
        Assert.InRange(title.Left + title.Width, 0, size.X);
    }

    [Fact]
    public void Mermaid13_AxesAndLineUseReferenceWidthWithDefaultRasterOptions() {
        const string source = "xychart\nx-axis [A,B]\ny-axis 0 --> 100\nline [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] axes = scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine).ToArray();
        Assert.NotEmpty(axes);
        Assert.All(axes, line => Assert.Equal(2, line.Width * new RasterOptions().LineWidth, 3));
        PixelCommand series = Assert.Single(scene.Commands, command => command.Kind == PixelCommandKind.StrokePolyline);
        // Mermaid 13's indigo family (default, dark) draws a line plot at 2.5 px.
        Assert.Equal(2.5, series.Width * new RasterOptions().LineWidth, 3);
    }

    [Theory]
    [InlineData("xychart")]
    [InlineData("xychart horizontal")]
    public void Mermaid13_LegendSitsRightOfThePlotCenteredOnIt(string header) {
        string source = header + "\nx-axis [jan, feb, mar, apr]\ny-axis 0 --> 100\nbar \"Online\" [20, 40, 60, 80]\nline \"Retail\" [30, 50, 40, 70]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size));
        GeometryLabel online = Assert.Single(scene.Labels, label => label.Value == "Online");
        GeometryLabel retail = Assert.Single(scene.Labels, label => label.Value == "Retail");
        Assert.Equal(14, online.FontSize, 3);
        Assert.Equal(online.X, retail.X, 3);
        // Rows are the font size and half of it apart.
        Assert.Equal(21, retail.Y - online.Y, 3);
        // The legend's right padding meets the canvas edge: 10 + 10.5 + 4.9 + the widest name.
        Assert.InRange(size.X - (online.X + MathF.Max(online.Width, retail.Width)), 9, 11);
        // The bars, not the legend's swatch (three quarters of 14 square).
        float plotRight = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle && command.Ink.Rgb == 0xc9cbf5 && MathF.Abs(command.B.X - command.A.X - 10.5f) > 0.01f).Max(command => MathF.Max(command.A.X, command.B.X));
        Assert.True(plotRight < online.X - 14);
        Assert.InRange((online.Y + retail.Y) / 2, size.Y * 0.35f, size.Y * 0.65f);
    }

    [Theory]
    [InlineData("", 0xc9cbf5, 0xfb923c, 0x6a6fdc, 0x1f2240)]
    [InlineData("'theme': 'dark'", 0x7175cf, 0xfb923c, 0x8a8ff5, 0xe8e9f7)]
    [InlineData("'theme': 'forest'", 0xcde498, 0xff6b6b, -1, 0x321b67)]
    [InlineData("'theme': 'neutral'", 0xeeeeee, 0x6bb8e4, -1, 0x111111)]
    public void Mermaid13_BarsTakeTheFamilysPlotColorArray(string theme, int first, int second, int outline, int text) {
        // Rendered against Mermaid 13.0.0: opaque bars in plotColorArray, outlined in the box border where the family outlines
        // them; axis and legend text in canvasTextColor (forest's and neutral's primaryTextColor).
        string source = "%%{init: {" + theme + "}}%%\nxychart\nx-axis Month [A, B]\ny-axis 0 --> 100\nbar \"One\" [25, 45]\nbar \"Two\" [30, 50]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), null, out PixelSceneBuilder scene, out _));
        PixelCommand[] bars = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle && command.B.Y - command.A.Y > 20 && command.B.X - command.A.X < 400)];
        Assert.Equal(new[] { first, first, second, second }, bars.Select(bar => bar.Ink.Rgb));
        Assert.All(bars, bar => Assert.Equal(255, bar.Ink.Alpha));
        PixelCommand[] outlines = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle)];
        if (outline < 0)
            Assert.Empty(outlines);
        else
            Assert.All(outlines, command => Assert.Equal(outline, command.Ink.Rgb));
        Assert.Equal(text, Assert.Single(scene.Labels, label => label.Value == "One").Color);
        Assert.Equal(text, Assert.Single(scene.Labels, label => label.Value == "Month").Color);
    }

    [Fact]
    public void Mermaid13_LegendThatDoesNotFitBesideTheReservedPlotIsDropped() {
        const string source = "%%{init: {'xyChart': {'plotReservedSpacePercent': 90}}}%%\nxychart\nx-axis [jan, feb]\ny-axis 0 --> 100\nbar \"Online\" [20, 40]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), null, out PixelSceneBuilder scene, out _));
        Assert.DoesNotContain(scene.Labels, label => label.Value == "Online");
    }

    [Fact]
    public void Mermaid13_HorizontalValueAxisAndTitleAreAbovePlot() {
        const string source = "xychart horizontal\ntitle Sales\nx-axis [A,B]\ny-axis Value 0 --> 100\nbar [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand axis = scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine && command.A.Y == command.B.Y)
            .MaxBy(command => MathF.Abs(command.B.X - command.A.X));
        PixelCommand bar = scene.Commands.First(command => command.Kind == PixelCommandKind.FillRectangle);
        GeometryLabel tick = Assert.Single(scene.Labels, label => label.Value == "50");
        GeometryLabel title = Assert.Single(scene.Labels, label => label.Value == "Value");
        Assert.True(axis.A.Y <= bar.A.Y);
        Assert.True(tick.Y < axis.A.Y);
        Assert.True(title.Y < tick.Y);

        // The same in a classic theme: the theme picks only colours and fonts.
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Forest }, null, out PixelSceneBuilder classic, out _));
        PixelCommand classicAxis = classic.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine && command.A.Y == command.B.Y)
            .MaxBy(command => MathF.Abs(command.B.X - command.A.X));
        PixelCommand classicBar = classic.Commands.First(command => command.Kind == PixelCommandKind.FillRectangle);
        Assert.Equal(axis.A, classicAxis.A);
        Assert.True(classicAxis.A.Y <= classicBar.A.Y);
    }

    [Theory]
    [InlineData(16, 14)]
    [InlineData(24, 21)]
    public void Mermaid13_AxisTickFontsScaleFromReferenceSize(float hostSize, float tickSize) {
        const string source = "xychart\nx-axis [A,B]\ny-axis 0 --> 100\nbar [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Default,
            Font = new LabelFont { Size = hostSize },
        }, null, out PixelSceneBuilder scene, out _));
        Assert.Equal(tickSize, Assert.Single(scene.Labels, label => label.Value == "A").FontSize);
        Assert.Equal(tickSize, Assert.Single(scene.Labels, label => label.Value == "100").FontSize);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mermaid13_AxisTitlesFollowPhysicalAxes(bool horizontal) {
        string source = $"xychart{(horizontal ? " horizontal" : "")}\nx-axis Month [A,B]\ny-axis Value 0 --> 100\nbar [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        GeometryLabel month = Assert.Single(scene.Labels, label => label.Value == "Month");
        GeometryLabel value = Assert.Single(scene.Labels, label => label.Value == "Value");
        Assert.Equal(horizontal ? -90 : 0, month.Rotation);
        Assert.Equal(horizontal ? 0 : -90, value.Rotation);
        Assert.Equal(LabelDecoration.None, month.Decoration);
        Assert.Equal(LabelDecoration.None, value.Decoration);
        GeometryLabel vertical = horizontal ? month : value;
        Assert.Equal(GeometryAnchor.Middle, vertical.Anchor);
        Assert.True(vertical.Y - (vertical.Width / 2) >= 0);

        // The same with no host theme.
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder plain, out _));
        Assert.Equal(month.Rotation, Assert.Single(plain.Labels, label => label.Value == "Month").Rotation);
        Assert.Equal(value.Rotation, Assert.Single(plain.Labels, label => label.Value == "Value").Rotation);
    }

    [Fact]
    public void Mermaid13_LongVerticalAxisTitleFitsConfiguredCanvas() {
        string title = new('W', 100);
        string source = $"%%{{init: {{\"xyChart\": {{\"width\": 480, \"height\": 320}}}}}}%%\nxychart\nx-axis [A,B]\ny-axis \"{title}\" 0 --> 100\nbar [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size));
        GeometryLabel[] labels = scene.Labels.Where(item => item.Value.Contains('W')).ToArray();
        Assert.True(labels.Length > 1);
        Assert.Equal(title, string.Concat(labels.Select(label => label.Value)));
        Assert.All(labels, label => {
            Assert.Equal(-90, label.Rotation);
            Assert.Equal(16, label.FontSize);
            Assert.InRange(label.X - (label.FontSize / 2), 0, size.X);
            Assert.InRange(label.X + (label.FontSize / 2), 0, size.X);
            Assert.True(label.Y - (label.Width / 2) >= 0);
            Assert.True(label.Y + (label.Width / 2) <= size.Y);
        });
        Assert.Equal(new Vector2(480, 320), size);
    }

    [Fact]
    public void Mermaid13_ShortChartDropsItsTitleAndKeepsTheAxesInTheDefaultPlotShare() {
        // layout.ts allotSpace: the plot reserves 50% by default; the 43 px title does not fit the 30 px left, the x axis
        // keeps its line and labels, and the y axis its labels and title.
        const string source = "%%{init: {\"xyChart\": {\"width\": 1200, \"height\": 60}}}%%\nxychart\ntitle \"Too short for a title\"\nx-axis \"Elapsed Time\" 0 --> 10\ny-axis \"Percentage (%)\" 0 --> 100\nline [10, 20, 30, 40, 50, 60, 70, 80, 90, 100]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out Vector2 size));
        string[] values = scene.Labels.Select(label => label.Value).ToArray();
        Assert.DoesNotContain("Too short for a title", values);
        Assert.DoesNotContain("Elapsed Time", values);
        Assert.Contains("10", values);
        Assert.Contains("100", values);
        Assert.Contains(values, value => value.Contains("Percentage", StringComparison.Ordinal));
        Assert.Equal(new Vector2(1200, 60), size);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mermaid13_AxisColorsFollowLogicalAxesInEitherOrientation(bool horizontal) {
        string body = $"xychart{(horizontal ? " horizontal" : "")}\ntitle Sales\nx-axis Month [A,B]\ny-axis Value 0 --> 100\nbar [20,80]";
        const string init = "%%{init: {'theme': 'default', 'themeVariables': {'xyChartTitleColor': '#110001', 'xyChartXAxisLineColor': '#120002', "
            + "'xyChart': {'xAxisTitleColor': '#130003', 'xAxisLabelColor': '#140004', 'xAxisTickColor': '#150005', 'xAxisLineColor': '#ff0000', "
            + "'yAxisTitleColor': '#160006', 'yAxisLabelColor': '#170007', 'yAxisTickColor': '#180008', 'yAxisLineColor': '#190009'}}}}%%\n";
        DiagramTheme theme = DiagramTheme.Default with {
            XyChartTitle = 0x110001,
            XyChartXAxisLine = 0x120002,
            XyChartXAxisTitle = 0x130003,
            XyChartXAxisLabel = 0x140004,
            XyChartXAxisTick = 0x150005,
            XyChartYAxisTitle = 0x160006,
            XyChartYAxisLabel = 0x170007,
            XyChartYAxisTick = 0x180008,
            XyChartYAxisLine = 0x190009
        };
        Check(init + body, new LayoutSettings { Theme = DiagramTheme.Default }, horizontal);
        Check(body, new LayoutSettings { Theme = theme, ReadsSourceTheme = false }, horizontal);
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneParser.Arrange(body, new LayoutSettings { Theme = theme with { XyChartXAxisLine = -1 } }));

        static void Check(string source, LayoutSettings options, bool horizontal) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(source);
            options = ThemeReader.Apply(document, options);
            Assert.True(CartesianLayout.Arrange(document, options, null, out PixelSceneBuilder scene, out _));
            Assert.Equal(0x110001, Assert.Single(scene.Labels, label => label.Value == "Sales").Color);
            Assert.Equal(0x130003, Assert.Single(scene.Labels, label => label.Value == "Month").Color);
            Assert.Equal(0x160006, Assert.Single(scene.Labels, label => label.Value == "Value").Color);
            Assert.Equal(0x140004, Assert.Single(scene.Labels, label => label.Value == "A").Color);
            Assert.Contains(scene.Labels, label => label.Value == "50" && label.Color == 0x170007);
            PixelCommand[] lines = scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine).ToArray();
            Assert.Contains(lines, line => line.Ink.Rgb == 0x150005 && line.A.X == line.B.X != horizontal);
            Assert.Contains(lines, line => line.Ink.Rgb == 0x180008 && line.A.X == line.B.X == horizontal);
            Assert.Contains(lines, line => line.Ink.Rgb == 0x120002 && line.A.Y == line.B.Y != horizontal);
            Assert.Contains(lines, line => line.Ink.Rgb == 0x190009 && line.A.Y == line.B.Y == horizontal);
        }
    }

    [Fact]
    public void Mermaid13_CanvasLegendBarAndLineVariablesApply() {
        // Rendered against Mermaid 13.0.0: each of these variables repaints only its own part.
        const string body = "xychart\nx-axis [A, B]\ny-axis 0 --> 100\nbar \"Bars\" [25, 45]\nline \"Trend\" [90, 95]";
        const string init = "%%{init: {'xyChart': {'showDataLabel': true, 'showDataLabelOutsideBar': true}, 'themeVariables': {"
            + "'xyChartBackgroundColor': '#fafaf0', 'xyChartLegendTextColor': '#110001', 'xyChartDataLabelOutsideColor': '#120002', "
            + "'xyChartBarStrokeColor': '#130003', 'xyChartBarStrokeWidth': 5, 'xyChartLineWidth': '7px'}}}%%\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(init + body);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
        Assert.True(CartesianLayout.Arrange(document, options, null, out PixelSceneBuilder scene, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelCommand canvas = scene.Commands[0];
        Assert.Equal((PixelCommandKind.FillRectangle, 0xfafaf0, Vector2.Zero, size), (canvas.Kind, canvas.Ink.Rgb, canvas.A, canvas.B));
        Assert.All(new[] { "Bars", "Trend" }, name => Assert.Equal(0x110001, Assert.Single(scene.Labels, label => label.Value == name).Color));
        Assert.Equal(0x120002, Assert.Single(scene.Labels, label => label.Value == "25").Color);
        // Both bars and the legend's bar swatch, as Mermaid 13 outlines them.
        PixelCommand[] outlines = [.. scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle)];
        Assert.Equal(3, outlines.Length);
        Assert.All(outlines, outline => Assert.Equal((0x130003, 4f), (outline.Ink.Rgb, MathF.Round(outline.Width, 3))));
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokePolyline && MathF.Abs(command.Width - 5.6f) < 1e-4f);
    }

    [Fact]
    public void Mermaid13_CanvasTextColorIsFallbackForXYColors() {
        const string source = "%%{init: {'theme': 'default', 'themeVariables': {'canvasTextColor': '#123456'}}}%%\n"
            + "xychart\ntitle Sales\nx-axis Month [A,B]\ny-axis Value 0 --> 100\nbar [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
        Assert.True(CartesianLayout.Arrange(document, options, null, out PixelSceneBuilder scene, out _));
        Assert.All(scene.Labels, label => Assert.Equal(0x123456, label.Color));
        Assert.All(scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine), line => Assert.Equal(0x123456, line.Ink.Rgb));
    }

    [Fact]
    public void Mermaid13_DefaultAxisInkUsesThemeTextRatherThanLineOrTitleColor() {
        const string source = "xychart\ntitle Sales\nx-axis Month [A,B]\ny-axis Value 0 --> 100\nbar [20,80]";
        DiagramTheme theme = DiagramTheme.Default with { Text = 0x123456, Title = 0xabcdef, Line = 0xff0000 };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder scene, out _));
        Assert.All(scene.Labels, label => Assert.Equal(theme.Text, label.Color));
        Assert.All(scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine), line => Assert.Equal(theme.Text, line.Ink.Rgb));
    }

    [Theory]
    [InlineData("%%{init: {'theme': 'default', 'themeVariables': {'xyChartPlotColorPalette': ['#123456','#abcdef'], 'plotColorArray': ['#111111'], 'xyChart': {'plotColorPalette': ['#222222']}}}}%%\n", 0x123456, 0xabcdef)]
    [InlineData("---\nconfig:\n  theme: default\n  themeVariables:\n    xyChart:\n      plotColorPalette: ['#334455', '#ddeeff']\n    plotColorArray: ['#111111']\n---\n", 0x334455, 0xddeeff)]
    [InlineData("%%{init: {'theme': 'default', 'themeVariables': {'plotColorArray': ['#556677','#aabbcc']}}}%%\n", 0x556677, 0xaabbcc)]
    [InlineData("%%{init: {'theme': 'default', 'themeVariables': {'xyChartPlotColorPalette': 'rgb(12, 34, 56), #abcdef'}}}%%\n", 0x0c2238, 0xabcdef)]
    public void Mermaid13_SourcePlotPaletteColorsCycleAcrossSeries(string config, int first, int second) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(config + "xychart\nx-axis [A,B]\ny-axis 0 --> 100\nbar [20,80]\nbar [30,70]\nbar [40,60]");
        LayoutSettings options = ThemeReader.Apply(document, new LayoutSettings { Theme = DiagramTheme.Default });
        Assert.True(CartesianLayout.Arrange(document, options, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] bars = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
        Assert.Equal(6, bars.Length);
        Assert.Equal([first, first, second, second, first, first], bars.Select(bar => bar.Ink.Rgb));
    }

    [Theory]
    [InlineData("---\nconfig:\n  xyChart:\n    width: 420\n    height: 320\n---\n", 420, 320)]
    [InlineData("%%{init: {\"xyChart\": {\"width\": 610, \"height\": \"310.5\"}}}%%\n", 610, 311)]
    [InlineData("---\nconfig:\n  xyChart:\n    width: 420\n    height: 320\n---\n%%{init: {\"xyChart\": {\"width\": 610}}}%%\n", 610, 320)]
    public void Mermaid13_ConfiguredDimensionsSetPixelCanvas(string config, int width, int height) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(config + "xychart\nx-axis [A,B]\ny-axis 0 --> 100\nbar [20,80]");
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out _, out Vector2 size));
        Assert.Equal(new Vector2(width, height), size);
    }

    [Fact]
    public void Mermaid13_InvalidDimensionsWarnAndUseDefaults() {
        const string source = "%%{init: {\"xyChart\": {\"width\": -2, \"height\": \"invalid\"}}}%%\nxychart\nx-axis [A,B]\ny-axis 0 --> 100\nbar [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out _, out Vector2 size));
        Assert.Equal(new Vector2(700, 500), size);
        Assert.Equal(2, document.Diagnostics.ToArray().Count(diagnostic => diagnostic.Code == DiagnosticCode.NotRendered));
    }

    [Theory]
    [InlineData("horizontal", "xychart", true)]
    [InlineData("horizontal", "xychart vertical", false)]
    [InlineData("vertical", "xychart horizontal", true)]
    [InlineData("vertical", "xychart", false)]
    public void Mermaid13_HeaderOrientationOverridesConfiguration(string configured, string header, bool horizontal) {
        string source = $"%%{{init: {{\"xyChart\": {{\"chartOrientation\": \"{configured}\"}}}}}}%%\n{header}\nx-axis [A,B]\ny-axis 0 --> 100\nbar [50,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] bars = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
        Assert.Equal(2, bars.Length);
        Assert.Equal(horizontal, bars[0].A.Y != bars[1].A.Y && bars[0].A.X == bars[1].A.X);
    }

    [Fact]
    public void Mermaid13_LineHasNoPointMarkers() {
        const string source = "xychart\nx-axis [A,B,C]\ny-axis 0 --> 100\nline [20,50,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        Assert.DoesNotContain(scene.Commands, command => command.Kind == PixelCommandKind.FillEllipse);
        // Mermaid 13 marks no points in any theme.
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder plain, out _));
        Assert.DoesNotContain(plain.Commands, command => command.Kind == PixelCommandKind.FillEllipse);
    }

    [Fact]
    public void Mermaid13_InvalidConfiguredOrientationWarnsAndUsesVertical() {
        const string source = "%%{init: {\"xyChart\": {\"chartOrientation\": \"sideways\"}}}%%\nxychart\nx-axis [A,B]\ny-axis 0 --> 100\nbar [50,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] bars = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
        Assert.NotEqual(bars[0].A.X, bars[1].A.X);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.NotRendered);
    }

    [Fact]
    public void Mermaid13_PixelChartDrawsAxisTicksInsteadOfFullGridLines() {
        const string source = "xychart\nx-axis [A,B]\ny-axis 0 --> 100\nbar [20,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] lines = scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine).ToArray();
        Assert.Equal(11, lines.Count(line => Vector2.Distance(line.A, line.B) == 5 && line.A.Y == line.B.Y));
        Assert.Equal(2, lines.Count(line => Vector2.Distance(line.A, line.B) == 5 && line.A.X == line.B.X));
        Assert.DoesNotContain(lines, line => line.Ink.Alpha == 70);
    }

    [Fact]
    public void Mermaid13_NumericXAxisUsesReferenceTicksInsteadOfDataPointLabels() {
        const string source = "xychart\nx-axis 0 --> 100\ny-axis 0 --> 2\nline [0,1,2]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        Assert.Contains(scene.Labels, label => label.Value == "20");
        Assert.Contains(scene.Labels, label => label.Value == "80");
    }

    [Theory]
    [InlineData("xychart")]
    [InlineData("xychart horizontal")]
    public void Mermaid13_CategoryBarsAlignWithPointScaleAndRemainHittable(string header) {
        string source = $"{header}\nx-axis [A,B,C]\ny-axis 0 --> 100\nbar [20,50,80]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] bars = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
        Assert.Equal(3, bars.Length);
        bool horizontal = header.EndsWith("horizontal", StringComparison.Ordinal);
        float[] centers = bars.Select(bar => horizontal ? (bar.A.Y + bar.B.Y) / 2 : (bar.A.X + bar.B.X) / 2).ToArray();
        Assert.Equal(centers[1] - centers[0], centers[2] - centers[1], 3);
        for (int i = 0; i < bars.Length; i++) {
            GeometryLabel label = Assert.Single(scene.Labels, label => label.Value == ((char)('A' + i)).ToString());
            float labelCenter = horizontal ? label.Y : label.Left + (label.Width / 2);
            Assert.Equal(centers[i], labelCenter, 3);
            ChartHit hit = Assert.IsType<ChartHit>(scene.Chart!.HitTest((bars[i].A + bars[i].B) / 2));
            Assert.Equal(i, hit.Index);
            Assert.Equal(i, scene.Chart.ToData(hit.Position)!.Value.X, 3);
        }
    }

    [Theory]
    [InlineData("xychart")]
    [InlineData("xychart horizontal")]
    public void Mermaid13_OverlappingBarSeriesReportTheirDrawnPosition(string header) {
        string source = $"{header}\nx-axis [A]\ny-axis 0 --> 100\nbar [80]\nbar [50]";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder scene, out _));
        PixelCommand[] bars = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillRectangle).ToArray();
        Assert.Equal(2, bars.Length);
        bool horizontal = header.EndsWith("horizontal", StringComparison.Ordinal);
        float center = horizontal ? (bars[1].A.Y + bars[1].B.Y) / 2 : (bars[1].A.X + bars[1].B.X) / 2;
        ChartHit hit = Assert.IsType<ChartHit>(scene.Chart!.HitTest((bars[1].A + bars[1].B) / 2));
        Assert.Equal(1, hit.Series);
        Assert.Equal(center, horizontal ? hit.Position.Y : hit.Position.X, 3);
        Assert.Equal(0, scene.Chart.ToData(hit.Position)!.Value.X, 3);
    }

    [Fact]
    public void CartesianCellStyles_PreserveSeriesColorsWithoutPieSectors() {
        TextScene scene = MermaidDiagram.ArrangeText("xychart\nx-axis [A,B,C]\ny-axis 0 --> 10\nbar [4,8,2]\nline [1,6,9]")!;
        Assert.NotNull(scene);
        Assert.Empty(scene.Sectors.ToArray());
        // The plot's rows end at the axis corner: the legend below repeats the marks.
        string[] rows = scene.ToText().Split('\n');
        int seen = 0;
        for (int y = 0; y < rows.Length && !rows[y].Contains('└'); y++) {
            for (int x = 0; x < rows[y].Length; x++) {
                int series = rows[y][x] switch { '█' => 0, '●' or '·' => 1, _ => -1 };
                if (series < 0)
                    continue;
                Assert.Equal(Palette.ChartColors[series], scene.CellStyle(x, y, TextStyle.Plain).Foreground.Rgb);
                seen |= 1 << series;
            }
        }
        Assert.Equal(3, seen);
    }

    [Theory]
    [InlineData("xychart")]
    [InlineData("xychart-beta")]
    [InlineData("xychart horizontal")]
    [InlineData("xychart-beta horizontal")]
    public void CartesianCharts_RetainDomainsCategoriesNamedSeriesAndExactValues(string header) {
        string source = header + "\ntitle \"Revenue\"\nx-axis \"Month\" [Jan,Feb,Mar]\ny-axis \"Value\" -5 --> 10\nbar \"sales\" [-3,5,8]\nline \"trend\" [0,4,9]";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        Assert.Equal(source, scene.Source);
        string[] rows = scene.ToText().Split('\n');
        Assert.Equal("Revenue", rows[0]);
        // The axis that runs down is titled above the plot, the other below it: a horizontal chart has its categories down the side.
        bool horizontal = header.EndsWith("horizontal", StringComparison.Ordinal);
        Assert.Equal(horizontal ? "Month" : "Value", rows[1]);
        Assert.Contains(horizontal ? "Value" : "Month", rows.Skip(2).Select(static row => row.Trim()));
        foreach (string category in (string[])["Jan", "Feb", "Mar"])
            Assert.Contains(rows, row => horizontal ? row.StartsWith(category + " ", StringComparison.Ordinal) : row.Contains(category, StringComparison.Ordinal) && !row.Contains('('));
        // The domain is the statement's, and each value is written as given where marks share a cell.
        Assert.Contains(rows, row => horizontal ? row.TrimEnd().EndsWith(" 10", StringComparison.Ordinal) : row.StartsWith("10 ", StringComparison.Ordinal));
        Assert.DoesNotContain(rows, static row => row.StartsWith("12 ", StringComparison.Ordinal) || row.TrimEnd().EndsWith(" 12", StringComparison.Ordinal));
        Assert.Contains("█ sales", rows);
        Assert.Contains("● trend", rows);
        Assert.Contains(rows, static row => row.Contains("sales (Jan, -3)", StringComparison.Ordinal));
        Assert.Contains(rows, static row => row.Contains("trend (Feb, 4)", StringComparison.Ordinal));
        Assert.All(rows, row => Assert.InRange(TerminalCells.Measure(row), 0, 80));
        // The legend's marks carry the series colours, as the plot's do.
        int legend = Array.IndexOf(rows, "█ sales");
        Assert.Equal(Palette.ChartColors[0], scene.CellStyle(0, legend, TextStyle.Plain).Foreground.Rgb);
        Assert.Equal(Palette.ChartColors[1], scene.CellStyle(0, legend + 1, TextStyle.Plain).Foreground.Rgb);
        Raster raster = scene.Rasterize(4, 8);
        Assert.Equal(raster.Pixels.ToArray(), StyleTests.Decode(raster.ToSixel(), raster.Width, raster.Height));
    }

    [Fact]
    public void CartesianProjection_ClipsExtremeCrossingsWithoutOverflowOrChangingSourceValues() {
        string source = "xychart\nx-axis 0 --> 1\ny-axis -1 --> 1\nline [-1" + new string('0', 308) + ",1" + new string('0', 308) + "]";
        TextScene scene = MermaidDiagram.ArrangeText(source)!;
        Assert.NotNull(scene);
        Assert.Equal(source, scene.Source);
        // Values far outside the axis are held to its ends: the line runs from the bottom-left cell to the top-right one.
        string[] rows = scene.ToText().Split('\n');
        Assert.Equal("1    │                                                         ··●", rows[0]);
        Assert.Equal("-1   │●··", rows[10]);
        Assert.StartsWith("     └", rows[11]);
        Assert.All(rows, row => Assert.InRange(TerminalCells.Measure(row), 0, 80));
    }

    [Fact]
    public void CartesianAutoDomains_HandleFlatAndNegativeData() {
        // Mermaid 13's domains: flat data is one tick, in the middle row; bars below zero do not pull the axis up to it.
        string[] flat = MermaidDiagram.ArrangeText("xychart\nline [5,5,5]", new TextLayoutOptions { Width = 40 })!.ToText().Split('\n');
        Assert.Equal(["  │", "5 │●················●················●", "  │"], flat[..3]);
        string[] negative = MermaidDiagram.ArrangeText("xychart\nbar [-5,-2,-1]", new TextLayoutOptions { Width = 40 })!.ToText().Split('\n');
        Assert.StartsWith("-1   │", negative[0]);
        Assert.StartsWith("-5   │█", negative[8]);
        Assert.StartsWith("     └", negative[9]);
    }

    [Theory]
    [InlineData("xychart\nx-axis [A,B]\nline [1]", "1 │●")]
    [InlineData("xychart\nbar [1,2]\nline [3]", "3   │●")]
    public void UnequalPlots_AreDrawnAsMermaidDrawsThem(string source, string row) {
        Assert.True(MermaidDiagram.TryArrangeText(source, out TextScene? scene));
        Assert.Contains(row, scene.ToText().Split('\n'));
    }

    [Theory]
    [InlineData("xychart\nline [NaN,1]")]
    [InlineData("xychart\nline [Infinity,1]")]
    [InlineData("xychart\nline []")]
    [InlineData("xychart\nline [1,2,]")]
    public void InvalidCartesianData_RetainsSourceFallback(string source) => Assert.False(MermaidDiagram.TryArrangeText(source, out _));
}
