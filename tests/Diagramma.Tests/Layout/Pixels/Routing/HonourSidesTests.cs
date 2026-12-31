using System.Numerics;

namespace Diagramma.Tests.Layout.Pixels.Routing;

/// <summary>
/// The sides an edge names, drawn again on a flow engine's places (Mermaid 13's core/src/layout/layered/sides.spec.ts, ported
/// onto hand-placed nodes: a column a, b, c as layered ranks them, and the engine's straight route between them).
/// </summary>
public sealed class HonourSidesTests {
    private static readonly char[] Sides = ['T', 'R', 'B', 'L'];

    private static (Vector2 Min, Vector2 Max) Box(float x, float y, float width, float height) =>
        (new(x - (width / 2), y - (height / 2)), new(x + (width / 2), y + (height / 2)));

    // a over b over c, as the base graph of sides.spec.ts ranks them top to bottom.
    private static (Vector2 Min, Vector2 Max)[] Column() => [Box(100, 50, 80, 40), Box(100, 170, 60, 30), Box(100, 290, 70, 36)];

    private static Vector2 Centre((Vector2 Min, Vector2 Max) box) => (box.Min + box.Max) / 2;

    // The engine's route: straight from the source's middle towards the target's, on their borders.
    private static List<Vector2> Straight((Vector2 Min, Vector2 Max) from, (Vector2 Min, Vector2 Max) to) {
        Vector2 a = Centre(from), b = Centre(to);
        bool down = b.Y > a.Y;
        return [a with { Y = down ? from.Max.Y : from.Min.Y }, b with { Y = down ? to.Min.Y : to.Max.Y }];
    }

    private static Vector2 Way(char side) => side switch { 'L' => -Vector2.UnitX, 'R' => Vector2.UnitX, 'T' => -Vector2.UnitY, _ => Vector2.UnitY };

    private static Vector2 Middle((Vector2 Min, Vector2 Max) box, char side) {
        Vector2 c = Centre(box), half = (box.Max - box.Min) / 2;
        return c + (Way(side) * half);
    }

    private static bool Hits(Vector2 p, Vector2 q, (Vector2 Min, Vector2 Max) box) {
        Vector2 lo = Vector2.Min(p, q), hi = Vector2.Max(p, q);
        const float e = 1e-3f;
        return lo.X < box.Max.X - e && box.Min.X < hi.X - e && lo.Y < box.Max.Y - e && box.Min.Y < hi.Y - e;
    }

    // Square, no repeats, never straight back over the leg before, and clear of every box.
    private static void AssertClean(List<Vector2> route, ReadOnlySpan<(Vector2 Min, Vector2 Max)> boxes) {
        Assert.True(route.Count >= 2);
        Vector2 before = default;
        for (int i = 1; i < route.Count; i++) {
            Vector2 leg = route[i] - route[i - 1];
            Assert.True(leg.X == 0 ^ leg.Y == 0, $"leg {i} is not square: {route[i - 1]} {route[i]}");
            var way = Vector2.Normalize(leg);
            Assert.False(i > 1 && Vector2.Dot(way, before) < -0.5f, $"leg {i} doubles back");
            before = way;
            foreach ((Vector2 Min, Vector2 Max) box in boxes)
                Assert.False(Hits(route[i - 1], route[i], box), $"leg {i} runs through a box");
        }
    }

    public static TheoryData<char, char, bool> SidePairs() {
        var data = new TheoryData<char, char, bool>();
        foreach (char s in Sides) {
            foreach (char t in Sides) {
                data.Add(s, t, false);
                data.Add(s, t, true);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SidePairs))]
    public void EverySidePair_LeavesAndEntersTheSidesNamed_Square_AndClearOfEveryBox(char s, char t, bool against) {
        (Vector2 Min, Vector2 Max)[] boxes = Column();
        (int from, int to) = against ? (1, 0) : (0, 1);
        List<Vector2>[] routes = [Straight(boxes[from], boxes[to])];
        Vector2[] labels = [default];
        HonourSides.Apply(boxes, [float.NaN, float.NaN, float.NaN], [new(from, to, s, t, Vector2.Zero)], routes, labels, []);
        List<Vector2> route = routes[0];
        Assert.Equal(Middle(boxes[from], s), route[0]);
        Assert.Equal(Middle(boxes[to], t), route[^1]);
        // The stubs run straight out of the sides.
        Assert.Equal(Way(s), Vector2.Normalize(route[1] - route[0]));
        Assert.Equal(Way(t), Vector2.Normalize(route[^2] - route[^1]));
        AssertClean(route, boxes);
    }

