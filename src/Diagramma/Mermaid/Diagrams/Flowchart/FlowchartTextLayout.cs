using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>
/// Flowchart scene path: parse into a <see cref="MermaidDocument"/>, then <see cref="Arranger"/> turns the rows into the shared graph
/// layout. Layout walks rows in creation order and dispatches on <see cref="SyntaxKind"/>, one handler per kind.
/// </summary>
internal static class FlowchartTextLayout {
    internal const int MaxLayoutEdges = MermaidLimits.MaxEdges;
    internal const int MaxLayoutNodes = MermaidLimits.MaxNodes;
    internal const int MaxSubgraphDepth = MermaidLimits.MaxDepth;
    internal const int MaxIdentifierLength = 512;
    /// <summary>Where Mermaid 13's text output wraps a node label by default (<c>flowchart.wrappingWidth</c> 120 px ÷ 8 px a cell).</summary>
    internal const int NodeWrapWidth = 15;

    /// <summary>Parses and arranges flowchart text into cells, without the front matter and metadata handling of <see cref="SceneParser"/>.</summary>
    internal static bool TryRender(string source, int availableWidth, out string text) {
        using var context = new MermaidParserContext();
        TextScene? scene = null;
        bool success = availableWidth >= 8 && Arrange(context.ParseReused(source, FlowchartParser.Instance), availableWidth, null, null, out scene);
        text = scene?.ToText() ?? string.Empty;
        return success;
    }

    /// <summary>Arranges a parsed flowchart to the graph layout. Renderer limits are reported on the document as 3xx diagnostics.</summary>
    internal static bool Arrange(MermaidDocument document, int availableWidth, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        ThemeReader.CurveSetting curve = FlowchartConfiguration.FlowchartCurve(document);
        if (curve.Present)
            document.Report(DiagnosticSeverity.Info, curve.Span, DiagnosticCode.NotRendered);
        int[] graphIndex = ArrayPool<int>.Shared.Rent(document.NodeCount);
        try {
            var layout = new Arranger(document, graphIndex, availableWidth, culture, now);
            // An agentflow row hidden in a collapsed flow, or drawn nowhere, has no node.
            if (layout.Agentflow || layout.Collapsing)
                graphIndex.AsSpan(0, document.NodeCount).Fill(-1);
            for (int row = 1; row < document.NodeCount; row++) {
                bool ok = document.Row(row).Kind switch {
                    SyntaxKind.FlowchartDiagram or SyntaxKind.AgentflowDiagram => layout.Diagram(row),
                    SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph => layout.Node(row),
                    SyntaxKind.FlowchartEdge => layout.Edge(row),
                    SyntaxKind.FlowchartNodeProperty => layout.Property(row),
                    SyntaxKind.StyleClassReference => layout.ClassRef(row),
                    SyntaxKind.StyleClassDefinition or SyntaxKind.StyleClassAssignment or SyntaxKind.StyleStatement => layout.Style(row),
                    SyntaxKind.LinkStyle or SyntaxKind.Click => layout.NotRendered(row),
                    _ => true,
                };
                if (!ok)
                    return false;
            }

            return layout.AgentflowEdges() && layout.Layout(availableWidth, out scene);
        }
        finally {
            ArrayPool<int>.Shared.Return(graphIndex);
        }
    }

    private sealed class Arranger(MermaidDocument document, int[] graphIndex, int availableWidth, CultureInfo? culture, DateTime? now) {
        private readonly bool _markdownUnwrapped = FlowchartConfiguration.MarkdownUnwrapped(document);
        private readonly List<Node> _nodes = [];
        private readonly List<Edge> _edges = [];
        private StyleRegistry? _styles;
        private string _direction = "TD";
        private SourceSpan _directionSpan;
        private bool _subgraphs;
        /// <summary>
        /// Agentflow (diagram-agentflow's ascii.ts) draws its own model in cells: its metadata is read rather than refused, a collapsed
        /// flow is one card marked <c>+</c> standing in for what it holds, labels and parents are agentflow's own, and its edges are
        /// placed once every flow is known, an end hidden in a collapsed flow redirected to it.
        /// </summary>
        internal bool Agentflow { get; } = FlowchartDialect.IsAgentflow(document);
        /// <summary><c>markdownAlwaysOn</c>: every label is read as markdown, as the pixel path reads it.</summary>
        private readonly bool _markdownAlwaysOn = ThemeReader.MarkdownAlwaysOn(document);

