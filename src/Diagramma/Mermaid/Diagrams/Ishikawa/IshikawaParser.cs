using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Ishikawa;

/// <summary>Pipeline entry for <c>ishikawa</c> and <c>ishikawa-beta</c>: a fishbone in pixels, an outline as text.</summary>
internal sealed class IshikawaParser : IDiagramParser, IConfiguredDiagram, ITextLayout, ICaptionedTextLayout, IPixelLayout {
    public static IshikawaParser Instance { get; } = new();

    private IshikawaParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "ishikawa",
        SvgSection = "ishikawa",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Ishikawa;

    string[] IDiagramParser.Headers => ["ishikawa", "ishikawa-beta"];

    public bool CanParse(ReadOnlySpan<char> header) => IshikawaSyntaxParser.IsHeader(header);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        IshikawaSyntaxParser.Parse(document);
    }

    bool ITextLayout.Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => IshikawaOutline.Arrange(document, null, out scene);

    bool ICaptionedTextLayout.Arrange(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => IshikawaOutline.Arrange(document, caption, out scene);

    bool IPixelLayout.Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        IshikawaLayout.Arrange(document, options, caption, out scene, out size);
}
