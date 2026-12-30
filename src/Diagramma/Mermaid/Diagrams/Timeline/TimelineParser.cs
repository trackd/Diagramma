using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Timeline;

/// <summary>Pipeline entry for <c>timeline</c>.</summary>
internal sealed class TimelineParser : IDiagramParser, IConfiguredDiagram, ITextLayout, ICaptionedTextLayout, IPixelLayout {
    public static TimelineParser Instance { get; } = new();

    private TimelineParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "timeline",
        SvgSection = "timeline",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Timeline;

    string[] IDiagramParser.Headers => ["timeline"];
    string[] IDiagramParser.Keywords => ["title", "section"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("timeline", ["LR", "TD"])];

    /// <summary>Mermaid 13 detects any text that starts with <c>timeline</c> (diagram-timeline parser/detect.ts); the lexer reads the rest.</summary>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("timeline", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        TimelineSyntaxParser.Parse(document);
    }

    bool ITextLayout.Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => TimelineLayout.Arrange(document, width, null, out scene);

    bool ICaptionedTextLayout.Arrange(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => TimelineLayout.Arrange(document, width, caption, out scene);

    bool IPixelLayout.Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        TimelineLayout.Arrange(document, options, caption, out scene, out size);
}
