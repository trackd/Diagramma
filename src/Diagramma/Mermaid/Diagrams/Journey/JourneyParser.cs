using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Journey;

/// <summary>Pipeline entry for <c>journey</c>.</summary>
internal sealed class JourneyParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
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

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => JourneyLowering.Lower(document, width, null, out scene);

    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => JourneyLowering.Lower(document, width, caption, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        JourneyLowering.Lower(document, options, caption, out scene, out size);
}
