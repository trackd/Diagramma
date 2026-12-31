using System.Numerics;

namespace Diagramma.Layout.Pixels.Drawing;

// Recording the arranged graph as drawing commands.
internal sealed partial class PixelGraph : IBoxPainter {
    internal void OffsetLabel(int edge, Vector2 offset) {
        Graph.OffsetLabel(edge, offset);
        _authoredLabelOffsets = true;
    }

    /// <summary>What the stages of <see cref="Draw"/> hand on: the frame, the shift into it, and the edges' labels and ends.</summary>
    [ThreadStatic] private static TrialScratch? t_trial;
    [ThreadStatic] private static EndObstacles? t_ends;

    /// <summary>Scratch for the trial drawing that places stepped end labels: it records no hit areas.</summary>
    private sealed class TrialScratch {
        internal readonly PixelSceneBuilder Scene = new() { RecordsAreas = false };
        internal readonly PixelEdges Painter = new();
        internal readonly List<Vector2> Route = [];
        internal readonly List<(string Text, Vector2 Center, int Color)> Ends = [];
        internal readonly GraphLabels Labels = new();
        internal readonly Dictionary<int, PixelText> EndBlocks = [];
        /// <summary>The boxes' outlines in the trial, by box; the drawing that follows gives each box its own.</summary>
        internal readonly List<Vector2[]> Outlines = [];
    }

    private struct DrawState {
        internal PixelSceneBuilder Scene;
        internal bool Keep;
        internal PixelText? Title;
        internal float MarginX, MarginY, Width, Height;
        /// <summary>Where the title's centre is across the drawing, and its top.</summary>
        internal float TitleCenter, TitleTop;
        internal Vector2 Shift;
        internal int Deepest;
        internal PixelEdges Painter;
        internal List<Vector2> Route;
        internal List<(string Text, Vector2 Center, int Color)> Ends;
        internal Dictionary<int, PixelText>? EndBlocks;
        internal GraphLabels Labels;
        /// <summary>A trial drawing that finds where the end labels go before the frame is known: nothing keeps them inside.</summary>
        internal bool Unbounded;
    }

    /// <summary>Whether edge labels take Mermaid 13's rounded frame.</summary>
    private bool FramedLabels => _entity13 || _c4Style13 || _class13 || _usecase13 || _requirement13 || _state13;

    /// <summary>Records the drawing and returns its size.</summary>
    internal Vector2 Draw(PixelSceneBuilder scene, string? caption, bool keep = false, IReadOnlyList<PixelTextLine>? captionRuns = null, int? captionColor = null, bool useEdgeLabelFill = false, float captionWrapWidth = float.PositiveInfinity) {
        CompassWork.t_straight = Graph.StraightRoutes;
        var state = new DrawState { Scene = scene, Keep = keep };
        Frame(ref state, caption, captionRuns, captionWrapWidth);
        IndexRoutes();
        PlaceBoxes(ref state);
        Reserve(scene);
        // A box's part has its index.
        foreach (Box box in _boxes) {
            string label = box.Label.Length > 0 ? box.Label : box.Shape switch { ShapeKind.InitialState => "start", ShapeKind.FinalState => "end", _ => string.Empty };
            scene.Part(box.IsNote ? ScenePartKind.Note : box.IsCluster ? ScenePartKind.Group : ScenePartKind.Node, box.Id, label, box.Target, sourceSpan: box.SourceSpan, ast: box.Ast);
        }
        GraphDrawing.Clusters(scene, _boxes, state.Deepest, state.Shift, this);
        if (_usecaseDiagram || AvoidHeaderEdges)
            PlaceUsecaseHeaders(state.Shift);
        DropRoutes();
        _hiddenByLabels = OpaqueBackings(useEdgeLabelFill);
        DrawEdges(ref state);
        GraphDrawing.Nodes(scene, _boxes, state.Shift, this, state.Labels);
        // Boxes behind text, so edges do not run through it, then all text.
        DrawLabelBackings(scene, state.Shift, useEdgeLabelFill);
        DrawTexts(in state, captionColor);
        return new Vector2(state.Width, state.Height);
    }

    /// <summary>
    /// Room in the builder for about what this drawing records: a box's outline, fill, label and its shadow's points, an
    /// edge's line, ends and label, so a large graph does not grow the builder's arrays step by step.
    /// </summary>
    private void Reserve(PixelSceneBuilder scene) {
        int points = 0, commands = 4, labels = 0;
        foreach (Box box in _boxes) {
            if (!box.IsCluster && !box.IsNote && box.LazyOutline is null)
                points += box.Outline.Length;
            // A state's composite is its frame, title band, rule and title, a class has two rules, a node its shadow, shape, outline and text.
            commands += _class13 || (_state13 && box.IsCluster) ? 6 : 4;
            labels++;
        }
        for (int e = 0; e < _lines.Count; e++) {
            bool labeled = _lines[e].Text is not null;
            // An edge's curve has about three points a bend, and its ends a few more; a state's rounded curve about four, its
            // arrowhead three, and its label's frame about fifty where it has one.
            if (!Graph.Edges[e].Skipped)
                points += _state13 ? (Graph.Route(e).Length * 4) + (labeled ? 52 : 4) : (Graph.Route(e).Length * 3) + 16;
            commands += !_state13 ? 4 : labeled ? 6 : 2;
            labels += _state13 && !labeled ? 0 : 1;
        }
        scene.Reserve(commands, points, labels);
        scene.ReserveParts(_boxes.Count + _lines.Count);
        scene.ReserveAreas(_boxes.Count + _lines.Count);
    }

    /// <summary>
    /// Shapes <see cref="PixelShapes.Draw"/> draws as rectangles and ellipses, with no points; their shadows keep their shape
    /// (<c>GraphDrawing.DropShadow</c> with <see cref="Box.LazyOutline"/>), so their
    /// outlines are worked out only where an edge or a hit test needs them.
    /// </summary>
    private static bool DrawnWithoutPoints(ShapeKind kind) => kind is ShapeKind.Rectangle or ShapeKind.RoundedRectangle or ShapeKind.Stadium
        or ShapeKind.Circle or ShapeKind.InitialState or ShapeKind.FinalState or ShapeKind.Class or ShapeKind.Entity;

    void IBoxPainter.PaintBox(PixelSceneBuilder scene, int index, Vector2 shift) {
        (int Commands, int Labels) start = scene.Recorded;
        if (_boxes[index].IsCluster)
            DrawCluster(scene, index, shift);
        else
            DrawNode(scene, index, shift);
        scene.Fade(start, _boxes[index].Style);
    }

    /// <summary>From the top of the drawing up to the baseline of a title in the root's font (Mermaid 13's <c>titleTopMargin</c>).</summary>
    private const float RootTitleMargin = 25;

    /// <summary>ER, requirement, class, use case, state and C4 titles have the root's weight (diagram-er, -requirement, -class, -state render.ts *TitleText, diagram-c4 layout.ts).</summary>
    private bool PlainTitle => _entity13 || _requirement13 || _class13 || _usecase13 || _state13 || _c4Spacing.TitleRow > 0;

    /// <summary>The title, and the drawing's size with room for the labels that may stand outside the layout.</summary>
    private void Frame(ref DrawState state, string? caption, IReadOnlyList<PixelTextLine>? captionRuns, float captionWrapWidth) {
        float titleWrap = _c4Spacing.WrapTitle is false ? float.PositiveInfinity : captionWrapWidth;
        bool splitTitleWords = float.IsFinite(titleWrap);
        bool boldTitle = !PlainTitle;
        // A requirement title is the root's font with its baseline `titleTopMargin` (25) above the drawing, and the view
        // grows in whole pixels to hold it with the padding around it (diagram-requirement render.ts, shared svg/document.ts
        // titleAt and titledViewBox).
        // An ER title is the same with `er.titleTopMargin` for the 25 and 8 around it (diagram-er render.ts placeTitle).
        bool rootTitle = _requirement13 || _options.RootTitlePad is not null;
        // A state title is 18 px in every theme (diagram-state render.ts, D652).
        LabelFont titleFont = _requirement13 || _class13 ? ThemeFont : _state13 ? _options.Font with { Size = _options.Font.Size * (18f / 16) } : _options.Font;
        captionRuns ??= _options.CaptionRuns(caption);
        PixelText? title = string.IsNullOrEmpty(caption) ? null : captionRuns is not null
            ? new PixelText(captionRuns, titleFont, titleWrap, boldTitle, breakLongWords: splitTitleWords)
            : new PixelText(caption.AsMemory(), titleFont, titleWrap, boldTitle, breakLongWords: splitTitleWords);
        Vector2 margins = _c4Grid ? C4Edge() : new(_options.Margin);
        (float marginX, float marginY) = (margins.X, margins.Y);
        Vector2 low = Vector2.Zero, high = new(Graph.Width, Graph.Height);
        if (_classDiagram)
            ReserveEndLabels(marginX, marginY, ref low, ref high);
        if (_entityLines13)
            ReserveMarks(ref low, ref high);
        if (_authoredLabelOffsets || _c4Spacing.BoundaryRelations) {
            for (int e = 0; e < _lines.Count; e++) {
                if (_lines[e].Text is not { } text || Graph.Edges[e].Skipped)
                    continue;
                Vector2 half = (text.Size + (FramedLabels ? GraphDrawing.LabelFramePadding(1) : new Vector2(4, 4))) / 2;
                low = Vector2.Min(low, Graph.Edges[e].Label - half - new Vector2(marginX, marginY));
                high = Vector2.Max(high, Graph.Edges[e].Label + half + new Vector2(marginX, marginY));
            }
        }
        float contentWidth = high.X - low.X;
        float width = MathF.Max(contentWidth, title is null ? 0 : title.Size.X + (marginX * 2));
        var shift = new Vector2(((width - contentWidth) / 2) - low.X, (title is null ? 0 : title.Size.Y + MathF.Max(0, marginY + _options.TitleShift)) - low.Y);
        (state.Title, state.MarginX, state.MarginY) = (title, marginX, marginY);
        (state.TitleCenter, state.TitleTop) = (width / 2, marginY);
        if (_c4Spacing.TitleRow > 0 && title is not null) {
            // The title stands in the middle of the row, which grows for one that is higher.
            float row = MathF.Max(_c4Spacing.TitleRow, title.Size.Y);
            shift.Y = row - low.Y;
            state.TitleTop = marginY + ((row - title.Size.Y) / 2);
        }
        if (rootTitle && title is not null) {
            float padX = _options.RootTitlePad ?? marginX, padY = _options.RootTitlePad ?? marginY;
            float topMargin = _options.RootTitlePad is null ? RootTitleMargin : RootTitleMargin + _options.TitleShift;
            float lift = title.TitleLift(topMargin);
            float band = MathF.Max(0, MathF.Ceiling(padY + titleFont.Ascent + topMargin + lift));
            // Each side grows to a whole pixel past the title on its own.
            float left = MathF.Max(0, MathF.Ceiling(((title.Size.X - contentWidth) / 2) + padX));
            width = MathF.Max(MathF.Ceiling(contentWidth), MathF.Ceiling(((contentWidth + title.Size.X) / 2) + padX)) + left;
            shift = new Vector2(left - low.X, band - low.Y);
            (state.TitleCenter, state.TitleTop) = (left + (contentWidth / 2), band - topMargin - lift - titleFont.Ascent);
        }
        (state.Width, state.Shift, state.Height) = (width, shift, high.Y + shift.Y);
    }

