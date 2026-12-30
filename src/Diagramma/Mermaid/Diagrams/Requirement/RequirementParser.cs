using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Requirement;

/// <summary>Pipeline entry for <c>requirementDiagram</c>.</summary>
internal sealed class RequirementParser : IDiagramParser, IConfiguredDiagram, ITextLayout, IPixelLayout {
    public static RequirementParser Instance { get; } = new();

    private RequirementParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "requirement",
        SvgSection = "requirement",
        EdgeLabels = ("requirementEdgeLabelColor", "requirementEdgeLabelBackground"),
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Requirements;

    string[] IDiagramParser.Headers => ["requirementDiagram"];
    string[] IDiagramParser.Keywords => ["requirement", "functionalRequirement", "interfaceRequirement", "performanceRequirement", "physicalRequirement", "designConstraint", "element", "text", "risk", "verifyMethod", "type", "docRef", "direction", "classDef", "class", "style"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("direction", ["TB", "BT", "LR", "RL"]), ("risk", ["low", "medium", "high"]), ("verifyMethod", ["analysis", "demonstration", "inspection", "test"])];

    /// <summary>
    /// Mermaid 13 detects any text that starts with <c>requirement</c> (diagram-requirement parser/detect.ts), then wants
    /// <c>requirementDiagram</c> and a line break.
    /// </summary>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("requirement", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        RequirementSyntaxParser.Parse(document);
    }

    bool ITextLayout.Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => RequirementLayout.Arrange(document, width, out scene);

    bool IPixelLayout.Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        RequirementLayout.Arrange(document, options, caption, out scene, out size);
}
