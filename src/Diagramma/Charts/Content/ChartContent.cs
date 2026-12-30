using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Charts.Content;

/// <summary>
/// What a chart shows instead of series: a hierarchy (<see cref="TreeContent"/>), flows (<see cref="FlowContent"/>), a
/// schedule (<see cref="ScheduleContent"/>), a quadrant (<see cref="QuadrantContent"/>) or a graph (<see cref="GraphContent"/>).
/// </summary>
internal abstract class ChartContent {
    private protected ChartContent() {
    }

    /// <summary>Draws at the options' size, or its own.</summary>
    internal abstract void Draw(ContentCanvas canvas);
}

/// <summary>A place in a drawing that is something: a rectangle, or the polygon in it.</summary>
internal readonly record struct ChartShape(Vector2 Min, Vector2 Max, Vector2[]? Outline, int Series, int Index, double Value) {
    internal bool Contains(Vector2 point) {
        if (Vector2.Clamp(point, Min, Max) != point)
            return false;
        if (Outline is null)
            return true;
        bool inside = false;
        Vector2 b = Outline[^1];
        foreach (Vector2 a in Outline) {
            if (a.Y > point.Y != b.Y > point.Y && point.X < ((b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y)) + a.X)
                inside = !inside;
            b = a;
        }
        return inside;
    }
}

/// <summary>What content draws on: the canvas, and the shapes hovering finds.</summary>
internal sealed class ContentCanvas(PixelChart chart, ChartSettings options, string? title, List<ChartShape> shapes) {
    internal PixelChart Chart { get; } = chart;
    /// <summary>The chart's own title, if any.</summary>
    internal string? Title => title;
    /// <summary>The title's styled runs, if any.</summary>
    internal IReadOnlyList<PixelTextLine>? TitleRuns { get; init; }
    internal float Margin => Chart.Margin;
    /// <summary>The names of what the shapes are, by series and index.</summary>
    internal Func<int, int, string> Name { get; set; } = static (_, _) => string.Empty;
    internal bool HasWidth => options.Width > 0;
    internal bool HasHeight => options.Height > 0;
    internal float Width => options.Width;
    internal float Height => options.Height;

    /// <summary>How many names, and how many values beside names that are drawn, the content had no room for.</summary>
    internal int OmittedNames { get; set; }
    internal int OmittedValues { get; set; }
    /// <summary>The height kept free at the bottom to say so, or 0.</summary>
    internal float Foot { get; init; }

    /// <summary>Whether the content should be drawn again with a <see cref="Foot"/>; a drawing of a few lines is all content.</summary>
    internal bool NeedsFoot => Foot == 0 && OmittedNames + OmittedValues > 0 && (!HasHeight || options.Height >= Chart.Line * 6);

    /// <summary>Writes the title, where there is room for one, and returns where the content starts.</summary>
    internal float Begin(float needs, LabelFont? font = null, bool bold = true, int? color = null, float? padding = null, float wrapWidth = float.PositiveInfinity) {
        float top = Chart.Begin(title, font, bold, color: color, padding: padding, wrapWidth: wrapWidth, runs: TitleRuns);
        return HasHeight && options.Height - top - Margin < needs ? Chart.Begin(null) : top;
    }

    /// <summary>How wide and high the content can be, given what it wants.</summary>
    internal Vector2 Room(float top, float width, float height) => Vector2.Max(Vector2.One,
        new(HasWidth ? options.Width - (Margin * 2) : width, HasHeight ? options.Height - top - Margin - Foot : height));

    internal void Add(float x, float y, float width, float height, int index, double value, int series = 0) =>
        shapes.Add(new(new(x, y), new(x + width, y + height), null, series, index, value));

    internal void Add(Vector2[] outline, int index, double value, int series = 0) {
        Vector2 min = outline[0], max = min;
        foreach (Vector2 point in outline)
            (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
        shapes.Add(new(min, max, outline, series, index, value));
    }

    /// <summary>Ends the drawing at the size asked for, or that of the content; <paramref name="grow"/> makes it wider for what passes its width.</summary>
    internal void Finish(float width, float height, bool grow = false) {
        if (Foot > 0) {
            height += Foot;
            if (OmittedNames + OmittedValues > 0)
                Chart.Text(Fit(Chart.More(OmittedNames, OmittedValues), (HasWidth ? options.Width : width) - (Margin * 2)), Margin, (HasHeight ? options.Height : height) - Margin - (Foot / 2));
        }
        float asked = grow ? MathF.Max(options.Width, width) : options.Width;
        Chart.Finish(HasWidth ? asked : width, HasHeight ? options.Height : height);
        if (HasWidth || HasHeight)
            Chart.Resize(HasWidth ? asked : Chart.Size.X, HasHeight ? options.Height : Chart.Size.Y);
    }

    /// <summary>As much of a line as fits, ending in … when that is not all; empty when that is nothing.</summary>
    internal string Fit(string text, float width) {
        if (Chart.Width(text) <= width)
            return text;
        int low = 0, high = text.Length;
        while (low < high) {
            int middle = (low + high + 1) / 2;
            if (Chart.Width(string.Concat(text.AsSpan(0, middle), "…")) <= width)
                low = middle;
            else
                high = middle - 1;
        }
        if (low > 0 && char.IsHighSurrogate(text[low - 1]))
            low--;
        return low == 0 ? string.Empty : string.Concat(text.AsSpan(0, low).TrimEnd(), "…");
    }
}
