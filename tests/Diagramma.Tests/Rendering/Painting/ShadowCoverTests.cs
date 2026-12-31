using System.Numerics;

namespace Diagramma.Tests.Rendering.Painting;

/// <summary>A shadow leaves out the pixels that the box over it paints anyway, and no others.</summary>
public sealed class ShadowCoverTests {
    private static Vector2[] Rounded(Vector2 min, Vector2 max, float radius) {
        var points = new List<Vector2>();
        ReadOnlySpan<Vector2> centers = [new(max.X - radius, min.Y + radius), new(max.X - radius, max.Y - radius), new(min.X + radius, max.Y - radius), new(min.X + radius, min.Y + radius)];
        for (int corner = 0; corner < 4; corner++) {
            for (int step = 0; step <= 6; step++) {
                (float sin, float cos) = MathF.SinCos(((corner - 1) * MathF.PI / 2) + (step * MathF.PI / 12));
                // The ends of a turn lie on the sides to the bit, as those of a drawn box do.
                points.Add(step is 0 or 6 ? centers[corner] + (new Vector2(MathF.Round(cos), MathF.Round(sin)) * radius) : centers[corner] + (new Vector2(cos, sin) * radius));
            }
        }

        return [.. points];
    }

    private static readonly Vector2[] s_notched = [new(10.3f, 8.6f), new(90.3f, 8.6f), new(90.3f, 40), new(50, 52), new(90.3f, 64), new(90.3f, 100), new(10.3f, 100)];
    private static readonly Vector2[] s_slotted = [new(10, 10), new(90, 10), new(90, 100), new(60, 100), new(60, 30), new(40, 30), new(40, 100), new(10, 100)];
    private static readonly Vector2[] s_leaning = [new(30, 10), new(100, 10), new(80, 90), new(10, 90)];