    [Theory]
    [InlineData('T')]
    [InlineData('R')]
    [InlineData('B')]
    [InlineData('L')]
    public void OneSideNamed_KeepsTheOtherEndWhereTheEngineDrewIt(char side) {
        (Vector2 Min, Vector2 Max)[] boxes = Column();
        for (int which = 0; which < 2; which++) {
            List<Vector2> engine = Straight(boxes[0], boxes[1]);
            List<Vector2>[] routes = [[.. engine]];
            HonourSides.Apply(boxes, [float.NaN, float.NaN, float.NaN], [new(0, 1, which == 0 ? side : '\0', which == 1 ? side : '\0', Vector2.Zero)], routes, new Vector2[1], []);
            List<Vector2> route = routes[0];
            if (which == 0) {
                Assert.Equal(Middle(boxes[0], side), route[0]);
                Assert.Equal(engine[^1], route[^1]);
            }
            else {
                Assert.Equal(engine[0], route[0]);
                Assert.Equal(Middle(boxes[1], side), route[^1]);
            }
        }
    }

    [Fact]
    public void PastTheBudget_LinesStillLeaveAndEnterTheirSides_Square() {
        (Vector2 Min, Vector2 Max)[] boxes = Column();
        List<Vector2>[] routes = [Straight(boxes[0], boxes[1]), Straight(boxes[1], boxes[2])];
        Vector2[] labels = [default, default];
        long left = HonourSides.Apply(boxes, [float.NaN, float.NaN, float.NaN],
            [new(0, 1, 'R', 'L', new(20, 10)), new(1, 2, 'B', 'T', Vector2.Zero)], routes, labels, [], budget: 0);
        Assert.True(left <= 0);
        Assert.Equal(Middle(boxes[0], 'R'), routes[0][0]);
        Assert.Equal(Middle(boxes[1], 'L'), routes[0][^1]);
        Assert.Equal(Middle(boxes[1], 'B'), routes[1][0]);
        Assert.Equal(Middle(boxes[2], 'T'), routes[1][^1]);
        foreach (List<Vector2> route in routes) {
            for (int i = 1; i < route.Count; i++)
                Assert.True(route[i].X == route[i - 1].X ^ route[i].Y == route[i - 1].Y);
        }

        Assert.True(float.IsFinite(labels[0].X) && float.IsFinite(labels[0].Y));
    }

    [Fact]
    public void NoSideNamed_ChangesNothing() {
        (Vector2 Min, Vector2 Max)[] boxes = Column();
        List<Vector2> engine = Straight(boxes[0], boxes[1]);
        List<Vector2>[] routes = [engine];
        Vector2[] labels = [new(7, 9)];
        HonourSides.Apply(boxes, [float.NaN, float.NaN, float.NaN], [new(0, 1, '\0', '\0', new(20, 10))], routes, labels, []);
        Assert.Same(engine, routes[0]);
        Assert.Equal(new Vector2(7, 9), labels[0]);
    }

    [Fact]
    public void LeftAndRightEnds_MeetTheAnchor() {
        (Vector2 Min, Vector2 Max)[] boxes = Column();
        List<Vector2>[] routes = [Straight(boxes[0], boxes[1])];
        HonourSides.Apply(boxes, [12, 5, float.NaN], [new(0, 1, 'R', 'L', Vector2.Zero)], routes, new Vector2[1], []);
        Assert.Equal(boxes[0].Min.Y + 12, routes[0][0].Y);
        Assert.Equal(boxes[1].Min.Y + 5, routes[0][^1].Y);
    }

