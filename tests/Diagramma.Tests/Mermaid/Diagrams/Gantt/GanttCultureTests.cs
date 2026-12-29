using System.Globalization;

namespace Diagramma.Tests.Mermaid.Diagrams.Gantt;

/// <summary>Axis dates are written as Mermaid 13 writes them whatever the machine's culture, unless the host opts into one.</summary>
public sealed class GanttCultureTests {
    private const string Source = "gantt\ndateFormat YYYY-MM-DD\naxisFormat %d/%m %b %a\nA: a, 2026-01-05, 7d";

    [Theory]
    [InlineData("sv-SE")]
    [InlineData("de-DE")]
    [InlineData("en-GB")]
    [InlineData("ar-SA")]
    public void AxisDates_AreTheSameInEveryCulture(string name) {
        CultureInfo before = CultureInfo.CurrentCulture;
        try {
            var culture = (CultureInfo)CultureInfo.GetCultureInfo(name).Clone();
            culture.DateTimeFormat.DateSeparator = "-";
            CultureInfo.CurrentCulture = culture;
            string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(MermaidDiagram.Arrange(Source), new RasterOptions());
            Assert.Contains(">05/01 Jan Mon</text>", svg, StringComparison.Ordinal);
        }
        finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Culture_WritesTheChosenCulturesNamesAndSeparators() {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.AbbreviatedMonthNames = ["jän", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k", "l", ""];
        culture.DateTimeFormat.AbbreviatedDayNames = ["sö", "må", "ti", "on", "to", "fr", "lö"];
        culture.DateTimeFormat.DateSeparator = ".";
        string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(
            MermaidDiagram.Arrange(Source, new PixelLayoutOptions { Culture = culture }), new RasterOptions());
        Assert.Contains(">05.01 jän må</text>", svg, StringComparison.Ordinal);
    }
}
