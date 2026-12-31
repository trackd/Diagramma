using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Mermaid.Parsing.Configuration;

namespace Diagramma.Tests.Mermaid.Diagrams.Cartesian;

[Collection(SerialImaging.Name)]
public sealed class CartesianAxisVisibilityTests {
    private const string Body = "xychart\ntitle Axis probe\nx-axis Months [Jan,Feb,Mar]\ny-axis Revenue 0 --> 10\nbar \"Sales\" [2,8,4]\nline \"Trend\" [3,6,9]";

    public static TheoryData<bool, bool, string, string> Cases() {
        var cases = new TheoryData<bool, bool, string, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (bool horizontal in new[] { false, true }) {
                foreach (string axis in new[] { "xAxis", "yAxis" }) {
                    foreach (string option in new[] { "showTitle", "showLabel", "showTick", "showAxisLine" })
                        cases.Add(modern, horizontal, axis, option);
                }
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void IndependentAxisFlags_RemoveOnlyTheAuthoredLogicalComponent(bool modern, bool horizontal, string axis, string option) {
        using var context = new MermaidParserContext();
        PixelScene baseline = Render(context, Source("", horizontal), modern);
        PixelScene hidden = Render(context, Source("'" + axis + "':{'" + option + "':false}", horizontal), modern);
        string title = axis == "xAxis" ? "Months" : "Revenue";
        string otherTitle = axis == "xAxis" ? "Revenue" : "Months";
        Assert.Equal(option != "showTitle", Labels(hidden).Contains(title));
        Assert.Contains(otherTitle, Labels(hidden));
        foreach (string label in axis == "xAxis" ? new[] { "Jan", "Feb", "Mar" } : new[] { "0", "10" })
            Assert.Equal(option != "showLabel", Labels(hidden).Contains(label));
        foreach (string label in axis == "xAxis" ? new[] { "0", "10" } : new[] { "Jan", "Feb", "Mar" })
            Assert.Contains(label, Labels(hidden));
        Assert.Contains("Axis probe", Labels(hidden));
        Assert.Contains("Sales", Labels(hidden));
        Assert.Equal("Months", hidden.Chart!.Model.XAxis.Title);
        Assert.Equal("Revenue", hidden.Chart.Model.YAxis.Title);
        double[] x = [], y = [];
        Assert.Equal(3, hidden.Chart.Model.Series[0].Data.CopyTo(ref x, ref y));
        Assert.Equal(new double[] { 2, 8, 4 }, y.Take(3));
        if (option is "showLabel" or "showTitle") {
            float oldArea = Area(baseline), newArea = Area(hidden);
            Assert.True(newArea > oldArea);
        }
        Assert.InRange(hidden.Chart.Plot.Min.X, 0, 700);
        Assert.InRange(hidden.Chart.Plot.Max.X, hidden.Chart.Plot.Min.X + 1, 700);
        Assert.InRange(hidden.Chart.Plot.Min.Y, 0, 500);
        Assert.InRange(hidden.Chart.Plot.Max.Y, hidden.Chart.Plot.Min.Y + 1, 500);
    }

    [Theory]
    [InlineData(false, "xAxis", "showTick", 3)]
    [InlineData(false, "yAxis", "showTick", 11)]
    [InlineData(true, "xAxis", "showTick", 3)]
    [InlineData(true, "yAxis", "showTick", 11)]
    [InlineData(false, "xAxis", "showAxisLine", 1)]
    [InlineData(false, "yAxis", "showAxisLine", 1)]
    [InlineData(true, "xAxis", "showAxisLine", 1)]
    [InlineData(true, "yAxis", "showAxisLine", 1)]
    public void HiddenTicksAndLines_RemoveTheExpectedGeometryAndRetainTheSeries(bool horizontal, string axis, string option, int removed) {
        using var context = new MermaidParserContext();
        PixelSceneBuilder baseline = Arrange(context, Source("", horizontal));
        PixelSceneBuilder actual = Arrange(context, Source("'" + axis + "':{'" + option + "':false}", horizontal));
        Assert.Equal(removed, baseline.Commands.Count(command => command.Kind == PixelCommandKind.StrokeLine) - actual.Commands.Count(command => command.Kind == PixelCommandKind.StrokeLine));
        Assert.Equal(3, actual.Commands.Count(command => command.Kind == PixelCommandKind.FillRectangle && command.B.X - command.A.X > 20 && command.B.Y - command.A.Y > 20));
        Assert.Single(actual.Commands, command => command.Kind == PixelCommandKind.StrokePolyline);
        Assert.Equal(baseline.Labels.Select(label => label.Value), actual.Labels.Select(label => label.Value));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllAxisPartsHidden_KeepDataAndRasterizationWithoutReservingAxisRoom(bool horizontal) {
        using var context = new MermaidParserContext();
        const string flags = "{'showTitle':false,'showLabel':false,'showTick':false,'showAxisLine':false}";
        string source = Source("'xAxis':" + flags + ",'yAxis':" + flags, horizontal);
        PixelScene scene = Render(context, source, true);
        Assert.Equal(new[] { "Axis probe", "Sales", "Trend" }, Labels(scene).Order());
        Assert.Equal(0, scene.Chart!.Plot.Min.X);
        PixelSceneBuilder geometry = Arrange(context, source);
        // Mermaid 13 keeps the legend right of the plot with every axis part hidden: the plot ends where the legend's box starts,
        // legendPadding, the marker and its gap left of the names, and the box's right padding meets the canvas edge.
        GeometryLabel trend = Assert.Single(geometry.Labels, label => label.Value == "Trend");
        Assert.Equal(trend.X - 10 - (14 * 0.75f) - (14 * 0.35f), scene.Chart.Plot.Max.X, 2);
        Assert.Equal(700 - 10, trend.X + geometry.Labels.Where(label => label.Value is "Sales" or "Trend").Max(label => label.Width), 2);
        // No axis line or tick: the one stroke left is the legend's line marker.
        PixelCommand marker = Assert.Single(geometry.Commands, command => command.Kind == PixelCommandKind.StrokeLine);
        Assert.Equal(14 * 0.75f, marker.B.X - marker.A.X, 3);
        Assert.Equal(3, geometry.Commands.Count(command => command.Kind == PixelCommandKind.FillRectangle && command.B.X - command.A.X > 20 && command.B.Y - command.A.Y > 20));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
    }

    [Theory]
    [InlineData("'false'")]
    [InlineData("0")]
    [InlineData("[]")]
    [InlineData("{'bad':1}")]
    public void InvalidNestedValues_KeepDefaultsAndPointToTheOriginalValue(string value) {
        using var context = new MermaidParserContext();
        PixelScene expected = Render(context, Source(""), true);
        string source = Source("'xAxis':{'showLabel':" + value + "}");
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, true);
        _ = Arrange(document, true);
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
        Assert.Equal(source, document.SourceText);
    }

    [Fact]
    public void NestedYamlAndDirectiveMerges_PreserveFalseThroughNullAndAllowReenabling() {
        using var context = new MermaidParserContext();
        const string preamble = "---\nconfig:\n  xyChart:\n    xAxis:\n      showTitle: false\n      showLabel: false\n    yAxis:\n      showLabel: false\n---\n";
        string source = preamble + "%%{init:{\"xyChart\":{\"xAxis\":{\"showLabel\":null},\"yAxis\":{\"showLabel\":true}}}}%%\n" + Body;
        PixelScene scene = Render(context, source, true);
        Assert.DoesNotContain("Months", Labels(scene));
        Assert.DoesNotContain("Jan", Labels(scene));
        Assert.Contains("0", Labels(scene));
        Assert.Contains("Revenue", Labels(scene));
        Assert.Equal("Months", scene.Chart!.Model.XAxis.Title);
    }

    [Fact]
    public void SourceThemeOptOutAndOtherScopes_DoNotChangeLogicalVisibility() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("'xAxis':{'showLabel':false}"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default }));
        Assert.DoesNotContain("Jan", Labels(scene));
        Assert.Contains("0", Labels(scene));
        PixelScene unrelated = Render(context, "%%{init:{'state':{'xAxis':{'showLabel':false}},'xyChart':{'other':{'showLabel':false}}}}%%\n" + Body, true);
        Assert.Contains("Jan", Labels(unrelated));
        // The text drawing follows the setting as Mermaid 13's does: the categories go, the value ticks, titles and legend stay.
        string cells = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Body, new TextLayoutOptions { Width = 160 })).ToText();
        string hidden = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Source("'xAxis':{'showLabel':false}"), new TextLayoutOptions { Width = 160 })).ToText();
        Assert.Contains(" Jan ", cells, StringComparison.Ordinal);
        Assert.DoesNotContain(" Jan ", hidden, StringComparison.Ordinal);
        foreach (string kept in (string[])["Axis probe", "Months", "Revenue", "10 │", "█ Sales", "● Trend"]) {
            Assert.Contains(kept, cells, StringComparison.Ordinal);
            Assert.Contains(kept, hidden, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NumericXLabels_StayIndependentFromValueAxisLabels(bool modern, bool horizontal) {
        using var context = new MermaidParserContext();
        string source = Source("'xAxis':{'showLabel':false}", horizontal).Replace("[Jan,Feb,Mar]", "100 --> 300", StringComparison.Ordinal);
        PixelScene scene = Render(context, source, modern);
        Assert.DoesNotContain("100", Labels(scene));
        Assert.DoesNotContain("300", Labels(scene));
        Assert.Contains("0", Labels(scene));
        Assert.Contains("10", Labels(scene));
        Assert.Contains("Months", Labels(scene));
        Assert.Contains("Revenue", Labels(scene));
    }

    [Theory]
    [InlineData(120, false)]
    [InlineData(120, true)]
    [InlineData(300, false)]
    [InlineData(300, true)]
    public void SmallPlots_WithHiddenLabelsRetainFiniteDataAndRecoverOnLargerLayout(int size, bool horizontal) {
        using var context = new MermaidParserContext();
        string source = Source("'xAxis':{'showLabel':false},'yAxis':{'showLabel':false}", horizontal)
            .Replace("'width':700,'height':500", "'width':" + size + ",'height':" + size, StringComparison.Ordinal);
        PixelScene scene = Render(context, source, true);
        Assert.DoesNotContain("Jan", Labels(scene));
        Assert.DoesNotContain("0", Labels(scene));
        Assert.InRange(scene.Chart!.Plot.Min.X, 0, size);
        Assert.InRange(scene.Chart.Plot.Max.Y, scene.Chart.Plot.Min.Y + 1, size);
        PixelScene recovered = Render(context, Source("", horizontal), true);
        Assert.Contains("Jan", Labels(recovered));
        Assert.Contains("0", Labels(recovered));
        Assert.Equal(700, recovered.GetSize(new RasterOptions { Scale = 1 }).Width);
    }

    [Fact]
    public void WarmedAxisSettings_ReadWithoutAllocationsAndClearOnContextReuse() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("'xAxis':{'showTitle':false,'showTick':false},'yAxis':{'showLabel':false,'showAxisLine':false}"));
        _ = Arrange(document, true);
        ThemeReader.CartesianVisibilityValues settings = default;
        void Read() {
            settings = CartesianConfiguration.CartesianVisibility(document);
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal(Diagramma.Charts.ChartAxisParts.Title | Diagramma.Charts.ChartAxisParts.Ticks, settings.XHidden);
        Assert.Equal(Diagramma.Charts.ChartAxisParts.Labels | Diagramma.Charts.ChartAxisParts.Line, settings.YHidden);
        ThemeReader.CartesianVisibilityValues defaults = CartesianConfiguration.CartesianVisibility(context.ParseReused(Source("")));
        Assert.Equal(Diagramma.Charts.ChartAxisParts.None, defaults.XHidden);
        Assert.Equal(Diagramma.Charts.ChartAxisParts.None, defaults.YHidden);
        Assert.Empty(context.ParseReused(Body).Diagnostics.ToArray());
    }

    private static float Area(PixelScene scene) {
        (Vector2 min, Vector2 max) = scene.Chart!.Plot;
        return (max.X - min.X) * (max.Y - min.Y);
    }
    private static string Source(string settings, bool horizontal = false) => "%%{init:{'xyChart':{'width':700,'height':500" + (settings.Length == 0 ? "" : "," + settings) + "}}}%%\n" + (horizontal ? Body.Replace("xychart\n", "xychart horizontal\n", StringComparison.Ordinal) : Body);
    private static PixelScene Render(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern);
        Assert.Empty(document.Diagnostics.ToArray().WithoutConfigKeys());
        return scene;
    }
    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static string[] Labels(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
    private static PixelSceneBuilder Arrange(MermaidParserContext context, string source) {
        MermaidDocument document = context.ParseReused(source);
        Assert.True(CartesianLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder builder, out Vector2 _));
        Assert.Empty(document.Diagnostics.ToArray());
        return builder;
    }
}
