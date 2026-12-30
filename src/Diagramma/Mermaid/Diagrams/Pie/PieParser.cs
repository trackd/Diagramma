using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Pie;

/// <summary>Pipeline entry for <c>pie</c>.</summary>
internal sealed class PieParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static PieParser Instance { get; } = new();

    private PieParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "pie",
        SvgSection = "pie",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.PieChart;

    string[] IDiagramParser.Headers => ["pie"];
    string[] IDiagramParser.Keywords => ["title", "showData"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("pie", ["showData", "title"])];

    /// <remarks>Mermaid 13 detects pie by prefix (<c>/^\s*pie/</c>); the parser then checks the keyword's boundary.</remarks>
    public bool CanParse(ReadOnlySpan<char> header) => header.StartsWith("pie", StringComparison.Ordinal);

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        PieSyntaxParser.Parse(document);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => PieLowering.Lower(document, width, culture, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        PieLowering.Lower(document, options, caption, out scene, out size);
}
