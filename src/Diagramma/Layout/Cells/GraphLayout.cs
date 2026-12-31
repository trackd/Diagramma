using System.Diagnostics;
using System.Runtime.InteropServices;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using Canvas = Diagramma.Rendering.Cells.CellCanvas;

namespace Diagramma.Layout.Cells;

internal static partial class GraphLayout {
    internal sealed class Node(string id) {
        internal readonly string Id = id;
        internal SourceSpan? SourceSpan;
        internal string Label = id;
        internal ShapeKind Shape = ShapeKind.Rectangle;
        internal int Rank;
        internal int X;
        internal int Y;
        internal int Parent = -1;
        internal int HeaderLines;
        /// <summary>The source lines <see cref="HeaderLines"/> held before the first cell layout wrapped them, or -1 before it.</summary>
        internal short HeaderSource = -1;
        /// <summary>
        /// A class box's source lines above its methods compartment, the header's and the attributes' (an empty compartment's blank line
        /// too), or 0 when it has no rule above its methods; Mermaid 13 draws both compartments (<c>measureBox</c> in diagram-class's
        /// layout/box.ts). <see cref="MethodLines"/> is where the methods start in <see cref="Lines"/> once they are wrapped.
        /// </summary>
        internal ushort MethodSource, MethodLines;
        /// <summary>The cell width a label wraps at, as Mermaid 13's text output does; 0 for the layout's own.</summary>
        internal short WrapWidth;
        // Null for the default one, which every node of a drawing without styles has.
        private StrongBox<SceneStyle>? _style;
        internal SceneStyle Style {
            get => _style is { } own ? own.Value : default;
            set {
                if (_style is { } own)
                    own.Value = value;
                else if (value != default)
                    _style = new(value);
            }
        }
        private List<string>? _lines;
        /// <summary>Wrapped cell text; pixel layout does not need this storage.</summary>
        internal List<string> Lines => _lines ??= [];
        /// <summary>Minimum node dimensions for pixel layout only.</summary>
        internal float MinPixelWidth, MinPixelHeight;
        /// <summary>A per-node pixel wrapping cap; zero uses the layout's wrapping width.</summary>
        internal float PixelWrapWidth;
        // What few nodes have lives apart, so that a node is no larger for it: a large state or flowchart is thousands of nodes
        // with none of it.
        private NodeExtras? _extras;
        private NodeExtras Extras => _extras ??= new();
        /// <summary>Its <c>data-ast</c> name, where its id does not say it.</summary>
        internal AstName? Ast { get => AstNames.Of(_ast); set => _ast = AstNames.Keep(value); }
        private int _ast;
        /// <summary>The id <c>grid.placements</c> names the node by, where it is not <see cref="Id"/> (a mindmap node written without one).</summary>
        internal string? GridKey {
            get => _extras?.GridKey;
            set {
                if (value is not null || _extras is not null)
                    Extras.GridKey = value;
            }
        }
        /// <summary>A cluster's own direction.</summary>
        internal string? Direction {
            get => _extras?.Direction;
            set {
                if (value is not null || _extras is not null)
                    Extras.Direction = value;
            }
        }
        internal List<string>? Classes {
            get => _extras?.Classes;
            set {
                if (value is not null || _extras is not null)
                    Extras.Classes = value;
            }
        }
        /// <summary>The name style and class statements reach the node by, where another node has its <see cref="Id"/> (a requirement diagram's element).</summary>
        internal string? StyleKey {
            get => _extras?.StyleKey;
            set {
                if (value is not null || _extras is not null)
                    Extras.StyleKey = value;
            }
        }
        internal string? IconGlyph {
            get => _extras?.IconGlyph;
            set {
                if (value is not null || _extras is not null)
                    Extras.IconGlyph = value;
            }
        }
        internal ILabelFontFace? IconFace {
            get => _extras?.IconFace;
            set {
                if (value is not null || _extras is not null)
                    Extras.IconFace = value;
            }
        }
        /// <summary>An icon no glyph is drawn for, which a kanban item shows as Mermaid 13's `?` square (diagram-kanban render/assets.ts).</summary>
        internal bool IconFallback {
            get => _extras?.IconFallback == true;
            set {
                if (value || _extras is not null)
                    Extras.IconFallback = value;
            }
        }
        /// <summary>In cells, its lines start at the left inside the box, as a kanban card's do in Mermaid 13.</summary>
        internal bool LeftText {
            get => _extras?.LeftText == true;
            set {
                if (value || _extras is not null)
                    Extras.LeftText = value;
            }
        }
        internal TextScene? Content {
            get => _extras?.Content;
            set {
                if (value is not null || _extras is not null)
                    Extras.Content = value;
            }
        }
        internal bool? HideEmptyMembers {
            get => _extras?.HideEmptyMembers;
            set {
                if (value is not null || _extras is not null)
                    Extras.HideEmptyMembers = value;
            }
        }
        /// <summary>C4's name, type and optional description, for styled pixel labels.</summary>
        internal string[]? C4Sections {
            get => _extras?.C4Sections;
            set {
                if (value is not null || _extras is not null)
                    Extras.C4Sections = value;
            }
        }
        /// <summary>The embedded diagram this node is, for pixel layout.</summary>
        internal EmbeddedSource? Embedded {
            get => _extras?.Embedded;
            set {
                if (value is not null || _extras is not null)
                    Extras.Embedded = value;
            }
        }
        /// <summary>Optional resolved role font overrides for pixel text measurement and painting.</summary>
        internal PixelFontOverride? PixelFont {
            get => _extras?.PixelFont;
            set {
                if (value is not null || _extras is not null)
                    Extras.PixelFont = value;
            }
        }
        /// <summary>The rows below the header, in columns: an entity's attributes (type, name, keys, comment).</summary>
        internal List<string[]>? Table {
            get => _extras?.Table;
            set {
                if (value is not null || _extras is not null)
                    Extras.Table = value;
            }
        }
        /// <summary>
        /// The links that leave the box and that come into it across a subgraph's frame. The scope the box is in does not route them, but
        /// they need ports as its own do.
        /// </summary>
        internal (int Out, int In) Crossing {
            get => _extras?.Crossing ?? default;
            set {
                if (value != default || _extras is not null)
                    Extras.Crossing = value;
            }
        }
        /// <summary>The flags below, in one byte, so that a node is no larger for them.</summary>
        private NodeFlags _flags;
        /// <summary>A slash across a shape. Pixel layout only.</summary>
        internal bool Slash { get => Has(NodeFlags.Slash); set => Set(NodeFlags.Slash, value); }
        /// <summary>A tab on a cluster. Pixel layout only.</summary>
        internal bool Tab { get => Has(NodeFlags.Tab); set => Set(NodeFlags.Tab, value); }
        /// <summary>An entity's attributes drawn as a grid. Pixel layout only.</summary>
        internal bool EntityGrid { get => Has(NodeFlags.EntityGrid); set => Set(NodeFlags.EntityGrid, value); }
        /// <summary>Reserve side room for a compound header crossed by an external relationship.</summary>
        internal bool HeaderSideRoom { get => Has(NodeFlags.HeaderSideRoom); set => Set(NodeFlags.HeaderSideRoom, value); }
        /// <summary>
        /// A concurrent region of a state: on the cell path it draws no frame, and dashed dividers part it from its siblings, as Mermaid
        /// 13's text output draws regions (<c>dividers</c> in diagram-state's ascii.ts).
        /// </summary>
        internal bool Region { get => Has(NodeFlags.Region); set => Set(NodeFlags.Region, value); }
        /// <summary>
        /// A state split into concurrent regions: on the cell path its regions' dividers run from under its title, with no padding row
        /// between, as Mermaid 13 gives a split composite no padding of its own (<c>groupPadding</c> in diagram-state's layout/prepare.ts).
        /// </summary>
        internal bool Split { get => Has(NodeFlags.Split); set => Set(NodeFlags.Split, value); }
        /// <summary>
        /// A collapsed agentflow flow: on the cell path a box marked <c>+</c> after its top left corner, as Mermaid 13's text form of the
        /// collapsed card draws it (<c>collapsedGroup</c> in shared/src/ascii/forms.ts).
        /// </summary>
        internal bool Collapsed { get => Has(NodeFlags.Collapsed); set => Set(NodeFlags.Collapsed, value); }
        /// <summary>
        /// A use case actor: on the cell path no border, Mermaid 13's three-line figure (<c> O </c>, <c>/|\</c>, <c>/ \</c>) with its
        /// label lines centred under it (<c>drawActor</c> in diagram-usecase's ascii/draw.ts).
        /// </summary>
        internal bool Figure { get => Has(NodeFlags.Figure); set => Set(NodeFlags.Figure, value); }

        /// <summary>A subgraph whose top border a link crosses.</summary>
        internal bool Crossed { get => Has(NodeFlags.Crossed); set => Set(NodeFlags.Crossed, value); }

        /// <summary>
        /// A use case: on the cell path a box whose label rows stand between <c>( )</c>, or <c>[ ]</c> for a rectangle, as Mermaid 13
        /// writes them (<c>drawUseCase</c> in diagram-usecase's ascii/draw.ts), so that it reads apart from the actors and notes.
        /// </summary>
        internal bool UseCase { get => Has(NodeFlags.UseCase); set => Set(NodeFlags.UseCase, value); }

        private bool Has(NodeFlags flag) => (_flags & flag) != 0;

        private void Set(NodeFlags flag, bool value) => _flags = value ? _flags | flag : _flags & ~flag;
    }

    /// <summary>A <see cref="Node"/>'s rarely set fields.</summary>
    private sealed class NodeExtras {
        internal string? Direction, GridKey, IconGlyph, StyleKey;
        internal List<string>? Classes;
        internal ILabelFontFace? IconFace;
        internal bool IconFallback, LeftText;
        internal TextScene? Content;
        internal bool? HideEmptyMembers;
        internal string[]? C4Sections;
        internal EmbeddedSource? Embedded;
        internal PixelFontOverride? PixelFont;
        internal List<string[]>? Table;
        internal (int Out, int In) Crossing;
    }

    [Flags]
    private enum NodeFlags : ushort {
        Slash = 1,
        Tab = 2,
        EntityGrid = 4,
        HeaderSideRoom = 8,
        Region = 16,
        Split = 32,
        Collapsed = 64,
        Crossed = 512, UseCase = 256, Figure = 128,
    }

    internal readonly record struct Edge(int From, int To, string Label, bool Arrow, bool Dotted, bool Deferred = false, RelationKind Relation = RelationKind.Flow, EdgeCardinality FromCardinality = EdgeCardinality.Unspecified, EdgeCardinality ToCardinality = EdgeCardinality.Unspecified,
        string? FromMultiplicity = null, string? ToMultiplicity = null) {
        // What only some graphs' edges have (a class's or a requirement's relation, an entity relationship's cardinalities, a
        // class's multiplicities, C4's and use case's label fonts) lives apart, made once by the constructor or by one init, so
        // that a state's or a flowchart's edge is no larger for it. A change makes a new one: an edge copied by `with` shares it.
        private readonly EdgeExtras? _extras = EdgeExtras.Of(Relation, FromCardinality, ToCardinality, FromMultiplicity, ToMultiplicity);
        // The flags in one byte, so that an edge is no larger for them.
        private readonly EdgeFlags _flags = (Arrow ? EdgeFlags.Arrow : 0) | (Dotted ? EdgeFlags.Dotted : 0) | (Deferred ? EdgeFlags.Deferred : 0);
        internal bool Arrow { get => Has(EdgeFlags.Arrow); init => _flags = With(EdgeFlags.Arrow, value); }
        internal bool Dotted { get => Has(EdgeFlags.Dotted); init => _flags = With(EdgeFlags.Dotted, value); }
        internal bool Deferred { get => Has(EdgeFlags.Deferred); init => _flags = With(EdgeFlags.Deferred, value); }
        internal RelationKind Relation {
            get => _extras?.Relation ?? RelationKind.Flow;
            init {
                if (_extras is not null || value != RelationKind.Flow)
                    _extras = EdgeExtras.Of((_extras ?? EdgeExtras.None) with { Relation = value });
            }
        }
        internal EdgeCardinality FromCardinality {
            get => _extras?.FromCardinality ?? EdgeCardinality.Unspecified;
            init {
                if (_extras is not null || value != EdgeCardinality.Unspecified)
                    _extras = EdgeExtras.Of((_extras ?? EdgeExtras.None) with { FromCardinality = value });
            }
        }
        internal EdgeCardinality ToCardinality {
            get => _extras?.ToCardinality ?? EdgeCardinality.Unspecified;
            init {
                if (_extras is not null || value != EdgeCardinality.Unspecified)
                    _extras = EdgeExtras.Of((_extras ?? EdgeExtras.None) with { ToCardinality = value });
            }
        }
        internal string? FromMultiplicity {
            get => _extras?.FromMultiplicity;
            init {
                if (_extras is not null || value is not null)
                    _extras = EdgeExtras.Of((_extras ?? EdgeExtras.None) with { FromMultiplicity = value });
            }
        }
        internal string? ToMultiplicity {
            get => _extras?.ToMultiplicity;
            init {
                if (_extras is not null || value is not null)
                    _extras = EdgeExtras.Of((_extras ?? EdgeExtras.None) with { ToMultiplicity = value });
            }
        }
        internal SourceSpan? SourceSpan { get; init; }
        /// <summary>Optional resolved role font overrides for the relationship label.</summary>
        internal PixelFontOverride? PixelFont {
            get => _extras?.PixelFont;
            init {
                if (_extras is not null || value is not null)
                    _extras = EdgeExtras.Of((_extras ?? EdgeExtras.None) with { PixelFont = value });
            }
        }
        /// <summary>Only the label is drawn, not the line (<c>a ~~~|text| b</c>), on the text path.</summary>
        internal bool Invisible {
            get => _extras?.Invisible == true;
            init {
                if (_extras is not null || value)
                    _extras = EdgeExtras.Of((_extras ?? EdgeExtras.None) with { Invisible = value });
            }
        }
        internal char FromPort { get; init; }
        internal char ToPort { get; init; }
        internal bool FromArrow { get => Has(EdgeFlags.FromArrow); init => _flags = With(EdgeFlags.FromArrow, value); }
        /// <summary>A thick line (<c>==&gt;</c>).</summary>
        internal bool Thick { get => Has(EdgeFlags.Thick); init => _flags = With(EdgeFlags.Thick, value); }
        /// <summary>The cell glyph at each end in place of the arrowhead (<see cref="CellMark"/>, or <c>⊕</c> where a requirement contains another), or none.</summary>
        internal char ToMark { get; init; }
        internal char FromMark { get; init; }
        internal bool ReverseRanking { get => Has(EdgeFlags.ReverseRanking); init => _flags = With(EdgeFlags.ReverseRanking, value); }
        /// <summary>How many ranks it spans at least. Pixel layout only.</summary>
        internal int Length { get; init; } = 1;
        /// <summary>What pixel layout draws at each end, when it is not what <see cref="Relation"/> says.</summary>
        internal EdgeMarker? FromMarker { get; init; }
        internal EdgeMarker? ToMarker { get; init; }
        /// <summary>
        /// A class relationship on the cell path: <see cref="FromMarker"/> and <see cref="ToMarker"/> drawn at its ends, its multiplicities past
        /// them. Class layout gives its relations both markers, <see cref="EdgeMarker.None"/> for none; a requirement's relation has
        /// a class relationship's kind and no marker, and other graphs' edges are flows.
        /// </summary>
        internal bool ClassEnds => Relation is not (RelationKind.Flow or RelationKind.EntityRelationship) && FromMarker is not null;
        /// <summary>The line's color and width, and the label's color. Pixel layout only.</summary>
        internal SceneStyle Style { get; init; }
        /// <summary>The arrowheads' fill when it is not the line's color. Pixel layout only.</summary>
        internal TextColor HeadColor { get; init; }
        /// <summary>The multiplicities' ink when it is not the label's (class: classText). Pixel layout only.</summary>
        internal TextColor EndColor { get; init; }
        /// <summary>Attached to the border of the group the end is in. Pixel layout only.</summary>
        internal bool FromGroup { get => Has(EdgeFlags.FromGroup); init => _flags = With(EdgeFlags.FromGroup, value); }
        internal bool ToGroup { get => Has(EdgeFlags.ToGroup); init => _flags = With(EdgeFlags.ToGroup, value); }

        private bool Has(EdgeFlags flag) => (_flags & flag) != 0;

        private EdgeFlags With(EdgeFlags flag, bool value) => value ? _flags | flag : _flags & ~flag;
    }

    [Flags]
    private enum EdgeFlags : byte {
        Arrow = 1,
        Dotted = 2,
        Deferred = 4,
        FromArrow = 8,
        Thick = 16,
        ReverseRanking = 32,
        FromGroup = 64,
        ToGroup = 128,
    }

    /// <summary>An <see cref="Edge"/>'s rarely set members; null on the edge when all of them are their defaults.</summary>
    private sealed record EdgeExtras(RelationKind Relation, EdgeCardinality FromCardinality, EdgeCardinality ToCardinality, string? FromMultiplicity, string? ToMultiplicity,
        PixelFontOverride? PixelFont, bool Invisible = false) {
        internal static readonly EdgeExtras None = new(RelationKind.Flow, EdgeCardinality.Unspecified, EdgeCardinality.Unspecified, null, null, null);

        internal static EdgeExtras? Of(RelationKind relation, EdgeCardinality fromCardinality, EdgeCardinality toCardinality, string? fromMultiplicity, string? toMultiplicity) =>
            relation == RelationKind.Flow && fromCardinality == EdgeCardinality.Unspecified && toCardinality == EdgeCardinality.Unspecified && fromMultiplicity is null && toMultiplicity is null
                ? null : new(relation, fromCardinality, toCardinality, fromMultiplicity, toMultiplicity, null);

        /// <summary>The extras, or null when they are all defaults again.</summary>
        internal static EdgeExtras? Of(EdgeExtras extras) => extras == None ? null : extras;
    }

