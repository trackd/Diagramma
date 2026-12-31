namespace Diagramma.Layout.Pixels.Tree;

internal sealed partial class TidyTree {
    /// <summary>How a group too narrow for its title grows (groups.ts <c>WidenMode</c>).</summary>
    private enum WidenMode : byte { Symmetric, Right, Left }

    /// <summary>Each item's groups, nearest first, and the groups innermost first (groups.ts <c>GroupHierarchy</c>).</summary>
    private sealed class Hierarchy {
        private readonly int[] _start, _count, _list;
        internal readonly int[] InnerFirst;

        internal Hierarchy(TidyTreeGraph graph) {
            int n = graph.NodeCount, g = graph.GroupCount;
            _start = new int[n + g];
            _count = new int[n + g];
            var list = new List<int>();
            Span<bool> seen = g <= 512 ? stackalloc bool[g] : new bool[g];
            for (int item = 0; item < n + g; item++) {
                _start[item] = list.Count;
                seen.Clear();
                int cur = item < n ? graph.NodeParent[item] : graph.Groups[item - n].Parent;
                while (cur >= 0 && cur < g && !seen[cur]) {
                    seen[cur] = true;
                    list.Add(cur);
                    cur = graph.Groups[cur].Parent;
                }
                _count[item] = list.Count - _start[item];
            }
            _list = [.. list];
            InnerFirst = new int[g];
            for (int k = 0; k < g; k++)
                InnerFirst[k] = k;
            // Deepest first, then in source order (a stable sort by depth).
            long[] keys = new long[g];
            for (int k = 0; k < g; k++)
                keys[k] = ((long)(int.MaxValue - _count[n + k]) << 32) | (uint)k;
            Array.Sort(keys, InnerFirst);
        }

        internal ReadOnlySpan<int> Of(int item) => _list.AsSpan(_start[item], _count[item]);

        internal bool Within(int item, int group) => Of(item).Contains(group);

        /// <summary>The padding an edge from <paramref name="parent"/> to <paramref name="child"/> crosses (groupBoundaryDepthGap).</summary>
        internal double BoundaryDepthGap(TidyTreeGraph graph, int parent, int child, TreeDirection direction, double spacing) {
            ReadOnlySpan<int> parentSet = Of(parent), childSet = Of(child);
            double total = 0;
            foreach (int g in parentSet) {
                if (!childSet.Contains(g))
                    total += Padding(graph.Groups[g], Exit(direction));
            }
            foreach (int g in childSet) {
                if (!parentSet.Contains(g))
                    total += Padding(graph.Groups[g], Entry(direction));
            }
            return total > 0 ? total + spacing : 0;
        }
    }

    internal static TreeSide Exit(TreeDirection direction) => direction switch {
        TreeDirection.TB => TreeSide.Bottom,
        TreeDirection.BT => TreeSide.Top,
        TreeDirection.LR => TreeSide.Right,
        _ => TreeSide.Left,
    };

    internal static TreeSide Entry(TreeDirection direction) => direction switch {
        TreeDirection.TB => TreeSide.Top,
        TreeDirection.BT => TreeSide.Bottom,
        TreeDirection.LR => TreeSide.Left,
        _ => TreeSide.Right,
    };

    private static double Padding(in TreeGroup group, TreeSide side) => side switch {
        TreeSide.Top => group.PadTop,
        TreeSide.Bottom => group.PadBottom,
        TreeSide.Left => group.PadLeft,
        _ => group.PadRight,
    };

    private WidenMode[]? WidenModes(bool twoSided, TreeDirection direction, sbyte[]? side) {
        int g = _graph.GroupCount;
        if (g == 0 || (!twoSided && direction is TreeDirection.TB or TreeDirection.BT))
            return null;
        var modes = new WidenMode[g];
        if (!twoSided) {
            Array.Fill(modes, direction == TreeDirection.LR ? WidenMode.Right : WidenMode.Left);
            return modes;
        }
        byte[] mask = new byte[g];
        for (int i = 0; i < _graph.NodeCount; i++) {
            byte bit = side![i] switch { 1 => 1, -1 => 2, _ => 4 };
            foreach (int group in _hierarchy.Of(i))
                mask[group] |= bit;
        }
        for (int k = 0; k < g; k++)
            modes[k] = mask[k] switch { 1 => WidenMode.Right, 2 => WidenMode.Left, _ => WidenMode.Symmetric };
        return modes;
    }

