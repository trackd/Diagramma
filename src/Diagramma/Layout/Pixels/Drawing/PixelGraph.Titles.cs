using System.Numerics;
using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>
/// Where a titled frame's title sits, by Mermaid 13's <c>groupTitlePosition</c> for class namespaces, ER groups and state composites
/// (shared/src/config/group-title-position.ts, core/src/layout/title-ladder.ts, core/src/layout/layered/index.ts:239-258).
/// </summary>
internal sealed partial class PixelGraph : ITitledDrawing {
    private GraphTitles? _titles;
    private GraphTitles Titles => _titles ??= new GraphTitles(this);

    LayeredGraph ITitledDrawing.Graph => Graph;
    int ITitledDrawing.EdgeCount => _lines.Count;
    bool ITitledDrawing.HasLine(int edge) => !Graph.Edges[edge].Skipped;
    ReadOnlySpan<Vector2> ITitledDrawing.LineOf(int edge) => LineOf(edge);
    Vector2 ITitledDrawing.TitleSize(int group) => _boxes[group].Text.Size;
    Vector2 ITitledDrawing.TitleAt(int group, GroupTitlePlace place) => TitleAt(group, place);

    private Vector2 TitleAt(int group, GroupTitlePlace place) {
        LayeredGraph.Item item = Graph.Items[group];
        return TitleCenter(_boxes[group], item.Center, new(item.Width, item.Height), place);
    }

    /// <summary>The frames whose <c>auto</c> title is laid out at the bottom, on the second layout of the ladder.</summary>
    private HashSet<int>? _lowTitles;
    /// <summary>How many routes run through the <c>auto</c> titles on this layout.</summary>
    private int _titleCrossings;

    /// <summary>A frame's padding on its sides.</summary>
    private float ClusterSide(bool titled) => _state13 && titled ? StateRoom(StateGroupPad) : _clusterPadding;

    /// <summary>Mermaid 13's <c>groupPad</c> and <c>titlePad</c> (core/src/layout/units.ts), for state composites and their regions.</summary>
    private const float StateGroupPad = 20, StateTitlePad = 16;

    /// <summary>A state composite's length at the host's font size.</summary>
    private float StatePad(float length) => length * _options.Font.Size / 16;

    /// <summary>A state composite's padding, which narrows with the others where the page is too wide; its title keeps its place.</summary>
    private float StateRoom(float length) => StatePad(length) * _paddingScale;

    /// <summary>Per node, whether it holds concurrent regions and nothing beside them, found once for a state diagram.</summary>
    private bool[]? _tilesRegions;

    /// <summary>
    /// Whether a composite is split into regions that take all of its body. One reopened with plain states beside its regions keeps
    /// its padding, so that those do not touch its border (diagram-state layout/prepare.ts <c>mixed</c>).
    /// </summary>
    private bool TilesRegions(int index, List<GraphLayout.Node> nodes) {
        if (_tilesRegions is null) {
            var split = new bool[nodes.Count];
            foreach (GraphLayout.Node node in nodes) {
                if (node is { Region: true, Parent: >= 0 })
                    split[node.Parent] = true;
            }
            foreach (GraphLayout.Node node in nodes) {
                if (node is { Region: false, Parent: >= 0 })
                    split[node.Parent] = false;
            }
            _tilesRegions = split;
        }
        return index < _tilesRegions.Length && _tilesRegions[index];
    }

    /// <summary>
    /// The center of a frame's title at <paramref name="place"/>: midway down the band at its top or bottom, in the middle or the side
    /// padding in from the side the place names (core/src/layout/layered/index.ts:239-258).
    /// </summary>
    private Vector2 TitleCenter(Box box, Vector2 center, Vector2 size, GroupTitlePlace place) {
        // Class titles sit midway down a band of the title and the padding (diagram-class layout/prepare.ts).
        // An ER title is midway down its 16 px band (core/src/layout/layered/index.ts groupModels).
        float down = _state13 ? (StatePad(StateTitlePad) + box.Text.Size.Y) / 2 : _entityLines13 ? ((ErTitlePad * _paddingScale) + box.Text.Size.Y) / 2 : (box.Text.Size.Y + (_class13 ? _clusterPadding : _clusterPadding / 2)) / 2;
        float y = GraphTitles.IsLow(place) ? center.Y + (size.Y / 2) - down : center.Y - (size.Y / 2) + down;
        float reach = MathF.Max(0, (size.X / 2) - (_state13 ? StatePad(StateGroupPad) : ClusterSide(true)) - (box.Text.Size.X / 2));
        return new Vector2(GraphTitles.Across(place, center.X, reach), y);
    }

