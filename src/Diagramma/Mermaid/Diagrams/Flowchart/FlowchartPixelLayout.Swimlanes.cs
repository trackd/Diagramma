using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>
/// <c>swimlane</c> (or <c>swimlane-beta</c>): a flowchart whose topmost subgraphs are lanes beside each other, with the same ranks
/// in all of them. <see cref="LaneLayout"/> lays it out, as Mermaid 13 does; here it is drawn (diagram-flowchart src/lanes.ts).
/// </summary>
internal sealed partial class FlowchartPixelLayout {
    /// <summary>A lane's and a nested subgraph's room beside what is in it (Mermaid 13's flowchart gives its groups 20).</summary>
    private const float LanePadding = 20;
    /// <summary>A nested subgraph's room above its title and members (diagram-flowchart render/prepare.ts <c>titlePad</c>).</summary>
    private const float NestedTopPadding = 16;
    private bool _swimlanes;

    private bool IsSwimlane(int row) => Data<FlowchartDiagramData>(row).Keyword is var keyword && FlowchartParser.IsSwimlane(_document.Text(keyword));

    private Vector2 DrawSwimlanes(PixelSceneBuilder scene, string? caption, LaneTuning tuning) {
        bool across = _direction is FlowDirection.Left or FlowDirection.Right;
        int count = _boxes.Count;
        for (int i = 0; i < count; i++) {
            if (!IsLane(i))
                continue;
            // A lane takes the palette slot of its subgraph's place among all subgraphs, nested ones included (render/lanes.ts
            // drawLane: `order`, v12's declarationIndex in pre-order).
            if (PaletteSlots) {
                Box box = _boxes[i];
                box.SharedStyle = new(_options.Theme!.ClusterSlot(PaletteSlot(box.Row), _options.Theme.Style(ShapeKind.Cluster), out _).Merge(PixelClusters.TitleInk(box.SourceStyle, _options.Theme)));
            }
            // A lane without a slot is outlined in clusterBorder, never in the theme's gradient (diagram-flowchart render/render.ts laneStroke).
            else if (_boxes[i] is { Stroke: PixelScene.GradientOutline } plain) {
                plain.SharedStyle = new(plain.Style with { Stroke = TextColor.Of(_options.Theme!.ClusterStroke) });
            }
        }
        LaneDrawing lanes = ArrangeLanes(tuning);
        for (int e = 0; e < _lines.Count; e++)
            Graph.SetMarks(e, _lines[e].Start == EdgeMarker.None ? 0 : LaneLabels.Head, _lines[e].End == EdgeMarker.None ? 0 : LaneLabels.Head);
        LaneDetours.Mend(Graph, lanes, within: true);
        // The title is the flowchart's: 18 px, not bold (diagram-flowchart render/render.ts renderFlowchart placeTitle).
        bool modernTitle = _agentflowSettings is null;
        LabelFont titleFont = modernTitle ? _options.Font with { Size = _options.Font.Size * 18 / 16 } : _options.Font;
        var title = PixelText.Title(caption, _options, titleFont, float.PositiveInfinity, !modernTitle);
        float width = MathF.Max(lanes.Size.X, title?.Size.X ?? 0) + (_options.Margin * 2);
        float under = title is null ? _options.Margin : modernTitle ? _options.Margin + TitledTop(title) : _options.Margin + title.Size.Y + (_titleMargin ?? _options.Margin);
        Vector2 shift = new((width - lanes.Size.X) / 2, under), high = new(width, under + lanes.Size.Y + _options.Margin);
        Vector2[] at = lanes.At;
        foreach (ref Vector2 place in at.AsSpan())
            place += shift;
        // A box's part has its index.
        foreach (Box box in _boxes)
            scene.Part(box.IsCluster ? ScenePartKind.Group : ScenePartKind.Node, _document.Text(Data<FlowchartNodeData>(box.Row).Id).ToString(), box.Label, sourceSpan: _document.Row(box.Row).Span);
        // click links, tooltips and callbacks bind to a node in a lane as in a flowchart (render.ts: the same node writer).
        if (FlowchartInteractions.Any(_document))
            FlowchartInteractions.Attach(_document, scene, _boxes);
        // The lane the nodes in no subgraph sit in is drawn as a lane with no title, in the palette slot after every subgraph's
        // (render/lanes.ts makeLanes: `made = model.subgraphs.length`).
        int? looseFill = null;
        if (lanes.Loose is { } loose) {
            int made = 0;
            foreach (Box box in _boxes)
                made += box.IsCluster ? 1 : 0;
            SceneStyle style = _options.Theme?.Style(ShapeKind.Cluster) ?? default;
            if (PaletteSlots)
                style = _options.Theme!.ClusterSlot(made, style, out _);
            looseFill = style.Fill.IsDefault ? null : style.Fill.Paint;
            DrawLane(loose.Min + shift, loose.Max + shift, loose.TitleEnd + shift, looseFill, style.Stroke.IsDefault ? PixelScene.Foreground : style.Stroke.Paint, style);
        }
        for (int i = 0; i < count; i++) {
            if (!IsLane(i))
                continue;
            Box box = _boxes[i];
            (Vector2 min, Vector2 max) = Bounds(i);
            (Vector2 band, Vector2 bandEnd) = lanes.Titles[i] is { } place ? (place.Min + shift, place.Max + shift) : (min, max);
            DrawLane(min, max, bandEnd, box.Fill, box.Stroke, box.Style);
            box.LabelCenter = (band + bandEnd) / 2;
            box.Outline = [min, new(max.X, min.Y), max, new(min.X, max.Y)];
            scene.Area(i, min, max);
        }
        // The outer subgraphs before those in them.
        var nested = new List<(int Depth, int Box)>();
        for (int i = 0; i < count; i++) {
            if (!_boxes[i].IsCluster || Graph.Items[i].Parent < 0)
                continue;
            int depth = 0;
            for (int p = Graph.Items[i].Parent; p >= 0; p = Graph.Items[p].Parent)
                depth++;
            nested.Add((depth, i));
        }
        nested.Sort();
        foreach ((_, int i) in nested) {
            Box box = _boxes[i];
            (Vector2 min, Vector2 max) = Bounds(i);
            // A lane casts no shadow; a subgraph in one does (13.0.0's cluster rect carries var(--_ds)).
            (int Commands, int Labels) start = scene.Recorded;
            if (_options.Theme?.CastsShadow == true && box.Fill is not null)
                scene.FillShadowShape(ShapeKind.Cluster, at[i], max - min, null, GraphDrawing.ShadowOffset(_options.Theme), GraphDrawing.ShadowInk(_options.Theme));
            PixelShapes.Draw(scene, ShapeKind.Cluster, at[i], max - min, box.Fill, box.Stroke, box.Style.LineWidth(1), box.Style.StrokeDash);
            scene.Fade(start, box.Style);
            box.LabelCenter = lanes.Titles[i] is { } place ? ((place.Min + place.Max) / 2) + shift : new(at[i].X, min.Y + (NestedTopPadding / 2) + (box.Text.Size.Y / 2));
            box.Outline = [min, new(max.X, min.Y), max, new(min.X, max.Y)];
            scene.Area(i, min, max);
        }
        PointBuffer outlineBuffer = default;
        Span<Vector2> outline = outlineBuffer;
        for (int i = 0; i < count; i++) {
            if (_boxes[i].IsCluster)
                continue;
            Vector2 size = new(Graph.Items[i].Width, Graph.Items[i].Height);
            _boxes[i].Outline = outline[..Outline(_boxes[i], at[i], size, outline)].ToArray();
            _boxes[i].LabelCenter = _boxes[i].Embedded is { } picture ? picture.TitleCenter(at[i])
                : TryAsset(_boxes[i].Row, out _) ? AssetLabelCenter(_boxes[i], at[i])
                : at[i] + LabelOffset(_boxes[i], size);
        }
        foreach (Box box in _boxes) {
            foreach (Vector2 point in box.Outline)
                high = Vector2.Max(high, point + new Vector2(_options.Margin));
        }

        StepLayer? steps = StartSteps();
        List<(int Part, PixelText Text, Vector2 At, int Edge)> labels = DrawLinks(scene, lanes, shift, steps, ref high);

        for (int i = 0; i < count; i++) {
            if (_boxes[i].IsCluster)
                continue;
            (int Commands, int Labels) start = scene.Recorded;
            if (!DrawEmbedded(scene, _boxes[i], at[i]) && !DrawAsset(scene, _boxes[i], at[i])) {
                DrawNodeShadow(scene, _boxes[i], at[i], new(Graph.Items[i].Width, Graph.Items[i].Height));
                DrawBody(scene, _boxes[i], at[i], new(Graph.Items[i].Width, Graph.Items[i].Height), _boxes[i].StrokeWidth);
            }
            scene.Fade(start, _boxes[i].Style);
            scene.Area(i, _boxes[i].Outline);
        }
        foreach ((int part, PixelText text, Vector2 place, _) in labels)
            scene.Area(part, place - (text.Size / 2), place + (text.Size / 2));
        scene.MarkHere();
        // Edges pass through subgraphs in lanes, but not through their titles.
        foreach ((_, int i) in nested) {
            if (_boxes[i].Text.Size.X > 0 && _boxes[i].Style.Opacity != 0)
                PixelClusters.Behind(scene, _boxes[i].LabelCenter, _boxes[i].Text.Size, EdgeLabelPadding, PixelClusters.Ground(_boxes[i].Fill, _boxes[i].Style, _options.Theme) ?? Under(_boxes[i].LabelCenter));
        }
        // An edge label is a tag bordered in the edge's own stroke, as in a flowchart (render.ts drawEdgeLabel, D626, D627).
        foreach ((_, PixelText text, Vector2 place, int edge) in labels) {
            if (_options.Theme is { } labelTheme) {
                float scale = _options.Font.Size / 16;
                int stroke = (_linkStyles[edge].Style.Stroke.IsDefault ? labelTheme.Line : _linkStyles[edge].Style.Stroke.Paint).Rgb;
                GraphDrawing.LabelFrame(scene, place, text.Size, scale, (labelTheme.EdgeLabelBackground ?? labelTheme.Background).Rgb, stroke, scale);
            }
            else {
                PixelClusters.Behind(scene, place, text.Size, EdgeLabelPadding, Under(place));
            }
        }
        title?.Draw(scene, new(width / 2, _options.Margin + (title.Size.Y / 2)), (_options.Theme?.Heading ?? _options.Theme?.Title ?? PixelScene.Foreground).Rgb, modernTitle ? LabelDecoration.None : LabelDecoration.Bold);
        for (int i = 0; i < _boxes.Count; i++) {
            Box box = _boxes[i];
            (int Commands, int Labels) start = scene.Recorded;
            if (across && IsLane(i) && box.Text.IsStyled) {
                box.Text.DrawTurned(scene, box.LabelCenter, box.Color, box.Style.Decoration ?? LabelDecoration.None, -90);
            }
            else if (across && IsLane(i)) {
                LabelFont font = box.Text.Font;
                float lineHeight = font.LineHeight;
                float x = box.LabelCenter.X - ((box.Text.Lines.Count - 1) * lineHeight / 2);
                foreach ((string text, float textWidth) in box.Text.Lines) {
                    if (text.Length > 0) {
                        scene.Label(new GeometryLabel {
                            X = x,
                            Y = box.LabelCenter.Y,
                            Anchor = GeometryAnchor.Middle,
                            Width = textWidth,
                            FontSize = font.Size,
                            LineHeight = lineHeight,
                            FontFamily = font.Family,
                            FontFace = font.Face,
                            Weight = font.Weight,
                            LetterSpacing = font.LetterSpacing,
                            Value = text,
                            Color = box.Color,
                            Decoration = box.Style.Decoration ?? LabelDecoration.None,
                            Rotation = -90,
                        });
                    }
                    x += lineHeight;
                }
            }
            else {
                box.Text.Draw(scene, box.LabelCenter, box.Shape == ShapeKind.Text || PixelShapes.IsBrace(box.Shape) ? LabelInk(box, Under(box.LabelCenter)) : box.Color, box.Style.Decoration ?? LabelDecoration.None);
            }

            scene.Fade(start, box.Style);
        }
        foreach ((_, PixelText text, Vector2 place, int edge) in labels) {
            (int Commands, int Labels) start = scene.Recorded;
            text.Draw(scene, place, (_linkStyles[edge].Style.Color.IsDefault ? _options.Theme?.EdgeLabelText ?? PixelScene.Foreground : _linkStyles[edge].Style.Color.Paint).Rgb, _linkStyles[edge].Style.Decoration ?? LabelDecoration.None);
            scene.Fade(start, _linkStyles[edge].Style, line: true);
        }
        for (int i = 0; i < count; i++)
            _boxes[i].Embedded?.AddParts(scene, at[i]);
        if (steps is not null)
            DrawSteps(scene, steps, Vector2.Zero, at);
        return high;

        (Vector2 Min, Vector2 Max) Bounds(int box) {
            return (at[box] - (lanes.Sizes[box] / 2), at[box] + (lanes.Sizes[box] / 2));
        }

        void DrawLane(Vector2 min, Vector2 max, Vector2 titleEnd, int? fill, int stroke, SceneStyle style) {
            (int Commands, int Labels) start = scene.Recorded;
            PixelShapes.Draw(scene, ShapeKind.Cluster, (min + max) / 2, max - min, fill, stroke, style.LineWidth(1), style.StrokeDash);
            scene.StrokeLine(across ? new(titleEnd.X, min.Y) : new(min.X, titleEnd.Y), across ? new(titleEnd.X, max.Y) : new(max.X, titleEnd.Y), stroke, style.LineWidth(1));
            scene.Fade(start, style);
        }

        int Under(Vector2 point) {
            for (int i = 0; i < count; i++) {
                if (IsLane(i) && Bounds(i) is var (min, max) && Vector2.Clamp(point, min, max) == point)
                    return _boxes[i].Fill ?? PixelScene.Backdrop;
            }

            return lanes.Loose is { } around && Vector2.Clamp(point, around.Min + shift, around.Max + shift) == point ? looseFill ?? PixelScene.Backdrop : PixelScene.Backdrop;
        }
    }

