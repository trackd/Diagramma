using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.State;

/// <summary>Pipeline entry for <c>stateDiagram</c> and <c>stateDiagram-v2</c>.</summary>
internal sealed class StateParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static StateParser Instance { get; } = new();

    private StateParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.State,
        ThemeSection = "state",
        SvgSection = "state",
        EdgeLabels = ("stateEdgeLabelColor", "stateEdgeLabelBackground"),
        MarkdownScope = ConfigurationNumbers.Key.StateMarkdownAlwaysOn,
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.StateDiagram;

    string[] IDiagramParser.Headers => ["stateDiagram-v2", "stateDiagram"];
    string[] IDiagramParser.Keywords => ["state", "direction", "note", "classDef", "class", "style", "click", "end", "scale"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("direction", [..FixFinder.Directions])];

    public bool CanParse(ReadOnlySpan<char> header) {
        int word = header.IndexOfAny(' ', '\t');
        return (word < 0 ? header : header[..word]) is "stateDiagram" or "stateDiagram-v2";
    }

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        StateSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => StateLowering.Lower(document, width, culture, now, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        StateLowering.Lower(document, options, caption, out scene, out size);
}
