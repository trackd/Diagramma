using System.Numerics;

namespace Diagramma.Layout.Pixels.Drawing;

internal sealed partial class PixelGraph {
    /// <summary>
    /// A use case diagram's JSON table (diagram-usecase layout/prepare.ts jsonView, render/nodes.ts drawJson): the title row, then
    /// a key and a value cell a row, every cell outlined, its text centred with 8 px each side and 4 above and below.
    /// </summary>
    internal sealed class JsonTable {
        internal required (PixelText Key, PixelText Value, float Height)[] Rows;
        internal float TitleHeight, KeyWidth;
    }

    private const float JsonPadX = 8, JsonPadY = 4, JsonBorder = 1, JsonWrap = 200;

    private void AddJsonTable(Box box, List<string[]> rows, float minimumWidth) {
        var table = new JsonTable { Rows = new (PixelText, PixelText, float)[rows.Count], TitleHeight = box.Text.Size.Y + (JsonPadY * 2) };
        bool bold = ((box.Style.Decoration ?? LabelDecoration.None) & LabelDecoration.Bold) != 0;
        LabelFont font = RowFont(box);
        float keys = 0, values = 0, height = table.TitleHeight;
        for (int i = 0; i < rows.Count; i++) {
            string[] row = rows[i];
            var key = new PixelText(row.Length > 0 ? row[0].AsMemory() : default, font, JsonWrap, bold, literal: true);
            var value = new PixelText(row.Length > 1 ? row[1].AsMemory() : default, font, JsonWrap, bold, literal: true);
            float rowHeight = MathF.Max(key.Size.Y, value.Size.Y) + (JsonPadY * 2);
            table.Rows[i] = (key, value, rowHeight);
            keys = MathF.Max(keys, key.Size.X);
            values = MathF.Max(values, value.Size.X);
            height += rowHeight;
        }
        table.KeyWidth = keys + (JsonPadX * 2);
        float inner = MathF.Max(MathF.Max(box.Text.Size.X, minimumWidth) + (JsonPadX * 2), rows.Count == 0 ? 0 : table.KeyWidth + values + (JsonPadX * 2));
        box.Json = table;
        AddBox(box, new Vector2(inner, height) + new Vector2(JsonBorder * 2));
    }

    private static void DrawJsonCells(PixelSceneBuilder scene, Box box, JsonTable table, Vector2 min, Vector2 max, float width) {
        if (box.Fill is { } fill)
            scene.FillRectangle(min, max, 0, fill);
        scene.StrokeRectangle(min, max, 0, box.Stroke, width, box.Style.StrokeDash);
        (float left, float right) = (min.X + JsonBorder, max.X - JsonBorder);
        float top = min.Y + JsonBorder, divider = left + table.KeyWidth;
        scene.StrokeRectangle(new(left, top), new(right, top + table.TitleHeight), 0, box.Stroke, width, box.Style.StrokeDash);
        top += table.TitleHeight;
        foreach ((_, _, float height) in table.Rows) {
            scene.StrokeRectangle(new(left, top), new(divider, top + height), 0, box.Stroke, width, box.Style.StrokeDash);
            scene.StrokeRectangle(new(divider, top), new(right, top + height), 0, box.Stroke, width, box.Style.StrokeDash);
            top += height;
        }
    }

    private static void DrawJsonText(PixelSceneBuilder scene, Box box, JsonTable table, Vector2 min, float width, LabelDecoration decoration) {
        float left = min.X + JsonBorder, top = min.Y + JsonBorder, right = min.X + width - JsonBorder, divider = left + table.KeyWidth;
        box.Text.Draw(scene, box.LabelCenter, box.Color, decoration);
        top += table.TitleHeight;
        foreach ((PixelText key, PixelText value, float height) in table.Rows) {
            if (key.Size.X > 0) // the second value of a list has no key
                key.Draw(scene, new((left + divider) / 2, top + (height / 2)), box.Color, decoration);
            if (value.Size.X > 0)
                value.Draw(scene, new((divider + right) / 2, top + (height / 2)), box.Color, decoration);
            top += height;
        }
    }
}