    private bool IsLane(int box) => _boxes[box].IsCluster && Graph.Items[box].Parent < 0;

    /// <summary>Lays the lanes out as Mermaid 13 does; where that is wider than the room there is, closer together and with narrower labels.</summary>
    private LaneDrawing ArrangeLanes(LaneTuning tuning) {
        // Many links between two boxes get their labels side by side across the lane, most of them far from any link. Those are
        // laid out with room for the labels between the boxes, and the labels then set on the links. Where the labels are far
        // too many for their boxes that is known before; else the first layout shows it.
        _bareLabels = LabelsOffTheirLinks(null, out Vector2[]? labelSizes);
        long steps = LaneWork.Spent;
        LaneDrawing lanes = Arranged(_options.NodeSpacing, _options.RankSpacing);
        steps = LaneWork.Spent - steps;
        if (_bareLabels is null && LaneWork.Affords(steps) && (_bareLabels = LabelsOffTheirLinks(lanes, out labelSizes)) is not null)
            lanes = Arranged(_options.NodeSpacing, _options.RankSpacing);
        // A drawing whose routes took most of the work budget stays as wide as it is, rather than lose them.
        if (_options.Width is not float available || lanes.Size.X + (2 * _options.Margin) <= available || !LaneWork.Affords(steps))
            return lanes;
        // As many boxes stand beside each other as there are lanes, or ranks.
        bool across = _direction is FlowDirection.Left or FlowDirection.Right;
        int beside = Math.Max(1, lanes.Lanes.Length);
        if (across) {
            var places = new HashSet<float>();
            for (int i = 0; i < _boxes.Count; i++) {
                if (!_boxes[i].IsCluster)
                    places.Add(lanes.At[i].X);
            }

            beside = Math.Max(1, places.Count);
        }
        // Spacing the diagram or the host asks for stays.
        float node = !across && _options.NodeSpacing == DefaultSpacing ? LaneLayout.CloseNodes : _options.NodeSpacing, rank = across && _options.RankSpacing == DefaultSpacing ? LaneLayout.CloseRanks : _options.RankSpacing;
        LaneDrawing close = node == _options.NodeSpacing && rank == _options.RankSpacing ? lanes : Arranged(node, rank, tight: true);
        if (close.Size.X < lanes.Size.X)
            lanes = close;
        for (int round = 0; round < 4 && LaneWork.Affords(2 * steps) && lanes.Size.X + (2 * _options.Margin) is var wide && wide > available; round++) {
            float widest = 0;
            for (int i = 0; i < _boxes.Count; i++) {
                if (!_boxes[i].IsCluster)
                    widest = MathF.Max(widest, _boxes[i].Text.Size.X);
            }

            float wrap = widest - ((wide - available) / beside);
            bool narrower = false;
            for (int i = 0; i < _boxes.Count; i++)
                narrower |= RewrapSwimlaneNode(i, wrap);
            if (!narrower)
                break;
            lanes = Arranged(node, rank, tight: true);
        }
        // The room for labels between two boxes is a guess on the safe side. With less of it the lanes grow no taller, as the links
        // lie as they lie, so that it only shrinks as far as no label covers another.
        if (_bareLabels is not null && lanes.Size.X + (2 * _options.Margin) > available) {
            Vector2[] all = labelSizes!;
            LaneDrawing wide = lanes;
            float longest = 1, over = lanes.Size.X + (2 * _options.Margin) - available;
            foreach (Vector2 size in all)
                longest = MathF.Max(longest, size.X);
            // First what would just fit, then a quarter of the way back, and so on.
            float least = MathF.Max(0.5f, 1 - ((over + 1) / longest));
            for (int tried = 0; tried < 4 && lanes == wide && longest > 1 && LaneWork.Affords(3 * steps); tried++) {
                float part = least + ((1 - least) * tried / 4);
                labelSizes = new Vector2[all.Length];
                for (int e = 0; e < all.Length; e++)
                    labelSizes[e] = _bareLabels[e] && all[e].X > 1 ? all[e] with { X = MathF.Max(1, all[e].X * part) } : all[e];
                LaneDrawing less = Arranged(node, rank, tight: true);
                if (less.Size.X < lanes.Size.X && ShowsAllLabels(less))
                    lanes = less;
            }
            if (lanes != wide)
                return lanes;
            labelSizes = all;
        }
        // No closer than it has to be: the width grows evenly with the gaps.
        float left = MathF.Floor(available - (2 * _options.Margin)) - 1 - lanes.Size.X;
        if (left > available * 0.1f && LaneWork.Affords(3 * steps)) {
            LaneDrawing roomy = Arranged(_options.NodeSpacing, _options.RankSpacing, tight: true);
            float more = roomy.Size.X - lanes.Size.X;
            if (more > left)
                roomy = Arranged(node + ((_options.NodeSpacing - node) * left / more), rank + ((_options.RankSpacing - rank) * left / more), tight: true);
            if (roomy.Size.X > lanes.Size.X && roomy.Size.X + (2 * _options.Margin) <= available)
                lanes = roomy;
        }
        return lanes;

        LaneDrawing Arranged(float nodeGap, float rankGap, bool tight = false) {
            var items = new LaneItem[_boxes.Count];
            for (int i = 0; i < items.Length; i++) {
                Box box = _boxes[i];
                items[i] = box.IsCluster ? new(new(LanePadding, NestedTopPadding, LanePadding, LanePadding), box.Text.Size, LaneShape.Flat, false)
                    : new(default, default, LaneShapeOf(box.Shape), DrawsBox(box.Shape));
            }
            return LaneLayout.Arrange(Graph, items, _direction, nodeGap, rankGap, tuning, lane => Name(lane).ToString(), (a, b) => Name(a).SequenceCompareTo(Name(b)), tight: tight, labelSizes: labelSizes);
        }

        ReadOnlySpan<char> Name(int box) {
            return _document.Text(Data<FlowchartNodeData>(_boxes[box].Row).Id);
        }
    }