    /// <summary>The cell glyph Mermaid 13's text draws for an end in place of the arrowhead: a circle, a cross or a hollow triangle; none for an arrowhead.</summary>
    internal static char CellMark(EdgeMarker? marker) => marker switch {
        EdgeMarker.Circle => '●',
        EdgeMarker.Cross => '✕',
        EdgeMarker.Triangle => '▷',
        _ => '\0',
    };

    /// <summary>What a class relationship across a group's frame draws besides its markers: its kind and each end's multiplicity.</summary>
    internal sealed record ClassRelationEnds(RelationKind Relation, string? FromMultiplicity, string? ToMultiplicity);

    /// <summary>
    /// The class ends of the boundary edges <see cref="ArrangeCompound"/> is laying out on this thread (its list, and the ends at the same
    /// index), or null when none is a class relationship: kept aside, so a boundary edge of another graph takes no room for them.
    /// </summary>
    [ThreadStatic]
    private static (List<BoundaryEdge> Edges, ClassRelationEnds?[] Ends)? t_boundaryClasses;

    internal readonly record struct BoundaryEdge(string From, string To, string Label, bool Arrow, bool Dotted) {
        internal SourceSpan? SourceSpan { get; init; }
        internal char FromPort { get; init; }
        internal char ToPort { get; init; }
        internal bool FromArrow { get; init; }
        /// <summary>What pixel layout draws at each end.</summary>
        internal EdgeMarker FromMarker { get; init; }
        internal EdgeMarker ToMarker { get; init; }
        internal bool Thick { get; init; }
        /// <summary>The cell glyph at each end in place of the arrowhead, or none.</summary>
        internal char ToMark { get; init; }
        internal char FromMark { get; init; }
        internal bool Invisible { get; init; }
        /// <summary>An entity relationship's cardinality at each end, drawn as on an edge inside one scope.</summary>
        internal EdgeCardinality FromCardinality { get; init; }
        internal EdgeCardinality ToCardinality { get; init; }
    }
    /// <summary>Below this many columns an LR or RL graph that does not fit turns TB, as Mermaid 13's cell layout (<c>turnBreakpoint</c>).</summary>
    internal const int TurnBreakpoint = 80;

    /// <summary>
    /// How much narrower a tight layout's gaps are, as Mermaid 13 scales the cell profile's spacing for one (<c>TIGHT_NODE</c> 0.5 and
    /// <c>TIGHT_RANK</c> 0.75 in core/src/layout/layered/index.ts, of node spacing 2 and rank spacing 4 in core/src/layout/units.ts):
    /// the gap between two boxes of a rank by a cell, and the gap between two ranks of an LR graph by a cell, each
    /// side of a label too.
    /// </summary>
    private const int TightNode = 1, TightRank = 1;

    /// <summary>The cells between two boxes of a rank: the cell profile's node spacing (core/src/layout/units.ts).</summary>
    private const int NodeSpacing = 2;

    /// <summary>
    /// The cells between two boxes of a rank in a graph laid out again because a link between subgraphs found no way
    /// (<see cref="t_boxRoom"/>): as on the uniform grid, so that two links pass side by side between them.
    /// </summary>
    private const int RoomySpacing = 4;

    /// <summary>Whether a large graph with subgraphs is laid out as usual, was shut in, or keeps its boxes further apart since.</summary>
    private enum BoxRoom : byte { Usual, Shut, Roomy, Tried }

    /// <summary>
    /// <see cref="BoxRoom.Shut"/> once a link between subgraphs is shut in between boxes and the search for it was long: nothing more is
    /// tried, and <see cref="ArrangeCompound"/> starts again with <see cref="RoomySpacing"/>. Every other attempt of the usual spacing
    /// would take as many steps to fail at the same link, until the render has none left.
    /// </summary>
    [ThreadStatic]
    private static BoxRoom t_boxRoom;

    /// <summary>
    /// Whether boxes have ports for the links that cross a subgraph's frame too (<see cref="Node.Crossing"/>), as in Mermaid 13, where one
    /// layout sizes every box for all its links. Off for the attempt after, when the drawing did not fit so.
    /// </summary>
    [ThreadStatic]
    private static bool t_crossingPorts;

    /// <summary>The ports a side of <paramref name="node"/> needs, whose links in its own scope leave and enter by as many as given.</summary>
    private static int PortsOf(Node node, int leaving, int entering) {
        if (!t_crossingPorts)
            return Math.Max(leaving, entering);
        (int crossOut, int crossIn) = node.Crossing;
        return Math.Max(leaving + crossOut, entering + crossIn);
    }

    private static int Spacing(bool tight) => (t_boxRoom == BoxRoom.Roomy ? RoomySpacing : NodeSpacing) + (tight ? -TightNode : t_roomy ? 3 : 0);

    /// <summary>
    /// Set while text is laid out with <c>ascii.padding: roomy</c>, Mermaid 13's <c>CELL_ROOMY</c> (core/src/layout/units.ts): a blank
    /// row above and below a box's words, 5 cells between boxes for 2, and one more between ranks. A tight layout keeps the usual gaps.
    /// </summary>
    [ThreadStatic]
    internal static bool t_roomy;

    /// <summary>The blank rows that <see cref="t_roomy"/> adds to a box of words alone; one with rows, rules, a figure or a drawing has its own.</summary>
    private static int BlankRows(Node node) => t_roomy && !IsTable(node) && node is { HeaderLines: 0, Content: null, Figure: false }
        && node.Shape is not (ShapeKind.Cluster or ShapeKind.Text or ShapeKind.InitialState or ShapeKind.FinalState) ? 2 : 0;

    /// <summary>Set when a placed drawing is too wide by more than a tight layout could save, so it is not placed again tightly.</summary>
    [ThreadStatic]
    private static bool t_tightShort;

    /// <summary>
    /// Set while a graph with subgraphs is laid out again tightly as a whole (<see cref="ArrangeCompound"/>), as Mermaid 13 lays out the
    /// whole layout again tightly when it is wider than its available width (<c>tighten</c> and <c>grown</c> in
    /// core/src/layout/layered/index.ts): every scope is placed with tight gaps from the start, not only one that does not fit.
    /// </summary>
    [ThreadStatic]
    private static bool t_tight;

    /// <summary>
    /// The cells added on both sides of a graph with subgraphs for the edges that cross their frames, and their labels, when it was drawn in no
    /// other way: set while it is laid out once more (<see cref="ArrangeCompound"/>).
    /// </summary>
    [ThreadStatic]
    private static int t_edgeRoom;

    private const int EdgeRoom = 24;

    /// <summary>
    /// Set while a graph with subgraphs is laid out again because it does not fit with its scopes placed (<see cref="PlacesContent"/>):
    /// each is then drawn in columns that shrink to fit (<see cref="LayoutVariable"/>).
    /// </summary>
    [ThreadStatic]
    private static bool t_columnsOnly;

    /// <summary>The blank cells between a group's frame and its content, as the cell profile's <c>groupPad</c> (core/src/layout/units.ts).</summary>
    private const int GroupPad = 1;

    /// <summary>
    /// A group's padding in a tight layout: × 0.6 (<c>TIGHT_PAD</c> in core/src/layout/layered/index.ts), kept whole cells and at least
    /// one, as the grid's <c>scale</c> keeps it (core/src/layout/layered/grid.ts). The cell profile's padding of one cell stays one.
    /// </summary>
    private static int TightPad(int padding) => Math.Max(1, (int)Math.Round(padding * 0.6, MidpointRounding.AwayFromZero));

    /// <summary>A scope with content or ports that does not fit, laid out again tightly, unless it already was.</summary>
    private static bool TightVariable(List<Node> nodes, List<Edge> edges, ReadOnlyMemory<char> direction, ReadOnlyMemory<char> source, int width, out TextScene? scene, List<BoundaryEdge>? boundaryEdges) {
        scene = null;
        if (t_tight)
            return false;
        Reset(nodes);
        t_tight = true;
        try {
            return LayoutVariable(nodes, edges, direction, source, width, out scene, boundaryEdges);
        }
        finally {
            t_tight = false;
        }
    }

    /// <summary>
    /// The width the caller asked for while a scene is drawn wider than it (<see cref="SceneParser"/>); 0 otherwise. A
    /// graph turns from LR to TB by this width, not by the wider one it is drawn at.
    /// </summary>
    [ThreadStatic]
    internal static int t_requestedWidth;

    /// <summary>
    /// The columns the outermost graph with subgraphs is laid out in (<see cref="ArrangeCompound"/>); 0 outside one. A scope on the
    /// uniform grid narrower than a word that fits these columns does not break it (<see cref="t_breakWords"/>).
    /// </summary>
    [ThreadStatic]
    private static int t_columns;

    /// <summary>
    /// How many edges of the scene being drawn kept a straight route because the router found none within its budget; the scene parser reports
    /// <see cref="DiagnosticCode.StraightRoutes"/> for them. Each layout attempt counts afresh, and the kept scene is
    /// always the last attempt's.
    /// </summary>
    [ThreadStatic]
    internal static int t_straightRoutes;

    /// <summary>How many layouts on this thread fell back to the uniform grid because the placed drawing did not fit; tests and probes read it.</summary>
    [ThreadStatic]
    internal static int t_uniformGrid;

    /// <summary>
    /// Set by the scene parser for a last attempt, when a drawing with every word of its labels whole fits no width it draws at: labels
    /// then wrap inside a word that is wider than the box, as before. <see cref="t_wordsWidened"/> says whether any box was widened for a
    /// word, so whether that attempt can draw anything new.
    /// </summary>
    [ThreadStatic]
    internal static bool t_breakWords;

    /// <inheritdoc cref="t_breakWords"/>
    [ThreadStatic]
    internal static bool t_wordsWidened;

    /// <summary>
    /// Set while a subgraph's content is laid out when an edge from outside crosses its frame: the content keeps two cells clear all
    /// round, as the whole drawing does for its boundary edges, so that the edge has room inside the frame to reach its end, as
    /// Mermaid 13 keeps room there, and its arrowhead does not sit against the frame.
    /// </summary>
    [ThreadStatic]
    private static bool t_crossed;

    /// <summary>
    /// Lays out a graph in <paramref name="direction"/>. As Mermaid 13 does, an LR or RL graph that is wider than the columns asked for,
    /// when they are fewer than <see cref="TurnBreakpoint"/>, is laid out TB too, and the narrower drawing is kept.
    /// </summary>
    internal static bool Arrange(List<Node> nodes, List<Edge> edges, ReadOnlyMemory<char> direction, ReadOnlyMemory<char> source, int width, out TextScene? scene, List<BoundaryEdge>? boundaryEdges = null) {
        // A graph with no node draws nothing, as an empty group does (ArrangeCompound). The grid below takes the largest edge
        // count of its nodes (degrees.Max) and indexes its first rank, so it is never entered with none.
        if (nodes.Count == 0) {
            scene = new(1, 1, source, string.Empty, [], [], [], [], []);
            return true;
        }
        int requested = t_requestedWidth > 0 ? t_requestedWidth : width;
        int straight = t_straightRoutes;
        bool across = direction.Span.SequenceEqual("LR") || direction.Span.SequenceEqual("RL");
        if (!across || requested >= TurnBreakpoint) {
            if (ArrangeIn(nodes, edges, direction, source, width, out scene, boundaryEdges))
                return true;
            if (!across || !Mermaid.Diagrams.MermaidLimits.t_largeText || t_requestedWidth == 0)
                return false;
            // Past the most columns across: TB, whatever width was asked for, as a graph with subgraphs (ArrangeCompound).
            (int, int) refused = Mermaid.Diagrams.MermaidLimits.t_refusedText;
            Reset(nodes);
            t_straightRoutes = straight;
            if (ArrangeIn(nodes, edges, "TB".AsMemory(), source, width, out scene, boundaryEdges))
                return true;
            // Refused either way: the message names the size in the direction asked for.
            Mermaid.Diagrams.MermaidLimits.KeepRefused(refused);
            return false;
        }
        int uniform = t_uniformGrid;
        bool fits = ArrangeIn(nodes, edges, direction, source, width, out TextScene? wide, boundaryEdges);
        int wideStraight = t_straightRoutes, wideUniform = t_uniformGrid - uniform;
        if (fits && wide!.Width <= requested) {
            scene = wide;
            return true;
        }
        Reset(nodes);
        t_straightRoutes = straight;
        if (ArrangeIn(nodes, edges, "TB".AsMemory(), source, width, out scene, boundaryEdges) && (!fits || scene!.Width < wide!.Width))
            return true;
        if (!fits)
            return false;
        // The wide drawing, with the routes and grids counted that laying it out again would count.
        t_straightRoutes = wideStraight;
        t_uniformGrid += wideUniform;
        scene = wide;
        return true;
    }

    /// <summary>The gaps between ranks and each edge's turns in the layout at work, kept from one to the next.</summary>
    [ThreadStatic]
    private static RankGap[]? t_rankGaps;
    [ThreadStatic]
    private static EdgeTurns[]? t_edgeTurns;

    /// <summary>The most columns an LR graph's gap between ranks grows to, to give its edges tracks of their own (a blank column
    /// each side of them, and one for the arrowheads).</summary>
    private const int MostTracks = 24;

    /// <summary>
    /// The most edges that cross one gap between ranks: in an LR graph each runs down that gap on a column of its own (Mermaid 13
    /// gives each a track), so the gap needs as many.
    /// </summary>
    private static int Tracks(List<Node> nodes, List<Edge> edges, int ranks) {
        int most = 0;
        for (int r = 0; r + 1 < ranks; r++) {
            int count = 0;
            foreach (Edge edge in edges) {
                int low = Math.Min(nodes[edge.From].Rank, nodes[edge.To].Rank), high = Math.Max(nodes[edge.From].Rank, nodes[edge.To].Rank);
                count += !edge.Deferred && low <= r && high > r ? 1 : 0;
            }
            most = Math.Max(most, count);
        }
        return most;
    }

    /// <summary>
    /// Places each rank's items in the order <see cref="Order"/> gives them, in half slots: the first rank side by side, each later
    /// node under the mean of its parents (the ends of its edges from earlier ranks), pushed apart to a slot between neighbours, and
    /// each run of touching nodes moved back toward the means of its nodes. An edge across several ranks holds a half slot in each
    /// rank it passes, as Mermaid 13's layered layout gives it a dummy node, under its place in the rank before. The least place is
    /// 0; <c>widest</c> is the greatest, a passing edge's too.
    /// <c>near</c> holds each long edge's place in the rank next to its from end (at 2 × edge) and next to its to end
    /// (at 2 × edge + 1), or <see cref="int.MinValue"/>. It works in <c>work</c>, room for 2 × nodes + 2 × edges. This is the uniform
    /// grid's placement, for a drawing too wide to place by <see cref="Ordering.Place"/>.
    /// </summary>
    private static void Centred(List<Node> nodes, List<Edge> edges, int ranks, ReadOnlySpan<int> sequence, ReadOnlySpan<int> rankStart, Span<int> place, Span<int> near, Span<int> work, out int widest) {
        WorkWatch.Check();
        int n = nodes.Count, e = edges.Count;
        int lowest = int.MaxValue, highest = int.MinValue;
        near.Fill(int.MinValue);
        Span<int> wanted = work[..n];
        // Each long edge's place in the rank last placed; items are nodes, or ~edge for a long edge passing.
        Span<int> passing = work.Slice(n, e), wantedNow = work.Slice(n + e, n + e);
        passing.Clear();
        for (int r = 0; r < ranks; r++) {
            ReadOnlySpan<int> items = sequence[rankStart[r]..rankStart[r + 1]];
            int count = items.Length, previous = -1;
            foreach (int item in items) {
                if (item < 0)
                    continue;
                int sum = 0, parents = 0, close = 0, closeCount = 0;
                for (int index = 0; index < e; index++) {
                    Edge edge = edges[index];
                    int parent = edge.To == item ? edge.From : edge.From == item ? edge.To : -1;
                    if (parent >= 0 && nodes[parent].Rank < r) {
                        // A long edge comes from its place in the rank before.
                        bool longEdge = nodes[parent].Rank < r - 1 && !edge.Deferred;
                        sum += longEdge ? passing[index] : place[parent];
                        parents++;
                        if (!longEdge) {
                            close += place[parent];
                            closeCount++;
                        }
                    }
                }
                // Halfway between two places, toward the parents in the rank before.
                double mean = parents > 0 ? (double)sum / parents : 0;
                int toward = closeCount > 0 && close * parents < sum * closeCount ? -1 : 1;
                wanted[item] = parents == 0 ? (previous < 0 ? 0 : wanted[previous] + 2)
                    : mean - Math.Floor(mean) == 0.5 ? (int)(mean + (0.5 * toward)) : (int)Math.Round(mean, MidpointRounding.AwayFromZero);
                previous = item;
            }
            // The long edges passing this rank, under their place in the rank before (or their upper end).
            foreach (int item in items) {
                if (item >= 0)
                    continue;
                Edge edge = edges[~item];
                int upper = nodes[edge.From].Rank <= nodes[edge.To].Rank ? edge.From : edge.To;
                if (nodes[upper].Rank == r - 1)
                    passing[~item] = place[upper];
            }
            // Left to right, apart at least; then runs of touching items move back toward their means.
            for (int i = 0; i < count; i++) {
                int want = items[i] >= 0 ? wanted[items[i]] : passing[~items[i]];
                int value = i == 0 ? want : Math.Max(want, Place(items[i - 1], place, passing) + Apart(items[i - 1], items[i]));
                Move(items[i], value - Place(items[i], place, passing), place, passing);
                // What a run moves back toward: a node's mean, a passing edge's place as first set.
                wantedNow[i] = items[i] >= 0 ? want : value;
            }
            for (int pass = 0; pass < count; pass++) {
                bool moved = false;
                for (int first = 0; first < count;) {
                    int last = first;
                    while (last + 1 < count && Place(items[last + 1], place, passing) == Place(items[last], place, passing) + Apart(items[last], items[last + 1]))
                        last++;
                    int deviation = 0;
                    for (int i = first; i <= last; i++)
                        deviation += wantedNow[i] - Place(items[i], place, passing);
                    int shift = (int)Math.Round((double)deviation / (last - first + 1), MidpointRounding.AwayFromZero);
                    if (first > 0)
                        shift = Math.Max(shift, Place(items[first - 1], place, passing) + Apart(items[first - 1], items[first]) - Place(items[first], place, passing));
                    if (last + 1 < count)
                        shift = Math.Min(shift, Place(items[last + 1], place, passing) - Apart(items[last], items[last + 1]) - Place(items[last], place, passing));
                    if (shift != 0) {
                        for (int i = first; i <= last; i++)
                            Move(items[i], shift, place, passing);
                        moved = true;
                    }
                    first = last + 1;
                }
                if (!moved)
                    break;
            }
            for (int i = 0; i < count; i++) {
                int item = items[i];
                lowest = Math.Min(lowest, Place(item, place, passing));
                highest = Math.Max(highest, Place(item, place, passing));
                if (item < 0) {
                    Edge edge = edges[~item];
                    if (Math.Abs(nodes[edge.From].Rank - r) == 1)
                        near[2 * ~item] = passing[~item];
                    if (Math.Abs(nodes[edge.To].Rank - r) == 1)
                        near[(2 * ~item) + 1] = passing[~item];
                }
            }
        }
        if (lowest == int.MaxValue)
            lowest = highest = 0;
        for (int index = 0; index < place.Length && lowest != 0; index++)
            place[index] -= lowest;
        for (int index = 0; index < near.Length && lowest != 0; index++)
            near[index] = near[index] == int.MinValue ? int.MinValue : near[index] - lowest;
        widest = highest - lowest;

        static int Place(int item, Span<int> place, Span<int> passing) {
            return item >= 0 ? place[item] : passing[~item];
        }

        static void Move(int item, int by, Span<int> place, Span<int> passing) {
            if (item >= 0)
                place[item] += by;
            else
                passing[~item] += by;
        }
    }

