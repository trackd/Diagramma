using System.Numerics;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>A box of a graph drawing once it is placed: a cluster or not, how deep, and its outline.</summary>
internal interface IDrawnBox : IClusterBox {
    Vector2[] Outline { get; }
    /// <summary>The outline kept as its shape, which a hit area takes as it is; null where only <see cref="Outline"/> has it.</summary>
    ShapeOutline? LazyOutline => null;
}

/// <summary>Draws one box of a graph drawing: a cluster in the layers behind the edges, a node in front of them.</summary>
internal interface IBoxPainter {
    void PaintBox(PixelSceneBuilder scene, int index, Vector2 shift);
}

/// <summary>
/// The edge labels of a graph drawing: where each sits, for the scene's hit areas, and what routes keep clear of.
/// </summary>
internal readonly struct GraphLabels {
    internal readonly List<(int Part, Vector2 Center, Vector2 Size)> Areas;
    internal readonly List<GeometryLabel> Obstacles;

    public GraphLabels() {
        (Areas, Obstacles) = ([], []);
    }

    /// <summary>A label routes keep clear of: its text, framed to <paramref name="size"/>.</summary>
    internal void Obstacle(Vector2 center, Vector2 size, string whole) =>
        Obstacles.Add(new GeometryLabel {
            X = center.X,
            Y = center.Y,
            Anchor = GeometryAnchor.Middle,
            Width = size.X,
            FontSize = size.Y,
            LineHeight = size.Y,
            Value = whole,
            Color = default
        });

    internal void Area(int part, Vector2 center, Vector2 size) => Areas.Add((part, center, size));
}

/// <summary>
/// The passes the flowchart drawing and <see cref="PixelGraph"/> share: clusters outermost first, nodes over the edges,
/// the edge labels' hit areas, and Mermaid 13's framed edge label.
/// </summary>
internal static class GraphDrawing {
    /// <summary>
    /// Where the theme's drop shadow (<see cref="ThemeTokens.DropShadow"/>) falls from its shape: the offset of Mermaid 13's
    /// <c>drop-shadow(…)</c> filter, 4 px down and right, 1 px down in neo, 1 px right and 2 down in neo dark (specs/neo.ts,
    /// neo-dark.ts). PNG and text draw the shape there unblurred; SVG writes the filter itself.
    /// </summary>
    internal static Vector2 ShadowOffset(DiagramTheme? theme) =>
        theme?.Tokens.Family == ThemeFamily.Neo ? theme.IsDark == true ? new(1, 2) : new(0, 1) : new(4);

    /// <summary>
    /// The theme's drop shadow ink, the filter's colour: black at 0.06 (15 of 255), white on a dark theme; black at 0.25 in neo
    /// and #b9b9b9 at 0.2 in neo dark.
    /// </summary>
    internal static RgbaColor ShadowInk(DiagramTheme? theme) =>
        theme?.Tokens.Family == ThemeFamily.Neo ? theme.IsDark == true ? new(0xb9b9b9, 51) : new(0x000000, 64)
            : new(theme?.IsDark == true ? 0xffffff : 0x000000, 15);

    /// <summary>
    /// The theme's drop shadow under a shape: its outline moved by <see cref="ShadowOffset"/>, which SVG writes as Mermaid 13's
    /// <c>drop-shadow(…)</c> filter on the shape drawn next.
    /// </summary>
    internal static void DropShadow(PixelSceneBuilder scene, ReadOnlySpan<Vector2> outline, DiagramTheme? theme) =>
        scene.FillShadow(outline, ShadowOffset(theme), ShadowInk(theme));

    /// <summary>The theme's drop shadow under the rectangle drawn next.</summary>
    internal static void DropShadow(PixelSceneBuilder scene, Vector2 min, Vector2 max, float radius, DiagramTheme? theme) {
        Vector2 offset = ShadowOffset(theme);
        scene.FillShadowRectangle(min + offset, max + offset, radius, ShadowInk(theme));
    }

    /// <summary>The theme's drop shadow under a rectangle drawn next with no fill: its outline's alone.</summary>
    internal static void DropShadowOutline(PixelSceneBuilder scene, Vector2 min, Vector2 max, float width, DiagramTheme? theme) {
        Vector2 offset = ShadowOffset(theme);
        scene.StrokeShadowRectangle(min + offset, max + offset, ShadowInk(theme), width);
    }

