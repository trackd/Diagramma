using System.Linq;
using System.Numerics;

namespace Diagramma.Mermaid;

/// <summary>Builds a pie chart. Start with <see cref="MermaidDiagram.PieChart"/>.</summary>
/// <example><code>
/// var shares = MermaidDiagram.PieChart()
///     .Slice("Paid", 42)
///     .Slice("Open", 8);
/// Console.WriteLine(shares.ToMermaid());
/// </code></example>
public sealed class PieChartBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);

    internal PieChartBuilder(bool showValues) : base(showValues ? "pie showData\n" : "pie\n", s_syntax) { }

    /// <summary>Adds a slice.</summary>
    /// <param name="label">What the slice stands for.</param>
    /// <param name="value">Its size; the chart draws each slice as its share of the sum.</param>
    /// <exception cref="ArgumentException">There is a slice with this label already; Mermaid would leave this one out.</exception>
    public PieChartBuilder Slice(string label, double value) {
        ArgumentNullException.ThrowIfNull(label);
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), value, $"The value of '{label}' must be a finite number, zero or more.");
        if (!Source.Names.TryAdd(label))
            throw new ArgumentException($"The chart already has a slice '{ControlText.Visible(label)}'. Group the data first, for example with GroupBy or CountBy.", nameof(label));
        SourceText output = Source.Elements;
        SourceWriter.Quoted(output, label, isMarkdown: false, TextPlace.Pie);
        output.Write(" : ");
        SourceWriter.Number(output, value);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a slice for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="label">What an item's slice stands for.</param>
    /// <param name="value">The size of an item's slice, of any number type.</param>
    public PieChartBuilder Slices<T, TValue>(IEnumerable<T> items, Func<T, string> label, Func<T, TValue> value) where TValue : INumber<TValue> {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        if (items.TryGetNonEnumeratedCount(out int count))
            Source.Names.EnsureRoomFor(count);
        foreach (T item in items)
            Slice(label(item), double.CreateChecked(value(item)));
        return this;
    }
}
