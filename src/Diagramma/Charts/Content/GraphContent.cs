using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Charts.Content;

/// <summary>How a graph's nodes are placed.</summary>
internal enum GraphStyle : byte {
    /// <summary>In ranks, so that edges go one way: a flowchart.</summary>
    Layered,
    /// <summary>Where the pull of edges and the push of nodes put them: a network.</summary>
    Network,
}

/// <summary>A node's outline.</summary>
internal enum GraphNodeShape : byte {
    /// <summary>A rectangle in a layered graph and an ellipse in a network.</summary>
    Automatic,
    /// <summary>A rectangle.</summary>
    Process,
    /// <summary>A diamond.</summary>
    Decision,
    /// <summary>A start, an end or an endpoint: rounded ends in a layered graph, an ellipse in a network.</summary>
    Terminal,
}

/// <summary>A node of a graph.</summary>
/// <param name="Name">What is written in it.</param>
/// <param name="Shape">Its outline.</param>
/// <param name="Color">What it is filled with, as 0xRRGGBB, or null for what its graph's are.</param>
internal sealed record GraphNode(string Name, GraphNodeShape Shape = GraphNodeShape.Automatic, int? Color = null);

/// <summary>An edge of a graph, between nodes by their indexes. Several may join the same two, and one may join a node to itself.</summary>
/// <param name="From">The node it starts at.</param>
/// <param name="To">The node it ends at.</param>
/// <param name="Label">Text on it.</param>
/// <param name="Directed">Whether it has an arrowhead at its end.</param>
internal sealed record GraphEdge(int From, int To, string? Label = null, bool Directed = true) {
    /// <summary>Draws it dashed.</summary>
    public bool Dashed { get; init; }
    /// <summary>0xRRGGBB, or null for the lines' color.</summary>
    public int? Color { get; init; }
}

/// <summary>
/// Nodes and edges, as a flowchart or a network. A hit's series is 0 for a node and 1 for an edge, and its value is how many
/// edges a node has, or 1. The same graph is always drawn the same.
/// </summary>
internal sealed class GraphContent : ChartContent {
    /// <summary>The most nodes a network can have: placing them takes time by the square of how many there are.</summary>
    public const int MaxNetworkNodes = 500;
    private const int MaxNodes = 2000, MaxEdges = 8000;
    private const float SmallestFont = 6;

    /// <summary>The nodes.</summary>
    public IList<GraphNode> Nodes { get; } = [];
    /// <summary>What joins them.</summary>
    public IList<GraphEdge> Edges { get; } = [];
    /// <summary>How they are placed.</summary>
    public GraphStyle Style { get; set; }
    /// <summary>Which way the edges of a layered graph go.</summary>
    public DiagramDirection Direction { get; set; } = DiagramDirection.TopToBottom;

    private sealed class Placed {
        internal required LabelFont Font { get; init; }
        internal required PixelText[] Texts { get; init; }
        internal required PixelText?[] Labels { get; init; }
        internal required Vector2[] Centers { get; init; }
        internal required Vector2[] Sizes { get; init; }
        internal required Vector2[][] Routes { get; init; }
        internal required Vector2[] LabelCenters { get; init; }
        internal Vector2 Size { get; set; }
    }

    private ShapeKind Shape(GraphNode node) => (node.Shape, Style) switch {
        (GraphNodeShape.Process, _) or (GraphNodeShape.Automatic, GraphStyle.Layered) => ShapeKind.Rectangle,
        (GraphNodeShape.Decision, _) => ShapeKind.Decision,
        (_, GraphStyle.Layered) => ShapeKind.Stadium,
        _ => ShapeKind.Circle,
    };

