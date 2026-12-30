using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Treemap;

/// <summary>Pipeline entry for <c>treemap-beta</c> and <c>treemap</c>.</summary>
internal sealed class TreemapParser : IDiagramParser, IConfiguredDiagram, ITextLayout, IPixelLayout {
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

    bool ITextLayout.Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => TreemapLayout.Arrange(document, width, culture, out scene);

    bool IPixelLayout.Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        TreemapLayout.Arrange(document, options, caption, out scene, out size);
}
