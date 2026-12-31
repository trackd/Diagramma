using System.Globalization;

namespace Diagramma.Tests.Mermaid.Generation;

public sealed class PieChartBuilderTests {
    [Fact]
    public void Slices_KeepTheirOrderAndValues() {
        PieChartBuilder pie = MermaidDiagram.PieChart(showValues: true).Title("Pets").Slice("Dogs", 386).Slice("Cats", 85.9);
        Assert.Equal("---\ntitle: \"Pets\"\n---\npie showData\n\"Dogs\" : 386\n\"Cats\" : 85.9\n", pie.ToMermaid());
        GeneratedDiagram.Parse(pie);
        Assert.NotEmpty(pie.Arrange().Parts);
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(1e-7)]
    [InlineData(1e21)]
    [InlineData(123456789.125)]
    [InlineData(0)]
    public void Values_AreWrittenWithoutExponentsInEveryCulture(double value) {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
        try {
            string source = MermaidDiagram.PieChart().Slice("a", value).ToMermaid();
            string written = source.Split(" : ")[1].Trim();
            Assert.Matches("^[0-9]+([.][0-9]+)?$", written);
            Assert.Equal(value, double.Parse(written, CultureInfo.InvariantCulture));
        }
        finally {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Slices_RejectWhatMermaidWouldLeaveOut() {
        PieChartBuilder pie = MermaidDiagram.PieChart().Slice("a", 1);
        Assert.Throws<ArgumentException>(() => pie.Slice("a", 2));
        Assert.Throws<ArgumentNullException>(() => pie.Slice(null!, 2));
        foreach (double value in new[] { -1, double.NaN, double.PositiveInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => pie.Slice("b", value));
        Assert.Equal("pie\n\"a\" : 1\n", pie.ToMermaid());
    }

    [Fact]
    public void Collections_BecomeSlices() {
        string[] words = ["a", "b", "a"];
        const string Expected = "pie\n\"a\" : 2\n\"b\" : 1\n";
        Assert.Equal(Expected, MermaidDiagram.PieChart().Slices(words.CountBy(word => word), pair => pair.Key, pair => pair.Value).ToMermaid());
        PieChartBuilder pie = MermaidDiagram.PieChart().Slice("a", 1);
        pie.Clear();
        Assert.Equal("pie\n\"a\" : 2\n", pie.Slice("a", 2).ToMermaid());
    }
}
