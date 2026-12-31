using System.Numerics;

namespace Diagramma.Tests.Layout.Pixels.Routing;

public sealed class PixelRouterPointPortTests {
    public static TheoryData<char, char> PortPairs() {
        var result = new TheoryData<char, char>();
        foreach (char from in "LRTB") {
            foreach (char to in "LRTB")
                result.Add(from, to);
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(PortPairs))]
    public void PointEndpoints_KeepBothDeclaredDirectionsWithoutAReversal(char from, char to) {
        var router = new PixelRouter();
        Vector2 start = new(0, 0), end = new(100, 70);
        Assert.True(router.TryRoute(start, Way(from), end, Way(to), 10, out List<Vector2>? route));
        Assert.Equal(start, route[0]);
        Assert.Equal(end, route[^1]);
        Assert.Equal(Way(from), Vector2.Normalize(route[1] - route[0]));
        Assert.Equal(Way(to), Vector2.Normalize(route[^2] - route[^1]));
        for (int i = 2; i < route.Count; i++)
            Assert.True(Vector2.Dot(route[i - 1] - route[i - 2], route[i] - route[i - 1]) >= 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CollinearPointApproach_DoesNotEraseItsRequiredDetour(bool reverse) {
        var router = new PixelRouter();
        router.AddBox(new(80, -20), new(120, 20));
        Vector2 start = new(80, 0), end = new(0, 0);
        if (reverse)
            (start, end) = (end, start);
        Assert.True(router.TryRoute(start, -Vector2.UnitX, end, -Vector2.UnitX, 10, out List<Vector2>? route));
        Assert.Equal(-Vector2.UnitX, Vector2.Normalize(route[1] - route[0]));
        Assert.Equal(-Vector2.UnitX, Vector2.Normalize(route[^2] - route[^1]));
        Assert.True(route.Count >= 4);
    }

    [Fact]
    public void ShortFacingPoints_DoNotCrossAnObstacleWhenStubsOverlap() {
        var router = new PixelRouter();
        router.AddBox(new(5, -2), new(7, 2));
        if (router.TryRoute(Vector2.Zero, Vector2.UnitX, new(12, 0), -Vector2.UnitX, 10, out List<Vector2>? route)) {
            for (int i = 1; i < route.Count; i++)
                Assert.False(PixelRoutes.Crosses(route[i - 1], route[i], new(5, -2), new(7, 2)));
        }
    }

    private static Vector2 Way(char port) => port switch { 'L' => new(-1, 0), 'R' => new(1, 0), 'T' => new(0, -1), _ => new(0, 1) };
}