    /// <summary>Whether no label of a drawing would cover another, a node or a title.</summary>
    private bool ShowsAllLabels(LaneDrawing lanes) {
        Vector2[] kept = [.. lanes.Labels], places = LabelPlaces(lanes, Vector2.Zero), sizes = LabelSizes(lanes);
        List<(Vector2 Min, Vector2 Max)> boxes = LabelObstacles(lanes, Vector2.Zero);
        bool all = true;
        for (int e = 0; e < places.Length && all; e++)
            all = sizes[e] == Vector2.Zero || LaneLabels.IsFree(places, sizes, boxes, e, e);
        kept.CopyTo(lanes.Labels, 0);
        return all;
    }

    /// <summary>The links whose labels the layout does not place, null for none.</summary>
    private bool[]? _bareLabels;

    /// <summary>
    /// The links between two boxes of which one has a label that does not touch its line; null for none. Before there are
    /// <paramref name="lanes"/>, those between two boxes with <see cref="ManyLabels"/> labels or more, which side by side
    /// are over <see cref="ManyBreadths"/> times as wide as the boxes. In <paramref name="sizes"/> the first of them has a label as
    /// long, along the flow, as all of theirs in rows as wide as the boxes, and the others none. Between two lanes the links run
    /// across the flow, and spread out round the boxes: there the label is as long as a square of them all would be, or so.
    /// </summary>
    private bool[]? LabelsOffTheirLinks(LaneDrawing? lanes, out Vector2[]? sizes) {
        sizes = null;
        Dictionary<(int, int), (int Count, int First, Vector2 Size)>? pairs = null;
        ReadOnlySpan<LayeredGraph.Edge> edges = Graph.Edges;
        if (lanes is null && !(edges.Length >= ManyLabels && FindMany(edges, Graph.Items)))
            return null;
        for (int e = 0; e < edges.Length && lanes is not null; e++) {
            if (edges[e].HasLabel && lanes.Routes[e].Count > 1 && !Touches(lanes.Routes[e], lanes.Labels[e], new Vector2(edges[e].LabelWidth, edges[e].LabelHeight)))
                (pairs ??= [])[Pair(edges[e])] = (0, e, default);
        }

        if (pairs is null)
            return null;
        bool[] bare = new bool[edges.Length];
        sizes = new Vector2[edges.Length];
        for (int e = 0; e < bare.Length; e++) {
            sizes[e] = new(edges[e].LabelWidth, edges[e].LabelHeight);
            if (!edges[e].HasLabel || !pairs.TryGetValue(Pair(edges[e]), out (int Count, int First, Vector2 Size) pair))
                continue;
            bare[e] = true;
            pairs[Pair(edges[e])] = (pair.Count + 1, Math.Min(pair.First, e), Vector2.Max(pair.Size, sizes[e]));
            sizes[e] = default;
        }
        bool sideways = _direction is FlowDirection.Left or FlowDirection.Right;
        // Labels keep to their own links, so that they do not fill the rows.
        const float Loose = 1.2f;
        foreach (((int from, int to), (int links, int first, Vector2 size)) in pairs) {
            // Links from lane to lane run across the flow, and as many of them round the boxes as between them.
            bool apart = (sideways || links >= ManyLabels) && LaneOf(from) != LaneOf(to), across = sideways != apart;
            Vector2 box = Vector2.Min(new(Graph.Items[from].Width, Graph.Items[from].Height), new(Graph.Items[to].Width, Graph.Items[to].Height)), one = size + new Vector2(LabelGap);
            (float breadth, float wide, float tall) = across ? (box.Y, one.Y, one.X) : (box.X, one.X, one.Y);
            float length = (links / MathF.Max(1, breadth / wide) * tall * Loose) + (2 * LabelHeadRoom);
            if (apart)
                length = MathF.Min(length, (2 + MathF.Min(0.5f, links / 400f)) * MathF.Sqrt(links) * tall);
            // Lanes below each other lie as far apart as what is in them is long, not high.
            sizes[first] = across || sideways ? new(length, 1) : new(1, length);
        }
        return bare;

        int LaneOf(int box) {
            while (Graph.Items[box].Parent is >= 0 and var parent)
                box = parent;
            return _boxes[box].IsCluster ? box : -1;
        }

        bool FindMany(ReadOnlySpan<LayeredGraph.Edge> edges, ReadOnlySpan<LayeredGraph.Item> items) {
            bool sideways = _direction is FlowDirection.Left or FlowDirection.Right;
            Dictionary<(int, int), (int Count, float Breadth)>? all = null;
            for (int e = 0; e < edges.Length; e++) {
                if (edges[e].HasLabel && edges[e].From != edges[e].To && !_boxes[edges[e].From].IsCluster && !_boxes[edges[e].To].IsCluster) {
                    (int count, float breadth) = (all ??= []).GetValueOrDefault(Pair(edges[e]));
                    all[Pair(edges[e])] = (count + 1, breadth + (sideways ? edges[e].LabelHeight : edges[e].LabelWidth));
                }
            }

            foreach (((int from, int to), (int count, float breadth)) in all ?? []) {
                if (count >= ManyLabels && breadth > ManyBreadths * (sideways ? MathF.Max(items[from].Height, items[to].Height) : MathF.Max(items[from].Width, items[to].Width)))
                    (pairs ??= [])[(from, to)] = (0, int.MaxValue, default);
            }

            return pairs is not null;
        }

        static (int, int) Pair(in LayeredGraph.Edge edge) {
            return (Math.Min(edge.From, edge.To), Math.Max(edge.From, edge.To));
        }

        static bool Touches(List<Vector2> route, Vector2 at, Vector2 size) {
            Vector2 min = at - (size / 2), max = at + (size / 2);
            for (int i = 1; i < route.Count; i++) {
                (Vector2 low, Vector2 high) = (Vector2.Min(route[i - 1], route[i]), Vector2.Max(route[i - 1], route[i]));
                if (low.X <= max.X && high.X >= min.X && low.Y <= max.Y && high.Y >= min.Y)
                    return true;
            }
            return false;
        }
    }

