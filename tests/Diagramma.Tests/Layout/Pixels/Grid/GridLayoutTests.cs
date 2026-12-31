using Diagramma.Tests.Layout.Pixels.Tree;

namespace Diagramma.Tests.Layout.Pixels.Grid;

/// <summary>
/// Mermaid 13's own specs of <c>@mermaid-js/layout-grid</c> (packages/layout-grid/src/grid.spec.ts, placements.spec.ts,
/// router.spec.ts, router-labels.spec.ts, router-budget.spec.ts), ported to the engine by index.
/// </summary>
public sealed class GridLayoutTests {
    private static GridCoordinate C(long? v) => v is { } n ? GridCoordinate.Of(n) : default;

    private static GridRawPlacement At(long? row = null, long? column = null, GridAlign horizontal = GridAlign.Unset, GridAlign vertical = GridAlign.Unset) =>
        new() { Row = C(row), Column = C(column), HorizontalAlign = horizontal, VerticalAlign = vertical };

    /// <summary>A graph as the specs write it: ids, sizes, parents, placements, edges.</summary>
    private sealed class G {
        internal readonly List<(string Id, double W, double H, string? Parent, GridRawPlacement P, string? Key)> Nodes = [];
        internal readonly List<(string Id, (double W, double H)? Title, string? Parent, GridRawPlacement P)> Groups = [];
        internal readonly List<(string Id, string S, string T, GridEdge Sizes)> Edges = [];
        internal readonly List<GridPlacementEntry> Map = [];
        internal GridSettings Settings = GridSettings.Defaults;
        internal double Padding;

        internal G Leaf(string id, double w = 40, double h = 20, GridRawPlacement? p = null, string? parent = null, string? key = null) {
            Nodes.Add((id, w, h, parent, p ?? GridRawPlacement.None, key));
            return this;
        }

        internal G Group(string id, (double W, double H)? title = null, string? parent = null, GridRawPlacement? p = null) {
            Groups.Add((id, title, parent, p ?? GridRawPlacement.None));
            return this;
        }

        internal G Edge(string s, string t, (double W, double H)? label = null, string? id = null, (double W, double H)? start = null, (double W, double H)? end = null) {
            var sizes = new GridEdge();
            if (label is { } l)
                (sizes.HasLabel, sizes.LabelWidth, sizes.LabelHeight) = (true, l.W, l.H);
            if (start is { } a)
                (sizes.HasStartLabel, sizes.StartWidth, sizes.StartHeight) = (true, a.W, a.H);
            if (end is { } b)
                (sizes.HasEndLabel, sizes.EndWidth, sizes.EndHeight) = (true, b.W, b.H);
            Edges.Add((id ?? string.Concat(s, "-", t), s, t, sizes));
            return this;
        }

        internal G Place(string key, params GridRawPlacement[] entries) {
            Map.Add(new GridPlacementEntry(key, entries, entries.Length != 1));
            return this;
        }

        internal int Item(string id) {
            int n = Nodes.FindIndex(x => x.Id == id);
            return n >= 0 ? n : Nodes.Count + Groups.FindIndex(x => x.Id == id);
        }

        internal int EdgeIndex(string id) => Edges.FindIndex(x => x.Id == id);

        internal GridInput Build(List<(GridDiagnostic, string)> warnings) {
            int items = Nodes.Count + Groups.Count;
            int Parent(string? id) {
                return id is null ? -1 : Groups.FindIndex(x => x.Id == id);
            }

            var input = new GridInput {
                Nodes = Nodes.Count,
                Width = [.. Nodes.Select(n => n.W)],
                Height = [.. Nodes.Select(n => n.H)],
                Parent = [.. Nodes.Select(n => Parent(n.Parent)), .. Groups.Select(g => Parent(g.Parent))],
                Groups = [.. Groups.Select(g => new GridGroup { HasTitle = g.Title is not null, TitleWidth = g.Title?.W ?? 0, TitleHeight = g.Title?.H ?? 0 })],
                Edges = [.. Edges.Select(e => e.Sizes with { Source = Item(e.S), Target = Item(e.T) })],
                Ids = [.. Nodes.Select(n => n.Id.AsMemory()), .. Groups.Select(g => g.Id.AsMemory())],
                EdgeIds = [.. Edges.Select(e => e.Id.AsMemory())],
                Settings = Settings,
                Padding = Padding,
            };
            var own = new GridRawPlacement[items];
            string?[] keys = new string?[items];
            for (int i = 0; i < Nodes.Count; i++)
                (own[i], keys[i]) = (Nodes[i].P, Nodes[i].Key);
            for (int i = 0; i < Groups.Count; i++)
                own[Nodes.Count + i] = Groups[i].P;
            GridLayout.ResolvePlacements(input, Map, own, keys, warnings);
            return input;
        }
    }

    private sealed record Laid(G Graph, GridInput Input, GridResult Result, List<GridDiagnostic> Warnings) {
        internal (double X, double Y) Centre(string id) => (Result.X[Graph.Item(id)], Result.Y[Graph.Item(id)]);

        internal GridRect Rect(string id) {
            int i = Graph.Item(id);
            return i < Input.Nodes
                ? GridRect.At(Result.X[i], Result.Y[i], Input.Width[i], Input.Height[i])
                : Result.GroupBoxes[i - Input.Nodes];
        }

        internal (double X, double Y)[] Points(string edge) {
            int e = Graph.EdgeIndex(edge);
            return [.. Result.Points.Skip(Result.RouteStart[e]).Take(Result.RouteCount[e])];
        }

