using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Kanban;

/// <summary>Pipeline entry for <c>kanban</c>.</summary>
internal sealed class KanbanParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static KanbanParser Instance { get; } = new();

    private KanbanParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "kanban",
        SvgSection = "kanban",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Kanban;

    string[] IDiagramParser.Headers => ["kanban"];
    string[] IDiagramParser.Properties => ["assigned", "ticket", "priority", "label"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("priority", ["Very High", "High", "Low", "Very Low"])];

    /// <remarks>v12's <c>/^\s*kanban/</c>: case-sensitive and with no word boundary; the parser rejects <c>kanbanx</c>.</remarks>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("kanban", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        KanbanSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => KanbanLowering.Lower(document, width, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        KanbanLowering.Lower(document, options, caption, out scene, out size);
}
