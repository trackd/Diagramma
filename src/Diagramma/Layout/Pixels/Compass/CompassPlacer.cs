namespace Diagramma.Layout.Pixels.Compass;

/// <summary>
/// Mermaid 13's compass grid (core/src/layout/compass/grid.ts <c>placeOnGrid</c>), step for step: every node takes a cell, an edge
/// <c>a:R -- L:b</c> puts b in the cell to the right of a, and a group is a solid rectangle of cells, so it never encloses a node that
/// is not in it. Each container (every group, innermost first, then the diagram) is laid out on its own, and a finished group is
/// placed in its parent as one block. Integers only. Items are the nodes, then the groups, every group after its parent.
/// </summary>
internal sealed class CompassPlacer {
    internal const int Left = 0, Right = 1, Top = 2, Bottom = 3;
    // Blocks up to this many cells are found through the cell map; larger ones are compared one by one.
    private const int Small = 64;

    /// <summary>One node asked to sit beside another: the ends, their sides, and the two children of their common container they are in.</summary>
    private readonly record struct Link(int A, int B, int SideA, int SideB, int ItemA, int ItemB);

    private readonly int _nodes, _groups;
    private readonly int[] _parent, _depth;
    // By item: its first and last link among the alignments, then among the edges. By link: the next at its a and b end. An entry
    // is twice the link, and one more at its b end.
    private readonly int[] _hintHead, _hintTail, _edgeHead, _edgeTail;
    private readonly List<Link> _links;
    private readonly List<int> _next;
    private readonly int[] _x, _y, _w, _h;
    private readonly bool[] _placed;
    private readonly List<int> _order = [], _starts = [], _large = [], _wanted = [];
    private readonly Dictionary<(int, int), int> _cells = [];
    // How far a block from a corner slid before it was clear, by its size and way.
    private readonly Dictionary<(int, int, int, int, int), int> _reach = [];
    private int _first, _hints;

    /// <param name="nodeParent">Each node's group, or -1.</param>
    /// <param name="groupParent">Each group's parent group, always earlier in the list, or -1.</param>
    /// <param name="links">How many edges and alignments to make room for.</param>
    internal CompassPlacer(ReadOnlySpan<int> nodeParent, ReadOnlySpan<int> groupParent, int links) {
        (_nodes, _groups) = (nodeParent.Length, groupParent.Length);
        int items = _nodes + _groups;
        (_parent, _depth) = (new int[items], new int[_groups + 1]);
        (_x, _y, _w, _h, _placed) = (new int[items], new int[items], new int[items], new int[items], new bool[items]);
        (_hintHead, _hintTail, _edgeHead, _edgeTail) = (new int[items], new int[items], new int[items], new int[items]);
        (_links, _next) = (new(links), new(links * 2));
        _w.AsSpan().Fill(1);
        _h.AsSpan().Fill(1);
        foreach (int[] list in (ReadOnlySpan<int[]>)[_hintHead, _hintTail, _edgeHead, _edgeTail])
            list.AsSpan().Fill(-1);
        for (int i = 0; i < _nodes; i++)
            _parent[i] = nodeParent[i] >= 0 ? nodeParent[i] : _groups;
        for (int g = 0; g < _groups; g++) {
            _parent[_nodes + g] = groupParent[g] >= 0 ? groupParent[g] : _groups;
            _depth[g] = groupParent[g] >= 0 ? _depth[groupParent[g]] + 1 : 1;
        }
    }

    internal int Columns(int group) => _w[_nodes + group];
    internal int Rows(int group) => _h[_nodes + group];

    /// <summary>The first cell of an item within its container, or, once <see cref="Place"/> has returned, in the drawing.</summary>
    internal (int Column, int Row) Cell(int item) => (_x[item], _y[item]);

    /// <summary>An <c>align</c> pair: b goes right of a in a row, or under it. All come before the first edge.</summary>
    internal void Align(int a, int b, bool row) {
        Add(a, b, row ? Right : Bottom, row ? Left : Top, _hintHead, _hintTail);
        _hints = _links.Count;
    }