    /// <summary>
    /// Group boxes and the separation of overlapping groups (groups.ts). The overlap passes are quadratic per pass, so they
    /// stop once <see cref="WorkBudget"/> box tests are spent; the drawing then keeps what overlap remains.
    /// </summary>
    private sealed class GroupState {

        private readonly TidyTree _tree;
        private readonly TidyTreeGraph _graph;
        private readonly Hierarchy _hierarchy;
        private readonly Forest _forest;
        private readonly (double X, double Y)[] _centers;
        private readonly TreeRect[] _boxes;
        private readonly bool[] _hasBox;
        private readonly bool _acrossY;
        private readonly WidenMode[]? _widen;
        private readonly TreeRect[] _content;
        private readonly bool[] _hasContent, _populated;
        private readonly int _n, _words;
        private readonly ulong[] _onlyLeft, _onlyRight;
        private long _work;
        private double _room;
        private (double X, double Y)[]? _keptCenters;
        private TreeRect[]? _keptBoxes;
        private bool _undone;

        internal GroupState(TidyTree tree, (double X, double Y)[] centers, TreeRect[] boxes, bool[] hasBox, bool acrossY, WidenMode[]? widen) {
            _tree = tree;
            _graph = tree._graph;
            _hierarchy = tree._hierarchy;
            _forest = tree._forest;
            (_centers, _boxes, _hasBox, _acrossY, _widen) = (centers, boxes, hasBox, acrossY, widen);
            _n = _graph.NodeCount;
            int g = _graph.GroupCount;
            _content = new TreeRect[g];
            _hasContent = new bool[g];
            _populated = new bool[g];
            _words = (g + 63) / 64;
            _onlyLeft = new ulong[_words];
            _onlyRight = new ulong[_words];
        }

        internal long Work => _work;

        private WidenMode Mode(int g) => _widen is null ? WidenMode.Symmetric : _widen[g];

        private TreeRect Wrap(int g, in TreeRect content, WidenMode mode) {
            ref readonly TreeGroup group = ref _graph.Groups[g];
            double x0 = content.X0 - group.PadLeft, x1 = content.X1 + group.PadRight;
            double deficit = group.TitleWidth + group.PadLeft + group.PadRight - (x1 - x0);
            if (deficit > 0) {
                if (mode == WidenMode.Right) {
                    x1 += deficit;
                }
                else if (mode == WidenMode.Left) {
                    x0 -= deficit;
                }
                else {
                    x0 -= deficit / 2;
                    x1 += deficit / 2;
                }
            }
            return new TreeRect(x0, content.Y0 - group.PadTop, x1, content.Y1 + group.PadBottom);
        }

        private void MergeContent(int g, in TreeRect rect) {
            if (_hasContent[g]) {
                _content[g].Merge(rect);
            }
            else {
                _content[g] = rect;
                _hasContent[g] = true;
            }
        }

        private TreeRect Close(int g, in TreeRect inner, WidenMode mode) {
            TreeRect rect = Wrap(g, inner, mode);
            _boxes[_n + g] = rect;
            _hasBox[_n + g] = true;
            int parent = _graph.Groups[g].Parent;
            if (parent >= 0 && parent != g)
                MergeContent(parent, rect);
            return rect;
        }

        /// <summary>Boxes every group with members; returns the empty groups with no populated ancestor (computePopulatedGroups).</summary>
        private List<int> ComputePopulated() {
            int g = _graph.GroupCount;
            _work += _n + g;
            Array.Clear(_hasContent);
            Array.Clear(_populated);
            for (int i = 0; i < _n; i++) {
                int parent = _graph.NodeParent[i];
                if (parent >= 0 && parent < g)
                    MergeContent(parent, _boxes[i]);
            }
            var empty = new List<int>();
            foreach (int k in _hierarchy.InnerFirst) {
                if (!_hasContent[k]) {
                    empty.Add(k);
                    continue;
                }
                _populated[k] = true;
                Close(k, _content[k], Mode(k));
            }
            return empty.Count > 0 ? PlaceNestedEmpty(empty) : empty;
        }