        internal GridRect LabelRect(string edge) {
            int e = Graph.EdgeIndex(edge);
            return GridRect.At(Result.Labels[e]!.Value.X, Result.Labels[e]!.Value.Y, Input.Edges[e].LabelWidth, Input.Edges[e].LabelHeight);
        }
    }

    private static Laid Lay(G g, GridLimits? limits = null) {
        var warnings = new List<(GridDiagnostic, string)>();
        GridInput input = g.Build(warnings);
        GridResult result = GridLayout.Layout(input, limits ?? GridLimits.Default);
        return new Laid(g, input, result, [.. warnings.Concat(result.Warnings).Select(w => w.Item1)]);
    }

    /// <summary>router.fixtures.ts <c>through</c>: whether a run of <paramref name="route"/> passes through the inside of <paramref name="r"/>.</summary>
    private static bool Through((double X, double Y)[] route, GridRect r) {
        for (int i = 1; i < route.Length; i++) {
            (double X, double Y) a = route[i - 1], b = route[i];
            if (Math.Max(a.X, b.X) > r.X0 && Math.Min(a.X, b.X) < r.X1 && Math.Max(a.Y, b.Y) > r.Y0 && Math.Min(a.Y, b.Y) < r.Y1)
                return true;
        }
        return false;
    }

    private static bool RightAngled((double X, double Y)[] route) {
        for (int i = 1; i < route.Length; i++) {
            if (route[i - 1].X != route[i].X && route[i - 1].Y != route[i].Y)
                return false;
        }
        return true;
    }

    private static bool Overlaps(GridRect a, GridRect b) => !(a.X1 <= b.X0 || b.X1 <= a.X0 || a.Y1 <= b.Y0 || b.Y1 <= a.Y0);

    private static bool OnBorder((double X, double Y) p, GridRect r) =>
        ((Math.Abs(p.X - r.X0) < 0.01 || Math.Abs(p.X - r.X1) < 0.01) && p.Y >= r.Y0 - 0.01 && p.Y <= r.Y1 + 0.01) ||
        ((Math.Abs(p.Y - r.Y0) < 0.01 || Math.Abs(p.Y - r.Y1) < 0.01) && p.X >= r.X0 - 0.01 && p.X <= r.X1 + 0.01);

    /// <summary>router.fixtures.ts <c>issues</c>, as far as it reads the model: right angles, ends on their boxes, no route through another node, no label on a node.</summary>
    private static List<string> Issues(Laid laid) {
        var found = new List<string>();
        G g = laid.Graph;
        foreach ((string id, string s, string t, GridEdge sizes) in g.Edges) {
            (double X, double Y)[] route = laid.Points(id);
            if (route.Length < 2 || !RightAngled(route))
                found.Add(string.Concat(id, ": not at right angles"));
            if (!OnBorder(route[0], laid.Rect(s)) || !OnBorder(route[^1], laid.Rect(t)))
                found.Add(string.Concat(id, ": not at its boxes"));
            foreach ((string node, _, _, _, _, _) in g.Nodes) {
                if (node != s && node != t && Through(route, laid.Rect(node)))
                    found.Add(string.Concat(id, ": through ", node));
            }
            int e = g.EdgeIndex(id);
            if (sizes.HasLabel) {
                GridRect label = laid.LabelRect(id);
                foreach ((string node, _, _, _, _, _) in g.Nodes) {
                    if (Overlaps(label, laid.Rect(node)))
                        found.Add(string.Concat(id, ": label on ", node));
                }
            }
            foreach (((double X, double Y)? at, bool has, double w, double h) in new[] {
                (laid.Result.StartLabels[e], sizes.HasStartLabel, sizes.StartWidth, sizes.StartHeight),
                (laid.Result.EndLabels[e], sizes.HasEndLabel, sizes.EndWidth, sizes.EndHeight) }) {
                if (!has)
                    continue;
                var r = GridRect.At(at!.Value.X, at.Value.Y, w, h);
                foreach ((string node, _, _, _, _, _) in g.Nodes) {
                    if (Overlaps(r, laid.Rect(node)))
                        found.Add(string.Concat(id, ": end label on ", node));
                }
            }
        }
        return found;
    }

    /// <summary>grid.spec.ts <c>cells</c>: each id's row and column band, boxes within 30 px of each other in one band.</summary>
    private static Dictionary<string, (int Row, int Column)> Cells(Laid laid, string[] ids) {
        Dictionary<string, int> Bands(Func<string, double> lo, Func<string, double> hi) {
            var band = new Dictionary<string, int>();
            int index = -1;
            double reach = double.NegativeInfinity;
            foreach (string id in ids.OrderBy(lo)) {
                if (lo(id) > reach + 30)
                    index++;
                reach = Math.Max(reach, hi(id));
                band[id] = index;
            }
            return band;
        }
        Dictionary<string, int> rows = Bands(id => laid.Rect(id).Y0, id => laid.Rect(id).Y1);
        Dictionary<string, int> columns = Bands(id => laid.Rect(id).X0, id => laid.Rect(id).X1);
        return ids.ToDictionary(id => id, id => (rows[id], columns[id]));
    }

    private static Dictionary<string, (int Row, int Column)> Collapsed(params (string Id, long Row, long Column)[] expected) {
        long[] rows = [.. expected.Select(e => e.Row).Distinct().Order()];
        long[] columns = [.. expected.Select(e => e.Column).Distinct().Order()];
        return expected.ToDictionary(e => e.Id, e => (Array.IndexOf(rows, e.Row), Array.IndexOf(columns, e.Column)));
    }

