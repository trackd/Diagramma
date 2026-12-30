using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Routing;

public sealed class PixelRouterStraightTests {
    [Fact]
    public void DirectCandidates_DoNotCutThroughObstaclesOrForeignGroups() {
        var router = new PixelRouter();
        router.AddBox(new(40, 15), new(60, 35));
        Assert.Null(router.Straight(new(10, 5), new(90, 45), (new(-10, -10), new(10, 10)), (new(90, 40), new(110, 60))));
        router = new PixelRouter();
        router.AddArea(new(40, 15), new(60, 35));
        Assert.Null(router.Straight(new(10, 5), new(90, 45), (new(-10, -10), new(10, 10)), (new(90, 40), new(110, 60))));
    }
    [Fact]
    public void BlockConnections_UseClearStraightSegments() {
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("block-beta\ncolumns 2\nA B\nspace C\nA --> C"));
        var area = Assert.Single(scene.PartAreas.ToArray().Where(area => area.Line));
        var points = area.Points!;
        Vector2 delta = points[^1] - points[0];
        foreach (Vector2 point in points) {
            Vector2 relative = point - points[0];
            Assert.InRange(MathF.Abs((delta.X * relative.Y) - (delta.Y * relative.X)), 0, 0.01f);
        }
    }
    [Fact]
    public void ShortClearConnection_DoesNotNeedApproachDetours() {
        var router = new PixelRouter();
        Assert.True(router.TryRoute(Vector2.Zero, Vector2.UnitX, new(12, 0), -Vector2.UnitX, 10, out var route));
        Assert.Equal(new[] { Vector2.Zero, new Vector2(12, 0) }, route);
    }
}
