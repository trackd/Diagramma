using System.Numerics;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>Neo's horizontal outline paint, shared by SVG and CPU raster output.</summary>
internal static class AgentflowNeoPaint {
    internal static void Border(PixelSceneBuilder scene, ReadOnlySpan<Vector2> outline,
        (RgbaColor From, RgbaColor To) colors, float width) {
        if (outline.Length < 3 || !(width > 0))
            return;
        Vector2 min = outline[0], max = min;
        foreach (Vector2 point in outline) {
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        if (!(max.X > min.X))
            return;
        var gradient = new GeometryGradient(new(min.X, 0), new(max.X, 0), colors.From, colors.To);
        Span<Vector2> strip = stackalloc Vector2[4];
        Vector2 first = Offset(outline, 0, width / 2), previous = first;
        for (int i = 0; i < outline.Length; i++) {
            int next = (i + 1) % outline.Length;
            Vector2 following = next == 0 ? first : Offset(outline, next, width / 2);
            strip[0] = outline[i] + previous;
            strip[1] = outline[next] + following;
            strip[2] = outline[next] - following;
            strip[3] = outline[i] - previous;
            scene.FillGradientPolygon(strip, gradient);
            previous = following;
        }
    }

    private static Vector2 Offset(ReadOnlySpan<Vector2> outline, int index, float halfWidth) {
        Vector2 incoming = outline[index] - outline[(index + outline.Length - 1) % outline.Length];
        Vector2 outgoing = outline[(index + 1) % outline.Length] - outline[index];
        if (incoming.LengthSquared() < 0.000001f || outgoing.LengthSquared() < 0.000001f)
            return Vector2.Zero;
        incoming = Vector2.Normalize(incoming);
        outgoing = Vector2.Normalize(outgoing);
        Vector2 normal = new(-outgoing.Y, outgoing.X);
        Vector2 bisector = new(-incoming.Y - outgoing.Y, incoming.X + outgoing.X);
        if (bisector.LengthSquared() < 0.000001f)
            return normal * halfWidth;
        bisector = Vector2.Normalize(bisector);
        // Bound acute corners, including the document wave's joins, to keep ink near its contour.
        float denominator = Vector2.Dot(bisector, normal);
        return bisector * MathF.Min(halfWidth / MathF.Max(0.25f, denominator), halfWidth * 4);
    }
}
