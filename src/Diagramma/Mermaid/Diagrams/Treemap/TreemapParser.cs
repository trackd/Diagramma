using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Treemap;

/// <summary>Pipeline entry for <c>treemap-beta</c> and <c>treemap</c>.</summary>
internal sealed class TreemapParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static TreemapParser Instance { get; } = new();

    private TreemapParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "treemap",
        SvgSection = "treemap",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Treemap;

    string[] IDiagramParser.Headers => ["treemap", "treemap-beta"];
    string[] IDiagramParser.Keywords => ["title", "classDef"];

    /// <remarks>Mermaid 13 detects treemap by prefix (<c>/^\s*treemap/</c>); the parser then reads what follows as tokens.</remarks>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("treemap", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        TreemapSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => TreemapLowering.Lower(document, width, culture, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        TreemapLowering.Lower(document, options, caption, out scene, out size);
}