    /// <summary>Places every node and group by the edges between nodes: the ends and the side each leaves by.</summary>
    internal void Place(ReadOnlySpan<(int A, int B, int SideA, int SideB)> edges) {
        // An edge between two like sides says least about where its ends go, so those come last.
        for (int pass = 0; pass < 2; pass++) {
            foreach ((int a, int b, int sa, int sb) in edges) {
                if (sa == sb == (pass == 1))
                    Add(a, b, sa, sb, _edgeHead, _edgeTail);
            }
        }

        AddTwins(edges);

        // The children of each container: its nodes, then its groups.
        int[] starts = new int[_groups + 2];
        int[] kids = new int[_parent.Length];
        foreach (int parent in _parent)
            starts[parent + 1]++;
        for (int c = 0; c <= _groups; c++)
            starts[c + 1] += starts[c];
        int[] at = starts.AsSpan(0, _groups + 1).ToArray();
        for (int item = 0; item < _parent.Length; item++)
            kids[at[_parent[item]]++] = item;
        for (int c = _groups - 1; c >= 0; c--)
            Layout(c, kids.AsSpan(starts[c]..starts[c + 1]));
        Layout(_groups, kids.AsSpan(starts[_groups]..starts[_groups + 1]));

        // Out of the containers into the drawing: a group comes after its parent.
        for (int g = 0; g < _groups; g++)
            Shift(_nodes + g);
        for (int i = 0; i < _nodes; i++)
            Shift(i);

        void Shift(int item) {
            if (_parent[item] == _groups)
                return;
            _x[item] += _x[_nodes + _parent[item]];
            _y[item] += _y[_nodes + _parent[item]];
        }
    }

    private static int WayX(int side) => side switch { Left => -1, Right => 1, _ => 0 };
    private static int WayY(int side) => side switch { Top => -1, Bottom => 1, _ => 0 };
    private static bool Facing(int a, int b) => WayX(a) + WayX(b) == 0 && WayY(a) + WayY(b) == 0;

    /// <summary>The innermost container holding both, and the two of its children they are in.</summary>
    private (int A, int B, int Container) Meet(int a, int b) {
        int ca = _parent[a], cb = _parent[b];
        while (ca != cb) {
            if (_depth[ca] >= _depth[cb])
                ca = _parent[a = _nodes + ca];
            else
                cb = _parent[b = _nodes + cb];
        }
        return (a, b, ca);
    }

    private void Add(int a, int b, int sideA, int sideB, int[] head, int[] tail) {
        if (a == b)
            return;
        (int itemA, int itemB, _) = Meet(a, b);
        int link = _links.Count;
        _links.Add(new(a, b, sideA, sideB, itemA, itemB));
        _next.Add(-1);
        _next.Add(-1);
        Append(itemA, link * 2);
        Append(itemB, (link * 2) + 1);

        void Append(int item, int entry) {
            if (head[item] < 0)
                head[item] = entry;
            else
                _next[tail[item]] = entry;
            tail[item] = entry;
        }
    }

    /// <summary>
    /// Two members of a group that one node outside it reaches through two sides are linked to each other in the places those sides
    /// ask for, after every edge, so the group is built the way both sides can hold (grid.ts <c>addTwins</c>).
    /// </summary>
    private void AddTwins(ReadOnlySpan<(int A, int B, int SideA, int SideB)> edges) {
        // By node: the last end reached from it, and that end's offset from it.
        var last = new (int End, int X, int Y)[_nodes];
        last.AsSpan().Fill((-1, 0, 0));
        foreach ((int a, int b, int sa, int sb) in edges) {
            Twin(a, sa, b, sb);
            Twin(b, sb, a, sa);
        }

        void Twin(int from, int side, int end, int endSide) {
            if (side == endSide)
                return;
            (int x, int y) = Facing(side, endSide) ? (WayX(side), WayY(side)) : (WayX(side) - WayX(endSide), WayY(side) - WayY(endSide));
            (int previous, int px, int py) = last[from];
            last[from] = (end, x, y);
            if (previous < 0 || previous == end || Inside(from, Meet(previous, end).Container))
                return;
            int dx = Math.Sign(x - px), dy = Math.Sign(y - py);
            if (dx == 0 && dy == 0)
                return;
            Add(previous, end, dx != 0 ? dx < 0 ? Left : Right : dy < 0 ? Top : Bottom, dy != 0 ? dy < 0 ? Bottom : Top : dx < 0 ? Right : Left, _edgeHead, _edgeTail);
        }

        bool Inside(int item, int container) {
            int parent = _parent[item];
            while (parent != container && parent != _groups)
                parent = _parent[_nodes + parent];
            return parent == container;
        }
    }

