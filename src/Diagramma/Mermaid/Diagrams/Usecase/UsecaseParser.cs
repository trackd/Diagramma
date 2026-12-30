using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Usecase;

/// <summary>Pipeline entry for <c>usecase-beta</c>, drawn in pixels and as Mermaid 13's text output.</summary>
internal sealed class UsecaseParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static UsecaseParser Instance { get; } = new();

    private UsecaseParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "usecase",
        SvgSection = "usecase",
        EdgeLabels = ("usecaseEdgeLabelColor", "usecaseEdgeLabelBackground"),
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Usecase;

    string[] IDiagramParser.Headers => ["usecase", "usecase-beta"];
    string[] IDiagramParser.Keywords => ["actor", "usecase", "package", "rectangle", "systemBoundary", "note", "direction", "classDef", "class", "style", "end"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("direction", [..FixFinder.Directions])];

    public bool CanParse(ReadOnlySpan<char> header) {
        int word = header.IndexOfAny(' ', '\t');
        return UsecaseSyntaxParser.IsKeyword(word < 0 ? header : header[..word]);
    }

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        UsecaseSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => UsecaseLowering.Lower(document, width, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        UsecaseLowering.Lower(document, options, caption, out scene, out size);
}
