using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Entity;

/// <summary>Pipeline entry for <c>erDiagram</c>.</summary>
internal sealed class EntityParser : IDiagramParser, IConfiguredDiagram, ITextLayout, IPixelLayout {
    public static EntityParser Instance { get; } = new();

    private EntityParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Entity,
        ThemeSection = "er",
        SvgSection = "er",
        EdgeLabels = ("erEdgeLabelColor", "erEdgeLabelBackground"),
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.EntityDiagram;

    string[] IDiagramParser.Headers => ["erDiagram"];
    string[] IDiagramParser.Keywords => ["direction", "subgraph", "end", "style", "classDef", "class"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("direction", [..FixFinder.Directions])];

    /// <summary>
    /// Mermaid 13 detects any text that starts with <c>erDiagram</c> (diagram-er parser/detect.ts); its lexer then reads
    /// the keyword and whatever follows it on the line, so <c>erDiagram-beta</c> declares an entity <c>-beta</c>.
    /// </summary>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("erDiagram", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        EntitySyntaxParser.Parse(document);
    }

    bool ITextLayout.Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => EntityLayout.Arrange(document, width, out scene);

    bool IPixelLayout.Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        EntityLayout.Arrange(document, options, caption, out scene, out size);
}