    /// <summary>Room for the cardinality marks that reach past the layout, where a line bends close to its box at the edge of it.</summary>
    private void ReserveMarks(ref Vector2 low, ref Vector2 high) {
        for (int e = 0; e < _lines.Count; e++) {
            ReadOnlySpan<Vector2> path = Graph.Route(e);
            if (Graph.Edges[e].Skipped || path.Length < 2)
                continue;
            Reserve(_lines[e].Start, path[0], path[1], ref low, ref high);
            Reserve(_lines[e].End, path[^1], path[^2], ref low, ref high);
        }

        void Reserve(EdgeMarker marker, Vector2 tip, Vector2 next, ref Vector2 low, ref Vector2 high) {
            if (marker == EdgeMarker.None || tip == next)
                return;
            // The far side of the mark, and its stroke.
            Vector2 far = tip + (Vector2.Normalize(next - tip) * (Reach(marker) + 3));
            low = Vector2.Min(low, far);
            high = Vector2.Max(high, far);
        }
    }

    /// <summary>Room for a class diagram's multiplicities: beside loops, and where an end label may not fit beside its line.</summary>
    private void ReserveEndLabels(float marginX, float marginY, ref Vector2 lowest, ref Vector2 highest) {
        Vector2 low = lowest, high = highest, terminalRoom = Vector2.Zero;
        for (int e = 0; e < _lines.Count; e++) {
            if (Graph.Edges[e].Skipped)
                continue;
            if (_lines[e].StartText is null && _lines[e].EndText is null)
                continue;
            (PixelText? Start, PixelText? End) terminal = TerminalLabels(e);
            ReadOnlySpan<Vector2> path = Graph.Route(e);
            if (path.Length < 2)
                continue;
            if (Graph.Edges[e].From == Graph.Edges[e].To) {
                Vector2 startSize = EndSize(_lines[e].StartText, terminal.Start), endSize = EndSize(_lines[e].EndText, terminal.End);
                (Vector2 Start, Vector2 End) positions = LoopLabelCenters(path, startSize, endSize);
                ReserveLoop(positions.Start, startSize);
                ReserveLoop(positions.End, endSize);
                continue;
            }
            int parallel = Math.Max(ParallelCount(e), Math.Max(ClassAttachmentCount(Graph.Edges[e].From, out _), ClassAttachmentCount(Graph.Edges[e].To, out _)));
            ReserveTerminal(_lines[e].StartText, terminal.Start, path[1] - path[0], parallel);
            ReserveTerminal(_lines[e].EndText, terminal.End, path[^2] - path[^1], parallel);
        }
        // On stepped routes the labels are placed once on a trial drawing and the drawing grows to hold them, as Mermaid
        // 13's layout grows past its end labels (`grow` after `endLabels`): one may stand on either side of its line.
        if (EndsInLayout) {
            // Without end labels there is nothing to try.
            bool any = false;
            for (int e = 0; e < _lines.Count && !any; e++)
                any = !Graph.Edges[e].Skipped && (_lines[e].StartText is not null || _lines[e].EndText is not null);
            if (!any)
                return;
            // The trial's builder, painter and lists are this thread's scratch, kept from one drawing to the next.
            TrialScratch scratch = t_trial ??= new TrialScratch();
            scratch.Scene.Reset();
            var trial = new DrawState {
                Scene = scratch.Scene,
                Unbounded = true,
                Painter = scratch.Painter,
                Route = scratch.Route,
                Ends = scratch.Ends,
                Labels = scratch.Labels,
                EndBlocks = scratch.EndBlocks
            };
            PlaceBoxes(ref trial);
            DrawEdges(ref trial);
            for (int i = 0; i < trial.Ends.Count; i++) {
                (string text, Vector2 center, _) = trial.Ends[i];
                Vector2 half = (trial.EndBlocks is not null && trial.EndBlocks.TryGetValue(i, out PixelText? block) ? block.Size
                    : new Vector2(EndFont.Measure(text), EndLine)) / 2;
                low = Vector2.Min(low, center - half - new Vector2(marginX, marginY));
                high = Vector2.Max(high, center + half + new Vector2(marginX, marginY));
            }
            (lowest, highest) = (low, high);
            // Let go of what the trial drew; the storage stays.
            scratch.Scene.Reset();
            scratch.Ends.Clear();
            scratch.EndBlocks.Clear();
            return;
        }
        // End labels go to the right of vertical routes and above horizontal routes.
        if (terminalRoom.X > 0)
            high.X += terminalRoom.X + marginX;
        if (terminalRoom.Y > 0)
            low.Y -= terminalRoom.Y + marginY;
        (lowest, highest) = (low, high);

        void ReserveLoop(Vector2 center, Vector2 size) {
            if (size == Vector2.Zero)
                return;
            low = Vector2.Min(low, center - (size / 2) - new Vector2(marginX, marginY));
            high = Vector2.Max(high, center + (size / 2) + new Vector2(marginX, marginY));
        }

        void ReserveTerminal(string? value, PixelText? block, Vector2 direction, int parallel) {
            if (value is null)
                return;
            Vector2 measured = block?.Size ?? new Vector2(_options.Font.Measure(value), _options.Font.Size * 1.1f);
            if (parallel > 1 || block is not null || measured.X > Graph.Width / 2) {
                if (MathF.Abs(direction.Y) >= MathF.Abs(direction.X))
                    terminalRoom.X = MathF.Max(terminalRoom.X, measured.X);
                else
                    terminalRoom.Y = MathF.Max(terminalRoom.Y, measured.Y);
            }
        }
    }

    /// <summary>Each box's outline and label center in the frame, and how deep the clusters go.</summary>
    private void PlaceBoxes(ref DrawState state) {
        Vector2 shift = state.Shift;
        PointBuffer outlineBuffer = default;
        Span<Vector2> outline = outlineBuffer;
        int deepest = 0;
        for (int i = 0; i < _boxes.Count; i++) {
            Box box = _boxes[i];
            LayeredGraph.Item item = Graph.Items[i];
            Vector2 center = item.Center + shift, size = new(item.Width, item.Height);
            bool usecaseActor = PixelShapes.IsActor(box.Shape);
            ShapeKind kind = usecaseActor ? ShapeKind.Rectangle : box.Shape;
            float? radius = CornerRadius(box);
            if (!state.Unbounded && DrawnWithoutPoints(kind)) {
                box.LazyOutline = new ShapeOutline(kind, center, size, radius);
            }
            else {
                Span<Vector2> points = outline[..(box.ArcFrame is { } frame ? PixelShapes.ArcOutline(kind, center, frame, outline) : PixelShapes.Outline(kind, center, size, outline, radius))];
                box.Outline = state.Unbounded ? TrialOutline(i, points) : points.ToArray();
            }
            box.LabelCenter = box.IsCluster ? center + new Vector2(0, box.C4Text is not null ? 8 + (box.LabelSize.Y / 2) - (size.Y / 2) : (_state13 ? (StatePad(StateTitlePad) + box.Text.Size.Y) / 2 : _entityLines13 ? ((ErTitlePad * _paddingScale) + box.Text.Size.Y) / 2 : _usecase13 || _class13 ? (box.Text.Size.Y / 2) + (_clusterPadding / 2) : (box.Text.Size.Y + (_clusterPadding / 2)) / 2) - (size.Y / 2))
                : box.Description is not null ? center + new Vector2(0, (box.Text.Size.Y - box.LabelSize.Y) / 2)
                : box.Json is { } json ? new(center.X, center.Y - (size.Y / 2) + JsonBorder + (json.TitleHeight / 2))
                : box.Shape is ShapeKind.Class or ShapeKind.Entity ? center + new Vector2(0, (box.Text.Size.Y + (box.Sections.Count == 0 ? size.Y - box.Text.Size.Y : _entity13 && box.Shape == ShapeKind.Entity ? _options.Padding * 2 : TablePadding(box)) - size.Y) / 2)
                : center + (box.ArcFrame is { } around ? PixelShapes.ArcBox(box.Shape, around).Offset : PixelShapes.LabelOffset(box.Shape, size));
            if (box.Picture is { } picture)
                box.LabelCenter = picture.TitleCenter(center);
            else if (box.TitlePlace is not (GroupTitlePlace.Unset or GroupTitlePlace.Auto))
                box.LabelCenter = TitleCenter(box, center, size, box.TitlePlace);
            else if (box.IsCluster && !box.Tab && i < Graph.LaneTitles.Length && Graph.LaneTitles[i] is { } band)
                box.LabelCenter = LaneTitleCenter(box, center, size, band + shift);
            else if (box.IsCluster && !box.Tab && i < Graph.SideTitles.Length && Graph.SideTitles[i] is var across && !float.IsNaN(across))
                box.LabelCenter = new(across + shift.X, center.Y - (size.Y / 2) + LayeredGraph.SideTitleTop + (box.Text.Size.Y / 2));
            if (box.IsCluster && box.C4Text is null && box.Picture is null && box.TitlePlace != GroupTitlePlace.Auto && !state.Unbounded)
                box.LabelCenter = Titles.Clear(i, box.LabelCenter - shift, ClusterSide(true)) + shift;
            deepest = Math.Max(deepest, box.Depth);
        }
        state.Deepest = deepest;
    }

    /// <summary>A box's outline for the trial drawing, in this thread's array for that box when it has the length.</summary>
    private static Vector2[] TrialOutline(int box, ReadOnlySpan<Vector2> points) {
        List<Vector2[]> outlines = t_trial!.Outlines;
        if (box == outlines.Count)
            outlines.Add(points.ToArray());
        else if (outlines[box].Length != points.Length)
            outlines[box] = points.ToArray();
        else
            points.CopyTo(outlines[box]);
        return outlines[box];
    }

