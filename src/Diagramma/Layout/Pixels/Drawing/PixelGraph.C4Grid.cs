using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Drawing;

// The C4 grid: shapes and boundaries in rows, as Mermaid 13 places them.
internal sealed partial class PixelGraph {
    /// <summary>
    /// What the stages of <see cref="PlaceC4Grid"/> hand on: the members' groups, sizes and places, the relationships
    /// between the same two boxes, and the routes.
    /// </summary>
    private struct C4GridState {
        internal int Count, ShapesPerRow, BoundariesPerRow;
        internal List<int>[] Children;
        internal Vector2[] Positions, Sizes, Centers;
        internal FlowDirection[] Directions;
        internal Dictionary<(int, int), float>? LabelGaps;
        internal Dictionary<(int, int), C4Between> Pairs;
        internal C4Router.Box[] Boxes;
        internal bool[] Clusters;
        internal List<C4Router.Box> Titles;
        internal C4Router Router;
        internal C4Router.Path[] Paths;
        internal (bool Spaced, C4RelationLabels.Stagger Stagger)[] Places;
        internal List<List<Vector2>> Routes;
    }

    /// <summary>The relationships between the same two boxes: the first one's start, their largest label, and the widest of every other one.</summary>
    private struct C4Between {
        internal int Count, Placed, From;
        internal Vector2 Label;
        internal float Even, Odd;
    }

    private bool PlaceC4Grid(int shapesPerRow, int boundariesPerRow) {
        int count = _boxes.Count;
        if (!LayoutBudget.Fits(count, _options.MaxVertices))
            return false;
        var state = new C4GridState { Count = count, ShapesPerRow = shapesPerRow, BoundariesPerRow = boundariesPerRow };
        C4Members(ref state);
        C4Arrange(ref state);
        C4Routers(ref state);
        bool routed = C4Route(ref state);
        state.Router.Release();
        if (!routed)
            return false;
        Vector2[] labels = C4Labels(ref state);
        return Graph.PlaceFlatRoutes(state.Routes, C4Edge(), _options.MaxVertices, labels);
    }

    /// <summary>The members' groups, flows and sizes, and the room labels need between two members.</summary>
    private void C4Members(ref C4GridState state) {
        int count = state.Count;
        List<int>[] children = state.Children = new List<int>[count + 1];
        for (int i = 0; i < children.Length; i++)
            children[i] = [];
        for (int i = 0; i < count; i++)
            children[_boxes[i].Parent < 0 ? count : _boxes[i].Parent].Add(i);
        state.Positions = new Vector2[count];
        Vector2[] sizes = state.Sizes = new Vector2[count];
        FlowDirection[] directions = state.Directions = new FlowDirection[count + 1];
        directions[count] = _direction;
        for (int i = 0; i < count; i++) {
            int parent = _boxes[i].Parent < 0 ? count : _boxes[i].Parent;
            directions[i] = Graph.Items[i].Direction ?? directions[parent];
            sizes[i] = _boxes[i].Size;
        }
        foreach (ref readonly LayeredGraph.Edge edge in Graph.Edges) {
            if (edge.IsLoop) {
                // A loop and its label stand at its box's right side.
                ref float room = ref CollectionsMarshal.GetValueRefOrAddDefault(state.LabelGaps ??= [], (edge.From, edge.From), out _);
                room = MathF.Max(room, edge.LabelWidth + C4LoopRoom);
            }
        }
        // The relationships between the same two boxes run side by side.
        Dictionary<(int, int), C4Between> pairs = state.Pairs = new Dictionary<(int, int), C4Between>(Graph.Edges.Length);
        for (int i = 0; i < Graph.Edges.Length; i++) {
            ref readonly LayeredGraph.Edge edge = ref Graph.Edges[i];
            ref C4Between pair = ref CollectionsMarshal.GetValueRefOrAddDefault(pairs, C4Pair(i), out _);
            if (pair.Count == 0)
                pair.From = edge.From; // The first statement's side comes first.
            pair.Label = Vector2.Max(pair.Label, new(edge.LabelWidth, edge.LabelHeight));
            ref float widest = ref (pair.Count++ & 1) == 0 ? ref pair.Even : ref pair.Odd;
            widest = MathF.Max(widest, edge.LabelWidth);
        }
        foreach (((int first, int second), C4Between pair) in pairs) {
            if (first != second && pair.Label != default)
                C4AddLabelGap(ref state, first, second, C4Across(in state, first, second, pair) + C4LabelRoom);
        }
    }

