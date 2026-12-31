using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Model;

/// <summary>The names the page knows the diagram types by.</summary>
internal static class DiagramTypes {
    /// <summary>The diagram of a document, or a default node when the source has none.</summary>
    public static SyntaxNode Diagram(MermaidDocument document) {
        foreach (SyntaxNode node in document.Root.Children()) {
            if (Name(node).Length > 0)
                return node;
        }
        return default;
    }

    public static string Name(SyntaxNode node) => node.IsDefault ? "" : node.Kind switch {
        SyntaxKind.FlowchartDiagram => node.As<FlowchartDiagram>().Keyword.StartsWith("swimlane", StringComparison.Ordinal) ? "swimlane" : "flowchart",
        SyntaxKind.SequenceDiagram => "sequence",
        SyntaxKind.ClassDiagram => "class",
        SyntaxKind.StateDiagram => "state",
        SyntaxKind.EntityDiagram => "er",
        SyntaxKind.GanttDiagram => "gantt",
        SyntaxKind.PieDiagram => "pie",
        SyntaxKind.CartesianDiagram => "xychart",
        SyntaxKind.AgentflowDiagram => "agentflow",
        SyntaxKind.ArchitectureDiagram => "architecture",
        SyntaxKind.BlockDiagram => "block",
        SyntaxKind.C4Diagram or SyntaxKind.C4BetaDiagram => "c4",
        SyntaxKind.CynefinDiagram => "cynefin",
        SyntaxKind.EventModelingDiagram => "eventmodeling",
        SyntaxKind.GitDiagram => "git",
        SyntaxKind.InfoDiagram => "info",
        SyntaxKind.IshikawaDiagram => "ishikawa",
        SyntaxKind.JourneyDiagram => "journey",
        SyntaxKind.JsonDiagram => "json",
        SyntaxKind.KanbanDiagram => "kanban",
        SyntaxKind.MindmapDiagram => "mindmap",
        SyntaxKind.PacketDiagram => "packet",
        SyntaxKind.QuadrantDiagram => "quadrant",
        SyntaxKind.RadarDiagram => "radar",
        SyntaxKind.RailroadDiagram => "railroad",
        SyntaxKind.RequirementDiagram => "requirement",
        SyntaxKind.SankeyDiagram => "sankey",
        SyntaxKind.TimelineDiagram => "timeline",
        SyntaxKind.TreeViewDiagram => "treeview",
        SyntaxKind.TreemapDiagram => "treemap",
        SyntaxKind.UsecaseDiagram => "usecase",
        SyntaxKind.VennDiagram => "venn",
        SyntaxKind.WardleyDiagram => "wardley",
        SyntaxKind.ZenUmlDiagram => "zenuml",
        _ => "",
    };
}
