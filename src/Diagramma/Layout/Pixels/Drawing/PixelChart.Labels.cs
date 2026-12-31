using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.Drawing;

internal sealed partial class PixelChart {
    // The runs of the labels that draw differently from their text, by the string that carries the text; null without any.
    private Dictionary<string, List<PixelTextLine>>? _runs;

    /// <summary>Has every text drawn or measured for <paramref name="text"/>, this very string, use <paramref name="runs"/>.</summary>
    internal void Style(string text, List<PixelTextLine> runs) => (_runs ??= new(ReferenceEqualityComparer.Instance))[text] = runs;

    /// <summary>Whether <paramref name="text"/> has runs of its own.</summary>
    internal bool IsStyled(string text) => _runs?.ContainsKey(text) == true;

    /// <summary><paramref name="prefix"/>, <paramref name="text"/> and <paramref name="suffix"/> as one label, which keeps the runs of <paramref name="text"/>.</summary>
    internal string Join(string prefix, string text, string suffix) {
        string joined = string.Concat(prefix, text, suffix);
        if (_runs?.TryGetValue(text, out List<PixelTextLine>? runs) != true)
            return joined;
        var lines = new List<PixelTextLine>(runs!);
        if (prefix.Length > 0)
            lines[0] = lines[0] with { Runs = [new(prefix), .. lines[0].Runs] };
        if (suffix.Length > 0)
            lines[^1] = lines[^1] with { Runs = [.. lines[^1].Runs, new(suffix)] };
        Style(joined, lines);
        return joined;
    }

    /// <summary>The width of a label drawn on one line.</summary>
    internal float Width(string text, in LabelFont font, bool bold = false) =>
        IsStyled(text) ? Wrap(text, font, float.PositiveInfinity, bold).Size.X : font.Measure(text, bold);

    /// <summary>Puts <paramref name="text"/> when it has runs or line breaks, its first line's middle where <see cref="Put(string, LabelFont, float, float, float, int, LabelDecoration, GeometryAnchor, float, byte?, float?, float)"/> puts a line's.</summary>
    private bool PutStyled(string text, in LabelFont font, float x, float y, int color, LabelDecoration decoration, GeometryAnchor anchor, float rotation, byte? alpha) {
        if (!IsStyled(text) && !text.Contains('\n'))
            return false;
        PixelText block = Wrap(text, font, float.PositiveInfinity, (decoration & LabelDecoration.Bold) != 0);
        int first = _labels.Count;
        Block(block, x, y - (font.LineHeight / 2), anchor, color, decoration, font.LineHeight, alpha, leftAligned: anchor == GeometryAnchor.Start, turned: rotation != 0);
        Turn(first, new(x, y), rotation);
        return true;
    }

    /// <summary>Puts <paramref name="text"/>, a label with runs, about <paramref name="center"/>, turned by <paramref name="degrees"/>.</summary>
    internal void BlockTurned(PixelText text, Vector2 center, int color, float degrees) {
        int first = _labels.Count;
        text.AppendStyledLabels(_labels, center, color, LabelDecoration.None);
        Turn(first, center, degrees);
    }

    /// <summary>Turns the labels put since <paramref name="first"/> by <paramref name="degrees"/> about <paramref name="about"/>.</summary>
    internal void Turn(int first, Vector2 about, float degrees) => Turn(CollectionsMarshal.AsSpan(_labels)[first..], about, degrees);

    internal static void Turn(Span<GeometryLabel> labels, Vector2 about, float degrees) {
        if (degrees == 0)
            return;
        (float sin, float cos) = Angle.SinCos(degrees * MathF.PI / 180);
        // A turned label is anchored at its middle, as its rotation is about its anchor.
        foreach (ref GeometryLabel label in labels) {
            Vector2 from = new Vector2(label.X + (label.Width / 2), label.Y) - about;
            label = label with {
                X = about.X + (from.X * cos) - (from.Y * sin),
                Y = about.Y + (from.X * sin) + (from.Y * cos),
                Anchor = GeometryAnchor.Middle,
                Rotation = degrees,
            };
        }
    }
}
