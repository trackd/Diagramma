using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Git;

/// <summary>Pipeline entry for <c>gitGraph</c>.</summary>
internal sealed class GitParser : IDiagramParser, IConfiguredDiagram, ITextLayout, ICaptionedTextLayout, IPixelLayout {
    public static GitParser Instance { get; } = new();

    private GitParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "gitGraph",
        SvgSection = "gitGraph",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.GitGraph;

    string[] IDiagramParser.Headers => ["gitGraph"];
    string[] IDiagramParser.Keywords => ["commit", "branch", "merge", "checkout", "switch", "cherry-pick"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("gitGraph", ["LR:", "TB:", "BT:"]), ("type", ["NORMAL", "REVERSE", "HIGHLIGHT"])];

    public bool CanParse(ReadOnlySpan<char> header) => GitSyntaxParser.IsHeader(header);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        int from = document.Diagnostics.Length;
        GitSyntaxParser.Parse(document);
        // Mermaid 13 reports this type's diagnostics in source order.
        document.SortDiagnostics(from);
    }

    bool ITextLayout.Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => GitLayout.Arrange(document, width, out scene);

    bool ICaptionedTextLayout.Arrange(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => GitLayout.Arrange(document, width, caption, out scene);

    bool IPixelLayout.Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        GitLayout.Arrange(document, options, caption, out scene, out size);
}
