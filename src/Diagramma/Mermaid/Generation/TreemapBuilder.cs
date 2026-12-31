using System.Numerics;

namespace Diagramma.Mermaid;

/// <summary>Builds a treemap: boxes in boxes, each as large as its value. Start with <see cref="MermaidDiagram.Treemap"/>.</summary>
/// <remarks>
/// Nothing refers to a box, so every call adds one, also when there is one with the same label. To go on with a group later, keep
/// the builder that <see cref="InGroup"/> returns.
/// </remarks>
/// <example><code>
/// var costs = MermaidDiagram.Treemap()
///     .Group("People", people =&gt; people.Leaf("Salaries", 700).Leaf("Training", 40))
///     .Leaf("Rent", 120);
/// Console.WriteLine(costs.ToMermaid());
/// </code></example>
public sealed class TreemapBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false, indentNests: true);
    private readonly TreemapBuilder _map;
    private List<TreemapBuilder?>? _groups;
    private int _styles;

    internal TreemapBuilder() : base("treemap-beta\n", s_syntax) {
        _map = this;
    }

    private TreemapBuilder(TreemapBuilder map, int container) : base(map.Source) {
        _map = map;
        Container = container;
    }

    /// <summary>Adds a box with a value.</summary>
    /// <param name="label">What it stands for.</param>
    /// <param name="value">Its size.</param>
    /// <param name="style">Its colours, when they should not be those of its group.</param>
    public TreemapBuilder Leaf(string label, double value, MermaidStyle style = default) {
        ArgumentNullException.ThrowIfNull(label);
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), value, $"The value of '{label}' must be a finite number, zero or more.");
        SourceText output = Source.Containers.Line(Container);
        SourceWriter.Quoted(output, label, isMarkdown: false, TextPlace.Treemap);
        output.Write(": ");
        SourceWriter.Number(output, value);
        End(output, style);
        return this;
    }

    /// <summary>Adds a box for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="label">What an item's box stands for.</param>
    /// <param name="value">The size of an item's box, of any number type.</param>
    public TreemapBuilder Leaves<T, TValue>(IEnumerable<T> items, Func<T, string> label, Func<T, TValue> value) where TValue : INumber<TValue> {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        foreach (T item in items)
            Leaf(label(item), double.CreateChecked(value(item)));
        return this;
    }

    /// <summary>Adds a group, which is as large as what is in it.</summary>
    /// <param name="label">What it stands for.</param>
    /// <param name="content">Adds what is in it.</param>
    /// <param name="style">Its colours, when they should not be the next ones of the theme.</param>
    public TreemapBuilder Group(string label, Action<TreemapBuilder> content, MermaidStyle style = default) {
        ArgumentNullException.ThrowIfNull(content);
        content(InGroup(label, style));
        return this;
    }

    /// <summary>Adds a group for each item, for example for each group of a <c>GroupBy</c>.</summary>
    /// <param name="items">The items.</param>
    /// <param name="label">What an item's group stands for.</param>
    /// <param name="content">Adds what is in an item's group.</param>
    public TreemapBuilder Groups<T>(IEnumerable<T> items, Func<T, string> label, Action<TreemapBuilder, T> content) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(content);
        foreach (T item in items)
            content(InGroup(label(item)), item);
        return this;
    }

    /// <summary>Adds a group and returns its builder, for what is added to it in a loop or later.</summary>
    /// <param name="label">What it stands for.</param>
    /// <param name="style">Its colours, when they should not be the next ones of the theme.</param>
    public TreemapBuilder InGroup(string label, MermaidStyle style = default) {
        ArgumentNullException.ThrowIfNull(label);
        int group = Source.Containers.Add(Container, label);
        SourceWriter.Quoted(Source.Elements, label, isMarkdown: false, TextPlace.Treemap);
        End(Source.Elements, style);
        Source.Containers.EndHead();
        return BuilderParts.Open(ref _map._groups, _map, group, static (map, part) => new TreemapBuilder(map, part));
    }

    private protected override void Start() => _styles = 0;

    /// <summary>Ends the line. Mermaid has no style for one box, only classes, so a box with a style has a class of its own.</summary>
    private void End(SourceText output, MermaidStyle style) {
        if (!style.IsDefault) {
            int number = ++_map._styles;
            output.Write(":::s");
            output.Write(number);
            Source.Tail.Write("classDef s");
            Source.Tail.Write(number);
            style.WriteTo(Source.Tail);
        }
        output.Write('\n');
    }
}
