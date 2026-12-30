using System.Numerics;
using Diagramma.Mermaid.Diagrams.Wardley;

namespace Diagramma.Mermaid;

/// <summary>Builds a Wardley map: components, by how visible and how evolved they are. Start with <see cref="MermaidDiagram.Wardley"/>.</summary>
/// <remarks>
/// A place is given as in Mermaid, <b>visibility before evolution</b>: first how far up, from 0 (nobody sees it) to 1 (what the user
/// sees), then how far to the right, from 0 (new) to 1 (a commodity). In a chart these would be y and x. The arguments' names help:
/// <c>.Component("Kettle", visibility: 0.43, evolution: 0.35)</c>.
/// <para>Components and anchors are known by their name, which is also what they show. A link may come before what it names.</para>
/// </remarks>
/// <example><code>
/// var tea = MermaidDiagram.Wardley()
///     .Anchor("Guest", visibility: 0.95, evolution: 0.63)
///     .Component("Tea", visibility: 0.79, evolution: 0.61)
///     .Depends("Guest", "Tea");
/// Console.WriteLine(tea.ToMermaid());
/// </code></example>
public sealed class WardleyBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(foot: "}\n", namesAreIds: false);
    private List<WardleyPipelineBuilder?>? _pipelines;
    private int _annotations;

    internal WardleyBuilder() : base("wardley\n", s_syntax) { }

    /// <summary>Adds who or what the map is for.</summary>
    /// <param name="name">Its name, which is also what it shows.</param>
    /// <param name="visibility">How far up it stands: 0 to 1.</param>
    /// <param name="evolution">How far to the right: 0 to 1.</param>
    /// <exception cref="ArgumentException">There is an anchor or a component with this name already.</exception>
    public WardleyBuilder Anchor(string name, double visibility, double evolution) {
        CheckPlace(visibility, evolution, name);
        Declare(name);
        SourceText output = Source.Containers.Line(0);
        output.Write("anchor ");
        Text(output, name);
        Place(output, visibility, evolution);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a component.</summary>
    /// <param name="name">Its name, which is also what it shows.</param>
    /// <param name="visibility">How far up it stands: 0 for what nobody sees, 1 for what the user sees.</param>
    /// <param name="evolution">How far to the right: 0 for something new, 1 for a commodity.</param>
    /// <param name="strategy">Where it comes from.</param>
    /// <param name="inertia">Whether something holds its evolution back.</param>
    /// <param name="labelOffset">Where its name stands: pixels to the right and down from the component. Beside it when left out.</param>
    /// <exception cref="ArgumentException">There is an anchor or a component with this name already.</exception>
    public WardleyBuilder Component(string name, double visibility, double evolution, WardleyStrategy strategy = WardleyStrategy.None, bool inertia = false, (int X, int Y)? labelOffset = null) {
        CheckPlace(visibility, evolution, name);
        string from = strategy switch {
            WardleyStrategy.None => "",
            WardleyStrategy.Build => " (build)",
            WardleyStrategy.Buy => " (buy)",
            WardleyStrategy.Outsource => " (outsource)",
            WardleyStrategy.Market => " (market)",
            _ => throw new ArgumentOutOfRangeException(nameof(strategy)),
        };
        Declare(name);
        SourceText output = Source.Containers.Line(0);
        output.Write("component ");
        Text(output, name);
        Place(output, visibility, evolution);
        Offset(output, labelOffset);
        output.Write(from);
        output.Write(inertia ? " (inertia)\n" : "\n");
        return this;
    }

    /// <summary>Adds a component for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's component.</param>
    /// <param name="visibility">How far up it stands: 0 to 1, of any number type.</param>
    /// <param name="evolution">How far to the right: 0 to 1.</param>
    /// <param name="strategy">Where it comes from.</param>
    public WardleyBuilder Components<T, TValue>(IEnumerable<T> items, Func<T, string> name, Func<T, TValue> visibility, Func<T, TValue> evolution, Func<T, WardleyStrategy>? strategy = null)
        where TValue : INumber<TValue> {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(visibility);
        ArgumentNullException.ThrowIfNull(evolution);
        foreach (T item in items)
            Component(name(item), double.CreateChecked(visibility(item)), double.CreateChecked(evolution(item)), strategy?.Invoke(item) ?? WardleyStrategy.None);
        return this;
    }

    /// <summary>Adds a component and what it is made of over time.</summary>
    /// <param name="name">Its name, which is also what it shows.</param>
    /// <param name="visibility">How far up it stands, and all of its pipeline: 0 to 1.</param>
    /// <param name="evolution">How far to the right: 0 to 1.</param>
    /// <param name="components">Adds the components of its pipeline: at least one.</param>
    public WardleyBuilder Pipeline(string name, double visibility, double evolution, Action<WardleyPipelineBuilder> components) {
        ArgumentNullException.ThrowIfNull(components);
        Component(name, visibility, evolution);
        components(InPipeline(name));
        return this;
    }

    /// <summary>Adds the pipeline of a component that is there, or goes on with it.</summary>
    /// <param name="name">The name of the component.</param>
    /// <param name="components">Adds the components of its pipeline: at least one.</param>
    public WardleyBuilder Pipeline(string name, Action<WardleyPipelineBuilder> components) {
        ArgumentNullException.ThrowIfNull(components);
        components(InPipeline(name));
        return this;
    }

    /// <summary>The builder of a component's pipeline, which is added if it has none.</summary>
    /// <param name="name">The name of a component or an anchor that was added before.</param>
    /// <exception cref="ArgumentException">There is no component with this name yet.</exception>
    public WardleyPipelineBuilder InPipeline(string name) {
        string key = SourceWriter.Key(name, lineBreak: '\n');
        if (!Source.Names.IsDeclared(key))
            throw new ArgumentException($"There is no component '{ControlText.Visible(name)}' yet{(Source.Names.Closest(key) is { } closest ? $" (did you mean '{ControlText.Visible(closest)}'?)" : "")}. Add it before its pipeline.", nameof(name));
        ref NameEntry entry = ref Source.Names.Use(key);
        if (entry.Number == 0) {
            entry.Number = Source.Containers.Add(0, name, needsContent: true);
            Source.Elements.Write("pipeline ");
            Text(Source.Elements, name);
            Source.Elements.Write(" {\n");
            Source.Containers.EndHead();
        }
        return BuilderParts.Open(ref _pipelines, this, entry.Number, static (map, part) => new WardleyPipelineBuilder(map.Source, part));
    }

    /// <summary>Adds a line from a component to one that it needs.</summary>
    /// <param name="from">The name of the component, or of an anchor.</param>
    /// <param name="to">The name of what it needs.</param>
    /// <param name="label">What the line shows; nothing when left out.</param>
    /// <param name="dashed">Whether the line is dashed.</param>
    public WardleyBuilder Depends(string from, string to, string? label = null, bool dashed = false) {
        SourceText output = Source.Steps;
        Use(from);
        Use(to);
        Text(output, from);
        output.Write(dashed ? " -.-> " : " -> ");
        Text(output, to);
        if (!string.IsNullOrWhiteSpace(label)) {
            output.Write("; ");
            SourceWriter.Text(output, label, TextPlace.WardleyLink);
        }
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a line from each item to all that it needs.</summary>
    /// <param name="items">The items.</param>
    /// <param name="from">The name of an item's component.</param>
    /// <param name="to">The names of what it needs.</param>
    public WardleyBuilder Dependencies<T>(IEnumerable<T> items, Func<T, string> from, Func<T, IEnumerable<string>> to) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        foreach (T item in items) {
            string name = from(item);
            foreach (string needed in to(item))
                Depends(name, needed);
        }
        return this;
    }

    /// <summary>Adds a line along which something flows, with arrows.</summary>
    /// <param name="from">The name of the component, or of an anchor.</param>
    /// <param name="to">The name of the other one.</param>
    /// <param name="label">What flows; nothing when left out.</param>
    /// <param name="flow">Which way it flows.</param>
    public WardleyBuilder Flow(string from, string to, string? label = null, WardleyFlow flow = WardleyFlow.Forward) {
        string arrow = flow switch {
            WardleyFlow.Forward => "> ",
            WardleyFlow.Backward => "< ",
            WardleyFlow.Both => "<> ",
            WardleyFlow.None => throw new ArgumentException("Call Depends for a line along which nothing flows.", nameof(flow)),
            _ => throw new ArgumentOutOfRangeException(nameof(flow)),
        };
        SourceText output = Source.Steps;
        Use(from);
        Use(to);
        Text(output, from);
        output.Write(" +");
        if (!string.IsNullOrWhiteSpace(label)) {
            output.Write('\'');
            SourceWriter.Text(output, label, TextPlace.WardleyLink);
            output.Write('\'');
        }
        output.Write(arrow);
        Text(output, to);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds an arrow from a component to where it will be.</summary>
    /// <param name="name">The name of the component.</param>
    /// <param name="evolution">How far to the right it goes: 0 to 1.</param>
    public WardleyBuilder Evolve(string name, double evolution) {
        SourceWriter.CheckShare(evolution, name);
        Use(name);
        SourceText output = Source.Steps;
        output.Write("evolve ");
        Text(output, name);
        output.Write(' ');
        Decimal(output, evolution);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a text on the map.</summary>
    /// <param name="text">The text.</param>
    /// <param name="visibility">How far up it stands: 0 to 1.</param>
    /// <param name="evolution">How far to the right: 0 to 1.</param>
    public WardleyBuilder Note(string text, double visibility, double evolution) => Mark("note ", text, visibility, evolution);

    /// <summary>Adds a sign for what speeds evolution up.</summary>
    /// <param name="text">What it is.</param>
    /// <param name="visibility">How far up it stands: 0 to 1.</param>
    /// <param name="evolution">How far to the right: 0 to 1.</param>
    public WardleyBuilder Accelerator(string text, double visibility, double evolution) => Mark("accelerator ", text, visibility, evolution);

    /// <summary>Adds a sign for what slows evolution down.</summary>
    /// <param name="text">What it is.</param>
    /// <param name="visibility">How far up it stands: 0 to 1.</param>
    /// <param name="evolution">How far to the right: 0 to 1.</param>
    public WardleyBuilder Deaccelerator(string text, double visibility, double evolution) => Mark("deaccelerator ", text, visibility, evolution);

    /// <summary>Puts a number on the map. Its text is drawn in the list of the annotations, which <see cref="AnnotationList"/> puts on the map: without that call, only the number is.</summary>
    /// <param name="text">The text in the list.</param>
    /// <param name="visibility">How far up the number stands: 0 to 1.</param>
    /// <param name="evolution">How far to the right: 0 to 1.</param>
    /// <param name="number">The number; one more than the last one when left out.</param>
    public WardleyBuilder Annotation(string text, double visibility, double evolution, int? number = null) {
        ArgumentNullException.ThrowIfNull(text);
        CheckPlace(visibility, evolution, text);
        if (number < 0)
            throw new ArgumentOutOfRangeException(nameof(number), number, "The number of an annotation is zero or more.");
        _annotations = number ?? _annotations + 1;
        SourceText output = Source.Steps;
        output.Write("annotation ");
        output.Write(_annotations);
        output.Write(',');
        Place(output, visibility, evolution, before: "[");
        output.Write(' ');
        Text(output, text);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds the list of the annotations' texts.</summary>
    /// <param name="visibility">How far up the list stands: 0 to 1.</param>
    /// <param name="evolution">How far to the right: 0 to 1.</param>
    public WardleyBuilder AnnotationList(double visibility, double evolution) {
        CheckPlace(visibility, evolution, "the list");
        SourceText output = Source.Steps;
        output.Write("annotations");
        Place(output, visibility, evolution);
        output.Write('\n');
        return this;
    }

    /// <summary>Names the stages of evolution, from left to right, instead of Genesis, Custom Built, Product and Commodity. The last call counts.</summary>
    /// <param name="names">Two or more names.</param>
    public WardleyBuilder Stages(params ReadOnlySpan<string> names) => Stages(names, []);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Stages(ReadOnlySpan{string})"/>
    public WardleyBuilder Stages(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Stages(new ReadOnlySpan<string>(names));
    }

    /// <summary>Names the stages of evolution, and says where each one ends. The last call counts.</summary>
    /// <param name="names">Two or more names, from left to right.</param>
    /// <param name="ends">The evolution at which each of them ends, from 0 to 1: as many as there are names.</param>
    public WardleyBuilder Stages(ReadOnlySpan<string> names, ReadOnlySpan<double> ends) {
        if (names.Length < 2)
            throw new ArgumentException("Give two or more stages.", nameof(names));
        if (!ends.IsEmpty && ends.Length != names.Length)
            throw new ArgumentException("Give each stage its end, or none.", nameof(ends));
        double last = 0;
        for (int index = 0; index < ends.Length; index++) {
            SourceWriter.CheckShare(ends[index], names[index]);
            if (ends[index] <= last)
                throw new ArgumentException("Each stage ends behind the one before it.", nameof(ends));
            last = ends[index];
        }
        foreach (string name in names)
            ArgumentNullException.ThrowIfNull(name, nameof(names));
        SourceText output = Source.Steps;
        output.Write("evolution ");
        for (int index = 0; index < names.Length; index++) {
            if (index > 0)
                output.Write(" -> ");
            Text(output, names[index]);
            if (!ends.IsEmpty) {
                output.Write('@');
                Decimal(output, ends[index]);
            }
        }
        output.Write('\n');
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Stages(ReadOnlySpan{string}, ReadOnlySpan{double})"/>
    public WardleyBuilder Stages(string[] names, double[] ends) {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(ends);
        return Stages(new ReadOnlySpan<string>(names), new ReadOnlySpan<double>(ends));
    }

    /// <summary>Sets the size of the map in pixels; 1100 by 600 when it is not called. The last call counts.</summary>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    public WardleyBuilder Size(int width, int height) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        SourceText output = Source.Steps;
        output.Write("size [");
        output.Write(width);
        output.Write(", ");
        output.Write(height);
        output.Write("]\n");
        return this;
    }

    private protected override string Missing => "with Component or Anchor.";

    private protected override void Start() => _annotations = 0;

    private void Declare(string name) => Source.Names.Declare(SourceWriter.Key(name, lineBreak: '\n'));

    private void Use(string name) => Source.Names.Use(SourceWriter.Key(name, lineBreak: '\n'));

    private WardleyBuilder Mark(string keyword, string text, double visibility, double evolution) {
        ArgumentNullException.ThrowIfNull(text);
        CheckPlace(visibility, evolution, text);
        SourceText output = Source.Steps;
        output.Write(keyword);
        Text(output, text);
        Place(output, visibility, evolution);
        output.Write('\n');
        return this;
    }

    internal static void Text(SourceText output, string text) => SourceWriter.Quoted(output, text, isMarkdown: false, TextPlace.Wardley);

    /// <summary>A number with a point, which Mermaid wants here.</summary>
    internal static void Decimal(SourceText output, double value) {
        int start = output.Length;
        SourceWriter.Number(output, value);
        if (!output.Written[start..].Contains('.'))
            output.Write(".0");
    }

    internal static void Offset(SourceText output, (int X, int Y)? offset) {
        if (offset is not var (x, y))
            return;
        output.Write(" label [");
        output.Write(x);
        output.Write(", ");
        output.Write(y);
        output.Write(']');
    }

    private static void Place(SourceText output, double visibility, double evolution, string before = " [") {
        output.Write(before);
        Decimal(output, visibility);
        output.Write(", ");
        Decimal(output, evolution);
        output.Write(']');
    }

    private static void CheckPlace(double visibility, double evolution, string name) {
        ArgumentNullException.ThrowIfNull(name);
        SourceWriter.CheckShare(visibility, name);
        SourceWriter.CheckShare(evolution, name);
    }
}

/// <summary>Adds components to a pipeline of a Wardley map. <see cref="WardleyBuilder.InPipeline"/> returns it.</summary>
public sealed class WardleyPipelineBuilder : MermaidBuilder {
    internal WardleyPipelineBuilder(MermaidSource source, int container) : base(source) => Container = container;

    /// <summary>Adds a component, which is as visible as the pipeline is.</summary>
    /// <param name="name">Its name, which is also what it shows. No other component of the map has it.</param>
    /// <param name="evolution">How far to the right it stands: 0 to 1.</param>
    /// <param name="labelOffset">Where its name stands: pixels to the right and down from the component. Beside it when left out.</param>
    /// <exception cref="ArgumentException">There is an anchor or a component with this name already.</exception>
    public WardleyPipelineBuilder Component(string name, double evolution, (int X, int Y)? labelOffset = null) {
        ArgumentNullException.ThrowIfNull(name);
        SourceWriter.CheckShare(evolution, name);
        Source.Containers.Check(Container);
        Source.Names.Declare(SourceWriter.Key(name, lineBreak: '\n'));
        SourceText output = Source.Containers.Line(Container);
        output.Write("component ");
        WardleyBuilder.Text(output, name);
        output.Write(" [");
        WardleyBuilder.Decimal(output, evolution);
        output.Write(']');
        WardleyBuilder.Offset(output, labelOffset);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a component for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's component.</param>
    /// <param name="evolution">How far to the right it stands: 0 to 1, of any number type.</param>
    public WardleyPipelineBuilder Components<T, TValue>(IEnumerable<T> items, Func<T, string> name, Func<T, TValue> evolution) where TValue : INumber<TValue> {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(evolution);
        foreach (T item in items)
            Component(name(item), double.CreateChecked(evolution(item)));
        return this;
    }
}
