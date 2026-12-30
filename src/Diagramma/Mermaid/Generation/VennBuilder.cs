using System.Numerics;

namespace Diagramma.Mermaid;

/// <summary>Builds a Venn diagram: sets as circles, and what they have in common. Start with <see cref="MermaidDiagram.Venn"/>.</summary>
/// <remarks>Sets are known by their name, and a union names sets that were added before it.</remarks>
/// <example><code>
/// var skills = MermaidDiagram.Venn()
///     .Sets("Design", "Code")
///     .Union(["Design", "Code"], "Prototypes");
/// Console.WriteLine(skills.ToMermaid());
/// </code></example>
public sealed class VennBuilder : MermaidBuilder {
    private const int MaxSets = 64;
    private static readonly SourceSyntax s_syntax = new(indentNests: true, words: ["venn", "set", "union", "text"]);
    private readonly Dictionary<ulong, int> _unions = [];
    private List<VennPartBuilder?>? _parts;
    private int _sets;

    internal VennBuilder() : base("venn\n", s_syntax) { }

    /// <summary>How many texts the diagram has. The last one's id is <c>t-</c> and this number, which no name of a set becomes.</summary>
    internal int Texts { get; set; }

    /// <summary>Adds a set, or goes on with the one that has this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="content">Adds texts in the part of it that no other set has.</param>
    /// <param name="size">How large it is beside the others; 10 when left out.</param>
    /// <param name="style">Its colours and its outline.</param>
    public VennBuilder Set(string name, string? label = null, Action<VennPartBuilder>? content = null, double? size = null, MermaidStyle style = default) {
        VennPartBuilder part = InSet(name, label, size, style);
        content?.Invoke(part);
        return this;
    }

    /// <summary>Adds a set that shows its name, or goes on with the one that has it.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="content">Adds texts in the part of it that no other set has.</param>
    public VennBuilder Set(string name, Action<VennPartBuilder> content) {
        ArgumentNullException.ThrowIfNull(content);
        content(InSet(name));
        return this;
    }

