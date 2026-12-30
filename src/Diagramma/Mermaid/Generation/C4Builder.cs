using Diagramma.Mermaid.Diagrams.C4;

namespace Diagramma.Mermaid;

/// <summary>
/// Builds a C4 diagram: people, systems, containers and components, in boundaries or deployment nodes, and how they relate. Start
/// with <see cref="MermaidDiagram.C4"/>.
/// </summary>
/// <remarks>
/// Everything is known by its name, and a relation may come before what it names. Mermaid fills rows in the order of the calls and
/// sets the boundaries under the elements around them. Name the arguments where several texts follow each other:
/// <c>Container("web", "Web shop", technology: "C#", description: "Takes orders")</c>.
/// </remarks>
/// <example><code>
/// var systems = MermaidDiagram.C4()
///     .Person("Customer")
///     .System("Shop", description: "Sells things")
///     .Relation("Customer", "Shop", "orders");
/// Console.WriteLine(systems.ToMermaid());
/// </code></example>
public sealed class C4Builder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(foot: "}\n");
    private readonly C4Builder _diagram;
    private readonly DiagramDirection _direction;
    private readonly int _shapesPerRow, _boundariesPerRow;
    private List<C4Builder?>? _boundaries;

    internal C4Builder(C4DiagramKind kind, DiagramDirection direction, int shapesPerRow, int boundariesPerRow) : base(Keyword(kind), s_syntax) {
        ArgumentOutOfRangeException.ThrowIfNegative(shapesPerRow);
        ArgumentOutOfRangeException.ThrowIfNegative(boundariesPerRow);
        _ = SourceWriter.DirectionName(direction);
        (_diagram, _direction, _shapesPerRow, _boundariesPerRow) = (this, direction, shapesPerRow, boundariesPerRow);
        Start();
    }

    private C4Builder(C4Builder diagram, int container) : base(diagram.Source) => (_diagram, base.Container) = (diagram, container);

    /// <summary>Adds a person.</summary>
    /// <param name="name">The name that relations use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="description">A sentence about it.</param>
    /// <param name="external">Whether it is outside of what the diagram is about, and drawn grey.</param>
    /// <exception cref="ArgumentException">There is something with this name already.</exception>
    public C4Builder Person(string name, MermaidLabel label = default, MermaidLabel description = default, bool external = false) => Add("Person", name, label, default, description, external, false);

    /// <summary>Adds several people who show their names.</summary>
    /// <param name="names">The names.</param>
    public C4Builder People(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Person(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="People(ReadOnlySpan{string})"/>
    public C4Builder People(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return People(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a person for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's person, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="description">A sentence about it; null for none.</param>
    public C4Builder People<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null, Func<T, string?>? description = null) =>
        Add("Person", items, name, label, null, description, false);

    /// <summary>Adds a software system.</summary>
    /// <inheritdoc cref="Person"/>
    public C4Builder System(string name, MermaidLabel label = default, MermaidLabel description = default, bool external = false) => Add("System", name, label, default, description, external, false);

    /// <summary>Adds a software system that is a database, drawn as a cylinder.</summary>
    /// <inheritdoc cref="Person"/>
    public C4Builder SystemDatabase(string name, MermaidLabel label = default, MermaidLabel description = default, bool external = false) => Add("SystemDb", name, label, default, description, external, false);

    /// <summary>Adds a software system that is a queue, drawn as a lying cylinder.</summary>
    /// <inheritdoc cref="Person"/>
    public C4Builder SystemQueue(string name, MermaidLabel label = default, MermaidLabel description = default, bool external = false) => Add("SystemQueue", name, label, default, description, external, false);

    /// <summary>Adds several software systems that show their names.</summary>
    /// <param name="names">The names.</param>
    public C4Builder Systems(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            System(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Systems(ReadOnlySpan{string})"/>
    public C4Builder Systems(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Systems(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a software system for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's system, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="description">A sentence about it; null for none.</param>
    public C4Builder Systems<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null, Func<T, string?>? description = null) =>
        Add("System", items, name, label, null, description, false);

    /// <summary>Adds a container: an application or a store that runs on its own.</summary>
    /// <param name="name">The name that relations use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="technology">What it is made with, such as <c>C#</c>.</param>
    /// <param name="description">A sentence about it.</param>
    /// <param name="external">Whether it is outside of what the diagram is about, and drawn grey.</param>
    /// <exception cref="ArgumentException">There is something with this name already.</exception>
    public new C4Builder Container(string name, MermaidLabel label = default, MermaidLabel technology = default, MermaidLabel description = default, bool external = false) =>
        Add("Container", name, label, technology, description, external, true);

    /// <summary>Adds a container that is a database, drawn as a cylinder.</summary>
    /// <inheritdoc cref="Container(string, MermaidLabel, MermaidLabel, MermaidLabel, bool)"/>
    public C4Builder ContainerDatabase(string name, MermaidLabel label = default, MermaidLabel technology = default, MermaidLabel description = default, bool external = false) =>
        Add("ContainerDb", name, label, technology, description, external, true);

    /// <summary>Adds a container that is a queue, drawn as a lying cylinder.</summary>
    /// <inheritdoc cref="Container(string, MermaidLabel, MermaidLabel, MermaidLabel, bool)"/>
    public C4Builder ContainerQueue(string name, MermaidLabel label = default, MermaidLabel technology = default, MermaidLabel description = default, bool external = false) =>
        Add("ContainerQueue", name, label, technology, description, external, true);

    /// <summary>Adds several containers that show their names.</summary>
    /// <param name="names">The names.</param>
    public C4Builder Containers(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Container(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Containers(ReadOnlySpan{string})"/>
    public C4Builder Containers(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Containers(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a container for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's container, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="technology">What it is made with; null for none.</param>
    /// <param name="description">A sentence about it; null for none.</param>
    public C4Builder Containers<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null, Func<T, string?>? technology = null, Func<T, string?>? description = null) =>
        Add("Container", items, name, label, technology, description, true);

    /// <summary>Adds a component: a part inside a container.</summary>
    /// <inheritdoc cref="Container(string, MermaidLabel, MermaidLabel, MermaidLabel, bool)"/>
    public C4Builder Component(string name, MermaidLabel label = default, MermaidLabel technology = default, MermaidLabel description = default, bool external = false) =>
        Add("Component", name, label, technology, description, external, true);

    /// <summary>Adds a component that is a database, drawn as a cylinder.</summary>
    /// <inheritdoc cref="Container(string, MermaidLabel, MermaidLabel, MermaidLabel, bool)"/>
    public C4Builder ComponentDatabase(string name, MermaidLabel label = default, MermaidLabel technology = default, MermaidLabel description = default, bool external = false) =>
        Add("ComponentDb", name, label, technology, description, external, true);

    /// <summary>Adds a component that is a queue, drawn as a lying cylinder.</summary>
    /// <inheritdoc cref="Container(string, MermaidLabel, MermaidLabel, MermaidLabel, bool)"/>
    public C4Builder ComponentQueue(string name, MermaidLabel label = default, MermaidLabel technology = default, MermaidLabel description = default, bool external = false) =>
        Add("ComponentQueue", name, label, technology, description, external, true);

    /// <summary>Adds several components that show their names.</summary>
    /// <param name="names">The names.</param>
    public C4Builder Components(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Component(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Components(ReadOnlySpan{string})"/>
    public C4Builder Components(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Components(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a component for each item.</summary>
    /// <inheritdoc cref="Containers{T}(IEnumerable{T}, Func{T, string}, Func{T, string}?, Func{T, string}?, Func{T, string}?)"/>
    public C4Builder Components<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null, Func<T, string?>? technology = null, Func<T, string?>? description = null) =>
        Add("Component", items, name, label, technology, description, true);

    /// <summary>Adds a boundary, a dashed box around what <paramref name="content"/> adds, or goes on with the one of this name.</summary>
    /// <param name="name">Its name, which is also its title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    /// <exception cref="ArgumentException">Something else has this name, or the boundary stands elsewhere.</exception>
    public C4Builder Boundary(string name, Action<C4Builder> content) => Boundary(name, default, content);

    /// <summary>Adds a boundary whose title is not its name, or goes on with the one of this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">The title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    /// <param name="type">What it is, such as <c>ENTERPRISE</c>, <c>SYSTEM</c> or <c>CONTAINER</c>; <c>system</c> when left out.</param>
    /// <param name="direction">Whether what stands in it fills rows or columns; as around it when left out.</param>
    /// <exception cref="ArgumentException">Something else has this name, or the boundary stands elsewhere or looks different.</exception>
    public C4Builder Boundary(string name, MermaidLabel label, Action<C4Builder> content, MermaidLabel type = default, DiagramDirection? direction = null) {
        ArgumentNullException.ThrowIfNull(content);
        content(InBoundary(name, label, type, direction));
        return this;
    }

    /// <summary>Adds a boundary for each item, for example for each group of a <c>GroupBy</c>.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's boundary, which is also its title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    public C4Builder Boundaries<T>(IEnumerable<T> items, Func<T, string> name, Action<C4Builder, T> content) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(content);
        foreach (T item in items)
            content(InBoundary(name(item)), item);
        return this;
    }

    /// <summary>The builder of a boundary, which is added if there is none of this name. It can be kept in a variable and used at any time.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">The title; its name when left out.</param>
    /// <param name="type">What it is, such as <c>ENTERPRISE</c>, <c>SYSTEM</c> or <c>CONTAINER</c>; <c>system</c> when left out.</param>
    /// <param name="direction">Whether what stands in it fills rows or columns; as around it when left out.</param>
    /// <returns>The boundary's builder, not this one.</returns>
    /// <exception cref="ArgumentException">Something else has this name, or the boundary stands elsewhere or looks different.</exception>
    public C4Builder InBoundary(string name, MermaidLabel label = default, MermaidLabel type = default, DiagramDirection? direction = null) =>
        Open("Boundary(", "boundary", name, label, type, default, direction);

    /// <summary>Adds a deployment node, a box for a machine or what runs on one, or goes on with the one of this name.</summary>
    /// <param name="name">Its name, which is also its title.</param>
    /// <param name="content">Adds what runs on it, with the builder it is given.</param>
    /// <exception cref="ArgumentException">Something else has this name, or the node stands elsewhere.</exception>
    public C4Builder DeploymentNode(string name, Action<C4Builder> content) => DeploymentNode(name, default, content);

    /// <summary>Adds a deployment node whose title is not its name, or goes on with the one of this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">The title.</param>
    /// <param name="content">Adds what runs on it, with the builder it is given.</param>
    /// <param name="type">What it is, such as <c>Ubuntu 24.04</c>; <c>node</c> when left out.</param>
    /// <param name="description">A sentence about it.</param>
    /// <param name="direction">Whether what stands in it fills rows or columns; as around it when left out.</param>
    /// <exception cref="ArgumentException">Something else has this name, or the node stands elsewhere or looks different.</exception>
    public C4Builder DeploymentNode(string name, MermaidLabel label, Action<C4Builder> content, MermaidLabel type = default, MermaidLabel description = default, DiagramDirection? direction = null) {
        ArgumentNullException.ThrowIfNull(content);
        content(InDeploymentNode(name, label, type, description, direction));
        return this;
    }

    /// <summary>The builder of a deployment node, which is added if there is none of this name. It can be kept in a variable and used at any time.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">The title; its name when left out.</param>
    /// <param name="type">What it is, such as <c>Ubuntu 24.04</c>; <c>node</c> when left out.</param>
    /// <param name="description">A sentence about it.</param>
    /// <param name="direction">Whether what stands in it fills rows or columns; as around it when left out.</param>
    /// <returns>The node's builder, not this one.</returns>
    /// <exception cref="ArgumentException">Something else has this name, or the node stands elsewhere or looks different.</exception>
    public C4Builder InDeploymentNode(string name, MermaidLabel label = default, MermaidLabel type = default, MermaidLabel description = default, DiagramDirection? direction = null) =>
        Open("Deployment_Node(", "deployment node", name, label, type, description, direction);

    /// <summary>Adds a relation.</summary>
    /// <param name="from">The name of what it starts from.</param>
    /// <param name="to">The name of what it leads to.</param>
    /// <param name="label">What the first does with the second, such as <c>Orders</c>.</param>
    /// <param name="technology">How, such as <c>HTTPS</c>.</param>
    /// <param name="kind">Where its arrowheads are.</param>
    public C4Builder Relation(string from, string to, MermaidLabel label = default, MermaidLabel technology = default, C4RelationKind kind = C4RelationKind.OneWay) {
        string word = kind switch {
            C4RelationKind.OneWay => "Rel(",
            C4RelationKind.TwoWay => "BiRel(",
            C4RelationKind.Back => "Rel_Back(",
            C4RelationKind.Up => "Rel_Up(",
            C4RelationKind.Down => "Rel_Down(",
            C4RelationKind.Left => "Rel_Left(",
            C4RelationKind.Right => "Rel_Right(",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        SourceText output = Pair(word, from, to, Source.Steps);
        output.Write(", ");
        Text(output, label);
        if (technology.Text is not null) {
            output.Write(", ");
            Text(output, technology);
        }
        output.Write(")\n");
        return this;
    }

    /// <summary>Adds a relation for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="from">The name of what an item's relation starts from.</param>
    /// <param name="to">The name of what it leads to.</param>
    /// <param name="label">What the first does with the second; null for nothing.</param>
    /// <param name="technology">How; null for nothing.</param>
    /// <param name="kind">Where their arrowheads are.</param>
    public C4Builder Relations<T>(IEnumerable<T> items, Func<T, string> from, Func<T, string> to, Func<T, string?>? label = null, Func<T, string?>? technology = null, C4RelationKind kind = C4RelationKind.OneWay) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        foreach (T item in items)
            Relation(from(item), to(item), label?.Invoke(item), technology?.Invoke(item), kind);
        return this;
    }

    /// <summary>Gives elements or boundaries colours. A later style adds to an earlier one.</summary>
    /// <param name="style">The colours. A C4 diagram has no widths, dashes or bold text of its own.</param>
    /// <param name="names">The names.</param>
    public C4Builder Style(MermaidStyle style, params ReadOnlySpan<string> names) {
        if (style.IsDefault)
            return this;
        CheckColors(style);
        foreach (string name in names) {
            string id = Source.Names.Use(name).Id!;
            SourceText output = Source.Tail;
            output.Write("UpdateElementStyle(");
            output.Write(id);
            Color(output, "bgColor", style.Fill);
            Color(output, "fontColor", style.Text);
            Color(output, "borderColor", style.Stroke);
            output.Write(")\n");
        }
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Style(MermaidStyle, ReadOnlySpan{string})"/>
    public C4Builder Style(MermaidStyle style, params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Style(style, new ReadOnlySpan<string>(names));
    }

    /// <summary>Changes how the relations from one element to another look.</summary>
    /// <param name="from">The name of what they start from.</param>
    /// <param name="to">The name of what they lead to.</param>
    /// <param name="style">The colours of the line and the text.</param>
    /// <param name="moveX">How far their text moves to the right, in pixels.</param>
    /// <param name="moveY">How far their text moves down, in pixels.</param>
    public C4Builder RelationStyle(string from, string to, MermaidStyle style = default, int moveX = 0, int moveY = 0) {
        CheckColors(style);
        if (style.Fill is not null)
            throw new ArgumentException("A relation has no fill; use Stroke for the line and Text for the text.", nameof(style));
        if (style.IsDefault && moveX == 0 && moveY == 0)
            return this;
        SourceText output = Pair("UpdateRelStyle(", from, to, Source.Tail);
        Color(output, "textColor", style.Text);
        Color(output, "lineColor", style.Stroke);
        Move(output, "offsetX", moveX);
        Move(output, "offsetY", moveY);
        output.Write(")\n");
        return this;
    }

    private protected override string Missing => "with a method such as Person, System, Container or Boundary.";

    private protected override void Start() {
        if (_direction != DiagramDirection.TopToBottom) {
            Source.Elements.Write("direction ");
            Source.Elements.Write(SourceWriter.DirectionName(_direction));
            Source.Elements.Write('\n');
        }
        if (_shapesPerRow == 0 && _boundariesPerRow == 0)
            return;
        SourceText output = Source.Tail;
        output.Write("UpdateLayoutConfig(\""); // zero is what Mermaid leaves as it is
        output.Write(_shapesPerRow);
        output.Write("\", \"");
        output.Write(_boundariesPerRow);
        output.Write("\")\n");
    }

    private static string Keyword(C4DiagramKind kind) => kind switch {
        C4DiagramKind.Context => "C4Context\n",
        C4DiagramKind.Container => "C4Container\n",
        C4DiagramKind.Component => "C4Component\n",
        C4DiagramKind.Dynamic => "C4Dynamic\n",
        C4DiagramKind.Deployment => "C4Deployment\n",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private C4Builder Add(string macro, string name, MermaidLabel label, MermaidLabel technology, MermaidLabel description, bool external, bool hasTechnology) {
        Source.Containers.Check(base.Container);
        string id = Source.Names.Declare(name).Id!;
        SourceText output = Source.Containers.Line(base.Container);
        output.Write(macro);
        output.Write(external ? "_Ext(" : "(");
        output.Write(id);
        output.Write(", ");
        Text(output, label.Text is null ? name : label);
        bool described = !string.IsNullOrEmpty(description.Text);
        if (hasTechnology && (described || !string.IsNullOrEmpty(technology.Text)))
            Optional(output, technology);
        if (described)
            Optional(output, description);
        output.Write(")\n");
        return this;
    }

    private C4Builder Add<T>(string macro, IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label, Func<T, string?>? technology, Func<T, string?>? description, bool hasTechnology) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items)
            Add(macro, name(item), label?.Invoke(item), technology?.Invoke(item), description?.Invoke(item), false, hasTechnology);
        return this;
    }

    private C4Builder Open(string macro, string kind, string name, MermaidLabel label, MermaidLabel type, MermaidLabel description, DiagramDirection? direction) {
        string? inner = direction is { } given ? SourceWriter.DirectionName(given) : null;
        // What a later call has to repeat or leave out; the last bit tells the two kinds apart.
        int look = type.Text is null && description.Text is null && direction is null ? 0 : HashCode.Combine(type.Text, type.IsMarkdown, description.Text, description.IsMarkdown, direction) | 2;
        int trait = (look & ~1) | (macro[0] == 'B' ? 0 : 1);
        Source.Containers.Check(base.Container);
        ref NameEntry entry = ref Source.Names.Use(name);
        if (entry.Number > 0) {
            Source.Containers.CheckSame(entry.Number, base.Container, kind, name, label.Text, label.IsMarkdown, direction: null);
            int there = Source.Containers[entry.Number].Trait;
            if (((there ^ trait) & 1) != 0 || (look != 0 && there != trait))
                throw new ArgumentException($"'{ControlText.Visible(name)}' was added as something else, or with another type, description or direction. Leave them out to go on with it.", nameof(name));
        }
        else {
            entry = ref Source.Names.Declare(name);
            MermaidLabel title = label.Text is null ? name : label;
            entry.Number = Source.Containers.Add(base.Container, title.Text, title.IsMarkdown, trait, needsContent: true);
            SourceText output = Source.Elements;
            output.Write(macro);
            output.Write(entry.Id!);
            output.Write(", ");
            Text(output, title);
            bool described = !string.IsNullOrEmpty(description.Text);
            if (type.Text is not null || described)
                Optional(output, type.Text is null ? "node" : type);
            if (described)
                Optional(output, description);
            output.Write(") {\n");
            Source.Containers.EndHead(inner);
        }
        return BuilderParts.Open(ref _diagram._boundaries, _diagram, entry.Number, static (diagram, part) => new C4Builder(diagram, part));
    }

    private SourceText Pair(string macro, string from, string to, SourceText output) {
        string source = Source.Names.Use(from).Id!, target = Source.Names.Use(to).Id!;
        output.Write(macro);
        output.Write(source);
        output.Write(", ");
        output.Write(target);
        return output;
    }

    private static void Optional(SourceText output, MermaidLabel text) {
        output.Write(", ");
        if (string.IsNullOrEmpty(text.Text))
            output.Write("\"\"");
        else
            Text(output, text);
    }

    private static void Text(SourceText output, MermaidLabel text) => SourceWriter.Quoted(output, text.Text ?? "", text.IsMarkdown, TextPlace.Item);

    private static void CheckColors(in MermaidStyle style) {
        if (style.StrokeWidth > 0 || style.Dashed || style.Bold)
            throw new ArgumentException("A C4 diagram has only colours: Fill, Stroke and Text.", nameof(style));
    }

    private static void Color(SourceText output, string name, RgbaColor? color) {
        if (color is not { } value)
            return;
        output.Write(", $");
        output.Write(name);
        output.Write("=\"");
        MermaidStyle.WriteColor(output, value);
        output.Write('"');
    }

    private static void Move(SourceText output, string name, int pixels) {
        if (pixels == 0)
            return;
        output.Write(", $");
        output.Write(name);
        output.Write("=\"");
        output.Write(pixels);
        output.Write('"');
    }
}
