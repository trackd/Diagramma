using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>
/// Agentflow is a dialect of the flowchart: its parser fills the flowchart data types (the <c>Agentflow*</c> fields of
/// <see cref="FlowchartNodeData"/> and <see cref="FlowchartEdgeData"/>), and the flowchart pixel path draws it with the
/// <c>Agentflow*</c> settings, label reader, paint and interactions in this folder. The flowchart side asks only which
/// family the parser profiles, so it names no type of the Agentflow folder.
/// </summary>
internal static class FlowchartDialect {
    /// <summary>Whether the document was read by the Agentflow parser.</summary>
    internal static bool IsAgentflow(MermaidDocument document) =>
        document.Parser is IConfiguredDiagram configured && configured.Profile(document).Family == DiagramFamily.Agentflow;
}
