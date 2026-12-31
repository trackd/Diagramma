using System.Numerics;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>A drawn box that may be a cluster with a fill: what <see cref="PixelClusters.FillAt"/> reads.</summary>
internal interface IClusterBox {
    bool IsCluster { get; }
    int? Fill { get; }
    int Depth { get; }
}

/// <summary>Cluster fills shared by the graph drawings: what lies behind a point, and a label's backing.</summary>
internal static class PixelClusters {
    /// <summary>The fill of the innermost filled cluster at a point, else what is behind the drawing.</summary>
    internal static int FillAt<TBox>(Vector2 point, List<TBox> boxes, ReadOnlySpan<LayeredGraph.Item> items) where TBox : IClusterBox {
        int fill = PixelScene.Backdrop, deepest = -1;
        for (int i = 0; i < boxes.Count; i++) {
            LayeredGraph.Item item = items[i];
            Vector2 from = Vector2.Abs(point - item.Center);
            if (boxes[i] is { IsCluster: true, Fill: { } color, Depth: int depth } && depth > deepest && from.X * 2 <= item.Width && from.Y * 2 <= item.Height)
                (fill, deepest) = (color, depth);
        }
        return fill;
    }

    /// <summary>
    /// Whether nothing shows through a backing in this fill: a colour has its transparency above its RGB, and the page's own colour
    /// clears what is under it on a transparent page too.
    /// </summary>
    internal static bool Hides(int fill) => fill is PixelScene.Foreground or PixelScene.Backdrop or >= 0 and <= 0xffffff;

    /// <summary>What a group looks like under its title: its fill, or its mix with the page where the author's is translucent.</summary>
    internal static int? Ground(int? fill, in SceneStyle style, DiagramTheme? theme) =>
        fill is { } color && (style.FillOpacity ?? 255) * (style.Opacity ?? 255) is < 255 * 255 and int share
            ? ThemeVariables.Mix(color, (theme?.Background ?? 0xffffff).Rgb, share / (255.0 * 255)) : fill;

    /// <summary>
    /// The color of a text on an author's fill, as Mermaid 13's <c>ink</c>: the theme's where its node text reads on that fill,
    /// else black or white. An author's color stays.
    /// </summary>
    internal static SceneStyle Ink(in SceneStyle authored, DiagramTheme theme) =>
        !authored.Color.IsDefault || !PixelChart.Ground(authored.Fill, theme.Background.Rgb, out int ground) || PixelChart.ContrastRatio(theme.NodeText.Rgb, ground) >= 4.5
            ? authored : authored with { Color = TextColor.Of(PixelChart.ReadableContrast(ground)) };

    /// <summary>
    /// The <see cref="Ink"/> of a cluster's title. Without a fill of its own the title stands on the theme's
    /// cluster fill; where the author changed that and not the title's color, it is the text or the page, whichever reads.
    /// </summary>
    internal static SceneStyle TitleInk(in SceneStyle authored, DiagramTheme theme) {
        if (!authored.Color.IsDefault || !authored.Fill.IsDefault)
            return Ink(authored, theme);
        DiagramTheme defaults = theme.ModernDefaults;
        if (theme.ClusterFill == defaults.ClusterFill || theme.Title != defaults.Title && theme.Title != theme.Text)
            return authored;
        double title = PixelChart.ContrastRatio(theme.Title.Rgb, theme.ClusterFill.Rgb);
        return title >= 4.5 || title >= PixelChart.ContrastRatio(theme.Background.Rgb, theme.ClusterFill.Rgb) ? authored : authored with { Color = TextColor.Of(theme.Background) };
    }

    /// <summary>
    /// The text on a theme-filled ER row (diagram-er theme/table.ts <c>erRowOddTextColor</c>): the node text where it reads on the
    /// row, else the text color, else the page color where that reads better.
    /// </summary>
    internal static int RowInk(int row, DiagramTheme theme) {
        return Reads(Reads(theme.NodeText.Rgb, theme.Text.Rgb), theme.Background.Rgb);

        // Mermaid's contrast(row, a, b): a, unless it misses AA on the row and b reads better.
        int Reads(int a, int b) {
            double first = PixelChart.ContrastRatio(a, row);
            return first >= 4.5 || PixelChart.ContrastRatio(b, row) <= first ? a : b;
        }
    }

    /// <summary>Fills a label's backing: its size, <paramref name="padding"/> wider on each side and 2 shorter.</summary>
    internal static void Behind(PixelSceneBuilder scene, Vector2 center, Vector2 size, float padding, int rgb) {
        Vector2 half = (size / 2) + new Vector2(padding, -2);
        scene.FillRectangle(center - half, center + half, 0, rgb);
    }
}
