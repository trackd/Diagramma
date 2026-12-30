using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Mindmap;

/// <summary>Pipeline entry for <c>mindmap</c>.</summary>
internal sealed class MindmapParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static MindmapParser Instance { get; } = new();

    private MindmapParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Mindmap,
        ThemeSection = "mindmap",
        SvgSection = "mindmap",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    // Mermaid 13's detector: the text starts with `mindmap`. Its lexer's keyword ends in `\b`, so what is glued to it (`mindmap:`,
    // `mindmap-x`) is the root, and `mindmapx` is a syntax error.
    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Mindmap;

    string[] IDiagramParser.Headers => ["mindmap"];

    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("mindmap");

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        MindmapSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => MindmapLowering.Lower(document, width, null, out scene);

    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => MindmapLowering.Lower(document, width, caption, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        MindmapLowering.Lower(document, options, caption, out scene, out size);
}
