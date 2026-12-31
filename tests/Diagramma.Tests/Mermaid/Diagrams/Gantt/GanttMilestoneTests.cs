using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

/// <summary>Mermaid 13's milestone: a square rotated and scaled by 0.8 at the middle of its span (diagram-gantt/src/layout/bars.ts:55-72, render/render.ts:225-250).</summary>
public sealed class GanttMilestoneTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static XElement Root(string source) => XDocument.Parse(SvgEncoder.EncodeToString(
        Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions())).Root!;

    private static XElement[] Diamonds(XElement root) => root.Descendants().Where(static e => e.Name == Svg + "polygon" || e.Name == Svg + "path"
        && ((string?)e.Attribute("d"))?.Count(static c => c == 'L') == 3).Where(static e => (string?)e.Attribute("stroke") is not (null or "none")).ToArray();

    private static (double Min, double Max) Across(XElement diamond) {
        string points = (string?)diamond.Attribute("points") ?? (string)diamond.Attribute("d")!;
        double[] values = points.Split([' ', ',', 'M', 'L', 'Z'], StringSplitOptions.RemoveEmptyEntries)
            .Select(static value => double.Parse(value, CultureInfo.InvariantCulture)).ToArray();
        double[] xs = values.Where(static (_, i) => i % 2 == 0).ToArray();
        return (xs.Min(), xs.Max());
    }

    [Fact]
    public void Milestone_StrokeIsTheBarsScaledWithTheSquare() {
        XElement root = Root("gantt\ntodayMarker off\ndateFormat YYYY-MM-DD\nWork: 2026-01-05, 4d\nRelease: milestone, 2026-01-07, 0d");
        XElement diamond = Assert.Single(Diamonds(root));
        // The encoder writes a width in the drawing's line units.
        Assert.Equal(1.6, double.Parse((string)diamond.Attribute("stroke-width")!, CultureInfo.InvariantCulture) / new RasterOptions().LineWidth, 3);
    }

    [Fact]
    public void Milestone_SitsAtTheMiddleOfItsSpan() {
        const string head = "gantt\ntodayMarker off\ndateFormat YYYY-MM-DD\nWork: 2026-01-05, 8d\n";
        var (zeroMin, zeroMax) = Across(Assert.Single(Diamonds(Root(head + "Release: milestone, 2026-01-07, 0d"))));
        var (spanMin, spanMax) = Across(Assert.Single(Diamonds(Root(head + "Release: milestone, 2026-01-07, 2d"))));
        // Two days of an eight-day axis: the span's middle is one day, an eighth of the plot, later than its start.
        XElement work = Root(head + "Release: milestone, 2026-01-07, 0d").Descendants(Svg + "rect").First(static rect => (string?)rect.Attribute("rx") == "3");
        double day = double.Parse((string)work.Attribute("width")!, CultureInfo.InvariantCulture) / 8;
        Assert.Equal(day, ((spanMin + spanMax) / 2) - ((zeroMin + zeroMax) / 2), 0);
    }

    // Mermaid 13's time scale has a chart of one instant in the middle; at the left the diamond covered a long section name.
    [Fact]
    public void OneInstant_StandsInTheMiddle() {
        XElement root = Root("gantt\ntodayMarker off\ndateFormat YYYY-MM-DD\nsection A section with a long name\nRelease: milestone, 2026-01-07, 0d");
        (double min, double max) = Across(Assert.Single(Diamonds(root)));
        Assert.Equal(75 + ((1200 - 150) / 2.0), (min + max) / 2, 0.5);
    }
}