    private static Vector2[] Shape(int which) => which switch {
        0 => [new(10.3f, 8.6f), new(90.7f, 8.6f), new(90.7f, 100.2f), new(10.3f, 100.2f)],
        1 => Rounded(new(10.3f, 8.6f), new(90.7f, 100.2f), 9),
        2 => Rounded(new(10, 8), new(60, 58), 25),
        3 => s_notched,
        4 => s_slotted,
        _ => s_leaning,
    };

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void APictureIsTheSame_AsWithTheWholeShadow(int which) {
        Vector2[] shape = Shape(which);
        var offset = new Vector2(4, 4.5f);
        foreach (RgbaColor fill in (RgbaColor[])[new(0xfff7dd), new(0xfff7dd, 254), new(0xfff7dd, 90), new(PixelScene.Foreground), new(0x40fff7dd)]) {
            foreach (RgbaColor ink in (RgbaColor[])[new(0x000000, 15), new(0xffffff, 64)]) {
                foreach (int? background in (int?[])[null, 0x305070]) {
                    foreach (int scale in (int[])[1, 2, 3]) {
                        var options = new RasterOptions { Background = background, Scale = scale };
                        Assert.Equal(Draw(true), Draw(false));

                        byte[] Draw(bool shadow) {
                            var scene = new PixelSceneBuilder();
                            scene.FillPolygon([new(0, 0), new(70, 20), new(50, 70)], new RgbaColor(0x336699, 200));
                            if (shadow)
                                scene.FillShadow(shape, offset, ink);
                            else
                                scene.FillPolygon([.. shape.Select(point => point + offset)], ink);
                            scene.FillPolygon(shape, fill);
                            // What comes later is blended whole again.
                            scene.FillPolygon([new(5, 5), new(110, 30), new(60, 110)], new RgbaColor(0x993366, 60));
                            var target = new RgbaRaster();
                            scene.Build(120, 120).Rasterize(target, options);
                            return target.Pixels.ToArray();
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void OnlyTheRowsBetweenTwoUprightSides_AreCovered() {
        Assert.Equal((12, 10, 89, 99), Covered(0));
        Assert.Equal((12, 19, 89, 90), Covered(1));
        Assert.Null(Covered(2));
        // Below the notch the shape is whole again.
        Assert.Equal((12, 65, 89, 99), Covered(3));
        Assert.Null(Covered(4));
        Assert.Null(Covered(5));

        static (int, int, int, int)? Covered(int which) {
            var scene = new PixelSceneBuilder();
            scene.FillPolygon(Shape(which), 0xffffff);
            return scene.Build(120, 120).Covered(0, 1, -1);
        }
    }

    /// <summary>
    /// A style read after the box is recorded: a translucent box covers none of its shadow, and one rounded by <c>rx</c> casts a shadow as
    /// round as itself (its square corners stood out past it), of which only what is between the corners is left out.
    /// </summary>
    [Theory]
    [InlineData("fill-opacity:0.4", 0f, 0f, 102, 6)]
    [InlineData("opacity:0.4", 0f, 0f, 102, 6)]
    [InlineData("rx:14", 14f, 14f, 255, 15)]
    [InlineData("rx:14,ry:6", 14f, 6f, 255, 15)]
    [InlineData("rx:14,fill-opacity:0.4", 14f, 14f, 102, 6)]
    public void AStyledBox_HasTheShadowOfItsOwnShape(string css, float across, float down, int alpha, int shade) {
        Assert.True(StyleDirectives.StyleRegistry.Css(css, out SceneStyle style));
        Vector2 min = new(10, 10), max = new(90, 70), offset = new(4, 4);
        for (int kind = 0; kind < 3; kind++) {
            PixelScene styled = Scene(kind, style), square = Scene(kind, default);
            byte[] pixels = Pixels(styled), whole = Pixels(square);
            // A shadow's far corner, 1 px inside its square, is there only where the box is square.
            Assert.NotEqual(0, At(whole, 92, 72));
            Assert.Equal(across == 0, At(pixels, 92, 72) != 0);
            // The same picture as with the shadow drawn whole, by hand, in the box's shape.
            var hand = new PixelSceneBuilder();
            if (style.Opacity is null)
                Box(hand, min + offset, max + offset, new(0, (byte)shade));
            else // Faded with its box as one, the shadow is only beside it.
                hand.FillPolygon([new(max.X, min.Y + 4), new(max.X + 4, min.Y + 4), max + offset, new(min.X + 4, max.Y + 4), new(min.X + 4, max.Y), max], new RgbaColor(0, (byte)shade));
            Box(hand, min, max, new(0xfff7dd, (byte)alpha));
            Assert.Equal(Pixels(hand.Build(120, 100)), pixels);
        }

        PixelScene Scene(int kind, SceneStyle look) {
            var scene = new PixelSceneBuilder();
            (int Commands, int Labels) start = scene.Recorded;
            if (kind == 0)
                scene.FillShadowShape(ShapeKind.Rectangle, (min + max) / 2, max - min, null, offset, new(0, 15));
            else if (kind == 1)
                scene.FillShadow([min, new(max.X, min.Y), max, new(min.X, max.Y)], offset, new(0, 15));
            else
                scene.FillShadowRectangle(min + offset, max + offset, 0, new(0, 15));
            scene.FillRectangle(min, max, 0, 0xfff7dd);
            scene.Fade(start, look);
            return scene.Build(120, 100);
        }

        void Box(PixelSceneBuilder scene, Vector2 low, Vector2 high, RgbaColor ink) {
            (int Commands, int Labels) start = scene.Recorded;
            scene.FillRectangle(low, high, 0, ink);
            if (across > 0)
                scene.Fade(start, new SceneStyle { More = new() { RadiusX = across, RadiusY = down } });
        }

        static byte[] Pixels(PixelScene scene) {
            var target = new RgbaRaster();
            scene.Rasterize(target);
            return target.Pixels.ToArray();
        }

        static byte At(byte[] pixels, int x, int y) {
            return pixels[(((y * 120) + x) * 4) + 3];
        }
    }

    [Fact]
    public void ARectangle_IsCoveredBetweenItsCorners_ButNotOneThatErases() {
        var scene = new PixelSceneBuilder();
        scene.FillRectangle(new(10, 10), new(60, 60), 5, 0xffffff);
        scene.FillRectangle(new(10, 10), new(60, 60), 5, PixelScene.Backdrop);
        PixelScene built = scene.Build(120, 120);
        Assert.Equal((21, 31, 119, 109), built.Covered(0, 2, -1));
        Assert.Null(built.Covered(1, 2, -1));
        Assert.NotNull(built.Covered(1, 2, 0xffffff));
    }
}
