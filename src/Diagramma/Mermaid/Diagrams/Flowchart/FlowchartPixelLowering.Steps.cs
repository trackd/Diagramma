using System.Globalization;
using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

// Step number badges (D948, #9384): with `flowchart.stepNumbers`, an edge's `@{ step: n }` draws n in a dot beside its line,
// placed from the layout as Mermaid 13 places it (packages/diagram-flowchart/src/render/step.ts). The step animation
// itself (the travelling dot and highlight) has no still frame and is not drawn.
internal sealed partial class FlowchartPixelLowering {
    private const float StepBadgeRadius = 9, StepBadgeFontSize = 11, StepBadgeTextPad = 2.5f, StepBadgePillPad = 4, StepBadgeGap = 2;
    private const float StepArrowheadLength = 12, StepArrowheadHalfWidth = 6, StepTangentStep = 0.01f;
    private static readonly float[] StepBadgeFractions = [0.25f, 0.35f, 0.15f, 0.65f, 0.75f, 0.5f, 0.85f, 0.1f, 0.9f];
    private static readonly float[] StepBadgeOffsets = [14, 24, 34, 44];

    private readonly record struct StepObstacle(Vector2 Center, Vector2 Half);

    /// <summary>What the badges need, gathered while the edges are drawn; null unless some edge shows a step.</summary>
    private sealed class StepLayer {
        internal readonly List<StepObstacle> Obstacles = [];
        internal readonly List<(int Edge, int Step, Vector2[] Route)> Edges = [];
    }

    /// <summary>The edge's positive integer <c>step</c>, else 0 (step.ts hasEdgeStep: a safe integer above zero).</summary>
    private int EdgeStep(int row) {
        int step = 0;
        for (int child = _document.Row(row).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
            if (_document.Row(child).Kind != SyntaxKind.FlowchartNodeProperty)
                continue;
            ref FlowchartPairData pair = ref Data<FlowchartPairData>(child);
            if (pair.Name(_document) is "step")
                step = !pair.QuotedValue && long.TryParse(pair.ValueText(_document).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out long value)
                    && value is > 0 and <= 9007199254740991 ? (int)Math.Min(value, int.MaxValue) : 0;
        }
        return step;
    }

    /// <summary>Whether a <c>step</c> on this edge is drawn as a badge, so it is not reported as not rendered.</summary>
    private bool DrawsStep(int row) => _stepNumbers && EdgeStep(row) > 0;

    private StepLayer? StartSteps() {
        if (!_stepNumbers)
            return null;
        for (int e = 0; e < _lines.Count; e++)
            if (!Graph.Edges[e].Skipped && EdgeStep(EdgeRow(e)) > 0)
                return new StepLayer();
        return null;
    }

    /// <summary>One drawn edge: its label and arrowheads are obstacles; a step edge keeps its route (step.ts collectObstacles).</summary>
    /// <remarks><paramref name="label"/> is where the edge's label is drawn, when the layout put it elsewhere than the engine has it.</remarks>
    private void AddStepEdge(StepLayer steps, int e, ReadOnlySpan<Vector2> route, Vector2 shift, Vector2? label = null) {
        if (_lines[e].Text is { } text)
            steps.Obstacles.Add(new(label ?? Graph.Edges[e].Label + shift, (text.Size + new Vector2(16, 8)) / 2));
        if (route.Length < 2)
            return;
        if (_lines[e].Start != EdgeMarker.None)
            steps.Obstacles.Add(HeadObstacle(route[0], route[0] - route[1]));
        if (_lines[e].End != EdgeMarker.None)
            steps.Obstacles.Add(HeadObstacle(route[^1], route[^1] - route[^2]));
        int step = EdgeStep(EdgeRow(e));
        if (step > 0)
            steps.Edges.Add((e, step, route.ToArray()));
    }

    private static StepObstacle HeadObstacle(Vector2 tip, Vector2 direction) {
        Vector2 unit = direction.LengthSquared() > 0 ? Vector2.Normalize(direction) : Vector2.Zero;
        const float half = StepArrowheadLength / 2;
        return new(tip - (unit * half), new((MathF.Abs(unit.X) * half) + (MathF.Abs(unit.Y) * StepArrowheadHalfWidth),
            (MathF.Abs(unit.Y) * half) + (MathF.Abs(unit.X) * StepArrowheadHalfWidth)));
    }