        /// <summary>A label's text; under <c>markdownAlwaysOn</c> read by core's label reader as the pixel path reads it.</summary>
        private string Label(SourceSpan span, FlowchartLabelFlags form, string? block = null) {
            if (block is not null) {
                bool markdown = _markdownAlwaysOn || (form & FlowchartLabelFlags.MetadataMarkdown) != 0;
                return MermaidLabelText.NeedsMarkup(block, markdown) ? MermaidLabelText.ReadDecoded(document, span, AgentflowLabelLines.Read(block), markdown).Text
                    : DecodeLabel(document, span, form, blockLabel: block, markdownOverride: markdown);
            }
            if (!_markdownAlwaysOn)
                return DecodeLabel(document, span, form);
            SourceSpan inner = FlowchartLabels.Inner(document, span, form, out _);
            return MermaidLabelText.NeedsMarkup(document.Text(inner), true)
                ? MermaidLabelText.ReadDecoded(document, span, FlowchartLabels.Scalar(document.Text(inner), form), true).Text
                : DecodeLabel(document, span, form, markdownOverride: true);
        }
        private List<int>? _agentflowEdges;
        /// <summary>What may make an agentflow label more than its text (<see cref="RichLabel"/>).</summary>
        private static readonly SearchValues<char> RichMarks = SearchValues.Create("<&#\t\\*_`-]");

        private ref SyntaxRow Row(int row) => ref document.Row(row);
        private ref T Data<T>(int row) where T : struct => ref document.Table<T>().Items[document.Row(row).Payload];

        private bool IsMarkdown(in FlowchartNodeData data) {
            FlowchartLabels.Inner(document, data.Label, data.LabelForm, out TextForm form);
            return (form & TextForm.Markdown) != 0 || (data.LabelForm & FlowchartLabelFlags.MetadataMarkdown) != 0;
        }

        internal bool Diagram(int row) {
            ref FlowchartDiagramData data = ref Data<FlowchartDiagramData>(row);
            _direction = Direction(data.Direction);
            _directionSpan = data.DirectionSpan;
            return true;
        }

        internal bool Node(int row) {
            ref FlowchartNodeData data = ref Data<FlowchartNodeData>(row);
            if (Agentflow)
                return AgentflowNode(row, ref data);
            if (Collapsing && CollapsedOwner(row) >= 0)
                return true;
            if (_nodes.Count == MaxLayoutNodes)
                return document.Fail(data.Id, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxLayoutNodes, "nodes and subgraphs", host: false));
            if (data.Id.Length > MaxIdentifierLength)
                return document.Fail(data.Id, DiagnosticCode.IdentifierTooLong, Cap.Length(MaxIdentifierLength, "An identifier", host: false, data.Id.Length));
            if ((data.LabelForm & FlowchartLabelFlags.Present) != 0 && data.Label.Length > MermaidLimits.MaxLabelLength)
                return document.Fail(data.Label, DiagnosticCode.TextTooLong, Cap.Length(MermaidLimits.MaxLabelLength, "A label", host: false, data.Label.Length));
            bool collapsed = Row(row).Kind == SyntaxKind.FlowchartSubgraph && data.AgentflowCollapsed;
            bool subgraph = Row(row).Kind == SyntaxKind.FlowchartSubgraph && !collapsed;
            var node = new Node(document.Text(data.Id).ToString()) {
                Shape = subgraph ? ShapeKind.Cluster : collapsed ? ShapeKind.Rectangle : NodeShapes.Cells(data.Shape),
                Collapsed = collapsed,
            };
            // These show no text, not even their id.
            if (node.Shape is ShapeKind.InitialState or ShapeKind.FinalState or ShapeKind.ForkState) {
                node.Label = string.Empty;
            }
            else if ((data.LabelForm & FlowchartLabelFlags.Present) != 0) {
                CheckLabel(document, data.Label, data.LabelForm, data.AgentflowBlockLabel);
                node.Label = Label(data.Label, data.LabelForm, data.AgentflowBlockLabel);
                // Mermaid 13's text draws a label's lines as its pixels do (labelSource): blank lines and closing <br>s go.
                if (!Agentflow)
                    node.Label = AgentflowLabelLines.ReadDecoded(node.Label, FlowchartLabels.Unescaped(document, in data));
                if (!ValidDiagramLabel(node.Label, literal: true))
                    return document.Fail(data.Label, DiagnosticCode.InvalidLabelText);
            }

