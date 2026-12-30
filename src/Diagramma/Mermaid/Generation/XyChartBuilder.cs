using System.Linq;
using System.Numerics;

namespace Diagramma.Mermaid;

/// <summary>Builds a chart of bars and lines over one axis. Start with <see cref="MermaidDiagram.XyChart"/>.</summary>
/// <remarks>Every bar series and line has one value for each category, in the same order.</remarks>
/// <example><code>
/// var orders = MermaidDiagram.XyChart()
///     .XAxis("Month", "Jan", "Feb", "Mar")
///     .Bar("Orders", 31, 42, 55);
/// Console.WriteLine(orders.ToMermaid());
/// </code></example>
public sealed class XyChartBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);
    private bool _hasXAxis, _hasYAxis, _hasSeries;

    internal XyChartBuilder(bool horizontal) : base(horizontal ? "xychart horizontal\n" : "xychart\n", s_syntax) { }

    /// <summary>Names the positions along the first axis.</summary>
    /// <param name="title">The title of the axis; empty for none.</param>
    /// <param name="categories">The name of each position. Without names, the positions are numbered.</param>
    public XyChartBuilder XAxis(string title, params ReadOnlySpan<string> categories) {
        foreach (string category in categories)
            ArgumentNullException.ThrowIfNull(category, nameof(categories));
        SourceText? output = BeginAxis("x-axis", title, ref _hasXAxis, hasMore: !categories.IsEmpty);
        if (output is null)
            return this;
        for (int index = 0; index < categories.Length; index++)
            WriteCategory(output, index, categories[index]);
        output.Write(categories.IsEmpty ? "\n" : "]\n");
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="XAxis(string, ReadOnlySpan{string})"/>
    public XyChartBuilder XAxis(string title, params string[] categories) {
        ArgumentNullException.ThrowIfNull(categories);
        return XAxis(title, new ReadOnlySpan<string>(categories));
    }

    /// <summary>Names the positions along the first axis after some items.</summary>
    /// <param name="title">The title of the axis; empty for none.</param>
    /// <param name="items">The items.</param>
    /// <param name="category">The name of an item's position.</param>
    public XyChartBuilder XAxis<T>(string title, IEnumerable<T> items, Func<T, string> category) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(category);
        return XAxis(title, [.. items.Select(category)]);
    }

    /// <summary>Numbers the positions along the first axis.</summary>
    /// <param name="title">The title of the axis; empty for none.</param>
    /// <param name="from">The number at its start.</param>
    /// <param name="to">The number at its end.</param>
    public XyChartBuilder XAxis(string title, double from, double to) => Axis("x-axis", title, ref _hasXAxis, from, to);

    /// <summary>Sets the title of the axis of the values. Its range follows from the values.</summary>
    /// <param name="title">The title.</param>
    public XyChartBuilder YAxis(string title) {
        BeginAxis("y-axis", title, ref _hasYAxis, hasMore: false)?.Write('\n');
        return this;
    }

    /// <summary>Sets the title and the range of the axis of the values.</summary>
    /// <param name="title">The title; empty for none.</param>
    /// <param name="from">The value at its start.</param>
    /// <param name="to">The value at its end.</param>
    public XyChartBuilder YAxis(string title, double from, double to) => Axis("y-axis", title, ref _hasYAxis, from, to);

    /// <summary>Adds a bar for each value.</summary>
    /// <param name="name">What the values are; empty for no name.</param>
    /// <param name="values">The values.</param>
    public XyChartBuilder Bar(string name, params ReadOnlySpan<double> values) => Series("bar", name, values);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Bar(string, ReadOnlySpan{double})"/>
    public XyChartBuilder Bar(string name, params double[] values) {
        ArgumentNullException.ThrowIfNull(values);
        return Bar(name, new ReadOnlySpan<double>(values));
    }

    /// <summary>Adds a bar for each item.</summary>
    /// <param name="name">What the values are; empty for no name.</param>
    /// <param name="items">The items.</param>
    /// <param name="value">The value of an item, of any number type.</param>
    public XyChartBuilder Bar<T, TValue>(string name, IEnumerable<T> items, Func<T, TValue> value) where TValue : INumber<TValue> => Series("bar", name, items, value);

    /// <summary>Adds a line through the values.</summary>
    /// <param name="name">What the values are; empty for no name.</param>
    /// <param name="values">The values.</param>
    public XyChartBuilder Line(string name, params ReadOnlySpan<double> values) => Series("line", name, values);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Line(string, ReadOnlySpan{double})"/>
    public XyChartBuilder Line(string name, params double[] values) {
        ArgumentNullException.ThrowIfNull(values);
        return Line(name, new ReadOnlySpan<double>(values));
    }

    /// <summary>Adds a line through the values of some items.</summary>
    /// <param name="name">What the values are; empty for no name.</param>
    /// <param name="items">The items.</param>
    /// <param name="value">The value of an item, of any number type.</param>
    public XyChartBuilder Line<T, TValue>(string name, IEnumerable<T> items, Func<T, TValue> value) where TValue : INumber<TValue> => Series("line", name, items, value);

    private protected override string? Incomplete => _hasSeries ? null : "The chart has no values. Add them with Bar or Line.";

    private protected override void Start() => _hasXAxis = _hasYAxis = _hasSeries = false;

    private XyChartBuilder Axis(string keyword, string title, ref bool hasAxis, double from, double to) {
        CheckNumber(from, nameof(from));
        CheckNumber(to, nameof(to));
        SourceText output = BeginAxis(keyword, title, ref hasAxis, hasMore: true, isRange: true)!;
        SourceWriter.Number(output, from);
        output.Write(" --> ");
        SourceWriter.Number(output, to);
        output.Write('\n');
        return this;
    }

    /// <summary>Writes an axis up to its categories or range; null if it has neither these nor a title.</summary>
    private SourceText? BeginAxis(string keyword, string title, ref bool hasAxis, bool hasMore, bool isRange = false) {
        ArgumentNullException.ThrowIfNull(title);
        if (hasAxis)
            throw new InvalidOperationException($"The chart already has its {keyword}.");
        if (title.Length == 0 && !hasMore)
            return null;
        hasAxis = true;
        SourceText output = Source.Elements;
        output.Write(keyword);
        output.Write(' ');
        if (title.Length > 0) {
            SourceWriter.Quoted(output, title, isMarkdown: false, TextPlace.XyChart);
            if (hasMore)
                output.Write(' ');
        }
        if (hasMore && !isRange)
            output.Write('[');
        return output;
    }

    private static void WriteCategory(SourceText output, int index, string category) {
        if (index > 0)
            output.Write(", ");
        SourceWriter.Quoted(output, category, isMarkdown: false, TextPlace.XyChart);
    }

    private XyChartBuilder Series(string keyword, string name, ReadOnlySpan<double> values) {
        foreach (double value in values)
            CheckNumber(value, nameof(values));
        if (values.IsEmpty)
            throw new ArgumentException("Give at least one value.", nameof(values));
        SourceText output = BeginSeries(keyword, name);
        for (int index = 0; index < values.Length; index++) {
            if (index > 0)
                output.Write(", ");
            SourceWriter.Number(output, values[index]);
        }
        output.Write("]\n");
        return this;
    }

    private XyChartBuilder Series<T, TValue>(string keyword, string name, IEnumerable<T> items, Func<T, TValue> value) where TValue : INumber<TValue> {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(value);
        return Series(keyword, name, [.. items.Select(item => double.CreateChecked(value(item)))]);
    }

    private SourceText BeginSeries(string keyword, string name) {
        ArgumentNullException.ThrowIfNull(name);
        SourceText output = Source.Elements;
        _hasSeries = true;
        output.Write(keyword);
        output.Write(' ');
        if (name.Length > 0) {
            SourceWriter.Quoted(output, name, isMarkdown: false, TextPlace.XyChart);
            output.Write(' ');
        }
        output.Write('[');
        return output;
    }

    private static void CheckNumber(double value, string parameter) {
        if (!double.IsFinite(value))
            throw new ArgumentOutOfRangeException(parameter, value, "The chart can only have finite numbers.");
    }
}