    internal override void Draw(ContentCanvas canvas) {
        PixelChart chart = canvas.Chart;
        if (Nodes.Count > (Style == GraphStyle.Network ? MaxNetworkNodes : MaxNodes) || Edges.Count > MaxEdges)
            throw new InvalidOperationException($"A graph can have at most {(Style == GraphStyle.Network ? MaxNetworkNodes : MaxNodes)} nodes and {MaxEdges} edges.");
        if (Style > GraphStyle.Network || Direction > DiagramDirection.RightToLeft)
            throw new InvalidOperationException("There is no such graph style or direction.");
        for (int nodeIndex = 0; nodeIndex < Nodes.Count; nodeIndex++) {
            GraphNode node = Nodes[nodeIndex];
            if (node?.Name is null || node.Shape > GraphNodeShape.Terminal)
                throw new InvalidOperationException("A node needs a name and a shape there is.");
        }
        int[] degrees = new int[Nodes.Count];
        for (int edgeIndex = 0; edgeIndex < Edges.Count; edgeIndex++) {
            GraphEdge edge = Edges[edgeIndex];
            if (edge is null || (uint)edge.From >= (uint)Nodes.Count || (uint)edge.To >= (uint)Nodes.Count)
                throw new InvalidOperationException("An edge joins nodes that are not there.");
            degrees[edge.From]++;
            degrees[edge.To]++;
        }
        // What was drawn, whatever becomes of the lists.
        GraphNode[] nodes = [.. Nodes];
        GraphEdge[] edges = [.. Edges];
        canvas.Name = (series, i) => series == 0 ? nodes[i].Name
            : nodes[edges[i].From].Name + (edges[i].Directed ? " → " : " – ") + nodes[edges[i].To].Name + (string.IsNullOrEmpty(edges[i].Label) ? string.Empty : ": " + edges[i].Label);
        float top = canvas.Begin(chart.Em(6));
        if (Nodes.Count == 0) {
            Vector2 empty = canvas.Room(top, chart.Em(20), chart.Em(10));
            canvas.Finish(empty.X + (chart.Margin * 2), top + empty.Y + chart.Margin);
            return;
        }
        Vector2 room = canvas.Room(top, float.PositiveInfinity, float.PositiveInfinity);
        Placed placed = Place(chart.Font, true);
        // Smaller text makes a smaller graph, until it could not be read; then the whole drawing shrinks and has no text.
        float size = chart.Font.Size;
        for (int round = 0; round < 6 && Over(placed, room) > 1 && size > SmallestFont; round++) {
            size = MathF.Max(SmallestFont, MathF.Min(size * 0.97f, size / Over(placed, room)));
            placed = Place(chart.Font with { Size = size }, true);
        }
        float shrink = MathF.Max(1, Over(placed, room));
        bool written = shrink < 1.02f;
        for (int i = 0; i < Nodes.Count && !written; i++)
            canvas.OmittedNames += Nodes[i].Name.Length > 0 ? 1 : 0;
        for (int i = 0; i < Edges.Count && !written; i++)
            canvas.OmittedNames += string.IsNullOrEmpty(Edges[i].Label) ? 0 : 1;
        Vector2 extent = placed.Size / shrink;
        Vector2 corner = new(chart.Margin, top);
        if (canvas.HasWidth)
            corner.X += MathF.Max(0, (room.X - extent.X) / 2);
        if (canvas.HasHeight)
            corner.Y += MathF.Max(0, (room.Y - extent.Y) / 2);
        Paint(canvas, placed, degrees, corner, 1 / shrink, written);
        canvas.Finish(extent.X + (chart.Margin * 2), top + extent.Y + chart.Margin);

        static float Over(Placed placed, Vector2 room) {
            return MathF.Max(placed.Size.X / room.X, placed.Size.Y / room.Y);
        }
    }

