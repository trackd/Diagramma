using System.Numerics;
using Diagramma.Layout.Pixels;
using Diagramma.Rendering;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

internal sealed partial class FlowchartPixelLowering {
    /// <summary>Mermaid 13's dotted edge: two on, two off, square ends.</summary>
    private static readonly StrokePattern DottedEdge = new(2, 2);

    /// <summary>The way a right-angled route leaves its box, for the curve drawn over it.</summary>
    private static EdgeCurve Curved(List<Vector2> route) =>
        route.Count < 2 || MathF.Abs(route[1].Y - route[0].Y) >= MathF.Abs(route[1].X - route[0].X) ? EdgeCurve.SweepVertical : EdgeCurve.Sweep;

    /// <summary>Where the drawing moved the layout to; with <see cref="DrawnLabel"/>, for tests of what was drawn.</summary>
    private Vector2 _shift;

    /// <summary>The center an edge's label was drawn at, in the drawing's coordinates.</summary>
    internal Vector2 DrawnLabel(int edge) => Graph.Edges[edge].Label + _shift;

    private GraphTitles? _titles;
    private GraphTitles Titles => _titles ??= new GraphTitles(this);

    LayeredGraph ITitledDrawing.Graph => Graph;
    int ITitledDrawing.EdgeCount => _lines.Count;
    bool ITitledDrawing.HasLine(int edge) => !Graph.Edges[edge].Skipped && _lines[edge].Stroke != FlowchartEdgeStroke.Invisible;
    ReadOnlySpan<Vector2> ITitledDrawing.LineOf(int edge) => Graph.Route(edge);
    Vector2 ITitledDrawing.TitleSize(int group) => _boxes[group].Text.Size;
    Vector2 ITitledDrawing.TitleAt(int group, GroupTitlePlace place) => ClusterTitle(group, place);

    private void IndexRoutes() {
        int titles = 0;
        foreach (Box box in _boxes)
            titles += box.IsCluster ? 1 : 0;
        Titles.Index(titles);
    }
}
