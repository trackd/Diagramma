using System.Numerics;
using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Architecture;

internal static partial class ArchitectureLayout {
    private static float JunctionRadius(int index, List<Edge> edges, EdgePlacement[] routes) {
        int ordinal = 0;
        for (int previous = 0; previous < index; previous++) {
            if (edges[previous].From == edges[index].From && edges[previous].To == edges[index].To)
                ordinal++;
        }

        Vector2 caption = routes[index].Text?.Size ?? default;
        return MathF.Max(24, (MathF.Max(caption.X, caption.Y) / 2) + 12) + (ordinal * 20);
    }

    /// <summary>A loop around a point needs an excursion even when its two ports coincide.</summary>
    private static List<Vector2> JunctionLoop(Vector2 center, Edge edge, float radius) {
        int from = Side(edge.FromPort), to = Side(edge.ToPort);
        int steps = (to - from + 4) % 4;
        int turn = steps == 3 ? -1 : 1;
        steps = steps == 0 ? 4 : steps == 3 ? 1 : steps;
        var points = new List<Vector2>(steps + 4) { center, center + (Way(edge.FromPort) * radius) };
        int side = from;
        for (int step = 0; step < steps; step++) {
            int next = (side + turn + 4) % 4;
            points.Add(center + ((Normal(side) + Normal(next)) * radius));
            side = next;
        }
        points.Add(center + (Way(edge.ToPort) * radius));
        points.Add(center);
        return points;

        static int Side(char port) {
            return port switch { 'R' => 0, 'B' => 1, 'L' => 2, _ => 3 };
        }

        static Vector2 Normal(int side) {
            return side switch { 0 => new(1, 0), 1 => new(0, 1), 2 => new(-1, 0), _ => new(0, -1) };
        }
    }
}