    private Placed Place(LabelFont font, bool labels) {
        float em = font.Size;
        var texts = new PixelText[Nodes.Count];
        var sizes = new Vector2[Nodes.Count];
        for (int i = 0; i < texts.Length; i++) {
            texts[i] = new PixelText(Nodes[i].Name.AsMemory(), font, em * 11, false);
            ShapeKind shape = Shape(Nodes[i]);
            // An ellipse around its text: as wide as it needs, not a circle.
            sizes[i] = shape == ShapeKind.Circle ? (texts[i].Size * MathF.Sqrt(2)) + new Vector2(em * 0.8f, em * 0.4f) : PixelShapes.Size(shape, texts[i].Size, em * 0.55f);
        }
        var edgeTexts = new PixelText?[Edges.Count];
        for (int e = 0; labels && e < edgeTexts.Length; e++)
            edgeTexts[e] = string.IsNullOrEmpty(Edges[e].Label) ? null : new PixelText(Edges[e].Label.AsMemory(), font, em * 10, false);
        var placed = new Placed {
            Font = font,
            Texts = texts,
            Labels = edgeTexts,
            Sizes = sizes,
            Centers = new Vector2[Nodes.Count],
            Routes = new Vector2[Edges.Count][],
            LabelCenters = new Vector2[Edges.Count],
        };
        if (Style == GraphStyle.Layered)
            Layered(placed, em);
        else
            Network(placed, em);
        return placed;
    }

    private void Layered(Placed placed, float em) {
        using var graph = new LayeredGraph(pooled: true);
        foreach (Vector2 size in placed.Sizes)
            graph.AddNode(size.X, size.Y);
        for (int e = 0; e < Edges.Count; e++) {
            Vector2 label = placed.Labels[e] is { } text ? text.Size + new Vector2(em * 0.5f, 0) : Vector2.Zero;
            graph.AddEdge(Edges[e].From, Edges[e].To, label.X, label.Y);
        }
        FlowDirection direction = DiagramDirections.Flow(Direction);
        if (!graph.Arrange(direction, new LayeredSpacing(em * 3, MathF.Max(24, em * 3), MathF.Max(4, em * 0.7f), 1, 200_000)))
            throw new InvalidOperationException("The graph is too large to lay out.");
        for (int i = 0; i < placed.Centers.Length; i++)
            placed.Centers[i] = graph.Items[i].Center;
        for (int e = 0; e < Edges.Count; e++) {
            placed.Routes[e] = graph.Route(e).ToArray();
            placed.LabelCenters[e] = graph.Edges[e].Label;
        }
        placed.Size = new(graph.Width, graph.Height);
    }

    // ----- networks

