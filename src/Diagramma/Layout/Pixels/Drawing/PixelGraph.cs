using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>
/// Arranges the nodes, edges and notes a cell layout hands to <see cref="GraphLayout"/> in pixels instead:
/// <see cref="LayeredGraph"/> places them, then they are recorded as drawing commands. State, class, entity, requirement,
/// mindmap and C4 diagrams use it; flowcharts have their own path because they read more from the tree.
/// </summary>
internal sealed partial class PixelGraph {
    private Dictionary<int, (PixelText? Start, PixelText? End)>? _terminalText;
    /// <summary>Mermaid 13's px group padding and title band (core/src/layout/units.ts groupPad, titlePad), which ER frames take.</summary>
    private const float ErGroupPad = 20, ErTitlePad = 16;
    /// <summary>What is left of a group's padding on a page that is too wide (<c>TIGHT_PAD</c>, core/src/layout/layered/index.ts).</summary>
    private const float TightPad = 0.6f;
    /// <summary><see cref="TightPad"/> in a drawing laid out tightly, else 1.</summary>
    private float _paddingScale = 1;
    /// <summary>Mermaid 13's ER self-loop: past its widest cardinality mark, 36, by the loop gap, 6 (diagram-er/src/layout/ends.ts erMetrics).</summary>
    private const float ErLoopReach = 42;
    private const float ClusterPadding = 12, LabelPadding = 4, EdgeWidth = 1.2f, Marker = 14, Choice = 28, BarLength = 70, BarWidth = 10, Fold = 10, ColumnGap = 14, StateNotePad = 15;
    private readonly LayoutSettings _options;
    private readonly float _clusterPadding;
    private readonly bool _mindmapEdges;
    private readonly bool _c4Grid;
    private readonly C4GridSpacing _c4Spacing;
    private bool _c4Style13;
    private readonly bool _class13;
    private readonly bool _classDiagram;
    private readonly bool _usecase13;
    private readonly bool _usecaseDiagram;
    private readonly bool _requirement13;
    private readonly bool _state13;
    private readonly bool _stateDiagram;
    private readonly bool _requirementDiagram;
    /// <summary>An ER diagram, also when it has groups and no entity.</summary>
    private bool _entityDiagram;
    private bool _entity13;
    /// <summary>The lines of an entity relationship diagram. The JSON table of a use case diagram is an entity box too, but its lines have their own markers.</summary>
    private bool _entityLines13;
    private readonly List<Box> _boxes = [];
    private readonly List<Line> _lines = [];
    private StrongBox<SceneStyle> _boxStyle = new();
    private bool _authoredLabelOffsets;
    private FlowDirection _direction;
    /// <summary>The room around a note's text, where the type sets it (class: <c>class.padding</c>, else 6); null for the options' padding and a fold.</summary>
    private float? _notePadding;
    private float _noteMinWidth, _noteWrapWidth;
    internal EdgeCurve? Curve { get; set; }
    /// <summary>
    /// The author's line hops, `arc` or `gap` (Mermaid 13's shared `lineHops` key, core/src/layout/hops/style.ts), or null for
    /// none, the default: where two drawn edges cross, the one that gives way arcs over the other or breaks.
    /// </summary>
    internal string? HopStyle { get; set; }
    /// <summary>Move compound captions into clear space beside crossing relationships.</summary>
    internal bool AvoidHeaderEdges { get; set; }