    /// <summary>Adds a set for each name.</summary>
    /// <param name="names">Their names, which are also what they show.</param>
    public VennBuilder Sets(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            InSet(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Sets(ReadOnlySpan{string})"/>
    public VennBuilder Sets(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Sets(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a set for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's set.</param>
    /// <param name="size">How large it is beside the others, of any number type.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public VennBuilder Sets<T, TValue>(IEnumerable<T> items, Func<T, string> name, Func<T, TValue> size, Func<T, string?>? label = null) where TValue : INumber<TValue> {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(size);
        foreach (T item in items)
            InSet(name(item), label?.Invoke(item), double.CreateChecked(size(item)));
        return this;
    }

    /// <summary>The builder of a set, which is added if there is none with this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="size">How large it is beside the others; 10 when left out.</param>
    /// <param name="style">Its colours and its outline.</param>
    /// <exception cref="ArgumentException">The set is there and shows something else, or has a size or style already.</exception>
    public VennPartBuilder InSet(string name, string? label = null, double? size = null, MermaidStyle style = default) {
        if (size is { } given && (!double.IsFinite(given) || given <= 0))
            throw new ArgumentOutOfRangeException(nameof(size), size, $"The size of '{ControlText.Visible(name)}' must be a finite number above zero.");
        style.ThrowIfOther("A set", hasText: true);
        ref NameEntry entry = ref Source.Names.Use(name);
        if (entry.Number > 0) {
            Source.Containers.CheckSame(entry.Number, 0, "set", name, label, isMarkdown: false, direction: null);
            ThrowIfGiven(size, style, "set");
            return Part(entry.Number);
        }
        if (_sets == MaxSets)
            throw new InvalidOperationException($"A Venn diagram has at most {MaxSets} sets.");
        entry = ref Source.Names.Declare(name);
        string id = entry.Id!, shown = label ?? name;
        int part = entry.Number = Source.Containers.Add(0, shown, trait: _sets++);
        SourceText output = Source.Elements;
        output.Write("set ");
        output.Write(id);
        End(output, ReferenceEquals(id, shown) ? null : shown, size);
        if (!style.IsDefault) {
            Source.Tail.Write("style ");
            Source.Tail.Write(id);
            style.WriteTo(Source.Tail);
        }
        return Part(part);
    }

    /// <summary>Adds what some sets have in common, or goes on with it.</summary>
    /// <param name="sets">The names of two or more sets that were added before.</param>
    /// <param name="label">What it shows; nothing when left out.</param>
    /// <param name="content">Adds texts in it.</param>
    /// <param name="size">How large it is beside the sets; a quarter of the smallest one when left out.</param>
    /// <param name="style">Its <see cref="MermaidStyle.Fill"/> and <see cref="MermaidStyle.Text"/>.</param>
    /// <exception cref="ArgumentException">There is no such set yet, or the union is there and shows something else.</exception>
    public VennBuilder Union(ReadOnlySpan<string> sets, string? label = null, Action<VennPartBuilder>? content = null, double? size = null, MermaidStyle style = default) {
        VennPartBuilder part = InUnion(sets, label, size, style);
        content?.Invoke(part);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Union(ReadOnlySpan{string}, string?, Action{VennPartBuilder}?, double?, MermaidStyle)"/>
    public VennBuilder Union(string[] sets, string? label = null, Action<VennPartBuilder>? content = null, double? size = null, MermaidStyle style = default) {
        ArgumentNullException.ThrowIfNull(sets);
        return Union(new ReadOnlySpan<string>(sets), label, content, size, style);
    }

    /// <summary>Adds what some sets have in common without a text of its own for it, or goes on with it.</summary>
    /// <param name="sets">The names of two or more sets that were added before, in any order.</param>
    /// <param name="content">Adds texts in it.</param>
    public VennBuilder Union(ReadOnlySpan<string> sets, Action<VennPartBuilder> content) {
        ArgumentNullException.ThrowIfNull(content);
        content(InUnion(sets));
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Union(ReadOnlySpan{string}, Action{VennPartBuilder})"/>
    public VennBuilder Union(string[] sets, Action<VennPartBuilder> content) {
        ArgumentNullException.ThrowIfNull(sets);
        return Union(new ReadOnlySpan<string>(sets), content);
    }

    /// <summary>The builder of what some sets have in common, which is added if it is not there.</summary>
    /// <param name="sets">The names of two or more sets that were added before, in any order.</param>
    /// <param name="label">What it shows; nothing when left out.</param>
    /// <param name="size">How large it is beside the sets; a quarter of the smallest one when left out.</param>
    /// <param name="style">Its <see cref="MermaidStyle.Fill"/> and <see cref="MermaidStyle.Text"/>.</param>
    /// <exception cref="ArgumentException">There is no such set yet, or the union is there and shows something else.</exception>
    public VennPartBuilder InUnion(ReadOnlySpan<string> sets, string? label = null, double? size = null, MermaidStyle style = default) {
        if (size is { } given && (!double.IsFinite(given) || given < 0))
            throw new ArgumentOutOfRangeException(nameof(size), size, "The size of a union must be a finite number, zero or more.");
        style.ThrowIfOther("A union", hasText: true, hasStroke: false);
        ulong members = 0;
        foreach (string name in sets) {
            if (!Source.Names.IsDeclared(name))
                throw new ArgumentException($"There is no set '{ControlText.Visible(name)}' yet{(Source.Names.Closest(name) is { } closest ? $" (did you mean '{ControlText.Visible(closest)}'?)" : "")}. Add the sets before their union.", nameof(sets));
            members |= 1UL << Source.Containers[Source.Names.Use(name).Number].Trait;
        }
        if (BitOperations.PopCount(members) < 2 || BitOperations.PopCount(members) < sets.Length)
            throw new ArgumentException("A union has two or more different sets.", nameof(sets));
        if (_unions.TryGetValue(members, out int part)) {
            if (label is not null && label != Source.Containers[part].Label)
                throw new ArgumentException("The union of these sets is there and shows something else. Leave the label out to go on with it.", nameof(label));
            ThrowIfGiven(size, style, "union");
            return Part(part);
        }
        part = Source.Containers.Add(0, label);
        _unions.Add(members, part);
        SourceText output = Source.Elements;
        output.Write("union ");
        Ids(output, sets);
        End(output, label, size);
        if (!style.IsDefault) {
            Source.Tail.Write("style ");
            Ids(Source.Tail, sets);
            style.WriteTo(Source.Tail);
        }
        return Part(part);
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="InUnion(ReadOnlySpan{string}, string?, double?, MermaidStyle)"/>
    public VennPartBuilder InUnion(string[] sets, string? label = null, double? size = null, MermaidStyle style = default) {
        ArgumentNullException.ThrowIfNull(sets);
        return InUnion(new ReadOnlySpan<string>(sets), label, size, style);
    }

    private protected override void Start() {
        _unions.Clear();
        _sets = Texts = 0;
    }

    private static void ThrowIfGiven(double? size, MermaidStyle style, string kind) {
        if (size is not null || !style.IsDefault)
            throw new ArgumentException($"This {kind} is there already. Give its size and style where it is added first, and leave them out to go on with it.");
    }

    private void Ids(SourceText output, ReadOnlySpan<string> sets) {
        for (int index = 0; index < sets.Length; index++) {
            if (index > 0)
                output.Write(',');
            output.Write(Source.Names.Use(sets[index]).Id!);
        }
    }

    private void End(SourceText output, string? label, double? size) {
        if (label is not null)
            Label(output, label);
        if (size is { } number) {
            output.Write(':');
            SourceWriter.Number(output, number);
        }
        output.Write('\n');
        Source.Containers.EndHead();
    }

    internal static void Label(SourceText output, string label) {
        output.Write("[\"");
        SourceWriter.Required(output, label, TextPlace.Venn);
        output.Write("\"]");
    }

    private VennPartBuilder Part(int part) => BuilderParts.Open(ref _parts, this, part, static (diagram, part) => new VennPartBuilder(diagram, diagram.Source, part));
}

/// <summary>Adds texts in a part of a Venn diagram. <see cref="VennBuilder.InSet"/> and <see cref="VennBuilder.InUnion(ReadOnlySpan{string}, string?, double?, MermaidStyle)"/> return it.</summary>
public sealed class VennPartBuilder : MermaidBuilder {
    private readonly VennBuilder _diagram;

    internal VennPartBuilder(VennBuilder diagram, MermaidSource source, int container) : base(source) {
        _diagram = diagram;
        Container = container;
    }

    /// <summary>Adds a text in this part.</summary>
    /// <param name="text">The text, which may repeat.</param>
    /// <param name="color">Its colour, such as <c>0xE8F5E9</c>; the theme's when left out.</param>
    public VennPartBuilder Text(string text, RgbaColor? color = null) {
        ArgumentNullException.ThrowIfNull(text);
        MermaidStyle style = new() { Text = color };
        SourceText output = Source.Containers.Line(Container);
        int number = ++_diagram.Texts;
        output.Write("text t-");
        output.Write(number);
        VennBuilder.Label(output, text);
        output.Write('\n');
        if (color is not null) {
            Source.Tail.Write("style t-");
            Source.Tail.Write(number);
            style.WriteTo(Source.Tail);
        }
        return this;
    }

    /// <summary>Adds texts in this part.</summary>
    /// <param name="texts">The texts.</param>
    public VennPartBuilder Texts(params ReadOnlySpan<string> texts) {
        foreach (string text in texts)
            Text(text);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Texts(ReadOnlySpan{string})"/>
    public VennPartBuilder Texts(params string[] texts) {
        ArgumentNullException.ThrowIfNull(texts);
        return Texts(new ReadOnlySpan<string>(texts));
    }

    /// <summary>Adds a text for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="text">What an item shows.</param>
    public VennPartBuilder Texts<T>(IEnumerable<T> items, Func<T, string> text) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);
        foreach (T item in items)
            Text(text(item));
        return this;
    }
}