        private List<int> PlaceNestedEmpty(List<int> empty) {
            var top = new List<int>();
            var hosts = new List<(int Host, List<int> Nested)>();
            foreach (int k in empty) {
                int host = -1;
                foreach (int ancestor in _hierarchy.Of(_n + k)) {
                    if (_populated[ancestor]) {
                        host = ancestor;
                        break;
                    }
                }
                if (host < 0) {
                    top.Add(k);
                    continue;
                }
                int at = hosts.FindIndex(h => h.Host == host);
                if (at < 0)
                    hosts.Add((host, [k]));
                else
                    hosts[at].Nested.Add(k);
            }
            if (hosts.Count == 0)
                return top;
            foreach ((int host, List<int> nested) in hosts)
                PlaceHostEmpty(host, nested);
            foreach (int k in _hierarchy.InnerFirst) {
                if (_populated[k])
                    Close(k, _content[k], Mode(k));
            }
            return top;
        }

        private void PlaceHostEmpty(int host, List<int> nested) {
            bool left = Mode(host) == WidenMode.Left;
            double spacing = _graph.NodeSpacing;
            double y = _content[host].Y1 + spacing;
            foreach (int k in nested) {
                if (KeyOf(k) == -1)
                    y = Math.Max(y, Place(k, left ? _content[host].X1 : _content[host].X0, y).Y1 + spacing);
            }

            int KeyOf(int k) {
                int parent = _graph.Groups[k].Parent;
                return parent >= 0 && nested.Contains(parent) ? parent : -1;
            }

            TreeRect Place(int k, double edgeX, double top) {
                RuntimeHelpers.EnsureSufficientExecutionStack();
                ref readonly TreeGroup group = ref _graph.Groups[k];
                double x = edgeX + (left ? -group.PadRight : group.PadLeft);
                double y0 = top + group.PadTop, at = y0;
                foreach (int child in nested) {
                    if (KeyOf(child) == k)
                        at = Place(child, x, at).Y1 + spacing;
                }
                TreeRect inner = _hasContent[k] ? _content[k] : new TreeRect(x, y0, x, y0);
                return Close(k, inner, left ? WidenMode.Left : WidenMode.Right);
            }
        }

        /// <summary>Boxes every group, the empty ones stacked below the drawing (populateAllGroupBoxes).</summary>
        internal void PopulateAll() {
            if (_graph.GroupCount == 0)
                return;
            List<int> empty = ComputePopulated();
            if (empty.Count == 0)
                return;
            double bottom = double.NegativeInfinity;
            for (int i = 0; i < _boxes.Length; i++) {
                if (_hasBox[i])
                    bottom = Math.Max(bottom, _boxes[i].Y1);
            }
            double cursor = double.IsNegativeInfinity(bottom) ? 0 : bottom + _graph.NodeSpacing;
            foreach (int k in empty) {
                double y = cursor + _graph.Groups[k].PadTop;
                TreeRect inner = _hasContent[k] ? _content[k] : new TreeRect(0, y, 0, y);
                TreeRect rect = Close(k, inner, WidenMode.Symmetric);
                cursor = Math.Max(cursor, rect.Y1 + _graph.NodeSpacing);
            }
            foreach (int k in _hierarchy.InnerFirst) {
                // A nested empty group with nothing in it keeps the box it was given.
                if (!empty.Contains(k) && _hasContent[k])
                    Close(k, _content[k], Mode(k));
            }
        }

        // ---- Separation ----

        private (double Start, double End) Across(in TreeRect r) => _acrossY ? (r.Y0, r.Y1) : (r.X0, r.X1);

        private List<int> Subtree(int root) {
            var result = new List<int>();
            var stack = new Stack<int>();
            stack.Push(root);
            while (stack.Count > 0) {
                int u = stack.Pop();
                result.Add(u);
                foreach (int c in _forest.Of(u))
                    stack.Push(c);
            }
            return result;
        }

