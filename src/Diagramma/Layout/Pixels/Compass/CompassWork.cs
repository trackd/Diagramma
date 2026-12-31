namespace Diagramma.Layout.Pixels.Compass;

/// <summary>
/// The search steps one render under <c>layout: compass</c> may take, shared by every arrangement it tries (a narrower one, one with
/// its titles at the bottom), as <see cref="LaneWork"/> has them for lanes. Past them an edge takes Mermaid's own route between
/// its two sides, whatever it crosses, and the drawing carries a <c>StraightRoutes</c> warning.
/// <see cref="SceneParser"/> starts a render's.
/// </summary>
internal static class CompassWork {
    [ThreadStatic]
    private static PixelRouter.SearchWork? t_work;

    /// <summary>The edges on a plain route in the arrangement drawn last.</summary>
    [ThreadStatic]
    internal static int t_straight;

    internal static PixelRouter.SearchWork Left => t_work ??= new();

    /// <summary>Starts a render and returns what to restore after.</summary>
    internal static (PixelRouter.SearchWork? Work, int Straight) Begin() {
        (PixelRouter.SearchWork? t_work, int t_straight) saved = (t_work, t_straight);
        (t_work, t_straight) = (null, 0);
        return saved;
    }

    /// <summary>Puts back the render that ran before (an embedding diagram's).</summary>
    internal static void End((PixelRouter.SearchWork? Work, int Straight) saved) => (t_work, t_straight) = saved;
}
