using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Cynefin;

/// <summary>Pipeline entry for <c>cynefin-beta</c>: the framework in pixels, its domains as boxes in text.</summary>
internal sealed class CynefinParser : IDiagramParser, IConfiguredDiagram, ITextLayout, ICaptionedTextLayout, IPixelLayout {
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

    bool ITextLayout.Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => CynefinBoxes.Arrange(document, width, null, out scene);

    bool ICaptionedTextLayout.Arrange(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => CynefinBoxes.Arrange(document, width, caption, out scene);

    bool IPixelLayout.Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        CynefinLayout.Arrange(document, options, caption, out scene, out size);
}
