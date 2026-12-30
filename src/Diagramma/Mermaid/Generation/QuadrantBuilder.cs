using System.Numerics;

namespace Diagramma.Mermaid;

/// <summary>Builds a quadrant chart: points on two axes from 0 to 1, in four named quarters. Start with <see cref="MermaidDiagram.Quadrant"/>.</summary>
/// <remarks>As in mathematics, x comes before y: x runs from left to right and y from the bottom to the top.</remarks>
/// <example><code>
/// var ideas = MermaidDiagram.Quadrant()
///     .XAxis("Little effort", "Much effort")
///     .YAxis("Little value", "Much value")
///     .Point("Search", x: 0.25, y: 0.82);
/// Console.WriteLine(ideas.ToMermaid());
/// </code></example>
public sealed class QuadrantBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);

    internal QuadrantBuilder() : base("quadrantChart\n", s_syntax) { }

    /// <summary>Names the ends of the axis from left to right.</summary>
    /// <param name="low">What its left end means.</param>
    /// <param name="high">What its right end means; what it was, or nothing, when left out.</param>
    public QuadrantBuilder XAxis(string low, string? high = null) => Axis("x-axis ", low, high);

    /// <summary>Names the ends of the axis from the bottom to the top.</summary>
    /// <param name="low">What its lower end means.</param>
    /// <param name="high">What its upper end means; what it was, or nothing, when left out.</param>
    public QuadrantBuilder YAxis(string low, string? high = null) => Axis("y-axis ", low, high);

    /// <summary>Names the four quarters, in Mermaid's order: from the top right one against the clock. Those left out stay as they are.</summary>
    /// <param name="topRight">High on both axes.</param>
    /// <param name="topLeft">Low on the x axis, high on the y axis.</param>
    /// <param name="bottomLeft">Low on both axes.</param>
    /// <param name="bottomRight">High on the x axis, low on the y axis.</param>
    public QuadrantBuilder Quadrants(string? topRight = null, string? topLeft = null, string? bottomLeft = null, string? bottomRight = null) {
        Quarter("quadrant-1 ", topRight);
        Quarter("quadrant-2 ", topLeft);
        Quarter("quadrant-3 ", bottomLeft);
        Quarter("quadrant-4 ", bottomRight);
        return this;
    }

    /// <summary>Adds a point.</summary>
    /// <param name="label">What it stands for.</param>
    /// <param name="x">Where it is from left to right: 0 to 1.</param>
    /// <param name="y">Where it is from the bottom to the top: 0 to 1.</param>
    /// <param name="radius">Its radius in pixels; the theme's when left out.</param>
    /// <param name="style">Its <see cref="MermaidStyle.Fill"/>, <see cref="MermaidStyle.Stroke"/> and <see cref="MermaidStyle.StrokeWidth"/>. An outline shows only with a width. The colours are opaque.</param>
    public QuadrantBuilder Point(string label, double x, double y, int? radius = null, MermaidStyle style = default) {
        ArgumentNullException.ThrowIfNull(label);
        SourceWriter.CheckShare(x, label);
        SourceWriter.CheckShare(y, label);
        if (radius < 0)
            throw new ArgumentOutOfRangeException(nameof(radius), radius, "A radius is zero or more.");
        style.ThrowIfOther("A point of a quadrant chart", hasText: false);
        style.ThrowIfTranslucent("A point of a quadrant chart");
        SourceText output = Source.Elements;
        SourceWriter.Quoted(output, label, isMarkdown: false, TextPlace.Quadrant);
        output.Write(": [");
        SourceWriter.Number(output, x);
        output.Write(", ");
        SourceWriter.Number(output, y);
        output.Write(']');
        string separator = "";
        if (radius is { } pixels) {
            output.Write(" radius: ");
            output.Write(pixels);
            separator = ",";
        }
        style.WritePoint(output, separator);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a point for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="label">What an item's point stands for.</param>
    /// <param name="x">Where it is from left to right: 0 to 1, of any number type.</param>
    /// <param name="y">Where it is from the bottom to the top: 0 to 1.</param>
    /// <param name="radius">Its radius in pixels; null for the theme's.</param>
    /// <param name="style">Its colours.</param>
    public QuadrantBuilder Points<T, TValue>(IEnumerable<T> items, Func<T, string> label, Func<T, TValue> x, Func<T, TValue> y, Func<T, int?>? radius = null, Func<T, MermaidStyle>? style = null)
        where TValue : INumber<TValue> {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        foreach (T item in items)
            Point(label(item), double.CreateChecked(x(item)), double.CreateChecked(y(item)), radius?.Invoke(item), style?.Invoke(item) ?? default);
        return this;
    }

    private QuadrantBuilder Axis(string keyword, string low, string? high) {
        ArgumentNullException.ThrowIfNull(low);
        SourceText output = Source.Elements;
        output.Write(keyword);
        SourceWriter.Quoted(output, low, isMarkdown: false, TextPlace.Quadrant);
        if (high is not null) {
            output.Write(" --> ");
            SourceWriter.Quoted(output, high, isMarkdown: false, TextPlace.Quadrant);
        }
        output.Write('\n');
        return this;
    }

    private void Quarter(string keyword, string? label) {
        if (label is null)
            return;
        Source.Elements.Write(keyword);
        SourceWriter.Quoted(Source.Elements, label, isMarkdown: false, TextPlace.Quadrant);
        Source.Elements.Write('\n');
    }
}