        private ulong[] GroupSet(List<int> members, ulong[]? excluded) {
            ulong[] set = new ulong[_words];
            foreach (int i in members) {
                foreach (int g in _hierarchy.Of(i)) {
                    if (excluded is null || (excluded[g >> 6] & (1UL << g)) == 0)
                        set[g >> 6] |= 1UL << g;
                }
            }
            return set;
        }

        private ulong[] AncestorSet(int item) {
            ulong[] set = new ulong[_words];
            foreach (int g in _hierarchy.Of(item))
                set[g >> 6] |= 1UL << g;
            return set;
        }

        private static ulong[] Except(ulong[] a, ulong[] b) {
            ulong[] result = new ulong[a.Length];
            for (int w = 0; w < a.Length; w++)
                result[w] = a[w] & ~b[w];
            return result;
        }

        private static bool Any(ulong[] set) {
            foreach (ulong word in set) {
                if (word != 0)
                    return true;
            }
            return false;
        }

        private static bool Shares(ulong[] a, ulong[] b) {
            for (int w = 0; w < a.Length; w++) {
                if ((a[w] & b[w]) != 0)
                    return true;
            }
            return false;
        }

        private void Translate(List<int> members, double dx, double dy) {
            foreach (int i in members) {
                _centers[i] = (_centers[i].X + dx, _centers[i].Y + dy);
                _boxes[i] = _boxes[i].Offset(dx, dy);
            }
        }

        private void ShiftAcross(List<int> members, double delta) => Translate(members, _acrossY ? 0 : delta, _acrossY ? delta : 0);

        private (double AcrossStart, double AcrossEnd, double DepthStart, double DepthEnd) Span(List<int> members, ulong[] extra) {
            double a0 = double.PositiveInfinity, a1 = double.NegativeInfinity, d0 = double.PositiveInfinity, d1 = double.NegativeInfinity;
            foreach (int i in members)
                Take(_boxes[i]);
            for (int w = 0; w < extra.Length; w++) {
                for (ulong bits = extra[w]; bits != 0; bits &= bits - 1) {
                    int g = (w << 6) + System.Numerics.BitOperations.TrailingZeroCount(bits);
                    if (_hasBox[_n + g])
                        Take(_boxes[_n + g]);
                }
            }
            return (a0, a1, d0, d1);

            void Take(in TreeRect r) {
                a0 = Math.Min(a0, _acrossY ? r.Y0 : r.X0);
                a1 = Math.Max(a1, _acrossY ? r.Y1 : r.X1);
                d0 = Math.Min(d0, _acrossY ? r.X0 : r.Y0);
                d1 = Math.Max(d1, _acrossY ? r.X1 : r.Y1);
            }
        }

        /// <summary>
        /// How far <paramref name="right"/> moves past <paramref name="left"/>; when it must, <see cref="_onlyLeft"/> holds the
        /// groups only the left holds, which block the move of later siblings in them. Works in the two scratch sets, so that
        /// the quadratic sibling pass allocates nothing per pair.
        /// </summary>
        private double PairDelta((List<int> Members, ulong[] Groups) left, (List<int> Members, ulong[] Groups) right) {
            bool any = false;
            for (int w = 0; w < _words; w++) {
                ulong l = left.Groups[w], r = right.Groups[w];
                _onlyLeft[w] = l & ~r;
                _onlyRight[w] = r & ~l;
                any |= (l ^ r) != 0;
            }
            if (!any)
                return 0;
            (double AcrossStart, double AcrossEnd, double DepthStart, double DepthEnd) a = Span(left.Members, _onlyLeft);
            (double AcrossStart, double AcrossEnd, double DepthStart, double DepthEnd) b = Span(right.Members, _onlyRight);
            _work += left.Members.Count + right.Members.Count + (2 * _words);
            if (a.DepthEnd <= b.DepthStart || b.DepthEnd <= a.DepthStart)
                return 0;
            double spacing = _graph.NodeSpacing;
            if (a.AcrossStart >= b.AcrossEnd + spacing)
                return 0;
            return Math.Max(0, a.AcrossEnd + spacing - b.AcrossStart);
        }

