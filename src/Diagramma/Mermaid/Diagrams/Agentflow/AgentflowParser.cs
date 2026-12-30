using System.Numerics;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Agentflow;

/// <summary>Agentflow's initial pixel path, using the shared flow-family syntax and layout.</summary>
internal sealed class AgentflowParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    internal static AgentflowParser Instance { get; } = new();
    private AgentflowParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.Agentflow,
        EdgeLabels = ("agentflowEdgeLabelColor", "agentflowEdgeLabelBackground"),
        MarkdownSection = "agentflow",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.Agentflow;

    string[] IDiagramParser.Headers => ["agentflow", "agentflow-beta"];
    string[] IDiagramParser.Keywords => ["flow", "end", "direction", "classDef", "class", "style", "linkStyle", "click"];
    string[] IDiagramParser.Properties => ["shape", "label"];
    (string Word, string[] Values)[] IDiagramParser.Values => [("agentflow", [..FixFinder.Directions]), ("agentflow-beta", [..FixFinder.Directions]), ("direction", [..FixFinder.Directions]), ("shape", AgentflowShapes.Names)];

    public bool CanParse(ReadOnlySpan<char> header) {
        // The word ends at a blank, a `;`, a directive that is never closed or the end of the text.
        int word = 0;
        while (word < header.Length && header[word] != ';' && !JavaScriptWhitespace.IsSpace(header[word]) && !header[word..].StartsWith("%%{", StringComparison.Ordinal))
            word++;
        return header[..word] is "agentflow" or "agentflow-beta";
    }

    void IDiagramParser.Parse(MermaidDocument document) {
        AgentflowSyntaxParser.Parse(document);
        AgentflowSemantics.Resolve(document);
        int diagram = -1;
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind == SyntaxKind.AgentflowDiagram) {
                diagram = row;
                break;
            }
        }
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow syntax = ref document.Row(row);
            if (syntax.Kind == SyntaxKind.None) {
                ref FlowchartNodeData placeholder = ref document.Table<FlowchartNodeData>().Items[syntax.Payload];
                if (placeholder.AgentflowAlias == 0 && document.Text(placeholder.Id) is "connectors")
                    AgentflowSemantics.Warn(document, DiagnosticCode.AgentflowReservedId, placeholder.Id);
            }
            else if (syntax.Kind == SyntaxKind.FlowchartNode) {
                ref FlowchartNodeData node = ref document.Table<FlowchartNodeData>().Items[syntax.Payload];
                if (node.AgentflowGlobal && diagram >= 0)
                    document.Reparent(row, diagram);
                SourceSpan view = default;
                if (!node.AgentflowConnector) {
                    for (int child = syntax.FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                        if (document.Row(child).Kind == SyntaxKind.FlowchartNodeProperty &&
                            document.Table<FlowchartPairData>().Items[document.Row(child).Payload].Name(document) is "view")
                            view = document.Row(child).Span;
                    }
                    if (!view.IsEmpty)
                        AgentflowSemantics.Warn(document, DiagnosticCode.AgentflowViewIgnored, view);
                }
                AgentflowShapes.Normalize(document, ref node);
            }
            else if (syntax.Kind == SyntaxKind.FlowchartSubgraph && diagram >= 0 && document.Table<FlowchartNodeData>().Items[syntax.Payload].AgentflowGlobal)
                document.Reparent(row, diagram);
        }
        // Mermaid 13's flow parser warns CALLBACK_IGNORED once, at the first callback, with the flowchart's message; the others
        // are kept as related spans.
        foreach (Click click in document.Descendants<Click>()) {
            if (click.Action == ClickAction.Callback)
                AgentflowSemantics.Warn(document, DiagnosticCode.CallbackIgnored, click.Node.Span, CallbackWarnings.Flowchart);
        }
        AgentflowSemantics.ReportWarnings(document);
    }

    internal static FlowchartNodeShape? Shape(ReadOnlySpan<char> name) => name switch {
        "round" => FlowchartNodeShape.Rectangle,
        "task" => FlowchartNodeShape.Rounded,
        "tool" => FlowchartNodeShape.Subroutine,
        "input" => FlowchartNodeShape.LeanRight,
        "decision" => FlowchartNodeShape.Rhombus,
        "action" => FlowchartNodeShape.Hexagon,
        "refdoc" or "lin-doc" or "lined-document" => FlowchartNodeShape.Document,
        _ => null,
    };

    /// <summary>
    /// Mermaid 13's text output (diagram-agentflow's ascii.ts) lays the flow out in cells with the flowchart's engine and draws each
    /// shape through the shared text forms: here the flowchart's cell lowering, which agentflow's rows already are.
    /// </summary>
    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => Flowchart.FlowchartLowering.Lower(document, width, culture, now, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption,
        out PixelSceneBuilder scene, out Vector2 size) => FlowchartPixelLowering.Lower(document, options, caption, out scene, out size);
}