    /// <summary>Sizes and places the groups.</summary>
    private void C4Arrange(ref C4GridState state) {
        int count = state.Count;
        C4SizeGroup(ref state, count);
        Vector2 margin = C4Edge();
        state.Centers = new Vector2[count];
        C4PlaceGroup(in state, count, Vector2.Zero);
        Graph.PlaceNodes(state.Centers, margin);
    }

    /// <summary>The placed boxes and boundary titles the routes go around, and the router over them.</summary>
    private void C4Routers(ref C4GridState state) {
        int count = state.Count;
        C4Router.Box[] boxes = state.Boxes = new C4Router.Box[count];
        bool[] clusters = state.Clusters = new bool[count];
        List<C4Router.Box> titles = state.Titles = [];
        PointBuffer outlineBuffer = default;
        Span<Vector2> outline = outlineBuffer;
        for (int i = 0; i < count; i++) {
            LayeredGraph.Item item = Graph.Items[i];
            Vector2 min = new(item.Left, item.Top), max = new(item.Right, item.Bottom), size = new(item.Width, item.Height);
            clusters[i] = _boxes[i].IsCluster;
            boxes[i] = clusters[i] ? new(i, min, max, min.Y)
                : new(i, min, max, min.Y + (_boxes[i].Shape == PixelShapes.C4Person ? PixelShapes.LabelOffset(PixelShapes.C4Person, size).Y * 2 : 0),
                    outline[..PixelShapes.Outline(_boxes[i].Shape, item.Center, size, outline)].ToArray());
            Vector2 title = _boxes[i].LabelSize;
            if (clusters[i] && title.X > 0 && title.Y > 0) {
                min = new(item.Center.X - (title.X / 2), item.Top + 8);
                titles.Add(new(i, min, min + title, min.Y));
            }
        }
        state.Router = new C4Router(boxes, clusters, titles);
        state.Router.Reserve(Graph.Edges.Length);
        state.Paths = new C4Router.Path[Graph.Edges.Length];
        state.Places = new (bool Spaced, C4RelationLabels.Stagger Stagger)[state.Paths.Length];
        state.Routes = new List<List<Vector2>>(state.Paths.Length);
    }

    /// <summary>Routes every relationship; false when the routes pass the vertex limit.</summary>
    private bool C4Route(ref C4GridState state) {
        WorkWatch.Check();
        C4Router.Path[] paths = state.Paths;
        C4Router router = state.Router;
        // The boxes and the routes' points, as the flat placement counts them.
        int vertices = state.Count;
        for (int i = 0; i < paths.Length; i++) {
            LayeredGraph.Edge edge = Graph.Edges[i];
            ref C4Between pair = ref CollectionsMarshal.GetValueRefOrNullRef(state.Pairs, C4Pair(i));
            int place = pair.Placed++;
            float shift = 0;
            if (edge.IsLoop) {
                paths[i] = router.Loop(edge.From, place, pair.Count);
            }
            else if (pair.Count > 1) {
                // Lines side by side keep a label's room from each other where the two boxes have it. Lines one box above the
                // other keep 13.0.0's 14 px, and their labels stand beside them (diagram-c4 layout/pairs.ts placeIn).
                bool across = pair.Label != default && router.Across(edge.From, edge.To);
                float wanted = across ? pair.Label.Y + C4LineGap : 0;
                float step = router.Step(Math.Min(edge.From, edge.To), Math.Max(edge.From, edge.To), pair.Count, wanted);
                shift = (((pair.Count - 1) / 2f) - place) * step * (edge.From == pair.From ? 1 : -1);
                if (across) {
                    state.Places[i] = (step >= wanted / 2, step >= wanted - 0.01f || step < wanted / 2 ? C4RelationLabels.Stagger.None
                        : (place & 1) == 0 == (edge.From == pair.From) ? C4RelationLabels.Stagger.Start : C4RelationLabels.Stagger.End);
                }
            }
            if (!edge.IsLoop)
                paths[i] = router.Route(edge.From, edge.To, shift);
            vertices += paths[i].Points.Count;
            if (!LayoutBudget.Fits(vertices, _options.MaxVertices))
                return false;
            state.Routes.Add(paths[i].Points);
        }
        return true;
    }

