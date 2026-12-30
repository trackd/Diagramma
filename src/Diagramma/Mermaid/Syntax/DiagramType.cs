namespace Diagramma.Mermaid.Syntax;

/// <summary>
/// A type of diagram, as <see cref="MermaidDocument.Type"/> tells it from the first line. It has the name of the call that starts one in
/// code, such as <see cref="MermaidDiagram.PieChart"/>; <see cref="MermaidNames.GetKeywords"/> gives the words Mermaid has for it.
/// </summary>
/// <example><code>
/// SecurityProfile mine = SecurityProfile.Strict with { AllowedTypes = [DiagramType.Flowchart, DiagramType.Sequence] };
///
/// try {
///     MermaidDiagram.Arrange("pie\n\"open\" : 2", new PixelLayoutOptions { Security = mine });
/// }
/// catch (MermaidException error) {
///     Console.WriteLine($"{error.Code}: {error.ShortMessage}");
/// }
/// </code></example>
public enum DiagramType : byte {
    /// <summary><c>flowchart</c> or <c>graph</c>.</summary>
    Flowchart,
    /// <summary><c>swimlane-beta</c>.</summary>
    Swimlane,
    /// <summary><c>sequenceDiagram</c>.</summary>
    Sequence,
    /// <summary><c>classDiagram</c>.</summary>
    ClassDiagram,
    /// <summary><c>stateDiagram</c>.</summary>
    StateDiagram,
    /// <summary><c>erDiagram</c>.</summary>
    EntityDiagram,
    /// <summary><c>gantt</c>.</summary>
    Gantt,
    /// <summary><c>pie</c>.</summary>
    PieChart,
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
    GitGraph,
    /// <summary><c>requirementDiagram</c>.</summary>
    Requirements,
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
    UseCase,
    /// <summary><c>venn-beta</c>.</summary>
    Venn,
    /// <summary><c>wardley-beta</c>.</summary>
    Wardley,
    /// <summary><c>zenuml</c>.</summary>
    ZenUml,
}