    /// <summary>
    /// Routes an edge through its label node, or a long edge through its bends, as Mermaid 13's layered layout runs an edge through
    /// its dummies: from its port to the middle of the gap at that place across the flow (<paramref name="labelAt"/>), and from there
    /// to the other port, so that the label goes on the run between and the edge keeps to the room the placement left it. It turns at
    /// <paramref name="turn"/> and <paramref name="lastTurn"/> (<see cref="RankGaps"/>), its label half way at <paramref name="middle"/>.
    /// Only for an edge whose place is in line with neither end; false, with nothing added, when either part finds no route.
    /// </summary>
    private static bool Through(Router router, int index, RoutedEdge route, ReadOnlySpan<int> labelAt, bool horizontal, int middle, int turn, int lastTurn, List<int> cells) {
        if (labelAt.IsEmpty || labelAt[index] == int.MinValue)
            return false;
        int via = labelAt[index], from = horizontal ? route.Y1 : route.X1, to = horizontal ? route.Y2 : route.X2;
        int along1 = horizontal ? route.X1 : route.Y1, along2 = horizontal ? route.X2 : route.Y2, step = route.Start is 1 or 2 ? 1 : -1;
        // With room for a turn each side of the middle.
        if (Math.Abs(via - from) <= 1 || Math.Abs(via - to) <= 1 || (middle - along1) * step < 2 || (along2 - middle) * step < 2 || route.Start != route.End)
            return false;
        int x = horizontal ? middle : via, y = horizontal ? via : middle, first = cells.Count;
        if (router.TryRoute(index + 1, route.X1, route.Y1, route.Start, x, y, route.Start, cells, turn, !horizontal)) {
            cells.RemoveAt(cells.Count - 1);
            if (router.TryRoute(index + 1, x, y, route.Start, route.X2, route.Y2, route.End, cells, lastTurn, !horizontal))
                return true;
        }
        cells.RemoveRange(first, cells.Count - first);
        return false;
    }

    /// <summary>The widest a box with no table grows to its label before the label wraps.</summary>
    private const int MostCellWidth = 28;

    /// <summary>
    /// The widest <paramref name="node"/>'s box grows before its label wraps: <see cref="MostCellWidth"/>, and for a class or
    /// requirement box, whose blank each side Mermaid 13 adds round its rows, two more, so its rows keep the room they had.
    /// </summary>
    private static int MostWidth(Node node) => node.Shape == ShapeKind.Class ? MostCellWidth + 2 : MostCellWidth;

    /// <summary>
    /// The narrowest <paramref name="node"/>'s box is for the longest word of its label to fit on one line, with
    /// <paramref name="padding"/> (a decision: twice the word and 3), so its label wraps only between words. A node with a wrap
    /// width (a flowchart's 15 cells) breaks a word longer than that, as Mermaid 13's text output does (<c>keepWords</c> is off
    /// for cells in diagram-flowchart's prepare.ts), so it needs only that.
    /// </summary>
    private static int WordWidth(Node node, int padding) {
        ReadOnlySpan<char> label = node.Label;
        int widest = 0;
        foreach (Range line in label.Split('\n')) {
            ReadOnlySpan<char> text = label[line];
            foreach (Range word in text.Split(' '))
                widest = Math.Max(widest, TerminalCells.Measure(text[word]));
        }
        if (node.WrapWidth > 0)
            widest = Math.Min(widest, node.WrapWidth);
        return Diamond(node) ? (widest * 2) + 3 : widest + padding;
    }

    /// <summary>
    /// The cells a box adds round its label on the placing path. Mermaid 13's text-form box is the label, <c>nodePad.x</c> (1) and a
    /// border cell each side (<c>measureCells</c> in diagram-flowchart's render/prepare.ts, <c>CELL_COMPACT</c> in
    /// core/src/layout/units.ts): label + 4, for an entity's name and for every flowchart shape that this drawing draws as such a box
    /// (a decision with its marks, a hexagon with its points); a shape it slants or rounds (a parallelogram, a trapezoid, a double
    /// circle) keeps the room it needs. Other diagrams keep their shapes' own padding.
    /// </summary>
    private static int BoxPadding(Node node) => node.UseCase || node.Shape == ShapeKind.Entity || node.Id.StartsWith(NoteLayout.NotePrefix, StringComparison.Ordinal) ? 4
        : node.WrapWidth > 0 ? node.Shape is ShapeKind.Hexagon or ShapeKind.Decision ? 4 : Math.Max(4, ShapePadding(node.Shape))
        : ShapePadding(node.Shape);

    /// <summary>The rows of a <see cref="Node.Figure"/> above its label.</summary>
    internal const int FigureRows = 3;

    /// <summary>Whether a node is a start or an end state, whose box is only as large as its ports need, three cells at least.</summary>
    private static bool StateCircle(Node node) => node.Shape is ShapeKind.InitialState or ShapeKind.FinalState;

    /// <summary>The cells of the widest row of a line wrapped at <paramref name="wrap"/>: a box is as wide as its rows, not as the wrap.</summary>
    private static int WrappedWidth(ReadOnlySpan<char> line, int wrap) {
        int width = 0;
        while (!line.IsEmpty) {
            int length = TerminalCells.WrapLength(line, wrap, out int consumed);
            if (consumed == 0)
                return wrap;
            width = Math.Max(width, TerminalCells.Measure(line[..length]));
            line = line[consumed..];
        }
        return width;
    }

    /// <summary>Whether a decision is drawn twice as wide as its label: everywhere but a flowchart, whose decision is a text-form box.</summary>
    private static bool Diamond(Node node) => node.Shape == ShapeKind.Decision && node.WrapWidth == 0;

    /// <summary>
    /// <paramref name="width"/>, or <paramref name="words"/> (<see cref="WordWidth"/>) when that is wider and words are kept whole
    /// (<see cref="t_breakWords"/> is not set); widening says so in <see cref="t_wordsWidened"/>.
    /// </summary>
    private static int KeepWords(int width, int words) {
        if (t_breakWords || words <= width)
            return width;
        t_wordsWidened = true;
        return words;
    }

    /// <summary>
    /// Sizes each box to its own content, as Mermaid 13's text output does: a table as wide as its columns, any other box its label
    /// (wrapped at <see cref="MostCellWidth"/>) and a blank and its border each side, an entity's name as Mermaid pads it (label + 4).
    /// A box grows so that its ports are two cells apart, and its self-loops' ends; each box is as tall as its own content, as
    /// Mermaid 13's boxes are. Wraps each label at its box; <paramref name="boxes"/> takes each box's width and height (at 2 × node
    /// and 2 × node + 1), and the tallest comes back.
    /// </summary>
    private static bool Sized(List<Node> nodes, List<Edge> edges, int[] degrees, int[] incoming, bool horizontal, bool loops, Span<int> boxes, out int nodeHeight) {
        WorkWatch.Check();
        Span<int> columnWidths = stackalloc int[TableColumns];
        nodeHeight = 3;
        for (int index = 0; index < nodes.Count; index++) {
            Node node = nodes[index];
            bool table = IsTable(node);
            int width = 0;
            if (table) {
                width = TableWidths(node, TableHeaderWidth(node), columnWidths);
            }
            else {
                foreach (Range line in node.Label.AsSpan().Split('\n')) {
                    int cells = TerminalCells.Measure(node.Label.AsSpan()[line]);
                    if (node.WrapWidth > 0)
                        cells = WrappedWidth(node.Label.AsSpan()[line], node.WrapWidth);
                    width = Math.Max(width, Diamond(node) ? (cells * 2) + 3 : cells + BoxPadding(node));
                }
                width = KeepWords(Math.Min(width, MostWidth(node)), WordWidth(node, BoxPadding(node)));
            }
            width = Math.Max(StateCircle(node) ? 3 : 5, width);
            if (node.Content is { } framed)
                width = TitleWidth(node, horizontal, Math.Max(width, framed.Width + 2 + (2 * (t_tight ? TightPad(GroupPad) : GroupPad))));
            int ports = PortsOf(node, degrees[index], incoming[index]);
            if (!horizontal)
                width = Math.Max(width, Math.Max(ports + 2, (2 * ports) + 1));
            // A self-loop's two ends are two cells apart on the side it goes on, four from the next loop's.
            int loopEnds = loops ? (4 * LoopCount(edges, index)) + 1 : 0, height = horizontal ? Math.Max(3, (2 * ports) + 1) : Math.Max(3, loopEnds);
            if (horizontal)
                width = Math.Max(width, loopEnds);
            boxes[2 * index] = width;
            ReadOnlySpan<char> named = table ? TableHeader(node) : node.Label;
            int header = HeaderSourceLines(node), sourceLine = 0;
            // An untitled embedded diagram has no title rows over it.
            bool untitled = node.Content is not null && node.Shape != ShapeKind.Cluster && node.Label.Length == 0;
            foreach (Range line in named.Split('\n')) {
                if (untitled)
                    break;
                ReadOnlySpan<char> remaining = named[line];
                do {
                    int labelWidth = Diamond(node) ? Math.Max(1, (width - 3) / 2) : Math.Max(1, width - BoxPadding(node));
                    int length = TerminalCells.WrapLength(remaining, labelWidth, out int consumed);
                    if (consumed == 0 && !remaining.IsEmpty)
                        return false;
                    node.Lines.Add(remaining[..length].ToString());
                    remaining = remaining[consumed..];
                }
                while (!remaining.IsEmpty);
                if (!table && node.Shape is ShapeKind.Class or ShapeKind.Entity)
                    Rules(node, ++sourceLine, header);
            }
            if (table) {
                node.HeaderLines = node.Lines.Count;
                height = Math.Max(height, node.Lines.Count + node.Table!.Count + 3);
            }
            height = Math.Max(height, Diamond(node) ? (node.Lines.Count * 3) + 2 : node.Lines.Count + 2 + BlankRows(node));
            if (node.Figure)
                height = Math.Max(height, node.Lines.Count + FigureRows);
            if (node.HeaderLines > 0)
                height = Math.Max(height, node.Lines.Count + 2 + RuleRows(node));
            if (node.Shape is ShapeKind.Circle or ShapeKind.DoubleCircle)
                height = Math.Max(height, ((width + 1) / 2) + (node.Shape == ShapeKind.DoubleCircle ? 2 : 0));
            if (node.Content is { } content)
                height = Math.Max(height, content.Height + TitleRows(node) + 2 + (node.Split ? 0 : t_tight ? TightPad(GroupPad) : GroupPad));
            boxes[(2 * index) + 1] = height;
            nodeHeight = Math.Max(nodeHeight, height);
        }
        return true;
    }

    /// <summary>
    /// Each node's place across its rank, in cells from the least (the left of a TB graph's boxes, the top of an LR graph's), from
    /// the middles <see cref="Ordering.Place"/> gives each item of <paramref name="sequence"/> in half cells; each long edge's cell
    /// in the rank next to its from end (at 2 × edge) and to end (2 × edge + 1), or <see cref="int.MinValue"/>; and how many cells
    /// the placement spans. <paramref name="size"/> is each node's room across, its box and <paramref name="loopSide"/> each side
    /// of it for its self-loops; the placement spans each label node too. <paramref name="labelAt"/> holds each edge's label node's middle in half cells, or
    /// <see cref="int.MinValue"/>, and takes it in cells on the same scale.
    /// </summary>
    private static void Placed(List<Node> nodes, List<Edge> edges, int ranks, ReadOnlySpan<int> sequence, ReadOnlySpan<int> rankStart, ReadOnlySpan<int> at, ReadOnlySpan<int> size, ReadOnlySpan<int> loopSide, bool horizontal, Span<int> place, Span<int> near, Span<int> labelAt, out int widest) {
        near.Fill(int.MinValue);
        int lowest = int.MaxValue, highest = int.MinValue;
        for (int r = 0; r < ranks; r++) {
            for (int k = rankStart[r]; k < rankStart[r + 1]; k++) {
                int item = sequence[k];
                if (item >= 0) {
                    int left = (at[k] - size[item]) >> 1;
                    // The box, inside the room its self-loops take each side.
                    place[item] = left + loopSide[item];
                    lowest = Math.Min(lowest, left);
                    highest = Math.Max(highest, left + size[item] - 1);
                    continue;
                }
                int cell = at[k] >> 1;
                Edge edge = edges[~item];
                if (Math.Abs(nodes[edge.From].Rank - r) == 1)
                    near[2 * ~item] = cell;
                if (Math.Abs(nodes[edge.To].Rank - r) == 1)
                    near[(2 * ~item) + 1] = cell;
                lowest = Math.Min(lowest, cell);
                highest = Math.Max(highest, cell);
            }
        }
        // Each label node, as wide as Mermaid's: the label and a cell of patch each side across a TB graph, its rows across an LR one.
        for (int index = 0; index < labelAt.Length; index++) {
            if (labelAt[index] == int.MinValue)
                continue;
            (int labelWidth, int rows) = EdgeLabelSize(edges[index].Label);
            int room = labelWidth == 0 ? 1 : horizontal ? rows : labelWidth + 2, left = (labelAt[index] - room) >> 1;
            lowest = Math.Min(lowest, left);
            highest = Math.Max(highest, left + room - 1);
        }
        if (lowest == int.MaxValue)
            lowest = highest = 0;
        for (int index = 0; index < place.Length; index++)
            place[index] -= lowest;
        for (int index = 0; index < near.Length; index++)
            near[index] = near[index] == int.MinValue ? int.MinValue : near[index] - lowest;
        for (int index = 0; index < labelAt.Length; index++)
            labelAt[index] = labelAt[index] == int.MinValue ? int.MinValue : (labelAt[index] >> 1) - lowest;
        widest = highest - lowest + 1;
    }

    private static int Apart(int left, int right) => left >= 0 && right >= 0 ? 2 : 1;

    /// <summary>An edge from a node to itself, laid round its box (<see cref="SelfLoop"/>), not routed.</summary>
    private static bool IsLoop(Edge edge) => edge.From == edge.To && !edge.Deferred;

    private static bool AnyContent(List<Node> nodes) {
        foreach (Node node in nodes) {
            if (node.Content is not null)
                return true;
        }
        return false;
    }

    private static bool AnyClass(List<Node> nodes) {
        foreach (Node node in nodes) {
            if (node.Shape == ShapeKind.Class)
                return true;
        }
        return false;
    }

    private static bool AnyPortOrTailArrow(List<Edge> edges) {
        foreach (Edge edge in edges) {
            if (edge.FromPort != '\0' || edge.ToPort != '\0' || edge.FromArrow)
                return true;
        }
        return false;
    }

    private static bool AnyLabel(List<Edge> edges) {
        foreach (Edge edge in edges) {
            if (edge.Label.Length > 0)
                return true;
        }
        return false;
    }