    /// <summary>
    /// From fullscreen's network layout: nodes start on a circle, push each other away, and are pulled together by edges and
    /// toward the middle, for a fixed number of steps; then any that overlap are moved apart.
    /// </summary>
    private void Network(Placed placed, float em) {
        int count = Nodes.Count;
        Vector2[] at = placed.Centers, sizes = placed.Sizes;
        float widest = 0;
        foreach (Vector2 size in sizes)
            widest = MathF.Max(widest, (size.X + size.Y) / 2);
        // The length an edge would have on its own.
        float length = widest + (em * 4);
        float radius = length * MathF.Max(1, MathF.Sqrt(count) * 0.6f);
        for (int i = 0; i < count; i++) {
            (float sin, float cos) = Angle.SinCos(MathF.Tau * i / count);
            at[i] = count == 1 ? Vector2.Zero : new Vector2(cos, sin) * radius;
        }
        var forces = new Vector2[count];
        const int Rounds = 240;
        for (int round = 0; round < Rounds; round++) {
            for (int i = 0; i < count; i++)
                forces[i] = -at[i] * 0.02f;
            for (int a = 0; a < count; a++) {
                for (int b = a + 1; b < count; b++) {
                    Vector2 between = at[a] - at[b];
                    float distance = MathF.Max(1, between.LengthSquared());
                    Vector2 push = between * (length * length * 0.5f / distance / MathF.Sqrt(distance));
                    forces[a] += push;
                    forces[b] -= push;
                }
            }
            for (int edgeIndex = 0; edgeIndex < Edges.Count; edgeIndex++) {
                GraphEdge edge = Edges[edgeIndex];
                if (edge.From == edge.To)
                    continue;
                Vector2 between = at[edge.To] - at[edge.From];
                float distance = MathF.Max(1, between.Length());
                Vector2 pull = between * ((distance - length) * 0.12f / distance);
                forces[edge.From] += pull;
                forces[edge.To] -= pull;
            }
            float heat = length * 0.35f * (1 - (round / (float)Rounds));
            for (int i = 0; i < count; i++) {
                float force = forces[i].Length();
                if (force > 0)
                    at[i] += forces[i] / force * MathF.Min(force, heat);
            }
        }
        // A node with loops takes room for them on both sides, as in layers, so that they lie on no neighbor.
        var bodies = (Vector2[])sizes.Clone();
        for (int e = 0; e < Edges.Count; e++) {
            if (Edges[e].From == Edges[e].To)
                bodies[Edges[e].From].X += ((bodies[Edges[e].From].X == sizes[Edges[e].From].X ? em * 2 : em) + (placed.Labels[e]?.Size.X ?? 0)) * 2;
        }
        // Far enough apart that an edge's label fits between two of them.
        float apart = em;
        foreach (PixelText? label in placed.Labels)
            apart = MathF.Max(apart, label is null ? 0 : label.Size.Y + (em * 0.5f));
        Separate(at, bodies, apart);
        // Routes, bent apart where several edges join the same two nodes.
        var pairs = new Dictionary<(int, int), int>();
        for (int edgeIndex = 0; edgeIndex < Edges.Count; edgeIndex++) {
            GraphEdge edge = Edges[edgeIndex];
            pairs[Pair(edge)] = pairs.GetValueOrDefault(Pair(edge)) + 1;
        }
        var used = new Dictionary<(int, int), int>();
        // How far each node's loops and their labels reach.
        var extents = new Dictionary<int, float>();
        for (int e = 0; e < Edges.Count; e++) {
            GraphEdge edge = Edges[e];
            int number = used.GetValueOrDefault(Pair(edge));
            used[Pair(edge)] = number + 1;
            Vector2 a = at[edge.From], b = at[edge.To];
            if (edge.From == edge.To) {
                Vector2 half = sizes[edge.From] / 2;
                float label = placed.Labels[e]?.Size.X ?? 0;
                float reach = number == 0 ? half.X + (em * 2) : extents[edge.From] + em, rise = MathF.Min(half.Y, em) * (0.5f + (0.45f * number / (number + 1)));
                extents[edge.From] = reach + label;
                placed.Routes[e] = [a, a + new Vector2(half.X, -rise), a + new Vector2(reach, -rise), a + new Vector2(reach, rise), a + new Vector2(half.X, rise), a];
                placed.LabelCenters[e] = a + new Vector2(reach + (label / 2), 0);
                continue;
            }
            // The same way around for both directions, or opposite edges would lie on each other.
            Vector2 way = edge.From < edge.To ? b - a : a - b, side = way == Vector2.Zero ? Vector2.UnitY : Vector2.Normalize(new Vector2(-way.Y, way.X));
            float bend = (number - ((pairs[Pair(edge)] - 1) / 2f)) * em * 2.2f;
            Vector2 middle = ((a + b) / 2) + (side * bend);
            placed.Routes[e] = bend == 0 ? [a, b] : [a, Between.Lerp(a, middle, 0.6f), middle, Between.Lerp(b, middle, 0.6f), b];
            placed.LabelCenters[e] = middle;
            if (placed.Labels[e] is { } text && bend == 0)
                placed.LabelCenters[e] = ClearSpot(a, b, text.Size, e);
        }

        // As near to the middle of its edge as the label touches no node and no label before it; the middle where it always does.
        Vector2 ClearSpot(Vector2 a, Vector2 b, Vector2 size, int edges) {
            Vector2 along = b - a, aside = along == Vector2.Zero ? Vector2.UnitY : Vector2.Normalize(new Vector2(-along.Y, along.X));
            for (int step = 0; step < 17 * 9; step++) {
                // Along the edge first, then the same a little further to either side of it.
                int lane = step / 17, slot = step % 17;
                Vector2 spot = Between.Lerp(a, b, 0.5f + ((slot % 2 == 0 ? -1 : 1) * ((slot + 1) / 2) * 0.05f)) + (aside * ((lane % 2 == 0 ? -1 : 1) * ((lane + 1) / 2) * em));
                bool clear = true;
                for (int i = 0; i < count && clear; i++) {
                    Vector2 away = Vector2.Abs(at[i] - spot) - ((sizes[i] + size) / 2);
                    clear = away.X > 0 || away.Y > 0;
                }
                for (int i = 0; i < edges && clear; i++) {
                    if (placed.Labels[i] is not { } other)
                        continue;
                    Vector2 away = Vector2.Abs(placed.LabelCenters[i] - spot) - ((other.Size + size) / 2);
                    clear = away.X > 0 || away.Y > 0;
                }
                if (clear)
                    return spot;
            }
            return (a + b) / 2;
        }

        // Everything moves so that it starts at zero.
        Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
        for (int i = 0; i < count; i++)
            (low, high) = (Vector2.Min(low, at[i] - (sizes[i] / 2)), Vector2.Max(high, at[i] + (sizes[i] / 2)));
        for (int e = 0; e < Edges.Count; e++) {
            foreach (Vector2 point in placed.Routes[e])
                (low, high) = (Vector2.Min(low, point), Vector2.Max(high, point));
            if (placed.Labels[e] is { } text)
                (low, high) = (Vector2.Min(low, placed.LabelCenters[e] - (text.Size / 2)), Vector2.Max(high, placed.LabelCenters[e] + (text.Size / 2)));
        }
        Vector2 shift = new Vector2(1) - low;
        for (int i = 0; i < count; i++)
            at[i] += shift;
        for (int e = 0; e < Edges.Count; e++) {
            for (int i = 0; i < placed.Routes[e].Length; i++)
                placed.Routes[e][i] += shift;
            placed.LabelCenters[e] += shift;
        }
        placed.Size = high - low + new Vector2(2);

        static (int, int) Pair(GraphEdge edge) {
            return edge.From < edge.To ? (edge.From, edge.To) : (edge.To, edge.From);
        }
    }

