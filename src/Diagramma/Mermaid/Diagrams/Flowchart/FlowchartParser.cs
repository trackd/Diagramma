using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>Pipeline entry for <c>graph</c>, <c>flowchart</c> and <c>swimlane</c> (or <c>swimlane-beta</c>) diagrams, which are written the same way.</summary>
internal sealed class FlowchartParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static FlowchartParser Instance { get; } = new();

    private FlowchartParser() { }

    private static readonly DiagramProfile FlowchartProfile = new() {
        Family = DiagramFamily.Flowchart,
        ThemeSection = "flowchart",
        InitSection = "flowchart",
        EdgeLabels = ("flowchartEdgeLabelColor", "flowchartEdgeLabelBackground"),
        MarkdownScope = ConfigurationNumbers.Key.FlowchartMarkdownAlwaysOn,
    };

    private static readonly DiagramProfile SwimlaneProfile = new() {
        Family = DiagramFamily.Flowchart,
        ThemeSection = "swimlane",
        ThemeChainSection = "flowchart",
        InitSection = "flowchart",
        EdgeLabels = ("flowchartEdgeLabelColor", "flowchartEdgeLabelBackground"),
        MarkdownScope = ConfigurationNumbers.Key.FlowchartMarkdownAlwaysOn,
    };

    /// <summary>A swimlane reads its theme from the <c>swimlane</c> section; both read the rest from <c>flowchart</c>.</summary>
    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) {
        foreach (var header in document.Root.Children<FlowchartDiagram>())
            return IsSwimlane(document.Text(header.KeywordSpan)) ? SwimlaneProfile : FlowchartProfile;
        return FlowchartProfile;
    }

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Flowchart;

    string[] IDiagramParser.Headers => ["flowchart", "graph", "swimlane", "swimlane-beta", "flowchart-elk"];
    string[] IDiagramParser.Keywords => ["subgraph", "end", "direction", "classDef", "class", "style", "linkStyle", "click"];
    string[] IDiagramParser.Properties => ["shape", "label", "icon", "form", "pos", "img", "w", "h", "constraint", "class", "style", "animate", "animation", "curve"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("flowchart", [..FixFinder.Directions]), ("graph", [..FixFinder.Directions]), ("swimlane", [..FixFinder.Directions]), ("swimlane-beta", [..FixFinder.Directions]), ("flowchart-elk", [..FixFinder.Directions]), ("direction", [..FixFinder.Directions]), ("shape", [..FlowchartSyntaxParser.ShapeNameList]), ("form", ["square", "circle", "rounded"]), ("pos", ["t", "b"]), ("constraint", ["on", "off"]), ("animate", ["true", "false"]), ("animation", ["fast", "slow"]), ("curve", [..ThemeReader.CurveNames])];

    public bool CanParse(ReadOnlySpan<char> header) {
        // The word ends at any blank, U+2028 and U+2029 included.
        int word = 0;
        while (word < header.Length && header[word] != ';' && !JavaScriptWhitespace.IsSpace(header[word]))
            word++;
        return IsKeyword(header[..word]);
    }

    /// <summary>A flowchart-family header keyword; Mermaid 13 accepts swimlanes with or without "-beta".</summary>
    internal static bool IsKeyword(ReadOnlySpan<char> keyword) => keyword is "graph" or "flowchart" or "flowchart-elk" || IsSwimlane(keyword);

    /// <summary>A swimlane header keyword: <c>swimlane</c> or <c>swimlane-beta</c>.</summary>
    internal static bool IsSwimlane(ReadOnlySpan<char> keyword) => keyword is "swimlane" or "swimlane-beta";

    void IDiagramParser.Parse(MermaidDocument document) {
        ArgumentNullException.ThrowIfNull(document);
        FlowchartSyntaxParser.Parse(document);
        CallbackWarnings.Report(document, CallbackWarnings.Flowchart);
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => FlowchartLowering.Lower(document, width, culture, now, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        FlowchartPixelLowering.Lower(document, options, caption, out scene, out size);
}

/// <summary>Open-subgraph stack entry, kept as a side table so it is pooled with the document.</summary>
internal struct FlowchartScope {
    public int Row;
    /// <summary>The subgraph was declared before: its title and direction stay.</summary>
    public bool Reopened;
}