    /// <summary>The cells kept free on each side of a scope for a label of <paramref name="edges"/> beside it, and at most half of <paramref name="spare"/>.</summary>
    private static int BoundaryRoom(List<BoundaryEdge>? edges, int spare) {
        int widest = 0;
        if (edges is not null) {
            foreach (BoundaryEdge edge in edges)
                widest = Math.Max(widest, EdgeLabelSize(edge.Label).Width);
        }
        return widest == 0 ? 0 : Math.Clamp(spare / 2, 0, widest + 4);
    }

    /// <summary>The widest edge label's width; the list is not empty.</summary>
    private static int WidestLabel(List<Edge> edges) {
        int widest = EdgeLabelSize(edges[0].Label).Width;
        for (int i = 1; i < edges.Count; i++)
            widest = Math.Max(widest, EdgeLabelSize(edges[i].Label).Width);
        return widest;
    }

    /// <summary>Whether links join more than three pairs of boxes to a box: more than any graph has that can be drawn with no two crossing.</summary>
    private static bool Dense(List<Edge> edges, int nodes) {
        if (edges.Count <= 3 * nodes)
            return false;
        long[] pairs = ArrayPool<long>.Shared.Rent(edges.Count);
        int count = 0, distinct = 0;
        foreach (Edge edge in edges) {
            if (edge.From != edge.To)
                pairs[count++] = ((long)Math.Min(edge.From, edge.To) * nodes) + Math.Max(edge.From, edge.To);
        }
        pairs.AsSpan(0, count).Sort();
        for (int i = 0; i < count; i++)
            distinct += i == 0 || pairs[i] != pairs[i - 1] ? 1 : 0;
        ArrayPool<long>.Shared.Return(pairs);
        return distinct > 3 * nodes;
    }

    /// <summary>How many self-loops <paramref name="node"/> has.</summary>
    private static int LoopCount(List<Edge> edges, int node) {
        int count = 0;
        foreach (Edge edge in edges)
            count += IsLoop(edge) && edge.From == node ? 1 : 0;
        return count;
    }

    /// <summary>
    /// The room <paramref name="node"/>'s self-loops take beside it, as Mermaid 13's layered layout reserves it (<c>reserveLoop</c>
    /// in core/src/layout/layered/index.ts, cell metrics in core/src/layout/units.ts): for each loop, <c>loop</c> (3) and, with a
    /// label, the label (its rows below an LR box, its width and <c>labelPatch</c> beside a TB box) and <c>loopGap</c> (1).
    /// </summary>
    private static int LoopRoom(List<Edge> edges, int node, bool horizontal) {
        int room = 0;
        foreach (Edge edge in edges) {
            if (!IsLoop(edge) || edge.From != node)
                continue;
            room += 3;
            if (edge.Label.Length > 0) {
                (int labelWidth, int rows) = EdgeLabelSize(edge.Label);
                room += (horizontal ? rows : labelWidth + 2) + 1;
            }
        }
        return room;
    }

    /// <summary>
    /// Lays self-loop <paramref name="index"/> round its box, as Mermaid 13's text output does (<c>gridLoop</c> in
    /// core/src/layout/layered/grid-model.ts): across the flow, below an LR or RL box and right of a TB or BT one, out of that side
    /// and back into it two cells further along, three cells out; a node's loops take pairs of cells four apart round the
    /// middle of the side. Its label sits past the loop with a blank between: below it, centred on the box, or right of it,
    /// centred on its ends. False when the loop leaves the grid.
    /// </summary>
    private static bool SelfLoop(Router router, List<Node> nodes, List<Edge> edges, int index, ReadOnlySpan<int> boxes, bool horizontal, ref RoutedEdge route, List<int> cells, int gridWidth) {
        Edge edge = edges[index];
        int node = edge.From, nth = 0, count = 0;
        for (int other = 0; other < edges.Count; other++) {
            if (IsLoop(edges[other]) && edges[other].From == node) {
                nth += other < index ? 1 : 0;
                count++;
            }
        }
        int left = nodes[node].X, top = nodes[node].Y, right = left + boxes[2 * node] - 1, bottom = top + boxes[(2 * node) + 1] - 1;
        (int a, int b) = horizontal ? Pair(left, right, nth, count) : Pair(top, bottom, nth, count);
        // Out of the side, three cells out, along it and back.
        int near = horizontal ? bottom + 1 : right + 1, far = near + 2;
        if (!router.Inside(horizontal ? b : far, horizontal ? far : b))
            return false;
        route.First = cells.Count;
        for (int step = near; step <= far; step++)
            cells.Add(horizontal ? (step * gridWidth) + a : (a * gridWidth) + step);
        for (int along = a + 1; along <= b; along++)
            cells.Add(horizontal ? (far * gridWidth) + along : (along * gridWidth) + far);
        for (int step = far - 1; step >= near; step--)
            cells.Add(horizontal ? (step * gridWidth) + b : (b * gridWidth) + step);
        route.Count = cells.Count - route.First;
        (route.X1, route.Y1, route.X2, route.Y2) = horizontal ? (a, near, b, near) : (near, a, near, b);
        // Down and back up, or right and back left.
        (route.Start, route.End) = horizontal ? (2, 0) : (1, 3);
        router.Use(cells, route.First, route.Count);
        route.LabelX = -1;
        if (edge.Label.Length > 0) {
            (int labelWidth, int rows) = EdgeLabelSize(edge.Label);
            // Mermaid's label node is the label and a cell of patch each side.
            int x = horizontal ? left + ((boxes[2 * node] - labelWidth - 2) >> 1) + 1 : far + 3;
            int y = horizontal ? far + 2 : (a + b + 1 - rows) >> 1;
            if (!router.LabelAt(x, y, labelWidth, rows, ref route))
                router.Label(cells, route.First, route.Count, labelWidth, rows, edge.Relation == RelationKind.EntityRelationship ? 2 : 0, ref route);
        }
        return true;

        // The nth of count pairs of cells, two apart, round the middle of a side and off its corners.
        static (int, int) Pair(int low, int high, int nth, int count) {
            int first = Math.Max(low + 1, (low + high - (((2 * count) - 1) * 2)) >> 1);
            int start = Math.Min(high - 1, first + (4 * nth));
            return (start, Math.Min(high - 1, start + 2));
        }
    }

    /// <summary>
    /// How many source lines of a class box's label go above its rule: its annotations and name, a requirement's kind and name, as its
    /// layout counted them (Mermaid 13 centres them over the rule, <c>cellBoxView</c> in diagram-requirement's layout/prepare.ts);
    /// the lines of an entity's or a described state's name.
    /// </summary>
    private static int HeaderSourceLines(Node node) {
        if (node.HeaderSource < 0)
            node.HeaderSource = (short)node.HeaderLines;
        return node.Shape is ShapeKind.Class or ShapeKind.Entity ? Math.Max(1, (int)node.HeaderSource) : 1;
    }

    /// <summary>
    /// Once source line <paramref name="sourceLine"/> (from one) of a class or entity box's label is wrapped into its <see cref="Node.Lines"/>:
    /// the rule under its <paramref name="header"/> lines, and a class's rule above its methods, go under the lines wrapped so far.
    /// </summary>
    private static void Rules(Node node, int sourceLine, int header) {
        if (sourceLine == header && node.Label.Contains('\n'))
            node.HeaderLines = node.Lines.Count;
        if (sourceLine == node.MethodSource)
            node.MethodLines = (ushort)node.Lines.Count;
    }

    /// <summary>The rows a box's compartment rules take: the header's, and a class's above its methods.</summary>
    internal static int RuleRows(Node node) => (node.HeaderLines > 0 ? 1 : 0) + (node.MethodLines > 0 ? 1 : 0);

    private static void Reset(List<Node> nodes) {
        foreach (Node node in nodes) {
            node.Lines.Clear();
            node.HeaderLines = 0;
            node.MethodLines = 0;
        }
    }

    /// <summary>The layered layout's working numbers, kept for the thread and taken while in use, so a nested layout gets its own.</summary>
    [ThreadStatic]
    private static int[]? t_scratch;

    private static bool ArrangeIn(List<Node> nodes, List<Edge> edges, ReadOnlyMemory<char> direction, ReadOnlyMemory<char> source, int width, out TextScene? scene, List<BoundaryEdge>? boundaryEdges) {
        scene = null;
        // Nothing more is tried once a title had no room: the layout starts again with a row for each.
        if (t_titleShort || t_boxRoom == BoxRoom.Shut)
            return false;
        if (AnyContent(nodes) || AnyPortOrTailArrow(edges)) {
            int routes = t_straightRoutes;
            if (PlacesContent(nodes, edges) && Placed(nodes, edges, direction, source, width, out scene, boundaryEdges))
                return true;
            t_straightRoutes = routes;
            if (LayoutVariable(nodes, edges, direction, source, width, out scene, boundaryEdges))
                return true;
            t_straightRoutes = routes;
            if (TightVariable(nodes, edges, direction, source, width, out scene, boundaryEdges))
                return true;
            // More edges between two boxes than its few ports and one row of labels hold: the layered layout below gives each end a port
            // and each label a row of its own. It has no place for content inside a box, and reads a requested side as none.
            if (AnyContent(nodes) || t_requestedWidth == 0)
                return false;
            Reset(nodes);
            t_straightRoutes = routes;
        }
        int[]? scratch = t_scratch;
        t_scratch = null;
        scratch ??= new int[64];
        try {
            // Each box is sized to its own content and placed as Mermaid 13's layered layout places it; a drawing that does not come
            // out that way (too wide for the columns) is placed again tightly, as Mermaid 13 tightens a layout that is wider than its
            // available width (`tighten` in core/src/layout/layered/index.ts), and when that does not fit either it is drawn on the
            // uniform grid instead, whose boxes shrink to fit.
            int straight = t_straightRoutes;
            if (ArrangeGrid(nodes, edges, direction, source, width, out scene, boundaryEdges, ref scratch, true, tight: t_tight))
                return true;
            Reset(nodes);
            t_straightRoutes = straight;
            if (!t_tight && !t_tightShort && ArrangeGrid(nodes, edges, direction, source, width, out scene, boundaryEdges, ref scratch, true, tight: true))
                return true;
            Reset(nodes);
            t_straightRoutes = straight;
            if (Stacks(direction, edges) && ArrangeGrid(nodes, edges, direction, source, width, out scene, boundaryEdges, ref scratch, true, tight: true, stacked: true))
                return true;
            Reset(nodes);
            t_straightRoutes = straight;
            t_uniformGrid++;
            if (ArrangeGrid(nodes, edges, direction, source, width, out scene, boundaryEdges, ref scratch, false))
                return true;
            // Last, a row for each label: many between two ranks (every one of twelve boxes to every one of twelve) find no place else.
            Reset(nodes);
            t_straightRoutes = straight;
            return Stacks(direction, edges) && ArrangeGrid(nodes, edges, direction, source, width, out scene, boundaryEdges, ref scratch, false, stacked: true);
        }
        finally {
            t_scratch = scratch;
        }
    }

    /// <summary>The fewest columns a scope is laid out in.</summary>
    private const int LeastScope = 8;

    /// <summary>
    /// Whether a graph too wide for its columns is placed once more with its labels on rows of their own rather than side by side, which
    /// Mermaid 13 has no such step for: it draws wider than asked, and we only when nothing narrower draws.
    /// </summary>
    private static bool Stacks(ReadOnlyMemory<char> direction, List<Edge> edges) => !direction.Span.SequenceEqual("LR") && !direction.Span.SequenceEqual("RL") && AnyLabel(edges);

    /// <summary>
    /// Whether a scope with subgraphs is placed as one without them, each subgraph a box as large as its drawing, so that every edge has
    /// a port and its label a place of its own, as in Mermaid 13 (<c>compoundLayout</c> in core/src/layout/layered/compound.ts).
    /// </summary>
    private static bool PlacesContent(List<Node> nodes, List<Edge> edges) {
        if (t_columnsOnly)
            return false;
        foreach (Node node in nodes) {
            if (node.Region)
                return false;
        }
        foreach (Edge edge in edges) {
            if (edge.FromPort != '\0' || edge.ToPort != '\0')
                return false;
        }
        return edges.Count > 0;
    }

    /// <summary>Lays out a scope with subgraphs on the placing path, tightly when it does not fit else; false, with its nodes as they were, when neither draws.</summary>
    private static bool Placed(List<Node> nodes, List<Edge> edges, ReadOnlyMemory<char> direction, ReadOnlyMemory<char> source, int width, out TextScene? scene, List<BoundaryEdge>? boundaryEdges) {
        int[]? scratch = t_scratch;
        t_scratch = null;
        scratch ??= new int[64];
        try {
            if (ArrangeGrid(nodes, edges, direction, source, width, out scene, boundaryEdges, ref scratch, true, tight: t_tight))
                return true;
            Reset(nodes);
            if (!t_tight && !t_tightShort && ArrangeGrid(nodes, edges, direction, source, width, out scene, boundaryEdges, ref scratch, true, tight: true))
                return true;
            Reset(nodes);
            if (Stacks(direction, edges) && ArrangeGrid(nodes, edges, direction, source, width, out scene, boundaryEdges, ref scratch, true, tight: true, stacked: true))
                return true;
            Reset(nodes);
            return false;
        }
        finally {
            t_scratch = scratch;
        }
    }

    /// <summary>What routing a placement gave: its drawing, or null when that is past the size limit at any width, and the size it takes, which may be wider than was asked.</summary>
    private readonly record struct RoutedPlacement(Node First, ulong Placement, TextScene? Scene, int Width, int Height, int MinX, int MinY, int StraightRoutes);

    /// <summary>
    /// What this render routed with many search steps, by placement: an attempt at another width, or in a frame that then did not fit,
    /// often places the same boxes and lines at the same places, and need not search for the same routes again. A few, as a render tries
    /// few layouts.
    /// </summary>
    [ThreadStatic]
    private static List<RoutedPlacement>? t_routed;
    private const int MostRouted = 16;
    /// <summary>The search steps from which a routed placement is kept: ordinary drawings take far fewer.</summary>
    internal const long KeptFrom = 100_000;

    /// <summary>
    /// The steps from which this thread keeps a routed placement when it is not <see cref="KeptFrom"/> (null): 0 keeps every one,
    /// <see cref="long.MaxValue"/> none. Tests draw with both, which must give the same.
    /// </summary>
    [ThreadStatic]
    internal static long? t_keptFrom;
    /// <summary>How many placements on this thread were not routed again; tests read it.</summary>
    [ThreadStatic]
    internal static int t_reused;

    /// <summary>
    /// A hash (FNV-1a) of the whole plan a scope is routed and drawn from. Every value the rest of <see cref="ArrangeGrid"/> reads that can
    /// differ between two attempts of one render goes in; what is only read before the plan is made shows in it.
    /// </summary>
    private struct PlanKey() {
        internal ulong Hash { get; private set; } = 14695981039346656037;

        // A hash wraps by design.
        internal void Add(int value) => Hash = unchecked((Hash ^ (uint)value) * 1099511628211);

        internal void Add(ReadOnlySpan<int> values) {
            foreach (int value in values)
                Add(value);
        }

        internal void Add(List<Node> nodes, ReadOnlySpan<int> boxes, bool contents = true) {
            Add(nodes.Count);
            Add(boxes);
            foreach (Node node in nodes) {
                Add(node.X);
                Add(node.Y);
                Add(node.Rank);
                Add(TitleOnFrame(node) ? 1 : 0);
                Add(node.Content is null || !contents ? 0 : RuntimeHelpers.GetHashCode(node.Content));
                // The same label wrapped at another width has other rows, whatever its box.
                Add(node.HeaderLines);
                Add(node.Lines.Count);
                foreach (string line in node.Lines)
                    Add(line.Length);
            }
        }

        /// <summary>The drawings inside the boxes by what they hold: a scope laid out again to the same drawing is the same plan.</summary>
        internal void AddContents(List<Node> nodes) {
            foreach (Node node in nodes) {
                if (node.Content is not { } child)
                    continue;
                Add(child.Width);
                Add(child.Height);
                Add(string.GetHashCode(child.Drawing.AsSpan()));
                foreach (SceneShape shape in child.Shapes.Span) {
                    Add(shape.X);
                    Add(shape.Y);
                }
            }
        }

        internal void Add(List<Edge> edges) {
            Add(edges.Count);
            foreach (Edge edge in edges)
                Add(edge.GetHashCode());
        }
    }

    /// <summary>
    /// The plans of a whole graph, by <see cref="PlanKey"/>, whose links between subgraphs found no way in this render after many steps: the
    /// next attempts often come to the same plan, and need not search it again to fail at the same link. Bounded as
    /// <see cref="t_routed"/>.
    /// </summary>
    [ThreadStatic]
    private static List<ulong>? t_shutPlans;

    /// <summary>Keeps a plan that failed after <paramref name="steps"/>, unless the render ran out of them.</summary>
    private static void Failed(ulong plan, long steps) {
        Router.Hold(steps);
        if (steps >= (t_keptFrom ?? KeptFrom) && Router.Spent < Router.StepLimit && (t_shutPlans ??= []).Count < MostRouted)
            t_shutPlans.Add(plan);
    }

    /// <summary>Keeps what a placement routed to, when it took many steps (<see cref="t_routed"/>).</summary>
    private static void Keep(in RoutedPlacement routed, long steps) {
        if (steps >= (t_keptFrom ?? KeptFrom) && (t_routed ??= []).Count < MostRouted)
            t_routed.Add(routed);
    }

