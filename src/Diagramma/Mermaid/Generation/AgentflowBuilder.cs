using System.Buffers;
using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Mermaid;

/// <summary>Builds an agentflow: agents, the steps they take, and the tools and documents they use. Start with <see cref="MermaidDiagram.Agentflow"/>.</summary>
/// <remarks>
/// Everything is known by its name, and an edge may come before what it names. A step stands in the flow that it is added with,
/// whatever names it elsewhere.
/// </remarks>
/// <example><code>
/// var agent = MermaidDiagram.Agentflow()
///     .Input("Question")
///     .Tool("Search")
///     .Path("Question", "Search", "Answer");
/// Console.WriteLine(agent.ToMermaid());
/// </code></example>
public sealed class AgentflowBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(foot: "end\n", words: ["agentflow", "flow", "global", "connector", "connectors"]);
    private static readonly SearchValues<char> s_letters = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");
    private readonly AgentflowBuilder _diagram;
    private readonly DiagramDirection _direction;
    private readonly List<string> _collapsed = []; // what is still to be checked
    private List<AgentflowBuilder?>? _flows;
    private int _edges;

    internal AgentflowBuilder(DiagramDirection direction) : base("agentflow ", s_syntax) {
        (_diagram, _direction) = (this, direction);
        Start();
    }

    private AgentflowBuilder(AgentflowBuilder diagram, int container) : base(diagram.Source) => (_diagram, Container) = (diagram, container);

    /// <summary>Adds an input: data that enters the workflow.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="value">The value it has. Not drawn.</param>
    /// <param name="example">A value it could have. Not drawn.</param>
    /// <exception cref="ArgumentException">There is something with this name already.</exception>
    public AgentflowBuilder Input(string name, MermaidLabel label = default, string? value = null, string? example = null) =>
        Node("input", name, label, ("value", value), ("example", example));

    /// <summary>Adds several inputs that show their names.</summary>
    /// <param name="names">The names.</param>
    public AgentflowBuilder Inputs(params ReadOnlySpan<string> names) => Nodes("input", names);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Inputs(ReadOnlySpan{string})"/>
    public AgentflowBuilder Inputs(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Inputs(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds an input for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's input, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public AgentflowBuilder Inputs<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null) => Nodes("input", items, name, label);

    /// <summary>Adds a task: work that an agent does.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <exception cref="ArgumentException">There is something with this name already.</exception>
    public AgentflowBuilder Task(string name, MermaidLabel label = default) =>
        Node("task", name, label);

    /// <summary>Adds several tasks that show their names.</summary>
    /// <param name="names">The names.</param>
    public AgentflowBuilder Tasks(params ReadOnlySpan<string> names) => Nodes("task", names);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Tasks(ReadOnlySpan{string})"/>
    public AgentflowBuilder Tasks(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Tasks(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a task for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's task, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public AgentflowBuilder Tasks<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null) => Nodes("task", items, name, label);

    /// <summary>Adds a tool: a function or a service that an agent calls.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="parameters">What it takes, for example <c>city :: String</c>. Not drawn.</param>
    /// <param name="returns">What it returns. Not drawn.</param>
    /// <param name="connector">What it is bound to: a connector, <c>connector.capability</c> or an address. Not drawn.</param>
    /// <exception cref="ArgumentException">There is something with this name already.</exception>
    public AgentflowBuilder Tool(string name, MermaidLabel label = default, string? parameters = null, string? returns = null, string? connector = null) =>
        Node("tool", name, label, ("params", parameters), ("returns", returns), ("connectorRef", connector));

    /// <summary>Adds several tools that show their names.</summary>
    /// <param name="names">The names.</param>
    public AgentflowBuilder Tools(params ReadOnlySpan<string> names) => Nodes("tool", names);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Tools(ReadOnlySpan{string})"/>
    public AgentflowBuilder Tools(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Tools(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a tool for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's tool, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public AgentflowBuilder Tools<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null) => Nodes("tool", items, name, label);

    /// <summary>Adds a decision: a point where the way splits.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <exception cref="ArgumentException">There is something with this name already.</exception>
    public AgentflowBuilder Decision(string name, MermaidLabel label = default) =>
        Node("decision", name, label);

    /// <summary>Adds several decisions that show their names.</summary>
    /// <param name="names">The names.</param>
    public AgentflowBuilder Decisions(params ReadOnlySpan<string> names) => Nodes("decision", names);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Decisions(ReadOnlySpan{string})"/>
    public AgentflowBuilder Decisions(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Decisions(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a decision for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's decision, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public AgentflowBuilder Decisions<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null) => Nodes("decision", items, name, label);

    /// <summary>Adds a reference: material that an agent looks things up in.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <exception cref="ArgumentException">There is something with this name already.</exception>
    public AgentflowBuilder Reference(string name, MermaidLabel label = default) =>
        Node("refdoc", name, label);

    /// <summary>Adds several references that show their names.</summary>
    /// <param name="names">The names.</param>
    public AgentflowBuilder References(params ReadOnlySpan<string> names) => Nodes("refdoc", names);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="References(ReadOnlySpan{string})"/>
    public AgentflowBuilder References(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return References(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a reference for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's reference, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public AgentflowBuilder References<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null) => Nodes("refdoc", items, name, label);

    /// <summary>Adds an action: a step that changes something outside, such as sending or publishing.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="connector">What it is bound to: a connector, <c>connector.capability</c> or an address. Not drawn.</param>
    /// <exception cref="ArgumentException">There is something with this name already.</exception>
    public AgentflowBuilder Action(string name, MermaidLabel label = default, string? connector = null) =>
        Node("action", name, label, ("connectorRef", connector));

    /// <summary>Adds several actions that show their names.</summary>
    /// <param name="names">The names.</param>
    public AgentflowBuilder Actions(params ReadOnlySpan<string> names) => Nodes("action", names);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Actions(ReadOnlySpan{string})"/>
    public AgentflowBuilder Actions(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Actions(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds an action for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's action, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public AgentflowBuilder Actions<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null) => Nodes("action", items, name, label);

    /// <summary>Adds a connector: a system outside that tools talk to.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="protocol">How it is reached, for example <c>http</c>. Not drawn.</param>
    /// <param name="endpoint">Where it is. Not drawn.</param>
    /// <exception cref="ArgumentException">There is something with this name already.</exception>
    public AgentflowBuilder Connector(string name, MermaidLabel label = default, string? protocol = null, string? endpoint = null) {
        SourceText output = Item("connector ", name, label);
        Data(output, null, ("protocol", protocol), ("endpoint", endpoint));
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a flow, a titled box around the steps of an agent or a part of the work, or goes on with the one of this name.</summary>
    /// <param name="name">The name that edges use, and the title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    /// <param name="direction">The direction inside it; the diagram's when left out.</param>
    /// <exception cref="ArgumentException">Something else has this name, or the flow stands elsewhere or has another direction.</exception>
    public AgentflowBuilder Flow(string name, Action<AgentflowBuilder> content, DiagramDirection? direction = null) => Flow(name, default, content, direction);

    /// <summary>Adds a flow whose title is not its name, or goes on with the one of this name.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">The title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    /// <param name="direction">The direction inside it; the diagram's when left out.</param>
    /// <exception cref="ArgumentException">Something else has this name, or the flow stands elsewhere or has another title or direction.</exception>
    public AgentflowBuilder Flow(string name, MermaidLabel label, Action<AgentflowBuilder> content, DiagramDirection? direction = null) {
        ArgumentNullException.ThrowIfNull(content);
        content(InFlow(name, label, direction));
        return this;
    }

    /// <summary>Adds a flow for each item, for example for each agent.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's flow, which is also its title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    public AgentflowBuilder Flows<T>(IEnumerable<T> items, Func<T, string> name, Action<AgentflowBuilder, T> content) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(content);
        foreach (T item in items)
            content(InFlow(name(item)), item);
        return this;
    }

    /// <summary>
    /// The builder of a flow, which is added if there is none of this name. It can be kept in a variable and used at any time,
    /// for example in a loop or after an <c>await</c>.
    /// </summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">The title; its name when left out.</param>
    /// <param name="direction">The direction inside it; the diagram's when left out.</param>
    /// <returns>The flow's builder, not this one.</returns>
    /// <exception cref="ArgumentException">Something else has this name, or the flow stands elsewhere or has another title or direction.</exception>
    public AgentflowBuilder InFlow(string name, MermaidLabel label = default, DiagramDirection? direction = null) {
        string? inner = direction is { } given ? SourceWriter.DirectionName(given) : null;
        Source.Containers.Check(Container);
        ref NameEntry entry = ref Source.Names.Use(name);
        if (entry.Number > 0)
            Source.Containers.CheckSame(entry.Number, Container, "flow", name, label.Text, label.IsMarkdown, direction);
        else {
            entry = ref Source.Names.Declare(name);
            string title = label.Text ?? name;
            entry.Number = Source.Containers.Add(Container, title, label.IsMarkdown, SourceContainers.Trait(direction));
            SourceText output = Source.Elements;
            output.Write("flow ");
            output.Write(entry.Id!);
            Title(output, title, label.IsMarkdown);
            output.Write('\n');
            Source.Containers.EndHead(inner);
        }
        return BuilderParts.Open(ref _diagram._flows, _diagram, entry.Number, static (diagram, part) => new AgentflowBuilder(diagram, part));
    }

    /// <summary>Draws flows as one box each, without what stands in them. Their edges from and to the outside stay.</summary>
    /// <param name="names">The names of the flows.</param>
    public AgentflowBuilder Collapse(params ReadOnlySpan<string> names) {
        foreach (string name in names) {
            SourceText output = Source.Tail;
            output.Write(Source.Names.Use(name).Id!);
            output.Write("@{ view: collapsed }\n");
            _diagram._collapsed.Add(name);
        }
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Collapse(ReadOnlySpan{string})"/>
    public AgentflowBuilder Collapse(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Collapse(new ReadOnlySpan<string>(names));
    }

    /// <summary>
    /// Says more of a step, a connector or a flow, for example the <c>model</c> and the <c>instruction</c> of an agent. It is not
    /// drawn; programs that read the diagram find it.
    /// </summary>
    /// <param name="name">What it is about.</param>
    /// <param name="values">The values by their keys.</param>
    /// <exception cref="ArgumentException">A key is empty, comes twice, or is one that says how something is drawn.</exception>
    public AgentflowBuilder Metadata(string name, params ReadOnlySpan<(string Key, string Value)> values) {
        for (int at = 0; at < values.Length; at++) {
            (string key, string value) = values[at];
            ArgumentException.ThrowIfNullOrWhiteSpace(key, nameof(values));
            ArgumentNullException.ThrowIfNull(value, nameof(values));
            if (key is "shape" or "label" or "labelType" or "view" or "__proto__" or "constructor" or "prototype")
                throw new ArgumentException($"Mermaid reads the key '{key}' itself or leaves it out.", nameof(values));
            foreach ((string other, _) in values[..at]) {
                if (key == other)
                    throw new ArgumentException($"The key '{ControlText.Visible(key)}' is there twice.", nameof(values));
            }
        }
        string id = Source.Names.Use(name).Id!;
        if (values.IsEmpty)
            return this;
        SourceText output = Source.Tail;
        output.Write(id);
        Data(output, null, values!);
        output.Write('\n');
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Metadata(string, ReadOnlySpan{ValueTuple{string, string}})"/>
    public AgentflowBuilder Metadata(string name, params (string Key, string Value)[] values) {
        ArgumentNullException.ThrowIfNull(values);
        return Metadata(name, new ReadOnlySpan<(string Key, string Value)>(values));
    }

    /// <summary>Adds an edge: control or data goes from one to the other.</summary>
    /// <param name="from">The name of the step, connector or flow it leaves.</param>
    /// <param name="to">The name of the one it enters.</param>
    /// <param name="label">The text on it.</param>
    /// <param name="length">How many ranks it spans at least.</param>
    /// <param name="style">The colour and width of its line, and the colour of its text.</param>
    public AgentflowBuilder Edge(string from, string to, MermaidLabel label = default, int length = 1, MermaidStyle style = default) => Line(from, to, label, new() { Length = length, Style = style });

    /// <summary>Adds the way that is taken when a step fails, a line that ends in a cross.</summary>
    /// <inheritdoc cref="Edge"/>
    public AgentflowBuilder Failure(string from, string to, MermaidLabel label = default, int length = 1, MermaidStyle style = default) => Line(from, to, label, new() { End = FlowchartArrowHead.Cross, Length = length, Style = style });

    /// <summary>Adds a dotted line from a step to what it looks things up in.</summary>
    /// <param name="from">The name of the step.</param>
    /// <param name="to">The name of what it consults.</param>
    /// <param name="label">The text on it.</param>
    /// <param name="length">How many ranks it spans at least.</param>
    /// <param name="style">The colour and width of its line, and the colour of its text.</param>
    public AgentflowBuilder Consults(string from, string to, MermaidLabel label = default, int length = 1, MermaidStyle style = default) => Line(from, to, label, new() { Line = FlowchartEdgeStroke.Dotted, End = FlowchartArrowHead.None, Length = length, Style = style });

    /// <summary>Connects steps one after the other: <c>Path("Read", "Think", "Answer")</c> is an edge from Read to Think and one from Think to Answer.</summary>
    /// <param name="names">
    /// The names of steps, connectors or flows. This is the one call that adds what is not there yet: such a name becomes a task here
    /// that shows its name. What is there already stays as it is.
    /// </param>
    public AgentflowBuilder Path(params ReadOnlySpan<string> names) {
        string? last = null;
        foreach (string name in names) {
            if ((Source.Names.Use(name).State & NameState.Declared) == 0)
                Task(name);
            if (last is not null)
                Edge(last, name);
            last = name;
        }
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Path(ReadOnlySpan{string})"/>
    public AgentflowBuilder Path(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Path(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds an edge for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="from">The name of what an item's edge leaves.</param>
    /// <param name="to">The name of what it enters.</param>
    /// <param name="label">The text on it; null for none.</param>
    public AgentflowBuilder Edges<T>(IEnumerable<T> items, Func<T, string> from, Func<T, string> to, Func<T, string?>? label = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        foreach (T item in items)
            Edge(from(item), to(item), label?.Invoke(item));
        return this;
    }

    /// <summary>Gives steps, connectors or flows colours. A later style adds to an earlier one.</summary>
    /// <param name="style">The colours and lines.</param>
    /// <param name="names">Their names.</param>
    public AgentflowBuilder Style(MermaidStyle style, params ReadOnlySpan<string> names) {
        BuilderParts.Style(Source, style, names);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Style(MermaidStyle, ReadOnlySpan{string})"/>
    public AgentflowBuilder Style(MermaidStyle style, params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Style(style, new ReadOnlySpan<string>(names));
    }

    /// <summary>Makes a step or a connector a link.</summary>
    /// <inheritdoc cref="FlowchartBuilder.Link"/>
    public AgentflowBuilder Link(string name, string url, string? tooltip = null, MermaidLinkTarget target = MermaidLinkTarget.Default) {
        SourceLinks.Click(Source, name, url, tooltip, target);
        return this;
    }

    private protected override string Missing => "with Task, Path, Tool, Flow or another of its calls.";

    private protected override string? Incomplete {
        get {
            List<string> collapsed = _diagram._collapsed;
            for (int at = collapsed.Count - 1; at >= 0; at--) {
                NameEntry entry = Source.Names.Use(collapsed[at]);
                if ((entry.State & NameState.Declared) == 0)
                    return null; // which the names say better
                if (entry.Number <= 0)
                    return $"'{ControlText.Visible(collapsed[at])}' is no flow, and only a flow can be collapsed.";
                collapsed.RemoveAt(at);
            }
            return null;
        }
    }

    private protected override void Start() {
        _edges = 0;
        _collapsed.Clear();
        Source.Elements.Write(SourceWriter.DirectionName(_direction));
        Source.Elements.Write('\n');
    }

    private AgentflowBuilder Nodes(string shape, ReadOnlySpan<string> names) {
        Source.Names.EnsureRoomFor(names.Length);
        foreach (string name in names)
            Node(shape, name, default);
        return this;
    }

    private AgentflowBuilder Nodes<T>(string shape, IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items)
            Node(shape, name(item), label?.Invoke(item));
        return this;
    }

    private AgentflowBuilder Node(string shape, string name, MermaidLabel label, params ReadOnlySpan<(string Key, string? Value)> data) {
        SourceText output = Item("", name, label);
        Data(output, shape, data);
        output.Write('\n');
        return this;
    }

    private SourceText Item(string kind, string name, MermaidLabel label) {
        Source.Containers.Check(Container);
        string id = Source.Names.Declare(name).Id!;
        SourceText output = Source.Containers.Line(Container);
        output.Write(kind);
        output.Write(id);
        string text = label.Text ?? name;
        if (kind.Length > 0 || label.IsMarkdown || text != id)
            Title(output, text, label.IsMarkdown);
        return output;
    }

    private static void Title(SourceText output, string text, bool isMarkdown) {
        output.Write('[');
        SourceWriter.Quoted(output, text, isMarkdown, TextPlace.Flowchart);
        output.Write(']');
    }

    /// <summary>Writes the shape and the values that are there as <c>@{…}</c>, or nothing if there are none.</summary>
    private static void Data(SourceText output, string? shape, params ReadOnlySpan<(string Key, string? Value)> data) {
        bool isFirst = shape is null;
        if (shape is not null) {
            output.Write("@{ shape: ");
            output.Write(shape);
        }
        foreach ((string key, string? value) in data) {
            if (value is null)
                continue;
            output.Write(isFirst ? "@{ " : ", ");
            if (key.AsSpan().ContainsAnyExcept(s_letters))
                SourceWriter.JsonString(output, key);
            else
                output.Write(key);
            output.Write(": ");
            SourceWriter.JsonString(output, value);
            isFirst = false;
        }
        if (!isFirst)
            output.Write(" }");
    }

    private AgentflowBuilder Line(string from, string to, MermaidLabel label, FlowchartArrow arrow) {
        FlowchartBuilder.Check(arrow);
        string source = Source.Names.Use(from).Id!, target = Source.Names.Use(to).Id!;
        SourceText output = Source.Steps;
        output.Write(source);
        output.Write(' ');
        FlowchartBuilder.WriteArrow(output, arrow);
        if (!string.IsNullOrEmpty(label.Text)) {
            output.Write('|');
            SourceWriter.Quoted(output, label.Text, label.IsMarkdown, TextPlace.Flowchart);
            output.Write('|');
        }
        output.Write(' ');
        output.Write(target);
        output.Write('\n');
        if (!arrow.Style.IsDefault) {
            output = Source.Tail;
            output.Write("linkStyle ");
            output.Write(_diagram._edges);
            arrow.Style.WriteTo(output);
        }
        _diagram._edges++;
        return this;
    }
}
