using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Quadrant;

/// <summary>Pipeline entry for <c>quadrantChart</c>.</summary>
internal sealed class QuadrantParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static QuadrantParser Instance { get; } = new();

    private QuadrantParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "quadrantChart",
        SvgSection = "quadrantChart",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Quadrant;

    string[] IDiagramParser.Headers => ["quadrantChart"];
    string[] IDiagramParser.Keywords => ["title", "x-axis", "y-axis", "quadrant-1", "quadrant-2", "quadrant-3", "quadrant-4", "classDef"];

    /// <summary>Mermaid's detector, <c>/^\s*quadrantChart/</c>: case-sensitive and with no word boundary, though the lexer is neither.</summary>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("quadrantChart");

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        QuadrantSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => QuadrantLowering.Lower(document, width, null, culture, out scene);

    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => QuadrantLowering.Lower(document, width, caption, culture, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        QuadrantLowering.Lower(document, options, caption, out scene, out size);
}