    /// <summary>A node, cluster or note; its index is its item in <see cref="Graph"/>.</summary>
    internal sealed class Box : IDrawnBox {
        /// <summary>What the layout says of it; a note has a node of its own.</summary>
        internal required GraphLayout.Node Node { private get; init; }
        internal SourceSpan? SourceSpan => Node.SourceSpan;
        internal string Id => Node.Id;
        /// <summary>All that is written on it, as it was given.</summary>
        internal string Label => Node.Label;
        internal int Parent => Node.Parent;
        internal bool Slash => Node.Slash;
        internal bool Tab => Node.Tab;
        internal bool EntityGrid => Node.EntityGrid;
        /// <summary>For a note, the box it is on, or -1.</summary>
        internal int Target { get; init; } = -1;
        internal required ShapeKind Shape { get; init; }
        /// <summary>What <see cref="Style"/> reads: boxes of one style share it.</summary>
        internal required StrongBox<SceneStyle> SharedStyle { private get; init; }
        internal ref readonly SceneStyle Style => ref SharedStyle.Value;
        /// <summary>The label, or the header of a class or entity.</summary>
        internal required PixelText Text { get; init; }
        // What few boxes have lives apart, so that a box is no larger for it: a large state diagram is thousands of boxes
        // with none of it.
        private BoxExtras? _extras;
        private BoxExtras Extras => _extras ??= new();
        /// <summary>Its <c>data-ast</c> name, where its id does not say it.</summary>
        internal AstName? Ast => Node.Ast;
        /// <summary>The id <c>grid.placements</c> names it by, where it is not <see cref="Id"/>.</summary>
        internal string? GridKey => Node.GridKey;
        internal string? IconGlyph => Node.IconGlyph;
        internal ILabelFontFace? IconFace => Node.IconFace;
        internal Vector2 IconSize {
            get => _extras?.IconSize ?? default;
            init {
                if (value != default)
                    Extras.IconSize = value;
            }
        }
        /// <summary>An icon reference shown as written in a slot beside the label, when no glyph was found for it.</summary>
        internal PixelText? IconText {
            get => _extras?.IconText;
            init {
                if (value is not null)
                    Extras.IconText = value;
            }
        }
        /// <summary>The frame that a mindmap's cloud or bang goes round, and its arcs' width (<see cref="PixelShapes.ArcFrame"/>).</summary>
        internal Vector3? ArcFrame {
            get => _extras?.ArcFrame;
            set {
                if (value is not null)
                    Extras.ArcFrame = value;
            }
        }
        internal C4Label? C4Text {
            get => _extras?.C4Text;
            init {
                if (value is not null)
                    Extras.C4Text = value;
            }
        }
        internal float[] Columns {
            get => _extras?.Columns ?? [];
            set {
                if (value.Length > 0 || _extras is not null)
                    Extras.Columns = value;
            }
        }
        /// <summary>The embedded diagram this box holds, if it is one.</summary>
        internal EmbeddedPicture? Picture {
            get => _extras?.Picture;
            set {
                if (value is not null || _extras is not null)
                    Extras.Picture = value;
            }
        }
        /// <summary>The cells of a use case diagram's JSON table.</summary>
        internal JsonTable? Json { get => _extras?.Json; set => Extras.Json = value; }
        /// <summary>A state's description, under its title.</summary>
        internal PixelText? Description {
            get => _extras?.Description;
            init {
                if (value is not null)
                    Extras.Description = value;
            }
        }
        /// <summary>The room between a state's title and its description, with the rule in the middle.</summary>
        internal float DescriptionGap {
            get => _extras?.DescriptionGap ?? 0;
            init {
                if (value > 0)
                    Extras.DescriptionGap = value;
            }
        }
        internal Vector2 LabelSize {
            get {
                Vector2 text = C4Text?.Size ?? (Description is { } body
                    ? new Vector2(MathF.Max(Text.Size.X, body.Size.X), Text.Size.Y + DescriptionGap + body.Size.Y) : Text.Size);
                return IconGlyph is null ? text : new(MathF.Max(text.X, IconSize.X), text.Y + IconSize.Y + (Text.Font.Size / 4));
            }
        }
        /// <summary>The compartments below the header: rows of columns.</summary>
        private List<List<string[]>>? _sections;
        internal List<List<string[]>> Sections => _sections ??= [];
        internal bool HasSections => _sections is { Count: > 0 };
        internal void DecorateRow(string[] row, LabelDecoration decoration) {
            if (decoration != LabelDecoration.None)
                (Extras.RowDecorations ??= [])[row] = decoration;
        }
        internal LabelDecoration RowDecoration(string[] row) =>
            _extras?.RowDecorations is { } decorations && decorations.TryGetValue(row, out LabelDecoration decoration) ? decoration : LabelDecoration.None;
        internal void StyleCells(string[] row, List<PixelTextRun>?[] cells) => (Extras.CellRuns ??= [])[row] = cells;
        /// <summary>The styled runs of one cell of a table row, or null when it is drawn as plain text.</summary>
        internal List<PixelTextRun>? CellRuns(string[] row, int column) =>
            _extras?.CellRuns is { } runs && runs.TryGetValue(row, out List<PixelTextRun>?[]? cells) && column < cells.Length ? cells[column] : null;
        internal bool IsNote { get; init; }
        /// <summary>Whether an embedded diagram's frame takes the theme's background.</summary>
        internal bool FillsFrame { get; init; }
        /// <summary>Whether the node carries a fill of its own (an author's or a palette slot's), not only the theme's.</summary>
        internal bool OwnFill { get; init; }
        /// <summary>Whether the node's own style (not the theme's) sets its text color.</summary>
        internal bool OwnColor { get; init; }
        internal Vector2 Size { get; set; }
        public int Depth { get; set; }
        // The outline as points, or kept as its shape (a ShapeOutline) until they are asked for.
        private object _outline = Array.Empty<Vector2>();
        /// <summary>The outline: <see cref="LazyOutline"/>'s points where it has one, worked out when first asked for.</summary>
        public Vector2[] Outline { get => _outline as Vector2[] ?? ((ShapeOutline)_outline).Points; set => _outline = value; }
        /// <summary>The outline kept as its shape, until its points are asked for; null where <see cref="Outline"/> is points.</summary>
        public ShapeOutline? LazyOutline { get => _outline as ShapeOutline; set => _outline = value ?? (object)Array.Empty<Vector2>(); }
        internal Vector2 LabelCenter { get; set; }
        /// <summary>Where a titled frame's title sits by <c>groupTitlePosition</c>; <see cref="GroupTitlePlace.Unset"/> keeps the type's own place.</summary>
        internal GroupTitlePlace TitlePlace { get; set; }
        public bool IsCluster => Shape == ShapeKind.Cluster;
        internal int Stroke => Style.Stroke.IsDefault ? PixelScene.Foreground : Style.Stroke.Paint;
        public int? Fill => Style.Fill.IsDefault ? null : Style.Fill.Paint;
        internal int Color => Style.Color.IsDefault ? PixelScene.Foreground : Style.Color.Paint;
    }

