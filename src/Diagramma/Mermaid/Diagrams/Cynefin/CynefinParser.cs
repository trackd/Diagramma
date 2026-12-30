using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Cynefin;

/// <summary>Pipeline entry for <c>cynefin-beta</c>: the framework in pixels, its domains as boxes in text.</summary>
internal sealed class CynefinParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static CynefinParser Instance { get; } = new();

    private CynefinParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "cynefin",
        SvgSection = "cynefin",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Cynefin;

    string[] IDiagramParser.Headers => ["cynefin", "cynefin-beta"];
    string[] IDiagramParser.Keywords => ["complex", "complicated", "clear", "chaotic", "confusion"];

    public bool CanParse(ReadOnlySpan<char> header) => CynefinSyntaxParser.IsHeader(header);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        CynefinSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => CynefinBoxes.Lower(document, width, null, out scene);

    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => CynefinBoxes.Lower(document, width, caption, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        CynefinLowering.Lower(document, options, caption, out scene, out size);
}
