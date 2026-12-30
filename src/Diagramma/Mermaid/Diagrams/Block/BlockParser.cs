using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Block;

/// <summary>Pipeline entry for <c>block-beta</c> and <c>block</c>.</summary>
internal sealed class BlockParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static BlockParser Instance { get; } = new();

    private BlockParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "block",
        SvgSection = "block",
        EdgeLabels = ("blockEdgeLabelColor", "blockEdgeLabelBackground"),
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Block;

    string[] IDiagramParser.Headers => ["block", "block-beta"];
    string[] IDiagramParser.Keywords => ["columns", "space", "block", "end", "classDef", "class", "style", "linkStyle"];

    public bool CanParse(ReadOnlySpan<char> header) {
        // Any JavaScript blank ends the word, a line separator included (`block\u2028a`).
        int word = 0;
        while (word < header.Length && !JavaScriptWhitespace.IsSpace(header[word]))
            word++;
        return header[..word] is "block" or "block-beta";
    }

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        int from = document.Diagnostics.Length;
        BlockSyntaxParser.Parse(document);
        // Mermaid 13 reports this type's diagnostics in source order (diagram-block parser.ts sorts them by start), so a
        // composite left open is reported at its opener before an error inside it.
        document.SortDiagnostics(from);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => BlockLowering.Lower(document, width, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        BlockLowering.Lower(document, options, caption, out scene, out size);
}