    /// <summary>A node's place inside an item that holds it.</summary>
    private (int X, int Y) Anchor(int node, int item) {
        (int x, int y) = (0, 0);
        for (int at = node; at != item; at = _nodes + _parent[at])
            (x, y) = (x + _x[at], y + _y[at]);
        return (x, y);
    }

    private void Put(int item, int x, int y) {
        (_x[item], _y[item], _placed[item]) = (x, y, true);
        _order.Add(item);
        if ((long)_w[item] * _h[item] > Small) {
            _large.Add(item);
            return;
        }
        for (int row = y; row < y + _h[item]; row++) {
            for (int column = x; column < x + _w[item]; column++)
                _cells[(column, row)] = item;
        }
    }

    private bool Overlaps(int item, int x, int y, int w, int h) =>
        _x[item] < x + w && x < _x[item] + _w[item] && _y[item] < y + h && y < _y[item] + _h[item];

    private int Collide(int x, int y, int w, int h) {
        if ((long)w * h > Small) {
            for (int i = _first; i < _order.Count; i++) {
                if (Overlaps(_order[i], x, y, w, h))
                    return _order[i];
            }

            return -1;
        }
        for (int row = y; row < y + h; row++) {
            for (int column = x; column < x + w; column++) {
                if (_cells.TryGetValue((column, row), out int hit))
                    return hit;
            }
        }

        foreach (int item in _large) {
            if (Overlaps(item, x, y, w, h))
                return item;
        }

        return -1;
    }

    /// <summary>
    /// How far a block must slide along a way to be clear. Each step jumps past what it hit, and the result is kept, because a later
    /// block starting from the same place cannot stop sooner.
    /// </summary>
    private int Slide(int x, int y, int item, int wayX, int wayY) {
        (int w, int h) = (_w[item], _h[item]);
        (int, int, int, int, int) key = (x, y, w, h, ((wayX + 1) * 3) + wayY + 1);
        int far = _reach.GetValueOrDefault(key);
        for (int hit; (hit = Collide(x + (far * wayX), y + (far * wayY), w, h)) >= 0;)
            far = wayX > 0 ? _x[hit] + _w[hit] - x : wayX < 0 ? x + w - _x[hit] : wayY > 0 ? _y[hit] + _h[hit] - y : y + h - _y[hit];
        _reach[key] = far;
        return far;
    }

    /// <summary>Places the far end of a link from an item that has its place.</summary>
    private void Follow(int from, int index) {
        Link link = _links[index];
        bool forward = link.ItemA == from;
        int to = forward ? link.ItemB : link.ItemA;
        if (_placed[to])
            return;
        (int side, int enters) = forward ? (link.SideA, link.SideB) : (link.SideB, link.SideA);
        (int fromX, int fromY) = Anchor(forward ? link.A : link.B, from);
        (int toX, int toY) = Anchor(forward ? link.B : link.A, to);
        int dx = WayX(side), dy = WayY(side), bendX = 0, bendY = 0;
        bool facing = Facing(side, enters);
        if (side == enters) // The edge loops round, so the ends stack across the way it leaves.
            (dx, dy) = dx == 0 ? (1, 0) : (0, 1);
        else if (!facing) // A bend: a step along the side it leaves by and one back from the side it enters.
            (bendX, bendY) = (-WayX(enters), -WayY(enters));
        int x, y;
        if (dx != 0)
            (x, y) = (dx > 0 ? _x[from] + _w[from] : _x[from] - _w[to], _y[from] + fromY + bendY - toY);
        else
            (x, y) = (_x[from] + fromX + bendX - toX, dy > 0 ? _y[from] + _h[from] : _y[from] - _h[to]);
        if (facing) {
            (x, y) = LineUp(to, side, enters, dx != 0, x, y);
        }
        else {
            int far = Slide(x, y, to, dx, dy);
            (x, y) = (x + (dx * far), y + (dy * far));
        }
        if (index >= _hints)
            (x, y) = Settle(to, from, index, x, y);
        Put(to, x, y);
    }

