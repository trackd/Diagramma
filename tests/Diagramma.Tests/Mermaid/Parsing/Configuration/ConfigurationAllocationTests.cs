using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Journey;
using Diagramma.Mermaid.Diagrams.Quadrant;
using Xunit.Abstractions;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

[Collection(SerialImaging.Name)]
public sealed class ConfigurationAllocationTests(ITestOutputHelper output) {
    [Fact]
    public void TypedNumericWrites_ParseAndOverwriteWithoutAllocating() {
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        var span = new SourceSpan(12, 4);
        for (int i = 0; i < 10; i++)
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyWidth, "220", false, span);
        long bytes = Allocations.Measure(() => {
            for (int i = 0; i < 100; i++) {
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyWidth, "220", false, span);
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.PointRadius, "8.5", true, span);
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.YAxisPosition, "right", true, span);
            }
        });
        Assert.Equal(0, bytes);
        Assert.Equal(220, settings[(int)ConfigurationNumbers.Key.JourneyWidth].Value);
        Assert.Equal(8.5f, settings[(int)ConfigurationNumbers.Key.PointRadius].Value);
        Assert.Equal(ConfigurationNumbers.Kind.Right, settings[(int)ConfigurationNumbers.Key.YAxisPosition].Kind);
        ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyWidth, "220", true, span);
        Assert.Equal(ConfigurationNumbers.Kind.Invalid, settings[(int)ConfigurationNumbers.Key.JourneyWidth].Kind);
        Assert.Equal(span, settings[(int)ConfigurationNumbers.Key.JourneyWidth].Span);
    }

    [Fact]
    public void OmittedConfiguration_ReadsWithoutAllocating() {
        using var context = new MermaidParserContext();
        var document = context.ParseReused("journey\nTask: 5");
        for (int i = 0; i < 10; i++) {
            JourneyConfiguration.JourneyGeometry(document);
            QuadrantConfiguration.QuadrantGeometry(document);
        }
        JourneyConfiguration.JourneyMetrics journey = default;
        Diagramma.Charts.Content.QuadrantMetrics? quadrant = null;
        Assert.Equal(0, Allocations.Measure(() => {
            journey = JourneyConfiguration.JourneyGeometry(document);
            quadrant = QuadrantConfiguration.QuadrantGeometry(document);
        }));
        Assert.Equal(default, journey);
        Assert.Null(quadrant);
    }

    [Fact]
    public void NumericReaders_RetainTheirValuesDuringRepeatedReads() {
        using var context = new MermaidParserContext();
        var journey = context.ParseReused("%%{init:{\"journey\":{\"width\":220,\"height\":80,\"taskMargin\":30,\"diagramMarginX\":35,\"diagramMarginY\":25}}}%%\njourney\nTask: 5");
        for (int i = 0; i < 10; i++)
            JourneyConfiguration.JourneyGeometry(journey);
        long start = GC.GetAllocatedBytesForCurrentThread();
        JourneyConfiguration.JourneyMetrics metrics = default;
        for (int i = 0; i < 100; i++)
            metrics = JourneyConfiguration.JourneyGeometry(journey);
        long journeyBytes = (GC.GetAllocatedBytesForCurrentThread() - start) / 100;
        Assert.Equal(220, metrics.Width);
        var quadrant = context.ParseReused("%%{init:{\"quadrantChart\":{\"chartWidth\":700,\"chartHeight\":400,\"pointRadius\":8,\"titleFontSize\":24,\"xAxisPosition\":\"bottom\",\"yAxisPosition\":\"right\"}}}%%\nquadrantChart\nTask: [0.5, 0.5]");
        for (int i = 0; i < 10; i++)
            QuadrantConfiguration.QuadrantGeometry(quadrant);
        start = GC.GetAllocatedBytesForCurrentThread();
        Diagramma.Charts.Content.QuadrantMetrics? values = default;
        for (int i = 0; i < 100; i++)
            values = QuadrantConfiguration.QuadrantGeometry(quadrant);
        long quadrantBytes = (GC.GetAllocatedBytesForCurrentThread() - start) / 100;
        Assert.Equal(700, values!.Value.Width);
        Assert.InRange(journeyBytes, 0, 2000);
        Assert.InRange(quadrantBytes, 0, 2200);
        output.WriteLine($"Allocated bytes/read: Journey={journeyBytes}, Quadrant={quadrantBytes}");
    }
}