    [Fact]
    public void EndsOnOneSide_AreSpreadApart_TheSameWhicheverOrderTheyAreDrawn() {
        // sides.spec.ts: n2 to n0 three times, two ends on n2's top and two on n0's bottom.
        (Vector2 Min, Vector2 Max)[] boxes = [Box(60, 30, 80, 60), Box(200, 30, 80, 60), Box(100, 160, 80, 60)];
        (char S, char T)[] sides = [('R', 'B'), ('T', 'T'), ('T', 'B')];
        Vector2[][] Ends(bool reversed) {
            var edges = new HonourSides.SidedEdge[3];
            var routes = new List<Vector2>[3];
            for (int i = 0; i < 3; i++) {
                int at = reversed ? 2 - i : i;
                edges[at] = new(2, 0, sides[i].S, sides[i].T, Vector2.Zero);
                routes[at] = Straight(boxes[2], boxes[0]);
            }
            HonourSides.Apply(boxes, [float.NaN, float.NaN, float.NaN], edges, routes, new Vector2[3], []);
            var ends = new Vector2[3][];
            for (int i = 0; i < 3; i++) {
                List<Vector2> route = routes[reversed ? 2 - i : i];
                ends[i] = [route[0], route[^1]];
            }
            return ends;
        }
        Vector2[][] forward = Ends(false), backward = Ends(true);
        for (int i = 0; i < 3; i++)
            Assert.Equal(forward[i], backward[i]);
        // The two ends on n2's top, and the two on n0's bottom, are apart.
        Assert.NotEqual(forward[1][0], forward[2][0]);
        Assert.NotEqual(forward[0][1], forward[2][1]);
    }

    [Fact]
    public void EndsOnAShortSide_StayApart() {
        (Vector2 Min, Vector2 Max)[] boxes = [Box(100, 50, 20, 40), Box(60, 170, 60, 30), Box(140, 170, 70, 36)];
        List<Vector2>[] routes = [Straight(boxes[0], boxes[1]), Straight(boxes[0], boxes[2])];
        HonourSides.Apply(boxes, [float.NaN, float.NaN, float.NaN], [new(0, 1, 'B', '\0', Vector2.Zero), new(0, 2, 'B', '\0', Vector2.Zero)], routes, new Vector2[2], []);
        float p = routes[0][0].X, q = routes[1][0].X;
        Assert.True(MathF.Abs(p - q) > 5);
        Assert.True(MathF.Abs(p - 100) < 10 && MathF.Abs(q - 100) < 10);
    }

    [Theory]
    [InlineData('T')]
    [InlineData('R')]
    [InlineData('B')]
    [InlineData('L')]
    public void ALabel_GoesBesideTheRouteDrawnAgain_ClearOfTheNodes(char s) {
        (Vector2 Min, Vector2 Max)[] boxes = Column();
        List<Vector2>[] routes = [Straight(boxes[0], boxes[1])];
        Vector2 size = new(40, 14);
        Vector2[] labels = [(routes[0][0] + routes[0][1]) / 2];
        HonourSides.Apply(boxes, [float.NaN, float.NaN, float.NaN], [new(0, 1, s, 'R', size)], routes, labels, []);
        (Vector2 Min, Vector2 Max) label = (labels[0] - (size / 2), labels[0] + (size / 2));
        foreach ((Vector2 Min, Vector2 Max) box in boxes)
            Assert.False(label.Min.X < box.Max.X && box.Min.X < label.Max.X && label.Min.Y < box.Max.Y && box.Min.Y < label.Max.Y);
        // Beside a leg of its route: half a pitch (8) off it.
        float nearest = float.PositiveInfinity;
        List<Vector2> route = routes[0];
        for (int i = 1; i < route.Count; i++) {
            Vector2 lo = Vector2.Min(route[i - 1], route[i]), hi = Vector2.Max(route[i - 1], route[i]);
            var gap = Vector2.Max(Vector2.Zero, Vector2.Max(lo - label.Max, label.Min - hi));
            nearest = MathF.Min(nearest, gap.Length());
        }
        Assert.InRange(nearest, 7.5f, 8.5f);
    }

