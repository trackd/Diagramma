using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>Configuration numbers from diagram text are held to a range per key (security audit finding 5).</summary>
public sealed class ConfigurationRangeTests {
    [Theory]
    [InlineData("gantt:\n    barHeight: 1e7", "1e7")]
    [InlineData("gantt:\n    leftPadding: 1e9", "1e9")]
    [InlineData("gantt:\n    fontSize: 99999", "99999")]
    public void ANumberOutOfRange_IsClampedAndReported(string config, string value) {
        string source = $"---\nconfig:\n  {config}\n---\ngantt\ndateFormat YYYY-MM-DD\nsection s\nt :a1, 2024-01-01, 3d";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document);
        Assert.NotNull(scene);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.ValueOutOfRange);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(source.IndexOf(value, StringComparison.Ordinal), warning.Span.Start);
    }

    [Fact]
    public void AHugeBarHeight_NoLongerAsksForGigapixels() {
        PixelScene scene = MermaidDiagram.Arrange("---\nconfig:\n  gantt:\n    barHeight: 1e7\n---\ngantt\ndateFormat YYYY-MM-DD\nsection s\nt :a1, 2024-01-01, 3d");
        (int width, int height) = scene.GetSize();
        Assert.InRange(height, 1, 3 * (int)ConfigurationNumbers.MaxLength);
        Assert.InRange(width, 1, 3 * (int)ConfigurationNumbers.MaxLength);
    }

    [Theory]
    [InlineData("gantt:\n    barHeight: 40")]
    [InlineData("gantt:\n    leftPadding: 16384")]
    [InlineData("gantt:\n    fontSize: 14")]
    public void ANumberInRange_IsKept(string config) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"---\nconfig:\n  {config}\n---\ngantt\ndateFormat YYYY-MM-DD\nsection s\nt :a1, 2024-01-01, 3d");
        _ = OrNull.Arrange(document);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.ValueOutOfRange);
    }

    [Fact]
    public void EveryLengthKey_HasACap_AndFlagsHaveNone() {
        Assert.Equal((-ConfigurationNumbers.MaxLength, ConfigurationNumbers.MaxLength), ConfigurationNumbers.Range(ConfigurationNumbers.Key.GanttBarHeight));
        Assert.Equal((-ConfigurationNumbers.MaxLength, ConfigurationNumbers.MaxLength), ConfigurationNumbers.Range(ConfigurationNumbers.Key.JourneyWidth));
        Assert.Equal((-ConfigurationNumbers.MaxFontSize, ConfigurationNumbers.MaxFontSize), ConfigurationNumbers.Range(ConfigurationNumbers.Key.GanttFontSize));
        Assert.Equal((float.NegativeInfinity, float.PositiveInfinity), ConfigurationNumbers.Range(ConfigurationNumbers.Key.CartesianXLabelRotation));
        Assert.Equal((float.NegativeInfinity, float.PositiveInfinity), ConfigurationNumbers.Range(ConfigurationNumbers.Key.GanttWeekday));
        Assert.Equal((float.NegativeInfinity, float.PositiveInfinity), ConfigurationNumbers.Range(ConfigurationNumbers.Key.GitShowBranches));
    }
}
