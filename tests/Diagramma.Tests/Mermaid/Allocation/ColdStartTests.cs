using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Allocation;

/// <summary>What the cold-start shortcuts must keep: one parser per type, and one instance per named theme.</summary>
public sealed class ColdStartTests {
    [Fact]
    public void DefaultPipeline_HasEachParserOnce_AndMakesItOnce() {
        IDiagramParser[] parsers = [.. MermaidPipeline.Default.Parsers];
        Assert.Equal(34, parsers.Distinct().Count());
        Assert.Equal(parsers.Length, parsers.Distinct().Count());
        Assert.Equal(parsers, MermaidPipeline.Default.Parsers);
    }

    [Fact]
    public void NamedThemes_AreBuiltOnce() {
        Assert.Same(DiagramTheme.ClassicDark.Scale, DiagramTheme.ClassicDark.Scale);
        Assert.Same(DiagramTheme.Forest.Scale, DiagramTheme.Forest.Scale);
        Assert.Same(DiagramTheme.Neutral.Scale, DiagramTheme.Neutral.Scale);
        Assert.Same(DiagramTheme.Base.Scale, DiagramTheme.Base.Scale);
        Assert.Same(DiagramTheme.Dark.Scale, DiagramTheme.Dark.Scale);
        Assert.True(DiagramTheme.Dark.IsDark == true);
        Assert.Same(DiagramTheme.FromMermaid("neo")!.Scale, DiagramTheme.FromMermaid("neo")!.Scale);
    }
}
