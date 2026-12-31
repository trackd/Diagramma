using System.Numerics;
using Diagramma.Layout.Pixels;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>
/// Flowchart pixel path: rows to sized boxes and edges, <see cref="LayeredGraph"/> for their places, then drawing commands.
/// The cell path (<see cref="FlowchartTextLayout"/>) is separate and unaffected.
/// </summary>
internal sealed partial class FlowchartPixelLayout : IBoxPainter, ITitledDrawing, IDisposable {
    private const float ClusterPadding = 12, EdgeLabelPadding = 4, EdgeWidth = 1.2f, ThickPixels = 3.5f, ThickWeight = 2.6f;
    /// <summary>
    /// Mermaid 13's agentflow frame (render.ts <c>drawFrames</c>): <c>flowRadius</c> corners and a 0.75 pixel line,
    /// <c>groupPad</c> around its content and <c>titlePad</c> under its title.
    /// </summary>
    private const float AgentflowFrameRadius = 10, AgentflowFrameWidth = 0.75f, AgentflowGroupPad = 20, AgentflowTitlePad = 16;
    private readonly MermaidDocument _document;
    private readonly LayoutSettings _options;
    private readonly AgentflowSettings? _agentflowSettings;
    private readonly AgentflowLabelDiagnostics? _agentflowLabels;
    private readonly StyleRegistry _styles;
    private readonly List<Box> _boxes = [];
    private readonly List<Line> _lines = [];
    private readonly List<int> _edgeRows = [];
    private readonly List<int> _drawnEdgeOfSource = [];
    /// <summary>The box of each row of the document, -1 for one without.</summary>
    private int[] _boxOf = [];
    /// <summary>The last shape of a box with no style of its own, with the style and font of all such boxes of it.</summary>
    private BoxLook? _plain;
    private FlowDirection _direction = FlowDirection.Down;
    private SourceSpan _directionSpan;
    private float? _wrappingWidth, _minimumNodeWidth, _flowchartPadding;
    private int[]? _paletteSlots;
    private readonly float? _titleMargin;
    private const float AgentflowTitleSize = 18;
    /// <summary><c>flowchart.subGraphTitleMargin</c>: the room above a frame's title at the top, and for agentflow also below it.</summary>
    private readonly (float Top, float Bottom) _subgraphTitleMargin;
    /// <summary>Where frame titles sit unless a subgraph names its own place.</summary>
    private readonly GroupTitlePlace _groupTitlePlace;
    /// <summary><c>flowchart.inheritDir</c>: a frame with no direction of its own takes the diagram's rather than its parent's.</summary>
    private readonly bool _inheritDirection;
    private readonly bool? _useMaxWidth;
    private readonly bool _markdownAlwaysOn, _markdownUnwrapped, _stepNumbers;
    /// <summary>Whether the theme fills the frame of an embedded diagram like its panel, as Mermaid 13's <c>default</c> and <c>dark</c> do.</summary>
    private readonly bool _embedFrame;
    /// <summary>The corners of an embedded diagram's frame: Mermaid 13's theme radius.</summary>
    private float EmbeddedRadius => Tokens.Radius;
    /// <summary>Whether the theme writes palettes (default, dark and the redux-color ones), whose slots colour subgraphs (shared/src/svg/document.ts paletteSlots).</summary>
    private bool PaletteSlots => _options.Theme?.ReduxColorSlots == true;
    /// <summary>The theme's geometry tokens: the classic family's without a theme.</summary>
    private ThemeTokens Tokens => _options.Theme?.Tokens ?? ThemeTokens.Classic;
    /// <summary>Whether the document is Agentflow, the flowchart dialect this path also draws.</summary>
    private bool IsAgentflow { get; }
    /// <summary>Labels in the theme's <c>fontSize</c> (16 px in the classic family, 14 in redux), or agentflow's own.</summary>
    private LabelFont TextFont => _agentflowSettings?.LabelFont ?? (Tokens.FontSize == 16 ? _options.Font : _options.Font with { Size = MathF.Max(1, _options.Font.Size * Tokens.FontSize / 16) });
    /// <summary>A node padding token, over the diagram's <c>padding</c> (Mermaid 13's <c>flowchart.padding</c>, 15 by default).</summary>
    private float Pad(PaddingToken token) => token.Of(FlowPadding, _options.Padding);
    private float FlowPadding => _flowchartPadding ?? (_options.Padding * 1.5f);

    /// <summary>What an edge is drawn with; its index is its edge in <see cref="Graph"/>.</summary>
    internal sealed class Line(PixelText? text, FlowchartEdgeStroke stroke, EdgeMarker start, EdgeMarker end, string id, string label) {
        internal PixelText? Text => text;
        internal FlowchartEdgeStroke Stroke => stroke;
        internal EdgeMarker Start => start;
        internal EdgeMarker End => end;
        internal string Id => id;
        internal string Label => label;
    }

    /// <summary>The style and font of a box, or of all boxes of a shape that have no style of their own.</summary>
    private sealed class BoxLook(ShapeKind shape, StrongBox<SceneStyle> style, in LabelFont font) {
        internal readonly ShapeKind Shape = shape;
        internal readonly StrongBox<SceneStyle> Style = style;
        internal readonly LabelFont Font = font;
    }
    private static readonly StrongBox<SceneStyle> Unstyled = new();

    /// <summary>A node or subgraph; its index is its item in <see cref="Graph"/>.</summary>
    internal sealed class Box : IDrawnBox {
        internal required int Row { get; init; }
        internal required string Id { get; init; }
        internal required string Label { get; init; }
        internal required PixelText Text { get; set; }
        internal required ShapeKind Shape { get; init; }
        // Boxes without a style of their own share theirs: a style is a large value to copy.
        internal required StrongBox<SceneStyle> SharedStyle { private get; set; }
        internal ref readonly SceneStyle Style => ref SharedStyle.Value;
        internal required StrongBox<SceneStyle> SharedSourceStyle { private get; init; }
        /// <summary>The author's style, without the theme's.</summary>
        internal ref readonly SceneStyle SourceStyle => ref SharedSourceStyle.Value;
        public int Depth { get; set; }
        public Vector2[] Outline { get; set; } = [];
        internal Vector2 LabelCenter { get; set; }
        public bool IsCluster => Shape == ShapeKind.Cluster;
        /// <summary>The label's frame, which decides the arcs of Mermaid 13's cloud.</summary>
        internal Vector2? CloudFrame { get; set; }
        internal bool IsCollapsed { get; init; }
        /// <summary>The colour of a collapsed card's dashed rule, when not its border's.</summary>
        internal int? CardRule { get; init; }
        internal bool IsRefdoc { get; init; }
        /// <summary>The diagram the node holds, for a <c>mermaid id { … }</c> block.</summary>
        internal EmbeddedPicture? Embedded { get; init; }
        internal float? CornerRadius { get; init; }
        internal float? ThemeStrokeWidth { get; init; }
        /// <summary>Where a frame's title sits.</summary>
        internal GroupTitlePlace TitlePlace { get; init; }
        internal float StrokeWidth => (SourceStyle.Width ?? ThemeStrokeWidth ?? Style.Width ?? 1) * PixelScene.LinePixel;
        internal int Stroke => Style.Stroke.IsDefault ? PixelScene.Foreground : Style.Stroke.Paint;
        public int? Fill => Style.Fill.IsDefault ? null : Style.Fill.Paint;
        internal int Color => Style.Color.IsDefault ? PixelScene.Foreground : Style.Color.Paint;
    }

    private FlowchartPixelLayout(MermaidDocument document, in LayoutSettings options) {
        Graph = _read;
        _document = document;
        _options = options;
        _markdownAlwaysOn = ThemeReader.MarkdownAlwaysOn(document);
        _markdownUnwrapped = FlowchartConfiguration.MarkdownUnwrapped(document);
        _stepNumbers = !FlowchartDialect.IsAgentflow(document) && FlowchartConfiguration.StepNumbers(document);
        _embedFrame = document.HasEmbeddedDiagrams && ThemeReader.FillsEmbeddedFrames(document, options);
        _styles = new(lenient: true, hostEntries: options.MaxStyleEntries, flowIds: true);
        bool agentflow = FlowchartDialect.IsAgentflow(document);
        _subgraphTitleMargin = FlowchartConfiguration.SubgraphTitleMargin(document, agentflow);
        _groupTitlePlace = FlowchartConfiguration.GroupTitlePosition(document, agentflow);
        _inheritDirection = FlowchartConfiguration.InheritDirection(document);
        IsAgentflow = agentflow;
        if (agentflow) {
            _agentflowLabels = new(document);
            _agentflowSettings = AgentflowConfiguration.Agentflow(document, options);
            _options = _agentflowSettings.Value.Options;
        }
        else {
            (float? WrapWidth, float? MinWidth, float? Padding, float? NodeSpacing, float? RankSpacing, float? DiagramPadding, float? TitleMargin, bool? UseMaxWidth) config = FlowchartConfiguration.FlowchartGeometry(document);
            (_wrappingWidth, _minimumNodeWidth, _flowchartPadding) = (config.WrapWidth, config.MinWidth, config.Padding);
            _titleMargin = config.TitleMargin;
            _useMaxWidth = config.UseMaxWidth;
            _options = options with {
                NodeSpacing = config.NodeSpacing ?? options.NodeSpacing,
                // Never below an arrowhead and its lead (Mermaid 13's D601), so an edge between two boxes stays visible.
                RankSpacing = MathF.Max(ArrowheadFloor(options.Theme), config.RankSpacing ?? options.RankSpacing),
                Margin = config.DiagramPadding ?? options.Margin,
                // `flowchart.padding` is FlowPadding, the `padding` a padding token names (diamonds in every theme, the classic
                // family's nodes; render/prepare.ts). It is not the host's Padding, which scales the tokens' own pixels.
            };
        }
    }

    // What tests check the drawing against.
    internal LayeredGraph Graph { get; private set; }
    // The graph as it was read, from the shared pool; a narrower arrangement may take its place in Graph.
    private readonly LayeredGraph _read = new(pooled: true);

    public void Dispose() => _read.Dispose();


