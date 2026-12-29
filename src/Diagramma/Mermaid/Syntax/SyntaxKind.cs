using System.Diagnostics.CodeAnalysis;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Mermaid.Syntax;

/// <summary>
/// Every syntax node kind of every diagram type, grouped in blocks of 0x100 per type. Append within a block; never renumber.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public enum SyntaxKind : ushort {
    /// <summary>A none row.</summary>
    None = 0,
    /// <summary>A document row.</summary>
    Document = 1,

    // Shared by every type (0x0010-0x00FF): the preamble, and statements any diagram may contain
    /// <summary>A <see cref="FrontMatter"/> row.</summary>
    FrontMatter = 0x0010,
    /// <summary>A <see cref="FrontMatterEntry"/> row.</summary>
    FrontMatterEntry,
    /// <summary>A <see cref="Directive"/> row.</summary>
    Directive,
    /// <summary>A <see cref="AccessibleTitle"/> row.</summary>
    AccessibleTitle,
    /// <summary>A <see cref="AccessibleDescription"/> row.</summary>
    AccessibleDescription,
    /// <summary>A <see cref="Title"/> row.</summary>
    Title,
    /// <summary>A <see cref="StyleClassDefinition"/> row.</summary>
    StyleClassDefinition,
    /// <summary>A <see cref="StyleClassAssignment"/> row.</summary>
    StyleClassAssignment,
    /// <summary>A <see cref="StyleStatement"/> row.</summary>
    StyleStatement,
    /// <summary>A <see cref="StyleClassReference"/> row.</summary>
    StyleClassReference,
    /// <summary>A <see cref="StyleDeclaration"/> row.</summary>
    StyleDeclaration,
    /// <summary>A <see cref="LinkStyle"/> row.</summary>
    LinkStyle,
    /// <summary>A <see cref="LinkStyleTarget"/> row.</summary>
    LinkStyleTarget,
    /// <summary>A <see cref="Click"/> row.</summary>
    Click,
    /// <summary>A <see cref="Setting"/> row.</summary>
    Setting,
    /// <summary>An <see cref="EmbeddedDiagram"/> row.</summary>
    EmbeddedDiagram,

    // Flowchart (graph / flowchart)
    /// <summary>A <see cref="FlowchartDiagram"/> row.</summary>
    FlowchartDiagram = 0x0100,
    /// <summary>A <see cref="FlowchartNode"/> row.</summary>
    FlowchartNode,
    /// <summary>A <see cref="FlowchartSubgraph"/> row.</summary>
    FlowchartSubgraph,
    /// <summary>A <see cref="FlowchartEdge"/> row.</summary>
    FlowchartEdge,
    /// <summary>A <see cref="FlowchartNodeProperty"/> row.</summary>
    FlowchartNodeProperty,

    // Sequence (sequenceDiagram)
    /// <summary>A <see cref="SequenceDiagram"/> row.</summary>
    SequenceDiagram = 0x0200,
    /// <summary>A <see cref="SequenceParticipant"/> row.</summary>
    SequenceParticipant,
    /// <summary>A <see cref="SequenceBox"/> row.</summary>
    SequenceBox,
    /// <summary>A <see cref="SequenceMessage"/> row.</summary>
    SequenceMessage,
    /// <summary>A <see cref="SequenceActivation"/> row.</summary>
    SequenceActivation,
    /// <summary>A <see cref="SequenceDestroy"/> row.</summary>
    SequenceDestroy,
    /// <summary>A <see cref="SequenceNote"/> row.</summary>
    SequenceNote,
    /// <summary>A <see cref="SequenceBlock"/> row.</summary>
    SequenceBlock,
    /// <summary>A <see cref="SequenceBranch"/> row.</summary>
    SequenceBranch,
    /// <summary>A <see cref="SequenceAutonumber"/> row.</summary>
    SequenceAutonumber,

    // State (stateDiagram / stateDiagram-v2)
    /// <summary>A <see cref="StateDiagram"/> row.</summary>
    StateDiagram = 0x0300,
    /// <summary>A <see cref="StateNode"/> row.</summary>
    StateNode,
    /// <summary>A <see cref="StateComposite"/> row.</summary>
    StateComposite,
    /// <summary>A <see cref="StateRegion"/> row.</summary>
    StateRegion,
    /// <summary>A <see cref="StateTransition"/> row.</summary>
    StateTransition,
    /// <summary>A <see cref="StateDeclaration"/> row.</summary>
    StateDeclaration,
    /// <summary>A <see cref="StateDescription"/> row.</summary>
    StateDescription,
    /// <summary>A <see cref="StateNote"/> row.</summary>
    StateNote,
    /// <summary>A <see cref="StateDirection"/> row.</summary>
    StateDirection,

    // Class (classDiagram / classDiagram-v2)
    /// <summary>A <see cref="ClassDiagram"/> row.</summary>
    ClassDiagram = 0x0400,
    /// <summary>A <see cref="ClassNode"/> row.</summary>
    ClassNode,
    /// <summary>A <see cref="ClassDeclaration"/> row.</summary>
    ClassDeclaration,
    /// <summary>A <see cref="ClassMember"/> row.</summary>
    ClassMember,
    /// <summary>A <see cref="ClassAnnotation"/> row.</summary>
    ClassAnnotation,
    /// <summary>A <see cref="ClassRelation"/> row.</summary>
    ClassRelation,
    /// <summary>A <see cref="ClassNote"/> row.</summary>
    ClassNote,
    /// <summary>A <see cref="ClassNamespace"/> row.</summary>
    ClassNamespace,
    /// <summary>A <see cref="ClassDirection"/> row.</summary>
    ClassDirection,
    /// <summary>A <see cref="ClassReferenceStatement"/> row; a bare name does not declare a class.</summary>
    ClassReferenceStatement,

    // Entity relationship (erDiagram)
    /// <summary>A <see cref="EntityDiagram"/> row.</summary>
    EntityDiagram = 0x0500,
    /// <summary>A <see cref="EntityNode"/> row.</summary>
    EntityNode,
    /// <summary>A <see cref="EntityDeclaration"/> row.</summary>
    EntityDeclaration,
    /// <summary>A <see cref="EntityField"/> row.</summary>
    EntityField,
    /// <summary>A <see cref="EntityRelationship"/> row.</summary>
    EntityRelationship,
    /// <summary>A <see cref="EntityDirection"/> row.</summary>
    EntityDirection,
    /// <summary>An <see cref="EntitySubgraph"/> row.</summary>
    EntitySubgraph,

    // User journey (journey)
    /// <summary>A <see cref="JourneyDiagram"/> row.</summary>
    JourneyDiagram = 0x0600,
    /// <summary>A <see cref="JourneySection"/> row.</summary>
    JourneySection,
    /// <summary>A <see cref="JourneyTask"/> row.</summary>
    JourneyTask,
    /// <summary>A <see cref="JourneyActor"/> row.</summary>
    JourneyActor,

    // Timeline (timeline)
    /// <summary>A <see cref="TimelineDiagram"/> row.</summary>
    TimelineDiagram = 0x0700,
    /// <summary>A <see cref="TimelineSection"/> row.</summary>
    TimelineSection,
    /// <summary>A <see cref="TimelinePeriod"/> row.</summary>
    TimelinePeriod,
    /// <summary>A <see cref="TimelineEvent"/> row.</summary>
    TimelineEvent,

    // Packet (packet / packet-beta)
    /// <summary>A <see cref="PacketDiagram"/> row.</summary>
    PacketDiagram = 0x0800,
    /// <summary>A <see cref="PacketField"/> row.</summary>
    PacketField,

    // Pie (pie)
    /// <summary>A <see cref="PieDiagram"/> row.</summary>
    PieDiagram = 0x0900,
    /// <summary>A <see cref="PieSlice"/> row.</summary>
    PieSlice,

    // Quadrant (quadrantChart)
    /// <summary>A <see cref="QuadrantDiagram"/> row.</summary>
    QuadrantDiagram = 0x0A00,
    /// <summary>A <see cref="QuadrantAxis"/> row.</summary>
    QuadrantAxis,
    /// <summary>A <see cref="QuadrantLabel"/> row.</summary>
    QuadrantLabel,
    /// <summary>A <see cref="QuadrantPoint"/> row.</summary>
    QuadrantPoint,

    // Sankey (sankey-beta / sankey)
    /// <summary>A <see cref="SankeyDiagram"/> row.</summary>
    SankeyDiagram = 0x0B00,
    /// <summary>A <see cref="SankeyNode"/> row.</summary>
    SankeyNode,
    /// <summary>A <see cref="SankeyLink"/> row.</summary>
    SankeyLink,

    // Treemap (treemap-beta / treemap)
    /// <summary>A <see cref="TreemapDiagram"/> row.</summary>
    TreemapDiagram = 0x0C00,
    /// <summary>A <see cref="TreemapItem"/> row.</summary>
    TreemapItem,

    // Radar (radar-beta)
    /// <summary>A <see cref="RadarDiagram"/> row.</summary>
    RadarDiagram = 0x0D00,
    /// <summary>A <see cref="RadarAxis"/> row.</summary>
    RadarAxis,
    /// <summary>A <see cref="RadarCurve"/> row.</summary>
    RadarCurve,
    /// <summary>A <see cref="RadarValue"/> row.</summary>
    RadarValue,
    /// <summary>A <see cref="RadarOption"/> row.</summary>
    RadarOption,

    // Gantt (gantt)
    /// <summary>A <see cref="GanttDiagram"/> row.</summary>
    GanttDiagram = 0x0E00,
    /// <summary>A <see cref="GanttSection"/> row.</summary>
    GanttSection,
    /// <summary>A <see cref="GanttSetting"/> row.</summary>
    GanttSetting,
    /// <summary>A <see cref="GanttExclusion"/> row.</summary>
    GanttExclusion,
    /// <summary>A <see cref="GanttTask"/> row.</summary>
    GanttTask,
    /// <summary>A <see cref="GanttReference"/> row.</summary>
    GanttReference,

    // Cartesian (xychart / xychart-beta)
    /// <summary>A <see cref="CartesianDiagram"/> row.</summary>
    CartesianDiagram = 0x0F00,
    /// <summary>A <see cref="CartesianAxis"/> row.</summary>
    CartesianAxis,
    /// <summary>A <see cref="CartesianCategory"/> row.</summary>
    CartesianCategory,
    /// <summary>A <see cref="CartesianSeries"/> row.</summary>
    CartesianSeries,
    /// <summary>A <see cref="CartesianValue"/> row.</summary>
    CartesianValue,
    /// <summary>A <see cref="CartesianValueLabel"/> row.</summary>
    CartesianValueLabel,

    // Requirement (requirementDiagram)
    /// <summary>A <see cref="RequirementDiagram"/> row.</summary>
    RequirementDiagram = 0x1000,
    /// <summary>A <see cref="RequirementDirection"/> row.</summary>
    RequirementDirection,
    /// <summary>A <see cref="RequirementDefinition"/> row.</summary>
    RequirementDefinition,
    /// <summary>A <see cref="RequirementField"/> row.</summary>
    RequirementField,
    /// <summary>A <see cref="RequirementRelationship"/> row.</summary>
    RequirementRelationship,

    // Mindmap (mindmap)
    /// <summary>A <see cref="MindmapDiagram"/> row.</summary>
    MindmapDiagram = 0x1100,
    /// <summary>A <see cref="MindmapNode"/> row.</summary>
    MindmapNode,
    /// <summary>A <see cref="MindmapIcon"/> row.</summary>
    MindmapIcon,
    /// <summary>A <see cref="MindmapClass"/> row.</summary>
    MindmapClass,

    // Kanban (kanban)
    /// <summary>A <see cref="KanbanDiagram"/> row.</summary>
    KanbanDiagram = 0x1200,
    /// <summary>A <see cref="KanbanColumn"/> row.</summary>
    KanbanColumn,
    /// <summary>A <see cref="KanbanCard"/> row.</summary>
    KanbanCard,
    /// <summary>A <see cref="KanbanMetadata"/> row.</summary>
    KanbanMetadata,

    // Architecture (architecture-beta)
    /// <summary>A <see cref="ArchitectureDiagram"/> row.</summary>
    ArchitectureDiagram = 0x1300,
    /// <summary>A <see cref="ArchitectureGroup"/> row.</summary>
    ArchitectureGroup,
    /// <summary>A <see cref="ArchitectureService"/> row.</summary>
    ArchitectureService,
    /// <summary>A <see cref="ArchitectureJunction"/> row.</summary>
    ArchitectureJunction,
    /// <summary>A <see cref="ArchitectureEdge"/> row.</summary>
    ArchitectureEdge,

    // C4 (C4Context, C4Container, C4Component, C4Dynamic, C4Deployment)
    /// <summary>A <see cref="C4Diagram"/> row.</summary>
    C4Diagram = 0x1400,
    /// <summary>A <see cref="C4Element"/> row.</summary>
    C4Element,
    /// <summary>A <see cref="C4Boundary"/> row.</summary>
    C4Boundary,
    /// <summary>A <see cref="C4Relationship"/> row.</summary>
    C4Relationship,
    /// <summary>A <see cref="C4Style"/> row.</summary>
    C4Style,
    /// <summary>A <see cref="C4Argument"/> row.</summary>
    C4Argument,

    /// <summary>A <see cref="C4BetaDiagram"/> row.</summary>
    C4BetaDiagram = 0x1420,
    /// <summary>A <see cref="C4BetaElement"/> row.</summary>
    C4BetaElement,
    /// <summary>A <see cref="C4BetaRelation"/> row.</summary>
    C4BetaRelation,
    /// <summary>A <see cref="C4BetaTag"/> row.</summary>
    C4BetaTag,
    /// <summary>A <see cref="C4BetaStyle"/> row.</summary>
    C4BetaStyle,
    /// <summary>A <see cref="C4BetaStyleEntry"/> row.</summary>
    C4BetaStyleEntry,
    /// <summary>A <see cref="C4BetaDirection"/> row.</summary>
    C4BetaDirection,
    /// <summary>A <see cref="C4BetaLegend"/> row.</summary>
    C4BetaLegend,

    // Git (gitGraph)
    /// <summary>A <see cref="GitDiagram"/> row.</summary>
    GitDiagram = 0x1500,
    /// <summary>A <see cref="GitCommit"/> row.</summary>
    GitCommit,
    /// <summary>A <see cref="GitBranch"/> row.</summary>
    GitBranch,
    /// <summary>A <see cref="GitCheckout"/> row.</summary>
    GitCheckout,
    /// <summary>A <see cref="GitMerge"/> row.</summary>
    GitMerge,
    /// <summary>A <see cref="GitCherryPick"/> row.</summary>
    GitCherryPick,
    /// <summary>A <see cref="GitTag"/> row.</summary>
    GitTag,

    // Block (block-beta / block)
    /// <summary>A <see cref="BlockDiagram"/> row.</summary>
    BlockDiagram = 0x1600,
    /// <summary>A <see cref="BlockColumns"/> row.</summary>
    BlockColumns,
    /// <summary>A <see cref="BlockComposite"/> row.</summary>
    BlockComposite,
    /// <summary>A <see cref="BlockNode"/> row.</summary>
    BlockNode,
    /// <summary>A <see cref="BlockSpace"/> row.</summary>
    BlockSpace,
    /// <summary>A <see cref="BlockEdge"/> row.</summary>
    BlockEdge,
    /// <summary>A <see cref="BlockProperty"/> row.</summary>
    BlockProperty,
    /// <summary>A <see cref="BlockMention"/> row.</summary>
    BlockMention,

    // Tree view (treeView-beta)
    /// <summary>A <see cref="TreeViewDiagram"/> row.</summary>
    TreeViewDiagram = 0x1700,
    /// <summary>A <see cref="TreeViewNode"/> row.</summary>
    TreeViewNode,

    // Fishbone (ishikawa / ishikawa-beta)
    /// <summary>A <see cref="IshikawaDiagram"/> row.</summary>
    IshikawaDiagram = 0x1800,
    /// <summary>A <see cref="IshikawaNode"/> row.</summary>
    IshikawaNode,

    // Venn (venn-beta)
    /// <summary>A <see cref="VennDiagram"/> row.</summary>
    VennDiagram = 0x1900,
    /// <summary>A <see cref="VennArea"/> row.</summary>
    VennArea,
    /// <summary>A <see cref="VennMember"/> row.</summary>
    VennMember,
    /// <summary>A <see cref="VennText"/> row.</summary>
    VennText,
    /// <summary>A <see cref="VennStyle"/> row.</summary>
    VennStyle,

    // Cynefin (cynefin-beta)
    /// <summary>A <see cref="CynefinDiagram"/> row.</summary>
    CynefinDiagram = 0x1a00,
    /// <summary>A <see cref="CynefinDomain"/> row.</summary>
    CynefinDomain,
    /// <summary>A <see cref="CynefinItem"/> row.</summary>
    CynefinItem,
    /// <summary>A <see cref="CynefinTransition"/> row.</summary>
    CynefinTransition,

    // Railroad (railroad-beta, railroad-ebnf-beta, railroad-abnf-beta, railroad-peg-beta)
    /// <summary>A <see cref="RailroadDiagram"/> row.</summary>
    RailroadDiagram = 0x1b00,
    /// <summary>A <see cref="RailroadRule"/> row.</summary>
    RailroadRule,
    /// <summary>A <see cref="RailroadAlternative"/> row.</summary>
    RailroadAlternative,
    /// <summary>A <see cref="RailroadElement"/> row.</summary>
    RailroadElement,

    // Wardley (wardley-beta)
    /// <summary>A <see cref="WardleyDiagram"/> row.</summary>
    WardleyDiagram = 0x1c00,
    /// <summary>A <see cref="WardleySize"/> row.</summary>
    WardleySize,
    /// <summary>A <see cref="WardleyEvolution"/> row.</summary>
    WardleyEvolution,
    /// <summary>A <see cref="WardleyStage"/> row.</summary>
    WardleyStage,
    /// <summary>A <see cref="WardleyComponent"/> row.</summary>
    WardleyComponent,
    /// <summary>A <see cref="WardleyPipeline"/> row.</summary>
    WardleyPipeline,
    /// <summary>A <see cref="WardleyLink"/> row.</summary>
    WardleyLink,
    /// <summary>A <see cref="WardleyEvolve"/> row.</summary>
    WardleyEvolve,
    /// <summary>A <see cref="WardleyMark"/> row.</summary>
    WardleyMark,

    // Use case (usecase-beta)
    /// <summary>A <see cref="UsecaseDiagram"/> row.</summary>
    UsecaseDiagram = 0x1d00,
    /// <summary>A <see cref="UsecaseDirection"/> row.</summary>
    UsecaseDirection,
    /// <summary>A <see cref="UsecaseElement"/> row.</summary>
    UsecaseElement,
    /// <summary>A <see cref="UsecaseBoundary"/> row.</summary>
    UsecaseBoundary,
    /// <summary>A <see cref="UsecaseRelation"/> row.</summary>
    UsecaseRelation,
    /// <summary>A <see cref="UsecaseNote"/> row.</summary>
    UsecaseNote,
    /// <summary>A <see cref="UsecaseJson"/> row.</summary>
    UsecaseJson,
    /// <summary>A <see cref="UsecaseMetadata"/> row.</summary>
    UsecaseMetadata,
    /// <summary>A <see cref="UsecaseAssignment"/> row.</summary>
    UsecaseAssignment,

    // Info (info)
    /// <summary>An <see cref="InfoDiagram"/> row.</summary>
    InfoDiagram = 0x1e00,

    // Event modeling (eventmodeling)
    /// <summary>An <see cref="EventModelingDiagram"/> row.</summary>
    EventModelingDiagram = 0x1f00,
    /// <summary>An <see cref="EventModelingFrame"/> row.</summary>
    EventModelingFrame,
    /// <summary>An <see cref="EventModelingSource"/> row.</summary>
    EventModelingSource,
    /// <summary>An <see cref="EventModelingEntity"/> row.</summary>
    EventModelingEntity,
    /// <summary>An <see cref="EventModelingData"/> row.</summary>
    EventModelingData,
    /// <summary>An <see cref="EventModelingDataBlock"/> row.</summary>
    EventModelingDataBlock,
    /// <summary>An <see cref="EventModelingNote"/> row.</summary>
    EventModelingNote,
    /// <summary>An <see cref="EventModelingScenario"/> row.</summary>
    EventModelingScenario,
    /// <summary>An <see cref="EventModelingStep"/> row.</summary>
    EventModelingStep,

    // Agentflow (agentflow-beta)
    /// <summary>An <see cref="Diagrams.Agentflow.AgentflowDiagram"/> row; its children use the shared flow syntax handles.</summary>
    AgentflowDiagram = 0x2000,
    /// <summary>A source-spanned Agentflow <c>global ... end</c> block.</summary>
    AgentflowGlobal,

    // Structured data (json, json-beta)
    /// <summary>A <see cref="JsonDiagram"/> row.</summary>
    JsonDiagram = 0x2100,
    /// <summary>A <see cref="JsonDatum"/> row.</summary>
    JsonDatum,
    /// <summary>A <see cref="JsonMember"/> row.</summary>
    JsonMember,
    /// <summary>A <see cref="JsonStatement"/> row.</summary>
    JsonStatement,
    /// <summary>A <see cref="JsonKey"/> row.</summary>
    JsonKey,

    /// <summary>A ZenUML diagram.</summary>
    ZenUmlDiagram = 0x2200,
    /// <summary>A source-owned ZenUML participant declaration or mention.</summary>
    ZenUmlParticipant,
    /// <summary>A ZenUML participant group.</summary>
    ZenUmlGroup,
    /// <summary>A typed ZenUML statement.</summary>
    ZenUmlStatement,
    /// <summary>A section of a ZenUML fragment.</summary>
    ZenUmlSection,
    /// <summary>A participant named by a ZenUML reference.</summary>
    ZenUmlReference,
}

/// <summary>One row per syntax node: kind, span, tree links and an index into the kind's side table.</summary>
internal struct SyntaxRow {
    public SyntaxKind Kind;
    public ushort Flags;
    public SourceSpan Span;
    public int Parent;
    public int FirstChild;
    public int LastChild;
    public int NextSibling;
    public int Payload;
}
