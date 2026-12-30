using Diagramma.Imaging;
using D = Diagramma.Mermaid.Diagrams;

namespace Diagramma.Mermaid.Parsing.Styles;

/// <summary>
/// The class names Mermaid 13 keeps on a diagram's SVG (v13/docs/MIGRATION.md, "CSS targeting the SVG" and each type's SVG
/// structure): the root's <c>mermaid mermaid-&lt;type&gt;</c> and, for the types whose part classes it lists, the class of a
/// node, group, edge and note. <see cref="Imaging.SvgOptions.CssVariables"/> writes them, on the root and on the part regions.
/// </summary>
internal sealed class SvgClassNames {
    private SvgClassNames(string root, string? node = null, string? group = null, string? edge = null, string? note = null,
        SvgPalettes palettes = SvgPalettes.None, SvgAstScheme? ast = null) =>
        (Root, Node, Group, Edge, Note, Palettes, Ast) = (root, node, group, edge, note, palettes, ast ?? s_ast);

    /// <summary>The root <c>&lt;svg&gt;</c>'s classes.</summary>
    internal string Root { get; }
    internal string? Node { get; }
    internal string? Group { get; }
    internal string? Edge { get; }
    internal string? Note { get; }

    /// <summary>The theme's palettes the type draws with, whose colours are written as their variables.</summary>
    internal SvgPalettes Palettes { get; }

    /// <summary>How the type names its parts in <c>data-ast</c>.</summary>
    internal SvgAstScheme Ast { get; }

    /// <summary>The <c>data-ast</c> ids of one drawing's parts, where its layout was asked for them (<see cref="Layout.PixelLayoutOptions.DataAst"/>).</summary>
    internal string?[]? AstIds { get; private init; }

    /// <summary>These, for the one drawing whose parts have <paramref name="ids"/>.</summary>
    internal SvgClassNames With(string?[] ids) => new(Root, Node, Group, Edge, Note, Palettes, Ast) { AstIds = ids };

    /// <summary>Whether any part kind has a class, so the part regions are written to carry it.</summary>
    internal bool HasParts => Node is not null || Group is not null || Edge is not null || Note is not null;

    /// <summary>The class of a part of <paramref name="kind"/>, or null.</summary>
    internal string? Of(Rendering.ScenePartKind kind) => kind switch {
        Rendering.ScenePartKind.Node => Node,
        Rendering.ScenePartKind.Group => Group,
        Rendering.ScenePartKind.Edge => Edge,
        _ => Note,
    };

    // Mermaid's shared ids: `n:A`, `s:one`, `e:A>B`.
    private static readonly SvgAstScheme s_ast = new();