    /// <summary>
    /// The least gap between ranks: an arrowhead's trim and its lead (Mermaid 13's D601, diagram-flowchart
    /// render/prepare.ts: <c>pointTrim</c> plus <c>LEAD</c>), or 24 without a theme to size it.
    /// </summary>
    private static float ArrowheadFloor(DiagramTheme? theme) =>
        theme is null ? 24 : theme.ArrowheadGap + MathF.Max(0, theme.ArrowheadLength - 1) + 6;
    internal IReadOnlyList<Box> Boxes => _boxes;
    /// <summary>Per edge: the clipped route and the curve drawn, both empty for an edge that is not drawn.</summary>
    internal List<(Vector2[] Route, Vector2[] Curve)> Drawn { get; } = [];
    internal IReadOnlyList<Line> Lines => _lines;

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        bool drawn = Arrange(document, options, caption, false, out scene, out size, out FlowchartPixelLayout layout);
        layout.Dispose();
        return drawn;
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, bool keep,
        out PixelSceneBuilder scene, out Vector2 size, out FlowchartPixelLayout layout) {
        layout = new FlowchartPixelLayout(document, options);
        scene = new PixelSceneBuilder(options.DrawnOnce) {
            UseMaxWidth = layout._agentflowSettings?.UseMaxWidth ?? layout._useMaxWidth
        };
        size = default;
        if (!layout.Read())
            return false;
        if (layout._swimlanes) {
            scene.UseMaxWidth = ThemeReader.Swimlanes(document, out LaneTuning tuning) ?? scene.UseMaxWidth;
            size = layout.DrawSwimlanes(scene, caption, tuning);
            return true;
        }
        if (!layout.Arrange())
            return false;
        size = layout.Draw(scene, caption, keep);
        // Where a line runs through an `auto` title at every top place, the diagram once more with those titles at the bottom,
        // kept where fewer lines run through the titles. What the second pass reports, the first did.
        if (layout._crossedTitles is { } crossed) {
            int reported = document.Diagnostics.Length;
            var low = new FlowchartPixelLayout(document, options) { _lowTitles = crossed };
            if (low.Read() && low.Arrange()) {
                var lowScene = new PixelSceneBuilder { UseMaxWidth = scene.UseMaxWidth };
                Vector2 lowSize = low.Draw(lowScene, caption, keep);
                if (low._titleCrossings < layout._titleCrossings)
                    (layout, low, scene, size) = (low, layout, lowScene, lowSize);
            }
            low.Dispose();
            document.RewindDiagnostics(reported);
        }
        const float integerPixelLimit = 2147483648f;
        if (!(size.X >= 0 && size.X < integerPixelLimit && size.Y >= 0 && size.Y < integerPixelLimit)) {
            return MermaidLimits.FailSize(document, document.Root.Span);
        }
        layout._agentflowLabels?.Report();
        return true;
    }

    private ref T Data<T>(int row) where T : struct => ref _document.Table<T>().Items[_document.Row(row).Payload];

    /// <summary>The boxes' ids as the author wrote them, for <c>grid.placements</c> and the order of equal boxes in lanes; null for any other engine.</summary>
    private ReadOnlyMemory<char>[]? GridIds() {
        if (_options.Engine is not (GraphEngine.Grid or GraphEngine.Swimlane))
            return null;
        var ids = new ReadOnlyMemory<char>[_boxes.Count];
        for (int i = 0; i < ids.Length; i++) {
            ref readonly FlowchartNodeData data = ref Data<FlowchartNodeData>(_boxes[i].Row);
            ids[i] = (data.GeneratedId ?? _document.Text(data.Id).ToString()).AsMemory();
        }
        return ids;
    }

    /// <summary>
    /// The boxes' own grid placements, <c>@{ row, column, horizontalAlign, verticalAlign }</c> on a node or subgraph, a later
    /// value over an earlier one; null for any other engine or when no box has one.
    /// </summary>
    private GridRawPlacement[]? GridOwn() {
        if (_options.Engine != GraphEngine.Grid)
            return null;
        GridRawPlacement[]? own = null;
        for (int row = 1; row < _document.NodeCount; row++) {
            ref SyntaxRow syntax = ref _document.Row(row);
            if (syntax.Kind != SyntaxKind.FlowchartNodeProperty || (_boxOf[syntax.Parent] is var box && (box < 0 || _boxes[box].Row != syntax.Parent)))
                continue;
            ref readonly FlowchartPairData pair = ref Data<FlowchartPairData>(row);
            ReadOnlySpan<char> name = pair.Name(_document), value = pair.ValueText(_document);
            if (name is not ("row" or "column" or "horizontalAlign" or "verticalAlign"))
                continue;
            if (own is null) {
                own = new GridRawPlacement[_boxes.Count];
                Array.Fill(own, GridRawPlacement.None);
            }
            ref GridRawPlacement placement = ref own[box];
            switch (name) {
                case "row":
                    placement.Row = GridConfig.Coordinate(value, pair.QuotedValue);
                    break;
                case "column":
                    placement.Column = GridConfig.Coordinate(value, pair.QuotedValue);
                    break;
                case "horizontalAlign":
                    placement.HorizontalAlign = GridConfig.Align(value, horizontal: true);
                    break;
                default:
                    placement.VerticalAlign = GridConfig.Align(value, horizontal: false);
                    break;
            }
        }
        return own;
    }

    private bool Fail(SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        _document.Error(span, code, cap);
        return false;
    }

    private bool ValidateLabel(string label, SourceSpan span) =>
        SyntaxReader.ValidDiagramLabel(label, literal: true, maxLength: _options.MaxLabelLength)
        || Fail(span, label.Length > _options.MaxLabelLength ? DiagnosticCode.TextTooLong : DiagnosticCode.InvalidLabelText, Cap.Length(_options.MaxLabelLength, "A label", host: true, label.Length));

    private bool Read() {
        if (_agentflowSettings is { } config)
            (_wrappingWidth, _minimumNodeWidth, _flowchartPadding) = (config.WrappingWidth, config.MinNodeWidth, config.Padding);
        // Most graphs have as many boxes and edges as were read; a folded group has fewer.
        int nodes = _document.Table<FlowchartNodeData>().Items.Count, edges = _document.Table<FlowchartEdgeData>().Items.Count;
        _boxOf = new int[_document.NodeCount];
        Array.Fill(_boxOf, -1);
        _boxes.EnsureCapacity(nodes);
        _lines.EnsureCapacity(edges);
        _edgeRows.EnsureCapacity(edges);
        Graph.ReserveNodes(nodes);
        Graph.ReserveEdges(edges);
        var links = new List<int>();
        // Styles first: bold text is wider.
        for (int row = 1; row < _document.NodeCount; row++) {
            ref SyntaxRow syntax = ref _document.Row(row);
            switch (syntax.Kind) {
                case SyntaxKind.FlowchartDiagram or SyntaxKind.AgentflowDiagram:
                    ref FlowchartDiagramData diagram = ref Data<FlowchartDiagramData>(row);
                    _direction = DiagramDirections.Flow(diagram.Direction);
                    _directionSpan = diagram.DirectionSpan;
                    // `swimlane` lanes: the header without another `layout` in the text, or `layout: swimlane` (Mermaid 13's flowchart
                    // `layoutParts`); agentflow takes the engine.
                    _swimlanes = _options.Engine == GraphEngine.Swimlane ? !IsAgentflow
                        : IsSwimlane(row) && (!ThemeReader.HasConfiguration(_document) || ThemeReader.Read(_document).Layout is null);
                    break;
                case SyntaxKind.StyleClassDefinition or SyntaxKind.StyleClassAssignment or SyntaxKind.StyleStatement:
                    if (!_styles.Parse(_document.Text(syntax.Span)))
                        return Fail(syntax.Span, _styles.LimitExceeded ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, _styles.Over);
                    break;
                case SyntaxKind.StyleClassReference when _agentflowSettings is null && _document.Row(syntax.Parent).Kind is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph:
                    if (!_styles.AddClass(Id(syntax.Parent), _document.Text(syntax.Span)))
                        return Fail(syntax.Span, DiagnosticCode.StyleLimitExceeded, _styles.Over);
                    break;
                case SyntaxKind.LinkStyle:
                    links.Add(row);
                    ReadLinkFont(row);
                    break;
                case SyntaxKind.FlowchartNodeProperty: {
                    SourceSpan key = Data<FlowchartPairData>(row).Key;
                    bool edge = _document.Row(syntax.Parent).Kind == SyntaxKind.FlowchartEdge;
                    ReadOnlySpan<char> name = Data<FlowchartPairData>(row).Name(_document);
                    if (_agentflowSettings is not null && edge && name is "class")
                        break;
                    if (IsAgentflow && !edge) {
                        if (_document.Row(syntax.Parent).Kind == SyntaxKind.None)
                            break;
                        ref FlowchartNodeData owner = ref Data<FlowchartNodeData>(syntax.Parent);
                        if (owner.AgentflowConnector && syntax.Span.Start < owner.AgentflowConnectorDeclaration.Start)
                            break;
                        if (_document.Row(syntax.Parent).Kind == SyntaxKind.FlowchartSubgraph && syntax.Span.Start < _document.Row(syntax.Parent).Span.Start)
                            break;
                        if (name is "view" or "shape" or "labelType")
                            break;
                        if (name is not ("shape" or "label" or "view" or "icon" or "img" or "form" or "pos" or "w" or "h" or "class" or "style" or "labelType"))
                            break;
                    }
                    if (edge && name is "step" && DrawsStep(syntax.Parent))
                        break;
                    // A grid placement is copied as written: the grid engine checks it, every other engine ignores it (shared/layout/placement.ts).
                    if (!edge && name is "row" or "column" or "horizontalAlign" or "verticalAlign")
                        break;
                    if (edge && name is "curve" && Curve(Data<FlowchartPairData>(row).ValueText(_document)) is not null)
                        break;
                    // An animated edge's dashes: drawn, and moving in SVG (Mermaid 13 shared/src/parser/flow-model.ts edgeData).
                    if (edge && ((name is "animate" && Data<FlowchartPairData>(row).ValueText(_document) is "true" or "false")
                        || (name is "animation" && Data<FlowchartPairData>(row).ValueText(_document) is "fast" or "slow"))) {
                        break;
                    }

                    if (!edge && name is "view" && _document.Row(syntax.Parent).Kind == SyntaxKind.FlowchartNode && Data<FlowchartNodeData>(syntax.Parent).Embedded > 0 &&
                        Data<FlowchartPairData>(row).ValueText(_document) is "collapsed" or "expanded") {
                        break;
                    }

                    if (!edge && name is "view" && _document.Row(syntax.Parent).Kind == SyntaxKind.FlowchartSubgraph &&
                        Data<FlowchartPairData>(row).ValueText(_document) is "collapsed" or "expanded") {
                        break;
                    }

                    if (!edge && name is "icon" or "form" or "pos" or "h" && HasIconMetadata(syntax.Parent))
                        break;
                    // A subgraph's own title place (diagram-flowchart/src/render/prepare.ts:57-65,553-559); one that is not a place is ignored with a warning.
                    if (!edge && !IsAgentflow && name is "titlePosition" && _document.Row(syntax.Parent).Kind == SyntaxKind.FlowchartSubgraph &&
                        FlowchartConfiguration.ReadPlace(Data<FlowchartPairData>(row).ValueText(_document), topOnly: false) != GroupTitlePlace.Unset) {
                        break;
                    }

                    if (!edge && _agentflowSettings is null && (name is "img" ||
                        (name is "pos" or "w" or "h" or "constraint" && HasImageMetadata(syntax.Parent)))) {
                        break;
                    }

                    if (edge || name is not ("shape" or "label" or "labelType"))
                        _document.Report(DiagnosticSeverity.Warning, key, DiagnosticCode.NotRendered);
                    break;
                }
            }
        }
        // Agentflow lays out the collapsed cards before the vertices (diagram-agentflow layout/prepare.ts nodeViews).
        for (int pass = IsAgentflow ? 0 : 1; pass <= 1; pass++) {
            for (int row = 1; row < _document.NodeCount; row++) {
                SyntaxKind kind = _document.Row(row).Kind;
                if (kind is not (SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph) || CollapsedOwner(row) >= 0
                    || (IsAgentflow && pass == 0 != (kind == SyntaxKind.FlowchartSubgraph && Data<FlowchartNodeData>(row).AgentflowCollapsed))) {
                    continue;
                }

                if (!AddBox(row, _agentflowSettings is null ? null : Data<FlowchartNodeData>(row).AgentflowClasses))
                    return false;
            }
        }
        for (int row = 1; row < _document.NodeCount; row++) {
            if (_document.Row(row).Kind is not (SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph))
                continue;
            int owner = CollapsedOwner(row);
            if (owner >= 0)
                _boxOf[row] = _boxOf[owner];
        }
        // A forward reference can be adopted by a subgraph declared after it, so parents come last.
        for (int i = 0; i < _boxes.Count; i++) {
            int parent = ParentOf(_boxes[i].Row);
            for (int up = parent; _document.Row(up).Kind == SyntaxKind.FlowchartSubgraph; up = ParentOf(up))
                _boxes[i].Depth++;
            if (_boxes[i].IsCluster && _boxes[i].Depth >= _options.MaxDepth)
                return Fail(_document.Row(_boxes[i].Row).Span, DiagnosticCode.SubgraphTooDeep, Cap.Depth(_options.MaxDepth, "Subgraphs", host: true));
            if (_boxes[i].Depth > 0)
                Graph.SetParent(i, _boxOf[parent]);
        }
        for (int row = 1; row < _document.NodeCount; row++) {
            if (_document.Row(row).Kind == SyntaxKind.FlowchartEdge && !AddEdge(row))
                return false;
        }
        // Diagram defaults, link styles, then per-edge metadata.
        _linkStyles = new (SceneStyle, EdgeCurve?)[_lines.Count];
        if (_agentflowSettings is not null) {
            for (int index = 0; index < _edgeRows.Count; index++) {
                ref FlowchartEdgeData data = ref Data<FlowchartEdgeData>(_edgeRows[index]);
                SceneStyle style = _styles.Resolve(data.AgentflowGeneratedId ?? _document.Text(data.Id).ToString(), data.AgentflowClasses,
                    includeAssignments: false, includeDefault: false, includeDirect: false);
                _linkStyles[index].Style = style;
            }
        }
        else {
            // `class e1 hot` styles the line a source calls `e1@-->`.
            for (int index = 0; index < _edgeRows.Count; index++) {
                ref FlowchartEdgeData data = ref Data<FlowchartEdgeData>(_edgeRows[index]);
                if (!data.Id.IsEmpty)
                    _linkStyles[index].Style = _styles.Resolve(_document.Text(data.Id).ToString(), null, includeDefault: false, includeDirect: false);
            }
        }
        ThemeReader.CurveSetting curveSetting = FlowchartConfiguration.FlowchartCurve(_document);
        if (curveSetting.Present) {
            EdgeCurve? curve = Rounded(curveSetting.Curve);
            if (curve is null) {
                _document.Report(DiagnosticSeverity.Info, curveSetting.Span, DiagnosticCode.NotRendered);
            }
            else {
                for (int edge = 0; edge < _linkStyles.Length; edge++)
                    _linkStyles[edge].Curve = curve;
            }
        }
        foreach (int row in links)
            ApplyLinks(row, defaults: true);
        // Mermaid 13 routes edges by the diagram's curve (diagram-flowchart/src/render/prepare.ts, `curveRouting` in
        // shared/src/svg/route.ts): its default `rounded` and the step curves at right angles on tracks, `linear` and
        // the d3 curves as they come. Agentflow keeps its own routes.
        EdgeCurve? diagramCurve = _linkStyles.Length > 0 ? _linkStyles[0].Curve : curveSetting.Present ? curveSetting.Curve : null;
        // The d3 curve names (basis, bumpX, …, natural) are all Mermaid 13's one `curved` drawing (shared/src/svg/route.ts
        // D3_CURVES): each crossing of a gap is one S along the flow, or runs along a level of its own.
        _routing = diagramCurve is null or EdgeCurve.RoundedOrthogonal ? EdgeRouting.Stepped : ThemeReader.Routing(diagramCurve.Value);
        foreach (int row in links)
            ApplyLinks(row, defaults: false);
        _animation = new byte[_lines.Count];
        for (int edge = 0; edge < _edgeRows.Count; edge++) {
            EdgeCurve? curve = null;
            bool animate = false;
            byte speed = 0;
            for (int child = _document.Row(_edgeRows[edge]).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
                if (_document.Row(child).Kind != SyntaxKind.FlowchartNodeProperty)
                    continue;
                ref FlowchartPairData property = ref Data<FlowchartPairData>(child);
                ReadOnlySpan<char> name = property.Name(_document), value = property.ValueText(_document);
                if (name is "curve")
                    curve = Curve(value);
                else if (name is "animate" && value is "true" or "false")
                    animate = value is "true";
                else if (name is "animation" && value is "fast" or "slow")
                    speed = value is "slow" ? StrokePattern.SlowSeconds : StrokePattern.FastSeconds;
            }
            if (curve is not null)
                _linkStyles[edge].Curve = curve;
            // Animated with animate: true or any animation, 20 s a run (fast, and a bare animate) or 50 s (slow) (animateEdge).
            if (animate || speed != 0)
                _animation[edge] = speed != 0 ? speed : StrokePattern.FastSeconds;
        }
        return true;
    }

    private (SceneStyle Style, EdgeCurve? Curve)[] _linkStyles = [];
    /// <summary>Each edge's animation, the seconds of a run (<see cref="StrokePattern.AnimationSeconds"/>); 0 for a still edge.</summary>
    private byte[] _animation = [];
    private EdgeRouting _routing;
    /// <summary>Whether edges are routed at right angles on tracks (<see cref="LayeredGraph.Stepped"/>) and drawn with rounded corners by default.</summary>
    private bool Stepped => _routing == EdgeRouting.Stepped;

    private int CollapsedOwner(int row) {
        if (!IsAgentflow) {
            int collapsed = -1;
            for (int parent = _document.Row(row).Parent; _document.Row(parent).Kind == SyntaxKind.FlowchartSubgraph; parent = _document.Row(parent).Parent) {
                if (Data<FlowchartNodeData>(parent).AgentflowCollapsed)
                    collapsed = parent;
            }

            return collapsed;
        }
        int owner = Data<FlowchartNodeData>(row).AgentflowCollapseOwner;
        return owner > 0 ? owner : -1;
    }

    /// <summary>
    /// A subgraph's place in the palette: before the subgraphs in it, those beside each other in the order of their <c>end</c>s,
    /// whatever order they were opened in (diagram-flowchart render/nesting.ts <c>paletteOrder</c>).
    /// </summary>
    private int PaletteSlot(int row) => (_paletteSlots ??= NumberSubgraphs())[row];

    private int[] NumberSubgraphs() {
        int rows = _document.NodeCount, closed = 0;
        int[] slots = new int[rows], rented = ArrayPool<int>.Shared.Rent(rows * 3);
        // First child, next sibling and the rows by their closing order.
        Span<int> child = rented.AsSpan(0, rows), next = rented.AsSpan(rows, rows), order = rented.AsSpan(rows * 2, rows);
        child.Clear();
        order.Clear();
        for (int row = 1; row < rows; row++) {
            if (_document.Row(row).Kind != SyntaxKind.FlowchartSubgraph)
                continue;
            int place = Data<FlowchartNodeData>(row).CloseOrder;
            order[place] = row;
            closed = Math.Max(closed, place);
        }
        for (int place = closed; place > 0; place--) {
            if (order[place] is not (> 0 and int row))
                continue;
            int parent = _document.Row(row).Parent;
            if (_document.Row(parent).Kind != SyntaxKind.FlowchartSubgraph)
                parent = 0;
            next[row] = child[parent];
            child[parent] = row;
        }
        int slot = 0;
        for (int at = child[0]; at > 0;) {
            slots[at] = slot++;
            int following = child[at] > 0 ? child[at] : next[at];
            for (int up = _document.Row(at).Parent; following == 0 && _document.Row(up).Kind == SyntaxKind.FlowchartSubgraph; up = _document.Row(up).Parent)
                following = next[up];
            at = following;
        }
        ArrayPool<int>.Shared.Return(rented);
        return slots;
    }

    /// <summary>The direction the row flows in: that of the innermost group around it with one of its own, else the diagram's.</summary>
    private FlowDirection FlowAt(int row) {
        for (int up = ParentOf(row); _document.Row(up).Kind == SyntaxKind.FlowchartSubgraph; up = ParentOf(up)) {
            if (Data<FlowchartNodeData>(up).Direction is { } own)
                return DiagramDirections.Flow(own);
        }

        return _direction;
    }

    private int ParentOf(int row) => IsAgentflow
        ? Data<FlowchartNodeData>(row).AgentflowParent : _document.Row(row).Parent;

    private static EdgeCurve? Curve(ReadOnlySpan<char> name) => Rounded(ThemeReader.ParseCurve(name));

    /// <summary>Mermaid 13's `rounded` in a flowchart: the route as it is, corners rounded (stepped routes turn on their tracks).</summary>
    private static EdgeCurve? Rounded(EdgeCurve? curve) => curve is EdgeCurve.RoundedStep ? EdgeCurve.RoundedOrthogonal : curve;

    /// <summary>
    /// An edge's dash pattern with its cap (diagram-flowchart render/render.ts edgeLine): the edges' group draws round caps, a
    /// dotted edge butt ones, and the author's <c>stroke-linecap</c> wins over both. A dotted edge is 2 2.
    /// An animated edge's 9 5 replaces its own pattern and an author's, its offset dropped, with round caps unless the author
    /// set one; SVG moves it, every other output draws it still. Null for a solid line.
    /// </summary>
    private StrokePattern? EdgePattern(int e) {
        ref readonly SceneStyle style = ref _linkStyles[e].Style;
        bool dotted = _lines[e].Stroke == FlowchartEdgeStroke.Dotted;
        return _animation.Length > e && _animation[e] != 0 ? StrokePattern.Animated(_animation[e], style.LineCap)
            : style.Dashes(dotted ? DottedEdge : null, dotted ? StrokeCap.Butt : StrokeCap.Round);
    }

    private void ApplyLinks(int row, bool defaults) {
        var css = new StringBuilder();
        StrokePattern? pattern = null;
        float? offset = null;
        StrokeCap? cap = null;
        for (int child = _document.Row(row).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
            if (_document.Row(child).Kind != SyntaxKind.StyleDeclaration)
                continue;
            var declaration = new StyleDeclaration(new SyntaxNode(_document, child));
            switch (declaration.Property) {
                case "stroke-dasharray":
                    if (StyleRegistry.Dash(declaration.Value, out StrokePattern parsed))
                        pattern = parsed;
                    else
                        NotDrawn();
                    break;
                case "stroke-dashoffset":
                    if (StyleRegistry.DashLength(declaration.Value, out float shift))
                        offset = shift;
                    else
                        NotDrawn();
                    break;
                // How the dashes end (Mermaid 13 spreads the author's line style over the edge's own cap, core svg/declarations.ts).
                case "stroke-linecap":
                    if (StyleRegistry.LineCap(declaration.Value) is { } read)
                        cap = read;
                    else
                        NotDrawn();
                    break;
                case "stroke" or "stroke-width" or "color" or "font-size" or "font-weight" or "font-style" or "text-decoration" or "opacity"
                    or "stroke-opacity" or "stroke-linejoin" or "font-family" or "letter-spacing":
                    css.Append(css.Length > 0 ? "," : string.Empty).Append(declaration.Property).Append(':').Append(declaration.Value);
                    break;
                // An edge's line has no inside, so there is nothing missing.
                // The statement's parser says that a blend mode is not drawn.
                case "fill" or "fill-opacity" or "mix-blend-mode":
                    break;
                default:
                    NotDrawn();
                    break;
            }

            // One Mermaid 13 drops too has its warning already (StyleStatements.Declaration).
            void NotDrawn() {
                if (defaults && StyleValues.Dropped(declaration.Property, declaration.Value) is null)
                    _document.Report(DiagnosticSeverity.Info, _document.Row(child).Span, DiagnosticCode.NotRendered);
            }
        }
        SceneStyle style = default;
        if (css.Length > 0)
            StyleRegistry.Css(css.ToString(), out style);
        if (pattern is not null)
            style = style with { StrokeDash = offset is { } start ? pattern.Value.WithOffset(start) : pattern };
        // An offset also moves the dashes an earlier statement, or a dotted edge, gives.
        style = style with { More = offset is null ? style.More : (style.More ?? new()) with { DashOffset = offset }, LineCap = cap };
        var statement = new LinkStyle(new SyntaxNode(_document, row));
        EdgeCurve? curve = Curve(statement.Interpolate);
        if (defaults && statement.HasInterpolate && curve is null)
            _document.Report(DiagnosticSeverity.Info, statement.InterpolateSpan, DiagnosticCode.NotRendered);
        for (int child = _document.Row(row).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
            if (_document.Row(child).Kind != SyntaxKind.LinkStyleTarget)
                continue;
            int? index = new LinkStyleTarget(new SyntaxNode(_document, child)).Index;
            if (index is null && defaults) {
                for (int i = 0; i < _linkStyles.Length; i++)
                    Merge(ref _linkStyles[i]);
            }
            else if (index is { } edge && !defaults) {
                if (edge < _drawnEdgeOfSource.Count) {
                    int drawn = _drawnEdgeOfSource[edge];
                    if (drawn >= 0)
                        Merge(ref _linkStyles[drawn]);
                }
                else {
                    _document.Report(DiagnosticSeverity.Warning, _document.Row(child).Span, DiagnosticCode.NotRendered);
                }
            }
        }

        void Merge(ref (SceneStyle Style, EdgeCurve? Curve) link) {
            link = (link.Style.Merge(style), curve ?? link.Curve);
        }
    }

    /// <summary>The boxes that are groups.</summary>
    private int _groupCount;

    /// <summary>The id a node's or subgraph's row is drawn, and styled, by.</summary>
    private string Id(int row) {
        ref FlowchartNodeData data = ref Data<FlowchartNodeData>(row);
        return data.GeneratedId ?? _document.Text(data.Id).ToString();
    }

    /// <summary>The name <c>data-ast</c> has for a subgraph, null for a node's own id: one with only a title is <c>subGraph0</c>, by its <c>end</c>.</summary>
    private AstName? AstOf(int row) {
        if (!AstNames.On || _document.Row(row).Kind != SyntaxKind.FlowchartSubgraph)
            return null;
        ref FlowchartNodeData data = ref Data<FlowchartNodeData>(row);
        ReadOnlySpan<char> id = _document.Text(data.Id);
        if ((data.LabelForm & FlowchartLabelFlags.Quoted) != 0 && id is ['`', .. var inside, '`'])
            id = inside;
        return data.GeneratedId is null && (id.IsEmpty || (!IsAgentflow && (id.IndexOfAny(' ', '\t') >= 0 || IsBlankAfter(data)))) ? new("s:", "subGraph", Suffix: string.Create(CultureInfo.InvariantCulture, $"{Math.Max(data.CloseOrder - 1, 0)}")) : new("s:", data.GeneratedId ?? id.ToString());
    }

    // `subgraph title   `: v12 reads the blanks after a lone word as part of a title, which then is no id.
    private bool IsBlankAfter(in FlowchartNodeData data) =>
        (data.LabelForm & FlowchartLabelFlags.Quoted) == 0 && data.Id.End < _document.SourceText.Length && _document.SourceText[data.Id.End] is ' ' or '\t'
            && _document.SourceText[data.Id.End..].TrimStart(" \t") is [] or ['\n' or '\r', ..];

    /// <summary>The name of an edge that is drawn to a collapsed subgraph: it stays that of the nodes written. Null for the others.</summary>
    private AstName? AstOfEdge(int row) {
        ref FlowchartEdgeData data = ref Data<FlowchartEdgeData>(row);
        if (!AstNames.On || (_boxes[_boxOf[data.From]].Row == data.From && _boxes[_boxOf[data.To]].Row == data.To))
            return null;
        return new("e:", Suffix: SvgAstIds.Escape(Id(data.From), SvgAstScheme.Reserved) + ">" + SvgAstIds.Escape(Id(data.To), SvgAstScheme.Reserved));
    }

    /// <summary>What a box is drawn in: <paramref name="style"/>, the author's, over the theme's.</summary>
    private SceneStyle BoxStyle(int row, ShapeKind shape, SceneStyle style, bool cluster, bool collapsed, bool hasInk, out int? cardRule) {
        ref FlowchartNodeData data = ref Data<FlowchartNodeData>(row);
        // A filled circle and a fork bar are one symbol, in its stroke; an authored fill does not reach them (diagram-flowchart
        // render/render.ts, shared/src/shapes/extended.ts filledCircle and fork).
        if (PixelShapes.IsBrace(shape) || (_options.Theme is not null && shape is ShapeKind.InitialState or ShapeKind.ForkState or ShapeKind.JoinState))
            style = style with { Fill = default };
        if (!cluster && style.Color.IsDefault && PixelChart.Ground(style.Fill, (_options.Theme?.Background ?? 0xffffff).Rgb, out int ground) && hasInk)
            // theme.ink(fill) (core/src/theme/theme.ts): the node text where it meets AA on the fill, else black or white.
            style = style with { Color = TextColor.Of(_options.Theme is { } inkTheme ? PixelChart.ReadableOn(inkTheme.NodeText.Rgb, ground) : PixelChart.Contrast(ground)) };
        if (cluster && _options.Theme is { } modern && (_agentflowSettings is null || !style.Fill.IsDefault))
            style = PixelClusters.TitleInk(style, modern);
        SceneStyle baseStyle = _options.Theme?.Style(shape) ?? default;
        // The solid symbols, the filled and stop circles and the fork bar, are inked as a node's outline, in the indigo themes as
        // the lines (diagram-flowchart theme/table.ts), or in an authored flowchartSymbolColor, under a slot or a style
        // (render/render.ts themeOwn, D909). The stop circle's disc is filled as a node.
        if (_options.Theme is { } inked && !cluster && shape is ShapeKind.InitialState or ShapeKind.FinalState or ShapeKind.ForkState or ShapeKind.JoinState) {
            SceneStyle node = inked.Style(ShapeKind.Rectangle);
            baseStyle = baseStyle with {
                Fill = shape == ShapeKind.FinalState ? node.Fill : default,
                Stroke = inked.FlowchartSymbol is int symbol ? TextColor.Of(symbol) : inked.Tokens.Family == ThemeFamily.Indigo ? TextColor.Of(inked.Line) : node.Stroke,
            };
        }
        bool slotted = false;
        // A collapsed subgraph is a card in its own slot (diagram-flowchart render/render.ts shapeAttrsOf).
        if ((cluster || collapsed) && PaletteSlots && _agentflowSettings is null && _options.Theme is { } theme) {
            TextColor own = baseStyle.Fill;
            baseStyle = theme.ClusterSlot(PaletteSlot(row), baseStyle, out slotted);
            // A dark theme's slots have no fill of their own: the card keeps mainBkg.
            if (collapsed && theme.IsDark == true)
                baseStyle = baseStyle with { Fill = own };
        }
        // The gradient is every other outline's but a solid symbol's in its own color (flowchartSymbolColor, which the indigo themes set).
        if (_options.Theme is { Gradient: not null } outlined && _agentflowSettings is null && !slotted
            && !((outlined.FlowchartSymbol is not null || outlined.Tokens.Family == ThemeFamily.Indigo)
                && shape is ShapeKind.InitialState or ShapeKind.FinalState or ShapeKind.ForkState or ShapeKind.JoinState)) {
            baseStyle = baseStyle with { Stroke = TextColor.GradientOutline };
        }

        if (_agentflowSettings is not null)
            baseStyle = baseStyle with { StrokeWidth = (byte)Tokens.StrokeWidth };
        if (cluster && _agentflowSettings is not null) {
            // Expanded Agentflow frames are unfilled until a palette or author style supplies a fill.
            baseStyle = (_options.Theme?.Style(ShapeKind.RoundedRectangle) ?? default) with {
                Fill = default,
                Color = _options.Theme is { } frameTheme ? TextColor.Of(frameTheme.Title) : default,
                StrokeWidth = 1,
            };
        }
        if (_agentflowSettings is { Borders.Count: > 0 } palette) {
            int slot = cluster || collapsed
                ? (7 + (data.AgentflowPaletteOrder % Math.Max(1, palette.Borders.Count - 7))) % palette.Borders.Count
                : data.AgentflowConnector ? 5 : data.AgentflowRefdoc ? 4 : data.Shape switch {
                    FlowchartNodeShape.Subroutine => 0,
                    FlowchartNodeShape.Rhombus => 2,
                    FlowchartNodeShape.LeanRight => 3,
                    FlowchartNodeShape.Hexagon => 6,
                    _ => 1,
                };
            baseStyle = baseStyle with { Stroke = TextColor.Of(palette.Borders[slot % palette.Borders.Count]) };
            if (palette.Fills.Count > 0)
                baseStyle = baseStyle with { Fill = TextColor.Of(palette.Fills[slot % palette.Fills.Count]) };
        }
        // A flowchart card's rule and dots are in its slot's border, else clusterBorder, whatever its own style (render/render.ts
        // lineAttrsOf); an agentflow card's rule in flowContainerStroke, else secondaryBorderColor (diagram-agentflow render/paint.ts).
        cardRule = !collapsed ? null
            : _agentflowSettings is { } flow ? flow.ContainerStroke ?? _options.Theme?.SecondaryBorder ?? _options.Theme?.ClusterStroke.Rgb
            : slotted ? baseStyle.Stroke.Rgb : _options.Theme?.ClusterStroke.Rgb;
        style = baseStyle.Merge(style);
        if (shape == PixelShapes.Anchor || PixelShapes.IsBrace(shape))
            style = style with { Fill = default };
        return style;
    }

    private bool AddBox(int row, List<string>? classes) {
        ref FlowchartNodeData data = ref Data<FlowchartNodeData>(row);
        if (classes is { } assigned && assigned.Count > _options.MaxStyleEntries)
            return Fail(_document.Row(row).Span, DiagnosticCode.StyleLimitExceeded, Cap.Styles(_options.MaxStyleEntries, "classes on a box", host: true));
        // Mermaid 13 counts the nodes alone (diagram-flowchart and diagram-agentflow parser.ts); the groups have as much room again.
        bool group = _document.Row(row).Kind == SyntaxKind.FlowchartSubgraph;
        if ((group ? _groupCount++ : _boxes.Count - _groupCount) == _options.MaxNodes)
            return Fail(data.Id, DiagnosticCode.TooManyNodes, Cap.Nodes(_options.MaxNodes, group ? "subgraphs" : "nodes", host: true));
        bool collapsed = group && data.AgentflowCollapsed;
        bool cluster = group && !collapsed;
        MetadataAsset asset = default;
        bool assetNode = !cluster && !collapsed && ReadNodeAsset(row, out asset);
        string id = Id(row);
        string label = id;
        if (assetNode && (data.LabelForm & FlowchartLabelFlags.Present) == 0)
            label = string.Empty;
        List<PixelTextLine>? richLines = null;
        bool markdown = false;
        if ((data.LabelForm & FlowchartLabelFlags.Present) != 0) {
            TextForm form = FlowchartLabels.Form(_document, data.Label, data.LabelForm);
            ReadOnlySpan<char> written = FlowchartLabels.Written(_document, in data);
            markdown = _markdownAlwaysOn || (form & TextForm.Markdown) != 0 || (data.LabelForm & FlowchartLabelFlags.MetadataMarkdown) != 0;
            if (_agentflowSettings is null)
                LabelWarnings.Check(_document, data.Label, written, markdown);
            if (_agentflowSettings is null && MermaidLabelText.NeedsMarkup(written, markdown)) {
                var parsed = MermaidLabelText.ReadDecoded(_document, data.Label, AgentflowLabelLines.Read(data.AgentflowBlockLabel ?? FlowchartLabels.Scalar(written, data.LabelForm)), markdown);
                label = parsed.Text;
                richLines = parsed.Runs;
            }
            else {
                label = FlowchartTextLayout.DecodeLabel(_document, data.Label, data.LabelForm, blockLabel: data.AgentflowScalarLabel ?? data.AgentflowBlockLabel,
                    markdownOverride: _agentflowSettings is not null ? markdown || data.AgentflowLabelType == FlowchartLabelType.Markdown : markdown);
            }

            if (_agentflowSettings is null) {
                // 13.0.0 draws a flowchart label as agentflow's (core text/label-source.ts labelSource): a blank line goes, and so do
                // the line breaks at the end.
                label = label.Replace('\t', ' ');
                if (richLines is null)
                    label = AgentflowLabelLines.ReadDecoded(label, FlowchartLabels.Unescaped(_document, in data));
            }
            if (_agentflowSettings is null && !ValidateLabel(label, data.Label))
                return false;
        }
        if (_agentflowLabels is not null && _agentflowLabels.TryRead(
            FlowchartLabels.AgentflowNormalized(_document, in data),
            (_markdownAlwaysOn && !data.Label.IsEmpty) || data.AgentflowLabelType == FlowchartLabelType.Markdown, data.Label.IsEmpty ? data.Id : data.Label, out List<PixelTextLine>? runs, out string richLabel)) {
            richLines = runs;
            label = richLabel;
            if (!ValidateLabel(label, data.Label))
                return false;
        }
        else if (IsAgentflow) {
            label = AgentflowLabelLines.ReadDecoded(label, FlowchartLabels.Unescaped(_document, in data));
        }

        if (!ValidateLabel(label, data.Label))
            return false;
        StyleRegistry styles = _styles;
        if (data.AgentflowConnectorReplaced) {
            // Replacement drops the old vertex's assigned styles/classes, but class definitions remain available.
            styles = new StyleRegistry(lenient: true, hostEntries: _options.MaxStyleEntries, flowIds: true);
            for (int statement = 1; statement < _document.NodeCount; statement++) {
                ref SyntaxRow syntax = ref _document.Row(statement);
                if (syntax.Kind == SyntaxKind.StyleClassDefinition ||
                    (syntax.Kind is SyntaxKind.StyleClassAssignment or SyntaxKind.StyleStatement && syntax.Span.Start >= data.AgentflowConnectorDeclaration.Start)) {
                    styles.Parse(_document.Text(syntax.Span));
                }
            }
        }
        ShapeKind shape = cluster ? ShapeKind.Cluster : collapsed ? ShapeKind.RoundedRectangle
            : NodeShapes.Pixels(data.Shape, ellipse: true, mermaid13Document: true, mermaid13Hexagon: Tokens.HexagonSlant == ThemeTokens.Redux.HexagonSlant);
        bool embedded = data.Embedded > 0 && !cluster && !collapsed;
        if (embedded)
            shape = ShapeKind.RoundedRectangle;
        shape = shape switch {
            ShapeKind.Parallelogram => PixelShapes.Mermaid13LeanRight,
            ShapeKind.ParallelogramAlternate => PixelShapes.Mermaid13LeanLeft,
            ShapeKind.Trapezoid => PixelShapes.Mermaid13Trapezoid,
            ShapeKind.TrapezoidAlternate => PixelShapes.Mermaid13TrapezoidAlternate,
            ShapeKind.Cylinder => PixelShapes.Mermaid13Cylinder,
            PixelShapes.LinedCylinder => PixelShapes.Mermaid13LinedCylinder,
            PixelShapes.Bang => PixelShapes.Mermaid13Bang,
            _ => shape,
        };
        // An icon or an image keeps its label, whatever shape was named beside it.
        if (!assetNode && shape is ShapeKind.InitialState or ShapeKind.FinalState or ShapeKind.ForkState or PixelShapes.SmallCircle)
            (label, richLines) = (string.Empty, null);
        if (assetNode)
            shape = ShapeKind.Rectangle;
        // Boxes without a style of their own share one for each shape, and most are of the shape before.
        bool plain = !cluster && !collapsed && !embedded && !assetNode && _agentflowSettings is null && styles.IsEmpty && classes is null;
        int? cardRule = null;
        StrongBox<SceneStyle> source = Unstyled;
        BoxLook? look = plain && _plain?.Shape == shape ? _plain : null;
        if (look is null) {
            // `classDef default` styles every vertex but no subgraph or flow, open or folded (diagram-flowchart render/prepare.ts nodeViews: a subgraph's
            // style is its own classes only, a vertex's starts from NODE_CLASSES).
            if (!plain)
                source = new(styles.Resolve(id, classes, includeAssignments: _agentflowSettings is null, includeDefault: !cluster && !collapsed));
            SceneStyle style = BoxStyle(row, shape, source.Value, cluster, collapsed, !assetNode || asset.Form != IconForm.None, out cardRule);
            look = new(shape, new(style), style.Font(TextFont, _options.Font.Size / 16));
            if (plain)
                _plain = look;
        }
        ref readonly LabelFont font = ref look.Font;
        bool bold = ((look.Style.Value.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
        float referenceWrap = _wrappingWidth == 0 ? 200 : _wrappingWidth ?? 120;
        float wrap = cluster || (markdown && _markdownUnwrapped) ? float.PositiveInfinity : _options.HasWrapWidth ? MathF.Min(_options.WrapWidth, referenceWrap) : referenceWrap;
        // A symbol's label is not drawn, but hosts still find it in the node's part.
        PixelText text = PixelShapes.IsSymbol(shape) ? new PixelText(ReadOnlyMemory<char>.Empty, font, wrap, false)
            : richLines is null
            ? new PixelText(label.AsMemory(), font, wrap, bold)
            : new PixelText(richLines, font, wrap, bold);
        EmbeddedPicture? picture = null;
        if (embedded) {
            // A block's title is on one line.
            EmbeddedDiagramData block = _document.Table<EmbeddedDiagramData>().Items[data.Embedded - 1];
            PixelText? title = block.Title.IsEmpty ? null : richLines is null
                ? new PixelText(label.AsMemory(), font, float.PositiveInfinity, bold)
                : new PixelText(richLines, font, float.PositiveInfinity, bold);
            if (!EmbeddedPicture.TryCreate(_document, block, _options, title, out picture))
                return false;
            text = picture.IsFolded || title is null ? new PixelText(ReadOnlyMemory<char>.Empty, font, wrap, false) : title;
            // An authored flowchartEmbedFrameBkg fills the frame in any theme; the default and dark themes give it the panel's colour
            // (render.ts themeOwn, D909). A style still wins.
            ref SceneStyle style = ref look.Style.Value;
            if (source.Value.Fill.IsDefault && _options.Theme?.FlowchartEmbedFrame is int authoredFrame)
                style = style with { Fill = TextColor.Of(authoredFrame) };
            else if (_embedFrame && source.Value.Fill.IsDefault && _options.Theme is { } frame)
                style = style with { Fill = TextColor.Of(frame.Background) };
            if (picture.IsFolded)
                style = style with { Fill = default };
        }
        _boxOf[row] = _boxes.Count;
        if (assetNode)
            (_metadataAssets ??= [])[row] = asset;
        _boxes.Add(new Box {
            Row = row,
            Id = id,
            Label = label,
            Text = text,
            Shape = shape,
            SharedStyle = look.Style,
            SharedSourceStyle = source,
            IsCollapsed = collapsed,
            CardRule = cardRule,
            IsRefdoc = data.AgentflowRefdoc,
            Embedded = picture,
            TitlePlace = cluster ? TitlePlace(row) : GroupTitlePlace.Unset,
            ThemeStrokeWidth = cluster ? IsAgentflow ? AgentflowFrameWidth : null : _agentflowSettings is { } agentflow ? agentflow.StrokeWidth : Tokens.StrokeWidth,
            CornerRadius = collapsed ? IsAgentflow ? 10 : Tokens.Radius : picture is not null ? picture.IsFolded ? 2 : EmbeddedRadius : cluster && IsAgentflow ? AgentflowFrameRadius
                : shape == ShapeKind.RoundedRectangle && _agentflowSettings is { } rounded
                ? rounded.Radius ?? (rounded.Neo ? 3 : Tokens.Radius)
                // The theme's diamondRadius rounds a diamond's tips (shared/src/shapes/basic.ts diamondOutline): 4 in default and dark.
                : shape == ShapeKind.Decision && Tokens.DiamondRadius > 0 ? Tokens.DiamondRadius
                // The theme's radius: 5, 12 in the modern themes, 3 in neo (shared/src/shapes/basic.ts rounded).
                : shape == ShapeKind.RoundedRectangle ? Tokens.Radius
                // How far a double circle's rings stand apart (PixelShapes.Draw).
                : shape == ShapeKind.DoubleCircle ? Tokens.DoubleCircleGap : null
        });
        if (cluster) {
            // Mermaid 13's frame: groupPad on three sides, titlePad below the title (shared/src/layout/graph.ts).
            float side = ClusterSide;
            // flowchart.inheritDir: a frame with no direction takes the diagram's (shared/src/parser/flow-model.ts:199).
            Graph.AddCluster(ClusterInsets(_boxes[^1], _boxes[^1].TitlePlace), text.Size.X + (side * 2),
                data.Direction is { } direction ? DiagramDirections.Flow(direction) : _inheritDirection ? _direction : null,
                title: (GraphTitles.IsLow(_boxes[^1].TitlePlace) ? 0 : text.Size.X, _boxes[^1].TitlePlace switch { GroupTitlePlace.TopLeft => -1, GroupTitlePlace.TopRight => 1, _ => 0 }));
        }
        else {
            // A label without text or pictures has no height (core text/label.ts), as `A[" "]`, an empty flow title or `label: []`.
            // One of invisible characters alone, as `#nbsp;`, keeps its line but takes no minimum width.
            Vector2 labelSize = label.Length > 0 || text.Size.X > 0 ? text.Size : Vector2.Zero;
            bool hasWidth = label.Length > 0 && text.Size.X > 0;
            Vector2 size = picture is not null ? picture.Size : assetNode ? AssetNodeSize(asset, text, label.Length > 0) : shape switch {
                ShapeKind.InitialState => new(14),
                ShapeKind.FinalState => new(18),
                ShapeKind.ForkState => FlowAt(row) is FlowDirection.Down or FlowDirection.Up ? new(70, 10) : new(10, 70),
                _ => NodeSize(shape, labelSize, hasWidth),
            };
            if (collapsed)
                size = CardSize(labelSize);
            else if (data.AgentflowRefdoc)
                size.X += RefdocRule;
            if (shape == PixelShapes.Cloud)
                _boxes[^1].CloudFrame = CloudFrame(labelSize, hasWidth);
            int node = Graph.AddNode(size.X, size.Y);
            Vector2 spans = OrthogonalRoutes.SideSpans(shape, size.X, size.Y);
            Graph.SetSpans(node, spans.X, spans.Y);
            Graph.SetReaches(node, OrthogonalRoutes.SideReaches(shape, size.X, size.Y));
            Graph.SetStraight(node, OrthogonalRoutes.StraightSpan(shape, size.X));
        }
        return true;
    }

    /// <summary>
    /// A collapsed flow's card (shared/src/shapes/basic.ts <c>collapsedGroup</c>): 8 px round its title, 8 px under it and a 20 px row
    /// for the dots, at least 80 px wide. It takes neither the theme's padding nor <c>minNodeWidth</c>.
    /// </summary>
    private static Vector2 CardSize(Vector2 text) => new(MathF.Max(text.X + (2 * CardPadding), 80), text.Y + CardPadding + CardRow + (2 * CardPadding));

    private const float CardPadding = 8, CardRow = 20;
    /// <summary>How far a reference document's rule stands inside its left side, and how much wider it makes the box (kit.ts <c>RULE</c>).</summary>
    private const float RefdocRule = 8;

    private Vector2 NodeSize(ShapeKind shape, Vector2 text, bool hasLabel, float? implicitMinimumWidth = null) {
        float width = hasLabel ? MathF.Max(text.X, _minimumNodeWidth ?? implicitMinimumWidth ?? 120) : text.X;
        float padding = FlowPadding;
        // The theme's node padding (Mermaid 13's shared/src/shapes/kit.ts); the rounded rectangle and diamond take `padding`.
        float x = Pad(Tokens.NodePaddingX);
        float y = Pad(Tokens.NodePaddingY);
        float height = text.Y + (2 * y);
        return shape switch {
            ShapeKind.Rectangle => new Vector2(MathF.Max(width, 12) + (2 * x), height),
            ShapeKind.RoundedRectangle => new Vector2(MathF.Max(width, 12) + (2 * padding), text.Y + (2 * padding)),
            ShapeKind.Decision => new Vector2(width + text.Y + (2 * padding)),
            PixelShapes.Console or PixelShapes.Browser => PixelShapes.Boxed(shape, new Vector2(width + (2 * padding), text.Y + (2 * padding))),
            _ when PixelShapes.IsBoxed(shape) => PixelShapes.Boxed(shape, new Vector2(MathF.Max(width, 12) + (2 * x), height)),
            // shared/src/shapes/basic.ts framedRect: the least-wide label, the subroutine padding and the two 8 px frames.
            ShapeKind.Subroutine => new Vector2(width + Pad(Tokens.SubroutinePaddingX) + 16, text.Y + Pad(Tokens.SubroutinePaddingY)),
            PixelShapes.Mermaid13Document => new Vector2(width + (2 * x), height + 10),
            PixelShapes.Delay => new Vector2(width + (2 * x) + (height * 0.25f), height),
            PixelShapes.Triangle or PixelShapes.InvertedTriangle => new Vector2(width + padding + text.Y),
            PixelShapes.Cloud => PixelShapes.CloudBox(CloudFrame(text, hasLabel, implicitMinimumWidth)).Size,
            PixelShapes.Mermaid13Cylinder or PixelShapes.Mermaid13LinedCylinder =>
                PixelShapes.CylinderSize(shape, new Vector2(width, text.Y) + new Vector2(Pad(Tokens.CylinderPaddingX), Pad(Tokens.CylinderPaddingY))),
            >= PixelShapes.Mermaid13LeanRight and <= PixelShapes.Mermaid13TrapezoidAlternate => SlantedSize(width, text.Y, padding, shape == PixelShapes.Mermaid13TrapezoidAlternate ? 2 : 1),
            ShapeKind.Stadium => StadiumSize(width, text.Y, padding),
            ShapeKind.Hexagon or PixelShapes.Mermaid13Hexagon => HexagonSize(width, text.Y, padding),
            // shared/src/shapes/basic.ts circle, doubleCircle and odd: the theme's own paddings over the label's own size.
            ShapeKind.Circle => new Vector2(MathF.Max(text.Length() + Pad(Tokens.CirclePadding), Tokens.CircleMinDiameter)),
            ShapeKind.DoubleCircle => new Vector2(text.Length() + (2 * (Pad(Tokens.DoubleCirclePadding) + Tokens.DoubleCircleGap))),
            PixelShapes.Asymmetric => OddSize(width, text.Y),
            // shared/src/shapes/extended.ts text and bang.
            ShapeKind.Text => new Vector2(width + 8, text.Y + 8),
            // shared/src/shapes/extended.ts ellipse.
            PixelShapes.Ellipse => new Vector2((width * 1.3f) + (2 * x), (text.Y * 1.2f) + (2 * y)),
            PixelShapes.Mermaid13Bang => new Vector2(width + (2 * x) + 28, height + 24),
            _ => PixelShapes.Size(shape, text, _options.Padding),
        };
    }

    private Vector2 OddSize(float width, float textHeight) {
        float height = textHeight + Pad(Tokens.OddPaddingY);
        return new(width + Pad(Tokens.OddPaddingX) + (height / 4), height);
    }

    private Vector2 CloudFrame(Vector2 text, bool hasLabel, float? implicitMinimumWidth = null) =>
        new Vector2(hasLabel ? MathF.Max(text.X, _minimumNodeWidth ?? implicitMinimumWidth ?? 120) : text.X, text.Y) + new Vector2(_flowchartPadding ?? (_options.Padding * 1.5f));

    /// <summary>A lean or trapezoid; Mermaid pads each side of the one that is wide at the top.</summary>
    private Vector2 SlantedSize(float width, float textHeight, float padding, int sides) {
        float height = textHeight + (sides * padding);
        return new(width + (sides * Pad(Tokens.LeanPaddingX)) + (height / 2), height);
    }

    private static int Outline(Box box, Vector2 center, Vector2 size, Span<Vector2> outline) =>
        box.CloudFrame is { } frame ? PixelShapes.CloudOutline(center, frame, outline)
            : box.Shape == PixelShapes.Mermaid13Bang ? PixelShapes.BangOutline(center, size / 2, outline, notches: false) : PixelShapes.Outline(DrawnShape(box), center, size, outline, box.CornerRadius);

    /// <summary>A frame with corner radius is drawn as a rounded rectangle.</summary>
    private static ShapeKind DrawnShape(Box box) => box.IsCluster && box.CornerRadius is > 0 ? ShapeKind.RoundedRectangle : box.Shape;

    internal Vector2 LabelOffset(Box box, Vector2 size) {
        if (box.CloudFrame is { } frame)
            return PixelShapes.CloudBox(frame).Offset;
        if (box.Shape is not (PixelShapes.Triangle or PixelShapes.InvertedTriangle))
            return PixelShapes.LabelOffset(box.Shape, size);
        // Half the padding is between the label and the base.
        float offset = (size.Y - box.Text.Size.Y - (_flowchartPadding ?? (_options.Padding * 1.5f))) / 2;
        return new(0, box.Shape == PixelShapes.Triangle ? offset : -offset);
    }

    private static void DrawBody(PixelSceneBuilder scene, Box box, Vector2 center, Vector2 size, float strokeWidth, bool outline = true) {
        if (box.Shape is ShapeKind.InitialState or ShapeKind.FinalState or ShapeKind.ForkState or ShapeKind.JoinState) {
            DrawSymbol(scene, box, center, size, strokeWidth);
            return;
        }
        if (box.CloudFrame is null) {
            PixelShapes.Draw(scene, DrawnShape(box), center, size, box.Fill, box.Stroke, strokeWidth, box.Style.StrokeDash, box.CornerRadius, drawOutline: outline);
            return;
        }
        if (box.Fill is { } fill)
            scene.FillPolygon(box.Outline, fill);
        if (outline)
            scene.StrokePolygon(box.Outline, box.Stroke, strokeWidth, box.Style.StrokeDash);
    }

    /// <summary>
    /// A solid symbol, filled in its outline's ink and outlined: a circle, a fork bar with corners of 2, or a stop circle, a disc
    /// with a solid one 4 px inside it (shared/src/shapes/extended.ts filledCircle, fork, framedCircle). A gradient runs round
    /// the outside; the ink in it is plain (shared/src/svg/node-paint.ts plainStroke).
    /// </summary>
    private static void DrawSymbol(PixelSceneBuilder scene, Box box, Vector2 center, Vector2 size, float strokeWidth) {
        Vector2 half = size / 2;
        int stroke = box.Stroke, ink = stroke == PixelScene.GradientOutline ? PixelScene.PlainOutline : stroke;
        if (box.Shape is ShapeKind.ForkState or ShapeKind.JoinState) {
            scene.FillRectangle(center - half, center + half, 2, ink);
            scene.StrokeRectangle(center - half, center + half, 2, stroke, strokeWidth, box.Style.StrokeDash);
            return;
        }
        bool framed = box.Shape == ShapeKind.FinalState;
        if ((framed ? box.Fill : ink) is { } disc)
            scene.FillEllipse(center, half, disc);
        scene.StrokeEllipse(center, half, stroke, strokeWidth, box.Style.StrokeDash);
        if (framed) {
            scene.FillEllipse(center, half - new Vector2(4), ink);
            scene.StrokeEllipse(center, half - new Vector2(4), ink, strokeWidth);
        }
    }

    private Vector2 StadiumSize(float width, float textHeight, float padding) {
        float x = Pad(Tokens.StadiumPaddingX);
        float height = textHeight + Pad(Tokens.StadiumPaddingY);
        float cap = MathF.Sqrt(MathF.Max(0, (height * height) - (textHeight * textHeight)));
        return new Vector2(MathF.Max(MathF.Max(width + (height / 4) + x, 1.5f * height), width + x + height - cap), height);
    }

    private Vector2 HexagonSize(float width, float textHeight, float padding) {
        float height = textHeight + Pad(Tokens.HexagonPaddingY);
        float x = Pad(Tokens.HexagonPaddingX);
        return new Vector2(width + (2 * height / Tokens.HexagonSlant) + x, height);
    }

    private bool AddEdge(int row) {
        ref FlowchartEdgeData data = ref Data<FlowchartEdgeData>(row);
        if (_agentflowSettings is not null && (_boxOf[data.From] < 0 || _boxOf[data.To] < 0)) {
            _drawnEdgeOfSource.Add(-1);
            return true;
        }
        int from = _boxOf[data.From], to = _boxOf[data.To];
        bool hiddenInside = IsAgentflow
            ? data.From != data.To
            : CollapsedOwner(data.From) >= 0 || CollapsedOwner(data.To) >= 0;
        if (from == to && hiddenInside) {
            _drawnEdgeOfSource.Add(-1);
            return true;
        }
        if (_lines.Count == _options.MaxEdges)
            return Fail(data.Operator, DiagnosticCode.TooManyEdges, Cap.Edges(_options.MaxEdges, "links", host: true));
        PixelText? text = null;
        string label = string.Empty;
        if ((data.LabelForm & FlowchartLabelFlags.Present) != 0) {
            LabelFont font = LinkFont(ref data, out bool bold);
            label = FlowchartTextLayout.DecodeLabel(_document, data.Label, data.LabelForm, markdownOverride: _markdownAlwaysOn ? true : null).Replace('\t', ' ');
            if (!ValidateLabel(label, data.Label))
                return false;
            SourceSpan inner = FlowchartLabels.Inner(_document, data.Label, data.LabelForm, out TextForm form);
            bool markdown = _markdownAlwaysOn || (form & TextForm.Markdown) != 0;
            if (_agentflowLabels is null)
                LabelWarnings.Check(_document, data.Label, _document.Text(inner), markdown);
            MermaidLabelText parsed = _agentflowLabels is null && MermaidLabelText.NeedsMarkup(_document.Text(inner), markdown)
                ? MermaidLabelText.ReadDecoded(_document, data.Label, AgentflowLabelLines.Read(FlowchartLabels.Scalar(_document.Text(inner), data.LabelForm)), markdown) : default;
            if (parsed.Text is not null)
                label = parsed.Text;
            if (_agentflowLabels is not null && _agentflowLabels.TryRead(
                FlowchartLabels.Scalar(_document.Text(inner), data.LabelForm), markdown, data.Label, out List<PixelTextLine>? runs, out string richLabel)) {
                label = richLabel;
                if (!ValidateLabel(label, data.Label))
                    return false;
                text = new PixelText(runs, font, _options.WrapWidth, bold);
            }
            else if (IsAgentflow) {
                label = AgentflowLabelLines.ReadDecoded(label, _document.Text(inner));
                if (label.Length > 0)
                    text = new PixelText(label.AsMemory(), font, _options.WrapWidth, bold);
            }
            else if (parsed.Runs is { } styled) {
                text = new PixelText(styled, font, markdown && _markdownUnwrapped ? float.PositiveInfinity : _options.WrapWidth, bold);
            }
            else {
                // As a node's label: without its blank lines and end breaks.
                label = AgentflowLabelLines.ReadDecoded(label, _document.Text(inner));
                if (label.Length > 0)
                    text = new PixelText(label.AsMemory(), font, markdown && _markdownUnwrapped ? float.PositiveInfinity : _options.WrapWidth, bold);
            }
        }
        Vector2 size = text is null ? Vector2.Zero : text.Size + GraphDrawing.LabelFramePadding(_options.Font.Size / 16);
        // Agentflow names no heads, so the engine takes one at the target alone (diagram-agentflow layout/prepare.ts).
        byte heads = IsAgentflow ? (byte)1 : (byte)((data.Head != FlowchartArrowHead.None ? 1 : 0) | (data.StartHead != FlowchartArrowHead.None ? 2 : 0));
        Graph.AddEdge(from, to, size.X, size.Y, Math.Clamp(data.Length, 1, 32), heads: heads);
        _drawnEdgeOfSource.Add(_lines.Count);
        _lines.Add(new(text, data.Stroke, Marker(data.StartHead), Marker(data.Head), data.AgentflowGeneratedId ?? (data.Id.IsEmpty ? string.Empty : _document.Text(data.Id).ToString()), label));
        _edgeRows.Add(row);
        return true;
    }

    /// <summary>The size and weight of the font of every <c>linkStyle</c> by its edge's place in the source, -1 for <c>default</c>; null when none sets one.</summary>
    private Dictionary<int, SceneStyle>? _linkFonts;

    /// <summary>Notes a <c>linkStyle</c>'s font properties before the edges are read, whose labels are measured in it.</summary>
    private void ReadLinkFont(int row) {
        SceneStyle style = default;
        for (int child = _document.Row(row).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
            if (_document.Row(child).Kind != SyntaxKind.StyleDeclaration)
                continue;
            var declaration = new StyleDeclaration(new SyntaxNode(_document, child));
            if (declaration.Property is "font-size" && StyleValues.TryFontSize(declaration.Value, out float size))
                style = style with { FontSize = size };
            else if (declaration.Property is "font-weight" or "font-family" or "letter-spacing" && StyleRegistry.Css(_document.Text(_document.Row(child).Span), out SceneStyle weight))
                style = style.Merge(weight);
        }
        if (style == default)
            return;
        _linkFonts ??= [];
        for (int child = _document.Row(row).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
            if (_document.Row(child).Kind == SyntaxKind.LinkStyleTarget) {
                int edge = new LinkStyleTarget(new SyntaxNode(_document, child)).Index ?? -1;
                _linkFonts[edge] = _linkFonts.GetValueOrDefault(edge).Merge(style);
            }
        }
    }

    /// <summary>The font of the label of the edge being added: its classes' size, <c>linkStyle default</c>'s over it, then its own.</summary>
    private LabelFont LinkFont(ref readonly FlowchartEdgeData data, out bool bold) {
        SceneStyle style = data.AgentflowClasses is { Count: > 0 } classes
            ? _styles.Resolve(string.Empty, classes, includeAssignments: false, includeDefault: false, includeDirect: false)
            : _agentflowSettings is null && !data.Id.IsEmpty ? _styles.Resolve(_document.Text(data.Id).ToString(), null, includeDefault: false, includeDirect: false) : default;
        if (_linkFonts is { } fonts)
            style = style.Merge(fonts.GetValueOrDefault(-1)).Merge(fonts.GetValueOrDefault(_drawnEdgeOfSource.Count));
        bold = ((style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
        return style.Font(TextFont, _options.Font.Size / 16);
    }

    private static EdgeMarker Marker(FlowchartArrowHead head) => head switch {
        FlowchartArrowHead.Arrow => EdgeMarker.Arrow,
        FlowchartArrowHead.Circle => EdgeMarker.Circle,
        FlowchartArrowHead.Cross => EdgeMarker.Cross,
        _ => EdgeMarker.None,
    };

    private bool Arrange() {
        if (_options.Engine == GraphEngine.Swimlane)
            Graph.LaneFacts = LaneFacts();
        // An edge between a subgraph and its own member is drawn through the subgraph's border, as in Mermaid 13
        // (packages/core/src/layout/layered/compound-own.ts, #415).
        Graph.RoutesOwnEdges = true;
        Graph.Stepped = Stepped;
        foreach ((_, EdgeCurve? curve) in _linkStyles)
            Graph.KeepsWay |= curve is EdgeCurve.Basis;
        (Graph.Curved, Graph.Linear) = (!Stepped, _routing == EdgeRouting.Straight);
        Graph.HeadRoom = OrthogonalRoutes.HeadRoom;
        var spacing = new LayeredSpacing(_options.NodeSpacing, _options.RankSpacing, _options.EdgeSpacing, _options.Margin, _options.MaxVertices);
        LayeredGraph.Item[]? items = _options.Width is null ? null : Graph.Items.ToArray();
        LayeredGraph.Edge[]? edges = items is null ? null : Graph.Edges.ToArray();
        ReadOnlyMemory<char>[]? ids = GridIds();
        GridRawPlacement[]? gridOwn = GridOwn();
        _options.Grid?.Remember();
        if (!GraphEngines.Arrange(Graph, _direction, spacing, _options, ids: ids, own: gridOwn))
            return MermaidLimits.FailLayout(_document, _directionSpan);
        // The lanes engine closes its gaps itself.
        if (_options.Width is float available && items is not null && edges is not null && Graph.Width > available && Graph.LaneFacts.Length == 0) {
            LayeredGraph across = Tighten(_direction, Graph);
            Graph = across;
            if (_direction is FlowDirection.Left or FlowDirection.Right && available < 640 && across.Width > available) {
                LayeredGraph? down = Candidate(FlowDirection.Down, tight: false);
                if (down is not null) {
                    down = Tighten(FlowDirection.Down, down);
                    if (down.Width < across.Width)
                        Graph = down;
                }
            }

            LayeredGraph Tighten(FlowDirection direction, LayeredGraph loose) {
                if (loose.Width <= available)
                    return loose;
                LayeredGraph? tight = Candidate(direction, tight: true);
                return tight is not null && tight.Width < loose.Width ? tight : loose;
            }

            LayeredGraph? Candidate(FlowDirection direction, bool tight) {
                var graph = new LayeredGraph { RoutesOwnEdges = true, Stepped = Stepped, Curved = Graph.Curved, Linear = Graph.Linear, HeadRoom = Graph.HeadRoom, KeepsWay = Graph.KeepsWay };
                // Mermaid 13's TIGHT_PAD (core/src/layout/layered/index.ts): a group's padding, but not its title, which a
                // flowchart makes taller by its margin.
                float scale = tight ? 0.6f : 1;
                graph.ReserveNodes(items.Length);
                graph.ReserveEdges(edges.Length);
                for (int i = 0; i < items.Length; i++) {
                    ref readonly LayeredGraph.Item item = ref items[i];
                    if (item.Kind == LayeredGraph.ItemKind.Cluster) {
                        // A title at the bottom keeps its band there.
                        Insets loose = item.Insets;
                        bool low = loose.Bottom > loose.Top;
                        float title = loose.Top == loose.Bottom ? 0 : _boxes[i].Text.Size.Y + (low || IsAgentflow ? 0 : _subgraphTitleMargin.Top);
                        graph.AddCluster(new Insets(loose.Left * scale, low ? loose.Top * scale : title + ((loose.Top - title) * scale), loose.Right * scale, low ? title + ((loose.Bottom - title) * scale) : loose.Bottom * scale),
                            item.MinWidth - ((loose.Left + loose.Right) * (1 - scale)), item.Direction, item.Parent, title: item.TopTitle);
                    }
                    else {
                        int node = graph.AddNode(item.Width, item.Height, item.Parent);
                        if (item.Spans is { } spans)
                            graph.SetSpans(node, spans.Down, spans.Across);
                        graph.SetReaches(node, new(item.Reaches.Down, item.Reaches.Across));
                        graph.SetStraight(node, item.Straight);
                    }
                }
                foreach (LayeredGraph.Edge edge in edges)
                    graph.AddEdge(edge.From, edge.To, edge.LabelWidth, edge.LabelHeight, edge.Length, heads: edge.Heads);
                LayeredSpacing candidateSpacing = tight
                    ? spacing with { Node = spacing.Node * 0.5f, Rank = spacing.Rank * 0.75f }
                    : spacing;
                return GraphEngines.Arrange(graph, direction, candidateSpacing, _options, ids: ids, own: gridOwn) ? graph : null;
            }
        }
        _options.Grid?.Forget();
        MermaidLimits.ReportSimplified(_document, Graph.Simplified);
        for (int edge = 0; edge < _edgeRows.Count; edge++) {
            // Diagram families without a contained-edge route retain an explicit rendering warning.
            if (Graph.Edges[edge].Skipped)
                _document.Report(DiagnosticSeverity.Warning, _document.Row(_edgeRows[edge]).Span, DiagnosticCode.NotRendered);
        }
        return true;
    }

    private Vector2 Draw(PixelSceneBuilder scene, string? caption, bool keep) {
        CompassWork.t_straight = Graph.StraightRoutes;
        bool modernTitle = _agentflowSettings is null;
        // An agentflow title is 18 px at weight 400 with its baseline `titleTopMargin` above the drawing, and the view grows
        // in whole pixels to hold it with the padding above (diagram-agentflow render.ts titleOf, shared svg/document.ts
        // titleAt and titledViewBox).
        LabelFont titleFont = modernTitle ? _options.Font with { Size = _options.Font.Size * 18 / 16 } : _options.Font with { Size = AgentflowTitleSize };
        var title = PixelText.Title(caption, _options, titleFont, float.PositiveInfinity, false);
        float width = MathF.Max(Graph.Width, title is null ? 0 : title.Size.X + (_options.Margin * 2));
        float titleBand = title is null ? 0
            : _agentflowSettings is { } flowSettings ? MathF.Ceiling(_options.Margin + titleFont.Ascent + flowSettings.TitleMargin + title.TitleLift(flowSettings.TitleMargin))
            : TitledTop(title);
        var shift = new Vector2((width - Graph.Width) / 2, titleBand);
        Vector2 shadowStart = Vector2.Zero, shadowEnd = Vector2.Zero;
        if (_agentflowSettings?.Shadow is { Ink.Alpha: > 0 } shadow && _boxes.Exists(static box => box.Fill is not null || box.StrokeWidth > 0)) {
            float shadowPadding = 1;
            foreach (Box box in _boxes) {
                if (box.Fill is null)
                    shadowPadding = MathF.Max(shadowPadding, (box.StrokeWidth / PixelScene.LinePixel / 2) + 1);
            }
            shadowStart = Vector2.Max(Vector2.Zero, -shadow.Offset - new Vector2(_options.Margin - shadowPadding));
            shadowEnd = Vector2.Max(Vector2.Zero, shadow.Offset - new Vector2(_options.Margin - shadowPadding));
            width += shadowStart.X + shadowEnd.X;
            shift += shadowStart;
        }

        _shift = shift;
        IndexRoutes();
        PointBuffer outlineBuffer = default;
        Span<Vector2> outline = outlineBuffer;
        int deepest = 0;
        for (int i = 0; i < _boxes.Count; i++) {
            Box box = _boxes[i];
            Vector2 center = Graph.Items[i].Center + shift, size = new(Graph.Items[i].Width, Graph.Items[i].Height);
            box.Outline = outline[..Outline(box, center, size, outline)].ToArray();
            box.LabelCenter = box.Embedded is { } picture ? picture.TitleCenter(center)
                : box.IsCluster
                ? PlaceClusterTitle(i) + shift
                : TryAsset(box.Row, out _) ? AssetLabelCenter(box, center)
                : center + LabelOffset(box, size) - new Vector2(0, box.IsCollapsed ? (CardPadding + CardRow) / 2 : 0);
            deepest = Math.Max(deepest, box.Depth);
        }
        Titles.Drop();
        Reserve(scene);
        // A box's part has its index.
        foreach (Box box in _boxes)
            scene.Part(box.IsCluster ? ScenePartKind.Group : ScenePartKind.Node, box.Id, box.Label, sourceSpan: _document.Row(box.Row).Span, ast: AstOf(box.Row));
        if (_agentflowSettings is not null) {
            int[] rows = new int[_boxes.Count];
            for (int i = 0; i < rows.Length; i++)
                rows[i] = _boxes[i].Row;
            AgentflowInteractions.Attach(_document, scene, rows);
        }
        else if (FlowchartInteractions.Any(_document)) {
            FlowchartInteractions.Attach(_document, scene, _boxes);
        }

        GraphDrawing.Clusters(scene, _boxes, deepest, shift, this);

        var edges = new PixelEdges {
            StepsDown = _direction is FlowDirection.Down or FlowDirection.Up,
            HiddenByLabels = _options.Theme is { } backed && PixelClusters.Hides((backed.EdgeLabelBackground ?? backed.Background).Rgb),
        };
        // The grid engine draws every edge with grid.curve and grid.edgeCornerRadius (layout-grid/src/curve.ts drawWith).
        GridRun? grid = GridLayout.RunOf(_options, Graph);
        if (grid is not null)
            edges.CornerRadius = grid.CornerRadius;
        // The ends take the theme's size (Mermaid 13's arrowhead variables), agentflow's too (diagram-agentflow render/paint.ts).
        if (_options.Theme is { } theme) {
            edges.Arrowhead = GraphDrawing.Arrowhead(theme);
            edges.Heads = theme.Tokens.Heads;
        }
        var route = new List<Vector2>();
        var labels = new GraphLabels();
        StepLayer? steps = StartSteps();
        // The author's line hops (Mermaid 13's shared `lineHops`, off by default), found over every drawn route.
        string? hopStyle = ThemeReader.LineHops(_document);
        List<LineHops.Placed>?[]? hops = hopStyle is null ? null : LineHops.Place(GraphTitles.Routes(this, shift));
        edges.HopGap = hopStyle == "gap";
        for (int e = 0; e < _lines.Count; e++) {
            if (_lines[e].Text is not { } text || Graph.Edges[e].Skipped)
                continue;
            labels.Obstacle(Graph.Edges[e].Label + shift, text.Size + GraphDrawing.LabelFramePadding(_options.Font.Size / 16), text.Whole);
        }
        var obstacles = new PixelLabelObstacles.LabelGrid(labels.Obstacles);
        for (int e = 0; e < _lines.Count; e++) {
            ref readonly LayeredGraph.Edge edge = ref Graph.Edges[e];
            if (edge.Skipped) {
                if (keep)
                    Drawn.Add(([], []));
                continue;
            }
            bool invisible = _lines[e].Stroke == FlowchartEdgeStroke.Invisible;
            int part = invisible && _lines[e].Text is null ? -1
                : scene.Part(ScenePartKind.Edge, _lines[e].Id, _lines[e].Label, edge.From, edge.To, _lines[e].Start != _lines[e].End, _document.Row(EdgeRow(e)).Span, ast: AstOfEdge(EdgeRow(e)));
            if (_lines[e].Text is { } written)
                labels.Area(part, Graph.Edges[e].Label + shift, written.Size + GraphDrawing.LabelFramePadding(_options.Font.Size / 16));
            if (invisible) {
                if (keep)
                    Drawn.Add(([], []));
                continue;
            }
            route.Clear();
            foreach (Vector2 point in Graph.Route(e))
                route.Add(point + shift);
            if (Graph.LaneFacts.Length > 0 && route.Count > 1) {
                route[0] = OnOutline(_boxes[edge.From], Graph.Items[edge.From].Center + shift, route[0], route[1]);
                route[^1] = OnOutline(_boxes[edge.To], Graph.Items[edge.To].Center + shift, route[^1], route[^2]);
            }
            // Mermaid 13 draws every d3 curve name as its one `curved` (shared/src/svg/route.ts): a right-angled route's corners are wide
            // turns, and each leg of any other route that is not in line is one S along the flow.
            EdgeCurve? sweep = edge.From != edge.To && _linkStyles[e].Curve is EdgeCurve.Basis
                ? !Graph.Curved ? Curved(route) : _direction is FlowDirection.Down or FlowDirection.Up ? EdgeCurve.SweepVertical : EdgeCurve.Sweep : null;
            edges.Hops = hops?[e];
            if (!IsAgentflow)
                edges.Weight = _linkStyles[e].Style.Width ?? (_lines[e].Stroke == FlowchartEdgeStroke.Thick ? ThickWeight : EdgeWidth);
            StrokePattern? pattern = EdgePattern(e);
            float strokeWidth = _agentflowSettings is { } agentflow ? _linkStyles[e].Style.LineWidth(agentflow.StrokeWidth ?? Tokens.StrokeWidth) : LineWidth(e);
            (int Commands, int Labels) start = scene.Recorded;
            edges.Draw(scene, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(route), _boxes[edge.From].Outline, _boxes[edge.To].Outline,
                _linkStyles[e].Style.Stroke.IsDefault ? PixelScene.Foreground : _linkStyles[e].Style.Stroke.Paint,
                strokeWidth,
                pattern is not null, _lines[e].Start, _lines[e].End,
                // Mermaid 13 rounds the corners of a link from a box to itself whatever the curve (drawEdgeRoute).
                grid?.DrawnCurve ?? sweep ?? (edge.From == edge.To ? EdgeCurve.RoundedOrthogonal : edge.Passes && PixelEdges.IsStep(_linkStyles[e].Curve) ? EdgeCurve.Step : _linkStyles[e].Curve ?? (Stepped ? EdgeCurve.RoundedOrthogonal : EdgeCurve.Basis)),
                pattern,
                labels: obstacles, part: part,
                loop: edge.From == edge.To, headFill: HeadFill(e));
            scene.Fade(start, _linkStyles[e].Style, line: true);
            if (keep)
                Drawn.Add((edges.Route.ToArray(), edges.Curve.ToArray()));
            if (steps is not null)
                AddStepEdge(steps, e, edges.Route, shift);
        }
        GraphDrawing.Nodes(scene, _boxes, shift, this, labels);

        // Boxes behind text, so edges do not run through it, then all text.
        for (int i = 0; i < _boxes.Count; i++) {
            if (_boxes[i].IsCluster && Graph.Items[i].Crossed && _boxes[i].Text.Size.X > 0 && _boxes[i].Style.Opacity != 0)
                PixelClusters.Behind(scene, _boxes[i].LabelCenter, _boxes[i].Text.Size, EdgeLabelPadding, PixelClusters.Ground(_boxes[i].Fill, _boxes[i].Style, _options.Theme) ?? Enclosing(i));
        }
        for (int e = 0; e < _lines.Count; e++) {
            if (_lines[e].Text is { } text && !Graph.Edges[e].Skipped) {
                Vector2 center = Graph.Edges[e].Label + shift;
                if (_options.Theme is { } labelTheme) {
                    float scale = _options.Font.Size / 16;
                    int stroke = (_linkStyles[e].Style.Stroke.IsDefault ? labelTheme.Line : _linkStyles[e].Style.Stroke.Paint).Rgb;
                    GraphDrawing.LabelFrame(scene, center, text.Size, scale, (labelTheme.EdgeLabelBackground ?? labelTheme.Background).Rgb, stroke, scale);
                }
                else {
                    // Without a theme there is no label background to paint: the label clears what is behind it.
                    PixelClusters.Behind(scene, center, text.Size, EdgeLabelPadding, PixelClusters.FillAt(Graph.Edges[e].Label, _boxes, Graph.Items));
                }
            }
        }
        if (title is not null) {
            float titleTop = _agentflowSettings is { } placed ? titleBand - placed.TitleMargin - title.TitleLift(placed.TitleMargin) - titleFont.Ascent : _options.Margin;
            title.Draw(scene, new Vector2(width / 2, shadowStart.Y + titleTop + (title.Size.Y / 2)), (_options.Theme?.Heading ?? _options.Theme?.Title ?? PixelScene.Foreground).Rgb, LabelDecoration.None);
        }
        for (int i = 0; i < _boxes.Count; i++) {
            Box box = _boxes[i];
            (int Commands, int Labels) start = scene.Recorded;
            box.Text.Draw(scene, box.LabelCenter, LabelInk(box, Enclosing(i)), box.Style.Decoration ?? LabelDecoration.None);
            scene.Fade(start, box.Style);
        }
        for (int e = 0; e < _lines.Count; e++) {
            if (!Graph.Edges[e].Skipped)
                GraphDrawing.EdgeText(scene, _lines[e].Text, Graph.Edges[e].Label + shift, (_linkStyles[e].Style.Color.IsDefault ? _options.Theme?.EdgeLabelText ?? PixelScene.Foreground : _linkStyles[e].Style.Color.Paint).Rgb, _linkStyles[e].Style);
        }
        if (steps is not null)
            DrawSteps(scene, steps, shift);
        EmbeddedParts(scene, shift);
        return new Vector2(width, Graph.Height + shift.Y + shadowEnd.Y);
    }

    /// <summary>Room for about what the drawing records, so that a large one does not grow the builder's arrays step by step.</summary>
    private void Reserve(PixelSceneBuilder scene) {
        // A box is its shadow, fill, outline and text, an edge its line and head, and its label's frame and text.
        int commands = 4 * _boxes.Count, points = 0, labels = _boxes.Count;
        foreach (Box box in _boxes)
            points += box.Outline.Length;
        for (int e = 0; e < _lines.Count; e++) {
            bool labeled = _lines[e].Text is not null;
            commands += labeled ? 5 : 2;
            labels += labeled ? 1 : 0;
            // About three points a bend, and three of its head.
            if (!Graph.Edges[e].Skipped)
                points += (3 * Graph.Route(e).Length) + (labeled ? 8 : 1);
        }
        scene.Reserve(commands, points, labels);
        scene.ReserveParts(_boxes.Count + _lines.Count);
        scene.ReserveAreas(_boxes.Count + _lines.Count);
    }

    /// <summary>
    /// Where the drawing, its own margin included, starts under a title whose top is at the margin: <c>flowchart.titleTopMargin</c>
    /// (25 by default) below the first line's baseline, on a whole pixel (shared/src/svg/document.ts titleAt and titledViewBox).
    /// </summary>
    private float TitledTop(PixelText title) {
        float topMargin = _titleMargin ?? 25;
        return MathF.Max(0, MathF.Ceiling(_options.Margin + title.Font.Ascent + topMargin + title.TitleLift(topMargin)));
    }

    /// <summary>The fill of the nearest enclosing cluster that has one, else what is behind the drawing.</summary>
    private int Enclosing(int item) {
        for (int parent = Graph.Items[item].Parent; parent >= 0; parent = Graph.Items[parent].Parent) {
            if (_boxes[parent].Fill is { } fill)
                return fill;
        }
        return PixelScene.Backdrop;
    }

    /// <summary>The color of a label. One without a box stands on its subgraph's fill, where the theme's ink may not be readable.</summary>
    private static int LabelInk(Box box, int ground) {
        if (ground is PixelScene.Foreground or PixelScene.Backdrop || box.Color is PixelScene.Foreground or PixelScene.Backdrop || box.Fill is not null || !box.SourceStyle.Color.IsDefault || !(box.Shape == ShapeKind.Text || PixelShapes.IsBrace(box.Shape)))
            return box.Color;
        double ink = PixelChart.Luminance(box.Color) + 0.05, behind = PixelChart.Luminance(ground) + 0.05;
        return Math.Max(ink, behind) < 3 * Math.Min(ink, behind) ? PixelChart.ReadableContrast(ground) : box.Color;
    }

    /// <summary>An authored <c>arrowheadColor</c>, on a line without a stroke of its own (diagram-flowchart render/render.ts).</summary>
    private int? HeadFill(int edge) => _linkStyles[edge].Style.Stroke.IsDefault ? _options.Theme?.Arrowhead : null;

    /// <summary>An edge's recorded width: the author's, a thick one's 3.5 px (diagram-flowchart render/render.ts THICK), else the theme's <c>strokeWidth</c>.</summary>
    private float LineWidth(int edge) => _linkStyles[edge].Style.LineWidth(_lines[edge].Stroke == FlowchartEdgeStroke.Thick ? ThickPixels : Tokens.StrokeWidth);

    void IBoxPainter.PaintBox(PixelSceneBuilder scene, int index, Vector2 shift) {
        (int Commands, int Labels) start = scene.Recorded;
        DrawShape(scene, index, shift);
        scene.Fade(start, _boxes[index].Style);
    }

    private void DrawShape(PixelSceneBuilder scene, int index, Vector2 shift) {
        Box box = _boxes[index];
        ref readonly LayeredGraph.Item item = ref Graph.Items[index];
        if (DrawAsset(scene, box, item.Center + shift))
            return;
        if (DrawEmbedded(scene, box, item.Center + shift))
            return;
        DrawNodeShadow(scene, box, item.Center + shift, new(item.Width, item.Height));
        bool gradient = _agentflowSettings is { BorderGradient: not null, Borders.Count: 0 } &&
            box.SourceStyle.Stroke.IsDefault && box.Style.StrokeDash is null &&
            (!box.IsCluster || _agentflowSettings.Value.ContainerStroke is null);
        DrawBody(scene, box, item.Center + shift, new(item.Width, item.Height), box.StrokeWidth, outline: !gradient);
        if (gradient)
            AgentflowNeoPaint.Border(scene, box.Outline, _agentflowSettings!.Value.BorderGradient!.Value, box.StrokeWidth / PixelScene.LinePixel);
        Vector2 center = item.Center + shift;
        Vector2 half = new(item.Width / 2, item.Height / 2);
        if (box.IsRefdoc) {
            float x = center.X - half.X + RefdocRule;
            float bottom = center.Y - half.Y;
            for (int point = 0; point < box.Outline.Length; point++) {
                Vector2 a = box.Outline[point], b = box.Outline[(point + 1) % box.Outline.Length];
                if (a.X == b.X || x < MathF.Min(a.X, b.X) || x > MathF.Max(a.X, b.X))
                    continue;
                bottom = MathF.Max(bottom, a.Y + ((b.Y - a.Y) * (x - a.X) / (b.X - a.X)));
            }
            scene.StrokeLine(new(x, center.Y - half.Y), new(x, bottom), box.Stroke, box.StrokeWidth);
        }
        if (box.IsCollapsed) {
            float y = center.Y + half.Y - CardPadding - CardRow;
            int rule = box.CardRule ?? box.Stroke;
            Vector2 left = new(center.X - half.X + CardPadding, y), right = new(center.X + half.X - CardPadding, y);
            scene.StrokePolyline([left, right], new RgbaColor(rule), 0.75f * PixelScene.LinePixel, dotted: true, (3, 3));
            // An agentflow card's dots are in the node border at half its strength, a flowchart's as the rule at 0.6.
            RgbaColor dots = IsAgentflow ? new((_options.Theme?.NodeStroke ?? box.Stroke).Rgb, 128) : new(rule, 153);
            for (int dot = -1; dot <= 1; dot++)
                scene.FillEllipse(new(center.X + (dot * 10), y + (CardRow / 2)), new(2.5f), dots);
        }
    }

    private void DrawNodeShadow(PixelSceneBuilder scene, Box box, Vector2 center, Vector2 size) {
        if (_agentflowSettings?.SuppressShadow == true)
            return;
        if (_agentflowSettings?.Shadow is { } literalShadow) {
            literalShadow.Draw(scene, box.Outline, box.Fill is not null, box.StrokeWidth, box.Style.StrokeDash);
            return;
        }
        // The theme's drop shadow (dropShadow: none in the classic family; specs/redux.ts, neo.ts), on subgraphs at every depth too
        // (13.0.0's cluster rect carries var(--_ds)); a swimlane's lanes cast none, and the subgraphs in them do where they are drawn.
        // A bare `text` and a brace have no box to cast one.
        if (!(_options.Theme?.CastsShadow ?? Tokens.DropShadow) || (box.IsCluster && _swimlanes) || box.Shape == ShapeKind.Text || PixelShapes.IsBrace(box.Shape))
            return;
        // A bang's edges end on its spikes' tips, but its shadow has the notches.
        if (box.Shape == PixelShapes.Mermaid13Bang) {
            Span<Vector2> spikes = stackalloc Vector2[28];
            PixelShapes.BangOutline(center, size / 2, spikes, notches: true);
            GraphDrawing.DropShadow(scene, spikes, _options.Theme);
            return;
        }
        // A frame drawn without a fill (agentflow's flows, fill none) casts its stroke's shadow, as the filter on it does.
        if (box.Fill is null)
            GraphDrawing.StrokeShadow(scene, box.Outline, box.StrokeWidth, _options.Theme);
        else
            GraphDrawing.DropShadow(scene, box.Outline, _options.Theme);
    }
}
