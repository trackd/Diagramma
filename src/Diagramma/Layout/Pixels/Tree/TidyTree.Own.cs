namespace Diagramma.Layout.Pixels.Tree;

internal sealed partial class TidyTree {
    /// <summary>The least length of a link between a box and a group around it.</summary>
    private const double OwnLength = 20;
    /// <summary>Between the foot of a title and the mark of such a link below it; a state's line starts at the rule under its title.</summary>
    private const double TitleClear = 5;
    /// <summary>What shows of such a link beside its label, on both sides together, and the length of an arrowhead.</summary>
    private const double OwnStub = 16, ArrowRoom = 11;

    /// <summary>Up to so many links of one box to one side have the room of one label; more of them that of up to <see cref="MostRows"/> labels.</summary>
    private const int FewLinks = 4, MostRows = 24;

    /// <summary>
    /// A link between a box and a group around it: the two, the side it runs to, how far from the box's middle it leaves, and whether it
    /// is one of so many there that a label without a clear place on its line stays on the line.
    /// </summary>
    private readonly record struct OwnLink(int Member, int Group, TreeSide Side, double Along, bool Many = false);

    private OwnLink?[]? _own;

    /// <summary>
    /// Gives each link between a box and a group around it a straight way to the group's frame, and the frame the room its marks and
    /// label need there: against the flow from a box whose parent is outside the group, else with it from a box without children, else
    /// across. Mermaid 13's tidy-tree plugin draws it from middle to middle (routes.ts <c>routeNonTreeEdge</c>), in what room there is.
    /// </summary>
    private void PlaceOwn(TreeDirection direction) {
        TreeEdge[] edges = _graph.Edges;
        int n = _graph.NodeCount;
        Dictionary<(int Member, TreeSide Side), (int Links, double Width, double Height)>? count = null;
        for (int e = 0; e < edges.Length; e++) {
            (int from, int to) = (edges[e].Source, edges[e].Target);
            (int member, int group) = to >= n && from != to && _hierarchy.Within(from, to - n) ? (from, to - n)
                : from >= n && from != to && _hierarchy.Within(to, from - n) ? (to, from - n) : (-1, -1);
            if (member < 0)
                continue;
            _own ??= new OwnLink?[edges.Length];
            count ??= [];
            TreeSide side = member >= n || _forest.Parent[member] < 0 || !_hierarchy.Within(_forest.Parent[member], group) ? Entry(direction)
                : _forest.Of(member).IsEmpty ? Exit(direction)
                : Horizontal(direction) ? TreeSide.Bottom : TreeSide.Right;
            (int links, double width, double height) = count.GetValueOrDefault((member, side));
            count[(member, side)] = edges[e].HasLabel
                ? (links + 1, Math.Max(width, edges[e].LabelWidth + LabelPlacer.Gap), Math.Max(height, edges[e].LabelHeight + LabelPlacer.Gap)) : (links + 1, width, height);
            _own[e] = new(member, group, side, 0);
        }
        if (_own is null || count is null)
            return;
        var nth = new Dictionary<(int, TreeSide), int>(count.Count);
        for (int e = 0; e < edges.Length; e++) {
            if (_own[e] is not { } link)
                continue;
            // The tree's own link has the middle of the side it enters by.
            int taken = link.Member < n && link.Side == Entry(direction) && _forest.Parent[link.Member] >= 0 ? 1 : 0;
            (int links, double width, double height) = count[(link.Member, link.Side)];
            MakeRoom(ref _graph.Groups[link.Group], edges[e], link.Side, Rows(link, links, width, height));
            int all = links + taken, at = nth.GetValueOrDefault((link.Member, link.Side)) + taken;
            nth[(link.Member, link.Side)] = at + 1 - taken;
            // An inner group's own link keeps off the middle, where one of its boxes may have a link to the same frame.
            _own[e] = link with { Along = at == 0 ? (link.Member >= n && all == 1 ? 0.3 : 0) : (at % 2 == 1 ? -0.4 : 0.4) * ((at + 1) / 2) / Math.Max(1, all / 2), Many = links > FewLinks };
        }

        // How many labels stand one behind another beside the box: as many as don't fit along it.
        int Rows(in OwnLink link, int links, double width, double height) {
            if (links <= FewLinks || width == 0)
                return 1;
            bool upright = link.Side is TreeSide.Top or TreeSide.Bottom;
            double along = link.Member >= n ? 0 : upright ? _graph.Width[link.Member] : _graph.Height[link.Member];
            return (int)Math.Clamp(Math.Ceiling(links * (upright ? width : height) / Math.Max(along, 40)) + 1, 1, Math.Min(links, MostRows));
        }

        static void MakeRoom(ref TreeGroup group, in TreeEdge edge, TreeSide side, int rows) {
            bool upright = side is TreeSide.Top or TreeSide.Bottom;
            double label = edge.HasLabel ? (rows * (upright ? edge.LabelHeight : edge.LabelWidth)) + ((rows - 1) * LabelPlacer.Gap) + OwnStub : 0;
            double room = Math.Max(OwnLength, edge.OwnTail + edge.OwnHead + label);
            switch (side) {
                case TreeSide.Top:
                    group.PadTop = Math.Max(group.PadTop, room + group.Header);
                    break;
                case TreeSide.Bottom:
                    group.PadBottom = Math.Max(group.PadBottom, room);
                    break;
                case TreeSide.Left:
                    group.PadLeft = Math.Max(group.PadLeft, room);
                    break;
                default:
                    group.PadRight = Math.Max(group.PadRight, room);
                    break;
            }
        }
    }

