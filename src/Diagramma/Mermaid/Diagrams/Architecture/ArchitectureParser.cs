using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Architecture;

/// <summary>Pipeline entry for <c>architecture</c> and <c>architecture-beta</c>.</summary>
internal sealed class ArchitectureParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static ArchitectureParser Instance { get; } = new();

    private ArchitectureParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Architecture,
        ThemeSection = "architecture",
        SvgSection = "architecture",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Architecture;

    string[] IDiagramParser.Headers => ["architecture", "architecture-beta"];
    string[] IDiagramParser.Keywords => ["service", "group", "junction", "align"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("icon", ["cloud", "database", "disk", "internet", "server"])];

    public bool CanParse(ReadOnlySpan<char> header) => ArchitectureSyntaxParser.IsHeader(header);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        int from = document.Diagnostics.Length;
        ArchitectureSyntaxParser.Parse(document);
        // Mermaid 13 reports this type's diagnostics in source order.
        document.SortDiagnostics(from);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => ArchitectureLowering.Lower(document, width, out scene);

    // Mermaid 13's text draws no title, the front matter's included.
    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => ArchitectureLowering.Lower(document, width, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        ArchitectureLowering.Lower(document, options, caption, out scene, out size);
}
