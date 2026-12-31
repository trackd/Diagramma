using System.Numerics;

namespace Diagramma.Tests.Rendering.Geometry;

public sealed class LineHopsTests {
    [Fact]
    public void Crossing_HorizontalSegmentYieldsRegardlessOfDrawOrder() {
        List<List<Vector2>> routes = [[new(0, 20), new(40, 20)], [new(20, 0), new(20, 40)]];
        Dictionary<(int Edge, int Segment), List<LineHops.Hop>> hops = LineHops.Find(routes);
        LineHops.Hop hop = Assert.Single(Assert.Single(hops).Value);
        Assert.True(hops.ContainsKey((0, 0)));
        Assert.Equal(20, hop.Distance);
        Assert.Equal(6, hop.Height);
        routes.Reverse();
        Assert.True(LineHops.Find(routes).ContainsKey((1, 0)));
    }

    [Fact]
    public void Crossings_NearbyCrossingsShareOneHop() {
        List<List<Vector2>> routes = [
            [new(0, 20), new(50, 20)], [new(20, 0), new(20, 40)], [new(24, 0), new(24, 40)],
        ];
        LineHops.Hop hop = Assert.Single(Assert.Single(LineHops.Find(routes)).Value);
        Assert.Equal(22, hop.Distance);
        Assert.Equal(6, hop.Height);
        Assert.Equal(8, hop.HalfWidth);
    }

    [Fact]
    public void Crossings_MergedAndNeighboringHopsUseAvailableRoom() {
        List<List<Vector2>> routes = [
            [new(0, 20), new(60, 20)], [new(10, 0), new(10, 40)],
            [new(16, 0), new(16, 40)], [new(21, 0), new(21, 40)],
            [new(29, 0), new(29, 40)], [new(38, 0), new(38, 40)],
        ];
        Dictionary<(int Edge, int Segment), List<LineHops.Hop>> hops = LineHops.Find(routes);
        Assert.Equal(
            [new LineHops.Hop(15.5f, 4, 9.5f), new LineHops.Hop(29, 4, 4), new LineHops.Hop(38, 4.5f, 4.5f)],
            hops[(0, 0)]);
    }

    [Fact]
    public void Crossings_IgnoreJoinsAndCrossingsTooCloseToCorners() {
        List<List<Vector2>> routes = [
            [new(0, 20), new(40, 20)], [new(0, 0), new(0, 40)], [new(4, 0), new(4, 40)],
        ];
        Assert.Empty(LineHops.Find(routes));
    }

    // Two loops of one box on a shared track, a rounding apart: the inner one's corner lay 0.02 px past the outer one's line. The
    // second way takes the runs sorted.
    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(0)]
    public void Crossings_IgnoreARunThatEndsOnAnother(int indexedFrom) {
        List<List<Vector2>> routes = [
            [new(270, 112.62f), new(54, 112.62f), new(54, 144.72f), new(270, 144.72f)],
            [new(256, 112.64f), new(130, 112.64f), new(130, 144.7f), new(256, 144.7f)],
            [new(270, 112.62f), new(211, 112.62f), new(211, 144.72f), new(256, 144.72f)],
        ];
        Assert.Empty(LineHops.Find(routes, indexedFrom));
        Assert.Single(LineHops.Find([.. routes, [new(100, 100), new(100, 120)]], indexedFrom));
    }

    [Fact]
    public void DiagonalCrossings_LaterSegmentYields() {
        List<List<Vector2>> routes = [[new(0, 0), new(40, 20)], [new(0, 20), new(40, 0)]];
        Assert.True(LineHops.Find(routes).ContainsKey((1, 0)));
    }

    [Theory]
    [InlineData(128)]
    [InlineData(129)]
    public void Crossing_IsFoundAmongDisjointRoutes(int count) {
        List<List<Vector2>> routes = [[new(0, 20), new(40, 20)]];
        for (int i = 1; i < count - 1; i++)
            routes.Add([new(0, 100 + (i * 10)), new(40, 100 + (i * 10))]);
        routes.Add([new(20, 0), new(20, 40)]);

        Dictionary<(int Edge, int Segment), List<LineHops.Hop>> hops = LineHops.Find(routes);
        LineHops.Hop hop = Assert.Single(Assert.Single(hops).Value);
        Assert.True(hops.ContainsKey((0, 0)));
        Assert.Equal(20, hop.Distance);
        Assert.Equal(6, hop.Height);
    }

    [Fact]
    public void EmptyAndDegenerateRoutesDoNotCreateHops() {
        List<List<Vector2>> routes = [[], [new(20, 20)], [new(0, 20), new(40, 20)], [new(40, 20), new(40, 20)]];
        Assert.Empty(LineHops.Find(routes));
    }

    /// <summary>
    /// A drawing of many runs has its upright ones sorted, so that a level run meets only those that may cross it. What it finds
    /// is what holding every route against every other finds, just below the size it begins at, at it and above.
    /// </summary>
    [Theory]
    [InlineData(LineHops.IndexedRuns - 1)]
    [InlineData(LineHops.IndexedRuns)]
    [InlineData(LineHops.IndexedRuns + 1)]
    [InlineData(LineHops.IndexedRuns * 3)]
    public void SortedRuns_FindTheSameHops(int runs) {
        List<List<Vector2>> routes = SquareRoutes(runs);
        Assert.Equal(runs, routes.Sum(static route => route.Count - 1));
        Dictionary<(int Edge, int Segment), List<LineHops.Hop>> all = LineHops.Find(routes, int.MaxValue);
        Assert.True(all.Count > runs / 10);
        Same(all, LineHops.Find(routes, 0));
        Same(all, LineHops.Find(routes));
        // One slanted run, which sorting does not know: every route is held against every other again.
        routes.Add([new(0, 0), new(500, 333)]);
        Same(LineHops.Find(routes, int.MaxValue), LineHops.Find(routes, 0));

        static void Same(Dictionary<(int Edge, int Segment), List<LineHops.Hop>> expected, Dictionary<(int Edge, int Segment), List<LineHops.Hop>> actual) {
            Assert.Equal(expected.Count, actual.Count);
            foreach (((int Edge, int Segment) run, List<LineHops.Hop>? hops) in expected)
                Assert.Equal(hops, actual[run]);
        }
    }

    // Routes that turn at every point on a grid of 5 px, so that many lie on one line, meet at a corner or touch end to end;
    // here and there a point is repeated or a run goes straight on.
    private static List<List<Vector2>> SquareRoutes(int runs) {
        var random = new Random(runs);
        var routes = new List<List<Vector2>>();
        while (runs > 0) {
            var route = new List<Vector2> { new(random.Next(100) * 5, random.Next(100) * 5) };
            bool upright = random.Next(2) == 0;
            for (int left = Math.Min(runs, random.Next(1, 7)); left > 0; left--, runs--) {
                Vector2 last = route[^1];
                float to = random.Next(100) * 5;
                route.Add(random.Next(20) == 0 ? last : upright ? last with { Y = to } : last with { X = to });
                upright ^= random.Next(10) != 0;
            }
            routes.Add(route);
        }
        return routes;
    }
}
