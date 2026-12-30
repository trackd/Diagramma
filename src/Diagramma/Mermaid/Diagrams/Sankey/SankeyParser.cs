using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Sankey;

/// <summary>Pipeline entry for <c>sankey-beta</c> and <c>sankey</c>.</summary>
internal sealed class SankeyParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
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

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => SankeyLowering.Lower(document, width, culture, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        SankeyLowering.Lower(document, options, caption, out scene, out size);
}
