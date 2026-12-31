using System.Numerics;

namespace Diagramma.Tests.Layout.Pixels.Routing;

public sealed class PixelRouterReuseTests {
    [Fact]
    public void FailedClearanceSearch_DoesNotPoisonTheFollowingRetry() {
        var router = new PixelRouter();
        router.AddBox(new(0, 0), new(80, 40));
        router.AddBox(new(0, 80), new(80, 120));
        router.AddBox(new(0, 200), new(80, 240));
        router.AddBox(new(20, 132), new(60, 188));
        for (int attempt = 0; attempt < 4; attempt++) {
            Assert.False(router.TryRoute(new(40, 40), Vector2.UnitY, new(40, 200), -Vector2.UnitY, 10, out _));
            Assert.True(router.TryRoute(new(40, 40), Vector2.UnitY, new(40, 200), -Vector2.UnitY, 4, out List<Vector2>? route));
            Assert.Equal(Vector2.UnitY, Vector2.Normalize(route[1] - route[0]));
            Assert.Equal(-Vector2.UnitY, Vector2.Normalize(route[^2] - route[^1]));
            for (int i = 1; i < route.Count; i++) {
                Assert.False(PixelRoutes.Crosses(route[i - 1], route[i], new(0, 80), new(80, 120)));
                Assert.False(PixelRoutes.Crosses(route[i - 1], route[i], new(20, 132), new(60, 188)));
            }
        }
    }

    [Fact]
    public void ShortcutsAndBoundsFailures_DoNotLeaveOldSearchStatesInTheQueue() {
        var router = new PixelRouter();
        router.AddBox(new(40, 20), new(60, 50));
        foreach (char from in "LRTB") {
            foreach (char to in "LRTB") {
                Assert.True(router.TryRoute(Vector2.Zero, Vector2.UnitX, new(12, 0), -Vector2.UnitX, 10, out List<Vector2>? shortRoute));
                Assert.Equal(new[] { Vector2.Zero, new Vector2(12, 0) }, shortRoute);
                Assert.False(router.TryRoute(Vector2.Zero, Vector2.UnitX, new(100, 70), -Vector2.UnitX, 10, out _, (new(-20), new(40))));
                Assert.True(router.TryRoute(Vector2.Zero, Way(from), new(100, 70), Way(to), 10, out List<Vector2>? route));
                Assert.Equal(Way(from), Vector2.Normalize(route[1] - route[0]));
                Assert.Equal(Way(to), Vector2.Normalize(route[^2] - route[^1]));
                for (int i = 1; i < route.Count; i++)
                    Assert.False(PixelRoutes.Crosses(route[i - 1], route[i], new(40, 20), new(60, 50)));
            }
        }

        static Vector2 Way(char port) {
            return port switch { 'L' => new(-1, 0), 'R' => new(1, 0), 'T' => new(0, -1), _ => new(0, 1) };
        }
    }
}