    /// <summary>So many labels between two boxes, so many times as wide as those, stand off their links whatever else is drawn.</summary>
    private const int ManyLabels = 12, ManyBreadths = 3;

    /// <summary>What stays clear between labels set on their links, and before a link's end.</summary>
    private const float LabelGap = 4, LabelHeadRoom = 16;

    /// <summary>
    /// Sets the labels the layout left out on their links, one after the other: from the middle of the longest run outward, first
    /// with the line through the middle of the label, then near its edge, where it covers no other label, node, title or lane's border.
    /// </summary>
    private void SetBareLabels(LaneDrawing lanes, Vector2 shift, Vector2[] places, Vector2[] sizes, List<(Vector2 Min, Vector2 Max)> boxes) {
        const float Step = 3;
        // What is left of the allowance, and a quarter more where the routes took all of it: labels in a heap are of no use.
        long most = LaneWork.Spent + (LaneWork.Granted(_boxes.Count, sizes.Length) / 4);
        var own = new Vector2[sizes.Length];
        var taken = new List<(float From, float Until)>();
        for (int e = 0; e < sizes.Length; e++) {
            if (_bareLabels![e])
                (own[e], sizes[e]) = (sizes[e], default);
        }

        for (int e = 0; e < sizes.Length; e++) {
            if (own[e] == Vector2.Zero)
                continue;
            List<Vector2> route = lanes.Routes[e];
            sizes[e] = own[e] + new Vector2(LabelGap);
            if (!Along(route, out Vector2 middle)) {
                // No place with room round it: one that only covers nothing.
                sizes[e] = own[e];
                if (!Along(route, out _))
                    places[e] = middle;
            }
            sizes[e] = own[e];

            bool Along(List<Vector2> route, out Vector2 middle) {
                middle = default;
                float shorter = float.PositiveInfinity;
                for (int tried = 1; tried < route.Count; tried++) {
                    // The next longest run.
                    int run = 0;
                    float length = -1;
                    for (int i = 1; i < route.Count; i++) {
                        if (Vector2.Distance(route[i - 1], route[i]) is var one && one > length && one < shorter)
                            (run, length) = (i, one);
                    }

                    if (run == 0)
                        return false;
                    shorter = length;
                    Vector2 way = (route[run] - route[run - 1]) / MathF.Max(length, 0.001f), across = new(-way.Y, way.X), at = (route[run - 1] + route[run]) / 2;
                    if (tried == 1)
                        middle = at;
                    float room = (length / 2) - LabelHeadRoom - (Vector2.Dot(own[e], Vector2.Abs(way)) / 2), aside = (Vector2.Dot(own[e], Vector2.Abs(across)) / 2) - 3;
                    for (int row = 0; row < 3; row++) {
                        if (LaneWork.Spent >= most && !LaneWork.Affords(0))
                            return false;
                        if (Nearest(at + (across * (aside * (row == 0 ? 0 : row == 1 ? 1 : -1))), way, room))
                            return true;
                    }
                }
                return false;
            }

            // The free place nearest to a point along a run, in whole steps. What lies in the way is passed in one go, not step by step.
            bool Nearest(Vector2 at, Vector2 way, float room) {
                taken.Clear();
                for (int other = 0; other < places.Length; other++) {
                    if (other != e && sizes[other] != Vector2.Zero)
                        Take(places[other], sizes[other]);
                }

                foreach ((Vector2 min, Vector2 max) in boxes)
                    Take((min + max) / 2, max - min);
                LaneWork.Spend(places.Length + boxes.Count);
                taken.Sort();
                float back = Free(at, way, room);
                for (int i = 0; i < taken.Count; i++)
                    taken[i] = (-taken[i].Until, -taken[i].From);
                taken.Sort();
                float ahead = back;
                back = Free(at, -way, room);
                if (!float.IsFinite(MathF.Min(ahead, back)))
                    return false;
                places[e] = back <= ahead && back > 0 ? at - (way * back) : at + (way * ahead);
                return true;

                void Take(Vector2 middle, Vector2 size) {
                    Vector2 off = middle - at, half = (size + sizes[e]) / 2;
                    if (MathF.Abs(Vector2.Dot(off, new(-way.Y, way.X))) >= Vector2.Dot(half, Vector2.Abs(new(-way.Y, way.X))))
                        return;
                    float along = Vector2.Dot(off, way), reach = Vector2.Dot(half, Vector2.Abs(way));
                    if (along - reach < room && along + reach > -room)
                        taken.Add((along - reach, along + reach));
                }
            }

            float Free(Vector2 at, Vector2 way, float room) {
                int next = 0;
                for (int step = 0; step * Step <= room;) {
                    float far = step * Step;
                    while (next < taken.Count && taken[next].Until <= far)
                        next++;
                    // A short one may end inside a longer one that began before it.
                    int by = next;
                    while (by < taken.Count && taken[by].From < far && taken[by].Until <= far)
                        by++;
                    if (by < taken.Count && taken[by].From < far) {
                        step = Math.Max(step + 1, (int)MathF.Ceiling((taken[by].Until - 0.01f) / Step));
                        continue;
                    }
                    places[e] = at + (way * far);
                    if (InsideOneLane(places[e], own[e]) && LaneLabels.IsFree(places, sizes, boxes, e, e))
                        return far;
                    step++;
                }
                return float.PositiveInfinity;
            }
        }

        bool InsideOneLane(Vector2 at, Vector2 size) {
            foreach (int lane in lanes.Lanes) {
                (Vector2 min, Vector2 max) = lane >= 0 ? (lanes.At[lane] - (lanes.Sizes[lane] / 2), lanes.At[lane] + (lanes.Sizes[lane] / 2))
                    : lanes.Loose is { } loose ? (loose.Min + shift, loose.Max + shift) : default;
                if (Vector2.Clamp(at, min + (size / 2), Vector2.Max(min + (size / 2), max - (size / 2))) == at)
                    return true;
            }
            return false;
        }
    }