    private static bool ArrangeGrid(List<Node> nodes, List<Edge> edges, ReadOnlyMemory<char> direction, ReadOnlyMemory<char> source, int width, out TextScene? scene, List<BoundaryEdge>? boundaryEdges, ref int[] scratch, bool placing, bool tight = false, bool stacked = false) {
        t_tightShort = false;
        scene = null;
        if (t_boxRoom == BoxRoom.Shut || (boundaryEdges is { Count: > 0 } && Router.OutOfSteps()))
            return false;
        int padding = boundaryEdges is { Count: > 0 } || (t_crossed && placing) ? 2 : 0;
        int[] incoming = new int[nodes.Count];
        int[] degrees = new int[nodes.Count];
        // A self-loop has ends of its own, round its box (SelfLoop), not ports on the sides the flow leaves and enters by.
        int loopCount = 0, loopRoom = 0;
        foreach (Edge edge in edges) {
            if (IsLoop(edge)) {
                loopCount = Math.Max(loopCount, LoopCount(edges, edge.From));
                loopRoom = Math.Max(loopRoom, LoopRoom(edges, edge.From, direction.Span.SequenceEqual("LR") || direction.Span.SequenceEqual("RL")));
            }
        }

        var connections = new GraphConnection[edges.Count];
        for (int index = 0; index < edges.Count; index++)
            connections[index] = new(edges[index].From, edges[index].To);
        Span<bool> reversed = edges.Count <= 512 ? stackalloc bool[edges.Count] : new bool[edges.Count];
        LayerRanking ranking = LayeredLayout.RankAcyclic(nodes.Count, connections, reversed);
        int ranks = 1;
        for (int index = 0; index < nodes.Count; index++) {
            nodes[index].Rank = ranking.Ranks.Span[index];
            ranks = Math.Max(ranks, nodes[index].Rank + 1);
        }
        // How many ends each box has on the side the flow leaves by and the one it comes in by.
        foreach (Edge edge in edges) {
            if (IsLoop(edge))
                continue;
            bool against = Against(nodes, edge);
            incoming[against ? edge.From : edge.To]++;
            degrees[against ? edge.To : edge.From]++;
        }

        bool horizontal = direction.Span.SequenceEqual("LR") || direction.Span.SequenceEqual("RL");
        bool reverse = direction.Span.SequenceEqual("RL") || direction.Span.SequenceEqual("BT");
        int[] counts = new int[ranks];
        foreach (Node node in nodes)
            counts[node.Rank]++;
        // Each rank in Mermaid 13's order, and each node's place across its rank, in half slots: centred under its parents, as
        // Mermaid 13's layered layout places them. Working numbers: each node's place (n), each long edge's places next to its ends
        // (2e), room to work in (4n + 6e), each rank's items (n + passes) from their starts (ranks + 1), then the ordering's.
        int n = nodes.Count, e = edges.Count;
        // Placing per box also takes each node's size (n), each edge's label's (e) and each item's middle (n + passes).
        int orderSize = OrderSize(nodes, edges, ranks, out int step, out int passes, placing);
        if (orderSize < 0)
            return false;
        // Class relationships with a multiplicity at an end, placed past that end's marker once the routes are final. A graph with one at
        // both ends of an edge keeps its ranks at least 6 apart, as Mermaid 13's class layout does (`graphSpacing`'s `minRank`).
        bool multiplicities = false, bothEnds = false, besideLabel = false;
        foreach (Edge edge in edges) {
            multiplicities |= edge.ClassEnds && !edge.Deferred && (edge.FromMultiplicity is not null || edge.ToMultiplicity is not null);
            besideLabel |= edge.ClassEnds && !edge.Deferred && edge.Label.Length > 0 && (edge.FromMultiplicity is not null || edge.ToMultiplicity is not null);
            bothEnds |= edge.ClassEnds && edge.FromMultiplicity is not null && edge.ToMultiplicity is not null;
        }
        int fixedSize = (7 * n) + (8 * e) + (placing ? (3 * n) + e + passes : 0), need = fixedSize + n + passes + ranks + 1 + orderSize;
        // Then, with multiplicities, each edge's start and end multiplicity's left cell and row (4e).
        int endLabels = need;
        need += multiplicities ? 4 * e : 0;
        if (scratch.Length < need)
            scratch = new int[need];
        Span<int> place = scratch.AsSpan(0, n), near = scratch.AsSpan(n, 2 * e), work = scratch.AsSpan(n + (2 * e), (4 * n) + (6 * e));
        Span<int> sequence = scratch.AsSpan(fixedSize, n + passes), rankStart = scratch.AsSpan(fixedSize + n + passes, ranks + 1);
        Span<int> orderWork = scratch.AsSpan(fixedSize + n + passes + ranks + 1, orderSize);
        // Each box's width and height in cells, at 2 × node and 2 × node + 1.
        Span<int> boxes = scratch.AsSpan((5 * n) + (8 * e), 2 * n);
        int widest, nodeWidth = 0, nodeHeight = 3;
        Span<int> labelAt = default;
        if (placing) {
            // Each box as wide as its own content, as in Mermaid 13's text output, and placed by Brandes and Köpf with each label's
            // node as wide as its label: `place` and `near` hold cells from the left, not half slots.
            Span<int> size = scratch.AsSpan((7 * n) + (8 * e), n), labelSize = scratch.AsSpan((8 * n) + (8 * e), e), at = scratch.AsSpan((8 * n) + (9 * e), n + passes);
            if (!Sized(nodes, edges, degrees, incoming, horizontal, loopCount > 0, boxes, out nodeHeight))
                return false;
            // A node with self-loops takes their room each side of it, as Mermaid 13's grid reserves it.
            Span<int> loopSide = scratch.AsSpan((9 * n) + (9 * e) + passes, n);
            for (int index = 0; index < n; index++) {
                loopSide[index] = loopCount > 0 ? LoopRoom(edges, index, horizontal) : 0;
                size[index] = boxes[(2 * index) + (horizontal ? 1 : 0)] + (2 * loopSide[index]);
            }
            for (int index = 0; index < e; index++) {
                Edge edge = edges[index];
                (int labelWidth, int labelHeight) = EdgeLabelSize(edge.Label);
                // Mermaid's label node: the label and a cell of patch each side along a row.
                labelSize[index] = stacked ? int.MinValue : edge.Label.Length == 0 ? 0 : horizontal ? labelHeight : labelWidth + 2;
            }
            Order(nodes, edges, ranks, step, sequence, rankStart, orderWork, size, labelSize, Spacing(tight), 2, at);
            Placed(nodes, edges, ranks, sequence, rankStart, at, size, loopSide, horizontal, place, near, labelSize, out widest);
            labelAt = labelSize;
            if (boundaryEdges is { Count: > 0 })
                Face(nodes, edges, boundaryEdges, ranks, boxes, horizontal, Spacing(tight), place, near, labelAt, ref widest);
        }
        else {
            Order(nodes, edges, ranks, step, sequence, rankStart, orderWork, default, default, 0, 0, default);
            Centred(nodes, edges, ranks, sequence, rankStart, place, near, work, out widest);
        }
        var routes = new RoutedEdge[edges.Count];
        int slots = Math.Max(Folds.Max(counts), ((widest + 1) / 2) + 1);
        int longEdges = 0;
        foreach (Edge edge in edges) {
            if (nodes[edge.To].Rank - nodes[edge.From].Rank != 1 && !IsLoop(edge))
                longEdges++;
        }
        int columns = horizontal ? ranks : slots;
        int longestLabel = 0, labelRows = 0;
        foreach (Edge edge in edges) {
            (int labelWidth, int rowsOfLabel) = EdgeLabelSize(edge.Label);
            longestLabel = Math.Max(longestLabel, labelWidth);
            labelRows = Math.Max(labelRows, edge.Label.Length > 0 ? rowsOfLabel : 0);
        }
        bool entityRelationships = false;
        foreach (Edge edge in edges)
            entityRelationships |= edge.Relation == RelationKind.EntityRelationship;
        // The widest label at the end of a class relationship.
        int endLabelWidth = 0;
        if (multiplicities) {
            foreach (Edge edge in edges)
                endLabelWidth = Math.Max(endLabelWidth, Math.Max(TerminalCells.Measure(edge.FromMultiplicity ?? string.Empty), TerminalCells.Measure(edge.ToMultiplicity ?? string.Empty)));
        }
        // Placing an LR flowchart, each gap between ranks is as wide as the labels in it need (below); the others take the widest.
        bool gapsByLabel = placing && horizontal;
        int looser = t_roomy && !tight ? 1 : 0;
        int gap = horizontal ? Math.Max(6 + looser - (tight ? TightRank : 0), gapsByLabel ? 0 : longestLabel + 6) : 4 + looser;
        // An end label runs along its edge, past the end's marker, short of the box across.
        if (horizontal && endLabelWidth > 0)
            gap = Math.Max(gap, endLabelWidth + 3);
        // Cardinality marks take room at each end, outside the label's gap.
        if (horizontal && entityRelationships)
            gap = Math.Max(gap, placing ? 11 : Math.Max(11, longestLabel + 14));
        if (horizontal && !placing && longEdges > 0)
            gap = Math.Max(gap, (longEdges * 2) + 3);
        // A gap that would need more columns than that is too crowded for tracks to help: it keeps its width.
        if (horizontal && !placing && Tracks(nodes, edges, ranks) + 3 is var tracks && tracks <= MostTracks)
            gap = Math.Max(gap, tracks);
        // A TB graph's self-loops go right of their boxes, with the node spacing past them.
        if (!horizontal && loopRoom > 0 && !placing)
            gap = Math.Max(gap, loopRoom + 2);
        int horizontalMargin = (horizontal && longEdges > 0 ? gap : 0) + padding;
        int reserve = horizontal ? 0 : longEdges * 2;
        int labelReserve = 0;
        if (!horizontal) {
            foreach (Edge edge in edges)
                labelReserve = Math.Max(labelReserve, EdgeLabelSize(edge.Label).Width);
        }
        int roomWidth = 0;
        if (!placing) {
            nodeWidth = (width - Math.Max(reserve, labelReserve) - (gap * (columns - 1)) - (horizontalMargin * 2)) / columns;
            // An entity table is as wide as its columns, which never wrap, as in Mermaid 13.
            Span<int> columnWidths = stackalloc int[TableColumns];
            int widestTable = 0;
            foreach (Node node in nodes) {
                if (IsTable(node))
                    widestTable = Math.Max(widestTable, TableWidths(node, TableHeaderWidth(node), columnWidths));
            }
            if (!AnyContent(nodes))
                nodeWidth = Math.Min(Math.Max(AnyClass(nodes) ? MostCellWidth + 2 : MostCellWidth, widestTable), nodeWidth);
            if (nodeWidth < Math.Max(5, widestTable))
                return false;
            int desiredWidth = Math.Max(5, widestTable), words = 0;
            foreach (Node node in nodes) {
                if (node.Content is { } child)
                    desiredWidth = Math.Max(desiredWidth, child.Width + 4);
                if (IsTable(node))
                    continue;
                words = Math.Max(words, WordWidth(node, ShapePadding(node.Shape)));
                foreach (Range line in node.Label.AsSpan().Split('\n')) {
                    int cells = TerminalCells.Measure(node.Label.AsSpan()[line]);
                    if (node.WrapWidth > 0)
                        cells = WrappedWidth(node.Label.AsSpan()[line], node.WrapWidth);
                    desiredWidth = Math.Max(desiredWidth, Diamond(node) ? (cells * 2) + 3 : cells + ShapePadding(node.Shape));
                }
            }

            roomWidth = nodeWidth;
            // A scope narrower than a word that the whole drawing's columns hold (t_columns) breaks it only in the last attempt
            // (t_breakWords): until then the drawing fails here, so that it is drawn wider, placed, with CellsTooWide, as Mermaid 13 draws
            // it too wide (ASCII_TOO_WIDE) rather than break the word. A word wider than all the columns breaks, as Mermaid 13 wraps it.
            if (words > width && words <= t_columns && !t_breakWords) {
                t_wordsWidened = true;
                return false;
            }
            // Every box is at least as wide as the longest word of any label, so a label wraps only between words; a drawing that is
            // then wider than the columns is turned or drawn wider, and breaks words only when it fits no other way (t_breakWords).
            nodeWidth = KeepWords(Math.Min(nodeWidth, desiredWidth), Math.Min(words, width));
            foreach (Node node in nodes) {
                if (node.Content is { } child && child.Width + 4 > nodeWidth)
                    return false;
                if (nodeWidth <= ShapePadding(node.Shape))
                    return false;
                bool table = IsTable(node);
                ReadOnlySpan<char> named = table ? TableHeader(node) : node.Label;
                int header = HeaderSourceLines(node), sourceLine = 0;
                foreach (Range line in named.Split('\n')) {
                    ReadOnlySpan<char> remaining = named[line];
                    do {
                        int labelWidth = Diamond(node) ? Math.Max(1, (nodeWidth - 3) / 2) : Math.Max(1, nodeWidth - ShapePadding(node.Shape));
                        int length = TerminalCells.WrapLength(remaining, labelWidth, out int consumed);
                        if (consumed == 0 && !remaining.IsEmpty)
                            return false;
                        node.Lines.Add(remaining[..length].ToString());
                        remaining = remaining[consumed..];
                    }
                    while (!remaining.IsEmpty);
                    if (!table && node.Shape is ShapeKind.Class or ShapeKind.Entity)
                        Rules(node, ++sourceLine, header);
                }
                // A table: its name, a rule, and a row for each attribute.
                if (table) {
                    node.HeaderLines = node.Lines.Count;
                    nodeHeight = Math.Max(nodeHeight, node.Lines.Count + node.Table!.Count + 3);
                }

                nodeHeight = Math.Max(nodeHeight, Diamond(node) ? (node.Lines.Count * 3) + 2 : node.Lines.Count + 2 + BlankRows(node));
                if (node.Figure)
                    nodeHeight = Math.Max(nodeHeight, node.Lines.Count + FigureRows);
                if (node.Content is { } content)
                    nodeHeight = Math.Max(nodeHeight, content.Height + node.Lines.Count + 3);
                if (node.HeaderLines > 0)
                    nodeHeight = Math.Max(nodeHeight, node.Lines.Count + 2 + RuleRows(node));
                if (node.Shape is ShapeKind.Circle or ShapeKind.DoubleCircle) {
                    nodeHeight = Math.Max(nodeHeight, ((nodeWidth + 1) / 2) + (node.Shape == ShapeKind.DoubleCircle ? 2 : 0));
                }
            }

            // Each edge end has a port of its own on its side of the box, a cell apart where there is room.
            int ports = 1;
            for (int index = 0; index < nodes.Count; index++)
                ports = Math.Max(ports, PortsOf(nodes[index], degrees[index], incoming[index]));
            if (horizontal)
                nodeHeight = Math.Max(nodeHeight, (2 * ports) + 1);
            else
                nodeWidth = Math.Max(nodeWidth, Math.Max(ports + 2, Math.Min(roomWidth, (2 * ports) + 1)));
            // A self-loop's two ends are two cells apart along the side it goes on, four from the next loop's.
            if (horizontal)
                nodeWidth = Math.Max(nodeWidth, (4 * loopCount) + 1);
            else
                nodeHeight = Math.Max(nodeHeight, (4 * loopCount) + 1);
        }
        if (!placing) {
            for (int index = 0; index < n; index++) {
                int ends = Math.Max(3, (2 * PortsOf(nodes[index], degrees[index], incoming[index])) + 1);
                boxes[2 * index] = StateCircle(nodes[index]) ? horizontal ? 3 : Math.Min(nodeWidth, ends) : nodeWidth;
                boxes[(2 * index) + 1] = StateCircle(nodes[index]) ? horizontal ? Math.Min(nodeHeight, ends) : 3 : nodeHeight;
            }
        }
        int rowGap = 3;
        // An LR graph's self-loops go below their boxes, with the node spacing past them.
        if (horizontal && loopRoom > 0 && !placing)
            rowGap = Math.Max(rowGap, loopRoom + 2);
        // Where the boxes and the passing edges are across the flow, which gives the ports; then the room between each two ranks.
        for (int index = 0; index < n; index++) {
            int across = placing ? place[index] : horizontal ? (place[index] * (nodeHeight + rowGap) / 2) + ((nodeHeight - boxes[(2 * index) + 1]) / 2)
                : (place[index] * (nodeWidth + gap) / 2) + ((nodeWidth - boxes[2 * index]) / 2);
            (nodes[index].X, nodes[index].Y) = horizontal ? (0, across) : (across, 0);
        }
        for (int index = 0; index < near.Length && !placing; index++)
            near[index] = near[index] == int.MinValue ? int.MinValue : near[index] * (horizontal ? nodeHeight + rowGap : nodeWidth + gap) / 2;
        Ports(nodes, edges, routes, boxes, horizontal, reverse, near);
        RankGap[] gaps = t_rankGaps is { } keptGaps && keptGaps.Length >= ranks ? keptGaps : t_rankGaps = new RankGap[Math.Max(16, 2 * ranks)];
        EdgeTurns[] edgeTurns = t_edgeTurns is { } keptTurns && keptTurns.Length >= e ? keptTurns : t_edgeTurns = new EdgeTurns[Math.Max(16, 2 * e)];
        // Mermaid 13's rank spacing on the cell grid is 4, half of it each side of a label, and 6 where both ends of an edge have marks
        // or labels of their own (`ENDS_GAP` in diagram-er's prepare.ts, `minRank` in diagram-class's); an edge with nothing else in its gap
        // is a line, a line and an arrowhead here. Along an LR graph the gaps are wider, for a line cell and a blank each side of the label.
        bool wideEnds = entityRelationships || bothEnds || besideLabel;
        int leastGap = horizontal ? gap : (entityRelationships || bothEnds ? 6 : 3) + looser;
        RankGaps(nodes, edges, routes, near, labelAt, horizontal, leastGap,
            horizontal ? (entityRelationships ? 7 : 5) - (tight ? TightRank : 0) : wideEnds ? 3 : 2, entityRelationships ? 1 : 0, stacked, gaps.AsSpan(0, ranks), edgeTurns.AsSpan(0, e));
        int verticalMargin = (!horizontal && longEdges > 0 ? 3 : 0) + padding;
        int canvasWidth = (columns * nodeWidth) + ((columns - 1) * gap) + reserve + (horizontalMargin * 2);
        int rows = horizontal ? slots : ranks;
        int nodeAreaHeight = placing && horizontal ? widest : (rows * nodeHeight) + ((rows - 1) * rowGap);
        // Each rank's place along the flow, but for an LR graph on the uniform grid: an LR rank's left, a TB rank's top.
        Span<int> rankLeft = work.Slice(e, ranks), rankSize = work.Slice(e + ranks, ranks);
        if (placing || !horizontal) {
            // Each rank as large as its largest box, the others centred in it, as Mermaid 13's ranks are.
            rankSize.Clear();
            for (int index = 0; index < n; index++) {
                int rank = reverse ? ranks - nodes[index].Rank - 1 : nodes[index].Rank;
                rankSize[rank] = Math.Max(rankSize[rank], boxes[(2 * index) + (horizontal ? 0 : 1)]);
            }
            for (int index = 0; index < e; index++) {
                if (edgeTurns[index].LabelRank is >= 0 and int among) {
                    // Along a row a label has a cell of patch each side, as Mermaid's label node.
                    (int labelWidth, int labelHeight) = EdgeLabelSize(edges[index].Label);
                    int rank = reverse ? ranks - among - 1 : among;
                    rankSize[rank] = Math.Max(rankSize[rank], horizontal ? labelWidth + 2 : labelHeight);
                }
            }
        }
        if (placing) {
            // Across: as wide as the placement; along an LR graph, its ranks and the gaps between them.
            int most = Math.Min(width, Mermaid.Diagrams.MermaidLimits.TextLimits.Cells / (widest + (2 * verticalMargin) + (2 * longEdges)));
            canvasWidth = (horizontal ? Along(rankSize, rankLeft, gaps, tight ? most - (2 * horizontalMargin) : int.MaxValue) : widest) + (horizontalMargin * 2);
        }
        else if (!horizontal && edges.Count > 0) {
            canvasWidth = Math.Max(canvasWidth, (columns * nodeWidth) + ((columns - 1) * gap) + longestLabel);
        }

        // Room at both sides for the labels of the edges that cross a subgraph's frame; what they leave is trimmed.
        if (placing && AnyContent(nodes)) {
            int room = BoundaryRoom(boundaryEdges, width - canvasWidth);
            horizontalMargin += room;
            canvasWidth += 2 * room;
        }
        if (!horizontal)
            nodeAreaHeight = Along(rankSize, rankLeft, gaps, Math.Min(Mermaid.Diagrams.MermaidLimits.TextLimits.Rows, Mermaid.Diagrams.MermaidLimits.TextLimits.Cells / canvasWidth) - (verticalMargin * 2));

        // Puts the ranks one after another along the flow and returns the cells they take, with fewer tracks when those are more than `room`.
        int Along(ReadOnlySpan<int> size, Span<int> start, Span<RankGap> gaps, int room) {
            int along = 0;
            foreach (int rank in size)
                along += rank;
            FitGaps(gaps[..(ranks - 1)], leastGap, room - along);
            along = 0;
            for (int r = 0; r < ranks; r++) {
                start[r] = along;
                along += size[r] + (r + 1 < ranks ? gaps[reverse ? ranks - 2 - r : r].Total : 0);
            }
            return along;
        }
        int canvasHeight = nodeAreaHeight + (verticalMargin * 2) + (horizontal ? longEdges * 2 : 0);
        if (!Mermaid.Diagrams.MermaidLimits.FitsPlan(canvasWidth, canvasHeight, width)) {
            Mermaid.Diagrams.MermaidLimits.Refuse(canvasWidth, canvasHeight);
            // A tight layout saves at most a cell per gap between ranks along an LR graph, each side of its label, and the tracks its
            // edges can share there, and a cell per item across the ranks: past that, placing it again cannot fit.
            if (placing && !tight) {
                int along = (2 * TightRank * (ranks - 1)) + SharedTracks(gaps.AsSpan(0, ranks)), across = rankStart[ranks] * TightNode;
                int least = canvasWidth - (horizontal ? along : across), leastHeight = canvasHeight - (horizontal ? across : 0);
                t_tightShort = !Mermaid.Diagrams.MermaidLimits.FitsPlan(least, leastHeight, width);
            }
            return false;
        }
        // The router's grid is the canvas with room around it for routes that go round; the drawing keeps what is used.
        // The margin never takes the drawing past the size limit, so what fits now still fits once routed: a drawing too large is
        // refused above, before any route is searched.
        int marginX = Math.Min(16, 2 + (2 * edges.Count)), marginY = marginX;
        // An ER label is written across its line, as Mermaid 13 writes it, or beside a self-relationship's loop: room for it
        // beside a box at the edge.
        if (!horizontal && entityRelationships)
            marginX = Math.Max(marginX, longestLabel + 4);
        // A class relationship's end label beside its line, which may leave the box at the edge.
        if (!horizontal && endLabelWidth > 0)
            marginX = Math.Max(marginX, endLabelWidth + 2);
        // Room for the last box's self-loops, which the uniform grid places past the boxes.
        if (horizontal)
            marginY = Math.Max(marginY, loopRoom + 1);
        else
            marginX = Math.Max(marginX, loopRoom + 1);
        // Labels that got no room across go beside their lines, on either side: what is then too wide is refused once it is drawn.
        bool beside = stacked && placing;
        (int planWidth, int planHeight) = Mermaid.Diagrams.MermaidLimits.PlanLimits(width);
        marginX = beside ? Math.Max(marginX, longestLabel + 4) : Math.Min(marginX, (planWidth - canvasWidth) / 2);
        marginY = Math.Min(marginY, (planHeight - canvasHeight) / 2);
        while (!Mermaid.Diagrams.MermaidLimits.FitsPlan(canvasWidth + (2 * marginX), canvasHeight + (2 * marginY), beside ? canvasWidth + (2 * marginX) : width))
            _ = marginX >= marginY ? marginX-- : marginY--;
        // The bound the router's cells rest on: the canvas passed the same limits above, so neither margin is below 0 (the loop ends
        // at the canvas itself), and every box, port and route lies on the canvas or its margin. A margin below 0 would put boxes
        // above or left of the grid, and their cells outside its arrays.
        Debug.Assert(marginX >= 0 && marginY >= 0, "The margin was taken from another limit than the canvas.");
        int gridWidth = canvasWidth + (2 * marginX), gridHeight = canvasHeight + (2 * marginY);
        // Where each gap starts along the flow, from the first rank's side of it.
        Span<int> gapStart = work.Slice(e + (2 * ranks), ranks);
        for (int r = 0; r < ranks; r++) {
            int rank = reverse ? ranks - r - 1 : r;
            gapStart[r] = !horizontal ? reverse ? -(rankLeft[rank] + verticalMargin + marginY - 1) : rankLeft[rank] + work[e + ranks + rank] + verticalMargin + marginY
                : (placing ? rankLeft[rank] : rank * (nodeWidth + gap)) + horizontalMargin + marginX;
            if (horizontal)
                gapStart[r] = reverse ? -(gapStart[r] - 1) : gapStart[r] + (placing ? work[e + ranks + rank] : nodeWidth);
        }
        int shiftX = horizontalMargin + marginX, shiftY = verticalMargin + marginY;
        for (int index = 0; index < nodes.Count; index++) {
            Node node = nodes[index];
            int rank = reverse ? ranks - node.Rank - 1 : node.Rank;
            if (horizontal) {
                node.X = (placing ? rankLeft[rank] + ((work[e + ranks + rank] - boxes[2 * index]) / 2) : (rank * (nodeWidth + gap)) + ((nodeWidth - boxes[2 * index]) / 2)) + shiftX;
                node.Y += shiftY;
            }
            else {
                node.X += shiftX;
                node.Y = rankLeft[rank] + ((work[e + ranks + rank] - boxes[(2 * index) + 1]) / 2) + shiftY;
            }
        }
        // The ports, on the boxes in their places.
        for (int index = 0; index < e; index++) {
            Edge edge = edges[index];
            if (edge.Deferred || IsLoop(edge))
                continue;
            ref RoutedEdge route = ref routes[index];
            (route.X1, route.Y1) = At(edge.From, route.X1, route.Y1, route.Start, boxes);
            (route.X2, route.Y2) = At(edge.To, route.X2, route.Y2, (route.End + 2) & 3, boxes);
        }

        (int X, int Y) At(int index, int x, int y, int side, ReadOnlySpan<int> boxes) {
            return side switch {
                0 => (x + shiftX, nodes[index].Y - 1),
                1 => (nodes[index].X + boxes[2 * index], y + shiftY),
                2 => (x + shiftX, nodes[index].Y + boxes[(2 * index) + 1]),
                _ => (nodes[index].X - 1, y + shiftY),
            };
        }

        bool alone = boundaryEdges is null or { Count: 0 };
        ulong placed = 0;
        {
            var plan = new PlanKey();
            plan.Add((Mermaid.Diagrams.MermaidLimits.t_largeText ? 1 : 0) | (horizontal ? 2 : 0) | (reverse ? 4 : 0) | (placing ? 8 : 0) | (stacked ? 16 : 0) | (!alone && t_frames is null ? 32 : 0));
            plan.Add([gridWidth, gridHeight, canvasWidth, canvasHeight, marginX, marginY, padding, shiftX, shiftY, ranks]);
            plan.Add(nodes, boxes, alone);
            if (!alone)
                plan.AddContents(nodes);
            plan.Add(edges);
            // Each link's ports, its tracks, and where it and its label pass the ranks between.
            plan.Add(MemoryMarshal.Cast<RoutedEdge, int>(routes));
            plan.Add(MemoryMarshal.Cast<EdgeTurns, int>(edgeTurns.AsSpan(0, e)));
            plan.Add(MemoryMarshal.Cast<RankGap, int>(gaps.AsSpan(0, ranks - 1)));
            plan.Add(gapStart);
            if (placing || !horizontal) {
                plan.Add(rankLeft);
                plan.Add(rankSize);
            }
            plan.Add(labelAt);
            if (!labelAt.IsEmpty)
                plan.Add(near);
            placed = plan.Hash;
        }
        if (!alone && t_shutPlans?.Contains(placed) == true) {
            t_reused++;
            return false;
        }
        if (alone && t_routed is not null) {
            foreach (RoutedPlacement routed in t_routed) {
                if (routed.Placement != placed || !ReferenceEquals(routed.First, nodes[0]))
                    continue;
                t_reused++;
                t_straightRoutes += routed.StraightRoutes;
                if (!Mermaid.Diagrams.MermaidLimits.FitsGraph(routed.Width, routed.Height, width) || routed.Scene is null)
                    return false;
                foreach (Node node in nodes) {
                    node.X -= routed.MinX;
                    node.Y -= routed.MinY;
                }
                scene = routed.Scene;
                return true;
            }
        }
        long stepsBefore = Router.Spent;
        int straightBefore = t_straightRoutes;
        var routeCells = new List<int>();
        var router = new Router(gridWidth, gridHeight, edges.Count, !horizontal && Dense(edges, n));
        try {
            for (int index = 0; index < n; index++)
                router.Box(nodes[index].X, nodes[index].Y, boxes[2 * index], boxes[(2 * index) + 1]);
            // Where each edge passes the ranks between its ends, as placed: its label node, or a long edge's bend beside its from end.
            // Mermaid 13 runs an edge through these, so that the room the placement kept beside them is the edge's.
            int shift = horizontal ? shiftY : shiftX;
            for (int index = 0; index < labelAt.Length; index++) {
                int at = labelAt[index] != int.MinValue ? labelAt[index] : Math.Abs(nodes[edges[index].From].Rank - nodes[edges[index].To].Rank) > 1 ? near[2 * index] : int.MinValue;
                labelAt[index] = at == int.MinValue ? int.MinValue : at + shift;
            }
            for (int index = 0; index < edges.Count; index++) {
                if (!edges[index].Deferred) {
                    // A port and the cell before it belong to its edge: the route leaves and arrives straight.
                    RoutedEdge route = routes[index];
                    router.Reserve(route.X1, route.Y1, index + 1);
                    router.Reserve(route.X1 + Router.Dx(route.Start), route.Y1 + Router.Dy(route.Start), index + 1);
                    router.Reserve(route.X2, route.Y2, index + 1);
                    router.Reserve(route.X2 - Router.Dx(route.End), route.Y2 - Router.Dy(route.End), index + 1);
                }
            }
            // Self-loops first: each has its own place round its box, which the other routes keep off.
            for (int index = 0; index < edges.Count && loopCount > 0; index++) {
                if (IsLoop(edges[index]) && !SelfLoop(router, nodes, edges, index, boxes, horizontal, ref routes[index], routeCells, gridWidth))
                    return false;
            }
            for (int index = 0; index < edges.Count; index++) {
                Edge edge = edges[index];
                if (edge.Deferred || IsLoop(edge))
                    continue;
                ref RoutedEdge route = ref routes[index];
                route.First = routeCells.Count;
                EdgeTurns turn = edgeTurns[index];
                int firstTurn = Turn(TrackCell(gaps, gapStart, turn.FirstPart, turn.FirstTrack), turn.FirstPart), lastTurn = Turn(TrackCell(gaps, gapStart, turn.LastPart, turn.LastTrack), turn.LastPart);
                int labelRank = reverse ? ranks - turn.LabelRank - 1 : turn.LabelRank;
                int middle = turn.LabelRank >= 0 ? rankLeft[labelRank] + ((rankSize[labelRank] - 1) / 2) + (horizontal ? shiftX : shiftY)
                    : turn.LabelGap < 0 ? ((horizontal ? route.X1 : route.Y1) + (horizontal ? route.X2 : route.Y2)) / 2
                    : Turn(gapStart[turn.LabelGap] + gaps[turn.LabelGap].Above + ((gaps[turn.LabelGap].Label - 1) / 2), 0);
                // Between two ports on one row a labelled edge of neighbouring ranks runs straight, the label on it.
                bool level = horizontal && route.Y1 == route.Y2 && Math.Abs(nodes[edge.From].Rank - nodes[edge.To].Rank) == 1;
                int via = level || labelAt.IsEmpty || labelAt[index] == int.MinValue ? int.MinValue : labelAt[index];
                int from = horizontal ? route.Y1 : route.X1, to = horizontal ? route.Y2 : route.X2;
                if (via != int.MinValue && (Math.Abs(via - from) <= (from == to ? 2 : 1) || Math.Abs(via - to) <= 1))
                    via = int.MinValue;
                if (!router.TryTracks(index + 1, route, horizontal, firstTurn >= 0 ? firstTurn : lastTurn, via, lastTurn, routeCells)
                    && (level || !Through(router, index, route, labelAt, horizontal, middle, firstTurn, lastTurn, routeCells))
                    && !router.TryRoute(index + 1, route.X1, route.Y1, route.Start, route.X2, route.Y2, route.End, routeCells, firstTurn >= 0 ? firstTurn : lastTurn, !horizontal)) {
                    routeCells.RemoveRange(route.First, routeCells.Count - route.First);
                    Straight(routeCells, gridWidth, route);
                    t_straightRoutes += edges[index].Invisible ? 0 : 1;
                }
                route.Count = routeCells.Count - route.First;
                router.Use(routeCells, route.First, route.Count);
                route.LabelX = -1;
                if (edge.Label.Length > 0) {
                    (int labelWidth, int labelHeight) = EdgeLabelSize(edge.Label);
                    router.Label(routeCells, route.First, route.Count, labelWidth, labelHeight, edge.Relation == RelationKind.EntityRelationship ? 2 : 0, ref route, placing && !stacked ? middle : -1, horizontal);
                    // A label with no room on or beside its route cannot be drawn: stop before routing the rest.
                    if (route.LabelX < 0)
                        return false;
                }
            }
            if (multiplicities && !PlaceMultiplicities(router, nodes, edges, routes, routeCells, gridWidth, scratch, (5 * n) + (8 * e), endLabels))
                return false;
        }
        finally {
            router.Release();
        }

        // A place along the flow as a row or a column: a BT or RL graph's are counted from the far side.
        int Turn(int cell, int part) {
            return part < 0 ? -1 : reverse ? -cell : cell;
        }

        // Keep what is drawn: the boxes, the routes and their labels (and the padding boundary edges route in).
        int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
        for (int index = 0; index < n; index++) {
            Node node = nodes[index];
            minX = Math.Min(minX, node.X);
            minY = Math.Min(minY, node.Y);
            maxX = Math.Max(maxX, node.X + boxes[2 * index] - 1);
            maxY = Math.Max(maxY, node.Y + boxes[(2 * index) + 1] - 1);
        }
        foreach (int cell in routeCells) {
            minX = Math.Min(minX, cell % gridWidth);
            maxX = Math.Max(maxX, cell % gridWidth);
            minY = Math.Min(minY, cell / gridWidth);
            maxY = Math.Max(maxY, cell / gridWidth);
        }
        // Each multiplicity's cells, from its left cell along its row.
        for (int index = 0; index < 2 * edges.Count && multiplicities; index++) {
            int at = endLabels + (2 * index);
            if (scratch[at] < 0)
                continue;
            Edge edge = edges[index / 2];
            minX = Math.Min(minX, scratch[at]);
            minY = Math.Min(minY, scratch[at + 1]);
            maxX = Math.Max(maxX, scratch[at] + TerminalCells.Measure(index % 2 == 0 ? edge.FromMultiplicity : edge.ToMultiplicity) - 1);
            maxY = Math.Max(maxY, scratch[at + 1]);
        }
        for (int index = 0; index < edges.Count; index++) {
            if (!edges[index].Deferred && routes[index].LabelX >= 0) {
                minY = Math.Min(minY, routes[index].LabelY);
                (int labelWidth, int labelHeight) = EdgeLabelSize(edges[index].Label);
                maxY = Math.Max(maxY, routes[index].LabelY + labelHeight - 1);
                minX = Math.Min(minX, routes[index].LabelX);
                maxX = Math.Max(maxX, routes[index].LabelX + labelWidth - 1);
            }
        }
        if (padding > 0) {
            minX = Math.Min(minX, marginX);
            minY = Math.Min(minY, marginY);
            maxX = Math.Max(maxX, marginX + canvasWidth - 1);
            maxY = Math.Max(maxY, marginY + canvasHeight - 1);
        }
        if (!horizontal && !placing && AnyLabel(edges))
            maxX = Math.Max(maxX, minX + canvasWidth - 1);
        canvasWidth = maxX - minX + 1;
        canvasHeight = maxY - minY + 1;
        bool fits = Mermaid.Diagrams.MermaidLimits.FitsGraph(canvasWidth, canvasHeight, width);
        if (!fits) {
            if (!alone || Router.Spent - stepsBefore < (t_keptFrom ?? KeptFrom))
                return false;
            // Past the size limit at any width. One only too wide for this width is drawn and kept, as the next attempt is often wider.
            if (canvasWidth > Mermaid.Diagrams.MermaidLimits.TextLimits.Columns || !Mermaid.Diagrams.MermaidLimits.FitsText(canvasWidth, canvasHeight)) {
                Keep(new(nodes[0], placed, null, canvasWidth, canvasHeight, 0, 0, t_straightRoutes - straightBefore), Router.Spent - stepsBefore);
                return false;
            }
        }
        var canvas = new Canvas(canvasWidth, canvasHeight) { Flows = true, Across = horizontal };
        foreach (Node node in nodes) {
            node.X -= minX;
            node.Y -= minY;
        }

        for (int index = 0; index < edges.Count; index++) {
            Edge edge = edges[index];
            if (edge.Deferred)
                continue;
            RoutedEdge route = routes[index];
            int firstStroke = canvas.StrokeCount;
            if (!edge.Invisible)
                Draw(canvas, routeCells, route, gridWidth, minX, minY, edge.Dotted, edge.Thick);
            int last = routeCells[route.First + route.Count - 1];
            if (edge.Arrow)
                canvas.End((last % gridWidth) - minX, (last / gridWidth) - minY, route.End switch { 0 => '▲', 1 => '▶', 2 => '▼', _ => '◀' }, edge.ToMark);
            int start = routeCells[route.First];
            if (edge.FromArrow)
                canvas.End((start % gridWidth) - minX, (start / gridWidth) - minY, route.Start switch { 0 => '▼', 1 => '◀', 2 => '▲', _ => '▶' }, edge.FromMark);
            if (edge.Label.Length > 0)
                DrawEdgeLabel(canvas, route.LabelX - minX, route.LabelY - minY, edge.Label);
            canvas.Link(edge, firstStroke, placed: multiplicities);
            if (multiplicities && scratch[endLabels + (4 * index)] is >= 0 and int fromX)
                canvas.Label(fromX - minX, scratch[endLabels + (4 * index) + 1] - minY, edge.FromMultiplicity!);
            if (multiplicities && scratch[endLabels + (4 * index) + 2] is >= 0 and int toX)
                canvas.Label(toX - minX, scratch[endLabels + (4 * index) + 3] - minY, edge.ToMultiplicity!);
        }

        for (int index = 0; index < n; index++)
            canvas.Node(nodes[index], boxes[2 * index], boxes[(2 * index) + 1]);
        for (int index = 0; index < n; index++) {
            // In the middle of its frame, under its title.
            Node node = nodes[index];
            if (node.Content is { } child)
                canvas.Include(child, node.X + ((boxes[2 * index] - child.Width) / 2), node.Y + ContentTop(node));
        }

        if (boundaryEdges is not null) {
            ClassRelationEnds?[]? classEnds = t_boundaryClasses is { } aside && ReferenceEquals(aside.Edges, boundaryEdges) ? aside.Ends : null;
            for (int i = 0; i < boundaryEdges.Count; i++) {
                Router.t_linksLeft = boundaryEdges.Count - i;
                if (canvas.RouteBoundary(boundaryEdges[i], ends: classEnds?[i]))
                    continue;
                Failed(placed, Router.Spent - stepsBefore);
                if (t_boxRoom == BoxRoom.Usual && placing && Router.Spent - stepsBefore >= KeptFrom && Router.Spent < Router.StepLimit)
                    t_boxRoom = BoxRoom.Shut;
                return false;
            }
        }

        if (boundaryEdges is not null && !Titled(canvas))
            return false;
        // The room kept for the edges that cross a subgraph's frame, where none went: Mermaid 13 trims the blank margin off its text
        // drawing too (`finish` in shared/ascii/diagram.ts).
        if (boundaryEdges is { Count: > 0 } && AnyContent(nodes))
            canvas.Crop();
        if (!canvas.TryBuild(out string text))
            return false;
        scene = canvas.Scene(source, text);
        if (alone)
            Keep(new(nodes[0], placed, scene, canvasWidth, canvasHeight, minX, minY, t_straightRoutes - straightBefore), Router.Spent - stepsBefore);
        if (!fits)
            scene = null;
        return fits;
    }

