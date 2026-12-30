using System.Linq;
using System.Numerics;
using Diagramma.Mermaid.Diagrams.Radar;

namespace Diagramma.Mermaid;

/// <summary>Builds a radar chart: curves over axes that start in one centre. Start with <see cref="MermaidDiagram.Radar"/>.</summary>
/// <remarks>Every curve has one value for each axis, in the order the axes were added.</remarks>
/// <example><code>
/// var teams = MermaidDiagram.Radar()
///     .Axes("Code", "Tests", "Design")
///     .Curve("Web team", 8, 6, 9);
/// Console.WriteLine(teams.ToMermaid());
/// </code></example>
public sealed class RadarBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(starts: ["circle", "polygon", "true", "false", "title"], words: ["axis", "curve", "graticule", "max", "min", "ticks", "showLegend", "radar"]);
    private int _curves;

    internal RadarBuilder() : base("radar\n", s_syntax) { }

    /// <summary>Adds an axis.</summary>
    /// <param name="name">Its name, which no other axis has.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <exception cref="ArgumentException">There is an axis with this name already.</exception>
    public RadarBuilder Axis(string name, string? label = null) {
        string id = Source.Names.Declare(name).Id!;
        SourceText output = Source.Elements;
        output.Write("axis ");
        output.Write(id);
        if (!ReferenceEquals(id, label ?? name)) {
            output.Write('[');
            SourceWriter.Quoted(output, label ?? name, isMarkdown: false, TextPlace.Radar);
            output.Write(']');
        }
        output.Write('\n');
        return this;
    }

    /// <summary>Adds an axis for each name.</summary>
    /// <param name="names">Their names, which are also what they show.</param>
    public RadarBuilder Axes(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Axis(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Axes(ReadOnlySpan{string})"/>
    public RadarBuilder Axes(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Axes(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds an axis for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's axis.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public RadarBuilder Axes<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items)
            Axis(name(item), label?.Invoke(item));
        return this;
    }

    /// <summary>Adds a curve.</summary>
    /// <param name="label">What the legend calls it.</param>
    /// <param name="values">Its value on each axis, in the order of the axes: zero or more.</param>
    public RadarBuilder Curve(string label, params ReadOnlySpan<double> values) {
        ArgumentNullException.ThrowIfNull(label);
        if (values.IsEmpty)
            throw new ArgumentException("Give at least one value.", nameof(values));
        foreach (double value in values) {
            if (!double.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(values), value, $"The values of '{ControlText.Visible(label)}' must be finite numbers, zero or more.");
        }
        SourceText output = Source.Steps;
        output.Write("curve c");
        output.Write(++_curves);
        output.Write('[');
        SourceWriter.Quoted(output, label, isMarkdown: false, TextPlace.Radar);
        output.Write("]{");
        for (int index = 0; index < values.Length; index++) {
            if (index > 0)
                output.Write(", ");
            SourceWriter.Number(output, values[index]);
        }
        output.Write("}\n");
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Curve(string, ReadOnlySpan{double})"/>
    public RadarBuilder Curve(string label, params double[] values) {
        ArgumentNullException.ThrowIfNull(values);
        return Curve(label, new ReadOnlySpan<double>(values));
    }

    /// <summary>Adds a curve through the values of some items.</summary>
    /// <param name="label">What the legend calls it.</param>
    /// <param name="items">The items, one for each axis and in the same order.</param>
    /// <param name="value">The value of an item, of any number type.</param>
    public RadarBuilder Curve<T, TValue>(string label, IEnumerable<T> items, Func<T, TValue> value) where TValue : INumber<TValue> {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(value);
        return Curve(label, [.. items.Select(item => double.CreateChecked(value(item)))]);
    }

    /// <summary>Sets the values in the centre and at the ends of the axes.</summary>
    /// <param name="min">The value in the centre.</param>
    /// <param name="max">The value at the ends; what it was, or the highest one of the curves, when left out.</param>
    public RadarBuilder Range(double min = 0, double? max = null) {
        if (!double.IsFinite(min) || min < 0)
            throw new ArgumentOutOfRangeException(nameof(min), min, "The lowest value must be a finite number, zero or more.");
        if (max is { } most && (!double.IsFinite(most) || most <= min))
            throw new ArgumentOutOfRangeException(nameof(max), max, "The highest value must be a finite number above the lowest one.");
        SourceText output = Source.Tail;
        output.Write("min ");
        SourceWriter.Number(output, min);
        output.Write('\n');
        if (max is { } value) {
            output.Write("max ");
            SourceWriter.Number(output, value);
            output.Write('\n');
        }
        return this;
    }

    /// <summary>Sets how the grid looks.</summary>
    /// <param name="shape">Its shape.</param>
    /// <param name="ticks">How many rings it has; what it was, or five, when left out.</param>
    public RadarBuilder Graticule(RadarGraticule shape = RadarGraticule.Circle, int? ticks = null) {
        if (ticks < 1)
            throw new ArgumentOutOfRangeException(nameof(ticks), ticks, "A grid has at least one ring.");
        SourceText output = Source.Tail;
        output.Write(shape switch {
            RadarGraticule.Circle => "graticule circle\n",
            RadarGraticule.Polygon => "graticule polygon\n",
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        });
        if (ticks is { } rings) {
            output.Write("ticks ");
            output.Write(rings);
            output.Write('\n');
        }
        return this;
    }

    /// <summary>Leaves out the legend, which says which curve is which.</summary>
    public RadarBuilder HideLegend() {
        Source.Tail.Write("showLegend false\n");
        return this;
    }

    private protected override void Start() => _curves = 0;
}
