using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Cartesian;

/// <summary>Pipeline entry for <c>xychart</c> and <c>xychart-beta</c>.</summary>
internal sealed class CartesianParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static CartesianParser Instance { get; } = new();

    private CartesianParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Cartesian,
        SvgSection = "xyChart",
        Visibility = CartesianConfiguration.CartesianVisibility,
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.XyChart;

    string[] IDiagramParser.Headers => ["xychart", "xychart-beta"];
    string[] IDiagramParser.Keywords => ["title", "x-axis", "y-axis", "bar", "line"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("xychart", ["horizontal", "vertical"]), ("xychart-beta", ["horizontal", "vertical"])];

    /// <summary>Mermaid's detector, <c>^\s*xychart</c>: case-sensitive, though its lexer is not.</summary>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("xychart");

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        CartesianSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => CartesianLowering.Lower(document, width, null, culture, out scene);

    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => CartesianLowering.Lower(document, width, caption, culture, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        CartesianLowering.Lower(document, options, caption, out scene, out size);
}
