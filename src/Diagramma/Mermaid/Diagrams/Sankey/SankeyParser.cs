using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Sankey;

/// <summary>Pipeline entry for <c>sankey-beta</c> and <c>sankey</c>.</summary>
internal sealed class SankeyParser : IDiagramParser, IConfiguredDiagram, ITextLayout, IPixelLayout {
    public static SankeyParser Instance { get; } = new();

    private SankeyParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Sankey,
        SvgSection = "sankey",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Sankey;

    string[] IDiagramParser.Headers => ["sankey", "sankey-beta"];

    /// <remarks>v12's <c>/^\s*sankey(-beta)?/</c>: case-sensitive and with no word boundary; the parser reads the keyword without regard to case.</remarks>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("sankey", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        SankeySyntaxParser.Parse(document);
    }

    bool ITextLayout.Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => SankeyLayout.Arrange(document, width, culture, out scene);

    bool IPixelLayout.Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        SankeyLayout.Arrange(document, options, caption, out scene, out size);
}
