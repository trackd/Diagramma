using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Routing;

public sealed class PixelRouterTests {
    private static readonly Vector2 Right = new(1, 0), Left = new(-1, 0), Down = new(0, 1), Up = new(0, -1);

    private static void Check(List<Vector2> route, List<(Vector2 Min, Vector2 Max)> boxes) {
        for (int i = 1; i < route.Count; i++) {
            Vector2 a = route[i - 1], b = route[i];
            Assert.True(MathF.Abs(a.X - b.X) < 0.02f || MathF.Abs(a.Y - b.Y) < 0.02f, $"{a} to {b} is slanted");
            foreach ((Vector2 min, Vector2 max) in boxes) {
                for (int step = 0; step <= 40; step++) {
                    Vector2 point = Vector2.Lerp(a, b, step / 40f);
                    Assert.False(point.X > min.X + 0.5f && point.X < max.X - 0.5f && point.Y > min.Y + 0.5f && point.Y < max.Y - 0.5f, $"{a} to {b} runs through a box at {min}");
                }
            }
        }
    }

    [Fact]
    public void Straight_WhenNothingIsInTheWay() {
        var router = new PixelRouter();
        router.AddBox(new(0, 0), new(40, 40));
        router.AddBox(new(100, 0), new(140, 40));
        Assert.Equal([new(40, 20), new(100, 20)], router.Route(new(40, 20), Right, new(100, 20), Left));
    }

    [Fact]
    public void AroundABoxInTheWay() {
        List<(Vector2, Vector2)> boxes = [(new(0, 0), new(40, 40)), (new(100, -20), new(140, 60)), (new(200, 0), new(240, 40))];
        var router = new PixelRouter();
        foreach ((Vector2 min, Vector2 max) in boxes)
            router.AddBox(min, max);
        List<Vector2> route = router.Route(new(40, 20), Right, new(200, 20), Left);
        Check(route, boxes);
        Assert.Equal(6, route.Count);
    }

    [Theory]
    [InlineData(1, 0, 1, 0)]
    [InlineData(1, 0, 0, 1)]
    [InlineData(-1, 0, -1, 0)]
    [InlineData(-1, 0, 1, 0)]
    [InlineData(0, -1, 0, -1)]
    [InlineData(0, 1, 0, -1)]
    public void AnySides(int leaveX, int leaveY, int arriveX, int arriveY) {
        List<(Vector2 Min, Vector2 Max)> boxes = [(new(0, 0), new(40, 40)), (new(100, 70), new(140, 110))];
        var router = new PixelRouter();
        foreach ((Vector2 min, Vector2 max) in boxes)
            router.AddBox(min, max);
        Vector2 leave = new(leaveX, leaveY), arrive = new(arriveX, arriveY);
        List<Vector2> route = router.Route(new Vector2(20, 20) + (leave * 20), leave, new Vector2(120, 90) + (arrive * 20), arrive);
        Check(route, boxes);
        Assert.Equal(leave, Vector2.Normalize(route[1] - route[0]));
        Assert.Equal(arrive, Vector2.Normalize(route[^2] - route[^1]));
    }

    [Fact]
    public void ForeignAreasAreAvoided() {
        var router = new PixelRouter();
        router.AddBox(new(0, 0), new(40, 40));
        router.AddBox(new(300, 0), new(340, 40));
        router.AddArea(new(100, -30), new(240, 70));
        List<Vector2> route = router.Route(new(40, 20), Right, new(300, 20), Left);
        Assert.All(route, static point => Assert.False(point.X > 100 && point.X < 240 && point.Y > -30 && point.Y < 70));
        Assert.True(route.Count > 2);
    }

    [Fact]
    public void WalledIn_IsAStraightLine() {
        var router = new PixelRouter();
        router.AddBox(new(0, 0), new(40, 40));
        router.AddBox(new(42, -200), new(60, 200));
        Assert.Equal([new(40, 20), new(200, 20)], router.Route(new(40, 20), Right, new(200, 20), Left));
    }

    [Fact]
    public void ManyBoxes_FinishSoon() {
        var router = new PixelRouter();
        var boxes = new List<(Vector2 Min, Vector2 Max)>();
        for (int i = 0; i < 64; i++) {
            // Every box on lines of its own: the largest grid there can be.
            Vector2 min = new((i % 8 * 120) + i, (i / 8 * 120) + i);
            boxes.Add((min, min + new Vector2(60)));
            router.AddBox(min, min + new Vector2(60));
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 128; i++) {
            (Vector2 Min, Vector2 Max) a = boxes[i % 64], b = boxes[((i * 29) + 13) % 64];
            List<Vector2> route = router.Route(new(a.Max.X, a.Min.Y + 30), Right, new(b.Min.X + 30, b.Min.Y), Up);
            Check(route, boxes);
        }
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60), $"{watch.Elapsed}");
    }

    [Fact]
    public void Middle_IsOnTheLongestStretch() => Assert.Equal(new(60, 10), PixelRouter.Middle([new(0, 0), new(10, 0), new(10, 10), new(110, 10), new(110, 20)]));
}
