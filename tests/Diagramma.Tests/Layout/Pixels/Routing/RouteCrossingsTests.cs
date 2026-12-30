using System.Numerics;
using Diagramma.Layout;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Routing;

/// <summary>The crossings the layered layout counts between its routes, piece by piece along the flow, are those of every pair of pieces.</summary>
public sealed class RouteCrossingsTests {
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SweptAlongTheFlow_CountsWhatEveryPairCounts(bool down) {
        var random = new Random(7);
        int most = 0;
        for (int round = 0; round < 12; round++) {
            var graph = new LayeredGraph { Stepped = round % 3 != 0 };
            var parents = new List<int> { -1 };
            for (int i = 0; i < 4; i++)
                parents.Add(graph.AddCluster(new(8, 20, 8, 8), 30, null, parents[random.Next(parents.Count)]));
            int first = parents.Count - 1;
            for (int i = 0; i < 24; i++)
                graph.AddNode(30 + random.Next(80), 30, parents[random.Next(parents.Count)]);
            for (int e = 0; e < 50; e++)
                graph.AddEdge(first + random.Next(24), first + random.Next(24), e % 5 == 0 ? 30 : 0, e % 5 == 0 ? 16 : 0);
            Assert.True(graph.Arrange(down ? FlowDirection.Down : FlowDirection.Left, new(40, 50, 10, 8, 200_000)));
            int pairs = EveryPair(graph);
            Assert.Equal(pairs, graph.RouteCrossings(new LayeredGraph.Flat()));
            most = Math.Max(most, pairs);
        }
        Assert.True(most > 50);
    }

    private static int EveryPair(LayeredGraph graph) {
        int total = 0;
        for (int a = 0; a < graph.Edges.Length; a++) {
            for (int b = a + 1; b < graph.Edges.Length; b++) {
                LayeredGraph.Edge one = graph.Edges[a], two = graph.Edges[b];
                if (one.From == one.To || two.From == two.To)
                    continue;
                ReadOnlySpan<Vector2> p = graph.Route(a), q = graph.Route(b);
                for (int i = 1; i < p.Length; i++) {
                    for (int j = 1; j < q.Length; j++) {
                        if (!Cross(p[i - 1], p[i], q[j - 1], q[j], out Vector2 at))
                            continue;
                        bool outOne = OnRun(p, 0, 1, at), inOne = OnRun(p, p.Length - 1, -1, at), outTwo = OnRun(q, 0, 1, at), inTwo = OnRun(q, q.Length - 1, -1, at);
                        bool fanned = Shared(one.From, two.From, (i == 1 && j == 1) || (outOne && outTwo), at)
                            || Shared(one.From, two.To, (i == 1 && j == q.Length - 1) || (outOne && inTwo), at)
                            || Shared(one.To, two.From, (i == p.Length - 1 && j == 1) || (inOne && outTwo), at)
                            || Shared(one.To, two.To, (i == p.Length - 1 && j == q.Length - 1) || (inOne && inTwo), at);
                        total += fanned ? 0 : 1;
                    }
                }
            }
        }
        return total;

        bool Shared(int x, int y, bool ends, Vector2 at) {
            Vector2 off = Vector2.Abs(at - graph.Items[x].Center);
            return x == y && (ends || (off.X < (graph.Items[x].Width / 2) + LayeredGraph.Fan && off.Y < (graph.Items[x].Height / 2) + LayeredGraph.Fan));
        }

        // On a piece of the route's first or last straight run, which a group's border may part.
        static bool OnRun(ReadOnlySpan<Vector2> route, int end, int step, Vector2 at) {
            bool upright = true, level = true;
            for (int k = end + step; k >= 0 && k < route.Length; k += step) {
                upright &= MathF.Abs(route[k].X - route[end].X) < 0.5f;
                level &= MathF.Abs(route[k].Y - route[end].Y) < 0.5f;
                if (k != end + step && !upright && !level)
                    return false;
                Vector2 low = Vector2.Min(route[k - step], route[k]), high = Vector2.Max(route[k - step], route[k]);
                if (Vector2.Distance(at, Vector2.Clamp(at, low, high)) < 0.5f && (upright || level))
                    return true;
            }
            return false;
        }

        static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 at) {
            Vector2 ab = b - a, cd = d - c;
            float ofC = (ab.X * (c.Y - a.Y)) - (ab.Y * (c.X - a.X)), ofD = (ab.X * (d.Y - a.Y)) - (ab.Y * (d.X - a.X));
            float ofA = (cd.X * (a.Y - c.Y)) - (cd.Y * (a.X - c.X)), ofB = (cd.X * (b.Y - c.Y)) - (cd.Y * (b.X - c.X));
            at = a + (ab * (ofA / (ofA - ofB)));
            return ofC > 0 != ofD > 0 && ofA > 0 != ofB > 0;
        }
    }
}
