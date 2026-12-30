using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Git;

/// <summary>Pipeline entry for <c>gitGraph</c>.</summary>
internal sealed class GitParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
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

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => GitLowering.Lower(document, width, out scene);

    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => GitLowering.Lower(document, width, caption, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        GitLowering.Lower(document, options, caption, out scene, out size);
}