    /// <summary>Moves nodes that overlap apart, along the way that is shorter; those that still do go below what they overlap.</summary>
    private static void Separate(Vector2[] at, Vector2[] sizes, float em) {
        float gap = em * 0.8f;
        bool moved = true;
        for (int round = 0; round < 60 && moved; round++) {
            moved = false;
            for (int a = 0; a < at.Length; a++) {
                for (int b = a + 1; b < at.Length; b++) {
                    Vector2 between = at[b] - at[a], over = ((sizes[a] + sizes[b]) / 2) + new Vector2(gap) - Vector2.Abs(between);
                    if (over.X <= 0 || over.Y <= 0)
                        continue;
                    moved = true;
                    Vector2 step = over.X < over.Y ? new((between.X < 0 ? -1 : 1) * over.X * 0.52f, 0) : new(0, (between.Y < 0 ? -1 : 1) * over.Y * 0.52f);
                    at[a] -= step;
                    at[b] += step;
                }
            }
        }
        for (int i = 1; i < at.Length && moved; i++) {
            for (int other = 0; other < i; other++) {
                Vector2 over = ((sizes[i] + sizes[other]) / 2) + new Vector2(1) - Vector2.Abs(at[i] - at[other]);
                if (over.X <= 0 || over.Y <= 0)
                    continue;
                at[i].Y = at[other].Y + ((sizes[i].Y + sizes[other].Y) / 2) + 1.5f;
                other = -1;
            }
        }
    }

    // ----- drawing