    // Part classes: flowchart's `node`, `cluster`, `edge flowchart-link`; state's `statediagram-state`,
    // `statediagram-cluster`, `transition`, `statediagram-note`; class's `relation` edge; ER's `relationshipLine`; sequence's
    // `actor` and `note`; mindmap's `mindmap-node`.
    private static readonly SvgClassNames s_flowchart = new("mermaid mermaid-flowchart", "node", "cluster", "edge flowchart-link");
    private static readonly SvgClassNames s_state = new("mermaid mermaid-state statediagram", "node statediagram-state", "statediagram-cluster", "transition", "statediagram-note");
    private static readonly SvgClassNames s_class = new("mermaid mermaid-class", "node", "cluster", "edge relation");
    private static readonly SvgClassNames s_entity = new("mermaid mermaid-er erDiagram", "node", "cluster", "relationshipLine");
    private static readonly SvgClassNames s_sequence = new("mermaid mermaid-sequence", "actor", note: "note", ast: new(Node: "p:", Edge: "m:"));
    private static readonly SvgClassNames s_mindmap = new("mermaid mermaid-mindmap", "mindmap-node", palettes: SvgPalettes.Scale, ast: new(Edge: null));
    private static readonly SvgClassNames s_agentflow = new("mermaid mermaid-agentflow");
    private static readonly SvgClassNames s_architecture = new("mermaid mermaid-architecture", ast: new(Node: "service:", Group: "group:", Edge: "edge:", Join: "->", AgainEdge: '@', Escaped: ""));
    private static readonly SvgClassNames s_block = new("mermaid mermaid-block", ast: new(Node: "block:", Group: "block:", Edge: "edge:", Join: "->", AgainEdge: '@'));
    private static readonly SvgClassNames s_c4 = new("mermaid mermaid-c4", ast: new(Node: "element:", Group: "boundary:", Edge: "rel:", Join: "->", AgainEdge: '@'));
    private static readonly SvgClassNames s_cynefin = new("mermaid mermaid-cynefin", ast: new(Group: "d:", Edge: "t:"));
    private static readonly SvgClassNames s_eventModeling = new("mermaid mermaid-eventmodeling", ast: new(Node: "frame:", Edge: "relation:", Join: "->", AgainEdge: '@', Escaped: ""));
    private static readonly SvgClassNames s_gantt = new("mermaid mermaid-gantt", ast: new(Node: "t:"));
    private static readonly SvgClassNames s_git = new("mermaid mermaid-gitGraph", palettes: SvgPalettes.Git, ast: new(Node: "c:", Group: "b:", Edge: null));
    private static readonly SvgClassNames s_info = new("mermaid mermaid-info", ast: new(Node: ""));
    private static readonly SvgClassNames s_ishikawa = new("mermaid mermaid-ishikawa", palettes: SvgPalettes.Scale, ast: new(Node: null));
    private static readonly SvgClassNames s_journey = new("mermaid mermaid-journey", palettes: SvgPalettes.Scale);
    private static readonly SvgClassNames s_json = new("mermaid mermaid-json", ast: new(Path: '.'));
    private static readonly SvgClassNames s_kanban = new("mermaid mermaid-kanban", palettes: SvgPalettes.Scale, ast: new(Group: "n:"));
    private static readonly SvgClassNames s_packet = new("mermaid mermaid-packet");
    private static readonly SvgClassNames s_pie = new("mermaid mermaid-pie", palettes: SvgPalettes.Pie, ast: new(Node: "slice:"));
    private static readonly SvgClassNames s_quadrant = new("mermaid mermaid-quadrant", ast: new(Node: "pt:"));
    private static readonly SvgClassNames s_radar = new("mermaid mermaid-radar", palettes: SvgPalettes.Scale, ast: new(Node: null, Group: "axis:", Escaped: ""));
    private static readonly SvgClassNames s_railroad = new("mermaid mermaid-railroad railroad-diagram", ast: new(Node: null, Group: "rule:", Escaped: ""));
    private static readonly SvgClassNames s_requirement = new("mermaid mermaid-requirement requirementDiagram", ast: new(Node: "requirement:", Edge: "relation:", Join: "->", AgainEdge: '@'));
    private static readonly SvgClassNames s_sankey = new("mermaid mermaid-sankey", palettes: SvgPalettes.Scale, ast: new(Node: "node:", Edge: "link:", Join: "->", AgainEdge: '@'));
    private static readonly SvgClassNames s_timeline = new("mermaid mermaid-timeline", palettes: SvgPalettes.Scale);
    private static readonly SvgClassNames s_treeView = new("mermaid mermaid-treeView", ast: new(Node: "node:", Group: "node:", Escaped: "%/@", Path: '/'));
    private static readonly SvgClassNames s_treemap = new("mermaid mermaid-treemap", palettes: SvgPalettes.Scale, ast: new(Node: "node:", Group: "node:", Escaped: "%/@", Path: '/'));
    private static readonly SvgClassNames s_usecase = new("mermaid mermaid-usecase", ast: new(Node: "usecase:", Group: "boundary:", Edge: "rel:", Join: "->", AgainEdge: '@'));
    private static readonly SvgClassNames s_venn = new("mermaid mermaid-venn", palettes: SvgPalettes.Scale, ast: new(Node: "text:", Group: "set:", Escaped: "%>@#+"));
    private static readonly SvgClassNames s_wardley = new("mermaid mermaid-wardley", ast: new(Node: "node:", Group: "node:", Edge: "link:", Join: "->", AgainEdge: '@'));
    private static readonly SvgClassNames s_xychart = new("mermaid mermaid-xychart", ast: new(Node: null));
    private static readonly SvgClassNames s_zenUml = new("mermaid mermaid-zenuml", ast: new(Node: "p:", Edge: "m:", Note: null));

    /// <summary>The class names of the diagram type <paramref name="parser"/> reads, or null for one this table does not know.</summary>
    internal static SvgClassNames? Of(IDiagramParser? parser) => parser switch {
        D.Flowchart.FlowchartParser => s_flowchart,
        D.State.StateParser => s_state,
        D.Class.ClassParser => s_class,
        D.Entity.EntityParser => s_entity,
        D.Sequence.SequenceParser => s_sequence,
        D.Mindmap.MindmapParser => s_mindmap,
        D.Agentflow.AgentflowParser => s_agentflow,
        D.Architecture.ArchitectureParser => s_architecture,
        D.Block.BlockParser => s_block,
        D.C4.C4Parser => s_c4,
        D.Cynefin.CynefinParser => s_cynefin,
        D.EventModeling.EventModelingParser => s_eventModeling,
        D.Gantt.GanttParser => s_gantt,
        D.Git.GitParser => s_git,
        D.Info.InfoParser => s_info,
        D.Ishikawa.IshikawaParser => s_ishikawa,
        D.Journey.JourneyParser => s_journey,
        D.Json.JsonParser => s_json,
        D.Kanban.KanbanParser => s_kanban,
        D.Packet.PacketParser => s_packet,
        D.Pie.PieParser => s_pie,
        D.Quadrant.QuadrantParser => s_quadrant,
        D.Radar.RadarParser => s_radar,
        D.Railroad.RailroadParser => s_railroad,
        D.Requirement.RequirementParser => s_requirement,
        D.Sankey.SankeyParser => s_sankey,
        D.Timeline.TimelineParser => s_timeline,
        D.TreeView.TreeViewParser => s_treeView,
        D.Treemap.TreemapParser => s_treemap,
        D.Usecase.UsecaseParser => s_usecase,
        D.Venn.VennParser => s_venn,
        D.Wardley.WardleyParser => s_wardley,
        D.Cartesian.CartesianParser => s_xychart,
        D.ZenUml.ZenUmlParser => s_zenUml,
        _ => null,
    };
}

/// <summary>The theme palettes a diagram type draws with (<c>pie1</c>…, <c>git0</c>…, <c>cScale0</c>…).</summary>
[Flags]
internal enum SvgPalettes : byte { None = 0, Pie = 1, Git = 2, Scale = 4 }