    [Fact]
    public void AMovedLabel_KeepsOffTheGroupsTitleAndBorder() {
        // sides.spec.ts: n0 and n1 in a group with a title; e0 n1:T to n0:B, e1 n0:R to n1:L.
        (Vector2 Min, Vector2 Max)[] boxes = [Box(80, 90, 60, 40), Box(80, 170, 60, 40), Box(220, 90, 60, 40)];
        var group = new HonourSides.Frame(new(40, 40), new(120, 200), new(55, 45), new(105, 65));
        List<Vector2>[] routes = [Straight(boxes[1], boxes[0]), Straight(boxes[0], boxes[1])];
        Vector2[] sizes = [new(30, 14), new(56, 14)];
        Vector2[] labels = [new(80, 130), new(80, 130)];
        HonourSides.Apply(boxes, [float.NaN, float.NaN, float.NaN], [new(1, 0, 'T', 'B', sizes[0]), new(0, 1, 'R', 'L', sizes[1])], routes, labels, [group]);
        for (int e = 0; e < 2; e++) {
            Vector2 min = labels[e] - (sizes[e] / 2), max = labels[e] + (sizes[e] / 2);
            bool overTitle = min.X < group.TitleMax.X && group.TitleMin.X < max.X && min.Y < group.TitleMax.Y && group.TitleMin.Y < max.Y;
            bool inside = min.X >= group.Min.X && max.X <= group.Max.X && min.Y >= group.Min.Y && max.Y <= group.Max.Y;
            bool over = min.X < group.Max.X && group.Min.X < max.X && min.Y < group.Max.Y && group.Min.Y < max.Y;
            Assert.False(overTitle, $"e{e} on the title");
            Assert.False(over && !inside, $"e{e} across the border");
        }
    }

    [Fact]
    public void ASelfLoopOnOneSide_KeepsTheEnginesLoop() {
        (Vector2 Min, Vector2 Max)[] boxes = Column();
        List<Vector2> loop = [new(140, 45), new(160, 45), new(160, 55), new(140, 55)];
        List<Vector2>[] routes = [loop];
        HonourSides.Apply(boxes, [float.NaN, float.NaN, float.NaN], [new(0, 0, 'R', 'R', Vector2.Zero)], routes, new Vector2[1], []);
        Assert.Same(loop, routes[0]);
    }

    [Fact]
    public void LaterRoutes_KeepOffTheRunsOfEarlierOnes() {
        // Two edges between the same sides of a and b: their runs out are a pitch apart, and they share no run.
        (Vector2 Min, Vector2 Max)[] boxes = Column();
        List<Vector2>[] routes = [Straight(boxes[0], boxes[1]), Straight(boxes[0], boxes[1])];
        HonourSides.Apply(boxes, [float.NaN, float.NaN, float.NaN], [new(0, 1, 'R', 'R', Vector2.Zero), new(0, 1, 'R', 'R', Vector2.Zero)], routes, new Vector2[2], []);
        Assert.NotEqual(routes[0][0], routes[1][0]);
        for (int i = 1; i < routes[0].Count; i++) {
            for (int j = 1; j < routes[1].Count; j++) {
                Vector2 a = routes[0][i - 1], b = routes[0][i], c = routes[1][j - 1], d = routes[1][j];
                bool sameLine = (a.X == b.X && c.X == d.X && a.X == c.X) || (a.Y == b.Y && c.Y == d.Y && a.Y == c.Y);
                if (!sameLine)
                    continue;
                bool alongX = a.Y == b.Y;
                float lo = MathF.Max(MathF.Min(alongX ? a.X : a.Y, alongX ? b.X : b.Y), MathF.Min(alongX ? c.X : c.Y, alongX ? d.X : d.Y));
                float hi = MathF.Min(MathF.Max(alongX ? a.X : a.Y, alongX ? b.X : b.Y), MathF.Max(alongX ? c.X : c.Y, alongX ? d.X : d.Y));
                Assert.False(hi - lo > 0.5f, "two routes share a run");
            }
        }
    }
}
