using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Packet;

/// <summary>Pipeline entry for <c>packet</c> and <c>packet-beta</c>.</summary>
internal sealed class PacketParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static PacketParser Instance { get; } = new();

    private PacketParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "packet",
        SvgSection = "packet",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Packet;

    string[] IDiagramParser.Headers => ["packet", "packet-beta"];

    /// <remarks>Mermaid 13 detects packet by prefix (<c>/^\s*packet(-beta)?/</c>); the parser then checks the keyword's boundary.</remarks>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("packet", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        PacketSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => PacketLowering.Lower(document, width, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        PacketLowering.Lower(document, options, caption, out scene, out size);
}
