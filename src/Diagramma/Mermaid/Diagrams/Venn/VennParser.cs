using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Venn;

/// <summary>Pipeline entry for <c>venn-beta</c>: circles in pixels, a table of regions as text.</summary>
internal sealed class VennParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static VennParser Instance { get; } = new();

    private VennParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Venn,
        SvgSection = "venn",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Venn;

    string[] IDiagramParser.Headers => ["venn", "venn-beta"];
    string[] IDiagramParser.Keywords => ["title", "set", "union", "text", "style"];

    public bool CanParse(ReadOnlySpan<char> header) => VennSyntaxParser.IsHeader(header);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        VennSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => VennTable.Lower(document, null, out scene);

    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => VennTable.Lower(document, caption, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        VennLowering.Lower(document, options, caption, out scene, out size);
}
