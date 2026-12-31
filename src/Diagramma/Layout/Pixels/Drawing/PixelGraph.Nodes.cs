using System.Numerics;
using Diagramma.Mermaid.Comparison;

namespace Diagramma.Layout.Pixels.Drawing;

// Reading nodes, edges and notes into boxes and lines, and measuring them.
internal sealed partial class PixelGraph {
    private bool Read(List<GraphLayout.Node> nodes, List<GraphLayout.Edge> edges, List<Note> notes, float? stateWrappingWidth, IReadOnlyList<PixelRichLabel>? richLabels, IReadOnlyList<int>? noteParents, PixelGraph? measured) {
        _entity13 = _entityDiagram;
        _c4Style13 = false;
        foreach (GraphLayout.Node node in nodes) {
            _entity13 |= node.Shape == ShapeKind.Entity;
            _c4Style13 |= node.C4Sections is not null;
        }
        // A use case diagram's JSON table is an entity in a drawing that is no ER diagram.
        _entityLines13 = _entity13 && !_usecaseDiagram;
        // Class, state and ER have counted what Mermaid 13 counts of them; of the others, it counts every box.
        if (!_classDiagram && !_stateDiagram && !_entityLines13 && !(LayoutBudget.Fits(nodes.Count + notes.Count, _options.MaxNodes, DiagnosticCode.TooManyNodes)
            && LayoutBudget.Fits(edges.Count + notes.Count, _options.MaxEdges, DiagnosticCode.TooManyEdges))) {
            return false;
        }

        if (_entityLines13) {
            Graph.SideStep = 28;
            Graph.WholeMarks = true;
        }
        if (_requirement13) {
            Graph.HeadRoom = RequirementMarkerRoom(Tokens);
            // Ends on one side stand a marker's width and the least pitch apart, 29 in the classic family, so that no two markers meet.
            Graph.PortPitch = MathF.Max(OrthogonalRoutes.PortPitch, RequirementMarkerWidth(Tokens) + OrthogonalRoutes.MinPitch);
            // A self-loop reaches past the marker by the loop gap (diagram-requirement/src/layout/prepare.ts requirementMetrics).
            Graph.Reach = MathF.Max(LayeredGraph.LoopReach, Graph.HeadRoom + LayeredGraph.LoopLabelGap);
        }
        _boxes.EnsureCapacity(nodes.Count + notes.Count);
        _lines.EnsureCapacity(edges.Count + notes.Count);
        Graph.ReserveNodes(nodes.Count + notes.Count);
        Graph.ReserveEdges(edges.Count + notes.Count);
        int richIndex = 0;
        for (int node = 0; node < nodes.Count; node++) {
            PixelRichLabel? rich = richLabels is not null && richIndex < richLabels.Count && richLabels[richIndex].Node == node ? richLabels[richIndex++] : null;
            if (nodes[node].Embedded is not null || !TakeBox(measured, nodes[node].Parent))
                Add(nodes[node], nodes, HeaderSideRoom(node, nodes, edges), stateWrappingWidth, rich);
        }
        // The first node of each id, where many notes look for theirs.
        Dictionary<string, int>? byId = null;
        if (notes.Count > 16) {
            byId = new(nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
                byId.TryAdd(nodes[i].Id, i);
        }
        // A loop, not FindIndex: its delegate is on the heap until the JIT has inlined the search, so what a render allocates would vary.
        int Target(Note note) {
            if (byId is not null)
                return byId.GetValueOrDefault(note.Target, -1);
            for (int i = 0; i < nodes.Count; i++) {
                if (nodes[i].Id == note.Target)
                    return i;
            }
            return -1;
        }
        for (int noteIndex = 0; noteIndex < notes.Count; noteIndex++) {
            Note note = notes[noteIndex];
            int target = Target(note);
            if (target < 0 && note.Target.Length > 0)
                return false;
            int parent = noteParents is null ? target < 0 ? -1 : nodes[target].Parent : noteParents[noteIndex];
            if (TakeBox(measured, parent))
                continue;
            // Mermaid 13 does not wrap a class diagram's notes either (diagram-class layout/prepare.ts, "Not wrapped (v12)").
            // A use case note wraps where the use cases do, at usecase.wrappingWidth (diagram-usecase layout/prepare.ts noteView).
            float wrap = _usecase13 && _noteWrapWidth > 0 ? _noteWrapWidth
                : ClassWrapWidth(_classDiagram ? ClassTextBound(note.Text.Length) : _options.WrapWidth, _notePadding is { } room ? room * 2 : (_options.Padding * 2) + Fold, parent, nodes);
            // A state note is measured as a state is, in the theme's font, with 15 px around it and no fold (diagram-state
            // layout/metrics.ts notePad, prepare.ts: the builder's 200 px wrap).
            LabelFont noteFont = note.Style.Font(_stateDiagram || _class13 ? ThemeFont : _options.Font, FontScale);
            PixelText text = note.Runs is { } runs ? new PixelText(runs, noteFont, wrap, false, breakLongWords: _classDiagram)
                : new PixelText(note.Text.AsMemory(), noteFont, wrap, false, breakLongWords: _classDiagram);
            Vector2 noteSize = _stateDiagram ? text.Size + new Vector2(StateNotePad * 2 * _options.Font.Size / 16)
                // A class note is its text and class.padding round it, 6 when unset, with no fold (diagram-class layout/prepare.ts noteViews).
                // A use case note is its text, at least usecase.minNodeWidth wide, and 10 px round it (layout/metrics.ts note.pad).
                : _notePadding is { } pad ? new Vector2(MathF.Max(text.Size.X, _noteMinWidth), text.Size.Y) + new Vector2(pad * 2)
                : text.Size + new Vector2(_options.Padding * 2) + new Vector2(Fold, 0);
            SceneStyle noteStyle = _options.Theme?.NoteStyle ?? default;
            if (_stateDiagram && _options.Theme?.Gradient is not null)
                noteStyle = noteStyle with { Stroke = TextColor.GradientOutline };
            noteStyle = noteStyle.Merge(note.Style);
            AddBox(new Box { Node = new(string.Empty) { Label = note.Text, Parent = parent, SourceSpan = note.SourceSpan }, Target = target, Shape = ShapeKind.Rectangle, SharedStyle = Share(noteStyle), Text = text, IsNote = true }, noteSize);
        }
        // A node can be adopted by a cluster declared after it, so parents come last.
        for (int i = 0; i < _boxes.Count; i++) {
            Box box = _boxes[i];
            for (int up = box.Parent; up >= 0; up = _boxes[up].Parent)
                box.Depth++;
            if (box.IsCluster && !LayoutBudget.Fits(box.Depth + 1, _options.MaxDepth, DiagnosticCode.NestingTooDeep))
                return false;
            if (box.Parent >= 0)
                Graph.SetParent(i, box.Parent);
            // A use case diagram's notes come before its JSON tables (diagram-usecase layout/prepare.ts).
            if (_usecaseDiagram && notes.Count > 0 && box.Shape == ShapeKind.Entity)
                Graph.PutLast(i);
        }
        // Mermaid 13 lists a class diagram's note lines before its relations, which decides between equal routes (class layout/prepare.ts).
        bool notesFirst = _classDiagram && _options.Engine == GraphEngine.Swimlane;
        if (notesFirst)
            JoinNotes();
        // Only c4-beta wraps a relation at the page's width, which a tighter layout may not have.
        List<Line>? labeled = _c4Spacing.BoundaryRelations ? null : measured?._lines;
        _terminalText = measured?._terminalText;
        int edgeIndex = 0;
        foreach (GraphLayout.Edge edge in edges) {
            PixelRichLabel? rich = richLabels is not null && richIndex < richLabels.Count && richLabels[richIndex].Node == ~edgeIndex ? richLabels[richIndex++] : null;
            edgeIndex++;
            (EdgeMarker start, EdgeMarker end) = Markers(edge);
            bool orthogonalEnds = start is EdgeMarker.ExactlyOne or EdgeMarker.ZeroOrOne or EdgeMarker.ZeroOrMore or EdgeMarker.OneOrMore
                || end is EdgeMarker.ExactlyOne or EdgeMarker.ZeroOrOne or EdgeMarker.ZeroOrMore or EdgeMarker.OneOrMore;
            LabelFont font = _c4Style13 ? _options.Font with { Size = _options.Font.Size * 0.75f } : _state13 ? ThemeFont : _class13 || _requirement13 ? ClassFont : _options.Font;
            font = edge.PixelFont?.Apply(font) ?? font;
            SceneStyle edgeStyle = WithFontWeight(edge.Style, edge.PixelFont);
            font = edgeStyle.Font(font, FontScale);
            float wrap = _c4Spacing.BoundaryRelations ? C4BetaRelationWrap() : _c4Spacing.WrapOthers is false ? float.PositiveInfinity : _options.WrapWidth;
            wrap = ClassWrapWidth(wrap, _class13 ? 16 : LabelPadding * 2, -1, nodes);
            bool edgeBold = ((edgeStyle.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
            PixelText? text = labeled is not null ? labeled[_lines.Count].Text : rich?.Header is { } runs ? new PixelText(runs, font, wrap, edgeBold, breakLongWords: _classDiagram)
                : edge.Label.Length == 0 ? null : new PixelText(edge.Label.AsMemory(), font, wrap, edgeBold, breakLongWords: _classDiagram);
            Vector2 size = text is null ? Vector2.Zero : text.Size + (FramedLabels ? GraphDrawing.LabelFramePadding(1) : new Vector2(LabelPadding * 2, 0));
            if (measured is null) {
                PixelText? fromText = TerminalText(edge.FromMultiplicity, rich?.FromMultiplicity);
                PixelText? toText = TerminalText(edge.ToMultiplicity, rich?.ToMultiplicity);
                if (fromText is not null || toText is not null)
                    (_terminalText ??= []).Add(_lines.Count, edge.ReverseRanking ? (toText, fromText) : (fromText, toText));
            }
            // An edge with an id of its own is named by that, not by its ends.
            if (AstNames.Told((edges, edgeIndex - 1)) is { } name)
                AstNames.Tell((this, _lines.Count), name);
            // A relationship keeps the room of both ends, a cardinality or not (diagram-er layout/prepare.ts).
            if (edge.ReverseRanking) {
                Graph.AddEdge(edge.To, edge.From, size.X, size.Y, edge.Length, orthogonalEnds, _entityLines13 ? (byte)3 : Heads(end, start));
                _lines.Add(new(text, end, start, edge.Dotted, edge.ToMultiplicity, edge.FromMultiplicity) { Style = edgeStyle, HeadColor = edge.HeadColor, EndColor = edge.EndColor, Reversed = true, Directed = Directed(edge), Label = edge.Label, SourceSpan = edge.SourceSpan });
                Graph.SetMarks(_lines.Count - 1, Reach(end), Reach(start));
            }
            else {
                Graph.AddEdge(edge.From, edge.To, size.X, size.Y, edge.Length, orthogonalEnds, _entityLines13 ? (byte)3 : Heads(start, end));
                bool backward = edge.FromMarker is not (null or EdgeMarker.None) && end == EdgeMarker.None;
                _lines.Add(new(text, start, end, edge.Dotted, edge.FromMultiplicity, edge.ToMultiplicity) { Style = edgeStyle, HeadColor = edge.HeadColor, EndColor = edge.EndColor, Reversed = backward, Directed = Directed(edge), Label = edge.Label, SourceSpan = edge.SourceSpan });
                Graph.SetMarks(_lines.Count - 1, Reach(start), Reach(end));
            }
        }
        if (!notesFirst)
            JoinNotes();
        return true;

        void JoinNotes() {
            for (int i = 0; i < notes.Count; i++) {
                int target = Target(notes[i]), note = nodes.Count + i;
                if (target < 0)
                    continue;
                Graph.AddEdge(notes[i].Left ? note : target, notes[i].Left ? target : note);
                _lines.Add(new(null, EdgeMarker.None, EdgeMarker.None, true, null, null) { OfNote = true, Style = notes[i].Line.IsDefault ? notes[i].Style : notes[i].Style with { Stroke = notes[i].Line } });
            }
        }
    }

    private PixelText? TerminalText(string? text, List<PixelTextLine>? runs) {
        if (text is null || !_classDiagram)
            return null;
        float wrap = ClassWrapWidth(_options.WrapWidth, 0, -1, Array.Empty<GraphLayout.Node>());
        if (runs is not null)
            return new PixelText(runs, EndFont, wrap, false, breakLongWords: _classDiagram);
        return text.Contains('\n') || EndFont.Measure(text) > wrap
            ? new PixelText(text.AsMemory(), EndFont, wrap, false, breakLongWords: true)
            : null;
    }

    private float TerminalRankGap(float configured, FlowDirection flow) {
        // Stepped routes make room for end labels gap by gap instead (LayeredGraph.SetEndRooms).
        if ((_terminalText is null && !_classDiagram) || EndsInLayout)
            return configured;
        bool vertical = flow is FlowDirection.Down or FlowDirection.Up;
        if (_classDiagram) {
            for (int edge = 0; edge < _lines.Count; edge++)
                Reserve(edge, TerminalLabels(edge));
        }
        else {
            foreach ((int edge, (PixelText? Start, PixelText? End) labels) in _terminalText!)
                Reserve(edge, labels);
        }
        return configured;

        void Reserve(int edge, (PixelText? Start, PixelText? End) labels) {
            Line line = _lines[edge];
            if (line.StartText is null && line.EndText is null)
                return;
            float start = Extent(line.StartText, labels.Start), end = Extent(line.EndText, labels.End);
            configured = MathF.Max(configured, start + end + PixelEdges.Length(line.Start) + PixelEdges.Length(line.End) + 20);
        }

        float Extent(string? value, PixelText? block) {
            return value is null ? 0
            : block is not null ? vertical ? block.Size.Y : block.Size.X
            : vertical ? EndLine : EndFont.Measure(value);
        }
    }

    private int ParallelCount(int edge) {
        ref readonly LayeredGraph.Edge link = ref Graph.Edges[edge];
        int count = 0;
        foreach (ref readonly LayeredGraph.Edge other in Graph.Edges) {
            if (!other.Skipped && ((other.From == link.From && other.To == link.To) || (other.From == link.To && other.To == link.From)))
                count++;
        }
        return count;
    }

    /// <summary>
    /// Widens a class box whose side holds two or more ends with a multiplicity so each label stands beside its own line.
    /// The box keeps a corner clear past the ends too, since the ends spread within its span
    /// (<see cref="OrthogonalRoutes.SideSpans"/>); returns whether any box holds such a fan.
    /// </summary>
    private bool ReserveClassAttachments(FlowDirection flow) {
        bool hasLabels = false, fans = false;
        foreach (Line line in _lines)
            hasLabels |= line.StartText is not null || line.EndText is not null;
        if (!hasLabels)
            return false;
        bool vertical = flow is FlowDirection.Down or FlowDirection.Up;
        // Establish one spacing before sizing, so equal parallel endpoints stay aligned.
        for (int pass = 0; pass < 2; pass++) {
            for (int node = 0; node < _boxes.Count; node++) {
                if (_boxes[node].Shape != ShapeKind.Class)
                    continue;
                int count = ClassAttachmentCount(node, out bool labeled);
                if (count < 2 || !labeled)
                    continue;
                if (pass == 0) {
                    for (int edge = 0; edge < _lines.Count; edge++) {
                        ref readonly LayeredGraph.Edge link = ref Graph.Edges[edge];
                        if (link.From == link.To || (link.From != node && link.To != node))
                            continue;
                        (PixelText? Start, PixelText? End) terminal = TerminalLabels(edge);
                        Vector2 measured = link.From == node ? EndSize(_lines[edge].StartText, terminal.Start) : EndSize(_lines[edge].EndText, terminal.End);
                        if (measured != Vector2.Zero)
                            Graph.SideStep = MathF.Max(Graph.SideStep, (vertical ? measured.X : measured.Y) + 14);
                    }
                    continue;
                }
                fans = true;
                float breadth = MathF.Max(Graph.SideStep * (count - 1) / LayeredGraph.AttachmentFraction, (Graph.SideStep * (count - 1)) + (2 * OrthogonalRoutes.SideCorner));
                Vector2 size = _boxes[node].Size;
                if (vertical)
                    size.X = MathF.Max(size.X, breadth);
                else
                    size.Y = MathF.Max(size.Y, breadth);
                _boxes[node].Size = size;
                Graph.SetSize(node, size);
            }
        }
        return fans;
    }

    private int ClassAttachmentCount(int node, out bool labeled) {
        int incoming = 0, outgoing = 0;
        labeled = false;
        for (int edge = 0; edge < _lines.Count; edge++) {
            ref readonly LayeredGraph.Edge link = ref Graph.Edges[edge];
            if (link.Skipped || link.From == link.To)
                continue;
            if (link.From == node) {
                if (link.Reversed)
                    incoming++;
                else
                    outgoing++;
                labeled |= _lines[edge].StartText is not null;
            }
            if (link.To == node) {
                if (link.Reversed)
                    outgoing++;
                else
                    incoming++;
                labeled |= _lines[edge].EndText is not null;
            }
        }
        int count = Math.Max(incoming, outgoing);
        if (incoming > 0 && outgoing > 0) {
            for (int edge = 0; edge < _lines.Count; edge++) {
                ref readonly LayeredGraph.Edge link = ref Graph.Edges[edge];
                if (link.From != link.To && (link.From == node || link.To == node))
                    count = Math.Max(count, ParallelCount(edge));
            }
        }
        return count;
    }

    private bool HeaderSideRoom(int group, List<GraphLayout.Node> nodes, List<GraphLayout.Edge> edges) {
        if (nodes[group].HeaderSideRoom)
            return true;
        if (!(_usecaseDiagram || _classDiagram) || _direction is not (FlowDirection.Down or FlowDirection.Up) || nodes[group].Shape != ShapeKind.Cluster || nodes[group].Tab)
            return false;
        foreach (GraphLayout.Edge edge in edges) {
            if (edge.From != group && edge.To != group && Inside(edge.From) != Inside(edge.To))
                return true;
        }
        return false;

        bool Inside(int node) {
            for (int parent = nodes[node].Parent; parent >= 0; parent = nodes[parent].Parent) {
                if (parent == group)
                    return true;
                if (!_classDiagram)
                    break;
            }
            return false;
        }
    }

    private static bool Directed(in GraphLayout.Edge edge) => edge.Relation != RelationKind.EntityRelationship && Markers(edge) is var (start, end) && start != end;

    /// <summary>The style for a box, the last box's own where it is the same: a large drawing has thousands of boxes of one style.</summary>
    private StrongBox<SceneStyle> Share(SceneStyle style) {
        if (_boxStyle.Value != style)
            _boxStyle = new(style);
        return _boxStyle;
    }

    private static SceneStyle WithFontWeight(SceneStyle style, PixelFontOverride? font) {
        if (font?.Bold is not bool bold)
            return style;
        LabelDecoration decoration = style.Decoration ?? LabelDecoration.None;
        return style with { Decoration = bold ? decoration | LabelDecoration.Bold : decoration & ~LabelDecoration.Bold };
    }

    private static (EdgeMarker Start, EdgeMarker End) Markers(in GraphLayout.Edge edge) => edge.FromMarker is { } from ? (from, edge.ToMarker ?? EdgeMarker.None) : edge.Relation switch {
        RelationKind.Inheritance or RelationKind.Realization => (EdgeMarker.None, EdgeMarker.Triangle),
        RelationKind.Composition => (EdgeMarker.Diamond, EdgeMarker.None),
        RelationKind.Aggregation => (EdgeMarker.HollowDiamond, EdgeMarker.None),
        RelationKind.EntityRelationship => (Cardinality(edge.FromCardinality), Cardinality(edge.ToCardinality)),
        _ => (edge.FromArrow ? EdgeMarker.Arrow : EdgeMarker.None, edge.Arrow ? EdgeMarker.Arrow : EdgeMarker.None),
    };

    private static EdgeMarker Cardinality(EdgeCardinality cardinality) => cardinality switch {
        EdgeCardinality.ExactlyOne => EdgeMarker.ExactlyOne,
        EdgeCardinality.ZeroOrOne => EdgeMarker.ZeroOrOne,
        EdgeCardinality.ZeroOrMore => EdgeMarker.ZeroOrMore,
        EdgeCardinality.OneOrMore => EdgeMarker.OneOrMore,
        _ => EdgeMarker.None,
    };

    /// <summary>What a package's tab is higher and wider than its title, and its least width (diagram-usecase layout/metrics.ts).</summary>
    private const float TabPad = 10, TabWidthPad = 20, TabMin = 80;

    private static Vector2 TabSize(Box box) => new(MathF.Max(TabMin, box.Text.Size.X + TabWidthPad), box.Text.Size.Y + TabPad);

    /// <summary>
    /// Takes the next box from <paramref name="measured"/>, an earlier layout of the same graph in the same direction, unless its size
    /// follows from the padding or the page's width, which may differ.
    /// </summary>
    private bool TakeBox(PixelGraph? measured, int parent) {
        if (measured?._boxes[_boxes.Count] is not { IsCluster: false } box || (_classDiagram && parent >= 0 && _clusterPadding != measured._clusterPadding))
            return false;
        box.Depth = 0;
        AddBox(box, box.Size);
        return true;
    }

    private void AddBox(Box box, Vector2 size) {
        box.Size = size;
        _boxes.Add(box);
        Graph.AddNode(size.X, size.Y);
    }

    private void Add(GraphLayout.Node node, List<GraphLayout.Node> nodes, bool headerSideRoom, float? stateWrappingWidth, PixelRichLabel? rich) {
        SceneStyle authored = node.Style;
        bool table = node.Shape is ShapeKind.Class or ShapeKind.Entity;
        bool described = node.Shape == ShapeKind.RoundedRectangle && node.HeaderLines > 0;
        bool bold = (table && !_requirement13 && !(_entity13 && node.Shape == ShapeKind.Entity)) || ((authored.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
        if (_classDiagram)
            bold = (authored.Decorate(bold ? LabelDecoration.Bold : LabelDecoration.None) & LabelDecoration.Bold) != 0;
        // The header is the first line, or as many as the layout says (a requirement's kind and name).
        int line = -1;
        for (int lines = Math.Max(1, node.HeaderLines); (table || described) && lines > 0; lines--) {
            line = node.Label.IndexOf('\n', line + 1);
            if (line < 0)
                break;
        }
        bool open = table || node.Shape == ShapeKind.Cluster;
        LabelFont font = _options.Font;
        if (_state13)
            font = ThemeFont;
        // A class namespace's title is class text too, in the theme's fontSize (diagram-class layout/prepare.ts groupViews, 14 px
        // on the default theme), and so is a lollipop's interface.
        else if (((_class13 || _requirement13) && node.Shape == ShapeKind.Class) || (_class13 && (node.Shape == ShapeKind.Cluster || node.Shape == ShapeKind.Text)))
            font = ClassFont;
        // Mermaid 13's actor and use case fonts are fixed (diagram-usecase config actorFontSize 14, usecaseFontSize 12), so
        // they are measured from the theme's base size back to the host's 16 px.
        else if (_usecase13 && PixelShapes.IsActor(node.Shape))
            font = font with { Size = font.Size * (14f / Tokens.FontSize) };
        else if (_usecase13 && node.Shape is PixelShapes.Ellipse or ShapeKind.Rectangle)
            font = font with { Size = font.Size * (12f / Tokens.FontSize) };
        font = node.PixelFont?.Apply(font) ?? font;
        font = authored.Font(font, FontScale);
        bold = node.PixelFont?.Bold ?? bold;
        bool c4Sized = !open && (_c4Spacing.NodeWidth.HasValue || _c4Spacing.NodePadding.HasValue);
        float c4Padding = MathF.Max(4, _c4Spacing.NodePadding ?? (_options.Padding * 2));
        // Mermaid 13 never wraps a class's name or members (diagram-class layout/box.ts `layoutLabel(…, Infinity)`): only a host
        // narrower than the text, or a header over 512 characters, breaks it.
        bool classText = _classDiagram && node.Shape == ShapeKind.Class;
        float wrapWidth = c4Sized ? MathF.Max(font.Size * 4, (_c4Spacing.NodeWidth ?? node.MinPixelWidth) - (c4Padding * 2))
            : classText ? ClassTextBound(line < 0 ? node.Label.Length : line) : _options.WrapWidth;
        if (node.PixelWrapWidth > 0)
            wrapWidth = MathF.Min(wrapWidth, node.PixelWrapWidth);
        // A state's title and description break only where they are written to (diagram-state layout/prepare.ts), or where the host wraps.
        if (described)
            wrapWidth = _options.HasWrapWidth ? wrapWidth : float.PositiveInfinity;
        else if (stateWrappingWidth is float stateWrap)
            wrapWidth = stateWrap;
        if (open)
            wrapWidth = _c4Spacing.WrapOthers is true ? MathF.Max(_options.WrapWidth, _c4Spacing.NodeWidth ?? 216) : float.PositiveInfinity;
        else if (_c4Spacing.WrapElements.HasValue)
            wrapWidth = _c4Spacing.WrapElements.Value ? MathF.Max(font.Size * 4, (_c4Spacing.NodeWidth ?? node.MinPixelWidth) - (c4Padding * 2)) : float.PositiveInfinity;
        // `er.wrappingWidth`, which the ER layout sets only on an entity without attributes (diagram-er layout/name-wrap.ts),
        // and `usecase.wrappingWidth` on actors and use cases, and what a boundary's title has (diagram-usecase layout/sizing.ts wrap, titleWrap).
        if (node.PixelWrapWidth > 0 && ((_entity13 && node.Shape == ShapeKind.Entity && node.Table is null)
            || (_usecase13 && node.Shape is (>= PixelShapes.Actor and <= PixelShapes.ActorIcon) or PixelShapes.Ellipse or ShapeKind.Rectangle or ShapeKind.Cluster))) {
            wrapWidth = node.PixelWrapWidth;
        }

        bool wrapClass = node.PixelWrapWidth > 0 && (node.Shape == ShapeKind.Class || (_classDiagram && node.Shape == ShapeKind.Cluster));
        if (wrapClass)
            wrapWidth = MathF.Min(wrapWidth, node.PixelWrapWidth);
        if (rich is { WrapWidth: > 0 } wrapping)
            wrapWidth = wrapping.WrapWidth;
        if (node.C4Sections is not null && node.PixelWrapWidth > 0)
            wrapWidth = MathF.Min(wrapWidth, node.PixelWrapWidth);
        bool wrapRichClass = _classDiagram && rich?.Header is not null && node.Shape is ShapeKind.Class or ShapeKind.Cluster;
        if (wrapRichClass)
            wrapWidth = MathF.Min(wrapWidth, ClassTextBound(node.Label.Length));
        wrapWidth = ClassWrapWidth(wrapWidth, node.Shape == ShapeKind.Cluster ? _clusterPadding * 2 : _options.Padding * (_class13 ? 2.4f : 2), node.Parent, nodes);
        // Mermaid 13 lays a namespace title out on one line and widens the group to it (diagram-class layout/prepare.ts
        // `groupViews`, core layered `minW`): only a host narrower than the title, or a title over 512 characters (the
        // bound class headers have too), breaks it.
        if (_classDiagram && node.Shape == ShapeKind.Cluster)
            wrapWidth = ClassWrapWidth(node.Label.Length > 512 ? _options.WrapWidth : float.PositiveInfinity, _clusterPadding * 2, node.Parent, nodes);
        C4Label? c4Text = node.C4Sections is null ? null : new C4Label(node.C4Sections, node.Shape == ShapeKind.Cluster, font, wrapWidth, node.PixelFont?.Size, node.PixelFont?.Bold, rich, node.PixelWrapWidth > 0);
        // A state's empty title has no height, a composite's or that of a state with more descriptions (core text/label.ts).
        float? flat = _state13 && (node.Shape == ShapeKind.Cluster ? node.Label.Length == 0 : described && line == 0) ? 0 : null;
        PixelText text = c4Text is not null && (node.Shape != ShapeKind.Cluster || node.PixelWrapWidth > 0) ? c4Text.Name
            : rich?.Header is { } styledHeader ? new PixelText(styledHeader, font, wrapWidth, bold && rich?.OwnWeight != true, flat, breakLongWords: wrapRichClass)
            : new PixelText(line < 0 ? node.Label.AsMemory() : node.Label.AsMemory(0, line), font, wrapWidth, bold, flat, breakLongWords: wrapClass, breakAtCommas: wrapClass);
        PixelText? description = node.C4Sections is not null ? null : rich?.Body is { } body ? new PixelText(body, font, wrapWidth, bold) : described && line >= 0
            ? new PixelText(node.Label.AsMemory(line + 1), font, wrapWidth, bold) : null;
        SceneStyle style = WithFontWeight(_c4Grid && node.Shape == ShapeKind.Cluster ? authored : (_options.Theme?.Style(node.Shape) ?? default).Merge(authored), node.PixelFont);
        // State, class, requirement and ER boxes and their groups are outlined in the theme's gradient; a palette slot is in the node's style.
        if (_options.Theme?.Gradient is not null && authored.Stroke.IsDefault && (_state13 || ((!_options.Theme.ReduxColorSlots || node.Shape == ShapeKind.Cluster) && (_class13 || _requirement13 || _entityLines13))))
            style = style with { Stroke = TextColor.GradientOutline };
        var box = new Box {
            Node = node,
            Shape = node.Shape,
            SharedStyle = Share(style),
            Text = text,
            Description = description,
            DescriptionGap = description is null ? 0 : StatePad(8),
            C4Text = c4Text,
            IconSize = PixelIcons.Size(node.IconGlyph, node.IconFace, font),
            IconText = rich?.IconText is { IsEmpty: false } reference ? PixelIcons.Text(reference, _options.Font) : null,
            FillsFrame = node.Embedded?.FillsFrame == true && authored.Fill.IsDefault,
            OwnFill = OwnFill(authored.Fill),
            OwnColor = !authored.Color.IsDefault
        };
        if (node.Embedded is { } embedded && EmbeddedPicture.TryCreate(embedded.Host, embedded.Block, _options, node.Label.Length > 0 ? text : null, out EmbeddedPicture? picture)) {
            box.Picture = picture;
            AddBox(box, picture.Size);
            return;
        }
        switch (node.Shape) {
            case ShapeKind.Cluster: {
                // `groupTitlePosition` (class, ER and state): a titled frame's place, bottom-center where `auto` was crossed at every top place.
                if (node.Label.Length > 0 && node.C4Sections is null && !box.Tab && box.Picture is null)
                    box.TitlePlace = _lowTitles?.Contains(_boxes.Count) == true ? GroupTitlePlace.BottomCenter : _options.GroupTitlePlace;
                _boxes.Add(box);
                float headerPadding = node.C4Sections is not null ? ClusterPadding * 2 : _clusterPadding * (_usecase13 || _class13 ? 1 : 2);
                // A package's title stands in a tab on top of its frame, 10 higher than the title (diagram-usecase layout/metrics.ts tabPad).
                float top = node.Label.Length == 0 ? _clusterPadding : box.LabelSize.Y + headerPadding + (box.Tab ? TabPad : 0);
                float side = ClusterSide(node.Label.Length > 0);
                // Mermaid 13's ER frame: the group padding, 20, on every side, and on the title's side the 16 px title band and the
                // title instead (shared/src/layout/graph.ts groupPadding, core/src/layout/units.ts groupPad and titlePad,
                // core/src/layout/layered/index.ts titleBand).
                float bottom = _clusterPadding;
                if (_state13) {
                    // Half of the title padding above the title and a quarter below it, then the group padding round the content;
                    // concurrent regions tile the body and bring their own (diagram-state layout/prepare.ts groupPadding).
                    side = bottom = TilesRegions(_boxes.Count - 1, nodes) ? 0 : StateRoom(StateGroupPad);
                    top = node.Label.Length == 0 ? StateRoom(StateGroupPad) : StateRoom(StateTitlePad * 0.75f) + box.Text.Size.Y + side;
                }
                else if (_entityLines13 && node.C4Sections is null) {
                    side = bottom = ErGroupPad * _paddingScale;
                    top = node.Label.Length == 0 ? side : (ErTitlePad * _paddingScale) + box.Text.Size.Y;
                }
                // A title at the bottom has its band below the content and no rule above the content (core title-room.ts).
                if (GraphTitles.IsLow(box.TitlePlace)) {
                    Graph.AddCluster(new Insets(side, bottom, side, top), box.LabelSize.X + (side * 2), node.Direction is { } low ? Parse(low) : null);
                    return;
                }
                // A line to the cluster's own content starts at the foot of the title (the header's rule in Mermaid 13's look).
                float header = node.Label.Length == 0 ? 0 : _state13 ? top - side : _entityLines13 && node.C4Sections is null ? top - (ErTitlePad * _paddingScale / 2) : ((box.Text.Size.Y + (_clusterPadding / 2)) / 2) + (box.LabelSize.Y / 2) + (_clusterPadding / 2);
                // A title beside a line through the header may stand in the frame's side padding, which is wide in c4-beta.
                float titled = (box.Tab ? TabSize(box).X : box.LabelSize.X) + (side * 2);
                if (headerSideRoom && !_classDiagram)
                    titled = MathF.Max(titled, (box.LabelSize.X + (node.C4Sections is not null ? MathF.Min(side, ClusterPadding) : side)) * 2);
                int added = Graph.AddCluster(new Insets(side, top, side, bottom), titled, node.Direction is { } direction ? Parse(direction) : null, header: header,
                    // Only a state has a rule below its title; in any other frame a line beside the title reaches the frame.
                    title: _state13 || box.Tab ? default : (box.LabelSize.X, box.TitlePlace switch { GroupTitlePlace.TopLeft => -1, GroupTitlePlace.TopRight => 1, _ => 0 }));
                Graph.SetTitle(added, box.Tab ? 0 : box.Text.Size.X);
                return;
            }
            case ShapeKind.InitialState or ShapeKind.FinalState:
                AddBox(box, new(Marker));
                return;
            case ShapeKind.Decision when _state13 && node.Label.Length == 0:
                AddBox(box, new(Choice));
                return;
            case ShapeKind.ForkState or ShapeKind.JoinState: {
                FlowDirection flow = _direction;
                for (int up = node.Parent; up >= 0; up = nodes[up].Parent) {
                    if (nodes[up].Direction is { } own) {
                        flow = Parse(own);
                        break;
                    }
                }
                AddBox(box, flow is FlowDirection.Down or FlowDirection.Up ? new(BarLength, BarWidth) : new(BarWidth, BarLength));
                return;
            }
            case ShapeKind.Entity when _usecase13:
                AddJsonTable(box, node.Table ?? [], node.MinPixelWidth);
                return;
            case ShapeKind.Class or ShapeKind.Entity:
                if (node.Table is { } rows) {
                    Compartments(box, rows, rich?.TableCells);
                }
                else if (line >= 0) {
                    Compartments(box, node.Label.AsSpan((line + 1)..), node.Shape == ShapeKind.Class && (node.HeaderLines <= 1 || _classDiagram), wrapClass ? wrapWidth : float.PositiveInfinity, rich?.TableRowDecorations, _requirement13 || _classDiagram ? rich?.TableCells : null);
                }
                else if (node.Shape == ShapeKind.Class && ((_class13 && node.HideEmptyMembers is not true) || node.HideEmptyMembers is false)) {
                    box.Sections.Add([]);
                    box.Sections.Add([]);
                }
                // `class.hideEmptyMembersBox` leaves out every empty compartment, attributes, methods or both (diagram-class layout/box.ts).
                if (node.HideEmptyMembers is true)
                    box.Sections.RemoveAll(static section => section.Count == 0);
                // Without a width of the author's, only an entity without attributes has a least width (diagram-er layout/prepare.ts entityView).
                AddBox(box, Vector2.Max(TableSize(box, node.MinPixelWidth > 0 ? node.MinPixelWidth : _entity13 && box.Sections.Count > 0 ? 0 : 100), new(node.MinPixelWidth, node.MinPixelHeight)));
                return;
            default:
                if (_state13 && node.Shape == ShapeKind.RoundedRectangle) {
                    float scale = _options.Font.Size / 16;
                    // A label without text has no height, as in a flowchart (core text/label.ts).
                    Vector2 label = node.Label.Length == 0 && box.LabelSize.X == 0 ? Vector2.Zero : box.LabelSize;
                    AddBox(box, Vector2.Max(label + new Vector2(16 * scale), new Vector2(node.MinPixelWidth > 0 ? node.MinPixelWidth : 136 * scale, 0)));
                    return;
                }
                if (c4Sized || _c4Spacing.CompactElements) {
                    float minimumWidth = _c4Spacing.NodeWidth ?? node.MinPixelWidth;
                    AddBox(box, PixelShapes.C4Size(node.Shape, box.LabelSize, c4Padding, minimumWidth, _c4Spacing.NodePadding.HasValue || _c4Spacing.NodeWidth.HasValue ? 0 : node.MinPixelHeight, node.Shape == PixelShapes.C4Queue ? C4QueuePadding(c4Padding * 2) : C4CylinderPadding(c4Padding * 2)));
                    return;
                }
                if (PixelShapes.ArcFrame(node.Shape, box.LabelSize, _options.Padding) is { } frame) {
                    if (box.IconText is not null)
                        frame = PixelIcons.AddTextSlot(frame);
                    box.ArcFrame = frame;
                    AddBox(box, PixelShapes.ArcSize(node.Shape, frame));
                    return;
                }
                Vector2 boxSize = PixelShapes.Size(node.Shape, box.LabelSize, _options.Padding, Tokens);
                // A use case's oval is its label block with a 20 px inset each side (diagram-usecase layout/metrics.ts `ellipse.inset`).
                if (_usecase13 && node.Shape == PixelShapes.Ellipse)
                    boxSize = box.LabelSize + new Vector2(40);
                // A `[rect]` use case has the px profile's node padding, 16 across and 12 down (core layout/units.ts nodePad).
                else if (_usecase13 && node.Shape == ShapeKind.Rectangle)
                    boxSize = box.LabelSize + new Vector2(32, 24);
                // The interface of a lollipop is its name with a label's room round it (diagram-class layout/prepare.ts, core layout/units.ts labelPatch).
                else if (_class13 && node.Shape == ShapeKind.Text)
                    boxSize = box.LabelSize + new Vector2(16, 8);
                if (_usecase13) {
                    if (node.Label.Length == 0 && node.HeaderLines == 0)
                        boxSize.Y -= box.LabelSize.Y;
                    // A stereotype over an actor's or a business use case's name is a label of its own, 2 px over it.
                    else if (node.HeaderLines > 0 && (node.Slash || PixelShapes.IsActor(node.Shape)))
                        boxSize.Y += 2;
                }
                if (node.C4Sections is not null && node.Shape == PixelShapes.C4Box)
                    boxSize.Y += _options.Padding * 2;
                else if (node.C4Sections is not null && node.Shape == PixelShapes.Mermaid13Cylinder)
                    boxSize = PixelShapes.C4Size(node.Shape, box.LabelSize, _options.Padding * 2, node.MinPixelWidth, 0, C4CylinderPadding(_options.Padding * 4));
                else if (node.C4Sections is not null && node.Shape == PixelShapes.C4Queue)
                    boxSize = PixelShapes.C4Size(node.Shape, box.LabelSize, _options.Padding * 2, node.MinPixelWidth, 0, C4QueuePadding(_options.Padding * 4));
                // A person's text has the same room, below the part of the body its head covers (shared shapes/kit.ts `personSize`).
                else if (node.C4Sections is not null && node.Shape == PixelShapes.C4Person)
                    boxSize.Y = MathF.Max(PixelShapes.C4PersonFloor(boxSize.X), (2 * PixelShapes.C4PersonHead(boxSize.X)) + box.LabelSize.Y + (_options.Padding * 4));
                if (box.IconText is not null)
                    boxSize = PixelIcons.AddTextSlot(boxSize, PixelIcons.Round(node.Shape));
                AddBox(box, Vector2.Max(boxSize, new Vector2(node.MinPixelWidth, node.MinPixelHeight)));
                return;
        }
    }

    /// <summary>
    /// Rows given cell by cell (an entity's type, name, keys and comment). A column empty in every row takes no room, as in
    /// Mermaid 13's er table; a cell with styled runs is measured run by run.
    /// </summary>
    private void Compartments(Box box, List<string[]> rows, IReadOnlyList<List<PixelTextRun>?[]?>? cells = null) {
        int widest = 0;
        foreach (string[] row in rows)
            widest = Math.Max(widest, row.Length);
        box.Columns = new float[widest];
        box.Sections.Add(rows);
        bool bold = ((box.Style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
        for (int index = 0; index < rows.Count; index++) {
            string[] row = rows[index];
            if (cells is not null && index < cells.Count && cells[index] is { } styled && Spells(styled, row))
                box.StyleCells(row, styled);
            for (int i = 0; i < row.Length; i++)
                box.Columns[i] = MathF.Max(box.Columns[i], CellWidth(box, row, i, bold, box.Shape == ShapeKind.Class));
        }
    }

    /// <summary>A class has attributes, then operations (the lines with parentheses); an entity has type, name and the rest in columns.</summary>
    private void Compartments(Box box, ReadOnlySpan<char> body, bool operations, float wrapWidth = float.PositiveInfinity, IReadOnlyList<LabelDecoration>? decorations = null, IReadOnlyList<List<PixelTextRun>?[]?>? cells = null) {
        var first = new List<string[]>();
        var second = new List<string[]>();
        bool bold = ((box.Style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
        int rowIndex = 0;
        foreach (Range range in body.Split('\n')) {
            ReadOnlySpan<char> row = body[range];
            LabelDecoration decoration = decorations is not null && rowIndex < decorations.Count ? decorations[rowIndex] : LabelDecoration.None;
            rowIndex++;
            if (box.Shape == ShapeKind.Entity) {
                first.Add(SplitColumns(row));
            }
            else {
                // The words behind a member in a comparison are in brackets too.
                bool operation = (decoration & MemberNote.Changed) != 0 ? (decoration & MemberNote.Operation) != 0 : row.IndexOf('(') >= 0;
                List<string[]> section = operations && operation ? second : first;
                string text = row.ToString();
                bool rowBold = bold || (decoration & LabelDecoration.Bold) != 0;
                float rowWrap = MathF.Min(wrapWidth, ClassTextBound(text.Length));
                if (float.IsFinite(rowWrap) && Measure(box, text, rowBold, true) > rowWrap) {
                    var wrapped = new PixelText(text.AsMemory(), RowFont(box, true), rowWrap, rowBold, breakLongWords: true, breakAtCommas: true);
                    foreach ((string Text, float Width) line in wrapped.Lines) {
                        string[] columns = [line.Text];
                        section.Add(columns);
                        box.DecorateRow(columns, decoration);
                    }
                }
                else {
                    string[] columns = [text];
                    section.Add(columns);
                    box.DecorateRow(columns, decoration);
                    // A requirement's row whose markdown styles words in it: the runs, where they spell the row.
                    if (cells is not null && rowIndex <= cells.Count && cells[rowIndex - 1] is { } styled && Spells(styled, columns))
                        box.StyleCells(columns, styled);
                }
            }
        }
        box.Columns = new float[box.Shape == ShapeKind.Entity ? 3 : 1];
        // A class that has only operations still shows where its attributes would be, as Mermaid does.
        box.Sections.Add(first);
        if (second.Count > 0 || (_class13 && operations))
            box.Sections.Add(second);
        foreach (List<string[]> section in box.Sections) {
            foreach (string[] row in section) {
                for (int i = 0; i < row.Length; i++)
                    box.Columns[i] = MathF.Max(box.Columns[i], CellWidth(box, row, i, bold || (box.RowDecoration(row) & LabelDecoration.Bold) != 0, box.Shape == ShapeKind.Class));
            }
        }
    }

    /// <summary>Whether each styled cell's runs spell exactly the text of its column.</summary>
    private static bool Spells(List<PixelTextRun>?[] cells, string[] columns) {
        for (int i = 0; i < cells.Length; i++) {
            if (cells[i] is not { } runs)
                continue;
            if (i >= columns.Length)
                return false;
            int at = 0;
            foreach (PixelTextRun run in runs) {
                if (at + run.Text.Length > columns[i].Length || string.CompareOrdinal(columns[i], at, run.Text, 0, run.Text.Length) != 0)
                    return false;
                at += run.Text.Length;
            }
            if (at != columns[i].Length)
                return false;
        }
        return true;
    }

    /// <summary>The drawn width of one table cell, run by run when it is styled.</summary>
    private float CellWidth(Box box, string[] row, int column, bool bold, bool classText = false) {
        if (row[column].Contains('\n'))
            return BrokenCell(box, row, column, bold).Size.X;
        if (box.CellRuns(row, column) is not { } runs)
            return Measure(box, row[column], bold, classText);
        if (_requirement13 || HasOwnFont(runs))
            return new PixelText([new PixelTextLine(runs)], RowFont(box, _requirement13 || classText), float.PositiveInfinity, bold).Size.X;
        float width = 0;
        foreach (PixelTextRun run in runs)
            width += RowFont(box, classText).Measure(run.Text, bold ? run.Decoration | LabelDecoration.Bold : run.Decoration);
        return width;
    }

    /// <summary>One table cell from <paramref name="x"/>: its runs one after another, each with its own weight and style.</summary>
    private void Cell(PixelSceneBuilder scene, Box box, string[] row, int column, float x, float y, int color, LabelDecoration decoration, bool classText = false) {
        if (row[column].Contains('\n')) {
            // Mermaid 13 centres the lines on each other.
            PixelText broken = BrokenCell(box, row, column, (decoration & LabelDecoration.Bold) != 0);
            broken.Draw(scene, new(x + (broken.Size.X / 2), y), color, decoration);
            return;
        }
        if (box.CellRuns(row, column) is not { } runs) {
            Label(scene, row[column], x, y, RowFont(box, classText).Measure(row[column], decoration), color, decoration, RowFont(box, classText));
            return;
        }
        if (HasOwnFont(runs)) {
            var text = new PixelText([new PixelTextLine(runs)], RowFont(box, classText), float.PositiveInfinity, (decoration & LabelDecoration.Bold) != 0);
            text.Draw(scene, new(x + (text.Size.X / 2), y), color, decoration, leftAligned: true);
            return;
        }
        foreach (PixelTextRun run in runs) {
            LabelDecoration own = decoration | run.Decoration;
            float width = RowFont(box, classText).Measure(run.Text, own);
            Label(scene, run.Text, x, y, width, color, own, RowFont(box, classText), run.Link);
            x += width;
        }
    }

    /// <summary>The text of a cell with more than one line, which only an entity attribute's comment has.</summary>
    private PixelText BrokenCell(Box box, string[] row, int column, bool bold) {
        LabelFont font = RowFont(box);
        if (box.CellRuns(row, column) is not { } runs)
            return new PixelText(row[column].AsMemory(), font, float.PositiveInfinity, bold);
        var lines = new List<PixelTextLine>();
        for (int start = 0; start <= runs.Count;) {
            int end = runs.FindIndex(start, static run => run.Text is "\n") is var at and >= 0 ? at : runs.Count;
            lines.Add(new(runs[start..end]));
            start = end + 1;
        }
        return new PixelText(lines, font, float.PositiveInfinity, bold);
    }

    /// <summary>The height of an entity's attribute row: that of its cell with the most lines (diagram-er layout/prepare.ts).</summary>
    private float EntityRowHeight(Box box, string[] row) {
        int lines = 1;
        foreach (string cell in row)
            lines = Math.Max(lines, cell.AsSpan().Count('\n') + 1);
        return (lines * RowFont(box).LineHeight) + (_options.Padding * 2);
    }

    /// <summary>Whether a cell has a run in another font than the rest: one above or below its line, which is smaller, or code.</summary>
    private static bool HasOwnFont(List<PixelTextRun> runs) {
        foreach (PixelTextRun run in runs) {
            if (run.Script != PixelTextScript.None || run.Monospace)
                return true;
        }

        return false;
    }

    private static string[] SplitColumns(ReadOnlySpan<char> row) {
        Span<Range> ranges = stackalloc Range[3];
        int count = 0, at = 0;
        while (at < row.Length) {
            while (at < row.Length && char.IsWhiteSpace(row[at]))
                at++;
            if (at == row.Length)
                break;
            int start = at;
            if (count == 2) {
                int end = row.TrimEnd().Length;
                ranges[count++] = new Range(start, end);
                break;
            }

            while (at < row.Length && !char.IsWhiteSpace(row[at]))
                at++;
            ranges[count++] = new Range(start, at);
        }

        if (count == 0)
            return [];
        string[] columns = new string[count];
        for (int i = 0; i < count; i++)
            columns[i] = row[ranges[i]].ToString();
        return columns;
    }

    private LabelFont ClassFont => _requirement13 || _class13 ? ThemeFont : _options.Font;
    // A C4 cylinder's padding over and under its text, in all: `cylinderPaddingY`, 24 px, and in the classic themes a box's.
    private Vector2 C4CylinderPadding(float box) => new(Tokens.CylinderPaddingX is { PerPadding: 0 } across ? across.Of(0, _options.Padding) : box,
        Tokens.CylinderPaddingY is { PerPadding: 0 } down ? down.Of(0, _options.Padding) : box);

    /// <summary>The queue halves the token, and doubles the padding of the classic themes first.</summary>
    private Vector2 C4QueuePadding(float box) => C4CylinderPadding(box * 2);

    /// <summary>The theme's tokens: the classic family's without a theme.</summary>
    private ThemeTokens Tokens => _options.Theme?.Tokens ?? ThemeTokens.Classic;
    /// <summary>Whether boxes cast the theme's drop shadow (<see cref="DiagramTheme.CastsShadow"/>).</summary>
    private bool CastsShadow => _options.Theme?.CastsShadow ?? Tokens.DropShadow;
    /// <summary>The host font at the theme's <c>fontSize</c> (<see cref="ThemeTokens.FontSize"/>), which Mermaid 13 measures these labels in.</summary>
    private LabelFont ThemeFont => Tokens.FontSize == 16 ? _options.Font : _options.Font with { Size = _options.Font.Size * Tokens.FontSize / 16 };
    /// <summary>An edge's width in pixels: the theme's <c>strokeWidth</c>, requirement's <c>relationStrokeWidth</c>, and C4's 1.</summary>
    private float LinePixels => _c4Style13 ? 1 : _requirement13 && Tokens.RelationStrokeWidth is { } relation ? relation : Tokens.StrokeWidth;

    /// <summary>How far a line's mark reaches from its box, as <see cref="PixelEdges"/> draws it.</summary>
    private float Reach(EdgeMarker marker) => marker switch {
        EdgeMarker.None => 0,
        EdgeMarker.ExactlyOne => 15,
        EdgeMarker.ZeroOrOne => 27,
        EdgeMarker.OneOrMore => 24,
        // The circle's far side, no more than 80 px out: a theme may set an offset of up to 1,000.
        EdgeMarker.ZeroOrMore => Math.Clamp(Tokens.ErZeroOrMoreCircleOffset + 6, 18, 80),
        EdgeMarker.Triangle or EdgeMarker.Diamond or EdgeMarker.HollowDiamond => 18,
        _ => 12,
    };

    /// <summary>Where a line's heads are for <see cref="LayeredGraph.HeadRoom"/>: 1 at its end, 2 at its start, 3 at both, 0 at neither.</summary>
    private static byte Heads(EdgeMarker from, EdgeMarker to) => (from != EdgeMarker.None, to != EdgeMarker.None) switch {
        (false, true) => 1,
        (true, false) => 2,
        (true, true) => 3,
        _ => 0,
    };

    /// <summary>A requirement chevron's scale: the theme's up to 2, and 1 for 0 (diagram-requirement layout/metrics.ts <c>markerGeometry</c>).</summary>
    private static float RequirementArrowScale(ThemeTokens tokens) => tokens.RelationArrowScale > 0 ? MathF.Min(tokens.RelationArrowScale, 2) : 1;

    /// <summary>
    /// The room a requirement marker takes out from its box (diagram-requirement layout/metrics.ts <c>markerRoom</c>): the
    /// longer of the chevron, 20 by 20 at the theme's scale with its butt-capped stroke, and the <c>contains</c> circle, 10
    /// out with radius 9 and half its stroke, rounded up. 21 in the classic family, 20 in the others.
    /// </summary>
    private static float RequirementMarkerRoom(ThemeTokens tokens) {
        float stroke = MathF.Min(tokens.RelationStrokeWidth ?? tokens.StrokeWidth, PixelEdges.RequirementMarkerWidth);
        float scale = RequirementArrowScale(tokens);
        float chevron = (20 * scale) + (stroke * scale / 2 * (10 * scale) / MathF.Sqrt((20 * scale * 20 * scale) + (10 * scale * 10 * scale)));
        float circle = 10 + 9 + (stroke / 2);
        return MathF.Ceiling(MathF.Round(MathF.Max(chevron, circle) * 1e4f) / 1e4f);
    }

    /// <summary>The room it takes across its line (<c>markerRoom</c>): the wider of the chevron with its stroke and the circle, rounded up.</summary>
    private static float RequirementMarkerWidth(ThemeTokens tokens) {
        float stroke = MathF.Min(tokens.RelationStrokeWidth ?? tokens.StrokeWidth, PixelEdges.RequirementMarkerWidth), scale = RequirementArrowScale(tokens);
        float chevron = (20 * scale) + (stroke * scale * 20 / MathF.Sqrt(500));
        return MathF.Ceiling(MathF.Round(MathF.Max(chevron, 18 + stroke) * 1e4f) / 1e4f);
    }

    private float Measure(Box box, string text, bool bold, bool classText = false) => RowFont(box, classText).Measure(text, bold);

    /// <summary>The font of a box's rows: its header's, at the <c>font-size</c> of the box's style.</summary>
    private LabelFont RowFont(Box box, bool classText = false) => box.Style.Font(classText ? ClassFont : _options.Font, FontScale);
    /// <summary>
    /// An authored pixel at the host's font: its 16 px are Mermaid's, and an entity or use case diagram's font is already at the
    /// theme's <c>fontSize</c>.
    /// </summary>
    private float FontScale => _options.Font.Size / (_entity13 || _usecase13 ? Tokens.FontSize : 16);

    /// <summary>Class text is not wrapped, except text over 512 characters, which breaks at the shared wrap width.</summary>
    private float ClassTextBound(int length) => length > 512 && !_requirement13 ? _options.WrapWidth : float.PositiveInfinity;

    private float ClassWrapWidth(float desired, float padding, int parent, IReadOnlyList<GraphLayout.Node> nodes) {
        if (!_classDiagram || _options.Width is not float available)
            return desired;
        float inner = available - (_options.Margin * 2) - padding;
        for (int ancestor = parent; ancestor >= 0; ancestor = nodes[ancestor].Parent)
            inner -= _clusterPadding * 2;
        // Preserve a readable glyph budget when padding or deep containment cannot fit the host.
        return MathF.Min(desired, MathF.Max(_options.Font.Size * 2, inner));
    }

    /// <summary>
    /// Where the words of a <c>c4-beta</c> relation wrap: at 160 where the source asks for wrapping, else on one line
    /// (diagram-c4/src/beta/prepare.ts <c>measureEdge</c>). A host's own wrap width and the room it gives hold too.
    /// </summary>
    private float C4BetaRelationWrap() {
        float wrap = _c4Spacing.WrapOthers is true ? 160 : float.PositiveInfinity;
        if (_c4Spacing.WrapOthers is not false && _options.HasWrapWidth)
            wrap = MathF.Min(wrap, _options.WrapWidth);
        return _c4Spacing.WrapOthers is null && _options.Width is float available
            ? MathF.Min(wrap, MathF.Max(200, available - (_options.Margin * 2) - (LabelPadding * 2))) : wrap;
    }

    private float ClassPadding => _options.Padding * 1.2f;
    private float ClassSectionHeight(Box box, int index) {
        int count = box.Sections[index].Count;
        bool none = true;
        foreach (List<string[]> section in box.Sections)
            none &= section.Count == 0;
        if (count == 0)
            return ClassPadding * (none ? 1.5f : 2);
        // Padding above and below the rows, also under an empty attributes compartment (diagram-class layout/box.ts, D822).
        return (ClassPadding * 2) + (count * RowFont(box, true).LineHeight) + ((count - 1) * 3);
    }

    private float TablePadding(Box box) => _class13 && box.Shape == ShapeKind.Class ? ClassPadding * 2 : _options.Padding;

    private float EntityColumnWidth(Box box, int column, float available) {
        if (box.Columns[column] <= 0)
            return 0;
        int count = 0;
        float total = 0;
        foreach (float width in box.Columns) {
            if (width > 0) {
                count++;
                total += width + (_options.Padding * 2);
            }
        }
        return box.Columns[column] + (_options.Padding * 2) + (MathF.Max(0, available - total) / count);
    }

    private Vector2 TableSize(Box box, float entityMinimumWidth = 100) {
        if (_requirement13 && box.Shape == ShapeKind.Class) {
            float header = box.Text.IsStyled ? box.Text.Size.X : 0;
            for (int i = 0; i < box.Text.Lines.Count && !box.Text.IsStyled; i++)
                header = MathF.Max(header, Measure(box, box.Text.Lines[i].Text, i == 1, true));
            float requirementBody = box.Columns.Length == 0 ? 0 : Folds.Max(box.Columns);
            int rows = 0;
            foreach (List<string[]> section in box.Sections)
                rows = checked(rows + section.Count);
            return new(MathF.Max(header, requirementBody) + 20, box.Text.Size.Y + 20 + (rows > 0 ? (rows * RowFont(box, true).LineHeight) + 20 : 0));
        }
        if (_class13 && box.Shape == ShapeKind.Class) {
            float classBody = box.Columns.Length == 0 ? 0 : Folds.Max(box.Columns);
            float classHeight = box.Text.Size.Y + (ClassPadding * 2);
            for (int i = 0; i < box.Sections.Count; i++)
                classHeight += ClassSectionHeight(box, i);
            return new(MathF.Max(box.Text.Size.X, classBody) + (ClassPadding * 2), classHeight);
        }
        if (_entity13 && box.Shape == ShapeKind.Entity) {
            float columns = 0;
            foreach (float column in box.Columns) {
                if (column > 0)
                    columns += column + (_options.Padding * 2);
            }
            float rows = 0;
            foreach (List<string[]> section in box.Sections) {
                foreach (string[] row in section)
                    rows += EntityRowHeight(box, row);
            }

            return new(MathF.Max(entityMinimumWidth, MathF.Max(box.Text.Size.X + (_options.Padding * 2), columns)), box.Text.Size.Y + (_options.Padding * 2) + rows);
        }
        float padding = TablePadding(box), body = 0, height = box.Text.Size.Y + padding;
        foreach (float column in box.Columns)
            body += column > 0 ? column + (body > 0 ? ColumnGap : 0) : 0;
        foreach (List<string[]> section in box.Sections)
            height += (section.Count * RowFont(box).LineHeight) + padding;
        if (box.Sections.Count == 0)
            height += padding;
        return new(MathF.Max(box.Text.Size.X, body) + (_options.Padding * 2), height);
    }
}