    /// <summary>Where each relationship's label stands.</summary>
    private Vector2[] C4Labels(ref C4GridState state) {
        WorkWatch.Check();
        C4Router.Box[] boxes = state.Boxes;
        C4Router.Path[] paths = state.Paths;
        var placer = new C4RelationLabels();
        for (int i = 0; i < boxes.Length; i++) {
            if (state.Clusters[i]) {
                placer.Border(boxes[i].Min, boxes[i].Max);
            }
            else if (boxes[i].PortTop > boxes[i].Min.Y) {
                // A label may sit beside a person's head.
                placer.Block(boxes[i].Min with { X = boxes[i].Center.X - PixelShapes.C4PersonHead(boxes[i].Max.X - boxes[i].Min.X) }, new(boxes[i].Center.X + PixelShapes.C4PersonHead(boxes[i].Max.X - boxes[i].Min.X), boxes[i].PortTop));
                placer.Block(boxes[i].Min with { Y = boxes[i].PortTop }, boxes[i].Max);
            }
            else {
                placer.Block(boxes[i].Min, boxes[i].Max);
            }
        }
        foreach (C4Router.Box title in state.Titles)
            placer.Title(title.Min, title.Max);
        for (int i = 0; i < paths.Length; i++)
            placer.Line(i, paths[i].Points, _lines[i].Start != EdgeMarker.None, _lines[i].End != EdgeMarker.None);
        var labels = new Vector2[paths.Length];
        var offsets = new Vector2[paths.Length];
        foreach ((int edge, Vector2 offset) in _c4Spacing.LabelOffsets ?? [])
            offsets[edge] = offset;
        (bool Spaced, C4RelationLabels.Stagger Stagger)[] places = state.Places;
        for (int i = 0; i < paths.Length; i++) {
            labels[i] = Graph.Edges[i].HasLabel ? placer.Place(i, paths[i], new(Graph.Edges[i].LabelWidth, Graph.Edges[i].LabelHeight), offsets[i], places[i].Spaced, places[i].Stagger,
                    _lines[i].Start != EdgeMarker.None, _lines[i].End != EdgeMarker.None)
                : PixelRouter.Middle(paths[i].Points);
        }

        placer.Release();
        return labels;
    }

    /// <summary>
    /// The width the labels between two boxes need: the widest one's, or where the lines are closer than a label, the widest at
    /// each end side by side (diagram-c4 layout/gaps.ts <c>gapFor</c>).
    /// </summary>
    private float C4Across(in C4GridState state, int first, int second, in C4Between pair) {
        if (pair.Count == 1 || _boxes[first].IsCluster || _boxes[second].IsCluster || _boxes[first].Parent != _boxes[second].Parent)
            return pair.Label.X;
        float room = MathF.Max(0, MathF.Min(Side(state.Sizes[first], first), Side(state.Sizes[second], second)) - (2 * C4Router.PortInset));
        float span = (pair.Count - 1) * (pair.Label.Y + C4LineGap);
        return span > room && span / 2 <= room ? pair.Even + pair.Odd + C4RelationLabels.Clear : pair.Label.X;

        float Side(Vector2 size, int item) {
            return size.Y - (_boxes[item].Shape == PixelShapes.C4Person ? PixelShapes.LabelOffset(PixelShapes.C4Person, size).Y * 2 : 0);
        }
    }

    private (int, int) C4Pair(int edge) => (Math.Min(Graph.Edges[edge].From, Graph.Edges[edge].To), Math.Max(Graph.Edges[edge].From, Graph.Edges[edge].To));

