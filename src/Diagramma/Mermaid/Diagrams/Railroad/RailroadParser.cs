using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Railroad;

/// <summary>Pipeline entry for <c>railroad-beta</c> and its EBNF, ABNF and PEG forms. Drawn in pixels, and as text the same tracks in cells.</summary>
internal sealed class RailroadParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static RailroadParser Instance { get; } = new();

    private RailroadParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "railroad",
        SvgSection = "railroad",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Railroad;

    string[] IDiagramParser.Headers => ["railroad-beta", "railroad-ebnf-beta", "railroad-abnf-beta", "railroad-peg-beta"];
    string[] IDiagramParser.Keywords => ["title"];

    public bool CanParse(ReadOnlySpan<char> header) => RailroadSyntaxParser.IsHeader(header);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        RailroadSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => RailroadTrack.Lower(document, out scene);

    // The title is drawn in neither output, as in Mermaid 13.
    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => RailroadTrack.Lower(document, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        RailroadLowering.Lower(document, options, caption, out scene, out size);
}
