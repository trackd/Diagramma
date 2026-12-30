using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.TreeView;

/// <summary>Pipeline entry for <c>treeView-beta</c>: pixels, and Mermaid 13's text outline (<see cref="TreeViewCells"/>).</summary>
internal sealed class TreeViewParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static TreeViewParser Instance { get; } = new();

    private TreeViewParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.TreeView,
        ThemeSection = "treeView",
        SvgSection = "treeView",
        ThemeOption = static name => TreeViewAppearance.Parse(name) != TreeViewAppearance.Role.None,
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.TreeView;

    string[] IDiagramParser.Headers => ["treeView", "treeView-beta"];
    string[] IDiagramParser.Keywords => ["title"];

    public bool CanParse(ReadOnlySpan<char> header) => TreeViewSyntaxParser.IsHeader(header);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        int from = document.Diagnostics.Length;
        TreeViewSyntaxParser.Parse(document);
        // Mermaid 13 reports this type's diagnostics in source order.
        document.SortDiagnostics(from);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => TreeViewCells.Lower(document, out scene);

    /// <summary>Mermaid 13 draws no tree view title (D484), in text as in the SVG.</summary>
    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => TreeViewCells.Lower(document, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        TreeViewLowering.Lower(document, options, caption, out scene, out size);
}