    /// <summary>What the layout of a scope reads besides the graph: the scope (-1 for the whole graph), its columns, the direction it inherits and the attempt.</summary>
    private readonly record struct ScopeKey(int Scope, int Columns, int Direction, bool Widen, bool Tight, bool ColumnsOnly, int EdgeRoom);
    /// <summary>A scope's drawing, or that it has none, and how many scopes in it fell to the uniform grid and edges to a straight route.
    /// The titles are the one-line ones of the subgraphs in it, in the order of their nesting, which <see cref="Titled"/> writes last of all.</summary>
    private readonly record struct ScopeDrawing(bool Drawn, TextScene? Scene, int UniformGrids, int StraightRoutes, string?[]? Titles);
    /// <summary>What laying a scope out counts for besides the cells of its drawing (<see cref="Router.ScopeLimit"/>).</summary>
    private const int ScopeWork = 1024;

    /// <summary>What each node in a scope, at any depth, counts for: its layout is cleared and its links are looked through at every level round it.</summary>
    private const int NodeWork = 16;

    /// <summary>
    /// The most cells the scope drawings kept in one layout hold together. A nested scope is asked for in as many widths as there are
    /// ways to share the columns round it, so without its drawings the work would double with every level or two.
    /// </summary>
    private const long MostKeptCells = 1 << 26;

