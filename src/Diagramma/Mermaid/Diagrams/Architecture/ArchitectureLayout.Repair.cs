using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.Architecture;

/// <summary>
/// Mermaid 13's repair router for text output (core/src/ascii/repair.ts), as its architecture text uses it: every edge keeps its
/// seeded cell route except the stretches that collide, which an A* over cells with a turn penalty takes round what they hit.
/// Service and junction boxes are walls; a group's frame may only be crossed straight through, by an edge with exactly one end
/// inside the group; another edge's cell may be crossed at right angles where both run straight through it, and an edge's end
/// cell is its own. Edges are taken in order, each finished route marked before the next, so the result is deterministic; a
/// stretch no window finds a way round keeps its seeded cells and is reported.
/// </summary>
internal static partial class ArchitectureLayout {
    private const int Vertical = (1 << Up) | (1 << Down), Horizontal = (1 << Left) | (1 << Right);
    /// <summary>Reserves an edge end: anything else in that cell collides.</summary>
    private const int EndArms = 0xf;
    private const int TurnPenalty = 3, MaxSearch = 400_000, MaxExpanded = 1_000_000;

    /// <summary>An edge as the router reads it: the boxes it joins, the arms into them at its ends, and its end cells.</summary>
    private sealed class RouteEdge(int index, int source, int target, int sourceArm, int targetArm) {
        internal readonly int Index = index, Source = source, Target = target, SourceArm = sourceArm, TargetArm = targetArm;
        internal bool Loop => Source == Target;
        internal readonly HashSet<int> Ends = [];
        /// <summary>Whether both its ends are on one cell.</summary>
        internal bool EndTwice;
    }

    /// <summary>A set of cells that empties at no cost: a cell is in it when its stamp is the current one. A repair keeps two for all its edges.</summary>
    private sealed class CellMarks(int cells) {
        private uint[] _at = [];
        private uint _run;
        // A route may leave the page, where a cell has no place in the array.
        private readonly HashSet<int> _outside = [];

        internal void Clear() {
            if (_at.Length == 0)
                _at = new uint[cells];
            _run++;
            if (_outside.Count > 0)
                _outside.Clear();
        }

        internal bool Add(int cell) {
            if ((uint)cell >= (uint)_at.Length)
                return _outside.Add(cell);
            bool added = _at[cell] != _run;
            _at[cell] = _run;
            return added;
        }

        internal bool Contains(int cell) => (uint)cell < (uint)_at.Length ? _at[cell] == _run : _outside.Contains(cell);
    }

    /// <summary>What is where: walls, frames and the cells edges already use (Mermaid's <c>Field</c>).</summary>
    private sealed class RouteField {
        internal readonly int Width, Height;
        private readonly List<Node> _nodes;
        private readonly int[] _box;
        private readonly Dictionary<int, List<(int Group, int Across)>> _frames = [];
        // How often each arm of a cell is taken, 16 bits an arm: a cell under thousands of edges is read as fast as one under two.
        private readonly Dictionary<int, ulong> _taken = [];
        /// <summary>The searches' cell work so far, all edges together.</summary>
        internal int Expanded;
        // The search's per-state tables, shared by the searches of one repair: a state is reached in the current search when its
        // stamp is that search's number.
        private int[] _cost = [], _from = [];
        private uint[] _stamp = [];
        private uint _searches;
        private readonly PriorityQueue<int, (int Key, int Order)> _open = new();

        internal RouteField(int width, int height, List<Node> nodes, CellBox[] boxes) {
            (Width, Height, _nodes) = (Math.Max(0, width), Math.Max(0, height), nodes);
            _box = new int[Width * Height];
            for (int i = 0; i < boxes.Length; i++) {
                CellBox box = boxes[i];
                if (nodes[i].Shape == ShapeKind.Cluster) {
                    Frame(box, i);
                    continue;
                }
                for (int y = Math.Max(box.Y, 0); y <= Math.Min(box.Y + box.Height - 1, Height - 1); y++) {
                    for (int x = Math.Max(box.X, 0); x <= Math.Min(box.X + box.Width - 1, Width - 1); x++)
                        _box[Index(x, y)] = i + 1;
                }
            }
        }