        private bool SeparateSiblings(ReadOnlySpan<int> siblings, ulong[]? excluded) {
            if (siblings.Length < 2)
                return false;
            var infos = new (List<int> Members, ulong[] Groups)[siblings.Length];
            for (int s = 0; s < siblings.Length; s++) {
                List<int> members = Subtree(siblings[s]);
                infos[s] = (members, GroupSet(members, excluded));
            }
            bool shifted = false;
            ulong[] blocking = new ulong[_words];
            for (int j = 1; j < siblings.Length && _work < WorkBudget; j++) {
                double required = 0;
                Array.Clear(blocking);
                for (int i = 0; i < j; i++) {
                    double delta = PairDelta(infos[i], infos[j]);
                    if (delta <= 0)
                        continue;
                    for (int w = 0; w < _words; w++)
                        blocking[w] |= _onlyLeft[w];
                    required = Math.Max(required, delta);
                }
                if (required <= 0)
                    continue;
                shifted = true;
                for (int k = j; k < siblings.Length; k++) {
                    if (!Shares(infos[k].Groups, blocking))
                        ShiftAcross(infos[k].Members, required);
                }
                ComputePopulated();
            }
            return shifted;
        }

        private void Recenter(int node, ReadOnlySpan<int> kids) {
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            foreach (int k in kids) {
                double coord = _acrossY ? _centers[k].Y : _centers[k].X;
                min = Math.Min(min, coord);
                max = Math.Max(max, coord);
            }
            double target = (min + max) / 2;
            double delta = target - (_acrossY ? _centers[node].Y : _centers[node].X);
            if (delta == 0)
                return;
            if (_acrossY) {
                _centers[node] = (_centers[node].X, target);
                _boxes[node] = _boxes[node].Offset(0, delta);
            }
            else {
                _centers[node] = (target, _centers[node].Y);
                _boxes[node] = _boxes[node].Offset(delta, 0);
            }
        }

        private double ExitingShift(int parent, int child, int sign) {
            ulong[] parentSet = AncestorSet(parent), childSet = AncestorSet(child);
            ulong[] exited = Except(parentSet, childSet);
            if (!Any(exited))
                return 0;
            ulong[] subtreeGroups = GroupSet(Subtree(child), null);
            ulong[] exiting = Except(exited, subtreeGroups);
            if (!Any(exiting))
                return 0;
            double enter = 0;
            foreach (int g in _hierarchy.Of(child)) {
                if ((parentSet[g >> 6] & (1UL << g)) == 0)
                    enter += sign == 1 ? _graph.Groups[g].PadLeft : _graph.Groups[g].PadRight;
            }
            TreeRect childBox = _boxes[child];
            double clearance = _graph.NodeSpacing + enter, shift = 0;
            for (int g = 0; g < _graph.GroupCount; g++) {
                if ((exiting[g >> 6] & (1UL << g)) == 0 || !_hasBox[_n + g])
                    continue;
                TreeRect box = _boxes[_n + g];
                shift = Math.Max(shift, sign == 1 ? box.X1 + clearance - childBox.X0 : childBox.X1 - (box.X0 - clearance));
            }
            return shift;
        }

        private void ClearExitedHorizontally(bool twoSided, TreeDirection direction, sbyte[]? side) {
            if (!twoSided && direction is TreeDirection.TB or TreeDirection.BT)
                return;
            var stack = new Stack<int>();
            for (int r = _forest.Roots.Length - 1; r >= 0; r--)
                stack.Push(_forest.Roots[r]);
            while (stack.Count > 0) {
                int u = stack.Pop();
                ReadOnlySpan<int> kids = _forest.Of(u);
                foreach (int v in kids) {
                    int sign = !twoSided ? (direction == TreeDirection.LR ? 1 : -1) : side?[v] == -1 ? -1 : 1;
                    double shift = ExitingShift(u, v, sign);
                    if (shift > 0) {
                        Translate(Subtree(v), sign * shift, 0);
                        ComputePopulated();
                    }
                }
                for (int i = kids.Length - 1; i >= 0; i--)
                    stack.Push(kids[i]);
            }
        }