    /// <summary>A <see cref="Box"/>'s rarely set members.</summary>
    private sealed class BoxExtras {
        internal JsonTable? Json;
        internal Vector2 IconSize;
        internal float DescriptionGap;
        internal PixelText? IconText, Description;
        internal Vector3? ArcFrame;
        internal C4Label? C4Text;
        internal float[] Columns = [];
        internal EmbeddedPicture? Picture;
        internal Dictionary<string[], LabelDecoration>? RowDecorations;
        internal Dictionary<string[], List<PixelTextRun>?[]>? CellRuns;
    }

    internal sealed class C4Label {
        private readonly List<(PixelText Text, float Top, bool Bold)> _sections = [];
        internal Vector2 Size { get; private set; }
        internal PixelText Name => _sections[0].Text;

        internal C4Label(string[] sections, bool boundary, LabelFont baseFont, float wrap, float? configuredSize, bool? configuredWeight, PixelRichLabel? rich = null, bool breakLongWords = false) {
            float nameSize = configuredSize is float requested ? MathF.Min(256, requested + (boundary ? 2 : 0)) : baseFont.Size * (boundary ? 1 : 14f / 16);
            // One with no name has no line for it (diagram-c4 layout/cells.ts); a name of its own is still what the box reads.
            if (sections[0].Length > 0 || sections[1].Length + sections[2].Length == 0)
                Add(sections[0], nameSize, true, 0, rich?.Header);
            if (sections[1].Length > 0)
                Add(sections[1], boundary ? configuredSize ?? (baseFont.Size * 14f / 16) : nameSize * 0.75f, configuredWeight ?? false, boundary ? 5 : 3, rich?.C4Type);
            if (sections[2].Length > 0)
                Add(sections[2], boundary ? nameSize - 4 : nameSize * 0.82f, configuredWeight ?? false, boundary ? 20 : 3, rich?.Body);

            void Add(string value, float size, bool bold, float gap, List<PixelTextLine>? runs) {
                size = Math.Clamp(size, 1, 256);
                LabelFont font = baseFont with { Size = size };
                PixelText text = runs is null ? new PixelText(value.AsMemory(), font, wrap, bold, breakLongWords: breakLongWords) : new PixelText(runs, font, wrap, bold, breakLongWords: breakLongWords);
                float top = _sections.Count == 0 && !boundary ? 0 : Size.Y + gap;
                _sections.Add((text, top, bold));
                Size = new(MathF.Max(Size.X, text.Size.X), top + text.Size.Y);
            }
        }

        internal void Draw(PixelSceneBuilder scene, Vector2 center, int color, LabelDecoration decoration) {
            foreach ((PixelText text, float top, bool bold) in _sections) {
                text.Draw(scene, new(center.X, center.Y - (Size.Y / 2) + top + (text.Size.Y / 2)), color,
                    bold ? decoration | LabelDecoration.Bold : decoration);
            }
        }
    }