        internal bool InPage(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        internal int Index(int x, int y) => (y * Width) + x;

        /// <summary>Whether <paramref name="item"/> lies inside group <paramref name="group"/>.</summary>
        private bool Inside(int item, int group) {
            for (int parent = _nodes[item].Parent; parent >= 0; parent = _nodes[parent].Parent) {
                if (parent == group)
                    return true;
            }
            return false;
        }

        internal void Occupy(int cell, int arms) {
            ref ulong taken = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(_taken, cell, out _);
            for (int arm = 0; arm < 4; arm++)
                taken += (ulong)((arms >> arm) & 1) << (arm * 16);
        }

        /// <summary>Reserves an end of <paramref name="edge"/>, which its own cells may use.</summary>
        internal void OccupyEnd(RouteEdge edge, int cell) {
            edge.EndTwice |= !edge.Ends.Add(cell);
            Occupy(cell, EndArms);
        }

        /// <summary>Whether <paramref name="edge"/> runs into something when it uses cell (x, y) with <paramref name="arms"/>.</summary>
        internal bool Collides(RouteEdge edge, int x, int y, int arms) {
            if (!InPage(x, y))
                return true;
            int cell = Index(x, y);
            if (_box[cell] != 0)
                return true;
            if (_frames.TryGetValue(cell, out List<(int Group, int Across)>? frames)) {
                foreach ((int group, int across) in frames) {
                    // An edge between a group and its own member ends on that group's border.
                    if ((group == edge.Source || group == edge.Target) && edge.Ends.Contains(cell))
                        continue;
                    bool crosses = Inside(edge.Source, group) != Inside(edge.Target, group);
                    if (!crosses || across == 0 || arms != across)
                        return true;
                }
            }
            if (!_taken.TryGetValue(cell, out ulong taken))
                return false;
            // Only the edges before it are on the page yet, and of itself its ends.
            int own = !edge.Ends.Contains(cell) ? 0 : edge.EndTwice ? 2 : 1;
            int used = 0;
            for (int arm = 0; arm < 4; arm++)
                used |= unchecked((ushort)(taken >> (arm * 16))) > own ? 1 << arm : 0; // the arm's own 16 bits
            return used != 0 && ((used & arms) != 0 || !Straight(used) || !Straight(arms));
        }

        private static bool Straight(int arms) => arms is Vertical or Horizontal;

        private void Frame(CellBox box, int group) {
            int left = box.X, top = box.Y, right = box.X + box.Width - 1, bottom = box.Y + box.Height - 1;
            for (int x = left; x <= right; x++) {
                bool corner = x == left || x == right;
                Add(x, top, corner ? 0 : Vertical);
                if (bottom != top)
                    Add(x, bottom, corner ? 0 : Vertical);
            }
            for (int y = top + 1; y < bottom; y++) {
                Add(left, y, Horizontal);
                if (right != left)
                    Add(right, y, Horizontal);
            }

            void Add(int x, int y, int across) {
                if (!InPage(x, y))
                    return;
                int cell = Index(x, y);
                if (!_frames.TryGetValue(cell, out List<(int Group, int Across)>? list))
                    _frames[cell] = list = [];
                list.Add((group, across));
            }
        }

        /// <summary>
        /// Mermaid's <c>search</c>: A* from <paramref name="start"/> (reached travelling <paramref name="inward"/>) to
        /// <paramref name="goal"/>, left travelling <paramref name="goalOut"/>, inside the window, off <paramref name="own"/>
        /// cells. The cells after the start up to the goal, or null.
        /// </summary>
        internal List<(int X, int Y)>? Search(RouteEdge edge, (int X, int Y) start, int inward, (int X, int Y) goal, int goalOut,
            (int Left, int Top, int Right, int Bottom) window, CellMarks own) {
            WorkWatch.Check();
            int columns = window.Right - window.Left + 1, rows = window.Bottom - window.Top + 1;
            int states = columns * rows * 4, target = states;
            if (_stamp.Length < states + 1) {
                (_cost, _from, _stamp) = (new int[states + 1], new int[states + 1], new uint[states + 1]);
                _searches = 0;
            }
            uint run = ++_searches;
            _open.Clear();
            int first = State(start.X, start.Y, inward);
            Reach(first, 0, -1);
            _open.Enqueue(first, (Distance(start.X, start.Y), 0));
            int order = 1, expanded = 0;
            while (_open.TryDequeue(out int current, out _)) {
                if (current == target)
                    break;
                if (++expanded > MaxSearch || Expanded >= MaxExpanded)
                    return null;
                Expanded++;
                int direction = current % 4, local = current / 4;
                int x = (local % columns) + window.Left, y = (local / columns) + window.Top;
                int cost = _cost[current];
                for (int next = 0; next < 4; next++) {
                    if (next == Opposite(direction) || Collides(edge, x, y, (1 << Opposite(direction)) | (1 << next)))
                        continue;
                    int nx = x + Dx(next), ny = y + Dy(next);
                    if (nx < window.Left || nx > window.Right || ny < window.Top || ny > window.Bottom)
                        continue;
                    int reached = cost + 1 + (next == direction ? 0 : TurnPenalty);
                    if (nx == goal.X && ny == goal.Y) {
                        // No U-turn into the goal: the route goes on from there the way it leaves.
                        if (next == Opposite(goalOut) || Collides(edge, nx, ny, (1 << Opposite(next)) | (1 << goalOut)))
                            continue;
                        int total = reached + (next == goalOut ? 0 : TurnPenalty);
                        if (total < CostOf(target)) {
                            Reach(target, total, current);
                            _open.Enqueue(target, (total, order++));
                        }
                        continue;
                    }
                    // The edge's own route before the start and after the goal is not crossed or doubled back over.
                    if (own.Contains(Index(nx, ny)))
                        continue;
                    int state = State(nx, ny, next);
                    if (reached < CostOf(state)) {
                        Reach(state, reached, current);
                        _open.Enqueue(state, (reached + Distance(nx, ny), order++));
                    }
                }
            }
            if (_stamp[target] != run)
                return null;
            var cells = new List<(int X, int Y)> { goal };
            for (int at = _from[target]; at != first; at = _from[at]) {
                int local = at / 4;
                cells.Add(((local % columns) + window.Left, (local / columns) + window.Top));
            }
            cells.Reverse();
            return cells;

            int State(int sx, int sy, int d) {
                return ((((sy - window.Top) * columns) + (sx - window.Left)) * 4) + d;
            }

            int Distance(int dx, int dy) {
                return Math.Abs(dx - goal.X) + Math.Abs(dy - goal.Y);
            }

            int CostOf(int state) {
                return _stamp[state] == run ? _cost[state] : int.MaxValue;
            }

            void Reach(int state, int value, int previous) {
                _stamp[state] = run;
                _cost[state] = value;
                _from[state] = previous;
            }
        }
    }

