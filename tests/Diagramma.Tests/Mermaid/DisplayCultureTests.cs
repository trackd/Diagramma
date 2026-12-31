using System.Globalization;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// Dates and numbers a reader sees follow the host's culture in every output (SVG and cells alike) when one is set, and are
/// Mermaid 13's whatever the machine's culture when none is.
/// </summary>
public sealed class DisplayCultureTests {
    private const string Gantt = "gantt\ndateFormat YYYY-MM-DD\naxisFormat %d/%m %b\nA: a, 2026-01-05, 7d";
    private const string XyChart = "xychart-beta\nx-axis [a, b]\ny-axis 0 --> 2.5\nbar [1.5, 2.25]";
    private const string XyLabels = "---\nconfig:\n  xyChart:\n    showDataLabel: true\n---\nxychart-beta\nx-axis [a, b]\nbar [1.5, 2.25]";
    private const string Pie = "pie showData\n\"A\": 1.5\n\"B\": 2.5";
    private const string Sankey = "sankey-beta\nA,B,1.5\nA,C,2.25";
    private const string Treemap = "treemap-beta\n\"R\"\n  \"B\": 1.5\n  \"C\": 2.25";
    private const string Radar = "radar-beta\naxis a, b, c\ncurve x{1.5, 2.5, 3.5}";
    private const string Quadrant = "quadrantChart\nPoint A: [0.25, 0.75]";

    /// <summary>A culture no machine has: every name and mark is one Mermaid's own forms never write.</summary>
    internal static CultureInfo Custom() {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        NumberFormatInfo numbers = culture.NumberFormat;
        (numbers.NumberDecimalSeparator, numbers.NumberGroupSeparator, numbers.NegativeSign) = ("\u066B", "\u02D9", "~");
        (numbers.PercentDecimalSeparator, numbers.PercentGroupSeparator) = ("\u066B", "\u02D9");
        DateTimeFormatInfo dates = culture.DateTimeFormat;
        dates.AbbreviatedMonthNames = ["Ja!", "Fe!", "Ma!", "Ap!", "My!", "Jn!", "Jl!", "Au!", "Se!", "Oc!", "No!", "De!", ""];
        dates.AbbreviatedMonthGenitiveNames = dates.AbbreviatedMonthNames;
        dates.AbbreviatedDayNames = ["Su!", "Mo!", "Tu!", "We!", "Th!", "Fr!", "Sa!"];
        (dates.DateSeparator, dates.TimeSeparator, dates.AMDesignator, dates.PMDesignator) = ("\u00B7", "\u02D0", "am!", "pm!");
        return culture;
    }

    /// <summary>The type, its source, and what the culture writes in its SVG and in its cells (null where that output shows no such value).</summary>
    public static TheoryData<string, string, string?, string?> Sites => new() {
        { "gantt axis", Gantt, "05\u00B701 Ja!", "05\u00B701 Ja!" },
        { "xychart ticks", XyChart, "0\u066B2", "2\u066B4" },
        { "xychart data labels", XyLabels, "2\u066B25", null },
        { "pie values", Pie, "1\u066B5", "1\u066B5" },
        { "sankey values", Sankey, "2\u066B25", "2\u066B25" },
        { "treemap values", Treemap, "2\u066B25", "2\u066B25" },
        { "radar values", Radar, null, "3\u066B5" },
        { "quadrant points", Quadrant, null, "0\u066B25" },
    };

