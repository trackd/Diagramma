using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

/// <summary>The C4 router's searches allocate nothing of their own: what a blocked route costs beyond a plain one is its own points.</summary>
[Collection(SerialAllocations.Name)]
public sealed class C4RouterAllocationTests {
    private const int Iterations = 32;

    // Two diagonal boxes, a narrow gap with an element in it, the lanes there taken: every elbow is tried and fails, and the
    // route goes through the channels. A third box beside the first is joined by a plain straight line.
    private static readonly C4Router.Box[] Boxes = [
        new(0, new(0, 0), new(100, 50), 0), new(1, new(120, 70), new(220, 120), 70), new(2, new(95, 52), new(108, 58), 52),
        new(3, new(0, 52), new(94, 66), 52), new(4, new(126, 44), new(220, 66), 44), new(5, new(-200, 0), new(-120, 50), 0),
    ];

    // One router per diagram routes all its relations, room for them reserved, so each test routes again and again on one
    // router: what its queue grows to is shared by the routes.
    [Fact]
    public void BlockedRoute_AllocatesLittleBeyondItsPoints() {
        Assert.True(Router(Boxes).Route(0, 1, 0).Points.Count > 3);
        Assert.Equal(2, Router(Boxes).Route(0, 5, 0).Points.Count);
        C4Router plainRouter = Router(Boxes), blockedRouter = Router(Boxes);
        long plain = Allocations.Measure(() => plainRouter.Route(0, 5, 0), iterations: Iterations);
        long blocked = Allocations.Measure(() => blockedRouter.Route(0, 1, 0), iterations: Iterations);
        // Per route: a few more points than the plain line's two.
        Assert.InRange((blocked - plain) / Iterations, 0, 128);
    }

    [Fact]
    public void DetouredRoute_AllocatesLittleBeyondItsPoints() {
        // An upright line past an element: the lanes round it on either side are tried.
        C4Router.Box[] boxes = [new(0, new(0, 0), new(100, 50), 0), new(1, new(0, 200), new(100, 250), 200), new(2, new(-20, 100), new(120, 150), 100), new(3, new(300, 0), new(400, 50), 0)];
        Assert.Equal(4, Router(boxes).Route(0, 1, 0).Points.Count);
        C4Router plainRouter = Router(boxes), detourRouter = Router(boxes);
        long plain = Allocations.Measure(() => plainRouter.Route(0, 3, 0), iterations: Iterations);
        long detoured = Allocations.Measure(() => detourRouter.Route(0, 1, 0), iterations: Iterations);
        Assert.InRange((detoured - plain) / Iterations, 0, 96);
    }

    private static C4Router Router(C4Router.Box[] boxes) {
        var router = new C4Router(boxes, stackalloc bool[boxes.Length], []);
        router.Reserve(1024);
        foreach (float x in (ReadOnlySpan<float>)[110, 103])
            router.Take([new(x, -100), new(x, 300)]);
        foreach (float y in (ReadOnlySpan<float>)[60, 67, 53])
            router.Take([new(-100, y), new(300, y)]);
        return router;
    }
}