        /// <summary>separateOverlappingGroups.</summary>
        internal void Separate(bool twoSided, TreeDirection direction, sbyte[]? side) {
            if (_graph.GroupCount == 0)
                return;
            ComputePopulated();
            Keep();
            ClearExitedHorizontally(twoSided, direction, side);
            if (Diverged())
                return;
            // Post-order: the reverse of a pre-order that pushes children in order.
            var order = new List<int>(_n);
            var stack = new Stack<int>();
            for (int r = _forest.Roots.Length - 1; r >= 0; r--)
                stack.Push(_forest.Roots[r]);
            while (stack.Count > 0) {
                int u = stack.Pop();
                order.Add(u);
                foreach (int c in _forest.Of(u))
                    stack.Push(c);
            }
            order.Reverse();
            var sideKids = new List<int>();
            foreach (int u in order) {
                ReadOnlySpan<int> kids = _forest.Of(u);
                if (kids.Length < 2)
                    continue;
                ulong[] excluded = AncestorSet(u);
                if (side is not null && _forest.Parent[u] == -1) {
                    for (int s = 1; s >= -1; s -= 2) {
                        sideKids.Clear();
                        foreach (int c in kids) {
                            if (side[c] == s)
                                sideKids.Add(c);
                        }
                        SeparateSiblings(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(sideKids), excluded);
                    }
                }
                else if (SeparateSiblings(kids, excluded)) {
                    Recenter(u, kids);
                    ComputePopulated();
                }
                if (Diverged())
                    return;
            }
            SeparateSiblings(_forest.Roots, null);
            if (!Diverged())
                ClearNonNested();
        }

        private bool Overlap(in TreeRect a, in TreeRect b) {
            _work++;
            const double Eps = 1e-6;
            return a.X0 < b.X1 - Eps && b.X0 < a.X1 - Eps && a.Y0 < b.Y1 - Eps && b.Y0 < a.Y1 - Eps;
        }

        private bool NestedPair(int a, int b) =>
            (b >= _n && _hierarchy.Within(a, b - _n)) || (a >= _n && _hierarchy.Within(b, a - _n));

        /// <summary>The outermost group of <paramref name="item"/> that does not hold <paramref name="other"/>, or -1.</summary>
        private int HighestDisjoint(int item, int other) {
            ReadOnlySpan<int> otherSet = _hierarchy.Of(other);
            int top = -1;
            foreach (int ancestor in _hierarchy.Of(item)) {
                if ((other >= _n && ancestor == other - _n) || otherSet.Contains(ancestor))
                    break;
                top = ancestor;
            }
            return top;
        }

        private List<int> Members(int group) {
            _work += _n;
            var members = new List<int>();
            for (int i = 0; i < _n; i++) {
                if (_hierarchy.Within(i, group))
                    members.Add(i);
            }
            return members;
        }

        private List<int> SameScopeSubtree(int root, int exclude) {
            ReadOnlySpan<int> allowed = _hierarchy.Of(root);
            var result = new List<int>();
            var stack = new Stack<int>();
            stack.Push(root);
            while (stack.Count > 0) {
                int u = stack.Pop();
                if (u == exclude)
                    continue;
                result.Add(u);
                foreach (int c in _forest.Of(u)) {
                    bool inside = true;
                    foreach (int g in _hierarchy.Of(c)) {
                        if (!allowed.Contains(g)) {
                            inside = false;
                            break;
                        }
                    }
                    if (inside)
                        stack.Push(c);
                }
            }
            return result;
        }

        private bool Apply(List<int> mover, double delta) {
            if (delta <= 0)
                return false;
            ShiftAcross(mover, delta);
            ComputePopulated();
            return true;
        }

        private bool ShiftNodePast(int mover, int other, double otherEnd, int exclude = -1) {
            int top = HighestDisjoint(mover, other);
            List<int> members = top >= 0 ? Members(top) : SameScopeSubtree(mover, exclude);
            double start;
            if (top >= 0) {
                start = Across(_boxes[_n + top]).Start;
            }
            else {
                start = double.PositiveInfinity;
                foreach (int i in members)
                    start = Math.Min(start, Across(_boxes[i]).Start);
            }
            return Apply(members, otherEnd + _graph.NodeSpacing - start);
        }