    /// <summary>
    /// Lays out a graph with subgraphs, each subgraph's content first. With <paramref name="frameRoom"/>, a subgraph that an edge from
    /// outside crosses keeps room inside its frame (<see cref="t_crossed"/>), as Mermaid 13's layered layout keeps it; journey and
    /// timeline sections, which Mermaid 13's text output draws as rows and columns, not frames, keep their frames tight.
    /// </summary>
    internal static bool ArrangeCompound(List<Node> allNodes, List<Edge> allEdges, ReadOnlyMemory<char> direction, ReadOnlyMemory<char> source, int width, out TextScene? scene, bool frameRoom = true) {
        bool outer = t_crossingPorts;
        int straight = t_straightRoutes, uniform = t_uniformGrid;
        try {
            t_crossingPorts = frameRoom && CrossingPorts(allNodes, allEdges);
            bool drawn = ArrangeFramed(allNodes, allEdges, direction, source, width, out scene, frameRoom);
            int asked = t_requestedWidth > 0 ? t_requestedWidth : width;
            // With more columns than asked, smaller boxes have been tried in those asked for.
            if (!t_crossingPorts || (drawn && (width > asked || scene!.Width <= asked || Router.OneTry)))
                return drawn;
            // Not drawn, or wider than asked: with boxes sized for the links of their own scope alone it may fit.
            (TextScene? wide, int wideStraight, int wideUniform) = (scene, t_straightRoutes, t_uniformGrid);
            t_crossingPorts = false;
            (t_straightRoutes, t_uniformGrid) = (straight, uniform);
            foreach (Node node in allNodes)
                node.Content = null;
            Reset(allNodes);
            bool narrow = ArrangeFramed(allNodes, allEdges, direction, source, width, out scene, frameRoom);
            if (!drawn || (narrow && scene!.Width <= asked))
                return narrow;
            (scene, t_straightRoutes, t_uniformGrid) = (wide, wideStraight, wideUniform);
            return true;
        }
        finally {
            t_crossingPorts = outer;
        }
    }

    /// <summary>Whether a link that crosses a subgraph's frame ends at a side of a box where another link ends, so that the box needs more ports.</summary>
    private static bool CrossingPorts(List<Node> nodes, List<Edge> edges) {
        var ends = new (int Out, int In, bool Crosses)[nodes.Count];
        foreach (Edge edge in edges) {
            if (edge.Deferred)
                continue;
            bool crosses = nodes[edge.From].Parent != nodes[edge.To].Parent;
            ends[edge.From].Out++;
            ends[edge.To].In++;
            ends[edge.From].Crosses |= crosses;
            ends[edge.To].Crosses |= crosses;
        }
        foreach ((int leaving, int entering, bool crosses) in ends) {
            if (crosses && Math.Max(leaving, entering) > 1)
                return true;
        }
        return false;
    }

    private static bool ArrangeFramed(List<Node> allNodes, List<Edge> allEdges, ReadOnlyMemory<char> direction, ReadOnlyMemory<char> source, int width, out TextScene? scene, bool frameRoom) {
        List<Node>? outer = t_frames;
        bool outerShort = t_titleShort;
        bool outerMoved = t_titleMoved;
        BoxRoom outerApart = t_boxRoom;
        int routes = t_straightRoutes, uniform = t_uniformGrid;
        try {
            t_frames = frameRoom ? allNodes : null;
            t_titleShort = t_titleMoved = t_titleCut = false;
            t_titleExtra = 0;
            t_boxRoom = BoxRoom.Usual;
            if (Router.OneTry) {
                // Every title on a row of its own at once, whole wherever the links run.
                t_frames = null;
                if (ArrangeScopes(allNodes, allEdges, direction, source, width, out scene, frameRoom))
                    return true;
                t_frames = frameRoom ? allNodes : null;
                foreach (Node node in allNodes)
                    node.Content = null;
                Reset(allNodes);
            }
            bool drawn = ArrangeScopes(allNodes, allEdges, direction, source, width, out scene, frameRoom);
            if (t_boxRoom == BoxRoom.Shut) {
                t_boxRoom = BoxRoom.Roomy;
                int shut = t_shutPlans?.Count ?? 0;
                // Boxes further apart that only take too many columns: closer again. Shut in there too, only more columns help.
                if (!(drawn = Again(out scene)) && (t_shutPlans?.Count ?? 0) == shut) {
                    t_boxRoom = BoxRoom.Tried;
                    drawn = Again(out scene);
                }
            }
            // Wider than asked, where the columns that frames took for their titles are what it is too wide by.
            bool wide = drawn && t_requestedWidth > 0 && scene!.Width > t_requestedWidth && scene.Width - t_titleExtra <= t_requestedWidth;
            if (drawn && t_titleMoved) {
                // A title beside its place: a row for each reads better, where the links' search leaves the steps to try it, and keeps the
                // whole text of one that was shortened, however wide.
                bool cut = t_titleCut;
                TextScene moved = scene!;
                int straight = t_straightRoutes, grid = t_uniformGrid;
                t_frames = null;
                if ((cut || 2 * Router.Spent < Router.StepLimit) && Again(out TextScene? apart) && (cut || apart!.Width <= t_requestedWidth || moved.Width > t_requestedWidth))
                    scene = apart;
                else
                    (scene, t_straightRoutes, t_uniformGrid) = (moved, straight, grid);
                return true;
            }
            if (drawn ? !wide : !t_titleShort && t_titleExtra == 0)
                return drawn;
            // The links leave no room for a title in a border, or the frames as wide as their titles do not fit: every title gets a row
            // of its own, which the links go round.
            t_frames = null;
            if (Again(out TextScene? rows) && (!drawn || rows!.Width <= t_requestedWidth)) {
                scene = rows;
                return true;
            }
            t_frames = allNodes;
            return drawn && Again(out scene);
        }
        finally {
            t_frames = outer;
            t_titleShort = outerShort;
            t_titleMoved = outerMoved;
            t_boxRoom = outerApart;
        }

        bool Again(out TextScene? again) {
            t_titleShort = t_titleMoved = false;
            t_straightRoutes = routes;
            t_uniformGrid = uniform;
            foreach (Node node in allNodes)
                node.Content = null;
            Reset(allNodes);
            return ArrangeScopes(allNodes, allEdges, direction, source, width, out again, frameRoom);
        }
    }

    /// <summary>The nodes of a layout whose subgraphs have their titles in their borders, or null when each has a row of its own.</summary>
    [ThreadStatic]
    private static List<Node>? t_frames;
    /// <summary>Set when the links left a title no room in its border.</summary>
    [ThreadStatic]
    private static bool t_titleShort;
    /// <summary>Set when such a title got a place elsewhere on its frame, so that the drawing stands.</summary>
    [ThreadStatic]
    private static bool t_titleMoved;
    /// <summary>Set when such a title was shortened for its place.</summary>
    [ThreadStatic]
    private static bool t_titleCut;
    /// <summary>The columns frames were widened by for their titles, over every attempt: at least what the drawing took.</summary>
    [ThreadStatic]
    private static int t_titleExtra;

    /// <summary>
    /// Whether a subgraph's title goes in its top border (<c>┌─ Title ─┐</c>), as Mermaid 13 draws it (<c>drawFrames</c> in
    /// shared/ascii/graph.ts); one of more than one line keeps its rows inside.
    /// </summary>
    internal static bool TitleOnFrame(Node node) =>
        t_frames is not null && node.Shape == ShapeKind.Cluster && node.Content is { Width: > 1 } && node.Lines.Count <= 1 && node.Label.Length > 0;

    /// <summary>
    /// The columns a frame wants for the title in its border: a blank, a line cell and a corner each side of it, and room beside a link that comes
    /// in at the middle; <paramref name="width"/> when that is as wide. A title too long for the drawing goes on rows inside, in the attempt after.
    /// </summary>
    private static int TitleWidth(Node node, bool horizontal, int width) {
        if (!TitleOnFrame(node) || node.Label.Contains('\n', StringComparison.Ordinal))
            return width;
        int title = TerminalCells.Measure(node.Label);
        int wanted = t_tight ? title + 4 : node.Crossed && !horizontal ? (2 * title) + 9 : title + 6;
        if (wanted <= width)
            return width;
        t_titleExtra += wanted - width;
        return wanted;
    }

    /// <summary>The rows a node's title takes over its content; an empty one has none, but for the room that the line between regions needs.</summary>
    private static int TitleRows(Node node) => TitleOnFrame(node) || (node.Label.Length == 0 && !node.Split) ? 0 : node.Lines.Count;