    /// <summary>The edges, each with its part, its label's area and its end labels placed.</summary>
    private void DrawEdges(ref DrawState state) {
        WorkWatch.Check();
        PixelSceneBuilder scene = state.Scene;
        Vector2 shift = state.Shift;
        bool keep = state.Keep;
        // A trial drawing brings its own painter and lists to reuse; a drawing that is kept makes its own.
        state.Painter ??= new PixelEdges();
        state.Painter.StepsDown = _direction is FlowDirection.Down or FlowDirection.Up;
        state.Painter.Arrowhead = default;
        // The grid engine draws every edge with grid.curve and grid.edgeCornerRadius (layout-grid/src/curve.ts drawWith).
        _gridCurve = GridLayout.RunOf(_options, Graph);
        state.Painter.CornerRadius = _gridCurve?.CornerRadius ?? (_c4Style13 ? C4Corner : PixelEdges.DefaultCornerRadius);
        state.Painter.ErZeroOrMore = Tokens.ErZeroOrMoreCircleOffset;
        state.Painter.ClassMarkers = Tokens.ClassMarkers;
        state.Painter.RequirementArrowScale = RequirementArrowScale(Tokens);
        state.Painter.FilledCircles = _usecase13;
        // State's arrowheads take the theme's size (Mermaid 13's arrowhead variables are flowchart's and state's).
        if (_stateDiagram && _options.Theme is { } theme)
            state.Painter.Arrowhead = GraphDrawing.Arrowhead(theme);
        else if (_c4Style13)
            state.Painter.Arrowhead = new(0, C4Arrow, C4Arrow);
        else if (_usecase13)
            state.Painter.Arrowhead = new(0, UsecaseArrow, UsecaseArrow);
        if (state.Route is null) {
            (state.Route, state.Ends, state.Labels) = ([], [], new GraphLabels());
        }
        else {
            state.Route.Clear();
            state.Ends.Clear();
            state.Labels.Areas.Clear();
            state.Labels.Obstacles.Clear();
            state.EndBlocks?.Clear();
        }
        t_ends?.Clear();
        PixelEdges painter = state.Painter;
        long curveWork = 0;
        List<Vector2> route = state.Route;
        // A trial drawing is for the ends alone, which stand where they stand whatever hops a line has.
        List<LineHops.Placed>?[]? hops = HopStyle is null || _mindmapEdges || state.Unbounded ? null : LineHops.Place(GraphTitles.Routes(this, shift));
        painter.HopGap = HopStyle == "gap";
        for (int e = 0; e < _lines.Count; e++) {
            if (_lines[e].Text is not { } text || Graph.Edges[e].Skipped)
                continue;
            state.Labels.Obstacle(Graph.Edges[e].Label + shift, text.Size + (FramedLabels ? GraphDrawing.LabelFramePadding(1) : new Vector2(4, 4)), text.Whole);
        }
        var obstacles = new PixelLabelObstacles.LabelGrid(state.Labels.Obstacles);
        // A box kept as its shape has its outline flattened here for the clip, so that its points are not kept for it.
        PointBuffer fromBuffer = default, toBuffer = default;
        Span<Vector2> fromOutline = fromBuffer, toOutline = toBuffer;
        for (int e = 0; e < _lines.Count; e++) {
            LayeredGraph.Edge edge = Graph.Edges[e];
            if (edge.Skipped) {
                if (keep)
                    Drawn.Add(([], []));
                continue;
            }
            Line line = _lines[e];
            // Under `layered`, `grid` and `swimlane` a mindmap's edges follow their routes (diagram-mindmap render/edges.ts edgePath).
            if (_mindmapEdges && _options.Engine is not (GraphEngine.Layered or GraphEngine.Grid or GraphEngine.Swimlane)) {
                DrawMindmapEdge(scene, edge, line, shift, keep);
                continue;
            }
            route.Clear();
            foreach (Vector2 point in Graph.Route(e))
                route.Add(point + shift);
            // Boxes that touch leave a single point between them (`usecase.rankSpacing: 0`): a line without a length.
            if (route.Count == 1)
                route.Add(route[0]);
            int edgePart = line.OfNote ? -1 : scene.Part(ScenePartKind.Edge, string.Empty, line.Label,
                line.Reversed ? edge.To : edge.From, line.Reversed ? edge.From : edge.To, line.Directed, line.SourceSpan, ast: AstNames.Told((this, e)) as AstName, astReversed: line.Reversed);
            painter.Hops = hops?[e];
            painter.HiddenByLabels = _hiddenByLabels;
            painter.Weight = line.Style.Width ?? (_requirement13 || _entityLines13 || _class13 || _state13 || _c4Style13 ? null : EdgeWidth);
            // 13.0.0's dashes, all cut square: requirement 10 7, a class `..` line 3 3 and its note line 2 2 (diagram-class
            // render/render.ts DASHED, DOTTED), a non-identifying ER line 8 8 (diagram-er render/render.ts DASH), a state's note
            // line 5 5 (diagram-state render/render.ts NOTE_DASH). A class's lollipop is filled mainBkg.
            // A use case's note line is 3 3 too, and its relations bring their pattern (UsecaseLayout.Pattern).
            StrokePattern? pattern = _usecaseDiagram ? line.OfNote ? line.Style.StrokeDash ?? (3, 3) : line.Style.StrokeDash
                : line.Style.StrokeDash is { IsSolid: false } authored ? authored : !line.Dotted ? null : _requirement13 ? (10, 7) : _class13 ? line.OfNote ? (2, 2) : (3, 3)
                : _entityLines13 ? (8, 8) : _stateDiagram ? (5, 5) : null;
            bool clipFrom = !edge.Own || edge.To == edge.Common, clipTo = !edge.Own || edge.From == edge.Common;
            ReadOnlySpan<Vector2> from = clipFrom ? ClipOutline(_boxes[edge.From], fromOutline) : default, to = clipTo ? ClipOutline(_boxes[edge.To], toOutline) : default;
            // The lanes engine leads to the box of an oval; a turn within the oval is not drawn, so that the line leaves it straight
            // (diagram-usecase/src/layout/clip.ts, which has the ovals alone: a lane's own line runs inside it).
            // 13.0.0 leaves a gap between such a line and a mindmap's circle, cloud or hexagon.
            // A loop is led on to any shape: beside a choice's diamond it began in the air.
            if (Graph.LaneFacts.Length > 0) {
                bool any = _mindmapEdges || edge.From == edge.To;
                PixelEdges.CutToOutlines(route, any || _boxes[edge.From].Shape == PixelShapes.Ellipse ? from : default, any || _boxes[edge.To].Shape == PixelShapes.Ellipse ? to : default);
            }
            EdgeCurve curve = CurveFor(route.Count, line.OfNote || edge.From == edge.To, edge.From == edge.To);
            // Only a crossing between neighbouring ranks moves to a step's near end; a longer one would leave its gap.
            if (PixelEdges.IsStep(curve) && (edge.Passes || Graph.LaneFacts.Length > 0))
                curve = EdgeCurve.Step;
            if (Graph.LaneFacts.Length > 0 && curve is EdgeCurve.Basis or EdgeCurve.Sweep or EdgeCurve.SweepVertical && edge.From != edge.To)
                HoldCurve(e, route, shift, painter, curve, ref curveWork);
            (int Commands, int Labels) start = scene.Recorded;
            painter.Draw(scene, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(route), from, to,
                line.Stroke, line.Style.LineWidth(LinePixels), _usecaseDiagram ? pattern is not null : line.Dotted, line.Start, line.End, curve,
                pattern: pattern, er13: _entityLines13,
                markerFill: ((_class13 ? null : _options.Theme?.EntityMarkerFill) ?? _options.Theme?.NodeFill ?? PixelScene.Backdrop).Rgb, headFill: line.Head, class13: _class13, requirement13: _requirement13,
                labels: obstacles, part: edgePart, clipFrom: clipFrom, clipTo: clipTo, loop: edge.From == edge.To,
                // The grid engine's link from a box to itself turns before the mark ends, with its label close behind.
                shrinks: edge.From == edge.To && _gridCurve is not null);
            scene.Fade(start, line.Style, line: true);
            if (!line.OfNote) {
                if (line.Text is { } label)
                    state.Labels.Area(edgePart, edge.Label + shift, label.Size + (FramedLabels ? GraphDrawing.LabelFramePadding(1) : Vector2.Zero));
            }
            (PixelText? Start, PixelText? End) terminal = TerminalLabels(e);
            bool loop = _classDiagram && edge.From == edge.To;
            (Vector2 Start, Vector2 End) loopCenters = loop ? LoopLabelCenters(painter.Route, EndSize(line.StartText, terminal.Start), EndSize(line.EndText, terminal.End)) : default;
            AddEnd(ref state, line.StartText, terminal.Start, painter.Route[0], painter.Route[1], painter.Route[^1], line.Start, head: false, Lean(painter.Route), line.EndColor.IsDefault ? line.Color : line.EndColor.Paint, edge.From, loop ? loopCenters.Start : null);
            AddEnd(ref state, line.EndText, terminal.End, painter.Route[^1], painter.Route[^2], painter.Route[0], line.End, head: true, Lean(painter.Route, fromEnd: true), line.EndColor.IsDefault ? line.Color : line.EndColor.Paint, edge.To, loop ? loopCenters.End : null);
            if (keep)
                Drawn.Add((painter.Route.ToArray(), painter.Curve.ToArray()));
        }
        painter.Hops = null;
    }

    /// <summary>The outline an edge is clipped to: a box's points, or its shape's flattened in <paramref name="buffer"/>.</summary>
    private static ReadOnlySpan<Vector2> ClipOutline(Box box, Span<Vector2> buffer) => box.LazyOutline is { } shape ? shape.PointsIn(buffer) : box.Outline;

    /// <summary>A mindmap's edge: a curve from the side of one box to the side of the other.</summary>
    private void DrawMindmapEdge(PixelSceneBuilder scene, LayeredGraph.Edge edge, Line line, Vector2 shift, bool keep) {
        Vector2 from = Graph.Items[edge.From].Center + shift, to = Graph.Items[edge.To].Center + shift;
        float side = to.X >= from.X ? 1 : -1;
        Vector2 start = PixelShapes.Clip(_boxes[edge.From].Outline, from + new Vector2(side * Graph.Items[edge.From].Width, 0), from);
        Vector2 end = PixelShapes.Clip(_boxes[edge.To].Outline, to - new Vector2(side * Graph.Items[edge.To].Width, 0), to);
        float middle = (start.X + end.X) / 2;
        ReadOnlySpan<Vector2> curve = [start, new(middle, start.Y), new(middle, end.Y), end];
        scene.StrokeBezier(curve, line.Stroke, line.Style.LineWidth(LinePixels), false);
        int part = scene.Part(ScenePartKind.Edge, string.Empty, line.Label, line.Reversed ? edge.To : edge.From, line.Reversed ? edge.From : edge.To, line.Directed, line.SourceSpan, astReversed: line.Reversed);
        scene.Curve(part, curve);
        if (keep)
            Drawn.Add(([start, end], curve.ToArray()));
    }

    /// <summary><see cref="PixelEdges.HiddenByLabels"/> of the drawing at hand.</summary>
    private bool _hiddenByLabels;

    /// <summary>The backings of crossed cluster titles and of edge labels.</summary>
    private void DrawLabelBackings(PixelSceneBuilder scene, Vector2 shift, bool useEdgeLabelFill) {
        for (int i = 0; i < _boxes.Count; i++) {
            if (_boxes[i].IsCluster && Graph.Items[i].Crossed && _boxes[i].Text.Size.X > 0 && _boxes[i].Style.Opacity != 0)
                PixelClusters.Behind(scene, _boxes[i].LabelCenter, _boxes[i].C4Text is null ? _boxes[i].Text.Size : _boxes[i].LabelSize, LabelPadding, _state13 ? StateHeaderFill(_boxes[i]) : PixelClusters.Ground(_boxes[i].Fill, _boxes[i].Style, _options.Theme) ?? PixelClusters.FillAt(Graph.Items[i].Center, _boxes, Graph.Items));
        }
        for (int e = 0; e < _lines.Count; e++) {
            if (_lines[e].Text is { } text && !Graph.Edges[e].Skipped) {
                Vector2 center = Graph.Edges[e].Label + shift;
                int fill = BackingFill(e, useEdgeLabelFill);
                if (FramedLabels) {
                    GraphDrawing.LabelFrame(scene, center, text.Size, 1, fill,
                        (_c4Style13 || _requirement13 || ((_usecase13 || _state13) && !_lines[e].Style.Stroke.IsDefault) ? _lines[e].Stroke : _options.Theme?.Line ?? PixelScene.Foreground).Rgb, 1);
                }
                else {
                    PixelClusters.Behind(scene, center, text.Size, LabelPadding, fill);
                }
            }
        }
    }