    // ---- grid.spec.ts: placement ----

    [Fact]
    public void Placement_ResolvesFullPartialAutomaticSparseAndPrecedence() {
        G g = new G()
            .Leaf("explicit-a", p: At(1, 1)).Leaf("explicit-b", p: At(100, 3))
            .Leaf("stack-top", p: At(2, 2, vertical: GridAlign.End)).Leaf("stack-bottom", p: At(2, 2, vertical: GridAlign.End))
            .Leaf("row-only", p: At(row: 1)).Leaf("column-only", p: At(column: 1))
            .Leaf("auto-a").Leaf("auto-b").Leaf("map-only")
            .Leaf("metadata-wins", p: At(column: 4, horizontal: GridAlign.Start))
            .Place("map-only", At(3, 3)).Place("metadata-wins", At(4, 2, horizontal: GridAlign.End));
        g.Settings.Columns = 3;
        Laid laid = Lay(g);
        Assert.Equal(Collapsed(("explicit-a", 1, 1), ("explicit-b", 100, 3), ("stack-top", 2, 2), ("stack-bottom", 2, 2), ("row-only", 1, 2),
            ("column-only", 2, 1), ("auto-a", 1, 3), ("auto-b", 2, 3), ("map-only", 3, 3), ("metadata-wins", 4, 4)),
            Cells(laid, [.. g.Nodes.Select(n => n.Id)]));
    }

    [Fact]
    public void Placement_TakesSignedCoordinatesAndZero() {
        G g = new G()
            .Leaf("stack-a", p: At(-2, 0)).Leaf("stack-b", p: At(-2, 0)).Leaf("row-only", p: At(row: -2))
            .Leaf("column-only", p: At(column: 0)).Leaf("auto").Leaf("metadata-wins", p: At(column: 0))
            .Place("metadata-wins", At(0, -3));
        Laid laid = Lay(g);
        Assert.Equal(Collapsed(("stack-a", -2, 0), ("stack-b", -2, 0), ("row-only", -2, 1), ("column-only", 1, 0), ("auto", 1, 1), ("metadata-wins", 0, 0)),
            Cells(laid, [.. g.Nodes.Select(n => n.Id)]));
    }