        private bool GroupPairs() {
            int g = _graph.GroupCount;
            for (int i = 0; i < g; i++) {
                if (!_hasBox[_n + i])
                    continue;
                for (int j = i + 1; j < g; j++) {
                    if (!_hasBox[_n + j] || NestedPair(_n + i, _n + j) || !Overlap(_boxes[_n + i], _boxes[_n + j]))
                        continue;
                    int top1 = HighestDisjoint(_n + i, _n + j), top2 = HighestDisjoint(_n + j, _n + i);
                    top1 = top1 < 0 ? i : top1;
                    top2 = top2 < 0 ? j : top2;
                    List<int> m1 = Members(top1), m2 = Members(top2);
                    if (m1.Count == 0 && m2.Count == 0)
                        continue;
                    (double s1, double e1) = Across(_boxes[_n + top1]);
                    (double s2, double e2) = Across(_boxes[_n + top2]);
                    bool second = m2.Count > 0 && (m1.Count == 0 || s2 >= s1);
                    if (Apply(second ? m2 : m1, second ? e1 + _graph.NodeSpacing - s2 : e2 + _graph.NodeSpacing - s1))
                        return true;
                }
            }
            return false;
        }

        private bool NodeGroups() {
            for (int i = 0; i < _n; i++) {
                for (int g = 0; g < _graph.GroupCount; g++) {
                    if (!_hasBox[_n + g] || NestedPair(i, _n + g) || !Overlap(_boxes[i], _boxes[_n + g]))
                        continue;
                    if (ShiftNodePast(i, _n + g, Across(_boxes[_n + g]).End))
                        return true;
                }
            }
            return false;
        }

        private bool NodePairs() {
            for (int i = 0; i < _n; i++) {
                for (int j = i + 1; j < _n; j++) {
                    if (!Overlap(_boxes[i], _boxes[j]))
                        continue;
                    (double si, double ei) = Across(_boxes[i]);
                    (double sj, double ej) = Across(_boxes[j]);
                    if (sj >= si ? ShiftNodePast(j, i, ei, i) : ShiftNodePast(i, j, ej, j))
                        return true;
                }
            }
            return false;
        }

        private void ClearNonNested() {
            int passes = (_n + _graph.GroupCount + 1) * 4;
            for (int pass = 0; pass < passes && _work < WorkBudget; pass++) {
                if (GroupPairs() || NodeGroups() || NodePairs()) {
                    if (Diverged())
                        return;
                    continue;
                }
                return;
            }
        }

        /// <summary>
        /// Keeps the nodes where they were before the separation began and how wide a drawing without overlap need be at most:
        /// as wide as the tree, and every box beside it.
        /// </summary>
        private void Keep() {
            (double start, double end) = Extent();
            _room = end - start;
            for (int i = 0; i < _boxes.Length; i++) {
                if (i < _n || _hasBox[i]) {
                    (double low, double high) = Across(_boxes[i]);
                    _room += high - low + _graph.NodeSpacing;
                }
            }
            _keptCenters = [.. _centers.AsSpan(0, _n)];
            _keptBoxes = [.. _boxes.AsSpan(0, _n)];
        }

        /// <summary>
        /// Whether the separation has grown the drawing past <see cref="_room"/>, and if so undoes it. Where groups' members
        /// interleave in one tree no move parts them: each puts a subtree or group past one that spans nearly the whole
        /// drawing, and the drawing grows by about its own width a move, past any float (Mermaid 13's own engine draws 100
        /// services in 5 such groups 1.45e9 px wide, and 2,000 in 50 groups 7e63 px wide). Undone, the groups overlap, as
        /// when the work budget runs out.
        /// </summary>
        private bool Diverged() {
            if (_undone)
                return true;
            (double start, double end) = Extent();
            if (end - start <= _room)
                return false;
            _keptCenters.AsSpan().CopyTo(_centers);
            _keptBoxes.AsSpan().CopyTo(_boxes);
            ComputePopulated();
            return _undone = true;
        }

        /// <summary>Where the nodes start and end across the flow.</summary>
        private (double Start, double End) Extent() {
            double low = double.PositiveInfinity, high = double.NegativeInfinity;
            for (int i = 0; i < _n; i++) {
                (double start, double end) = Across(_boxes[i]);
                (low, high) = (Math.Min(low, start), Math.Max(high, end));
            }
            return (low, high);
        }
    }
}