    [Theory]
    [MemberData(nameof(Sites))]
    public void Culture_WritesTheValuesASiteShows(string site, string source, string? svgText, string? cellText) {
        CultureInfo culture = Custom();
        string svg = Svg(source, culture), cells = MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100, Culture = culture }).ToText();
        if (svgText is not null) {
            Assert.True(svg.Contains(svgText, StringComparison.Ordinal), $"{site}: the SVG does not show {svgText}");
            Assert.DoesNotContain(svgText, Svg(source, null), StringComparison.Ordinal);
        }
        if (cellText is not null) {
            Assert.True(cells.Contains(cellText, StringComparison.Ordinal), $"{site}: the cells do not show {cellText}:\n{cells}");
            Assert.DoesNotContain(cellText, MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 }).ToText(), StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public void NoCulture_WritesMermaidsFormsWhateverTheMachinesCulture(string site, string source, string? svgText, string? cellText) {
        _ = (svgText, cellText);
        CultureInfo before = CultureInfo.CurrentCulture;
        string svg, cells, text;
        try {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            (svg, cells) = (Svg(source, null), MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 }).ToText());
            text = MermaidDiagram.TryArrangeText(source, out TextScene? scene, new TextLayoutOptions { Width = 100 }) ? scene.ToText() : string.Empty;
            CultureInfo.CurrentCulture = Custom();
            Assert.True(svg == Svg(source, null), $"{site}: the machine's culture changed the SVG");
            Assert.True(cells == MermaidDiagram.ArrangeText(source, new TextLayoutOptions { Width = 100 }).ToText(), $"{site}: the machine's culture changed the cells");
            Assert.Equal(text, MermaidDiagram.TryArrangeText(source, out TextScene? again, new TextLayoutOptions { Width = 100 }) ? again.ToText() : string.Empty);
        }
        finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void TextCalls_TakeTheCulture() {
        CultureInfo culture = Custom();
        Assert.Contains("1\u066B5", MermaidDiagram.ArrangeText(new MermaidParserContext().ParseReused(Pie), new TextLayoutOptions { Width = 100, Culture = culture }).ToText(), StringComparison.Ordinal);
        Assert.True(MermaidDiagram.TryArrangeText(Pie, out TextScene? scene, new TextLayoutOptions { Width = 100, Culture = culture }));
        Assert.Contains("1\u066B5", scene.ToText(), StringComparison.Ordinal);
        PieChartBuilder pie = MermaidDiagram.PieChart(showValues: true);
        pie.Slice("A", 1.5).Slice("B", 2.5);
        Assert.Contains("1\u066B5", pie.ToText(100, layout: new TextLayoutOptions { Culture = culture }), StringComparison.Ordinal);
        Assert.DoesNotContain("1\u066B5", pie.ToText(100), StringComparison.Ordinal);
    }

    [Fact]
    public void CellLayout_ForImages_TakesTheCulture() {
        string svg = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Pie, new PixelLayoutOptions { Mode = LayoutMode.Cells, Culture = Custom() }), new RasterOptions());
        Assert.Contains("1\u066B5", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void EmbeddedDiagramCells_TakeTheHostsCulture() {
        const string Source = "flowchart LR\nmermaid b[\"B\"] {\npie showData\n\"A\": 1.5\n}\n";
        Assert.Contains("1.5", MermaidDiagram.ArrangeText(Source, new TextLayoutOptions { Width = 100 }).ToText(), StringComparison.Ordinal);
        Assert.Contains("1\u066B5", MermaidDiagram.ArrangeText(Source, new TextLayoutOptions { Width = 100, Culture = Custom() }).ToText(), StringComparison.Ordinal);
    }

    // %s before 1970 is negative: its sign was the machine's.
    [Fact]
    public void GanttEpochSeconds_TakeTheirSignFromTheChosenCultureOnly() {
        const string Source = "gantt\ndateFormat YYYY-MM-DD\naxisFormat %s\nA: a, 1969-12-30, 1d";
        CultureInfo before = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = Custom();
            Assert.Contains(">-172800</text>", Svg(Source, null), StringComparison.Ordinal);
            Assert.Contains("-172800", MermaidDiagram.ArrangeText(Source, new TextLayoutOptions { Width = 100 }).ToText(), StringComparison.Ordinal);
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Contains(">~172800</text>", Svg(Source, Custom()), StringComparison.Ordinal);
            Assert.Contains("~172800", MermaidDiagram.ArrangeText(Source, new TextLayoutOptions { Width = 100, Culture = Custom() }).ToText(), StringComparison.Ordinal);
        }
        finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    private static string Svg(string source, CultureInfo? culture) =>
        SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Culture = culture, Now = new DateTime(2026, 1, 7) }), new RasterOptions());
}
