namespace Diagramma.Mermaid;

/// <summary>Builds a state diagram: states, and the transitions between them. Start with <see cref="MermaidDiagram.StateDiagram"/>.</summary>
/// <remarks>
/// States are known by their name. A transition may come before the states it names, but each of them has to be added before the
/// diagram is written. Each composite state has a builder of its own, and the one a state is added with decides where it stands.
/// </remarks>
/// <example><code>
/// var order = MermaidDiagram.StateDiagram()
///     .Start("Open")
///     .Path("Open", "Paid", "Sent")
///     .End("Sent");
/// Console.WriteLine(order.ToMermaid());
/// </code></example>
public sealed class StateDiagramBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(foot: "}\n", words: ["state", "as", "scale", "hide", "left", "right"]);
    private readonly StateDiagramBuilder _diagram;
    private readonly DiagramDirection _direction;
    private List<StateDiagramBuilder?>? _composites;

    internal StateDiagramBuilder(DiagramDirection direction) : base("stateDiagram-v2\ndirection ", s_syntax) {
        _diagram = this;
        _direction = direction;
        Start();
    }

    private StateDiagramBuilder(StateDiagramBuilder diagram, int container) : base(diagram.Source) {
        _diagram = diagram;
        Container = container;
    }

    /// <summary>Adds a state.</summary>
    /// <param name="name">The name that transitions use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <exception cref="ArgumentException">There is a state with this name already.</exception>
    public StateDiagramBuilder State(string name, string? label = null) {
        Source.Containers.Check(Container);
        string id = Source.Names.Declare(name).Id!;
        SourceText output = Source.Containers.Line(Container);
        label ??= name;
        if (id != label) {
            WriteLabel(output, label);
            output.Write(" as ");
        }
        output.Write(id);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds several states that show their names.</summary>
    /// <param name="names">The names.</param>
    public StateDiagramBuilder States(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            State(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="States(ReadOnlySpan{string})"/>
    public StateDiagramBuilder States(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return States(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a point where the conditions on the transitions decide how it goes on, drawn as a small diamond without a text.</summary>
    /// <param name="name">The name that transitions use.</param>
    public StateDiagramBuilder Choice(string name) => Point(name, " <<choice>>\n");

    /// <summary>Adds a bar where one transition becomes several at once.</summary>
    /// <param name="name">The name that transitions use.</param>
    public StateDiagramBuilder Fork(string name) => Point(name, " <<fork>>\n");

    /// <summary>Adds a bar where several transitions become one.</summary>
    /// <param name="name">The name that transitions use.</param>
    public StateDiagramBuilder Join(string name) => Point(name, " <<join>>\n");

    /// <summary>Adds a composite state, which has the states that <paramref name="content"/> adds in it, or goes on with the one of this name.</summary>
    /// <param name="name">The name that transitions use, which is also its title.</param>
    /// <param name="content">Adds the states in it, with the builder it is given.</param>
    /// <param name="direction">The direction inside it; the diagram's when left out.</param>
    /// <exception cref="ArgumentException">A plain state has this name, or the composite state stands elsewhere or has another direction.</exception>
    public StateDiagramBuilder Composite(string name, Action<StateDiagramBuilder> content, DiagramDirection? direction = null) => Composite(name, null, content, direction);

    /// <summary>Adds a composite state whose title is not its name, or goes on with the one of this name.</summary>
    /// <param name="name">The name that transitions use.</param>
    /// <param name="label">The title; its name when null.</param>
    /// <param name="content">Adds the states in it, with the builder it is given.</param>
    /// <param name="direction">The direction inside it; the diagram's when left out.</param>
    /// <exception cref="ArgumentException">A plain state has this name, or the composite state stands elsewhere or has another title or direction.</exception>
    public StateDiagramBuilder Composite(string name, string? label, Action<StateDiagramBuilder> content, DiagramDirection? direction = null) {
        ArgumentNullException.ThrowIfNull(content);
        content(InComposite(name, label, direction));
        return this;
    }

    /// <summary>The builder of a composite state, which is added if there is none of this name. It can be kept in a variable and used at any time.</summary>
    /// <param name="name">The name that transitions use.</param>
    /// <param name="label">The title; its name when left out.</param>
    /// <param name="direction">The direction inside it; the diagram's when left out.</param>
    /// <returns>The composite state's builder, not this one.</returns>
    /// <exception cref="ArgumentException">A plain state has this name, or the composite state stands elsewhere or has another title or direction.</exception>
    public StateDiagramBuilder InComposite(string name, string? label = null, DiagramDirection? direction = null) {
        string? inner = direction is { } given ? SourceWriter.DirectionName(given) : null;
        Source.Containers.Check(Container);
        ref NameEntry entry = ref Source.Names.Use(name);
        if (entry.Number > 0) {
            Source.Containers.CheckSame(entry.Number, Container, "composite state", name, label, isMarkdown: false, direction);
            return Open(entry.Number);
        }
        entry = ref Source.Names.Declare(name);
        int index = Source.Containers.Add(Container, label ?? name, trait: SourceContainers.Trait(direction));
        entry.Number = index;
        SourceText output = Source.Elements;
        WriteLabel(output, label ?? name);
        output.Write(" as ");
        output.Write(entry.Id!);
        output.Write(" {\n");
        Source.Containers.EndHead(inner);
        return Open(index);
    }

    /// <summary>Begins another region of a composite state: what is added from here on runs at the same time as the states before.</summary>
    /// <exception cref="InvalidOperationException">This is not the builder of a composite state.</exception>
    public StateDiagramBuilder Region() {
        if (Container == 0)
            throw new InvalidOperationException("Only a composite state has regions.");
        Source.Containers.Line(Container).Write("--\n");
        return this;
    }

    /// <summary>Draws the arrow from the dot where this diagram or composite state starts.</summary>
    /// <param name="name">The first state.</param>
    /// <param name="label">The text on the arrow.</param>
    public StateDiagramBuilder Start(string name, string? label = null) {
        Source.Containers.Check(Container);
        string id = Source.Names.Use(name).Id!;
        SourceText output = Source.Containers.Line(Container);
        output.Write("[*] --> ");
        output.Write(id);
        WriteText(output, label);
        return this;
    }

    /// <summary>Draws an arrow to the ringed dot where this diagram or composite state ends.</summary>
    /// <param name="name">A last state.</param>
    /// <param name="label">The text on the arrow.</param>
    public StateDiagramBuilder End(string name, string? label = null) {
        Source.Containers.Check(Container);
        string id = Source.Names.Use(name).Id!;
        SourceText output = Source.Containers.Line(Container);
        output.Write(id);
        output.Write(" --> [*]");
        WriteText(output, label);
        return this;
    }

    /// <summary>Adds a transition.</summary>
    /// <param name="from">The name of the state it leaves.</param>
    /// <param name="to">The name of the state it enters.</param>
    /// <param name="label">What causes it.</param>
    public StateDiagramBuilder Transition(string from, string to, string? label = null) {
        string source = Source.Names.Use(from).Id!, target = Source.Names.Use(to).Id!;
        SourceText output = Source.Steps;
        output.Write(source);
        output.Write(" --> ");
        output.Write(target);
        WriteText(output, label);
        return this;
    }

    /// <summary>Goes through states one after the other: <c>Path("Draft", "Sent", "Paid")</c> is a transition from Draft to Sent and one from Sent to Paid.</summary>
    /// <param name="names">
    /// The names of states. This is the one call that adds what is not there yet: such a name becomes a state here that shows its
    /// name. What is there already keeps its label and place.
    /// </param>
    public StateDiagramBuilder Path(params ReadOnlySpan<string> names) {
        string? last = null;
        foreach (string name in names) {
            if ((Source.Names.Use(name).State & NameState.Declared) == 0)
                State(name);
            if (last is not null)
                Transition(last, name);
            last = name;
        }
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Path(ReadOnlySpan{string})"/>
    public StateDiagramBuilder Path(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Path(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a transition for each item.</summary>
    /// <param name="items">The items, for example the rows of a transition table.</param>
    /// <param name="from">The name of the state an item's transition leaves.</param>
    /// <param name="to">The name of the state it enters.</param>
    /// <param name="label">What causes it; null for no text.</param>
    public StateDiagramBuilder Transitions<T>(IEnumerable<T> items, Func<T, string> from, Func<T, string> to, Func<T, string?>? label = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        foreach (T item in items)
            Transition(from(item), to(item), label?.Invoke(item));
        return this;
    }

    /// <summary>Adds a note left of a state.</summary>
    /// <param name="name">The state.</param>
    /// <param name="text">The note.</param>
    public StateDiagramBuilder NoteLeft(string name, string text) => Note("note left of ", name, text);

    /// <summary>Adds a note right of a state.</summary>
    /// <param name="name">The state.</param>
    /// <param name="text">The note.</param>
    public StateDiagramBuilder NoteRight(string name, string text) => Note("note right of ", name, text);

    /// <summary>Makes a state a link.</summary>
    /// <param name="name">The state.</param>
    /// <param name="url">
    /// Where it leads. It is checked as the SVG writer checks links: an address that is not http, https, mailto or relative,
    /// such as <c>javascript:</c> in any spelling or encoding, is written as <c>about:blank</c>, as Mermaid's own sanitizer does.
    /// </param>
    /// <param name="tooltip">What a browser shows when the pointer rests on it. Mermaid needs one; the URL when left out.</param>
    /// <remarks>A state diagram has no target: a browser opens the link as the page decides.</remarks>
    public StateDiagramBuilder Link(string name, string url, string? tooltip = null) {
        ArgumentNullException.ThrowIfNull(url);
        string id = Source.Names.Use(name).Id!;
        SourceText output = Source.Steps;
        output.Write("click ");
        output.Write(id);
        output.Write(' ');
        SourceLinks.Quoted(output, url);
        output.Write(' ');
        if (tooltip is null) {
            output.Write('"');
            SourceLinks.Write(output, url);
            output.Write('"');
        }
        else {
            SourceWriter.Quoted(output, tooltip, isMarkdown: false, TextPlace.State);
        }

        output.Write('\n');
        return this;
    }

    /// <summary>Gives states colours. A later style adds to an earlier one.</summary>
    /// <param name="style">The colours and lines.</param>
    /// <param name="names">Their names.</param>
    public StateDiagramBuilder Style(MermaidStyle style, params ReadOnlySpan<string> names) {
        BuilderParts.Style(Source, style, names);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Style(MermaidStyle, ReadOnlySpan{string})"/>
    public StateDiagramBuilder Style(MermaidStyle style, params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Style(style, new ReadOnlySpan<string>(names));
    }

    private protected override string Missing => "with State, Path, Choice, Fork, Join or Composite.";

    private protected override void Start() {
        Source.Elements.Write(SourceWriter.DirectionName(_direction));
        Source.Elements.Write('\n');
    }

    private StateDiagramBuilder Open(int container) =>
        BuilderParts.Open(ref _diagram._composites, _diagram, container, static (diagram, part) => new StateDiagramBuilder(diagram, part));

    private StateDiagramBuilder Point(string name, string kind) {
        Source.Containers.Check(Container);
        string id = Source.Names.Declare(name).Id!;
        SourceText output = Source.Containers.Line(Container);
        output.Write("state ");
        output.Write(id);
        output.Write(kind);
        return this;
    }

    private StateDiagramBuilder Note(string place, string name, string text) {
        ArgumentNullException.ThrowIfNull(text);
        string id = Source.Names.Use(name).Id!;
        SourceText output = Source.Steps;
        output.Write(place);
        output.Write(id);
        WriteText(output, text.Length == 0 ? " " : text);
        return this;
    }

    private static void WriteLabel(SourceText output, string label) {
        output.Write("state \"");
        SourceWriter.Text(output, label.Length == 0 ? " " : label, TextPlace.State);
        output.Write('"');
    }

    private static void WriteText(SourceText output, string? text) {
        if (!string.IsNullOrEmpty(text)) {
            output.Write(" : ");
            SourceWriter.Text(output, text, TextPlace.State);
        }
        output.Write('\n');
    }
}
