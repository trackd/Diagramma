using Diagramma.Layout;

namespace Diagramma.Tests.Mermaid;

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
        Assert.Same(DiagramTheme.ClassicDark, DiagramTheme.ClassicDark);
        Assert.Same(DiagramTheme.Forest, DiagramTheme.Forest);
        Assert.Same(DiagramTheme.Neutral, DiagramTheme.Neutral);
        Assert.Same(DiagramTheme.Base, DiagramTheme.Base);
        Assert.Same(DiagramTheme.Mermaid13Dark, DiagramTheme.Mermaid13Dark);
        Assert.True(DiagramTheme.Mermaid13Dark.IsDark == true);
        Assert.Equal(DiagramTheme.ClassicDark.Background, DiagramTheme.FromMermaid("dark")!.Background);
    }
}