    internal readonly record struct Line(PixelText? Text, EdgeMarker Start, EdgeMarker End, bool Dotted, string? StartText, string? EndText) {
        internal SourceSpan? SourceSpan { get; init; }
        /// <summary>Ranked from its end to its start.</summary>
        internal bool Reversed { get; init; }
        /// <summary>Joins a note to its node.</summary>
        internal bool OfNote { get; init; }
        internal bool Directed { get; init; }
        internal string Label { get; init; } = string.Empty;
        internal SceneStyle Style { get; init; }
        /// <summary>The arrowheads' fill when it is not <see cref="Stroke"/>.</summary>
        internal TextColor HeadColor { get; init; }
        internal TextColor EndColor { get; init; }
        internal int Stroke => Style.Stroke.IsDefault ? PixelScene.Foreground : Style.Stroke.Paint;
        internal int Head => HeadColor.IsDefault ? Stroke : HeadColor.Paint;
        internal int Color => Style.Color.IsDefault ? PixelScene.Foreground : Style.Color.Paint;
    }

    private PixelGraph(in LayoutSettings options, float clusterPadding, bool mindmapEdges, bool c4Grid, bool classDiagram, bool usecaseDiagram, bool requirementDiagram, bool stateDiagram, C4GridSpacing c4Spacing) {
        (_options, _clusterPadding, _mindmapEdges, _c4Grid, _class13, _classDiagram, _usecase13, _usecaseDiagram, _requirement13, _state13, _c4Spacing, _stateDiagram, _requirementDiagram) = (options, clusterPadding, mindmapEdges, c4Grid, classDiagram, classDiagram, usecaseDiagram, usecaseDiagram, requirementDiagram, stateDiagram, c4Spacing, stateDiagram, requirementDiagram);
    }

    // What tests check the drawing against.
    internal LayeredGraph Graph { get; } = new(pooled: true);
    internal IReadOnlyList<Box> Boxes => _boxes;
    /// <summary>The flow the graph was laid out in, which a narrow width may have turned down.</summary>
    internal FlowDirection Direction => _direction;
    internal IReadOnlyList<Line> Lines => _lines;
    internal (PixelText? Start, PixelText? End) TerminalLabels(int edge) =>
        _terminalText is not null && _terminalText.TryGetValue(edge, out (PixelText? Start, PixelText? End) labels) ? labels : default;
    /// <summary>Per edge: the clipped route and the curve drawn, both empty for an edge that is not drawn.</summary>
    internal List<(Vector2[] Route, Vector2[] Curve)> Drawn { get; } = [];
    /// <summary>Where each multiplicity was drawn.</summary>
    internal List<(Vector2 Center, Vector2 Size)> EndLabels { get; } = [];

    /// <summary>The boxes' ids, for the <c>grid</c> engine's <c>grid.placements</c>; null for any other engine.</summary>
    private ReadOnlyMemory<char>[]? GridIds() {
        if (_options.Engine == GraphEngine.Swimlane)
            return Graph.LaneFacts.Length > 0 ? LaneNames() : null;
        if (_options.Engine != GraphEngine.Grid)
            return null;
        var ids = new ReadOnlyMemory<char>[_boxes.Count];
        for (int i = 0; i < ids.Length; i++)
            ids[i] = (_boxes[i].GridKey ?? _boxes[i].Id).AsMemory();
        return ids;
    }

    /// <summary>
    /// The id Mermaid 13's layout knows each box by, which decides between boxes that could stand either way: every type marks its kinds
    /// of boxes in it (<c>c:</c>, <c>s:</c> in diagram-class layout/prepare.ts), and a state's dots and regions are named after the state
    /// they are in (diagram-state parser/model.ts <c>translate</c>).
    /// </summary>
    private ReadOnlyMemory<char>[] LaneNames() {
        string?[] names = new string?[_boxes.Count];
        // Notes and the regions of one state are numbered as they come.
        int[] numbers = new int[_boxes.Count];
        Dictionary<int, int>? regions = null;
        Dictionary<string, int>? same = null;
        for (int i = 0, notes = 0; i < numbers.Length; i++)
            numbers[i] = _boxes[i].IsNote ? ++notes : _stateDiagram && IsRegion(i) ? ++CollectionsMarshal.GetValueRefOrAddDefault(regions ??= [], _boxes[i].Parent, out _) : 0;
        var ids = new ReadOnlyMemory<char>[names.Length];
        for (int i = 0; i < ids.Length; i++)
            ids[i] = Name(i).AsMemory();
        return ids;

        // A state's first region comes after what is in it, so a box may ask for the name of a later one.
        string Name(int index) {
            return names[index] ??= Read(_boxes[index], index);
        }

        string Read(Box box, int index) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            string id = box.Id;
            // Its parser's name for a node: the id as written, or the text, and which of those with the same one it is.
            if (_mindmapEdges) {
                string key = "n:" + (box.GridKey ?? id);
                int seen = ++CollectionsMarshal.GetValueRefOrAddDefault(same ??= [], key, out _);
                return seen == 1 ? key : key + "@" + seen.ToString(CultureInfo.InvariantCulture);
            }
            if (_stateDiagram) {
                return box.IsNote ? "note:" + Number(index)
                    : IsRegion(index) ? Name(box.Parent) + ":region" + Number(index)
                    : box.Shape is ShapeKind.InitialState or ShapeKind.FinalState ? (box.Parent < 0 ? "root" : Name(box.Parent)) + (box.Shape == ShapeKind.InitialState ? "_start" : "_end")
                    : id;
            }
            if (_classDiagram) {
                return box.IsNote ? "t:note" + (numbers[index] - 1).ToString(CultureInfo.InvariantCulture)
                    : box.IsCluster ? box.Parent < 0 ? "s:" + box.Label : Name(box.Parent) + "." + box.Label
                    : (id.StartsWith('`') ? "i:" : "c:") + id;
            }
            if (_requirementDiagram)
                return (box.Label.StartsWith("<<Element>>", StringComparison.Ordinal) ? "element:" : "requirement:") + id;
            if (_usecaseDiagram) {
                return box.IsNote ? "note:" + Number(index)
                    : (box.IsCluster ? "boundary:" : box.Shape == ShapeKind.Entity ? "json:"
                        : box.Shape is PixelShapes.Actor or PixelShapes.ActorHollow or PixelShapes.ActorAwesome or PixelShapes.ActorIcon ? "actor:" : "usecase:") + id;
            }
            return id;
        }