    /// <summary>The theme's drop shadow under the shape drawn next, kept as that shape: no points are worked out for SVG.</summary>
    internal static void DropShadow(PixelSceneBuilder scene, ShapeKind kind, Vector2 center, Vector2 size, DiagramTheme? theme) =>
        scene.FillShadowShape(kind, center, size, null, ShadowOffset(theme), ShadowInk(theme));

    /// <summary>
    /// The theme's drop shadow under an outline drawn without a fill: the filter shadows its stroke alone (13.0.0's agentflow
    /// frames, fill none).
    /// </summary>
    internal static void StrokeShadow(PixelSceneBuilder scene, ReadOnlySpan<Vector2> outline, float width, DiagramTheme? theme) =>
        scene.StrokeShadow(outline, ShadowOffset(theme), ShadowInk(theme), width);

    /// <summary>
    /// The theme's drop shadow under a box's outline: one kept as its shape (<see cref="IDrawnBox.LazyOutline"/>) stays the shape,
    /// so a drawing that only writes SVG never works out its points.
    /// </summary>
    internal static void DropShadow<TBox>(PixelSceneBuilder scene, TBox box, DiagramTheme? theme) where TBox : IDrawnBox {
        if (box.LazyOutline is { } shape)
            scene.FillShadowShape(shape.Kind, shape.Center, shape.Size, shape.CornerRadius, ShadowOffset(theme), ShadowInk(theme));
        else
            DropShadow(scene, box.Outline, theme);
    }

    /// <summary>The theme's arrowhead size (Mermaid 13's arrowhead gap, length and width variables).</summary>
    internal static Vector3 Arrowhead(DiagramTheme theme) => new(theme.ArrowheadGap, theme.ArrowheadLength, theme.ArrowheadWidth);

    /// <summary>The room Mermaid 13 adds around an edge label's text, at <paramref name="scale"/> times its 16 pixel font.</summary>
    internal static Vector2 LabelFramePadding(float scale) => new Vector2(16, 8) * scale;

    /// <summary>Clusters by depth, outer clusters first whatever order they were first mentioned in; a box's part has its index.</summary>
    internal static void Clusters<TBox>(PixelSceneBuilder scene, List<TBox> boxes, int deepest, Vector2 shift, IBoxPainter painter) where TBox : IDrawnBox {
        for (int depth = 0; depth <= deepest; depth++) {
            for (int i = 0; i < boxes.Count; i++) {
                if (!boxes[i].IsCluster || boxes[i].Depth != depth)
                    continue;
                painter.PaintBox(scene, i, shift);
                Area(scene, i, boxes[i]);
            }
        }
    }

    /// <summary>The boxes that are not clusters, then the edge labels' areas; what follows is drawn over them.</summary>
    internal static void Nodes<TBox>(PixelSceneBuilder scene, List<TBox> boxes, Vector2 shift, IBoxPainter painter, GraphLabels labels) where TBox : IDrawnBox {
        for (int i = 0; i < boxes.Count; i++) {
            if (boxes[i].IsCluster)
                continue;
            painter.PaintBox(scene, i, shift);
            Area(scene, i, boxes[i]);
        }
        foreach ((int part, Vector2 center, Vector2 size) in labels.Areas)
            scene.Area(part, center - (size / 2), center + (size / 2));
        scene.MarkHere();
    }

    /// <summary>A box's hit area: its outline, kept as its shape where the box has it so.</summary>
    private static void Area<TBox>(PixelSceneBuilder scene, int part, TBox box) where TBox : IDrawnBox {
        if (box.LazyOutline is { } outline)
            scene.Area(part, outline);
        else
            scene.Area(part, box.Outline);
    }

    /// <summary>An edge label's text, in the edge's decoration and at its opacity.</summary>
    internal static void EdgeText(PixelSceneBuilder scene, PixelText? text, Vector2 center, int color, in SceneStyle style) {
        if (text is null)
            return;
        (int Commands, int Labels) start = scene.Recorded;
        text.Draw(scene, center, color, style.Decoration ?? LabelDecoration.None);
        scene.Fade(start, style, line: true);
    }

    /// <summary>Mermaid 13's edge label backing: a rounded rectangle <see cref="LabelFramePadding"/> larger than the text.</summary>
    internal static void LabelFrame(PixelSceneBuilder scene, Vector2 center, Vector2 textSize, float scale, int fill, int stroke, float pixels) {
        Vector2 half = (textSize + LabelFramePadding(scale)) / 2;
        scene.FillRectangle(center - half, center + half, 6 * scale, fill);
        scene.StrokeRectangle(center - half, center + half, 6 * scale, stroke, pixels * PixelScene.LinePixel);
    }
}