    private int BackingFill(int edge, bool useEdgeLabelFill) => useEdgeLabelFill && !_lines[edge].Style.Fill.IsDefault ? _lines[edge].Style.Fill.Paint
        : _options.Theme?.EdgeLabelBackground?.Rgb ?? PixelClusters.FillAt(Graph.Edges[edge].Label, _boxes, Graph.Items);

    /// <summary>Whether no edge label's backing lets a line under it show through. Asked for lines of an authored width alone.</summary>
    private bool OpaqueBackings(bool useEdgeLabelFill) {
        bool wide = false;
        foreach (Line line in _lines)
            wide |= line.Style.Width is not null;
        for (int e = 0; wide && e < _lines.Count; e++) {
            if (_lines[e].Text is not null && !Graph.Edges[e].Skipped && !PixelClusters.Hides(BackingFill(e, useEdgeLabelFill)))
                return false;
        }
        return wide;
    }

    /// <summary>All text: the title, the boxes', the edge labels and end labels, then the parts of embedded diagrams.</summary>
    private void DrawTexts(in DrawState state, int? captionColor) {
        PixelSceneBuilder scene = state.Scene;
        Vector2 shift = state.Shift;
        if (state.Title is { } title) {
            title.Draw(scene, new Vector2(state.TitleCenter, state.TitleTop + (title.Size.Y / 2)), (captionColor ?? _options.Theme?.Heading ?? _options.Theme?.Title ?? PixelScene.Foreground).Rgb,
                PlainTitle ? LabelDecoration.None : LabelDecoration.Bold);
        }

        for (int i = 0; i < _boxes.Count; i++) {
            (int Commands, int Labels) start = scene.Recorded;
            DrawText(scene, i, shift);
            scene.Fade(start, _boxes[i].Style);
        }
        for (int e = 0; e < _lines.Count; e++) {
            if (!Graph.Edges[e].Skipped)
                GraphDrawing.EdgeText(scene, _lines[e].Text, Graph.Edges[e].Label + shift, (_lines[e].Style.Color.IsDefault ? _options.Theme?.EdgeLabelText ?? _lines[e].Color : _lines[e].Color).Rgb, _lines[e].Style);
        }
        for (int i = 0; i < state.Ends.Count; i++) {
            (string text, Vector2 center, int color) = state.Ends[i];
            if (state.EndBlocks is not null && state.EndBlocks.TryGetValue(i, out PixelText? block))
                block.Draw(scene, center, color, LabelDecoration.None);
            else
                Label(scene, text, center.X - (EndFont.Measure(text) / 2), center.Y, EndFont.Measure(text), color, LabelDecoration.None, EndFont);
        }
        // The parts of embedded diagrams come after all of this diagram's own.
        for (int i = 0; i < _boxes.Count; i++)
            _boxes[i].Picture?.AddParts(scene, Graph.Items[i].Center + shift);
    }

    /// <summary>An end label: beside the edge, just past its marker, inside the drawing.</summary>
    private void AddEnd(ref DrawState state, string? text, PixelText? block, Vector2 tip, Vector2 next, Vector2 far, EdgeMarker marker, bool head, float lean, int color, int owner, Vector2? loopCenter) {
        if (text is null)
            return;
        Vector2 shift = state.Shift;
        Vector2 back = Leaving(tip, next), side = new(-back.Y, back.X);
        // To the right of vertical edges and above horizontal ones.
        if (side.X < -0.5f || (MathF.Abs(side.X) <= 0.5f && side.Y > 0))
            side = -side;
        bool outside = EndsInLayout;
        // Mermaid 13 puts the label on the side the route does not turn to, and right of or below a line that runs straight.
        if (outside && Vector2.Dot(side, Vector2.One) * (lean > 0 ? -1 : 1) < 0)
            side = -side;
        Vector2 half = (block?.Size ?? new Vector2(EndFont.Measure(text), EndLine)) / 2;
        float along = BeforeEnd(marker, head) + Vector2.Dot(Vector2.Abs(back), half);
        float beside = (outside ? 6 : 5) + Vector2.Dot(Vector2.Abs(side), half);
        bool measured = _classDiagram && (block is not null || half.X > Graph.Width / 4);
        if (measured) {
            LayeredGraph.Item item = Graph.Items[owner];
            float sideExtent = Vector2.Dot(Vector2.Abs(side), new Vector2(item.Width, item.Height) / 2);
            beside += MathF.Max(0, sideExtent - Vector2.Dot(side, tip - item.Center - shift));
        }
        Vector2 center = tip + (back * along) + (side * beside);
        bool loopSide = loopCenter.HasValue;
        if (loopSide) {
            center = loopCenter!.Value;
            side = MathF.Abs(back.X) >= MathF.Abs(back.Y)
                ? tip.Y >= Graph.Items[owner].Center.Y + shift.Y ? Vector2.UnitY : -Vector2.UnitY
                : tip.X >= Graph.Items[owner].Center.X + shift.X ? Vector2.UnitX : -Vector2.UnitX;
        }
        center = Within(in state, center, half);
        EndObstacles obstacles = EndsKeepClearOf(shift);
        if (!obstacles.IsClear(center, half)) {
            bool placed = !loopSide && outside && PushAlong(in state, obstacles, tip, back, side, along, beside, far, half, ref center);
            float stepSize = _classDiagram || measured
                ? MathF.Max(EndFont.Size, (Vector2.Dot(Vector2.Abs(side), half) * 2) + 4)
                : EndFont.Size;
            int steps = _classDiagram ? Math.Max(4, state.Ends.Count + 1) : 4;
            for (int step = 0; step < steps && !placed; step++) {
                for (int sign = 1; sign >= -1; sign -= 2) {
                    // Keep the label at its own endpoint; search sideways rather than toward the other node.
                    Vector2 candidate = loopSide ? center + (side * (step * stepSize) * sign)
                        : tip + (back * along) + (side * (beside + (step * stepSize)) * sign);
                    candidate = Within(in state, candidate, half);
                    if (!obstacles.IsClear(candidate, half))
                        continue;
                    center = candidate;
                    placed = true;
                    break;
                }
            }
        }
        if (block is not null)
            (state.EndBlocks ??= []).Add(state.Ends.Count, block);
        state.Ends.Add((text, center, _class13 ? color : PixelScene.Foreground));
        obstacles.AddLabel(center, (block?.Size ?? new Vector2(_options.Font.Measure(text), _options.Font.Size * 1.1f)) / 2);
        if (state.Keep)
            EndLabels.Add((center, half * 2));
    }


    /// <summary>The way a route leaves its end for the point <paramref name="next"/>: a curved one along the flow, whatever its next point is.</summary>
    private Vector2 Leaving(Vector2 tip, Vector2 next) {
        Vector2 by = next - tip;
        if (Graph.Curved) {
            Vector2 flow = _direction is FlowDirection.Down or FlowDirection.Up ? new(0, by.Y) : new(by.X, 0);
            by = flow == Vector2.Zero ? by : flow;
        }
        return Vector2.Normalize(by);
    }

    /// <summary>To which side a route first turns on its way from an end: right or down 1, left or up -1, and 0 where it runs straight.</summary>
    private float Lean(ReadOnlySpan<Vector2> route, bool fromEnd = false) {
        Vector2 tip = fromEnd ? route[^1] : route[0], leaving = Leaving(tip, fromEnd ? route[^2] : route[1]);
        bool vertical = MathF.Abs(leaving.Y) > MathF.Abs(leaving.X);
        for (int i = 1; i < route.Length; i++) {
            Vector2 by = (fromEnd ? route[^(i + 1)] : route[i]) - tip;
            float across = vertical ? by.X : by.Y;
            if (MathF.Abs(across) > 0.5f)
                return MathF.Sign(across);
        }
        return 0;
    }

    /// <summary>
    /// Mermaid 13's <c>endLabelAt</c> (core/src/layout/layered/index.ts) for a stepped route: where the label's place
    /// beside its end is taken, it moves further out along the segment that leaves the end, on whichever side of the line
    /// needs less, until it is clear. Here lines are in the way too, so that no line runs through a multiplicity, and it
    /// stays nearer its own end than the other (<paramref name="far"/>). False when neither side clears.
    /// </summary>
    private static bool PushAlong(in DrawState state, EndObstacles obstacles, Vector2 tip, Vector2 back, Vector2 side, float along, float beside, Vector2 far, Vector2 half, ref Vector2 center) {
        const float Step = 2;
        float best = float.PositiveInfinity;
        Vector2 found = center;
        for (int sign = 1; sign >= -1; sign -= 2) {
            // Past 2^23 a float may have no room for the step.
            for (float push = 0; push < MathF.Min(best, 1 << 23); push += Step) {
                Vector2 candidate = tip + (back * (along + push)) + (side * beside * sign);
                if (candidate != Within(in state, candidate, half))
                    break;
                if (Vector2.Distance(candidate, tip) >= Vector2.Distance(candidate, far))
                    break;
                if (!obstacles.IsClear(candidate, half))
                    continue;
                if (push < best)
                    (best, found) = (push, candidate);
                break;
            }
        }
        if (float.IsPositiveInfinity(best))
            return false;
        center = found;
        return true;
    }

    /// <summary>An end label's center kept inside the drawing, or as it is in a trial drawing (<see cref="DrawState.Unbounded"/>).</summary>
    private static Vector2 Within(in DrawState state, Vector2 center, Vector2 half) =>
        state.Unbounded ? center : Vector2.Clamp(center, half, Vector2.Max(half, new Vector2(state.Width, state.Height) - half));

