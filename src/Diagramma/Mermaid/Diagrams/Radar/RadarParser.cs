using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Radar;

/// <summary>Pipeline entry for <c>radar-beta</c>.</summary>
internal sealed class RadarParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, ICaptionedSceneLowering, IPixelLowering {
    public static RadarParser Instance { get; } = new();

    private RadarParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        ThemeSection = "radar",
        SvgSection = "radar",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Radar;

    string[] IDiagramParser.Headers => ["radar", "radar-beta"];
    string[] IDiagramParser.Keywords => ["title", "axis", "curve", "max", "min", "ticks", "graticule", "showLegend"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("graticule", ["circle", "polygon"]), ("showLegend", ["true", "false"])];

    /// <summary><c>radar-beta</c> or <c>radar</c>, then a blank, a colon or a comment (Mermaid 13 lexes the keyword on its own), or nothing.</summary>
    public bool CanParse(ReadOnlySpan<char> header) {
        int length = header.StartsWith("radar-beta") ? 10 : header.StartsWith("radar") ? 5 : 0;
        if (length == 0)
            return false;
        ReadOnlySpan<char> rest = header[length..];
        // Mermaid detects the keyword before any JavaScript blank, U+2028 included; its lexer then reports what it does not skip.
        return rest.IsEmpty || rest[0] == ':' || Text.JavaScriptWhitespace.IsSpace(rest[0]) || rest.StartsWith("%%");
    }

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        int from = document.Diagnostics.Length;
        RadarSyntaxParser.Parse(document);
        // Mermaid 13 reports this type's diagnostics in source order.
        document.SortDiagnostics(from);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => RadarLowering.Lower(document, width, null, culture, out scene);

    bool ICaptionedSceneLowering.Lower(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene) => RadarLowering.Lower(document, width, caption, culture, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        RadarLowering.Lower(document, options, caption, out scene, out size);
}