    /// <summary>The spacing of nodes and of ranks where neither the diagram nor the host sets one.</summary>
    private const float DefaultSpacing = 50;

    /// <summary>What the lanes engine reads of an agentflow's boxes, whose flows it places as lanes that are drawn as the frames they are.</summary>
    private LaneItem[] LaneFacts() {
        var facts = new LaneItem[_boxes.Count];
        for (int i = 0; i < facts.Length; i++) {
            Box box = _boxes[i];
            if (!box.IsCluster) {
                facts[i] = new(default, default, LaneShapeOf(box.Shape), DrawsBox(box.Shape));
                continue;
            }
            bool titled = box.Text.Size.X > 0;
            Insets around = Graph.Items[i].Insets;
            facts[i] = new(around with { Top = titled ? MathF.Max(0, around.Top - box.Text.Size.Y) : around.Top }, titled ? box.Text.Size : default, LaneShape.Flat, false,
                titled ? around.Top : 0);
        }
        return facts;
    }

    private static LaneShape LaneShapeOf(ShapeKind shape) => shape switch {
        ShapeKind.Decision => LaneShape.Diamond,
        ShapeKind.Hexagon or PixelShapes.Mermaid13Hexagon or PixelShapes.NotchedPentagon => LaneShape.Hexagon,
        _ => LaneShape.Flat,
    };

