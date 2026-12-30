using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Layout.Pixels.Routing;

/// <summary>Mermaid 13.0.0's plain-number parts of layered routing (core/src/layout/layered/layered.ts, shared/src/shapes).</summary>
public sealed class OrthogonalRoutesTests {
    /// <summary>
    /// The part of a side edge ends spread along, down and across, of a shape 144 wide and 84 high (`shapeSpan`). A shape missing
    /// here takes the whole side but its corners, so its ends lie further apart than 13.0.0's.
    /// </summary>
    [Theory]
    [InlineData((int)ShapeKind.Rectangle, 120, 60)]
    [InlineData((int)ShapeKind.Stadium, 60, 50.4f)]
    [InlineData((int)ShapeKind.Circle, 86.4f, 50.4f)]
    [InlineData((int)ShapeKind.Decision, 86.4f, 50.4f)]
    [InlineData((int)ShapeKind.InitialState, 86.4f, 50.4f)]
    [InlineData((int)ShapeKind.ForkState, 136, 76)]
    [InlineData((int)ShapeKind.Cylinder, 86.4f, 48)]
    [InlineData((int)PixelShapes.Mermaid13Cylinder, 86.4f, 48)]
    [InlineData((int)PixelShapes.Mermaid13LinedCylinder, 86.4f, 40)]
    [InlineData((int)PixelShapes.HorizontalCylinder, 120, 50.4f)]
    [InlineData((int)PixelShapes.Mermaid13Hexagon, 90, 42)]
    [InlineData((int)PixelShapes.Mermaid13LeanRight, 78, 60)]
    [InlineData((int)PixelShapes.Mermaid13LeanLeft, 78, 60)]
    [InlineData((int)PixelShapes.Mermaid13Trapezoid, 78, 60)]
    [InlineData((int)PixelShapes.Mermaid13TrapezoidAlternate, 78, 60)]
    [InlineData((int)PixelShapes.Bucket, 92, 60)]
    [InlineData((int)PixelShapes.StackedRectangle, 110, 50)]
    [InlineData((int)PixelShapes.StackedDocument, 100, 40)]
    [InlineData((int)PixelShapes.Mermaid13Bang, 86.4f, 50.4f)]
    [InlineData((int)PixelShapes.Cloud, 86.4f, 50.4f)]
    [InlineData((int)PixelShapes.Hourglass, 136, 76)]
    [InlineData((int)PixelShapes.Anchor, 0, 0)]
    public void Mermaid13_EndsSpreadAlongTheShapesOwnPartOfASide(int shape, float down, float across) {
        Vector2 spans = OrthogonalRoutes.SideSpans((ShapeKind)shape, 144, 84);
        Assert.Equal(down, spans.X, 0.01f);
        Assert.Equal(across, spans.Y, 0.01f);
    }

    /// <summary>A person 80 wide and 98 high: a head of 18.4 above the body.</summary>
    [Fact]
    public void Mermaid13_EndsOnAPerson_KeepToItsHeadAndBody() {
        Vector2 spans = OrthogonalRoutes.SideSpans(PixelShapes.Person, 80, 98);
        Assert.Equal(22.08f, spans.X, 0.01f);
        Assert.Equal(22.336f, spans.Y, 0.01f);
    }

    /// <summary>`choose`: the end with fewer beside it, then the nearer, then the other one, then as near as there is room.</summary>
    [Theory]
    [InlineData(0, 10, 1, -5, 2, -20, 20, 10)]
    [InlineData(0, 10, 2, -5, 2, -20, 20, -5)]
    [InlineData(0, 30, 1, -5, 2, -20, 20, -5)]
    [InlineData(0, 30, 1, -25, 2, -20, 20, 20)]
    public void Mermaid13_ALabel_LinesUpWithAnEndOfItsEdge(float at, float up, int upBeside, float down, int downBeside, float low, float high, float line) =>
        Assert.Equal(line, OrthogonalRoutes.LineUp(at, (up, upBeside), (down, downBeside), low, high), 0.001f);

    /// <summary>Where the room ends right at the line, rounding must not send the edge to its other end or bend it twice.</summary>
    [Fact]
    public void AnEndRightAtTheEdgeOfTheRoom_IsInIt() {
        Assert.Equal(126.6f, OrthogonalRoutes.LineUp(126.6f, (126.6f, 1), (75, 0), 83.5f, 126.59999f));
        Assert.Equal(-196.5f, OrthogonalRoutes.LineUp(-196.5f, (-376.7f, 5), (-196.5f, 3), -196.49998f, -196.50002f), 0.001f);
    }

    /// <summary>
    /// One piece reaches the rank below 0.7 px beside where the other leaves the one above (er 307 of the generated graphs): on the
    /// lower track first they would run on one line between their tracks, as in Mermaid 13.
    /// </summary>
    [Theory]
    [InlineData(407.1f, 321.7f, 268.6f, 407.8f)]
    [InlineData(-407.1f, -321.7f, -268.6f, -407.8f)]
    public void PiecesThatMeetSideOnSide_TakeTheTracksThatPartThem(float from, float to, float otherFrom, float otherTo) {
        Span<int> track = stackalloc int[2];
        Assert.Equal(2, OrthogonalRoutes.Tracks([from, otherFrom], [to, otherTo], track));
        Assert.Equal([0, 1], track.ToArray());
    }
}