    /// <summary>
    /// What the end labels of this drawing keep clear of, filled for the first of them. This thread's own, as the trial's scratch is: no
    /// drawing starts while another draws its edges.
    /// </summary>
    private EndObstacles EndsKeepClearOf(Vector2 shift) {
        EndObstacles obstacles = t_ends ??= new EndObstacles();
        if (obstacles.Filled)
            return obstacles;
        for (int edge = 0; _classDiagram && edge < _lines.Count; edge++) {
            if (Graph.Edges[edge].Skipped)
                continue;
            ReadOnlySpan<Vector2> path = Graph.Route(edge);
            for (int point = 1; point < path.Length; point++)
                AddRun(path[point - 1] + shift, path[point] + shift);
            if (EndsInLayout && path.Length > 1) {
                AddMarker(_lines[edge].Start, Graph.Edges[edge].From, path[0], path[1]);
                AddMarker(_lines[edge].End, Graph.Edges[edge].To, path[^1], path[^2]);
            }
        }
        for (int i = 0; i < _boxes.Count; i++) {
            if (_boxes[i].IsCluster)
                continue;
            LayeredGraph.Item item = Graph.Items[i];
            obstacles.AddBox(new(item.X, item.Y), new(item.Width / 2, item.Height / 2));
        }
        for (int i = 0; i < _lines.Count; i++) {
            if (_lines[i].Text is { } label && !Graph.Edges[i].Skipped)
                obstacles.AddLabel(Graph.Edges[i].Label + shift, (label.Size / 2) + new Vector2(8, 4));
        }
        obstacles.Fill(shift);
        return obstacles;

        // One S along the flow is taken as four short lines.
        void AddRun(Vector2 a, Vector2 b) {
            if (Graph.Curved && !Graph.Linear) {
                bool vertical = _direction is FlowDirection.Down or FlowDirection.Up;
                Vector2 middle = (a + b) / 2, c = vertical ? new(a.X, middle.Y) : new(middle.X, a.Y), d = vertical ? new(b.X, middle.Y) : new(middle.X, b.Y);
                Vector2 first = ((27 * a) + (27 * c) + (9 * d) + b) / 64, last = (a + (9 * c) + (27 * d) + (27 * b)) / 64;
                obstacles.AddLine(a, first);
                obstacles.AddLine(first, middle);
                obstacles.AddLine(middle, last);
                a = last;
            }
            obstacles.AddLine(a, b);
        }

        // The layout's route starts inside its box; the mark stands on the outline.
        void AddMarker(EdgeMarker marker, int box, Vector2 tip, Vector2 next) {
            const float HalfAcross = 6;
            if (marker == EdgeMarker.None || next == tip)
                return;
            Vector2 back = Leaving(tip, next), reach = back * (PixelEdges.ClassRoom(marker) / 2);
            LayeredGraph.Item item = Graph.Items[box];
            if (MathF.Abs(back.Y) > MathF.Abs(back.X))
                tip.Y = item.Y + (MathF.Sign(back.Y) * item.Height / 2);
            else
                tip.X = item.X + (MathF.Sign(back.X) * item.Width / 2);
            obstacles.AddLabel(tip + reach + shift, Vector2.Abs(reach) + (new Vector2(MathF.Abs(back.Y), MathF.Abs(back.X)) * HalfAcross));
        }
    }

    private GridRun? _gridCurve;
    /// <summary>A C4 relation's corners and its arrowhead, as long as it is wide (diagram-c4 layout/metrics.ts <c>corner</c>, <c>arrow</c>).</summary>
    // `UsecaseArrow`: an 8 by 8 px point whatever its line (diagram-usecase render/metrics.ts MARKER).
    private const float C4Corner = 8, C4Arrow = 10, UsecaseArrow = 8;

    private EdgeCurve CurveFor(int points, bool keepDefault, bool loop) {
        if (_gridCurve is { } grid)
            return grid.DrawnCurve;
        // A stepped route is at right angles already (Mermaid 13's curveRouting): rounded corners, or a step's square ones.
        if (Graph.Stepped)
            return Curve is { } step && PixelEdges.IsStep(step) && !loop ? step : EdgeCurve.RoundedOrthogonal;
        // The legs of a line from a box to itself are short, so Mermaid 13 rounds its corners whatever the curve (shared
        // svg/route.ts drawEdgeRoute, and the render of class, state, use case and requirement).
        if (loop && !_c4Grid)
            return EdgeCurve.RoundedOrthogonal;
        // Mermaid 13's `curved` (usecase's default, and the d3 curve names for state, class and requirement): one S along the
        // flow between points not in line, for relationship and note lines alike.
        if ((_usecaseDiagram && Curve is null) || ((_usecaseDiagram || _stateDiagram || _classDiagram || _requirementDiagram) && Curve == EdgeCurve.Basis))
            return _direction is FlowDirection.Down or FlowDirection.Up ? EdgeCurve.SweepVertical : EdgeCurve.Sweep;
        if (!keepDefault && Curve is { } curve)
            return curve == EdgeCurve.RoundedStep && _direction is FlowDirection.Down or FlowDirection.Up ? EdgeCurve.RoundedStepVertical : curve;
        if (points == 2 && !(_c4Grid && keepDefault))
            return EdgeCurve.Linear;
        // C4's router goes at right angles, but for a relation from a box to itself.
        if (_c4Grid)
            return keepDefault ? EdgeCurve.Basis : EdgeCurve.RoundedOrthogonal;
        if (_class13 || _entityLines13)
            return _direction is FlowDirection.Left or FlowDirection.Right ? EdgeCurve.RoundedStep : EdgeCurve.RoundedStepVertical;
        return EdgeCurve.Basis;
    }

    private Vector2 EndSize(string? text, PixelText? block) => text is null ? Vector2.Zero
        : block?.Size ?? new Vector2(EndFont.Measure(text), EndLine);

    /// <summary>
    /// The font of an end label: a class relation's multiplicities are drawn in <c>classTerminalFontSize</c>, 11 px in every
    /// Mermaid 13 theme family (diagram-class theme/table.ts, layout/prepare.ts); other ends in the diagram's font.
    /// </summary>
    private LabelFont EndFont => _classDiagram ? _options.Font with { Size = _options.Theme?.ClassTerminalFontSize ?? 11 } : _options.Font;
    /// <summary>The height of an end label of one line; a class diagram measures it as any other line.</summary>
    private float EndLine => EndFont.Size * (_classDiagram ? 1.15f : 1.1f);

    /// <summary>
    /// The room an end label of <paramref name="size"/> takes along its line, past its marker as <see cref="AddEnd"/> puts it, and from the
    /// middle label of a <paramref name="labeled"/> line.
    /// </summary>
    private Vector2 EndRoom(Vector2 size, EdgeMarker marker, bool head, bool labeled) =>
        size == Vector2.Zero ? Vector2.Zero : size + new Vector2(BeforeEnd(marker, head) + (EndsInLayout && labeled ? EndLabelAlong : 0));

    /// <summary>
    /// From an end of a line to its label: 4 px past the marker, and at the target past the room of an arrowhead whatever the marker
    /// (Mermaid 13's core/src/layout/layered/index.ts <c>before</c>).
    /// </summary>
    private float BeforeEnd(EdgeMarker marker, bool head) => EndsInLayout
        ? EndLabelAlong + MathF.Max(PixelEdges.ClassRoom(marker), head ? OrthogonalRoutes.HeadRoom : 0)
        : MathF.Max(PixelEdges.Length(marker), 4);

    /// <summary>Whether the layout makes room for the end labels (<see cref="MakeEndRooms"/>), so that each stands beside its own end.</summary>
    private bool EndsInLayout => _classDiagram && (Graph.Stepped || Graph.Curved);

    private const float EndLabelAlong = 4;

    private static (Vector2 Start, Vector2 End) LoopLabelCenters(ReadOnlySpan<Vector2> path, Vector2 startSize, Vector2 endSize) {
        bool right = MathF.Abs(path[1].X - path[0].X) >= MathF.Abs(path[1].Y - path[0].Y);
        // A loop on the far side (every other one) runs the other way.
        float sign = (right ? path[1].X - path[0].X : path[1].Y - path[0].Y) < 0 ? -1 : 1;
        float outside = sign * (right ? path[0].X : path[0].Y);
        foreach (Vector2 point in path)
            outside = MathF.Max(outside, sign * (right ? point.X : point.Y));
        outside *= sign;
        Vector2 start = right ? new(outside + (sign * (5 + (startSize.X / 2))), path[0].Y) : new(path[0].X, outside + (sign * (5 + (startSize.Y / 2))));
        Vector2 end = right ? new(outside + (sign * (5 + (endSize.X / 2))), path[^1].Y) : new(path[^1].X, outside + (sign * (5 + (endSize.Y / 2))));
        if (startSize != Vector2.Zero && endSize != Vector2.Zero) {
            float first = right ? start.Y : start.X, last = right ? end.Y : end.X;
            float required = ((right ? startSize.Y + endSize.Y : startSize.X + endSize.X) / 2) + 5;
            float extra = MathF.Max(0, required - MathF.Abs(last - first)) / 2;
            Vector2 adjustment = right ? new(0, extra) : new(extra, 0);
            if (last < first)
                adjustment = -adjustment;
            start -= adjustment;
            end += adjustment;
        }
        return (start, end);
    }

    /// <summary>The room a caption keeps from an edge's line.</summary>
    private float HeaderPadding(int edge) => 1 + (_classDiagram ? LabelPadding : 0) + ((_lines[edge].Style.Width ?? EdgeWidth) / 2);

    // Keep a caption away from an existing relationship when the title band has a clear side.
    private void PlaceUsecaseHeaders(Vector2 shift) {
        for (int group = 0; group < _boxes.Count; group++) {
            Box box = _boxes[group];
            Vector2 labelSize = AvoidHeaderEdges ? box.LabelSize : box.Text.Size;
            if (!box.IsCluster || box.Tab || box.TitlePlace != GroupTitlePlace.Unset || labelSize.X <= 0 || Clear(box.LabelCenter.X))
                continue;
            (float left, float right) = HeaderRange(box, Graph.Items[group], shift);
            float half = labelSize.X / 2;
            if (left > right)
                continue;
            bool leftClear = Clear(left), rightClear = Clear(right);
            if (leftClear || rightClear) {
                box.LabelCenter = box.LabelCenter with { X = leftClear && (!rightClear || box.LabelCenter.X - left <= right - box.LabelCenter.X) ? left : right };
            }
            else if (_classDiagram) {
                float origin = box.LabelCenter.X, best = origin, distance = float.PositiveInfinity;
                Vector2 reach = (labelSize / 2) + new Vector2(_widestPadding);
                // A list of its own: each place tried looks for the edges near it.
                RouteIndex.Found band = Titles.Near(new Vector2(left, box.LabelCenter.Y) - shift - reach, new Vector2(right, box.LabelCenter.Y) - shift + reach, []);
                for (int n = 0; n < band.Count; n++) {
                    int edge = band[n];
                    ref readonly LayeredGraph.Edge link = ref Graph.Edges[edge];
                    if (link.Skipped || link.From == group || link.To == group)
                        continue;
                    float padding = HeaderPadding(edge);
                    float low = box.LabelCenter.Y - (labelSize.Y / 2) - padding;
                    float high = box.LabelCenter.Y + (labelSize.Y / 2) + padding;
                    ReadOnlySpan<Vector2> route = Graph.Route(edge);
                    for (int point = 1; point < route.Length; point++) {
                        Vector2 start = route[point - 1] + shift, end = route[point] + shift;
                        if (MathF.Max(start.Y, end.Y) < low || MathF.Min(start.Y, end.Y) > high)
                            continue;
                        if (start.Y != end.Y) {
                            float first = Math.Clamp((low - start.Y) / (end.Y - start.Y), 0, 1);
                            float last = Math.Clamp((high - start.Y) / (end.Y - start.Y), 0, 1);
                            Vector2 delta = end - start;
                            end = start + (delta * MathF.Max(first, last));
                            start += delta * MathF.Min(first, last);
                        }
                        Try(MathF.Min(start.X, end.X) - half - padding - 0.25f);
                        Try(MathF.Max(start.X, end.X) + half + padding + 0.25f);
                    }
                }
                box.LabelCenter = box.LabelCenter with { X = best };

                void Try(float x) {
                    float travel = MathF.Abs(x - origin);
                    if (x >= left && x <= right && travel < distance && Clear(x)) {
                        best = x;
                        distance = travel;
                    }
                }
            }

            bool Clear(float x) {
                return HeaderClear(group, new Vector2(x, box.LabelCenter.Y) - shift, labelSize);
            }
        }
    }