            // The picture hides a symbol's label. Cells cannot draw the symbol, so they show the label, or else name the symbol.
            if (!subgraph && FlowchartShapes.SymbolName(data.Shape) is { } symbol && ((data.LabelForm & FlowchartLabelFlags.Present) == 0 || string.IsNullOrWhiteSpace(node.Label)))
                node.Label = symbol;
            else if (!subgraph)
                node.Label = FlowchartShapes.Braced(data.Shape, node.Label);

            if (!subgraph && data.Embedded > 0 && !EmbeddedPicture.Cells(document, node, document.Table<EmbeddedDiagramData>().Items[data.Embedded - 1], node.Label, availableWidth, culture, now))
                return false;

            if (subgraph) {
                _subgraphs = true;
                if (data.Direction is { } direction)
                    node.Direction = Direction(direction);
                int depth = 0;
                for (int parent = row; Row(parent).Kind == SyntaxKind.FlowchartSubgraph; parent = Row(parent).Parent)
                    depth++;
                if (depth > MaxSubgraphDepth)
                    return document.Fail(Row(row).Span, DiagnosticCode.SubgraphTooDeep, Cap.Depth(MaxSubgraphDepth, "Subgraphs", host: false));
            }

            // Mermaid 13 wraps a node label at flowchart.wrappingWidth, 120 px: 15 cells of 8 px.
            // `markdownAutoWrap: false` breaks a markdown label only where its source does (prepare.ts:233-238).
            if (!subgraph)
                node.WrapWidth = _markdownUnwrapped && (data.LabelForm & FlowchartLabelFlags.Present) != 0 && IsMarkdown(in data) ? short.MaxValue : (short)NodeWrapWidth;
            graphIndex[row] = _nodes.Count;
            _nodes.Add(node);
            return true;
        }

        private bool AgentflowNode(int row, ref FlowchartNodeData data) {
            if (CollapsedOwner(row) >= 0)
                return true;
            if (_nodes.Count == MaxLayoutNodes)
                return document.Fail(data.Id, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxLayoutNodes, "nodes and subgraphs", host: false));
            if (data.Id.Length > MaxIdentifierLength)
                return document.Fail(data.Id, DiagnosticCode.IdentifierTooLong, Cap.Length(MaxIdentifierLength, "An identifier", host: false, data.Id.Length));
            if ((data.LabelForm & FlowchartLabelFlags.Present) != 0 && data.Label.Length > MermaidLimits.MaxLabelLength)
                return document.Fail(data.Label, DiagnosticCode.TextTooLong, Cap.Length(MermaidLimits.MaxLabelLength, "A label", host: false, data.Label.Length));
            bool flow = Row(row).Kind == SyntaxKind.FlowchartSubgraph;
            // A collapsed flow is a card (diagram-agentflow's layout/prepare.ts `collapsedGroup`), a box marked + (shared/src/ascii/forms.ts).
            bool collapsed = flow && data.AgentflowCollapsed;
            var node = new Node(data.GeneratedId ?? document.Text(data.Id).ToString()) {
                Shape = collapsed ? ShapeKind.Rectangle : flow ? ShapeKind.Cluster : NodeShapes.Cells(data.Shape),
                Collapsed = collapsed,
                Classes = data.AgentflowClasses,
            };
            string? block = data.AgentflowScalarLabel ?? data.AgentflowBlockLabel;
            if ((data.LabelForm & FlowchartLabelFlags.Present) != 0 || block is not null) {
                node.Label = DecodeLabel(document, data.Label, data.LabelForm, blockLabel: block,
                    markdownOverride: data.AgentflowLabelType == FlowchartLabelType.Markdown);
                if (!ValidDiagramLabel(node.Label, literal: true))
                    return document.Fail(data.Label.IsEmpty ? data.Id : data.Label, DiagnosticCode.InvalidLabelText);
            }
            // Agentflow reads its labels with core's label reader, as the pixel path does: tags and markdown marks shape the text.
            string source = AgentflowLabelLines.Read(FlowchartLabels.AgentflowNormalized(document, in data));
            LabelWarnings.CheckIcon(document, data.Label.IsEmpty ? data.Id : data.Label, source);
            if (source.AsSpan().IndexOfAny(RichMarks) >= 0 &&
                RichLabel.TryRead(source, (_markdownAlwaysOn && !data.Label.IsEmpty) || data.AgentflowLabelType == FlowchartLabelType.Markdown, out _, out string plain)) {
                node.Label = plain;
            }
            else {
                node.Label = AgentflowLabelLines.ReadDecoded(node.Label, source);
            }