    private static readonly GridCoordinate[] Bad = [
        GridCoordinate.Of(1.5), GridCoordinate.Of(double.NaN), GridCoordinate.Other("\"2\"", "string"),
        GridCoordinate.Of(9007199254740992), GridCoordinate.Other("null", "null"),
    ];

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    [InlineData(true, 3)]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    public void Placement_RejectsCoordinatesThatAreNoSafeInteger(bool row, int bad) {
        GridCoordinate value = Bad[bad];
        GridRawPlacement p = GridRawPlacement.None;
        if (row)
            p.Row = value;
        else
            p.Column = value;
        GridLayoutException e = Assert.Throws<GridLayoutException>(() => Lay(new G().Leaf("bad", p: p)));
        Assert.Equal(GridDiagnostic.InvalidCoordinate, e.Code);
        Assert.Contains(row ? "Invalid row for placement \"bad\"" : "Invalid column for placement \"bad\"", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Placement_NamesTheAuthoredKeyOfAGeneratedNodeInTheError() {
        GridRawPlacement half = At(column: 1);
        half.Row = GridCoordinate.Of(0.5);
        GridLayoutException e = Assert.Throws<GridLayoutException>(() => Lay(new G().Leaf("entity-CUSTOMER-0", key: "CUSTOMER").Place("CUSTOMER", half)));
        Assert.Equal(GridDiagnostic.InvalidCoordinate, e.Code);
        Assert.Contains("\"CUSTOMER\"", e.Message, StringComparison.Ordinal);
        Assert.Contains("received 0.5 (number)", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Placement_RejectsSiblingsInOneCellWithDifferentVerticalAlignments() {
        GridLayoutException e = Assert.Throws<GridLayoutException>(() => Lay(new G().Leaf("one", p: At(1, 1, vertical: GridAlign.Start)).Leaf("two", p: At(1, 1, vertical: GridAlign.End))));
        Assert.Equal(GridDiagnostic.CellAlignmentConflict, e.Code);
        Assert.Contains("(1, 1)", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Placement_WarnsOfAnUnknownIdAndStillLaysOut() {
        Laid laid = Lay(new G().Leaf("known").Place("unknown", At(1, 1)).Place("__hidden", At(1, 1)));
        Assert.Equal([GridDiagnostic.PlacementUnknownId], laid.Warnings);
        Assert.Equal((20, 10), laid.Centre("known"));
    }

    [Fact]
    public void Placement_GivesAnArrayToTheOccurrencesOfAKeyAndWarnsOfExtraEntries() {
        G g = new G().Leaf("a-0", key: "a").Leaf("a-1", key: "a").Place("a", At(1, 2), At(1, 1), At(5, 5));
        Laid laid = Lay(g);
        Assert.Equal([GridDiagnostic.PlacementExtra], laid.Warnings);
        Assert.True(laid.Centre("a-1").X < laid.Centre("a-0").X);
    }

    [Fact]
    public void Placement_FillsUnplacedItemsRowByRow_CeilSqrtWide() {
        G g = new G().Leaf("a").Leaf("b").Leaf("c").Leaf("d").Leaf("e");
        Laid laid = Lay(g);
        Assert.Equal(Collapsed(("a", 1, 1), ("b", 1, 2), ("c", 1, 3), ("d", 2, 1), ("e", 2, 2)), Cells(laid, ["a", "b", "c", "d", "e"]));
    }

    // ---- grid.spec.ts: groups ----

    [Fact]
    public void Groups_LaidOutInnermostFirst_EachHoldingItsMembers() {
        G g = new G().Leaf("a", parent: "inner").Leaf("b", parent: "outer").Leaf("c")
            .Group("outer", (30, 16)).Group("inner", (20, 16), parent: "outer");
        Laid laid = Lay(g);
        static bool Inside(GridRect a, GridRect b) {
            return a.X0 >= b.X0 && a.X1 <= b.X1 && a.Y0 >= b.Y0 && a.Y1 <= b.Y1;
        }

        Assert.True(Inside(laid.Rect("a"), laid.Rect("inner")));
        Assert.True(Inside(laid.Rect("inner"), laid.Rect("outer")));
        Assert.True(Inside(laid.Rect("b"), laid.Rect("outer")));
        Assert.False(Overlaps(laid.Rect("c"), laid.Rect("outer")));
    }

    [Fact]
    public void Groups_RejectsAGroupThatHoldsItself() {
        G g = new G().Leaf("a", parent: "x").Group("x", parent: "y").Group("y", parent: "x");
        ArgumentException e = Assert.Throws<ArgumentException>(() => Lay(g));
        Assert.Contains("is nested inside itself", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Groups_LaysOutDeepNestingWithoutOverflowingTheStack() {
        G g = new();
        const int depth = 15_000;
        g.Leaf("leaf", parent: "g" + (depth - 1));
        for (int i = 0; i < depth; i++)
            g.Group("g" + i, parent: i == 0 ? null : "g" + (i - 1));
        Laid laid = Lay(g);
        Assert.True(laid.Result.Width > 0);
    }

    // ---- grid.spec.ts: layout core ----

    [Fact]
    public void Core_EmptyGraph() {
        Laid laid = Lay(new G());
        Assert.Equal((0.0, 0.0), (laid.Result.Width, laid.Result.Height));
    }

    [Fact]
    public void Core_SingleNodeAtTheOrigin() {
        Laid laid = Lay(new G().Leaf("only"));
        Assert.Equal((20, 10), laid.Centre("only"));
        Assert.Equal((40.0, 20.0), (laid.Result.Width, laid.Result.Height));
    }

    [Fact]
    public void Core_AppliesV12Gaps() {
        Laid laid = Lay(new G().Leaf("a", p: At(1, 1)).Leaf("b", p: At(2, 2)));
        Assert.Equal((40 + 50 + 20, 20 + 50 + 10), laid.Centre("b"));
    }

    [Fact]
    public void Core_WidensOnlyTheGapALabelledEdgeCrosses() {
        G g = new G().Leaf("source", 80, 40, At(1, 1)).Leaf("target", 80, 40, At(2, 1)).Leaf("peer", 80, 40, At(3, 1)).Edge("source", "target", (20, 60));
        g.Settings.RowGap = 10;
        Laid laid = Lay(g);
        Assert.Equal(86, laid.Centre("target").Y - 20 - (laid.Centre("source").Y + 20));
        Assert.Equal(10, laid.Centre("peer").Y - 20 - (laid.Centre("target").Y + 20));
        Assert.Empty(Issues(laid));
    }

    [Fact]
    public void Core_SizesStackedCellsAndAlignsItemsInThem() {
        G g = new G()
            .Leaf("stack-left", 40, 20, At(1, 1, GridAlign.Start, GridAlign.End))
            .Leaf("stack-right", 20, 20, At(1, 1, GridAlign.End, GridAlign.End))
            .Leaf("peer", 100, 100, At(1, 2));
        g.Settings.CellGap = 10;
        Laid laid = Lay(g);
        Assert.Equal((20, 60), laid.Centre("stack-left"));
        Assert.Equal((30, 90), laid.Centre("stack-right"));
        Assert.Equal((140, 50), laid.Centre("peer"));
    }

    [Fact]
    public void Core_TakesTheDefaultAlignmentFromTheSettings() {
        G g = new G().Leaf("small", 20, 20, At(1, 1)).Leaf("wide", 100, 100, At(2, 1)).Leaf("tall", 20, 100, At(1, 2));
        g.Settings.HorizontalAlign = GridAlign.End;
        g.Settings.VerticalAlign = GridAlign.Start;
        Assert.Equal((90, 10), Lay(g).Centre("small"));
    }

    [Fact]
    public void Core_LaysOutANodeWithNoSize() => Assert.Empty(Issues(Lay(new G().Leaf("zero", 0, 20).Leaf("peer").Edge("zero", "peer"))));

    [Fact]
    public void Core_AddsDiagramPadding() {
        G g = new G().Leaf("only");
        g.Padding = 8;
        Laid laid = Lay(g);
        Assert.Equal((28, 18), laid.Centre("only"));
        Assert.Equal((56.0, 36.0), (laid.Result.Width, laid.Result.Height));
    }

    // ---- grid.spec.ts: edges ----

    [Fact]
    public void Edges_NeighboursInARowRunStraightAcross() {
        Laid laid = Lay(new G().Leaf("a", p: At(1, 1)).Leaf("b", p: At(1, 2)).Edge("a", "b"));
        Assert.Equal((GridSide.Right, GridSide.Left), (laid.Result.SourceSide[0], laid.Result.TargetSide[0]));
        Assert.Equal([(40.0, 10.0), (90.0, 10.0)], laid.Points("a-b"));
    }

    [Fact]
    public void Edges_DifferentRowsAndColumnsAtRightAnglesOnly() {
        Laid laid = Lay(new G().Leaf("a", p: At(1, 1)).Leaf("b", p: At(2, 2)).Edge("a", "b", (30, 14)));
        Assert.True(RightAngled(laid.Points("a-b")));
        Assert.Empty(Issues(laid));
    }

    [Fact]
    public void Edges_SelfLoopsGroupsMembersAndEndLabels_ClearOfEveryNode() {
        G g = new G()
            .Leaf("a", p: At(1, 1), parent: "g").Leaf("b", p: At(1, 2), parent: "g").Leaf("c", p: At(2, 1))
            .Group("g", (30, 16))
            .Edge("a", "a", (60, 20)).Edge("c", "g", (50, 20)).Edge("g", "b", (50, 20))
            .Edge("a", "c", (50, 20), start: (10, 14), end: (24, 14));
        Assert.Empty(Issues(Lay(g)));
    }

    // ---- router.spec.ts ----

    private static G Three(params (string S, string T)[] edges) {
        G g = new G().Leaf("A", 80, 40, At(1, 1)).Leaf("C", 80, 40, At(2, 1)).Leaf("D", 80, 40, At(1, 3));
        foreach ((string s, string t) in edges)
            g.Edge(s, t);
        g.Settings.Columns = 3;
        g.Settings.RowGap = 45;
        g.Settings.ColumnGap = 55;
        return g;
    }

    [Fact]
    public void Router_KeepsAnAlignedEdgeStraightAndBringsADiagonalIntoAnotherSide() {
        Laid laid = Lay(Three(("A", "D"), ("C", "D")));
        (double X, double Y)[] aligned = laid.Points("A-D"), diagonal = laid.Points("C-D");
        GridRect d = laid.Rect("D");
        Assert.Equal(2, aligned.Length);
        Assert.Equal(aligned[0].Y, aligned[1].Y);
        Assert.Equal(d.Y1, diagonal[^1].Y);
        Assert.True(diagonal[^2].Y > d.Y1);
        Assert.Equal(GridSide.Bottom, laid.Result.TargetSide[1]);
        Assert.Empty(Issues(laid));
    }

    [Fact]
    public void Router_RoutesAroundABoxOnTheStraightLine() {
        Laid laid = Lay(new G().Leaf("a", 80, 40, At(1, 1)).Leaf("mid", 80, 40, At(1, 2)).Leaf("b", 80, 40, At(1, 3)).Edge("a", "b"));
        Assert.False(Through(laid.Points("a-b"), laid.Rect("mid")));
        Assert.Empty(Issues(laid));
    }

    private static G Pair() {
        G g = new G().Leaf("a", 80, 40, At(1, 1)).Leaf("b", 80, 40, At(1, 2))
            .Edge("a", "b", id: "e1").Edge("a", "b", id: "e2").Edge("a", "b", id: "e3").Edge("b", "a", id: "e4")
            .Edge("a", "a", id: "loop-1").Edge("a", "a", id: "loop-2");
        g.Settings.RowGap = 40;
        g.Settings.ColumnGap = 60;
        return g;
    }

    [Fact]
    public void Router_GivesABundleLanes8PxApartWithPortsOfTheirOwn() {
        Laid laid = Lay(Pair());
        (double X, double Y)[][] bundle = [.. new[] { "e1", "e2", "e3", "e4" }.Select(laid.Points)];
        double middle = laid.Centre("a").Y;
        Assert.Equal([-12.0, -4.0, 4.0, 12.0], bundle.Select(r => r[0].Y - middle).Order());
        Assert.All(bundle, r => Assert.Equal(2, r.Length));
        Assert.Equal(4, bundle.Select(r => r[0]).Distinct().Count());
        Assert.Equal(4, bundle.Select(r => r[^1]).Distinct().Count());
        Assert.NotEqual(laid.Points("loop-1"), laid.Points("loop-2"));
        Assert.Empty(Issues(laid));
    }

    [Fact]
    public void Router_RejectsWithRouteNotFoundWhenABoxHasNoSideToLeave() {
        G g = new G().Leaf("walled", 40, 40, At(2, 2)).Leaf("n", 40, 40, At(1, 2)).Leaf("s", 40, 40, At(3, 2))
            .Leaf("w", 40, 40, At(2, 1)).Leaf("e", 40, 40, At(2, 3)).Leaf("far", 40, 40, At(1, 5)).Edge("walled", "far", id: "out");
        g.Settings.RowGap = 0;
        g.Settings.ColumnGap = 0;
        GridLayoutException e = Assert.Throws<GridLayoutException>(() => Lay(g));
        Assert.Equal(GridDiagnostic.RouteNotFound, e.Code);
        Assert.Contains("\"out\"", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Router_KeepsPortsOffAGroupTitleAndIntoTheGroup() {
        G g = new G().Leaf("in", 80, 40, At(1, 1), parent: "g").Leaf("out", 80, 40, At(1, 2)).Group("g", (40, 16))
            .Edge("out", "g").Edge("in", "out");
        Laid laid = Lay(g);
        Assert.Empty(Issues(laid));
        int title = 0;
        var t = GridRect.At(laid.Result.Titles[title].X, laid.Result.Titles[title].Y, 40, 16);
        Assert.False(Through(laid.Points("out-g"), t));
    }

    // ---- router-budget.spec.ts ----

    private static G Mixed(bool reversed = false) {
        G g = new G()
            .Leaf("a", 80, 40, At(1, 1), parent: "g").Leaf("b", 80, 40, At(2, 1), parent: "g")
            .Leaf("c", 80, 40, At(1, 2)).Leaf("d", 80, 40, At(2, 3)).Leaf("e", 80, 40, At(3, 2))
            .Group("g", (40, 16), p: At(1, 1));
        (string Id, string S, string T, (double, double)? Label)[] edges = [
            ("a-c", "a", "c", (60, 20)), ("a-c-2", "a", "c", null), ("c-a", "c", "a", null), ("b-d", "b", "d", (90, 20)),
            ("d-e", "d", "e", null), ("e-g", "e", "g", null), ("c-c", "c", "c", (70, 20)), ("d-d", "d", "d", null), ("d-d-2", "d", "d", null),
        ];
        if (reversed)
            Array.Reverse(edges);
        foreach ((string id, string s, string t, (double, double)? label) in edges)
            g.Edge(s, t, label, id);
        return g;
    }

    private static G Blocked(int n) {
        G g = new();
        for (int i = 0; i < n; i++) {
            int row = (i * 2) + 1;
            g.Leaf("L" + i, 80, 40, At(row, 1)).Leaf("R" + i, 80, 40, At(row, 3)).Leaf("B" + i, 80, 40, At(row + 1, 2));
        }
        for (int i = 0; i < n; i++)
            g.Edge("L" + i, "R" + i, id: "E" + i);
        return g;
    }

    [Fact]
    public void Budget_RoutesTheSameEveryRunAndWhateverTheEdgeOrder() {
        Laid one = Lay(Mixed()), other = Lay(Mixed()), reversed = Lay(Mixed(reversed: true));
        Assert.Empty(one.Warnings);
        Assert.Empty(Issues(one));
        foreach ((string id, _, _, _) in one.Graph.Edges) {
            Assert.Equal(one.Points(id), other.Points(id));
            Assert.Equal(one.Points(id), reversed.Points(id));
        }
    }

    [Fact]
    public void Budget_ASpentBudgetGivesDirectRoutesAndOneWarning() {
        Laid laid = Lay(Mixed(), GridLimits.Default with { Total = 0 });
        Assert.Equal([GridDiagnostic.RouteBudgetExhausted], laid.Warnings);
        foreach ((string id, _, _, _) in laid.Graph.Edges)
            Assert.True(RightAngled(laid.Points(id)), id);
    }

    [Fact]
    public void Budget_WarnsOnceHoweverManyEdgesItDidNotReach() {
        Laid laid = Lay(Blocked(12), GridLimits.Default with { Total = 40 });
        Assert.Equal([GridDiagnostic.RouteBudgetExhausted], laid.Warnings);
        Assert.True(laid.Points("E0").Length >= 2);
    }

    [Fact]
    public void Budget_DirectRoutesWhenTheLatticeWouldBeTooLarge() {
        Laid laid = Lay(Blocked(4), GridLimits.Default with { Vertices = 10 });
        Assert.Equal([GridDiagnostic.RouteBudgetExhausted], laid.Warnings);
        foreach ((string id, _, _, _) in laid.Graph.Edges)
            Assert.Equal(2, laid.Points(id).Length);
    }

    [Fact]
    public void Budget_OneSearchGetsNoMoreThanItsShare() => Assert.Equal([GridDiagnostic.RouteBudgetExhausted], Lay(Blocked(4), GridLimits.Default with { Search = 1 }).Warnings);

    [Fact]
    public void Budget_TakesARouteFoundOnceASearchHasDoneEnough() {
        Laid laid = Lay(Mixed(), GridLimits.Default with { Enough = 1 });
        Assert.Empty(laid.Warnings);
        Assert.Empty(Issues(laid));
    }

    [Fact]
    public void Budget_RoutesManyAutomaticEdgesWithinItsBudget() {
        G g = new();
        const int n = 100;
        for (int i = 0; i < 2 * n; i++)
            g.Leaf("N" + i, 80, 40);
        for (int i = 0; i < n; i++)
            g.Edge("N" + i, "N" + (i + n), id: "E" + i);
        Laid laid = Lay(g);
        foreach ((string id, _, _, _) in g.Edges)
            Assert.True(RightAngled(laid.Points(id)), id);
    }

    public static TheoryData<string> WorstCases() => new("many groups", "deep nesting", "dense labels");

    /// <summary>The worst cases at Mermaid's limits (50,000 characters of source): one-node groups side by side, a hundred
    /// nested groups with edges between the levels, and dense labelled edges among a few nodes.</summary>
    private static G Worst(string shape) {
        G g = new();
        var random = new Random(7);
        switch (shape) {
            case "many groups":
                for (int i = 0; i < 1300; i++)
                    g.Group("G" + i, (40, 16)).Leaf("N" + i, parent: "G" + i);
                for (int e = 0; e < 1000; e++)
                    g.Edge("N" + random.Next(1300), "N" + random.Next(1300), id: "E" + e);
                break;
            case "deep nesting":
                for (int i = 0; i < 99; i++)
                    g.Group("G" + i, (40, 16), i == 0 ? null : "G" + (i - 1)).Leaf("A" + i, parent: "G" + i).Leaf("B" + i, parent: "G" + i);
                for (int i = 0; i < 99; i++)
                    g.Edge("A" + i, "B" + i, id: "E" + i);
                for (int i = 0; i < 98; i++)
                    g.Edge("A" + i, "B" + (i + 1), id: "F" + i);
                break;
            default:
                for (int i = 0; i < 200; i++)
                    g.Leaf("N" + i);
                for (int e = 0; e < 700; e++)
                    g.Edge("N" + random.Next(200), "N" + random.Next(200), (360, 20), "E" + e);
                break;
        }
        return g;
    }

    [Theory]
    [MemberData(nameof(WorstCases))]
    public void Budget_TheWorstCasesStayWithinTheWorkBudget(string shape) {
        G g = Worst(shape);
        Laid? laid = null;
        TidyTreeTests.HangGuard(() => laid = Lay(g));
        Assert.Equal(g.Nodes.Count + g.Groups.Count, laid!.Result.X.Length);
        Assert.InRange(laid.Result.Work, 1, GridLayout.WorkBudget);
    }

    /// <summary>Labelled links at the default caps: at random, all from one box, all between two boxes, among a few boxes, from each box to itself.</summary>
    private static G AtTheCaps(string shape, int nodes = 2_000, int edges = 4_000) {
        G g = new();
        var random = new Random(7);
        for (int i = 0; i < nodes; i++)
            g.Leaf("N" + i, 60, 40);
        int few = (int)Math.Sqrt(2 * edges) + 1;
        for (int e = 0; e < edges; e++) {
            (int s, int t) = shape switch {
                "random" => (random.Next(nodes), random.Next(nodes)),
                "hub" => (0, 1 + (e % (nodes - 1))),
                "pair" => (0, 1),
                "dense" => (random.Next(few), random.Next(few)),
                _ => (e % nodes, e % nodes),
            };
            g.Edge("N" + s, "N" + t, (50, 20), "E" + e);
        }
        return g;
    }

    [Theory]
    [InlineData("random")]
    [InlineData("hub")]
    [InlineData("pair")]
    [InlineData("dense")]
    [InlineData("loops")]
    public void Budget_LabelsAtTheDefaultCapsAreAllChecked(string shape) {
        Laid laid = Lay(AtTheCaps(shape));
        // Far from the budget, so that a slightly larger drawing is checked too.
        Assert.InRange(laid.Result.Work, 1, GridLayout.WorkBudget / 2);
        // Links between the same two boxes have their lines side by side: a search does not follow each to the end of the drawing (over 200 million).
        Assert.InRange(laid.Result.Walked, 0, 50_000_000);
        // The links between two boxes spend Mermaid's own count of route states, which is another bound.
        Assert.DoesNotContain(laid.Result.Warnings, w => w.Message.Contains("work budget", StringComparison.Ordinal));
        GridRect[] boxes = [.. laid.Graph.Nodes.Select(n => laid.Rect(n.Id))];
        foreach ((string id, _, _, _) in laid.Graph.Edges) {
            GridRect label = laid.LabelRect(id);
            foreach (GridRect box in boxes)
                Assert.False(Overlaps(label, box), id);
        }
    }

    [Fact]
    public void Budget_LabelsPastTheWorkAreNamedInOneWarning() {
        G g = AtTheCaps("random", 40, 80);
        Laid all = Lay(g), cut = Lay(g, GridLimits.Default with { Work = all.Result.Work / 2 });
        Assert.DoesNotContain(GridDiagnostic.RouteBudgetExhausted, all.Warnings);
        (GridDiagnostic code, string message) = Assert.Single(cut.Result.Warnings, w => w.Code == GridDiagnostic.RouteBudgetExhausted && w.Message.Contains("label", StringComparison.Ordinal));
        Assert.Equal(GridDiagnostic.RouteBudgetExhausted, code);
        Assert.Contains(" may cover a box or another label.", message, StringComparison.Ordinal);
        // No label is lost.
        Assert.All(cut.Graph.Edges, e => Assert.NotNull(cut.Result.Labels[cut.Graph.EdgeIndex(e.Id)]));
    }

    [Fact]
    public void Budget_ALabelPastTheWorkStaysAtItsFirstPlace() {
        // The three links between a and b run side by side, and each label on its own is half way along its route.
        G g = new G().Leaf("a", 80, 40).Leaf("b", 80, 40);
        for (int e = 0; e < 3; e++)
            g.Edge("a", "b", (300, 30), "E" + e);
        Laid laid = Lay(g, GridLimits.Default with { Work = 0 });
        for (int e = 0; e < 3; e++) {
            GridRect label = laid.LabelRect("E" + e);
            (double X, double Y)[] route = laid.Points("E" + e);
            Assert.True(Through(route, label), "E" + e);
        }
        Assert.Contains(laid.Result.Warnings, w => w.Code == GridDiagnostic.RouteBudgetExhausted
            && w.Message.EndsWith("the label of edge \"E0\" and 2 more may cover a box or another label.", StringComparison.Ordinal));
    }

    [Fact]
    public void Budget_ALoopPastTheWorkIsDrawnAndNamed() {
        Laid laid = Lay(new G().Leaf("a", 80, 40).Leaf("b", 80, 40).Edge("a", "a", id: "loop"), GridLimits.Default with { Work = 0 });
        Assert.True(laid.Points("loop").Length > 2);
        Assert.Contains(laid.Result.Warnings, w => w.Code == GridDiagnostic.RouteBudgetExhausted
            && w.Message.EndsWith("the loop of edge \"loop\" may cross another box.", StringComparison.Ordinal));
    }

    [Fact]
    public void Walls_AnswerAsAWalkOverTheWholeList() {
        var random = new Random(11);
        for (int round = 0; round < 60; round++) {
            // Wide and flat, tall and narrow, and square areas, with rectangles beyond the edge too.
            var area = new GridRect(-50, 20, round % 3 == 0 ? 5_000 : 300, round % 3 == 1 ? 5_000 : 300);
            int count = random.Next(1, 200), gone = random.Next(count), back = random.Next(gone, count + 1);
            var walls = new GridLayout.Walls(area, count);
            var list = new List<GridRect>();
            GridRect Any() {
                return GridRect.At(area.X0 - 100 + (random.NextDouble() * (area.X1 - area.X0 + 200)), area.Y0 - 100 + (random.NextDouble() * (area.Y1 - area.Y0 + 200)),
                random.Next(200), random.Next(200));
            }

            for (int i = 0; i < count; i++) {
                list.Add(Any());
                walls.Add(list[i]);
            }
            for (int taken = 0; taken < 2; taken++) {
                for (int q = 0; q < 100; q++) {
                    GridRect asked = Any();
                    int first = random.Next(count + 1);
                    int expected = list.FindIndex(0, first, r => Overlaps(r, asked));
                    Assert.Equal(expected, walls.First(asked, first, out _));
                }
                walls.Remove(gone, back);
                // A walk must not find the ones taken out.
                for (int i = gone; i < back; i++)
                    list[i] = new GridRect(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);
            }
        }
    }

    // ---- router-labels.spec.ts ----

    private static G Crossed(double label, int n = 5) {
        G g = new G().Leaf("start", 80, 40, At(2, 1)).Leaf("target", 80, 40, At(2, n + 2));
        for (int i = 0; i < n; i++)
            g.Leaf("top-" + i, 20, 20, At(1, i + 2)).Leaf("bottom-" + i, 20, 20, At(3, i + 2));
        g.Edge("start", "target", (label, 20), "labelled");
        for (int i = 0; i < n; i++)
            g.Edge("top-" + i, "bottom-" + i, id: "v-" + i);
        return g;
    }

    [Fact]
    public void Labels_RoutesCrossingEdgesAroundALabel() {
        Laid laid = Lay(Crossed(180));
        Assert.Empty(Issues(laid));
        GridRect label = laid.LabelRect("labelled");
        (double X, double Y)[][] crossing = [.. Enumerable.Range(0, 5).Select(i => laid.Points("v-" + i))];
        Assert.All(crossing, route => Assert.False(Through(route, label)));
        Assert.Contains(crossing, route => route.Length > 2);
    }

    [Fact]
    public void Labels_RoutesAroundALabel400PxWide() {
        Laid laid = Lay(Crossed(400));
        Assert.Empty(Issues(laid));
        GridRect label = laid.LabelRect("labelled");
        for (int i = 0; i < 5; i++)
            Assert.False(Through(laid.Points("v-" + i), label), "v-" + i);
    }

    [Fact]
    public void Labels_WarnsOnceWhenARouteIsLeftOnALabel() {
        static G Cross() {
            return new G().Leaf("top", 80, 40, At(1, 2)).Leaf("left", 80, 40, At(2, 1)).Leaf("right", 80, 40, At(2, 3)).Leaf("bottom", 80, 40, At(3, 2))
            .Edge("left", "right", (60, 20), "across").Edge("top", "bottom", id: "down");
        }

        Assert.Empty(Lay(Cross()).Warnings);
        Laid laid = Lay(Cross(), GridLimits.Default with { Search = 20 });
        Assert.Equal([GridDiagnostic.RouteThroughLabel], laid.Warnings);
        Assert.Empty(Issues(laid));
        Assert.True(Through(laid.Points("down"), laid.LabelRect("across")));
    }

    [Fact]
    public void Labels_KeepsALabelledSelfLoopsLabelOffItsBox() {
        Laid laid = Lay(new G().Leaf("a", 80, 40).Edge("a", "a", (60, 20)));
        Assert.False(Overlaps(laid.LabelRect("a-a"), laid.Rect("a")));
        Assert.Empty(Issues(laid));
    }

    // ---- grid.spec.ts: how edges are drawn (D878) ----

    [Fact]
    public void Curve_RoundedRadius5WhenSilent_KnownKindsAndUnknownNames() {
        Assert.Equal(EdgeCurve.RoundedStep, GridLayout.CurveOf("", false, out bool unknown));
        Assert.False(unknown);
        Assert.Equal(EdgeCurve.Linear, GridLayout.CurveOf("linear", true, out _));
        Assert.Equal(EdgeCurve.Step, GridLayout.CurveOf("stepAfter", true, out _));
        Assert.Equal(EdgeCurve.Basis, GridLayout.CurveOf("monotoneX", true, out _));
        Assert.Equal(EdgeCurve.RoundedStep, GridLayout.CurveOf("wavy", true, out unknown));
        Assert.True(unknown);
        Assert.Equal(5, GridLayout.CornerRadiusOf(null));
        Assert.Equal(5, GridLayout.CornerRadiusOf(-1));
        Assert.Equal(5, GridLayout.CornerRadiusOf(double.PositiveInfinity));
        Assert.Equal(0, GridLayout.CornerRadiusOf(0));
        Assert.Equal(12, GridLayout.CornerRadiusOf(12));
    }
}