    /// <summary>Places and draws every badge above the nodes and labels (step.ts placeStepBadges, drawStepBadges).</summary>
    /// <remarks><paramref name="centers"/> are where the nodes are drawn, when the layout put them elsewhere than the graph's items.</remarks>
    private void DrawSteps(PixelSceneBuilder scene, StepLayer steps, Vector2 shift, Vector2[]? centers = null) {
        for (int i = 0; i < _boxes.Count; i++) {
            if (!_boxes[i].IsCluster)
                steps.Obstacles.Add(new((centers?[i] ?? Graph.Items[i].Center) + shift, new Vector2(Graph.Items[i].Width, Graph.Items[i].Height) / 2));
        }
        LabelFont font = _options.Font with { Size = StepBadgeFontSize };
        int line = _options.Theme?.Line ?? PixelScene.Foreground;
        foreach ((int e, int step, Vector2[] route) in steps.Edges) {
            string number = step.ToString(CultureInfo.InvariantCulture);
            float textWidth = font.Measure(number);
            float halfWidth = textWidth + (2 * StepBadgeTextPad) <= StepBadgeRadius * 2 ? StepBadgeRadius : MathF.Ceiling((textWidth / 2) + StepBadgePillPad);
            if (BadgePosition(route, halfWidth, steps.Obstacles) is not { } at)
                continue;
            TextColor own = _linkStyles[e].Style.Stroke;
            int fill = own.IsDefault ? line : own.Paint;
            int ink = own.IsDefault ? _options.Theme?.Background ?? 0xffffff : Ink(own.Rgb);
            if (halfWidth <= StepBadgeRadius)
                scene.FillEllipse(at, new Vector2(StepBadgeRadius), fill);
            else
                scene.FillRectangle(at - new Vector2(halfWidth, StepBadgeRadius), at + new Vector2(halfWidth, StepBadgeRadius), StepBadgeRadius, fill);
            new PixelText(number.AsMemory(), font, float.PositiveInfinity, false).Draw(scene, at, ink, LabelDecoration.None);
            steps.Obstacles.Add(new(at, new(halfWidth, StepBadgeRadius)));
        }
    }

    /// <summary>The theme's node text on <paramref name="fill"/> when it reads (WCAG AA), else black or white (core theme.ts ink).</summary>
    private int Ink(int fill) {
        int text = _options.Theme?.NodeText ?? PixelScene.Foreground;
        if (text >= 0 && PixelChart.ContrastRatio(text, fill) >= 4.5)
            return text;
        return PixelChart.ContrastRatio(0, fill) >= PixelChart.ContrastRatio(0xffffff, fill) ? 0 : 0xffffff;
    }

    /// <summary>The first candidate with room, else the roomiest one that does not overlap (step.ts chooseBadgePosition).</summary>
    private static Vector2? BadgePosition(ReadOnlySpan<Vector2> route, float halfWidth, List<StepObstacle> obstacles) {
        Vector2? best = null;
        float bestRoom = float.NegativeInfinity;
        foreach (float fraction in StepBadgeFractions) {
            if (Consider(PointAlong(route, fraction)))
                return best;
        }
        foreach (float offset in StepBadgeOffsets) {
            foreach (float fraction in StepBadgeFractions) {
                Vector2 point = PointAlong(route, fraction);
                Vector2 before = PointAlong(route, MathF.Max(fraction - StepTangentStep, 0)), after = PointAlong(route, MathF.Min(fraction + StepTangentStep, 1));
                float length = Vector2.Distance(before, after);
                if (length == 0)
                    continue;
                Vector2 normal = new(-(after.Y - before.Y) / length, (after.X - before.X) / length);
                if (Consider(point + (normal * offset)) || Consider(point - (normal * offset)))
                    return best;
            }
        }
        return bestRoom >= 0 ? best : null;

        bool Consider(Vector2 point) {
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
                return false;
            float room = RoomAround(point, halfWidth, obstacles);
            if (room >= StepBadgeGap) {
                best = point;
                return true;
            }
            if (room > bestRoom) {
                best = point;
                bestRoom = room;
            }
            return false;
        }
    }

    private static float RoomAround(Vector2 point, float halfWidth, List<StepObstacle> obstacles) {
        float best = float.PositiveInfinity;
        foreach (StepObstacle obstacle in obstacles) {
            float dx = MathF.Abs(point.X - obstacle.Center.X) - obstacle.Half.X - halfWidth;
            float dy = MathF.Abs(point.Y - obstacle.Center.Y) - obstacle.Half.Y - StepBadgeRadius;
            float distance = dx > 0 && dy > 0 ? MathF.Sqrt((dx * dx) + (dy * dy)) : MathF.Max(dx, dy);
            best = MathF.Min(best, distance);
        }
        return best;
    }

    private static Vector2 PointAlong(ReadOnlySpan<Vector2> points, float fraction) {
        if (points.Length == 1)
            return points[0];
        float total = 0;
        for (int i = 1; i < points.Length; i++)
            total += Vector2.Distance(points[i - 1], points[i]);
        float remaining = total * fraction;
        for (int i = 1; i < points.Length; i++) {
            float length = Vector2.Distance(points[i - 1], points[i]);
            if (remaining <= length && length > 0)
                return Between.Lerp(points[i - 1], points[i], remaining / length);
            remaining -= length;
        }
        return points[^1];
    }
}