    /// <summary>The direction from cell <paramref name="i"/> of a path to the next.</summary>
    private static int Step(List<(int X, int Y)> path, int i) => Toward(path[i], path[i + 1]);

    /// <summary>The arms of cell <paramref name="i"/> of a path: the way it comes in and the way it goes on, an end's into its box.</summary>
    private static int ArmsAt(List<(int X, int Y)> path, int i, RouteEdge edge) {
        int last = path.Count - 1;
        int enter = i == 0 ? edge.SourceArm : Opposite(Step(path, i - 1));
        int leave = i == last ? edge.TargetArm : Step(path, i);
        return (1 << enter) | (1 << leave);
    }

    /// <summary>
    /// Mermaid's <c>repairRoutes</c> over the seeded cell routes, in edge order; the routes come back as corner lines. Edges with a
    /// collision no route was found round are added to <paramref name="unresolved"/>.
    /// </summary>
    private static void Repair(RouteField field, RouteEdge[] edges, List<(int X, int Y)>[] routes, SortedSet<int> unresolved) {
        var paths = new List<(int X, int Y)>[edges.Length];
        CellMarks seen = new(field.Width * field.Height), own = new(field.Width * field.Height);
        bool[] bad = [];
        for (int i = 0; i < edges.Length; i++) {
            paths[i] = RouteCells(routes[i]);
            int last = paths[i].Count - 1;
            for (int end = 0; end <= last; end += Math.Max(1, last)) {
                (int x, int y) = paths[i][end];
                if (!field.InPage(x, y))
                    continue;
                field.OccupyEnd(edges[i], field.Index(x, y));
            }
        }
        for (int i = 0; i < edges.Length; i++) {
            RouteEdge edge = edges[i];
            List<(int X, int Y)> path = paths[i];
            List<(int X, int Y)> fixedPath = edge.Loop ? path : Fix(edge, path);
            if (edge.Loop && Collisions(edge, path))
                unresolved.Add(i);
            for (int c = 1; c < fixedPath.Count - 1; c++) {
                (int x, int y) = fixedPath[c];
                if (field.InPage(x, y))
                    field.Occupy(field.Index(x, y), ArmsAt(fixedPath, c, edge));
            }
            routes[i] = Corners(fixedPath);
        }

        // What each cell of a path runs into, or a cell the same route already passed.
        bool Hit(RouteEdge edge, List<(int X, int Y)> path, int i) {
            (int x, int y) = path[i];
            return !seen.Add(field.Index(x, y)) || field.Collides(edge, x, y, ArmsAt(path, i, edge));
        }

        bool Collisions(RouteEdge edge, List<(int X, int Y)> path) {
            seen.Clear();
            bool any = false;
            for (int i = 0; i < path.Count; i++)
                any |= Hit(edge, path, i);
            return any;
        }

        // Mermaid's repair: each colliding stretch searched round, the rest kept.
        List<(int X, int Y)> Fix(RouteEdge edge, List<(int X, int Y)> path) {
            int n = path.Count - 1;
            seen.Clear();
            if (bad.Length <= n)
                bad = new bool[Math.Max(n + 1, bad.Length * 2)];
            bool interior = false;
            for (int i = 0; i <= n; i++) {
                bad[i] = Hit(edge, path, i);
                interior |= bad[i] && i > 0 && i < n;
            }
            if (bad[0] || bad[n])
                unresolved.Add(edge.Index);
            if (!interior)
                return path;
            var result = new List<(int X, int Y)>(path.Count) { path[0] };
            int k = 0;
            bool changed = false;
            while (true) {
                int b = k + 1;
                while (b < n && !bad[b])
                    b++;
                if (b >= n) {
                    Copy(k + 1, n);
                    break;
                }
                Copy(k + 1, b - 1);
                int s = b - 1, t = b + 1;
                while (t < n && bad[t])
                    t++;
                int m = result.Count - 1;
                int inward = m == 0 ? Opposite(edge.SourceArm) : Step(result, m - 1);
                if (Detour(edge, path, result, s, t, inward) is ( { } cells, int end)) {
                    t = end;
                    result.AddRange(cells);
                    changed = true;
                }
                else {
                    Copy(b, t);
                    unresolved.Add(edge.Index);
                }
                k = t;
                if (k >= n)
                    break;
            }
            if (!changed)
                return path;
            // A detour may still cross its own new cells: reported rather than drawn as a silent loop.
            seen.Clear();
            foreach ((int x, int y) in result) {
                if (!seen.Add(field.Index(x, y)))
                    unresolved.Add(edge.Index);
            }
            return result;

            void Copy(int from, int to) {
                for (int i = from; i <= to; i++)
                    result.Add(path[i]);
            }
        }

        // Searches round one colliding stretch: to its first clean cell after, then to the end, in growing windows.
        (List<(int X, int Y)>? Cells, int End) Detour(RouteEdge edge, List<(int X, int Y)> path, List<(int X, int Y)> sofar, int s, int t, int inward) {
            int n = path.Count - 1;
            (int X, int Y) start = path[s];
            for (int attempt = t == n ? 1 : 0; attempt < 2; attempt++) {
                int end = attempt == 0 ? t : n;
                int goalOut = end == n ? edge.TargetArm : Step(path, end);
                int left = start.X, top = start.Y, right = start.X, bottom = start.Y;
                for (int i = s; i <= end; i++)
                    (left, top, right, bottom) = (Math.Min(left, path[i].X), Math.Min(top, path[i].Y), Math.Max(right, path[i].X), Math.Max(bottom, path[i].Y));
                own.Clear();
                foreach ((int x, int y) in sofar)
                    own.Add(field.Index(x, y));
                for (int i = end + 1; i < path.Count; i++)
                    own.Add(field.Index(path[i].X, path[i].Y));
                foreach (int margin in (ReadOnlySpan<int>)[4, 16, 64]) {
                    (int, int, int, int) window = (Math.Max(0, left - margin), Math.Max(0, top - margin), Math.Min(field.Width - 1, right + margin), Math.Min(field.Height - 1, bottom + margin));
                    if (field.Search(edge, start, inward, path[end], goalOut, window, own) is { } cells)
                        return (cells, end);
                }
            }
            return (null, 0);
        }
    }

    /// <summary>Mermaid's <c>corners</c>: a cell path's first and last cells and every cell where it turns.</summary>
    private static List<(int X, int Y)> Corners(List<(int X, int Y)> path) {
        var corners = new List<(int X, int Y)>();
        for (int i = 0; i < path.Count; i++) {
            if (i > 0 && i < path.Count - 1 && Step(path, i - 1) == Step(path, i))
                continue;
            corners.Add(path[i]);
        }
        return corners;
    }
}
