using System.Numerics;

namespace Diagramma.Mermaid.Diagrams.Usecase;

/// <summary>
/// Use case notes beside their targets, as Mermaid 13.0.0 places them (diagram-usecase layout/notes.ts). A note is ranked before
/// its target; where that sets it apart from the target, the drawing is laid out again with the note after it.
/// </summary>
internal static class UsecaseNotes {
    /// <summary>How far a point may lie inside a box and count as on its outline.</summary>
    private const float Slack = 0.5f;

    /// <summary>The notes that stand away from their targets, by index, or null for none. Notes are the last boxes of a graph.</summary>
    internal static List<int>? Away(PixelGraph graph, List<Note> notes, ReadOnlySpan<int> targets) {
        List<int>? away = null;
        for (int n = 0; n < notes.Count; n++) {
            if (IsAway(graph, graph.Boxes.Count - notes.Count + n, targets[n]))
                (away ??= []).Add(n);
        }
        return away;
    }

    /// <summary>The notes with those of <paramref name="away"/> on the other side of their targets.</summary>
    internal static List<Note> Turned(List<Note> notes, List<int> away) {
        List<Note> turned = [.. notes];
        foreach (int n in away)
            turned[n] = turned[n] with { Left = !turned[n].Left };
        return turned;
    }

    /// <summary>
    /// Whether another box lies wholly between a note and its target along the flow, or on the line from the middle of one to the
    /// middle of the other. A boundary may, as a note is never a member of one, and so may the points where lines pass its frame.
    /// </summary>
    private static bool IsAway(PixelGraph graph, int note, int target) {
        ReadOnlySpan<LayeredGraph.Item> items = graph.Graph.Items;
        ref readonly LayeredGraph.Item from = ref items[note], to = ref items[target];
        if (to.Kind == LayeredGraph.ItemKind.Cluster)
            return false;
        bool across = graph.Direction is FlowDirection.Left or FlowDirection.Right;
        (float fromLow, float fromHigh) = Span(from, across);
        (float toLow, float toHigh) = Span(to, across);
        float low = MathF.Min(fromHigh, toHigh), high = MathF.Max(fromLow, toLow);
        Vector2 start = new(from.X, from.Y), end = new(to.X, to.Y);
        for (int i = 0; i < items.Length; i++) {
            ref readonly LayeredGraph.Item item = ref items[i];
            if (i == note || i == target || item.Kind != LayeredGraph.ItemKind.Node)
                continue;
            (float first, float last) = Span(item, across);
            if ((low < high && first >= low - Slack && last <= high + Slack)
                || PixelRoutes.Crosses(start, end, new(item.Left + Slack, item.Top + Slack), new(item.Right - Slack, item.Bottom - Slack))) {
                return true;
            }
        }
        return false;

        static (float Low, float High) Span(in LayeredGraph.Item item, bool across) {
            return across ? (item.Left, item.Right) : (item.Top, item.Bottom);
        }
    }
}