    /// <summary>
    /// The centre of a frame's title under the lanes engine: the middle of the <paramref name="band"/> the engine keeps for it
    /// (core/src/layout/swimlane/adapter.ts <c>titleOf</c>), held inside the frame as a state's is (diagram-state layout/layout.ts
    /// <c>seatTitles</c>). The band of a lane that runs across is at its side and only as wide as a line is high: there the title
    /// stands at that side of the frame's top, where Mermaid's other types let it hang out of the frame.
    /// </summary>
    private Vector2 LaneTitleCenter(Box box, Vector2 center, Vector2 size, Vector2 band) {
        float reach = MathF.Max(0, (size.X / 2) - (_state13 ? StatePad(StateGroupPad) : ClusterSide(true)) - (box.LabelSize.X / 2));
        return new(Math.Clamp(band.X, center.X - reach, center.X + reach), _state13 || _direction is FlowDirection.Right or FlowDirection.Left ? box.LabelCenter.Y : band.Y);
    }

    /// <summary>
    /// Gives each <c>auto</c> title its place on this layout: the first top place no route runs through, else the one fewest run
    /// through, the earliest on a tie. Returns how many routes run through the titles, and in <paramref name="crossed"/> the frames
    /// crossed at every top place, which a type with bottom titles lays out again with the title at <c>bottom-center</c>.
    /// </summary>
    private int PlaceAutoTitles(out HashSet<int>? crossed) {
        crossed = null;
        int total = 0;
        IndexRoutes();
        for (int i = 0; i < _boxes.Count; i++) {
            Box box = _boxes[i];
            if (box.TitlePlace != GroupTitlePlace.Auto && !(_lowTitles?.Contains(i) == true))
                continue;
            if (box.TitlePlace != GroupTitlePlace.Auto) {
                total += Titles.Crossings(i, TitleAt(i, box.TitlePlace));
                continue;
            }
            box.TitlePlace = Titles.BestAtTop(i, out int fewest);
            total += fewest;
            if (fewest > 0)
                (crossed ??= []).Add(i);
        }
        DropRoutes();
        return total;
    }

    /// <summary>The most room an edge's line asks for beside a caption, for <see cref="PlaceUsecaseHeaders"/>.</summary>
    private float _widestPadding;

    /// <summary>
    /// The curved lines of a drawing in lanes as points along each, while its titles are placed: a curve leaves its route's
    /// straight way by far more than the room round a title.
    /// </summary>
    private Vector2[]?[]? _curves;

    /// <summary>Where an edge's line runs, for the titles: its route, or points along its curve.</summary>
    private ReadOnlySpan<Vector2> LineOf(int edge) => _curves?[edge] ?? Graph.Route(edge);

    private void TraceCurves() {
        _curves = null;
        if (Graph.LaneFacts.Length == 0)
            return;
        PixelEdges? painter = null;
        for (int e = 0; e < _lines.Count; e++) {
            ReadOnlySpan<Vector2> route = Graph.Route(e);
            LayeredGraph.Edge edge = Graph.Edges[e];
            if (edge.Skipped || route.Length < 2)
                continue;
            EdgeCurve curve = CurveFor(route.Length, _lines[e].OfNote || edge.From == edge.To, edge.From == edge.To);
            if (curve is not (EdgeCurve.Sweep or EdgeCurve.SweepVertical))
                continue;
            (_curves ??= new Vector2[]?[_lines.Count])[e] = (painter ??= new PixelEdges()).Trace(route, curve == EdgeCurve.SweepVertical, _lines[e].Start != EdgeMarker.None, _lines[e].End != EdgeMarker.None);
        }
    }

    private void IndexRoutes() {
        TraceCurves();
        int titles = 0;
        foreach (Box box in _boxes)
            titles += box.IsCluster ? 1 : 0;
        if (!Titles.Index(titles))
            return;
        _widestPadding = 0;
        for (int e = 0; e < _lines.Count; e++) {
            if (!Graph.Edges[e].Skipped)
                _widestPadding = MathF.Max(_widestPadding, HeaderPadding(e));
        }
    }

    private void DropRoutes() {
        Titles.Drop();
        _curves = null;
    }
}
