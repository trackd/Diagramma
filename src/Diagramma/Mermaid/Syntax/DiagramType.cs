namespace Diagramma.Mermaid.Syntax;

/// <summary>A type of diagram, as <see cref="MermaidDocument.Type"/> tells it from the first line.</summary>
public enum DiagramType : byte {
    /// <summary><c>flowchart</c> or <c>graph</c>.</summary>
    Flowchart,
    /// <summary><c>swimlane-beta</c>.</summary>
    Swimlane,
    /// <summary><c>sequenceDiagram</c>.</summary>
    Sequence,
    /// <summary><c>classDiagram</c>.</summary>
    Class,
    /// <summary><c>stateDiagram</c>.</summary>
    State,
    /// <summary><c>erDiagram</c>.</summary>
    Entity,
    /// <summary><c>gantt</c>.</summary>
    Gantt,
    /// <summary><c>pie</c>.</summary>
    Pie,
    /// <summary><c>xychart</c>.</summary>
    XyChart,
    /// <summary><c>quadrantChart</c>.</summary>
    Quadrant,
    /// <summary><c>radar-beta</c>.</summary>
    Radar,
    /// <summary><c>sankey</c>.</summary>
    Sankey,
    /// <summary><c>treemap</c>.</summary>
    Treemap,
    /// <summary><c>timeline</c>.</summary>
    Timeline,
    /// <summary><c>journey</c>.</summary>
    Journey,
    /// <summary><c>kanban</c>.</summary>
    Kanban,
    /// <summary><c>mindmap</c>.</summary>
    Mindmap,
    /// <summary><c>gitGraph</c>.</summary>
    Git,
    /// <summary><c>requirementDiagram</c>.</summary>
    Requirement,
    /// <summary><c>architecture-beta</c>.</summary>
    Architecture,
    /// <summary><c>block</c>.</summary>
    Block,
    /// <summary><c>C4Context</c> and the other C4 types, or <c>c4-beta</c>.</summary>
    C4,
    /// <summary><c>packet</c>.</summary>
    Packet,
    /// <summary><c>info</c>.</summary>
    Info,
    /// <summary><c>agentflow</c>.</summary>
    Agentflow,
    /// <summary><c>cynefin</c>.</summary>
    Cynefin,
    /// <summary><c>eventmodeling</c>.</summary>
    EventModeling,
    /// <summary><c>ishikawa</c>.</summary>
    Ishikawa,
    /// <summary><c>json</c> or <c>yaml</c>.</summary>
    Json,
    /// <summary><c>railroad-beta</c> and its other notations.</summary>
    Railroad,
    /// <summary><c>treeView-beta</c>.</summary>
    TreeView,
    /// <summary><c>usecase-beta</c>.</summary>
    Usecase,
    /// <summary><c>venn-beta</c>.</summary>
    Venn,
    /// <summary><c>wardley-beta</c>.</summary>
    Wardley,
    /// <summary><c>zenuml</c>.</summary>
    ZenUml,
}