    /// <summary>
    /// Where an item goes when a link puts it at a place and other placed links into it ask for another side of their far end: moved
    /// by what they ask, then on that way to free cells. It stays when they already hold, when two ask for opposite ways, or when no
    /// such place keeps every link. A second link from the same item is drawn as a route of its own and does not move it.
    /// </summary>
    private (int X, int Y) Settle(int to, int from, int index, int x, int y) {
        int needX = 0, needY = 0;
        for (int entry = _edgeHead[to]; entry >= 0; entry = _next[entry]) {
            if (entry >> 1 == index)
                continue;
            (int nx, int ny) = Need(entry >> 1, to, x, y, from);
            if (Math.Sign(nx) * Math.Sign(needX) < 0 || Math.Sign(ny) * Math.Sign(needY) < 0)
                return (x, y);
            needX = Math.Abs(nx) > Math.Abs(needX) ? nx : needX;
            needY = Math.Abs(ny) > Math.Abs(needY) ? ny : needY;
        }
        if (needX == 0 && needY == 0)
            return (x, y);
        int wayX = needY == 0 ? Math.Sign(needX) : 0, wayY = Math.Sign(needY);
        int far = Slide(x + needX, y + needY, to, wayX, wayY);
        (int X, int Y) moved = (x + needX + (wayX * far), y + needY + (wayY * far));
        for (int entry = _edgeHead[to]; entry >= 0; entry = _next[entry]) {
            if (Need(entry >> 1, to, moved.X, moved.Y, entry >> 1 == index ? -1 : from) != (0, 0))
                return (x, y);
        }

        return moved;
    }

    /// <summary>
    /// How far an item put at a place must move for a link to hold: its end beyond the side the far end names, and the far end beyond
    /// its own side. Nothing when it holds, when the far end has no place yet or is to be skipped, and for like sides.
    /// </summary>
    private (int X, int Y) Need(int index, int to, int x, int y, int skip) {
        Link link = _links[index];
        bool second = link.ItemB == to;
        int other = second ? link.ItemA : link.ItemB;
        if (other == to || other == skip || !_placed[other] || link.SideA == link.SideB)
            return (0, 0);
        (int side, int own) = second ? (link.SideA, link.SideB) : (link.SideB, link.SideA);
        (int ox, int oy) = Anchor(second ? link.A : link.B, other);
        (int tx, int ty) = Anchor(second ? link.B : link.A, to);
        (int apartX, int apartY) = (x + tx - ox - _x[other], y + ty - oy - _y[other]);
        int needX = 0, needY = 0;
        Beyond(WayX(side), WayY(side));
        Beyond(-WayX(own), -WayY(own));
        return (needX, needY);

        void Beyond(int wayX, int wayY) {
            if (wayX != 0 && apartX * wayX < 1)
                needX = wayX - apartX;
            if (wayY != 0 && apartY * wayY < 1)
                needY = wayY - apartY;
        }
    }

