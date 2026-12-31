using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Timeline;

public sealed class TimelinePreparationTests {
    [Theory]
    [InlineData("title", false)]
    [InlineData("title", true)]
    [InlineData("section", false)]
    [InlineData("section", true)]
    [InlineData("period", false)]
    [InlineData("period", true)]
    [InlineData("event", false)]
    [InlineData("event", true)]
    public void PixelLabelBudget_AcceptsLongFieldsAndRejectsTheirOriginalRanges(string kind, bool modern) {
        string value = string.Concat(Enumerable.Repeat("LongLabelSegment", 40));
        string source = kind switch {
            "title" => "timeline\ntitle " + value + "\n2025 : Design",
            "section" => "timeline\nsection " + value + "\n2025 : Design",
            "period" => "timeline\n" + value + " : Design",
            _ => "timeline\n2025 : " + value,
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, MaxLabelLength = value.Length };
        Assert.True(TimelineLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = builder.Build(size.X, size.Y);
        if (kind != "title") {
            ScenePart part = Assert.Single(scene.Parts, part => part.Text == value);
            SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.Contains(value, source.Substring(span.Start, span.Length));
        }
        PixelLayoutOptions constrained = options with { MaxLabelLength = value.Length - 1 };
        for (int attempt = 0; attempt < 3; attempt++)
            Assert.False(TimelineLayout.Arrange(document, constrained, null, out _, out _));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(value, source.Substring(diagnostic.Span.Start, diagnostic.Span.Length));
    }

    /// <summary>Sections, periods and events count against the node limit; the connectors count against nothing, as in Mermaid 13.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PixelBudgets_CountSectionsPeriodsAndEvents(bool modern, bool edgeBudget) {
        const string source = "timeline\nsection Research\n2024 : Explore\n2025 : Test\nsection Delivery\n2026 : Build : Ship";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, MaxNodes = 9, MaxEdges = 2 };
        Assert.True(TimelineLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(9, scene.Parts.Count);
        if (edgeBudget) {
            Assert.True(TimelineLayout.Arrange(document, options with { MaxEdges = 0 }, null, out _, out _));
            Assert.Empty(document.Diagnostics.ToArray());
            return;
        }
        PixelLayoutOptions constrained = options with { MaxNodes = 8 };
        for (int attempt = 0; attempt < 3; attempt++)
            Assert.False(TimelineLayout.Arrange(document, constrained, null, out _, out _));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyNodes, diagnostic.Code);
        Assert.Equal(": Ship", source.Substring(diagnostic.Span.Start, diagnostic.Span.Length));
    }
}
