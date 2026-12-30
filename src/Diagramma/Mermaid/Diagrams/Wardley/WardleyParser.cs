using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Wardley;

/// <summary>Pipeline entry for <c>wardley-beta</c>: the map in pixels, a plot with a numbered key as text.</summary>
internal sealed class WardleyParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static WardleyParser Instance { get; } = new();

    private WardleyParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "wardley-beta",
        SvgSection = "wardley-beta",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Wardley;

    string[] IDiagramParser.Headers => ["wardley", "wardley-beta"];
    string[] IDiagramParser.Keywords => ["title", "size", "evolution", "anchor", "component", "market", "note", "annotation", "annotations", "evolve", "pipeline", "accelerator", "deaccelerator"];

    public bool CanParse(ReadOnlySpan<char> header) => WardleySyntaxParser.IsHeader(header);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        int from = document.Diagnostics.Length;
        WardleySyntaxParser.Parse(document);
        // Mermaid 13 reports this type's diagnostics in source order.
        document.SortDiagnostics(from);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => WardleyKey.Lower(document, width, null, out scene);

    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => WardleyKey.Lower(document, width, caption, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        WardleyLowering.Lower(document, options, caption, out scene, out size);
}