            if (flow && !collapsed) {
                _subgraphs = true;
                if (data.Direction is { } direction)
                    node.Direction = Direction(direction);
                int depth = 0;
                for (int parent = row; Row(parent).Kind == SyntaxKind.FlowchartSubgraph; parent = Data<FlowchartNodeData>(parent).AgentflowParent) {
                    if (++depth > MaxSubgraphDepth)
                        return document.Fail(Row(row).Span, DiagnosticCode.SubgraphTooDeep, Cap.Depth(MaxSubgraphDepth, "Subgraphs", host: false));
                }
            }
            else {
                node.WrapWidth = NodeWrapWidth;
            }

            graphIndex[row] = _nodes.Count;
            _nodes.Add(node);
            return true;
        }

        /// <summary>Whether a flowchart (not agentflow) has a collapsed subgraph: its rows inside are drawn as the subgraph's box.</summary>
        internal bool Collapsing => _collapsing ??= !Agentflow && HasCollapsed();
        private bool? _collapsing;

        private bool HasCollapsed() {
            for (int row = 1; row < document.NodeCount; row++) {
                if (Row(row).Kind == SyntaxKind.FlowchartSubgraph && Data<FlowchartNodeData>(row).AgentflowCollapsed)
                    return true;
            }
            return false;
        }

        /// <summary>The collapsed flow an agentflow row is hidden in, or a flowchart row's outermost collapsed subgraph (as the pixel path reads it), or -1.</summary>
        private int CollapsedOwner(int row) {
            if (Agentflow)
                return Data<FlowchartNodeData>(row).AgentflowCollapseOwner is var owner and > 0 ? owner : -1;
            int collapsed = -1;
            for (int parent = Row(row).Parent; Row(parent).Kind == SyntaxKind.FlowchartSubgraph; parent = Row(parent).Parent) {
                if (Data<FlowchartNodeData>(parent).AgentflowCollapsed)
                    collapsed = parent;
            }
            return collapsed;
        }

        /// <summary>
        /// Agentflow's edges, once every flow is placed: an end hidden in a collapsed flow is redirected to it, an edge whose two ends fold
        /// into one card is dropped (an authored <c>x --&gt; x</c> is kept), and one with an end drawn nowhere is left out
        /// (<c>edgeViews</c> in diagram-agentflow's layout/prepare.ts).
        /// </summary>
        internal bool AgentflowEdges() {
            if (_agentflowEdges is null)
                return true;
            foreach (int row in _agentflowEdges) {
                ref FlowchartEdgeData data = ref Data<FlowchartEdgeData>(row);
                int from = Drawn(data.From), to = Drawn(data.To);
                if (from < 0 || to < 0 || (from == to && (Agentflow ? data.From != data.To : CollapsedOwner(data.From) >= 0 || CollapsedOwner(data.To) >= 0)))
                    continue;
                if (!AddEdge(row, from, to))
                    return false;
            }
            return true;
        }

        private int Drawn(int row) {
            if (row <= 0 || row >= document.NodeCount || Row(row).Kind is not (SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph))
                return -1;
            int owner = CollapsedOwner(row);
            return graphIndex[owner >= 0 ? owner : row];
        }

        internal bool Edge(int row) {
            if (Agentflow || Collapsing) {
                (_agentflowEdges ??= []).Add(row);
                return true;
            }
            return AddEdge(row, graphIndex[Data<FlowchartEdgeData>(row).From], graphIndex[Data<FlowchartEdgeData>(row).To]);
        }

        private bool AddEdge(int row, int from, int to) {
            ref FlowchartEdgeData data = ref Data<FlowchartEdgeData>(row);
            if (_edges.Count == MaxLayoutEdges)
                return document.Fail(data.Operator, DiagnosticCode.TooManyEdges, Cap.Edges(MaxLayoutEdges, "links", host: false));
            if ((data.LabelForm & FlowchartLabelFlags.Present) != 0 && data.Label.Length > MermaidLimits.MaxLabelLength)
                return document.Fail(data.Label, DiagnosticCode.TextTooLong, Cap.Length(MermaidLimits.MaxLabelLength, "A label", host: false, data.Label.Length));
            string label = string.Empty;
            if ((data.LabelForm & FlowchartLabelFlags.Present) != 0) {
                CheckLabel(document, data.Label, data.LabelForm);
                label = Label(data.Label, data.LabelForm);
                label = AgentflowLabelLines.ReadDecoded(label, document.Text(data.Label));
                if (!ValidDiagramLabel(label, literal: true))
                    return document.Fail(data.Label, DiagnosticCode.InvalidLabelText);
            }

            bool invisible = data.Stroke == FlowchartEdgeStroke.Invisible;
            if (invisible && label.Length == 0) {
                // It ranks its ends as any other link does, as in Mermaid 13, and draws nothing.
                if (from != to)
                    _edges.Add(new(from, to, label, false, false, Deferred: true));
                return true;
            }

            _edges.Add(new(from, to, label, data.Head != FlowchartArrowHead.None, data.Stroke == FlowchartEdgeStroke.Dotted) {
                FromArrow = data.StartHead != FlowchartArrowHead.None,
                Thick = data.Stroke == FlowchartEdgeStroke.Thick,
                Invisible = invisible,
                ToMark = Mark(data.Head),
                FromMark = Mark(data.StartHead)
            });
            return true;
        }

        /// <summary>The cell glyph Mermaid 13 draws for a circle or cross end; none for an arrowhead.</summary>
        private static char Mark(FlowchartArrowHead head) => CellMark(head switch {
            FlowchartArrowHead.Circle => EdgeMarker.Circle,
            FlowchartArrowHead.Cross => EdgeMarker.Cross,
            _ => EdgeMarker.None,
        });

        internal bool Property(int row) {
            ref FlowchartPairData pair = ref Data<FlowchartPairData>(row);
            SourceSpan key = pair.Key;
            ReadOnlySpan<char> name = pair.Name(document), value = pair.ValueText(document);
            // Agentflow's metadata is its own: the parser has read what shapes and labels a node, and the rest is data the drawing
            // does not show (as the pixel path keeps it).
            if (Agentflow)
                return Row(Row(row).Parent).Kind != SyntaxKind.FlowchartEdge || name is "class" || NotRendered(row);
            if (Row(Row(row).Parent).Kind == SyntaxKind.FlowchartEdge || (name is "shape" && FlowchartSyntaxParser.Shape(value) is { } shape && FlowchartShapes.IsApproximateInCells(shape))) {
                document.Report(DiagnosticSeverity.Info, Row(row).Span, DiagnosticCode.NotRendered);
                return true;
            }

            if (name is "shape" or "label" || (name is "view" && Data<FlowchartNodeData>(Row(row).Parent).Embedded > 0))
                return true;
            // A collapsed subgraph is a box marked + holding its title, as Mermaid 13's text draws it (shared/src/ascii/forms.ts).
            if (name is "view" && Row(Row(row).Parent).Kind == SyntaxKind.FlowchartSubgraph && value is "collapsed" or "expanded")
                return true;
            if (name is "view")
                return document.Fail(key, DiagnosticCode.UnsupportedAttribute);
            // Mermaid 13's text drops an image or icon and keeps the label (diagram-flowchart ascii/warnings.ts); an image's or icon's
            // place and size, a grid placement and a title place change nothing it draws, and nor does a key it does not define.
            if (name is "icon" or "img") {
                TextDrops.Warn(document, Row(row).Span, "images and icons (labels kept)");
            }
            else {
                document.Report(name is "form" or "pos" or "w" or "h" or "constraint" or "row" or "column" or "horizontalAlign" or "verticalAlign" or "titlePosition"
                    ? DiagnosticSeverity.Info : DiagnosticSeverity.Warning, Row(row).Span, DiagnosticCode.NotRendered);
            }

            return true;
        }

        internal bool ClassRef(int row) {
            // Agentflow's classes are on its rows (AgentflowClasses).
            if (Agentflow)
                return true;
            if (Row(row).Span.Length > MaxIdentifierLength)
                return document.Fail(Row(row).Span, DiagnosticCode.IdentifierTooLong, Cap.Length(MaxIdentifierLength, "A class name", host: false, Row(row).Span.Length));
            return (_styles ??= new(flowIds: true)).AddClass(_nodes[graphIndex[Row(row).Parent]].Id, document.Text(Row(row).Span))
                || document.Fail(Row(row).Span, DiagnosticCode.StyleLimitExceeded, _styles.Over);
        }

        // A style Mermaid 13's text cannot read costs only that style (TextDrops.Style); Agentflow's are its own.
        internal bool Style(int row) => (Agentflow ? (_styles ??= new(lenient: true, flowIds: true)).Parse(document.Text(Row(row).Span))
            : TextDrops.Style(document, _styles ??= new(flowIds: true), Row(row).Span, document.Text(Row(row).Span), "colours and styles (style, classDef, linkStyle)"))
            || document.Fail(Row(row).Span, _styles!.LimitExceeded ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, _styles.Over);

        /// <summary>The terminal renderer has no per-edge styles or interaction; keep the statement in the tree but say so.</summary>
        internal bool NotRendered(int row) {
            document.Report(Row(row).Kind == SyntaxKind.Click ? DiagnosticSeverity.Info : DiagnosticSeverity.Warning, Row(row).Span, DiagnosticCode.NotRendered);
            return true;
        }

        internal bool Layout(int availableWidth, out TextScene? scene) {
            scene = null;
            if (_nodes.Count == 0)
                return document.Fail(_directionSpan, DiagnosticCode.EmptyDiagram);
            // Parents are resolved last: a forward reference can be adopted by a subgraph declared after it.
            for (int row = 1; row < document.NodeCount; row++) {
                if (Row(row).Kind is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph) {
                    if ((Agentflow || Collapsing) && (graphIndex[row] < 0 || CollapsedOwner(row) >= 0))
                        continue;
                    int parent = Agentflow ? Data<FlowchartNodeData>(row).AgentflowParent : Row(row).Parent;
                    _nodes[graphIndex[row]].Parent = Row(parent).Kind == SyntaxKind.FlowchartSubgraph && graphIndex[parent] >= 0
                        && _nodes[graphIndex[parent]].Shape == ShapeKind.Cluster ? graphIndex[parent] : -1;
                }
            }

            _styles?.Apply(_nodes, groups: false);
            if (!MermaidLimits.FitsCellLayout(document, _nodes.Count))
                return false;
            int width = MermaidLimits.TextColumns(availableWidth);
            bool laidOut = _subgraphs
                ? ArrangeCompound(_nodes, _edges, _direction.AsMemory(), document.SourceMemory, width, out scene)
                : GraphLayout.Arrange(_nodes, _edges, _direction.AsMemory(), document.SourceMemory, width, out scene);
            return laidOut || document.Fail(_directionSpan, DiagnosticCode.LayoutFailed);
        }
    }

    /// <summary>
    /// A label's plain text: HTML tags and markdown's marks are removed. Styled Agentflow labels are handled separately.
    /// </summary>
    internal static string DecodeLabel(MermaidDocument document, SourceSpan span, FlowchartLabelFlags form, string? blockLabel = null, bool? markdownOverride = null) {
        if (blockLabel is not null)
            return MermaidText.Decode(WithoutMarkup(blockLabel, markdown: markdownOverride ?? true, preserveWhitespace: true));
        SourceSpan inner = FlowchartLabels.Inner(document, span, form, out TextForm kind);
        bool markdown = markdownOverride ?? ((kind & TextForm.Markdown) != 0);
        // Marks are removed before decoding, so a written `#lt;b#gt;` is text and not a tag.
        string text = WithoutMarkup(FlowchartLabels.Scalar(document.Text(inner), form), markdown);
        return Folded(MermaidText.Decode(markdown ? text : text.AsSpan().Trim()));
    }

    /// <summary>The label warnings (<see cref="LabelWarnings"/>) for a label as written.</summary>
    private static void CheckLabel(MermaidDocument document, SourceSpan span, FlowchartLabelFlags form, string? block = null) {
        SourceSpan inner = FlowchartLabels.Inner(document, span, form, out TextForm kind);
        LabelWarnings.Check(document, span, block ?? document.Text(inner), (kind & TextForm.Markdown) != 0 || (form & FlowchartLabelFlags.MetadataMarkdown) != 0 || ThemeReader.MarkdownAlwaysOn(document));
    }

    private static string Direction(DiagramDirection direction) => direction switch {
        DiagramDirection.BottomToTop => "BT",
        DiagramDirection.LeftToRight => "LR",
        DiagramDirection.RightToLeft => "RL",
        _ => "TD"
    };
}