    /// <summary>Whether a shape's outline is its box (core/src/layout/swimlane/direction/edgeEndCrop.ts).</summary>
    private static bool DrawsBox(ShapeKind shape) => shape is ShapeKind.Rectangle or ShapeKind.Subroutine or PixelShapes.LinedRectangle or PixelShapes.TaggedRectangle or PixelShapes.DividedRectangle
        or PixelShapes.WindowPane or PixelShapes.Datastore;

    /// <summary>Wraps a node's label to a width, without changing its font; false where that makes it no narrower.</summary>
    private bool RewrapSwimlaneNode(int index, float target) {
        Box box = _boxes[index];
        // An embedded diagram keeps the size of its picture: its title is not wrapped into a smaller frame.
        if (box.IsCluster || box.Embedded is not null || box.Text.IsStyled || box.Label.Length == 0 || PixelShapes.IsSymbol(box.Shape))
            return false;
        // Wrapping cannot narrow a box already held at its authored minimum.
        if (_minimumNodeWidth is float minimum && box.Text.Size.X <= minimum)
            return false;
        float referenceWrap = _wrappingWidth == 0 ? 200 : _wrappingWidth ?? 120;
        float wrap = MathF.Min(_options.HasWrapWidth ? MathF.Min(_options.WrapWidth, referenceWrap) : referenceWrap, MathF.Max(box.Text.Font.Size * 3, target));
        bool bold = ((box.Style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
        PixelText text = box.Text.Size.X <= wrap ? box.Text
            : new PixelText(box.Label.AsMemory(), box.Text.Font, wrap, bold);
        Vector2 size = TryAsset(box.Row, out MetadataAsset asset) ? AssetNodeSize(asset, text, box.Label.Length > 0)
            : NodeSize(box.Shape, text.Size, true, wrap);
        if (box.IsCollapsed)
            size = CardSize(text.Size);
        else if (box.IsRefdoc)
            size.X += RefdocRule;
        if (size.X >= Graph.Items[index].Width - 0.01f)
            return false;
        box.Text = text;
        if (box.CloudFrame is not null)
            box.CloudFrame = CloudFrame(text.Size, true, wrap);
        Graph.SetSize(index, size);
        return true;
    }

    /// <summary>Draws the links along their routes, which end on the boxes, on to the nodes' own outlines; returns their labels.</summary>
    private List<(int Part, PixelText Text, Vector2 At, int Edge)> DrawLinks(PixelSceneBuilder scene, LaneDrawing lanes, Vector2 shift, StepLayer? steps, ref Vector2 high) {
        List<List<Vector2>> routes = lanes.Routes;
        for (int e = 0; e < routes.Count; e++) {
            List<Vector2> route = routes[e];
            if (_lines[e].Stroke == FlowchartEdgeStroke.Invisible && _lines[e].Text is null) {
                route.Clear();
                continue;
            }
            foreach (ref Vector2 point in CollectionsMarshal.AsSpan(route))
                point += shift;
            if (route.Count < 2)
                continue;
            route[0] = OnOutline(_boxes[Graph.Edges[e].From], lanes.At[Graph.Edges[e].From], route[0], route[1]);
            route[^1] = OnOutline(_boxes[Graph.Edges[e].To], lanes.At[Graph.Edges[e].To], route[^1], route[^2]);
        }
        Vector2[] places = LabelPlaces(lanes, shift);
        // An invisible link has its label, but no line.
        for (int e = 0; e < routes.Count; e++) {
            if (_lines[e].Stroke == FlowchartEdgeStroke.Invisible && routes[e].Count > 1)
                routes[e].Clear();
        }

        string? hopStyle = ThemeReader.SwimlaneLineHops(_document);
        Hops? hops = hopStyle is null ? null : new Hops(LineHops.Find(routes), hopStyle == "gap");
        var labels = new List<(int, PixelText, Vector2, int)>();
        var curve = new List<Vector2>();
        for (int e = 0; e < _lines.Count; e++) {
            (int from, int to) = (Graph.Edges[e].From, Graph.Edges[e].To);
            if (routes[e].Count < 2) {
                if (_lines[e].Stroke == FlowchartEdgeStroke.Invisible && _lines[e].Text is { } alone)
                    labels.Add((scene.Part(ScenePartKind.Edge, _lines[e].Id, _lines[e].Label, from, to, false, _document.Row(EdgeRow(e)).Span), alone, places[e], e));
                continue;
            }
            hops?.Edge = e;
            SceneStyle style = _linkStyles[e].Style;
            StrokePattern? pattern = EdgePattern(e);
            int part = scene.Part(ScenePartKind.Edge, _lines[e].Id, _lines[e].Label, from, to, _lines[e].Start != _lines[e].End, _document.Row(EdgeRow(e)).Span);
            (int Commands, int Labels) start = scene.Recorded;
            PixelRouter.Draw(scene, routes[e], _lines[e].Start, _lines[e].End, style.Stroke.IsDefault ? PixelScene.Foreground : style.Stroke.Paint,
                LineWidth(e), pattern is not null, from == to ? EdgeCurve.RoundedOrthogonal : _linkStyles[e].Curve, curve, pattern, PixelEdges.DefaultCornerRadius, hops, _options.Theme, roomyCorners: true, headFill: HeadFill(e));
            scene.Fade(start, style, line: true);
            scene.Curve(part, CollectionsMarshal.AsSpan(curve));
            foreach (Vector2 point in curve)
                high = Vector2.Max(high, point + new Vector2(_options.Margin));
            if (_lines[e].Text is { } text)
                labels.Add((part, text, places[e], e));
            if (steps is not null)
                AddStepEdge(steps, e, CollectionsMarshal.AsSpan(routes[e]), Vector2.Zero, _lines[e].Text is null ? null : labels[^1].Item3);
        }
        return labels;
    }

    /// <summary>A link's end led from the side of a node's box straight on to the outline drawn in it.</summary>
    private static Vector2 OnOutline(Box box, Vector2 middle, Vector2 end, Vector2 before) {
        Vector2 way = end - before;
        if (box.IsCluster || way == Vector2.Zero)
            return end;
        Vector2 inside = MathF.Abs(way.X) > MathF.Abs(way.Y) ? new(middle.X, end.Y) : new(end.X, middle.Y);
        return Vector2.Dot(inside - end, way) < 0 ? end : PixelShapes.Clip(box.Outline, end - (Vector2.Normalize(way) * 1), inside);
    }

    /// <summary>
    /// Where the links' labels stand: as Mermaid 13 puts them, but for two that would cover each other. Those move apart along
    /// their links, each by half; where that is not free, the later one goes to a clear place on its own link, if there is one.
    /// One that would hide its link stands beside it, and one on another link's line where it is clear of it.
    /// </summary>
    private Vector2[] LabelPlaces(LaneDrawing lanes, Vector2 shift) {
        Vector2[] places = lanes.Labels;
        Vector2[] sizes = LabelSizes(lanes);
        foreach (ref Vector2 place in places.AsSpan())
            place += shift;
        List<(Vector2 Min, Vector2 Max)>? boxes = null;
        if (_bareLabels is not null)
            SetBareLabels(lanes, shift, places, sizes, boxes = LabelObstacles(lanes, shift));
        Func<List<(Vector2 Min, Vector2 Max)>> obstacles = () => LabelObstacles(lanes, shift);
        LaneLabels.Part(Graph, lanes.Routes, places, sizes, _bareLabels, boxes, obstacles);
        LaneLabels.Beside(Graph, lanes.Routes, places, sizes, _bareLabels, boxes, obstacles);
        LaneLabels.OffOthers(Graph, lanes, places, sizes, obstacles);
        return places;
    }

    /// <summary>The size of each link's label with its frame, zero for none.</summary>
    private Vector2[] LabelSizes(LaneDrawing lanes) {
        var sizes = new Vector2[lanes.Routes.Count];
        for (int e = 0; e < sizes.Length; e++) {
            if (_lines[e].Text is { } text && lanes.Routes[e].Count > 1)
                sizes[e] = text.Size + (_options.Theme is null ? new Vector2(EdgeLabelPadding * 2) : GraphDrawing.LabelFramePadding(_options.Font.Size / 16));
        }

        return sizes;
    }

    /// <summary>What a link's label may not cover besides another: the nodes and the titles.</summary>
    private List<(Vector2 Min, Vector2 Max)> LabelObstacles(LaneDrawing lanes, Vector2 shift) {
        var boxes = new List<(Vector2 Min, Vector2 Max)>(_boxes.Count);
        for (int i = 0; i < _boxes.Count; i++) {
            if (!_boxes[i].IsCluster)
                boxes.Add((lanes.At[i] - (lanes.Sizes[i] / 2), lanes.At[i] + (lanes.Sizes[i] / 2)));
            else if (lanes.Titles[i] is { } title && _boxes[i].Text.Size.X > 0)
                boxes.Add((title.Min + shift, title.Max + shift));
        }
        return boxes;
    }

    private int EdgeRow(int edge) => _edgeRows[edge];
}