    private Vector2 C4SizeGroup(ref C4GridState state, int group) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        var nodes = new List<int>();
        var clusters = new List<int>();
        Vector2[] sizes = state.Sizes;
        foreach (int child in state.Children[group]) {
            if (_boxes[child].IsCluster) {
                sizes[child] = C4SizeGroup(ref state, child);
                Graph.SetSize(child, sizes[child]);
                clusters.Add(child);
            }
            else {
                nodes.Add(child);
            }
        }
        FlowDirection flow = state.Directions[group];
        bool columns = flow is FlowDirection.Left or FlowDirection.Right;
        bool reverse = flow is FlowDirection.Left or FlowDirection.Up;
        float margin = C4Margin();
        Vector2 nodeGap = new(MathF.Max(8, margin * 2));
        float indent = _c4Spacing.NextLinePadding ?? 0;
        Vector2 nodeSize = C4Rows(in state, nodes, state.ShapesPerRow, nodeGap, columns, reverse, indent);
        Vector2 clusterGap = new(MathF.Max(8, _c4Spacing.MarginX ?? 50), MathF.Max(8, margin + (_c4Spacing.MarginY ?? 10)));
        Vector2 clusterSize = C4Rows(in state, clusters, state.BoundariesPerRow, clusterGap, columns, reverse);
        float nodeAxis = columns ? nodeSize.X : nodeSize.Y;
        float clusterAxis = columns ? clusterSize.X : clusterSize.Y;
        float gap = nodeAxis > 0 && clusterAxis > 0 ? columns ? clusterGap.X : clusterGap.Y : 0;
        Vector2 delta = columns ? new Vector2((reverse ? clusterAxis : nodeAxis) + gap, 0)
            : new Vector2(0, (reverse ? clusterAxis : nodeAxis) + gap);
        foreach (int child in reverse ? nodes : clusters)
            state.Positions[child] += delta;
        Vector2 content = columns
            ? new(nodeSize.X + gap + clusterSize.X, MathF.Max(nodeSize.Y, clusterSize.Y))
            : new(MathF.Max(nodeSize.X, clusterSize.X), nodeSize.Y + gap + clusterSize.Y);
        if (group == state.Count)
            return content;
        float header = 8 + _boxes[group].LabelSize.Y;
        float padding = MathF.Max(8, margin);
        return new(MathF.Max(content.X + (padding * 2), _boxes[group].LabelSize.X + 32), header + content.Y + (padding * 2));
    }

    private Vector2 C4Rows(in C4GridState state, List<int> members, int perLine, Vector2 gap, bool columns, bool reverse, float indent = 0) {
        Vector2[] sizes = state.Sizes, positions = state.Positions;
        Dictionary<(int, int), float>? labelGaps = state.LabelGaps;
        float least = members.Count > perLine ? MathF.Min(0, indent) : 0;
        float line = -least, across = 0, maxLine = 0, lineSize = 0, anchor = 0;
        for (int i = 0; i < members.Count; i++) {
            if (i > 0 && i % perLine == 0) {
                across += lineSize + (columns ? gap.X : gap.Y);
                line = indent - least;
                lineSize = 0;
            }
            if (!columns && i % perLine == 0)
                anchor = Anchor(i);
            int child = members[i];
            Vector2 size = sizes[child];
            float down = anchor > 0 ? anchor - Middle(child) : 0;
            positions[child] = columns ? new(across, line) : new(line, across + down);
            maxLine = MathF.Max(maxLine, line + (columns ? size.Y : size.X + C4LoopGap(child, labelGaps)));
            line += columns ? size.Y + gap.Y : size.X + C4Gap(members, i, gap.X, labelGaps);
            lineSize = MathF.Max(lineSize, columns ? size.X : size.Y + down);
        }
        if (members.Count == 0)
            return Vector2.Zero;
        Vector2 extent = columns ? new(across + lineSize, maxLine) : new(maxLine, across + lineSize);
        if (reverse) {
            for (int first = 0; first < members.Count; first += perLine) {
                int end = Math.Min(members.Count, first + perLine);
                float middle = columns ? 0 : Anchor(first);
                float top = middle > 0 ? positions[members[first]].Y - middle + Middle(members[first]) : 0;
                float height = 0;
                if (middle > 0) {
                    for (int i = first; i < end; i++)
                        height = MathF.Max(height, sizes[members[i]].Y + middle - Middle(members[i]));
                }

                for (int i = first; i < end; i++) {
                    int child = members[i];
                    if (columns) {
                        positions[child].X = extent.X - positions[child].X - sizes[child].X;
                    }
                    else {
                        positions[child].Y = middle > 0 ? extent.Y - top - height + middle - Middle(child)
                            : extent.Y - positions[child].Y - sizes[child].Y;
                    }
                }
            }
        }
        return extent;

        float Middle(int child) {
            return (sizes[child].Y / 2) + (_boxes[child].Shape == PixelShapes.C4Person
            ? PixelShapes.LabelOffset(PixelShapes.C4Person, sizes[child]).Y : 0);
        }

        float Anchor(int first) {
            float middle = 0;
            bool person = false;
            for (int i = first; i < Math.Min(members.Count, first + perLine); i++) {
                int child = members[i];
                person |= _boxes[child].Shape == PixelShapes.C4Person;
                middle = MathF.Max(middle, Middle(child));
            }
            return person ? middle : 0;
        }
    }

    // The room a label needs between two members of one group. Boxes in different boundaries keep the gaps the boundaries give them, and
    // the label's search finds it a place (diagram-c4 layout/gaps.ts).
    private void C4AddLabelGap(ref C4GridState state, int from, int to, float room) {
        if (_boxes[from].Parent != _boxes[to].Parent)
            return;
        ref float gap = ref CollectionsMarshal.GetValueRefOrAddDefault(state.LabelGaps ??= [], (Math.Min(from, to), Math.Max(from, to)), out _);
        gap = MathF.Max(gap, room);
    }

    private void C4PlaceGroup(in C4GridState state, int group, Vector2 origin) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        foreach (int child in state.Children[group]) {
            Vector2 top = origin + state.Positions[child];
            state.Centers[child] = top + (state.Sizes[child] / 2);
            if (_boxes[child].IsCluster) {
                float padding = MathF.Max(8, C4Margin());
                C4PlaceGroup(in state, child, top + new Vector2(padding, 8 + padding + _boxes[child].LabelSize.Y));
            }
        }
    }

    /// <summary>What a label needs beside its width to sit on a line between two boxes: an arrowhead and 7 pixels at either end.</summary>
    private const float C4LabelRoom = 2 * (10 + 7);

    /// <summary>What a loop needs at its box's right side beside its label's width.</summary>
    private const float C4LoopRoom = C4Router.LoopReach + 12;

    /// <summary>The space between the labels of two lines side by side, 2 px either side of each.</summary>
    private const float C4LineGap = 4;

    private float C4Margin() => _c4Spacing.ShapeMargin ?? 50;

    /// <summary>The room around everything drawn: Mermaid 13's <c>diagramMarginX</c> and <c>diagramMarginY</c> (diagram-c4 layout.ts <c>assemble</c>).</summary>
    internal Vector2 C4Edge() => new(_c4Spacing.MarginX ?? 50, _c4Spacing.MarginY ?? MathF.Max(10, _options.Margin));

    /// <summary>
    /// The gap after a row's member: wider when a label has to fit between it and the next one. The label of a loop has room there
    /// only up to the gap's own width: a longer one goes under the row, as in Mermaid 13, rather than push the rest of the row away.
    /// </summary>
    private static float C4Gap(List<int> members, int index, float gap, Dictionary<(int, int), float>? labelGaps) {
        float loop = C4LoopGap(members[index], labelGaps);
        if (loop > gap + C4LoopRoom)
            loop = 0;
        return labelGaps is not null && index + 1 < members.Count
            && labelGaps.TryGetValue((Math.Min(members[index], members[index + 1]), Math.Max(members[index], members[index + 1])), out float room)
            ? MathF.Max(gap, room + loop) : MathF.Max(gap, loop);
    }

    private static float C4LoopGap(int item, Dictionary<(int, int), float>? labelGaps) => labelGaps?.GetValueOrDefault((item, item)) ?? 0;
}