        string Number(int index) {
            return numbers[index].ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>What the lanes engine reads of the boxes: a group's padding without its title, the title's size, and which nodes draw all of their box.</summary>
    private LaneItem[] LaneFacts() {
        var facts = new LaneItem[_boxes.Count];
        for (int i = 0; i < facts.Length; i++) {
            Box box = _boxes[i];
            if (!box.IsCluster) {
                facts[i] = new(default, default, box.Shape is PixelShapes.MindmapHexagon or PixelShapes.MindmapClassicHexagon ? LaneShape.Hexagon : LaneShape.Flat, box.IsNote);
                continue;
            }
            Insets around = Graph.Items[i].Insets;
            Vector2 title = box.Label.Length == 0 ? default : box.LabelSize;
            facts[i] = new(GraphTitles.IsLow(box.TitlePlace) ? around with { Bottom = MathF.Max(0, around.Bottom - title.Y) } : around with { Top = MathF.Max(0, around.Top - title.Y) }, title, LaneShape.Flat, false,
                title == default ? 0 : _state13 ? title.Y + (StatePad(StateTitlePad) / 2) + StatePad(StateTitlePad / 4) : MathF.Max(21, title.Y), _stateDiagram && IsRegion(i));
        }
        return facts;
    }

    /// <summary>Null when a note names no node, or a limit of <paramref name="options"/> is exceeded.</summary>
    internal static PixelGraph? Arrange(List<GraphLayout.Node> nodes, List<GraphLayout.Edge> edges, List<Note> notes, string direction,
        in LayoutSettings options, bool responsiveLayout = false, bool mindmapEdges = false, bool c4Grid = false, int c4ShapesPerRow = 4, int c4BoundariesPerRow = 2, bool classDiagram = false, bool usecaseDiagram = false, bool requirementDiagram = false, bool stateDiagram = false, C4GridSpacing c4Spacing = default, float? stateWrappingWidth = null, IReadOnlyList<PixelRichLabel>? richLabels = null, float? compoundPadding = null, IReadOnlyList<int>? noteParents = null, EdgeRouting routing = EdgeRouting.Straight, float? notePadding = null, float noteMinWidth = 0, float noteWrapWidth = 0, bool entityDiagram = false) {
        LayoutSettings baseOptions = options;
        FlowDirection flow = Parse(direction);
        float clusterPadding = compoundPadding ?? (usecaseDiagram ? 20 : ClusterPadding);
        float basePadding = clusterPadding;
        baseOptions.Grid?.Remember();
        PixelGraph? graph = Candidate(nodes, edges, notes, flow, baseOptions, clusterPadding, mindmapEdges, c4Grid, c4ShapesPerRow, c4BoundariesPerRow, classDiagram, usecaseDiagram, requirementDiagram, stateDiagram, c4Spacing, stateWrappingWidth, richLabels, noteParents, routing);
        if (graph is null || !responsiveLayout || baseOptions.Engine is not (GraphEngine.Default or GraphEngine.Layered) || baseOptions.Width is not float available || graph.Graph.Width <= available) {
            baseOptions.Grid?.Forget();
            return graph;
        }

        graph = Tighten(graph, flow);
        if (flow is FlowDirection.Left or FlowDirection.Right && available < 640 && graph.Graph.Width > available) {
            PixelGraph? down = Candidate(nodes, edges, notes, FlowDirection.Down, baseOptions, clusterPadding, mindmapEdges, c4Grid, c4ShapesPerRow, c4BoundariesPerRow, classDiagram, usecaseDiagram, requirementDiagram, stateDiagram, c4Spacing, stateWrappingWidth, richLabels, noteParents, routing);
            if (down is not null) {
                down = Tighten(down, FlowDirection.Down);
                graph = Narrower(down, graph);
            }
        }
        // A wide class diagram keeps its direction, as in Mermaid (dagre): turning it across would put parents beside
        // their children and stack unconnected classes, which Mermaid lays side by side.
        baseOptions.Grid?.Forget();
        return graph;

        PixelGraph Tighten(PixelGraph loose, FlowDirection direction) {
            if (loose.Graph.Width <= available)
                return loose;
            LayoutSettings tightOptions = baseOptions with {
                NodeSpacing = baseOptions.NodeSpacing * 0.5f,
                RankSpacing = baseOptions.RankSpacing * 0.75f,
                Width = classDiagram ? baseOptions.Width : null,
            };
            // Its boxes are measured already.
            PixelGraph? tight = Candidate(nodes, edges, notes, direction, tightOptions, clusterPadding * TightPad, mindmapEdges, c4Grid, c4ShapesPerRow, c4BoundariesPerRow, classDiagram, usecaseDiagram, requirementDiagram, stateDiagram, c4Spacing, stateWrappingWidth, richLabels, noteParents, routing, measured: loose);
            return tight is null ? loose : Narrower(tight, loose);
        }

        // The other one's storage is no longer needed.
        static PixelGraph Narrower(PixelGraph graph, PixelGraph other) {
            if (graph.Graph.Width >= other.Graph.Width)
                (graph, other) = (other, graph);
            other.Graph.Dispose();
            return graph;
        }

        // Not static: it reads notePadding.
        PixelGraph? Candidate(List<GraphLayout.Node> nodes, List<GraphLayout.Edge> edges, List<Note> notes, FlowDirection flow,
            in LayoutSettings candidateOptions, float clusterPadding, bool mindmapEdges, bool c4Grid, int c4ShapesPerRow, int c4BoundariesPerRow, bool classDiagram, bool usecaseDiagram, bool requirementDiagram, bool stateDiagram, C4GridSpacing c4Spacing, float? stateWrappingWidth, IReadOnlyList<PixelRichLabel>? richLabels, IReadOnlyList<int>? noteParents, EdgeRouting routing, HashSet<int>? lowTitles = null, PixelGraph? measured = null) {
            WorkWatch.Check();
            var candidate = new PixelGraph(candidateOptions, clusterPadding, mindmapEdges, c4Grid, classDiagram, usecaseDiagram, requirementDiagram, stateDiagram, c4Spacing) { _direction = flow, _paddingScale = clusterPadding / basePadding, _lowTitles = lowTitles, _notePadding = notePadding, _noteMinWidth = noteMinWidth, _noteWrapWidth = noteWrapWidth, _entityDiagram = entityDiagram };
            candidate.Graph.RoutesOwnEdges = true;
            // The arrow and its gap (diagram-c4/src/beta/prepare.ts), where the other types keep 7.
            if (c4Spacing.BoundaryRelations)
                candidate.Graph.HeadRoom = C4GridSpacing.HeadRoom;
            LayoutBudget.Begin();
            if (!candidate.Read(nodes, edges, notes, stateWrappingWidth, richLabels, noteParents, measured))
                return null;
            bool labeledFans = classDiagram && candidate.ReserveClassAttachments(flow);
            if (routing == EdgeRouting.Stepped)
                candidate.StepRoutes(labeledFans);
            else if (usecaseDiagram || classDiagram || requirementDiagram || stateDiagram)
                candidate.CurveRoutes(routing == EdgeRouting.Straight, labeledFans);
            if (candidate._entityLines13)
                candidate.Graph.Reach = ErLoopReach;
            bool inLanes = candidateOptions.Engine == GraphEngine.Swimlane;
            if (inLanes)
                candidate.Graph.LaneFacts = candidate.LaneFacts();
            // The lanes engine keeps no room for end labels: they go beside their ends, past the marks.
            var spacing = new LayeredSpacing(candidateOptions.NodeSpacing, inLanes ? candidateOptions.RankSpacing : candidate.TerminalRankGap(candidateOptions.RankSpacing, flow), candidateOptions.EdgeSpacing, candidateOptions.Margin, candidateOptions.MaxVertices);
            // Mindmap's own engine is its two-sided tree; `layout: tidy-tree` lays it out two-sided too, top to bottom, and
            // `layered`, `grid` and the peers of layered (`swimlane`, `compass`) as any graph, with the `TB` Mermaid hands them
            // (diagram-mindmap layout/prepare.ts); the peers run its edges from parent to child.
            bool placed = mindmapEdges
                ? candidateOptions.Engine switch {
                    GraphEngine.TidyTree or GraphEngine.Swimlane or GraphEngine.Compass => GraphEngines.Arrange(candidate.Graph, FlowDirection.Down, spacing, candidateOptions, twoSided: true, ids: inLanes ? candidate.GridIds() : null),
                    GraphEngine.Layered or GraphEngine.Grid => GraphEngines.Arrange(candidate.Graph, FlowDirection.Down, spacing, candidateOptions, ids: candidate.GridIds()),
                    _ => candidate.PlaceMindmap(edges),
                }
                : c4Grid ? candidate.PlaceC4Grid(c4ShapesPerRow, c4BoundariesPerRow)
                : GraphEngines.Arrange(candidate.Graph, flow, spacing, candidateOptions, ids: candidate.GridIds());
            if (!placed)
                return null;
            // `auto` titles: a top place on this layout, else (class and ER) the layout again with the crossed titles at the bottom,
            // kept where fewer routes run through the titles (core/src/layout/title-ladder.ts).
            if (candidateOptions.GroupTitlePlace == GroupTitlePlace.Auto) {
                candidate._titleCrossings = candidate.PlaceAutoTitles(out HashSet<int>? crossed);
                if (lowTitles is null && crossed is not null && !stateDiagram
                    && Candidate(nodes, edges, notes, flow, candidateOptions, clusterPadding, mindmapEdges, c4Grid, c4ShapesPerRow, c4BoundariesPerRow, classDiagram, usecaseDiagram, requirementDiagram, stateDiagram, c4Spacing, stateWrappingWidth, richLabels, noteParents, routing, crossed, candidate) is { } low
                    && low._titleCrossings < candidate._titleCrossings) {
                    return low;
                }
            }
            return candidate;
        }
    }

    /// <summary>
    /// Routes at right angles on tracks inside the layout (<see cref="LayeredGraph.Stepped"/>), as Mermaid 13's layered
    /// engine routes a type whose curve is stepped (`curveRouting` in shared/src/svg/route.ts): state, class and
    /// requirement by their default `rounded`, ER always. Each node's ends spread along its shape's span.
    /// </summary>
    private void StepRoutes(bool labeledFans) {
        Graph.Stepped = true;
        // The room of an arrowhead, whatever the theme (core/src/layout/units.ts headRoom); a requirement's own is set already.
        if (Graph.HeadRoom == 0)
            Graph.HeadRoom = OrthogonalRoutes.HeadRoom;
        // A class side whose ends carry multiplicities keeps them a label apart, each beside its own line.
        if (labeledFans)
            Graph.PortPitch = MathF.Max(Graph.PortPitch, Graph.SideStep);
        MakeEndRooms();
        SpreadEnds();
    }

    /// <summary>
    /// Routes for curves along the flow inside the layout (<see cref="LayeredGraph.Curved"/>), as Mermaid 13's layered engine
    /// routes a type whose curve is `curved`: use cases by default, the others when a d3 curve name asks for it. With <paramref
    /// name="linear"/>, for straight lines from point to point.
    /// </summary>
    private void CurveRoutes(bool linear, bool labeledFans) {
        (Graph.Curved, Graph.Linear) = (true, linear);
        if (Graph.HeadRoom == 0)
            Graph.HeadRoom = OrthogonalRoutes.HeadRoom;
        if (labeledFans)
            Graph.PortPitch = MathF.Max(Graph.PortPitch, Graph.SideStep);
        MakeEndRooms();
        SpreadEnds();
    }

    /// <summary>Each multiplicity takes room in its gap with the room before it (Mermaid 13's <c>tailEnd</c> and <c>headEnd</c>).</summary>
    private void MakeEndRooms() {
        for (int e = 0; _classDiagram && e < _lines.Count; e++) {
            Line line = _lines[e];
            if (line.StartText is null && line.EndText is null)
                continue;
            (PixelText? Start, PixelText? End) terminal = TerminalLabels(e);
            bool labeled = line.Text is not null;
            Graph.SetEndRooms(e, EndRoom(EndSize(line.StartText, terminal.Start), line.Start, head: false, labeled), EndRoom(EndSize(line.EndText, terminal.End), line.End, head: true, labeled));
        }
    }

    private void SpreadEnds() {
        for (int i = 0; i < _boxes.Count; i++) {
            Box box = _boxes[i];
            if (box.IsCluster)
                continue;
            // An ER end holds a cardinality mark 18 across, with minPitch beside it (erMetrics).
            if (box.Shape == ShapeKind.Entity && !_usecaseDiagram) {
                Graph.PortPitch = MathF.Max(OrthogonalRoutes.PortPitch, (2 * PixelEdges.EntityMarkerHalfWidth) + OrthogonalRoutes.MinPitch);
                Graph.MarkPitch = (2 * PixelEdges.EntityMarkerHalfWidth) + 2;
            }
            // Ends on a use case's oval keep to the middle half of its side (diagram-usecase/src/layout/prepare.ts); a state's start,
            // end and choice take every line at the middle of a side (diagram-state/src/layout/prepare.ts); any other box of these
            // types gives all but its corners.
            if (box.Shape == PixelShapes.Ellipse) {
                Graph.SetSpans(i, box.Size.X / 2, box.Size.Y / 2);
                Graph.SetReaches(i, OrthogonalRoutes.SideReaches(box.Shape, box.Size.X, box.Size.Y));
            }
            else if (_state13 && box.Shape is ShapeKind.InitialState or ShapeKind.FinalState or ShapeKind.Decision) {
                Graph.SetSpans(i, 0, 0);
            }
        }
    }

    private bool PlaceMindmap(List<GraphLayout.Edge> edges) {
        int count = _boxes.Count;
        if (count == 0 || !LayoutBudget.Fits(count, _options.MaxVertices) || edges.Count != count - 1)
            return false;
        var children = new List<int>[count];
        int[] side = new int[count];
        int[] parents = new int[count];
        float[] extent = new float[count];
        float[] own = new float[count];
        float[] childStart = new float[count];
        float[] tops = new float[count];
        var centers = new Vector2[count];
        for (int i = 0; i < count; i++)
            children[i] = [];
        foreach (GraphLayout.Edge edge in edges) {
            if (edge.From < 0 || edge.From >= edge.To || edge.To >= count)
                return false;
            children[edge.From].Add(edge.To);
            parents[edge.To] = edge.From;
            side[edge.To] = edge.From == 0 ? (edge.ReverseRanking ? -1 : 1) : side[edge.From];
        }
        for (int i = count - 1; i >= 0; i--) {
            if (children[i].Count == 0) {
                extent[i] = _boxes[i].Size.Y;
                own[i] = extent[i] / 2;
                continue;
            }
            float stack = 0;
            float first = own[children[i][0]], last = first;
            foreach (int child in children[i]) {
                last = stack + own[child];
                stack += extent[child] + _options.NodeSpacing;
            }
            stack -= _options.NodeSpacing;
            float middle = (first + last) / 2;
            float low = MathF.Min(0, middle - (_boxes[i].Size.Y / 2));
            float high = MathF.Max(stack, middle + (_boxes[i].Size.Y / 2));
            extent[i] = high - low;
            own[i] = middle - low;
            childStart[i] = -low;
        }
        for (int direction = -1; direction <= 1; direction += 2) {
            float top = 0;
            int first = -1, last = -1;
            foreach (int child in children[0]) {
                if (side[child] != direction)
                    continue;
                first = first < 0 ? child : first;
                last = child;
                tops[child] = top;
                top += extent[child] + _options.NodeSpacing;
            }
            if (first < 0)
                continue;
            // A box comes after the one it hangs from, so in their order each finds its place set.
            for (int i = first; i < count; i++) {
                if (side[i] != direction)
                    continue;
                int parent = parents[i];
                float from = parent == 0 ? 0 : centers[parent].X;
                centers[i] = new(from + (side[i] * (((_boxes[parent].Size.X + _boxes[i].Size.X) / 2) + _options.RankSpacing)), tops[i] + own[i]);
                float at = tops[i] + childStart[i];
                foreach (int child in children[i]) {
                    tops[child] = at;
                    at += extent[child] + _options.NodeSpacing;
                }
            }
            float middle = (centers[first].Y + centers[last].Y) / 2;
            for (int i = 1; i < count; i++) {
                if (side[i] == direction)
                    centers[i].Y -= middle;
            }
        }
        Graph.PlaceNodes(centers, _options.Margin);
        return true;
    }

    /// <summary>Whether the drawing runs from top to bottom: as the source says, or turned that way for a narrow page.</summary>
    internal bool RunsDown => _direction == FlowDirection.Down;

    private static FlowDirection Parse(string direction) => direction switch {
        "BT" => FlowDirection.Up,
        "LR" => FlowDirection.Right,
        "RL" => FlowDirection.Left,
        _ => FlowDirection.Down,
    };
}
