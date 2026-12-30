using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Class;

/// <summary>Pipeline entry for <c>classDiagram</c> and <c>classDiagram-v2</c>.</summary>
internal sealed class ClassParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static ClassParser Instance { get; } = new();

    private ClassParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Class,
        ThemeSection = "class",
        SvgSection = "class",
        EdgeLabels = ("classEdgeLabelColor", "classEdgeLabelBackground"),
        MarkdownScope = ConfigurationNumbers.Key.ClassMarkdownAlwaysOn,
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.ClassDiagram;

    string[] IDiagramParser.Headers => ["classDiagram", "classDiagram-v2"];
    string[] IDiagramParser.Keywords => ["class", "namespace", "direction", "note", "classDef", "style", "click", "link", "callback", "cssClass"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("direction", [..FixFinder.Directions])];

    /// <summary>
    /// Mermaid 13 detects any text that starts with <c>classDiagram</c> (diagram-class parser/detect.ts), so
    /// <c>classDiagram-beta</c> is a class diagram whose header is followed by an unexpected token.
    /// </summary>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("classDiagram", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        ClassSyntaxParser.Parse(document);
        CallbackWarnings.Report(document, CallbackWarnings.Class, classTargets: true);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => ClassLowering.Lower(document, width, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        ClassLowering.Lower(document, options, caption, out scene, out size);
}
