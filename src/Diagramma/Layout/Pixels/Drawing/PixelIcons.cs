using System.Numerics;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>Single-glyph icon layout; names and glyph strings stay owned by the source or host.</summary>
internal static class PixelIcons {
    internal static bool Resolve(MermaidDocument document, SourceSpan span, IDiagramIconResolver? resolver, out DiagramIcon icon) => Resolve(document.Text(span), span, resolver, out icon);

    internal static bool Resolve(ReadOnlySpan<char> reference, SourceSpan span, IDiagramIconResolver? resolver, out DiagramIcon icon) {
        if (resolver is not null && resolver.TryResolve(reference, span, out icon) && Supported(icon))
            return true;
        ReadOnlySpan<char> name = reference.Trim();
        int start = name.Length;
        while (start > 0 && !char.IsWhiteSpace(name[start - 1]))
            start--;
        string? glyph = name[start..] switch {
            "fa-star" => "*",
            "fa-times" or "fa-xmark" => "×",
            "fa-warning" or "fa-triangle-exclamation" => "!",
            _ => Icons.Find(name[start..]),
        };
        icon = new() { Glyph = glyph! };
        return glyph is not null && Supported(icon);
    }

    private static bool Supported(DiagramIcon icon) {
        if (string.IsNullOrEmpty(icon.Glyph) || !Rune.TryGetRuneAt(icon.Glyph, 0, out Rune rune)
            || rune.Utf16SequenceLength != icon.Glyph.Length || Rune.IsControl(rune) || Rune.IsWhiteSpace(rune)) {
            return false;
        }

        return icon.Face is { } face ? !string.IsNullOrWhiteSpace(face.Family)
            : rune.IsBmp && OutlineFont.Sans.Find((char)rune.Value) >= 0;
    }

    internal static LabelFont Font(LabelFont label, ILabelFontFace? face) => new() { Size = MathF.Min(256, label.Size * 1.5f), Face = face };

    internal static Vector2 Size(string? glyph, ILabelFontFace? face, LabelFont label) {
        if (glyph is null)
            return default;
        LabelFont font = Font(label, face);
        return new(font.Measure(glyph), font.Size);
    }

    internal static Vector2 AddRoom(Vector2 text, string? glyph, ILabelFontFace? face, LabelFont label) {
        if (glyph is null)
            return text;
        Vector2 icon = Size(glyph, face, label);
        return new(MathF.Max(text.X, icon.X), text.Y + icon.Y + (label.Size / 4));
    }

    // Mermaid 13's mindmap icon slot (diagram-mindmap layout/metrics.ts `icon`): a 50 px square beside the label, the
    // frame at least 60 px tall, and the 40 px glyph square that a reference shown as written is fitted to.
    internal const float TextSlot = 50, TextMinHeight = 60, TextGlyph = 40;

    /// <summary>
    /// The reference as written, in the label font made smaller where it would not fit the glyph square
    /// (diagram-mindmap layout/prepare.ts `iconText`).
    /// </summary>
    internal static PixelText Text(ReadOnlyMemory<char> reference, LabelFont font) {
        var text = new PixelText(reference, font, float.PositiveInfinity, false);
        float fit = MathF.Min(1, MathF.Min(TextGlyph / MathF.Max(text.Size.X, 1), TextGlyph / MathF.Max(text.Size.Y, 1)));
        return fit >= 1 ? text : new PixelText(reference, font with { Size = font.Size * fit }, float.PositiveInfinity, false);
    }

    /// <summary>A circle has its icon slot above the label.</summary>
    internal static bool Round(ShapeKind shape) =>
        shape is ShapeKind.Circle or ShapeKind.DoubleCircle or PixelShapes.MindmapCircle or PixelShapes.MindmapClassicCircle;

    /// <summary>A frame with the slot for a reference shown as written: above the label in a circle, else left of it (`frameOf`).</summary>
    internal static Vector2 AddTextSlot(Vector2 frame, bool circle) =>
        circle ? frame + new Vector2(TextSlot) : new(frame.X + TextSlot, MathF.Max(frame.Y, TextMinHeight));

    /// <summary>The same for the frame of a cloud or a bang, whose arcs grow with it.</summary>
    internal static Vector3 AddTextSlot(Vector3 frame) => new(AddTextSlot(new Vector2(frame.X, frame.Y), circle: false), frame.Z + TextSlot);

    /// <summary>Draws a reference shown as written and returns where the label goes, both centred together in the frame.</summary>
    internal static Vector2 DrawText(PixelSceneBuilder scene, PixelText text, Vector2 label, Vector2 labelCenter, bool circle, int color) {
        Vector2 at = circle ? new(labelCenter.X, labelCenter.Y - (label.Y / 2)) : new(labelCenter.X - (label.X / 2), labelCenter.Y);
        text.Draw(scene, at, color, LabelDecoration.None);
        return labelCenter + (circle ? new Vector2(0, TextSlot / 2) : new Vector2(TextSlot / 2, 0));
    }

    /// <summary>
    /// Mermaid's square for an icon nothing is drawn for, #087ebf with a white <c>?</c> in every theme (shared
    /// svg/unknown-icon.ts): the mark is 67.75 px in the 80 px square, its baseline at 64.67.
    /// </summary>
    internal static void Unknown(PixelChart chart, Vector2 corner, float size) {
        chart.Fill(corner.X, corner.Y, size, size, 0x087ebf);
        LabelFont mark = chart.Font with { Size = size * 67.75f / 80, Face = null };
        chart.Put("?", mark, corner.X + (size / 2), corner.Y + (size / 2), mark.Measure("?"), 0xffffff, anchor: GeometryAnchor.Middle);
    }

    internal static void Draw(PixelSceneBuilder scene, string glyph, ILabelFontFace? face, LabelFont label, Vector2 center, int color) {
        LabelFont font = Font(label, face);
        Draw(scene, glyph, font, center, color, font.Measure(glyph));
    }

    internal static void Draw(PixelSceneBuilder scene, string glyph, LabelFont font, Vector2 center, int color, float width, byte? alpha = null) {
        scene.Label(new GeometryLabel {
            X = center.X,
            Y = center.Y,
            Anchor = GeometryAnchor.Middle,
            Width = width,
            FontSize = font.Size,
            LineHeight = font.Size,
            FontFamily = font.Family,
            FontFace = font.Face,
            Value = glyph,
            Color = new(color, alpha ?? 255),
        });
    }
}
