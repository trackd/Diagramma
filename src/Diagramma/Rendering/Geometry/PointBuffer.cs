using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Rendering.Geometry;

/// <summary>
/// A shape outline's worth of points as a fixed local. A method with a loop and a <c>stackalloc</c> cannot be quick-jitted
/// with on-stack replacement, so the runtime compiles it fully optimised on its first call, which costs milliseconds of a
/// cold start each; this buffer is an ordinary local and keeps such a method on the quick path.
/// </summary>
[InlineArray(PixelShapes.MaxPoints)]
internal struct PointBuffer {
    private Vector2 _first;
}