    /// <summary>How far left and right the middle of a frame's title can go.</summary>
    private (float Left, float Right) HeaderRange(Box box, in LayeredGraph.Item item, Vector2 shift) {
        // Class keeps a moved title inside the namespace's side padding (core/src/layout/layered/titles.ts clearTitles).
        // A c4-beta frame has the room for it that was kept beside the line, which its wide padding does not reduce.
        float inset = _class13 ? _clusterPadding : (box.C4Text is not null ? MathF.Min(_clusterPadding, ClusterPadding) : _clusterPadding) / 2;
        float reach = inset + ((AvoidHeaderEdges ? box.LabelSize : box.Text.Size).X / 2);
        return (item.Left + shift.X + reach, item.Right + shift.X - reach);
    }

    /// <summary>Whether no line of the graph runs through a group's title round <paramref name="at"/>, in the graph's own places.</summary>
    private bool HeaderClear(int group, Vector2 at, Vector2 labelSize) {
        WorkWatch.Check();
        Vector2 reach = (labelSize / 2) + new Vector2(_widestPadding);
        RouteIndex.Found near = Titles.Near(at - reach, at + reach);
        for (int n = 0; n < near.Count; n++) {
            int edge = near[n];
            ref readonly LayeredGraph.Edge link = ref Graph.Edges[edge];
            // A loop on a group round this one starts inside that group, where it isn't drawn.
            if (link.Skipped || link.From == group || link.To == group || (link.From == link.To && Graph.Contains(link.From, group)))
                continue;
            Vector2 half = (labelSize / 2) + new Vector2(HeaderPadding(edge));
            ReadOnlySpan<Vector2> route = LineOf(edge);
            for (int point = 1; point < route.Length; point++) {
                if (PixelRoutes.Meets(route[point - 1], route[point], at - half, at + half))
                    return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Asks for room beside a line (<see cref="GraphLayout.Node.HeaderSideRoom"/>) in each c4-beta frame whose title a line runs
    /// through and that has no place for it on either side. Returns whether there are any: the graph is then arranged anew.
    /// </summary>
    internal bool ReserveHeaderRoom(List<GraphLayout.Node> nodes) {
        bool any = false;
        IndexRoutes();
        for (int group = 0; group < _boxes.Count; group++) {
            Box box = _boxes[group];
            LayeredGraph.Item item = Graph.Items[group];
            if (!box.IsCluster || !item.Crossed || box.C4Text is null || box.LabelSize.X <= 0)
                continue;
            float middle = item.Top + 8 + (box.LabelSize.Y / 2);
            (float left, float right) = HeaderRange(box, item, default);
            if (Clear(item.Center.X) || (left <= right && (Clear(left) || Clear(right))))
                continue;
            nodes[group].HeaderSideRoom = any = true;

            bool Clear(float x) {
                return HeaderClear(group, new Vector2(x, middle), box.LabelSize);
            }
        }
        DropRoutes();
        return any;
    }

    private void DrawCluster(PixelSceneBuilder scene, int index, Vector2 shift) {
        Box box = _boxes[index];
        LayeredGraph.Item item = Graph.Items[index];
        Vector2 center = item.Center + shift, size = new(item.Width, item.Height), half = size / 2;
        if (_state13) {
            if (box.Label.Length == 0 && IsRegion(index))
                return;
            DrawStateCluster(scene, index, shift);
            return;
        }
        if (box.Text.Size.X > 0) {
            if (_c4Grid) {
                if (box.Fill is int fill)
                    scene.FillRectangle(center - half, center + half, 2.5f, fill);
                scene.StrokeRectangle(center - half, center + half, 2.5f, box.Stroke, box.Style.LineWidth(1), box.Style.StrokeDash);
            }
            else {
                // A class namespace and an ER subgraph cast the theme's shadow at every depth (diagram-class and diagram-er render/render.ts).
                if ((_class13 || _entityLines13) && CastsShadow && box.Fill is not null)
                    scene.FillShadowShape(box.Shape, center, size, null, GraphDrawing.ShadowOffset(_options.Theme), GraphDrawing.ShadowInk(_options.Theme));
                // A package's title is in a tab on top of the frame's left end (diagram-usecase render/boundaries.ts).
                Vector2 tab = box.Tab ? Vector2.Min(TabSize(box), size) : default, body = new(0, tab.Y / 2);
                PixelShapes.Draw(scene, box.Shape, center + body, size - (body * 2), box.Fill, box.Stroke, box.Style.LineWidth(1), box.Style.StrokeDash);
                if (box.Tab) {
                    box.LabelCenter = center - half + (tab / 2);
                    PixelShapes.Draw(scene, box.Shape, box.LabelCenter, tab, box.Fill, box.Stroke, box.Style.LineWidth(1), box.Style.StrokeDash);
                }
            }
            return;
        }
        // A cluster without a title is a concurrent region of a state: dashed.
        Vector2 previous = center + new Vector2(-half.X, half.Y);
        foreach (Vector2 corner in (ReadOnlySpan<Vector2>)[center - half, center + new Vector2(half.X, -half.Y), center + half, center + new Vector2(-half.X, half.Y)]) {
            scene.StrokeBezier([previous, Between.Lerp(previous, corner, 1 / 3f), Between.Lerp(previous, corner, 2 / 3f), corner], box.Stroke, PixelScene.LinePixel, true);
            previous = corner;
        }
    }

    private int StateHeaderFill(Box box) {
        // A palette slot's fill, then an authored compositeTitleBackground, is the band (diagram-state render/render.ts drawComposite).
        int stroke = box.Stroke == PixelScene.GradientOutline ? _options.Theme?.NodeStroke.Rgb ?? 0 : box.Stroke;
        if (_options.Theme?.State.CompositeSlots is { } slots && slots.TryGetValue(box.Id, out (int? Band, int Stroke) slot)) {
            if (slot.Band is int slotFill)
                return slotFill;
            stroke = slot.Stroke;
        }
        if (_options.Theme?.State.CompositeTitleFill is int band)
            return band;
        // The indigo family's box-coloured composite (any of its bodies): the box fill, or #16141f in the dark theme.
        if (_options.Theme is { Tokens.Family: ThemeFamily.Indigo } indigo && stroke == indigo.NodeStroke
            && box.Fill is int body && (body == indigo.Background || body == StateThemeColors.ModernAltComposite || body == StateThemeColors.ModernDarkComposite)) {
            return indigo.IsDark == true ? StateThemeColors.ModernDarkComposite : indigo.NodeFill.Rgb;
        }

        if (_options.Theme is { IsDark: true } dark && box.Fill == dark.Background && stroke == dark.NodeStroke)
            return 0x141422;
        if (_options.Theme is { } theme && box.Fill == theme.Background && stroke == theme.NodeStroke)
            return theme.NodeFill.Rgb;
        int fill = (box.Fill ?? _options.Theme?.Background ?? 0xffffff).Rgb, tint = 0;
        for (int channel = 0; channel <= 16; channel += 8)
            tint |= (((((fill >> channel) & 255) * 9) + ((stroke >> channel) & 255)) / 10) << channel;
        return tint;
    }

    private void DrawStateCluster(PixelSceneBuilder scene, int index, Vector2 shift) {
        Box box = _boxes[index];
        LayeredGraph.Item item = Graph.Items[index];
        Vector2 min = item.Center + shift - (new Vector2(item.Width, item.Height) / 2), max = min + new Vector2(item.Width, item.Height);
        // Without a title the band ends a quarter of its padding below the middle of the room above the content.
        float header = MathF.Min(max.Y, (box.Label.Length == 0 ? min.Y + StateRoom(StateGroupPad / 2) : box.LabelCenter.Y + (box.Text.Size.Y / 2)) + StatePad(StateTitlePad / 4)), radius = Tokens.Radius;
        int fill = (box.Fill ?? _options.Theme?.Background ?? 0xffffff).Rgb, tint = StateHeaderFill(box);
        float width = box.Style.LineWidth(Tokens.StrokeWidth);
        // A composite casts the theme's shadow at every depth (diagram-state render/render.ts drawComposite, its outer rect).
        if (CastsShadow)
            scene.FillShadowRectangle(min + GraphDrawing.ShadowOffset(_options.Theme), max + GraphDrawing.ShadowOffset(_options.Theme), radius, GraphDrawing.ShadowInk(_options.Theme));
        // The frame in the title's colour, its corners rounded, then the body over it below the title, square: so only the top corners
        // of a composite are round (diagram-state render/render.ts drawComposite).
        scene.FillRectangle(min, max, radius, tint);
        scene.StrokeRectangle(min, max, radius, box.Stroke, width, box.Style.StrokeDash);
        scene.FillRectangle(new(min.X, header), max, 0, fill);
        scene.StrokeRectangle(new(min.X, header), max, 0, box.Stroke, width, box.Style.StrokeDash);
        List<int> regions = [];
        bool plain = false;
        for (int child = 0; child < _boxes.Count; child++) {
            if (_boxes[child].Parent != index)
                continue;
            if (IsRegion(child))
                regions.Add(child);
            else
                plain = true;
        }
        if (regions.Count < 2)
            return;
        // Regions sit apart across the composite's flow, or along it where a transition between two of them stacks them. A divider
        // runs midway between two, over the whole body (diagram-state layout/layout.ts stretchRegions).
        bool down = Graph.DirectionIn(index) is FlowDirection.Down or FlowDirection.Up;
        bool across = Apart(regions, down) ? down : !down;
        if (!Apart(regions, across))
            return;
        int divider = box.Stroke == PixelScene.GradientOutline ? PixelScene.PlainOutline : box.Stroke;
        float inset = plain ? StatePad(StateGroupPad) : 0, top = box.Label.Length == 0 ? min.Y + StatePad(StateGroupPad) : header;
        for (int i = 1; i < regions.Count; i++) {
            LayeredGraph.Item first = Graph.Items[regions[i - 1]], second = Graph.Items[regions[i]];
            if (across) {
                float x = ((first.Right + second.Left) / 2) + shift.X;
                scene.StrokeLine(new(x, top + inset), new(x, max.Y - inset), divider, width, RegionDash);
            }
            else {
                float y = ((first.Bottom + second.Top) / 2) + shift.Y;
                scene.StrokeLine(new(min.X + inset, y), new(max.X - inset, y), divider, width, RegionDash);
            }
        }
    }

    /// <summary>Mermaid 13's dash between two concurrent regions (diagram-state render/render.ts <c>DIVIDER_DASH</c>).</summary>
    private static readonly StrokePattern RegionDash = new(10, 10);

    private bool IsRegion(int box) => _boxes[box].Id.StartsWith("$region", StringComparison.Ordinal);

    /// <summary>Puts regions in order from left to right, or from top to bottom, and tells whether none overlaps the next there.</summary>
    private bool Apart(List<int> regions, bool horizontal) {
        regions.Sort((a, b) => {
            Vector2 first = Graph.Items[a].Center, second = Graph.Items[b].Center;
            int order = horizontal ? first.X.CompareTo(second.X) : first.Y.CompareTo(second.Y);
            return order != 0 ? order : a.CompareTo(b);
        });
        for (int i = 1; i < regions.Count; i++) {
            LayeredGraph.Item before = Graph.Items[regions[i - 1]], after = Graph.Items[regions[i]];
            if (horizontal ? after.Left < before.Right - 0.01f : after.Top < before.Bottom - 0.01f)
                return false;
        }
        return true;
    }

    /// <summary>
    /// A node's outline width: the author's, else the theme's <c>strokeWidth</c>, requirement's border size, or the 2 px of C4's boxes
    /// and a state's end. A state's start is filled only, its edge drawn 1 px in the same ink.
    /// </summary>
    internal float OutlineWidth(int index) {
        Box box = _boxes[index];
        return box.Style.LineWidth(_requirement13 && box.Shape == ShapeKind.Class && Tokens.RequirementBorderSize is { } border ? border
            : _c4Style13 || (_state13 && box.Shape == ShapeKind.FinalState) ? 2 : _state13 && box.Shape == ShapeKind.InitialState ? 1 : Tokens.StrokeWidth);
    }

    /// <summary>A shape's outline filled; its points on this frame's stack, so that <see cref="DrawNode"/> has no <c>stackalloc</c>.</summary>
    private static void FillOutline(PixelSceneBuilder scene, ShapeKind shape, Vector2 center, Vector2 size, int fill) {
        Span<Vector2> outline = stackalloc Vector2[PixelShapes.MaxPoints];
        scene.FillPolygon(outline[..PixelShapes.Outline(shape, center, size, outline)], fill);
    }

    private void DrawNode(PixelSceneBuilder scene, int index, Vector2 shift) {
        Box box = _boxes[index];
        LayeredGraph.Item item = Graph.Items[index];
        Vector2 center = item.Center + shift, size = new(item.Width, item.Height), half = size / 2, min = center - half, max = center + half;
        float width = OutlineWidth(index);
        if (box.IsNote && _stateDiagram) {
            if (CastsShadow)
                scene.FillShadowRectangle(min + GraphDrawing.ShadowOffset(_options.Theme), max + GraphDrawing.ShadowOffset(_options.Theme), 0, GraphDrawing.ShadowInk(_options.Theme));
            if (box.Fill is { } paper)
                scene.FillRectangle(min, max, 0, paper);
            scene.StrokeRectangle(min, max, 0, box.Stroke, width);
            return;
        }
        // A class note is a plain box, shadowed as the class boxes are (diagram-class render/render.ts drawNote).
        // A use case note is the same box without a shadow, outlined 1.3 px (diagram-usecase render/metrics.ts noteStroke).
        if (box.IsNote && _notePadding is not null) {
            if (_usecase13)
                width = box.Style.LineWidth(1.3f);
            else if (CastsShadow)
                GraphDrawing.DropShadow(scene, box, _options.Theme);
            if (box.Fill is { } paper)
                scene.FillRectangle(min, max, 0, paper);
            scene.StrokeRectangle(min, max, 0, box.Stroke, width, box.Style.StrokeDash);
            return;
        }
        if (box.IsNote) {
            if (box.Fill is { } paper)
                scene.FillPolygon([min, new(max.X - Fold, min.Y), new(max.X, min.Y + Fold), max, new(min.X, max.Y)], paper);
            scene.StrokePolygon([min, new(max.X - Fold, min.Y), new(max.X, min.Y + Fold), max, new(min.X, max.Y)], box.Stroke, width);
            scene.StrokePolygon([new(max.X - Fold, min.Y), new(max.X - Fold, min.Y + Fold), new(max.X, min.Y + Fold)], box.Stroke, width);
            return;
        }
        if (box.Json is { } json) {
            DrawJsonCells(scene, box, json, min, max, width);
            return;
        }
        if (box.Picture is { } picture) {
            DrawEmbedded(scene, box, picture, center, width);
            return;
        }
        if ((_state13 && CastsShadow && box.Shape is ShapeKind.RoundedRectangle or ShapeKind.InitialState or ShapeKind.FinalState)
            || (CastsShadow && ((_mindmapEdges && box.Style.Width != 0) || ((_class13 || _requirement13) && box.Shape == ShapeKind.Class) || (_entity13 && box.Shape == ShapeKind.Entity)))) {
            GraphDrawing.DropShadow(scene, box, _options.Theme);
        }

        if (_state13 && box.Shape == ShapeKind.FinalState) {
            // The ring takes stateBkg where the author set it (diagram-state theme/table.ts).
            scene.FillEllipse(center, half, box.Fill ?? _options.Theme?.NodeFill ?? PixelScene.Backdrop);
            scene.StrokeEllipse(center, half, _options.Theme?.OutlineInk(_options.Theme.Line.Rgb) ?? box.Stroke, width, box.Style.StrokeDash);
            scene.FillEllipse(center, new(2.5f), _options.Theme?.NodeStroke ?? box.Stroke);
            scene.StrokeEllipse(center, new(2.5f), _options.Theme?.OutlineInk(_options.Theme.NodeStroke.Rgb) ?? box.Stroke, width);
            return;
        }
        if (_state13 && box.Shape == ShapeKind.InitialState) {
            // An author's stroke is its edge alone.
            scene.FillEllipse(center, half, box.Fill ?? _options.Theme?.Line ?? box.Stroke);
            scene.StrokeEllipse(center, half, box.Stroke, width, box.Style.StrokeDash);
            return;
        }
        if (PixelShapes.IsActor(box.Shape)) {
            // The figure is 2 px unless a class or style sets stroke-width (diagram-usecase render/nodes.ts). Their dashes run
            // along each part of it, as along each part of 13.0.0's one path.
            PixelShapes.Figure(scene, box.Shape, center, size, box.Fill, box.Stroke, box.Style.LineWidth(2), box.Style.StrokeDash, box.Slash);
        }
        else if (_mindmapEdges && box.Fill is int fill && box.Shape is
            PixelShapes.MindmapClassicDefault or PixelShapes.MindmapClassicRounded or PixelShapes.MindmapClassicCircle or PixelShapes.MindmapClassicHexagon or ShapeKind.Rectangle) {
            if (box.Shape == PixelShapes.MindmapClassicCircle) {
                scene.FillEllipse(center, half, fill);
            }
            else if (box.Shape == PixelShapes.MindmapClassicHexagon) {
                FillOutline(scene, box.Shape, center, size, fill);
            }
            else {
                scene.FillRectangle(min, max, box.Shape == ShapeKind.Rectangle ? 0 : 5, fill);
                if (box.Shape == PixelShapes.MindmapClassicDefault)
                    scene.StrokeLine(new(min.X, max.Y), max, box.Stroke, 3 * PixelScene.LinePixel); // the slot's cScaleInv
            }
        }
        else if (box.ArcFrame is not null) {
            if (box.Fill is int inside)
                scene.FillPolygon(box.Outline, inside);
            // The classic family draws neither with an outline (diagram-mindmap render/paint.ts).
            if (_options.Theme?.Tokens.Family != ThemeFamily.Classic && box.Style.Width != 0)
                scene.StrokePolygon(box.Outline, box.Stroke, width, box.Style.StrokeDash);
        }
        else if (EntityRows(box) is { } rows) {
            // Mermaid 13 fills the classic attribute rows in turn (diagram-er render.ts drawRows), the first odd, then draws the
            // outline and rules over them.
            PixelShapes.Draw(scene, box.Shape, center, size, box.Fill, box.Stroke, width, box.Style.StrokeDash, drawOutline: false);
            float top = min.Y + box.Text.Size.Y + (_options.Padding * 2);
            int number = 0;
            foreach (List<string[]> section in box.Sections) {
                foreach (string[] row in section) {
                    float rowHeight = EntityRowHeight(box, row);
                    scene.FillRectangle(new(min.X, top), new(max.X, MathF.Min(max.Y, top + rowHeight)), 0, number++ % 2 == 0 ? rows.Odd : rows.Even);
                    top += rowHeight;
                }
            }
            PixelShapes.Draw(scene, box.Shape, center, size, null, box.Stroke, width, box.Style.StrokeDash);
        }
        else if (_state13 && box.Shape is ShapeKind.ForkState or ShapeKind.JoinState && _options.Theme is { } bars) {
            // Mermaid 13 fills a state's bar in its fill or the line colour and outlines it 1 px in its stroke or the line colour
            // (diagram-state render/render.ts).
            int bar = (box.Fill ?? bars.Line).Rgb;
            scene.FillRectangle(min, max, 0, bar);
            if (bar != box.Stroke)
                scene.StrokeRectangle(min, max, 0, box.Stroke, box.Style.LineWidth(1), box.Style.StrokeDash);
        }
        else {
            PixelShapes.Draw(scene, box.Shape, center, size, box.Fill, box.Stroke, width, box.Style.StrokeDash, CornerRadius(box), drawOutline: !_mindmapEdges || width != 0);
        }
        // Outlined, a plain mindmap node keeps its rule but under a gradient (diagram-mindmap render/paint.ts).
        if (box.Shape == PixelShapes.MindmapFlatDefault && _options.Theme?.Gradient is null)
            scene.StrokeLine(new(min.X, max.Y), max, (box.Fill ?? 0) ^ 0xffffff, 3 * PixelScene.LinePixel);
        if (box.Slash && box.Shape == PixelShapes.Ellipse)
            PixelShapes.Slash(scene, center, size, box.Stroke, box.Style.LineWidth(1));
        if (box.Description is not null) {
            float divider = box.LabelCenter.Y + (box.Text.Size.Y / 2) + (box.DescriptionGap / 2);
            scene.StrokeLine(new(min.X, divider), new(max.X, divider), box.Stroke, width);
            return;
        }
        if (!box.HasSections)
            return;
        if (_class13 && box.Shape == ShapeKind.Class) {
            float divider = min.Y + box.Text.Size.Y + (ClassPadding * 2);
            for (int i = 0; i < box.Sections.Count; i++) {
                scene.StrokeLine(new(min.X, divider), new(max.X, divider), box.Stroke, width);
                divider += ClassSectionHeight(box, i);
            }
            return;
        }
        if (_requirement13 && box.Shape == ShapeKind.Class) {
            if (box.Sections.Count > 0) {
                float divider = min.Y + box.Text.Size.Y + 20;
                scene.StrokeLine(new(min.X, divider), new(max.X, divider), box.Stroke, width);
            }
            return;
        }
        if (_entity13 && box.Shape == ShapeKind.Entity && box.Sections.Count > 0) {
            float headerBottom = min.Y + box.Text.Size.Y + (_options.Padding * 2);
            // A rule over each row, the first one's under the header.
            float rowY = headerBottom;
            foreach (List<string[]> section in box.Sections) {
                foreach (string[] row in section) {
                    scene.StrokeLine(new(min.X, rowY), new(max.X, rowY), box.Stroke, width);
                    rowY += EntityRowHeight(box, row);
                }
            }
            float columnX = min.X;
            for (int column = 0; column + 1 < box.Columns.Length; column++) {
                if (box.Columns[column] <= 0)
                    continue;
                columnX += EntityColumnWidth(box, column, size.X);
                if (box.Columns.AsSpan(column + 1).ContainsAnyExcept(0))
                    scene.StrokeLine(new(columnX, headerBottom), new(columnX, max.Y), box.Stroke, width);
            }
            return;
        }
        float padding = TablePadding(box), y = min.Y + box.Text.Size.Y + padding;
        foreach (List<string[]> section in box.Sections) {
            scene.StrokeLine(new(min.X, y), new(max.X, y), box.Stroke, width);
            if (box.EntityGrid) {
                for (int row = 1; row < section.Count; row++) {
                    float rowY = y + (_options.Padding / 2) + (row * RowFont(box).LineHeight);
                    scene.StrokeLine(new(min.X, rowY), new(max.X, rowY), box.Stroke, width);
                }
                float columnX = min.X + _options.Padding;
                bool drawn = false;
                for (int column = 0; column < box.Columns.Length; column++) {
                    if (box.Columns[column] <= 0)
                        continue;
                    if (drawn)
                        scene.StrokeLine(new(columnX - (ColumnGap / 2), y), new(columnX - (ColumnGap / 2), max.Y), box.Stroke, width);
                    columnX += box.Columns[column] + ColumnGap;
                    drawn = true;
                }
            }
            y += (section.Count * RowFont(box).LineHeight) + padding;
        }
    }

    /// <summary>
    /// An embedded diagram's frame and the diagram in it, or its folded box, as Mermaid 13's state renderer draws them: the frame
    /// rounded by the theme's radius, shadowed, filled with the theme's background in the indigo themes; a folded box unfilled.
    /// </summary>
    private void DrawEmbedded(PixelSceneBuilder scene, Box box, EmbeddedPicture picture, Vector2 center, float width) {
        int background = (_options.Theme?.Background ?? 0xffffff).Rgb;
        if (picture.IsFolded) {
            picture.DrawFolded(scene, center, box.Stroke, width, box.Color, ThemeVariables.Mix(box.Stroke, background, 0.65));
            return;
        }
        float radius = Tokens.Radius;
        Vector2 half = picture.Size / 2;
        if (_state13 && CastsShadow)
            scene.FillShadowRectangle(center - half + GraphDrawing.ShadowOffset(_options.Theme), center + half + GraphDrawing.ShadowOffset(_options.Theme), radius, GraphDrawing.ShadowInk(_options.Theme));
        int? fill = box.FillsFrame ? background : box.Fill;
        if (fill is { } frame)
            scene.FillRectangle(center - half, center + half, radius, frame);
        scene.StrokeRectangle(center - half, center + half, radius, box.Stroke, width);
        picture.Draw(scene, center, radius, _options.Theme?.Background.Rgb);
    }

    /// <summary>
    /// The theme's ER row fills where an entity draws them: a classic theme's (<see cref="DiagramTheme.EntityRows"/>), on an
    /// entity with attributes and no fill of its own (an author's fill fills every row, diagram-er render.ts rowPaint).
    /// </summary>
    private (int Odd, int Even)? EntityRows(Box box) =>
        _entity13 && box.Shape == ShapeKind.Entity && box.Sections.Count > 0 && !box.OwnFill && _options.Theme?.EntityRows is { } rows ? rows : null;

    /// <summary>Whether a fill is more than the theme's own, which a dark item palette repeats on every node: it colours outlines only there.</summary>
    private bool OwnFill(TextColor fill) =>
        !fill.IsDefault && !(_options.Theme is { ReduxColorSlots: true, IsDark: true } theme && fill == TextColor.Of(theme.NodeFill));

    /// <summary>A state choice's rounded tips (<see cref="ThemeTokens.StateChoiceRadius"/>); null keeps every other shape's corners.</summary>
    private float? CornerRadius(Box box) => _state13 && box.Shape == ShapeKind.Decision && Tokens.StateChoiceRadius > 0 ? Tokens.StateChoiceRadius
        : box.Shape == PixelShapes.MindmapRounded ? Tokens.Radius : null;

    private void DrawText(PixelSceneBuilder scene, int index, Vector2 shift) {
        Box box = _boxes[index];
        if (box.Picture is { IsFolded: true })
            return;
        LabelDecoration decoration = box.Style.Decoration ?? LabelDecoration.None;
        bool table = box.Shape is ShapeKind.Class or ShapeKind.Entity;
        if (_requirement13 && box.Shape == ShapeKind.Class) {
            LayeredGraph.Item requirement = Graph.Items[index];
            LabelFont rowFont = RowFont(box, true);
            float rowHeight = rowFont.LineHeight;
            float center = requirement.Left + shift.X + (requirement.Width / 2);
            float rowY = requirement.Top + shift.Y + 10 + (rowHeight / 2);
            // A name whose markdown styles words in it is drawn from its runs, which carry the name's bold.
            if (box.Text.IsStyled) {
                box.Text.Draw(scene, new Vector2(center, rowY - (rowHeight / 2) + (box.Text.Size.Y / 2)), box.Color, decoration);
                rowY += box.Text.Size.Y;
            }
            for (int i = 0; i < box.Text.Lines.Count && !box.Text.IsStyled; i++) {
                string text = box.Text.Lines[i].Text;
                bool bold = i == 1;
                float width = Measure(box, text, bold, true);
                Label(scene, text, center - (width / 2), rowY, width, box.Color, bold ? decoration | LabelDecoration.Bold : decoration, rowFont);
                rowY += rowHeight;
            }
            rowY += 20;
            foreach (List<string[]> section in box.Sections) {
                foreach (string[] row in section) {
                    if (row.Length > 0 && box.CellRuns(row, 0) is { } runs) {
                        var styled = new PixelText([new PixelTextLine(runs)], rowFont, float.PositiveInfinity, false);
                        styled.Draw(scene, new Vector2(requirement.Left + shift.X + 10 + (styled.Size.X / 2), rowY), box.Color, decoration, leftAligned: true);
                    }
                    else if (row.Length > 0) {
                        Label(scene, row[0], requirement.Left + shift.X + 10, rowY, Measure(box, row[0], false, true), box.Color, decoration, rowFont);
                    }

                    rowY += rowHeight;
                }
            }
            return;
        }
        if (box.Json is { } json) {
            LayeredGraph.Item grid = Graph.Items[index];
            DrawJsonText(scene, box, json, new Vector2(grid.Left, grid.Top) + shift, grid.Width, decoration);
            return;
        }
        if (box.C4Text is { } c4Text) {
            c4Text.Draw(scene, box.LabelCenter, box.Color, decoration);
        }
        else {
            // Only a note with a fold has its text beside the middle.
            Vector2 textCenter = box.IsNote && _notePadding is null && !_stateDiagram ? box.LabelCenter - new Vector2(Fold / 2, 0) : box.LabelCenter;
            if (box.IconGlyph is { } glyph) {
                float gap = box.Text.Font.Size / 4;
                PixelIcons.Draw(scene, glyph, box.IconFace, box.Text.Font, textCenter - new Vector2(0, (box.Text.Size.Y + gap) / 2), box.Color);
                textCenter += new Vector2(0, (box.IconSize.Y + gap) / 2);
            }
            else if (box.IconText is { } iconText) {
                textCenter = PixelIcons.DrawText(scene, iconText, box.Text.Size, textCenter, PixelIcons.Round(box.Shape), box.Color);
            }

            LabelDecoration header = table && !(_entity13 && box.Shape == ShapeKind.Entity) && !box.Text.OwnsWeight ? decoration | LabelDecoration.Bold : decoration;
            // A class note's lines start at one edge, its text in the middle of the box (diagram-class render/render.ts drawNote).
            box.Text.Draw(scene, textCenter, box.Color, _classDiagram ? box.Style.Decorate(header) : header, leftAligned: box.IsNote && _class13);
        }
        if (box.Description is { } description) {
            description.Draw(scene, box.LabelCenter + new Vector2(0, ((box.Text.Size.Y + description.Size.Y) / 2) + box.DescriptionGap), box.Color, decoration);
            return;
        }
        if (!box.HasSections)
            return;
        LayeredGraph.Item item = Graph.Items[index];
        if (_class13 && box.Shape == ShapeKind.Class) {
            LabelFont rowFont = RowFont(box, true);
            float top = item.Top + shift.Y + box.Text.Size.Y + (ClassPadding * 2);
            for (int i = 0; i < box.Sections.Count; i++) {
                float rowY = top + ClassPadding + (rowFont.LineHeight / 2);
                foreach (string[] row in box.Sections[i]) {
                    LabelDecoration rowDecoration = decoration | box.RowDecoration(row);
                    if (row.Length > 0)
                        Cell(scene, box, row, 0, item.Left + shift.X + ClassPadding, rowY, box.Color, rowDecoration, classText: true);
                    rowY += rowFont.LineHeight + 3;
                }
                top += ClassSectionHeight(box, i);
            }
            return;
        }
        if (_entity13 && box.Shape == ShapeKind.Entity) {
            float rowTop = item.Top + shift.Y + box.Text.Size.Y + (_options.Padding * 2);
            // On a theme's row fill the text takes that row's ink (erRowOddTextColor, erRowEvenTextColor); an author's color stays.
            (int Odd, int Even)? fills = box.OwnColor ? null : EntityRows(box);
            int number = 0;
            foreach (List<string[]> section in box.Sections) {
                foreach (string[] row in section) {
                    int ink = fills is { } rows ? (number % 2 == 0 ? _options.Theme!.EntityRowInks.Odd : _options.Theme!.EntityRowInks.Even)
                        ?? PixelClusters.RowInk(number % 2 == 0 ? rows.Odd : rows.Even, _options.Theme!) : box.Color;
                    float x = item.Left + shift.X, rowHeight = EntityRowHeight(box, row), rowY = rowTop + (rowHeight / 2);
                    for (int i = 0; i < row.Length; i++) {
                        float columnWidth = EntityColumnWidth(box, i, item.Width);
                        // Mermaid 13 starts each cell one padding in from its column, whatever the column's width.
                        if (columnWidth > 0)
                            Cell(scene, box, row, i, x + _options.Padding, rowY, ink, decoration);
                        x += columnWidth;
                    }
                    rowTop += rowHeight;
                    number++;
                }
            }
            return;
        }
        float padding = TablePadding(box);
        float y = item.Top + shift.Y + box.Text.Size.Y + padding + ((padding + RowFont(box).LineHeight) / 2);
        foreach (List<string[]> section in box.Sections) {
            foreach (string[] row in section) {
                LabelDecoration rowDecoration = decoration | box.RowDecoration(row);
                float x = item.Left + shift.X + _options.Padding;
                for (int i = 0; i < row.Length; i++) {
                    if (box.Columns[i] <= 0)
                        continue;
                    Cell(scene, box, row, i, x, y, box.Color, rowDecoration);
                    x += box.Columns[i] + ColumnGap;
                }
                y += RowFont(box).LineHeight;
            }
            y += padding;
        }
    }

    private void Label(PixelSceneBuilder scene, string text, float x, float y, float width, int color, LabelDecoration decoration, LabelFont? font = null, LabelLink? link = null) {
        if (text.Length == 0)
            return;
        LabelFont labelFont = font ?? _options.Font;
        scene.Label(new GeometryLabel {
            X = x,
            Y = y,
            Anchor = GeometryAnchor.Start,
            Width = width,
            FontSize = labelFont.Size,
            LineHeight = labelFont.LineHeight,
            FontFamily = labelFont.Family,
            FontFace = labelFont.Face,
            Weight = labelFont.Weight,
            LetterSpacing = labelFont.LetterSpacing,
            Value = text,
            Color = color,
            Decoration = decoration,
            Link = link,
        });
    }
}
