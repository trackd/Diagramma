using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Drawing;

internal sealed partial class PixelGraph {
    /// <summary>The most boxes times points of curves looked at in a drawing.</summary>
    private const int MostCurvePoints = 20_000_000;

    /// <summary>
    /// Keeps the curve of a lane's line off the boxes its route goes round. A B-spline cuts the corners of its route by a sixth of the
    /// legs and a sweep turns over all of them, which on a long one is into the boxes beside it: more points at a corner hold the curve there, as far apart as is
    /// clear of the boxes, so that a turn stays as wide as it can. Mermaid 13 leaves the line behind the box.
    /// </summary>
    private void HoldCurve(int edge, List<Vector2> route, Vector2 shift, PixelEdges painter, EdgeCurve kind, ref long work) {
        if (route.Count < 3 || !Cuts(route, ref work))
            return;
        Vector2[] corners = [.. route];
        foreach (float reach in (ReadOnlySpan<float>)[96, 48, 24, 12]) {
            route.Clear();
            route.Add(corners[0]);
            for (int i = 1; i < corners.Length; i++) {
                Vector2 leg = corners[i] - corners[i - 1];
                float length = leg.Length();
                bool starts = i > 1, ends = i < corners.Length - 1;
                // A leg between two corners has a point for each, or one in its middle where it is short.
                if (length > reach * (starts && ends ? 2 : 1)) {
                    if (starts)
                        route.Add(corners[i - 1] + (leg * (reach / length)));
                    if (ends)
                        route.Add(corners[i] - (leg * (reach / length)));
                }
                else if (starts && ends && length > 0) {
                    route.Add((corners[i] + corners[i - 1]) / 2);
                }

                route.Add(corners[i]);
            }
            if (!Cuts(route, ref work))
                return;
        }

        bool Cuts(List<Vector2> points, ref long work) {
            Vector2[] curve = kind == EdgeCurve.Basis ? painter.TraceBasis(CollectionsMarshal.AsSpan(points))
                : painter.Trace(CollectionsMarshal.AsSpan(points), kind == EdgeCurve.SweepVertical, _lines[edge].Start != EdgeMarker.None, _lines[edge].End != EdgeMarker.None);
            if ((work += curve.Length + _boxes.Count) > MostCurvePoints)
                return false;
            (Vector2 low, Vector2 high) = (curve[0], curve[0]);
            foreach (Vector2 point in curve)
                (low, high) = (Vector2.Min(low, point), Vector2.Max(high, point));
            for (int i = 0; i < _boxes.Count; i++) {
                if (_boxes[i].IsCluster || i == Graph.Edges[edge].From || i == Graph.Edges[edge].To)
                    continue;
                LayeredGraph.Item box = Graph.Items[i];
                Vector2 min = new Vector2(box.Left + 1, box.Top + 1) + shift, max = new Vector2(box.Right - 1, box.Bottom - 1) + shift;
                if (low.X >= max.X || high.X <= min.X || low.Y >= max.Y || high.Y <= min.Y)
                    continue;
                work += curve.Length;
                for (int k = 1; k < curve.Length; k++) {
                    if (PixelRoutes.Crosses(curve[k - 1], curve[k], min, max))
                        return true;
                }
            }
            return false;
        }
    }
}