    private void Paint(ContentCanvas canvas, Placed placed, int[] degrees, Vector2 corner, float scale, bool written) {
        PixelChart chart = canvas.Chart;
        DiagramTheme? theme = chart.Options.Theme;
        bool network = Style == GraphStyle.Network;
        var outlines = new Vector2[Nodes.Count][];
        Span<Vector2> buffer = stackalloc Vector2[PixelShapes.MaxPoints];
        for (int i = 0; i < outlines.Length; i++)
            outlines[i] = buffer[..PixelShapes.Outline(Shape(Nodes[i]), At(placed.Centers[i]), placed.Sizes[i] * scale, buffer)].ToArray();
        var painter = new PixelEdges();
        var route = new List<Vector2>();
        float reach = MathF.Max(3, placed.Font.Size * scale * 0.4f);
        for (int e = 0; e < Edges.Count; e++) {
            if (placed.Routes[e].Length < 2)
                continue;
            route.Clear();
            foreach (Vector2 point in placed.Routes[e])
                route.Add(At(point));
            GraphEdge edge = Edges[e];
            painter.Draw(chart.Scene, CollectionsMarshal.AsSpan(route), outlines[edge.From], outlines[edge.To], edge.Color ?? PixelScene.Foreground, written ? 1.2f : 1, edge.Dashed,
                EdgeMarker.None, edge.Directed && written ? EdgeMarker.Arrow : EdgeMarker.None);
            canvas.Add(Band(painter.Curve, reach), e, 1, 1);
        }
        for (int i = 0; i < Nodes.Count; i++) {
            GraphNode node = Nodes[i];
            Vector2 center = At(placed.Centers[i]), size = placed.Sizes[i] * scale;
            int? fill = (theme?.NodeFill ?? (network ? chart.Color(0) : null))?.Rgb;
            int stroke = theme is null ? PixelScene.Foreground : MarkStyle.Visible(theme.NodeStroke.Rgb, theme.Background.Rgb, keepHue: true);
            if (node.Color is { } given && chart.Mark(given, true) is { Fill.IsOpaque: true } mark)
                (fill, stroke) = (mark.Fill.Rgb, mark.Ink);
            else
                fill = node.Color ?? fill;
            PixelShapes.Draw(chart.Scene, Shape(node), center, size, fill, stroke, 1);
            canvas.Add(outlines[i], i, degrees[i]);
            if (written)
                Write(chart, placed.Font, placed.Texts[i], center, (node.Color.HasValue ? chart.TextOn(new(fill!.Value)) : theme?.NodeText ?? (fill is { } ground ? PixelChart.Contrast(ground) : PixelScene.Foreground)).Rgb);
        }
        for (int e = 0; e < Edges.Count && written; e++) {
            if (placed.Labels[e] is not { } text || placed.Routes[e].Length < 2)
                continue;
            Vector2 center = At(placed.LabelCenters[e]), half = (text.Size / 2) + new Vector2(2, 0);
            chart.Scene.FillRectangle(center - half, center + half, 0, PixelScene.Backdrop);
            Write(chart, placed.Font, text, center, (Edges[e].Color ?? theme?.Text ?? PixelScene.Foreground).Rgb);
        }

        Vector2 At(Vector2 point) {
            return corner + (point * scale);
        }
    }

    private static void Write(PixelChart chart, LabelFont font, PixelText text, Vector2 center, int color) {
        float y = center.Y - ((text.Lines.Count - 1) * font.LineHeight / 2);
        foreach ((string line, float width) in text.Lines) {
            chart.Put(line, font, center.X - (width / 2), y, width, color);
            y += font.LineHeight;
        }
    }

    /// <summary>The outline of a band around a curve, for the pointer to be on.</summary>
    private static Vector2[] Band(ReadOnlySpan<Vector2> curve, float reach) {
        var points = new List<Vector2> { curve[0] };
        for (int i = 1; i + 2 < curve.Length; i += 3) {
            for (int step = 1; step <= 6; step++) {
                Vector2 point = Between.Cubic(curve[i - 1], curve[i], curve[i + 1], curve[i + 2], step / 6f);
                if (Vector2.DistanceSquared(point, points[^1]) > 0.25f)
                    points.Add(point);
            }
        }
        if (points.Count == 1)
            points.Add(points[0] + new Vector2(0.5f, 0));
        var band = new Vector2[points.Count * 2];
        for (int i = 0; i < points.Count; i++) {
            Vector2 along = points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(i - 1, 0)];
            along = along == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(along);
            Vector2 side = new Vector2(-along.Y, along.X) * reach;
            (band[i], band[^(i + 1)]) = (points[i] + side, points[i] - side);
        }
        return band;
    }
}