    /// <summary>
    /// Where an item reached through facing sides goes: in line with the middle of the placed items that reach it through the same
    /// pair of sides, then moved sideways to the nearer free place, so that the edge can still leave straight.
    /// </summary>
    private (int X, int Y) LineUp(int to, int side, int enters, bool across, int x, int y) {
        _wanted.Clear();
        for (int entry = _edgeHead[to]; entry >= 0; entry = _next[entry]) {
            Link link = _links[entry >> 1];
            bool second = link.ItemB == to;
            int other = second ? link.ItemA : link.ItemB;
            if (!_placed[other] || (second ? link.SideA : link.SideB) != side || (second ? link.SideB : link.SideA) != enters)
                continue;
            (int ox, int oy) = Anchor(second ? link.A : link.B, other);
            (int tx, int ty) = Anchor(second ? link.B : link.A, to);
            _wanted.Add(across ? _y[other] + oy - ty : _x[other] + ox - tx);
        }
        if (_wanted.Count > 1) {
            _wanted.Sort();
            int middle = _wanted[(_wanted.Count - 1) >> 1];
            (x, y) = across ? (x, middle) : (middle, y);
        }
        (int wayX, int wayY) = across ? (0, 1) : (1, 0);
        int forth = Slide(x, y, to, wayX, wayY), back = forth == 0 ? 0 : Slide(x, y, to, -wayX, -wayY);
        int near = forth <= back ? forth : -back;
        return (x + (wayX * near), y + (wayY * near));
    }

    /// <summary>Places one connected part from an item: alignments as soon as an item has its place, then edges.</summary>
    private void Grow(int start) {
        _cells.Clear();
        _large.Clear();
        _reach.Clear();
        Put(start, 0, 0);
        int hintAt = _first, edgeAt = _first, entry = _edgeHead[start];
        while (true) {
            if (hintAt < _order.Count) {
                int from = _order[hintAt++];
                for (int hint = _hintHead[from]; hint >= 0; hint = _next[hint])
                    Follow(from, hint >> 1);
            }
            else if (entry >= 0) {
                Follow(_order[edgeAt], entry >> 1);
                entry = _next[entry];
            }
            else if (++edgeAt < _order.Count) {
                entry = _edgeHead[_order[edgeAt]];
            }
            else {
                return;
            }
        }
    }

    private void Layout(int container, ReadOnlySpan<int> items) {
        if (items.IsEmpty)
            return;
        _order.Clear();
        _starts.Clear();
        foreach (int start in items) {
            if (_placed[start])
                continue;
            _starts.Add(_first = _order.Count);
            Grow(start);
        }
        _starts.Add(_order.Count);
        (int width, int height) = Pack();
        if (container < _groups)
            (_w[_nodes + container], _h[_nodes + container]) = (width, height);
    }

    /// <summary>Unconnected parts go side by side, wrapping into rows that keep the whole roughly square.</summary>
    private (int Width, int Height) Pack() {
        long area = 0;
        int widest = 0;
        for (int part = 0; part + 1 < _starts.Count; part++) {
            (int left, int top, int right, int bottom) = Bounds(part);
            area += (long)(right - left) * (bottom - top);
            widest = Math.Max(widest, right - left);
        }
        double limit = Math.Max(widest, Math.Ceiling(Math.Sqrt(area * 2)));
        int x = 0, y = 0, shelf = 0, width = 0;
        for (int part = 0; part + 1 < _starts.Count; part++) {
            (int left, int top, int right, int bottom) = Bounds(part);
            if (x > 0 && x + right - left > limit)
                (x, y, shelf) = (0, y + shelf, 0);
            for (int i = _starts[part]; i < _starts[part + 1]; i++) {
                _x[_order[i]] += x - left;
                _y[_order[i]] += y - top;
            }
            x += right - left;
            shelf = Math.Max(shelf, bottom - top);
            width = Math.Max(width, x);
        }
        return (width, y + shelf);

        (int Left, int Top, int Right, int Bottom) Bounds(int part) {
            (int left, int top, int right, int bottom) = (int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
            for (int i = _starts[part]; i < _starts[part + 1]; i++) {
                int item = _order[i];
                (left, top) = (Math.Min(left, _x[item]), Math.Min(top, _y[item]));
                (right, bottom) = (Math.Max(right, _x[item] + _w[item]), Math.Max(bottom, _y[item] + _h[item]));
            }
            return (left, top, right, bottom);
        }
    }
}