    /// <summary>Writes the titles in the borders once every link is routed, each beside the links that cross there; false when one has no room.</summary>
    private static bool Titled(Canvas canvas) {
        if (t_frames is null)
            return true;
        foreach (Node node in t_frames) {
            if (TitleOnFrame(node) && node.Lines.Count == 1 && !canvas.FrameTitle(node)) {
                if (canvas.TitleNearby(node, shorten: Router.t_plain, out bool cut)) {
                    t_titleMoved = true;
                    t_titleCut |= cut;
                    continue;
                }
                t_titleShort = true;
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// The nodes in the order of their nesting, each scope's members right behind it; the place of each node in it, and the end of
    /// each one's members; also the first node right in each scope (the whole graph's last) and the next in the same one, -1 for none, in
    /// the order of the graph. A node with parents in a circle, which no scope reaches, has no place of its own (0) and no members.
    /// </summary>
    private static (int[] Order, int[] Place, int[] End, int[] First, int[] Next) Nesting(List<Node> nodes) {
        int count = nodes.Count;
        int[] head = new int[count + 1], next = new int[count], order = new int[count], place = new int[count], end = new int[count];
        head.AsSpan().Fill(-1);
        for (int i = count - 1; i >= 0; i--) {
            int parent = nodes[i].Parent < 0 ? count : nodes[i].Parent;
            next[i] = head[parent];
            head[parent] = i;
        }
        int at = 0, node = head[count];
        while (node >= 0) {
            order[at] = node;
            place[node] = at++;
            if (head[node] >= 0) {
                node = head[node];
                continue;
            }
            end[node] = at;
            while (next[node] < 0 && nodes[node].Parent >= 0) {
                node = nodes[node].Parent;
                end[node] = at;
            }
            node = next[node];
        }
        return (order, place, end, head, next);
    }

    private static bool ArrangeScopes(List<Node> allNodes, List<Edge> allEdges, ReadOnlyMemory<char> direction, ReadOnlyMemory<char> source, int width, out TextScene? scene, bool frameRoom) {
        scene = null;
        (int[] order, int[] place, int[] end, int[] first, int[] next) = Nesting(allNodes);
        // Where each node is among those of its own scope, while that scope is laid out.
        int[] mapping = new int[allNodes.Count];
        var boundaryEdges = new List<BoundaryEdge>();
        ClassRelationEnds?[]? classEnds = null;
        bool[] externalMembers = new bool[allNodes.Count];
        foreach (Node node in allNodes)
            node.Crossing = default;
        foreach (Edge edge in allEdges) {
            // An invisible link without a label places its ends and is not routed.
            if (edge.Deferred || allNodes[edge.From].Parent == allNodes[edge.To].Parent)
                continue;
            (int crossOut, int crossIn) = allNodes[edge.From].Crossing;
            allNodes[edge.From].Crossing = (crossOut + 1, crossIn);
            (crossOut, crossIn) = allNodes[edge.To].Crossing;
            allNodes[edge.To].Crossing = (crossOut, crossIn + 1);
            boundaryEdges.Add(new(allNodes[edge.From].Id, allNodes[edge.To].Id, edge.Label, edge.Arrow, edge.Dotted) {
                FromPort = edge.FromPort,
                ToPort = edge.ToPort,
                FromArrow = edge.FromArrow,
                Thick = edge.Thick,
                Invisible = edge.Invisible,
                ToMark = edge.ToMark,
                FromMark = edge.FromMark,
                FromCardinality = edge.FromCardinality,
                ToCardinality = edge.ToCardinality,
                // A class relationship keeps its ends: its markers, and its multiplicities aside.
                FromMarker = edge.ClassEnds ? edge.FromMarker!.Value : default,
                ToMarker = edge.ClassEnds ? edge.ToMarker ?? default : default,
            });
            if (edge.ClassEnds) {
                classEnds ??= new ClassRelationEnds?[allEdges.Count];
                classEnds[boundaryEdges.Count - 1] = new(edge.Relation, edge.FromMultiplicity, edge.ToMultiplicity);
            }
            for (int group = 0; group < allNodes.Count; group++) {
                if (allNodes[group].Shape == ShapeKind.Cluster && Member(edge.From, group) != Member(edge.To, group)) {
                    externalMembers[group] = true;
                    // The link crosses the top border, where the title is, on its way in; out of a graph that runs up.
                    if (Member(direction.Span.SequenceEqual("BT") ? edge.From : edge.To, group))
                        allNodes[group].Crossed = true;
                }
            }
        }

        // Each scope as laid out, by all that its layout reads besides the graph: a scope is asked for again, in the same columns, when
        // the attempts below go back to an earlier choice, and in every group round it.
        var drawings = new Dictionary<ScopeKey, ScopeDrawing>();
        long kept = 0;
        bool ports = AnyPortOrTailArrow(allEdges);
        t_boundaryClasses = classEnds is null ? null : (boundaryEdges, classEnds);
        int outerColumns = t_columns;
        if (outerColumns == 0)
            t_columns = width;
        try {
            // As in Arrange, but for the whole graph: an LR or RL graph that is wider than the columns asked for, when they are fewer
            // than TurnBreakpoint, is laid out TB too, subgraphs that inherit the direction with it, and the narrower drawing is kept.
            int requested = t_requestedWidth > 0 ? t_requestedWidth : width;
            bool across = direction.Span.SequenceEqual("LR") || direction.Span.SequenceEqual("RL");
            int straight = t_straightRoutes;
            if (!across || requested >= TurnBreakpoint) {
                if (Whole(direction, out scene))
                    return true;
                if (t_requestedWidth == 0)
                    return false;
                // Drawn at no width across: TB, whatever width was asked for. Refused either way, the message names the size across.
                (int, int) refused = Mermaid.Diagrams.MermaidLimits.t_refusedText;
                Reset(allNodes);
                t_straightRoutes = straight;
                if (across && Whole("TB".AsMemory(), out scene))
                    return true;
                // An edge into or out of a subgraph, or its label, found no room: more of it at both sides.
                Reset(allNodes);
                t_straightRoutes = straight;
                t_edgeRoom = EdgeRoom;
                try {
                    if (Whole("TB".AsMemory(), out scene))
                        return true;
                    if (across)
                        Mermaid.Diagrams.MermaidLimits.KeepRefused(refused);
                    return false;
                }
                finally {
                    t_edgeRoom = 0;
                }
            }
            bool fits = Whole(direction, out TextScene? wide);
            if (fits && wide!.Width <= requested) {
                scene = wide;
                return true;
            }
            Reset(allNodes);
            t_straightRoutes = straight;
            if (Whole("TB".AsMemory(), out scene) && (!fits || scene!.Width < wide!.Width))
                return true;
            if (!fits)
                return false;
            Reset(allNodes);
            t_straightRoutes = straight;
            return Whole(direction, out scene);
        }
        finally {
            t_boundaryClasses = null;
            t_columns = outerColumns;
        }

        // The whole graph in a direction. As Mermaid 13 lays a layout that is wider than its available width out again tightly, all of
        // it (`tighten` and `grown` in core/src/layout/layered/index.ts: node and rank spacing and group padding scaled down for every
        // group), a graph that does not draw, or that a scope of draws on the uniform grid, is laid out again with every scope tight
        // (t_tight). The tight drawing is kept when it draws with fewer scopes on the uniform grid; else the loose one is laid out again.
        bool Whole(ReadOnlyMemory<char> inherited, out TextScene? whole) {
            int uniform = t_uniformGrid, straight = t_straightRoutes;
            if (WholeOnce(inherited, out whole))
                return true;
            if (t_columnsOnly)
                return false;
            Reset(allNodes);
            t_uniformGrid = uniform;
            t_straightRoutes = straight;
            t_columnsOnly = true;
            try {
                return WholeOnce(inherited, out whole);
            }
            finally {
                t_columnsOnly = false;
            }
        }

        bool WholeOnce(ReadOnlyMemory<char> inherited, out TextScene? whole) {
            int uniform = t_uniformGrid, straight = t_straightRoutes;
            bool loose = Scope(-1, width, inherited, out whole);
            int looseUniform = t_uniformGrid - uniform;
            if ((loose && looseUniform == 0) || t_tight)
                return loose;
            Reset(allNodes);
            t_uniformGrid = uniform;
            t_straightRoutes = straight;
            bool tight;
            t_tight = true;
            try {
                tight = Scope(-1, width, inherited, out whole);
            }
            finally {
                t_tight = false;
            }
            if (tight && (!loose || t_uniformGrid - uniform < looseUniform))
                return true;
            if (!loose) {
                t_uniformGrid = uniform + looseUniform;
                return false;
            }
            Reset(allNodes);
            t_uniformGrid = uniform;
            t_straightRoutes = straight;
            return Scope(-1, width, inherited, out whole);
        }

        int FirstIn(int scope) {
            return first[scope < 0 ? allNodes.Count : scope];
        }

        bool Member(int node, int group) {
            return place[node] > place[group] && place[node] < end[group];
        }

        int Project(int node, int scope) {
            while (allNodes[node].Parent != scope) {
                node = allNodes[node].Parent;
                if (node < 0)
                    return -1;
            }

            return node;
        }

        bool Scope(int parent, int available, ReadOnlyMemory<char> inherited, out TextScene? result, bool widen = true) {
            // Only what this scope's layout reads: widening and the columns alone are for a scope with a box that holds a drawing (or
            // with ports), the room at both sides for the whole graph, so that a group is not laid out again for them.
            bool holds = parent < 0 || ports;
            for (int i = FirstIn(parent); i >= 0 && !holds; i = next[i])
                holds = allNodes[i].Shape == ShapeKind.Cluster || allNodes[i].Content is not null;
            var key = new ScopeKey(parent, available, inherited.Span switch { "LR" => 1, "RL" => 2, "BT" => 3, _ => 0 }, widen && holds, t_tight, t_columnsOnly && holds, parent < 0 ? t_edgeRoom : 0);
            if (drawings.TryGetValue(key, out ScopeDrawing known)) {
                t_uniformGrid += known.UniformGrids;
                t_straightRoutes += known.StraightRoutes;
                result = known.Scene;
                if (known.Drawn)
                    Retitle(parent, known.Titles);
                return known.Drawn;
            }
            result = null;
            if (Router.OutOfScopes)
                return false;
            int uniform = t_uniformGrid, straight = t_straightRoutes;
            bool drawn = LayScope(parent, available, inherited, out result, widen);
            long cells = result is null ? 0 : (long)result.Width * result.Height;
            int members = parent < 0 ? allNodes.Count : end[parent] - place[parent];
            Router.t_scopeWork += ScopeWork + (NodeWork * members) + cells;
            // Out of work on the way: what this scope holds was not laid out as it would have been.
            if (Router.OutOfScopes) {
                result = null;
                return false;
            }
            if (kept + cells <= MostKeptCells) {
                kept += cells;
                drawings.Add(key, new(drawn, result, t_uniformGrid - uniform, t_straightRoutes - straight, drawn ? Titles(parent) : null));
            }
            return drawn;
        }

        bool LayScope(int parent, int available, ReadOnlyMemory<char> inherited, out TextScene? result, bool widen) {
            result = null;
            var nodes = new List<Node>();
            for (int i = FirstIn(parent); i >= 0; i = next[i]) {
                mapping[i] = nodes.Count;
                nodes.Add(allNodes[i]);
            }

            if (available < LeastScope) {
                // More columns for the whole may leave this scope some.
                Mermaid.Diagrams.MermaidLimits.t_refusedSize = true;
                return false;
            }
            if (nodes.Count == 0) {
                result = new(1, 1, source, string.Empty, [], [], [], [], []);
                return parent >= 0;
            }
            var edges = new List<Edge>();
            foreach (Edge edge in allEdges) {
                if (parent >= 0 && !(Member(edge.From, parent) && Member(edge.To, parent)))
                    continue;
                int from = Project(edge.From, parent);
                int to = Project(edge.To, parent);
                if (from < 0 || to < 0 || (from == to && edge.From != edge.To))
                    continue;
                edges.Add(edge with { From = mapping[from], To = mapping[to], Deferred = edge.Deferred || from != edge.From || to != edge.To });
            }

            ReadOnlyMemory<char> localDirection = parent < 0 || externalMembers[parent]
                ? inherited
                : allNodes[parent].Direction is { } childDirection ? childDirection.AsMemory() : inherited;
            var connections = new GraphConnection[edges.Count];
            for (int i = 0; i < edges.Count; i++)
                connections[i] = edges[i].ReverseRanking ? new(edges[i].To, edges[i].From) : new(edges[i].From, edges[i].To);
            Span<bool> reversed = edges.Count <= 512 ? stackalloc bool[edges.Count] : new bool[edges.Count];
            LayerRanking ranks = LayeredLayout.RankAcyclic(nodes.Count, connections, reversed);
            int rankCount = 1;
            foreach (int rank in ranks.Ranks.Span)
                rankCount = Math.Max(rankCount, rank + 1);
            int[] counts = new int[rankCount];
            foreach (int rank in ranks.Ranks.Span)
                counts[rank]++;
            bool horizontal = localDirection.Span.SequenceEqual("LR") || localDirection.Span.SequenceEqual("RL");
            int columns = horizontal ? rankCount : Folds.Max(counts);
            int gap = horizontal ? Math.Max(5, edges.Count == 0 ? 5 : WidestLabel(edges) + 4) : 4;
            int groupColumns = 0;
            foreach (Node node in nodes) {
                if (node.Shape == ShapeKind.Cluster)
                    groupColumns++;
            }
            // At the top level each gap between LR columns takes its own labels' room, as LayoutVariable gives it.
            int gaps = gap * (columns - 1);
            if (parent < 0 && horizontal) {
                int[] room = t_gaps is { } kept && kept.Length >= columns ? kept : t_gaps = new int[Math.Max(columns, 16)];
                gaps = GapRoom(edges, ranks.Ranks.Span, columns, 5, 4, room.AsSpan(0, columns));
            }
            // Concurrent regions take no margin round them, and no frame (LayoutVariable).
            bool regions = nodes.Count > 1 && edges.Count == 0 && nodes.TrueForAll(static node => node.Region);
            int usable = available - (!regions && (groupColumns > 0 || (parent < 0 && boundaryEdges.Count > 0)) ? 4 : 0);
            int plainColumns = Math.Max(0, columns - groupColumns);
            int childWidth = ((usable - gaps - (plainColumns * 5)) / Math.Max(1, Math.Min(columns, groupColumns))) - (regions ? 2 : 4);
            // A row that leaves its subgraphs no room is given up before it is placed: its size is at least this, for the message.
            if (parent < 0 && horizontal && groupColumns > 0 && childWidth < LeastScope)
                Mermaid.Diagrams.MermaidLimits.Refuse(available + LeastScope - childWidth, 5);
            // The most one subgraph could take: the scope's columns less the least the others take. Mermaid 13 lays each group out on
            // its own, at its own size, and places it in its parent as one box (compoundLayout in core/src/layout/layered/compound.ts),
            // so a subgraph whose placed drawing is wider than its share takes its own width when the scope still fits round it.
            int most = widen ? usable - gaps - (plainColumns * 5) - ((Math.Max(1, Math.Min(columns, groupColumns)) - 1) * 9) - 4 : 0;
            int uniform = t_uniformGrid, straight = t_straightRoutes;
            bool widened = false;
            for (int i = FirstIn(parent); i >= 0; i = next[i]) {
                Node node = allNodes[i];
                if (node.Shape != ShapeKind.Cluster)
                    continue;
                if (!Child(i, out TextScene? child))
                    return Shares(out result);
                node.Content = child;
            }

            bool arranged = ArrangeScope(out result);
            // The scope does not fit round its widened subgraphs: each takes its share, as on the uniform grid.
            return arranged || (widened && Shares(out result));

            // Each subgraph at its share of the columns; one that does not draw in its share takes what the others leave of theirs.
            bool Shares(out TextScene? shared) {
                shared = null;
                if (parent < 0)
                    Reset(allNodes);
                else
                    ClearMembers(parent);
                for (int i = FirstIn(parent); i >= 0; i = next[i]) {
                    if (allNodes[i].Shape == ShapeKind.Cluster)
                        allNodes[i].Content = null;
                }
                t_uniformGrid = uniform;
                t_straightRoutes = straight;
                int wanting = 0, left = childWidth * Math.Max(1, Math.Min(columns, groupColumns));
                for (int pass = 0; pass < 2; pass++) {
                    int each = pass == 0 ? childWidth : left / wanting;
                    for (int i = FirstIn(parent); i >= 0; i = next[i]) {
                        Node node = allNodes[i];
                        if (node.Shape != ShapeKind.Cluster || (pass == 1 && node.Content is not null))
                            continue;
                        if (Scope(i, each, localDirection, out TextScene? child, widen: false)) {
                            node.Content = child;
                            left -= child!.Width;
                        }
                        else if (pass == 1) {
                            return false;
                        }
                        else {
                            wanting++;
                            ClearMembers(i);
                        }
                    }
                    if (wanting == 0)
                        break;
                    if (pass == 0 && left / wanting <= childWidth)
                        return false;
                }
                return ArrangeScope(out shared);
            }

            // A subgraph at its share of the columns; one that is not placed there (drawn on the uniform grid, or not at all) is
            // laid out again with the most it could take, and keeps that drawing when it is placed and wider than the share.
            bool Child(int group, out TextScene? child) {
                int before = t_uniformGrid, routes = t_straightRoutes;
                bool drawn = Scope(group, childWidth, localDirection, out child, widen);
                if ((drawn && t_uniformGrid == before) || most <= childWidth)
                    return drawn;
                ClearMembers(group);
                t_uniformGrid = before;
                t_straightRoutes = routes;
                if (Scope(group, most, localDirection, out TextScene? own, widen) && t_uniformGrid == before && own!.Width > childWidth) {
                    child = own;
                    widened = true;
                    return true;
                }
                // Not placed at its own size either: the share's drawing, laid out again so its members hold that layout.
                ClearMembers(group);
                t_uniformGrid = before;
                t_straightRoutes = routes;
                return Scope(group, childWidth, localDirection, out child, widen);
            }

            bool ArrangeScope(out TextScene? arranged) {
                // A subgraph that an edge from outside crosses keeps room inside its frame for the line by that edge's end.
                t_crossed = frameRoom && parent >= 0 && externalMembers[parent];
                try {
                    return Arrange(nodes, edges, localDirection, source, available, out arranged, parent < 0 ? boundaryEdges : null);
                }
                finally {
                    t_crossed = false;
                }
            }
        }

        // The titles that the subgraphs in a scope hold after its layout: what is written of it once the whole graph is drawn.
        string?[]? Titles(int scope) {
            int from = scope < 0 ? 0 : place[scope] + 1, count = (scope < 0 ? order.Length : end[scope]) - from;
            string?[]? titles = null;
            for (int i = 0; i < count; i++) {
                Node node = allNodes[order[from + i]];
                if (node.Shape == ShapeKind.Cluster && node.Lines.Count == 1)
                    (titles ??= new string?[count])[i] = node.Lines[0];
            }
            return titles;
        }

        // Gives the subgraphs in a scope the titles of a kept drawing of it: they may hold those of another layout, or none.
        void Retitle(int scope, string?[]? titles) {
            int from = scope < 0 ? 0 : place[scope] + 1, count = (scope < 0 ? order.Length : end[scope]) - from;
            for (int i = 0; i < count; i++) {
                Node node = allNodes[order[from + i]];
                if (node.Shape != ShapeKind.Cluster)
                    continue;
                Clear(node);
                if (titles?[i] is { } title)
                    node.Lines.Add(title);
            }
        }

        // Forgets the cell layout of a group's members, so that they can be laid out again.
        void ClearMembers(int group) {
            for (int i = place[group] + 1; i < end[group]; i++)
                Clear(allNodes[order[i]]);
        }

        static void Clear(Node node) {
            node.Lines.Clear();
            node.HeaderLines = 0;
            node.MethodLines = 0;
        }
    }
}