    /// <summary>Routes a link between a box and a group around it, by the first of the four sides with nothing in the way; false when none is free.</summary>
    private bool RouteOwn(OwnLink link, bool toGroup, TreeRect[] boxes, bool[] hasBox, List<(double X, double Y)> points, out TreeSide from, out TreeSide to) {
        int n = _graph.NodeCount;
        TreeRect box = boxes[link.Member], frame = boxes[n + link.Group];
        (from, to) = (link.Side, link.Side);
        if (!hasBox[link.Member] || !hasBox[n + link.Group])
            return false;
        for (int turn = 0; turn < 4; turn++) {
            // The side itself, the one across from it, then the other two.
            TreeSide side = (link.Side, turn) switch {
                (_, 0) => link.Side,
                (TreeSide.Top, 1) => TreeSide.Bottom,
                (TreeSide.Bottom, 1) => TreeSide.Top,
                (TreeSide.Left, 1) => TreeSide.Right,
                (TreeSide.Right, 1) => TreeSide.Left,
                (TreeSide.Top or TreeSide.Bottom, 2) => TreeSide.Right,
                (TreeSide.Top or TreeSide.Bottom, _) => TreeSide.Left,
                (_, 2) => TreeSide.Bottom,
                _ => TreeSide.Top,
            };
            double x = box.CenterX + (link.Along * (box.X1 - box.X0)), y = box.CenterY + (link.Along * (box.Y1 - box.Y0));
            // A line up through the title stops below it.
            double top = frame.Y0 + (Math.Abs(x - frame.CenterX) < (_graph.Groups[link.Group].TitleSpan / 2) + LabelPlacer.Gap ? _graph.Groups[link.Group].Header : 0);
            ((double X, double Y) near, (double X, double Y) far) = side switch {
                TreeSide.Top => ((x, box.Y0), (x, top)),
                TreeSide.Bottom => ((x, box.Y1), (x, frame.Y1)),
                TreeSide.Left => ((box.X0, y), (frame.X0, y)),
                _ => ((box.X1, y), (frame.X1, y)),
            };
            TreeRect way = new(Math.Min(near.X, far.X), Math.Min(near.Y, far.Y), Math.Max(near.X, far.X), Math.Max(near.Y, far.Y));
            if (!IsFree(way))
                continue;
            points.Add(toGroup ? near : far);
            points.Add(toGroup ? far : near);
            (from, to) = (side, side);
            return true;
        }
        return false;

        bool IsFree(in TreeRect way) {
            for (int i = 0; i < boxes.Length; i++) {
                if (i == link.Member || i == n + link.Group || !hasBox[i] || (i >= n && _hierarchy.Within(link.Member, i - n)))
                    continue;
                ref readonly TreeRect other = ref boxes[i];
                if (way.X0 <= other.X1 && way.X1 >= other.X0 && way.Y0 <= other.Y1 && way.Y1 >= other.Y0
                    && _hierarchy.Within(i, link.Group) && !(link.Member >= n && _hierarchy.Within(i, link.Member - n))) {
                    return false;
                }
            }
            return true;
        }
    }
}
