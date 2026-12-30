using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Journey;

/// <summary>Pipeline entry for <c>journey</c>.</summary>
internal sealed class JourneyParser : IDiagramParser, IConfiguredDiagram, ITextLayout, ICaptionedTextLayout, IPixelLayout {
    public static JourneyParser Instance { get; } = new();

    private JourneyParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Journey,
        ThemeSection = "journey",
        SvgSection = "journey",
        MarkdownScope = ConfigurationNumbers.Key.JourneyMarkdownAlwaysOn,
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Journey;

    string[] IDiagramParser.Headers => ["journey"];
    string[] IDiagramParser.Keywords => ["title", "section"];

    /// <summary>Mermaid 13 detects any text that starts with <c>journey</c> (diagram-journey parser/detect.ts); the lexer reads the rest.</summary>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("journey", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        JourneySyntaxParser.Parse(document);
    }

    bool ITextLayout.Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => JourneyLayout.Arrange(document, width, null, out scene);

    bool ICaptionedTextLayout.Arrange(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => JourneyLayout.Arrange(document, width, caption, out scene);

    bool IPixelLayout.Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        JourneyLayout.Arrange(document, options, caption, out scene, out size);
}
