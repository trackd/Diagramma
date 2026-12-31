namespace Diagramma.Mermaid.Diagrams.Agentflow;

/// <summary>Agentflow's role shapes and its diagnosed rounded-task fallbacks.</summary>
internal static class AgentflowShapes {
    /// <summary>The names that are drawn as what they say, those of a role first.</summary>
    internal static readonly string[] Names = ["task", "tool", "input", "decision", "refdoc", "action", "subroutine", "subprocess", "subproc", "framed-rectangle", "lean-right",
        "diamond", "lin-doc", "lined-document", "hexagon", "hex", "rect", "round"];

    internal static string Resolve(string name) => name switch {
        "task" => "roundedRect",
        "tool" => "subroutine",
        "input" or "lean_right" => "lean-right",
        "decision" => "diamond",
        "refdoc" => "lin-doc",
        "action" => "hexagon",
        "round" => "rect",
        _ => name,
    };

    /// <summary>The other shape names Mermaid takes; agentflow draws none of them.</summary>
    internal static bool IsUndrawn(ReadOnlySpan<char> name) => name is "note" or "state" or "choice" or "composite" or "icon" or "anchor" or
        "bpmn-start" or "bpmn-intermediate" or "bpmn-boundary" or "bpmn-end" or "bpmn-gateway" or "bpmn-activity" or "bpmn-data" or "bpmn-data-store" or "bpmn-annotation";

    internal static void Normalize(MermaidDocument document, ref FlowchartNodeData node) {
        if (node.AgentflowConnector) {
            node.Shape = FlowchartNodeShape.Rounded;
            node.AgentflowRefdoc = false;
            return;
        }
        string name = Resolve(node.AgentflowShapeName ?? "square");
        node.Shape = name switch {
            "subroutine" or "subprocess" or "subproc" or "framed-rectangle" => FlowchartNodeShape.Subroutine,
            "lean-right" => FlowchartNodeShape.LeanRight,
            "diamond" => FlowchartNodeShape.Rhombus,
            "lin-doc" or "lined-document" => FlowchartNodeShape.Document,
            "hexagon" or "hex" => FlowchartNodeShape.Hexagon,
            _ => FlowchartNodeShape.Rounded,
        };
        node.AgentflowRefdoc = node.Shape == FlowchartNodeShape.Document;
        if (node.Shape != FlowchartNodeShape.Rounded || name is "square" or "squareRect" or "rect" or "roundedRect" || node.AgentflowCollapseOwner > 0)
            return;
        bool removed = name is "doc" or "stadium" or "terminal" or "circle" or "trapezoid" or "inv_trapezoid" or "inv-trapezoid" or
            "doublecircle" or "double-circle" or "typeDeclaration" or "procs" or "lean_left" or "lean-left" or "in-out" or
            "cylinder" or "ellipse" or "odd" or "tag-rect" or "tagged-rectangle" or "delay" or "half-rounded-rectangle" or
            "lin-rect" or "lined-rectangle" or "win-pane" or "window-pane" or "curv-trap" or "curved-trapezoid";
        string message = removed ? $"shape \"{name}\" was removed in v0.8.1, using \"roundedRect\"" : $"shape \"{name}\" is not supported, using \"roundedRect\"";
        document.Report(DiagnosticSeverity.Warning, node.AgentflowShapeSpan,
            removed ? DiagnosticCode.AgentflowShapeRemoved : DiagnosticCode.AgentflowShapeUnsupported, message.AsSpan(), default);
    }
}
