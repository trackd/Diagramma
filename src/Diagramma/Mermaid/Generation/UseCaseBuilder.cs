using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Mermaid;

/// <summary>How an actor of a use case diagram is drawn.</summary>
public enum UseCaseFigure : byte {
    /// <summary>A stick figure.</summary>
    Stick,
    /// <summary>The outline of a person.</summary>
    Hollow,
    /// <summary>The filled shape of a person.</summary>
    Filled,
}

/// <summary>Builds a use case diagram: actors, what they do with a system, and how that hangs together. Start with <see cref="MermaidDiagram.UseCase"/>.</summary>
/// <remarks>Everything is known by its name, and a line may come before what it names.</remarks>
/// <example><code>
/// var uses = MermaidDiagram.UseCase()
///     .Actor("Customer")
///     .UseCases("Browse", "Order")
///     .Edge("Customer", "Browse")
///     .Edge("Customer", "Order");
/// Console.WriteLine(uses.ToMermaid());
/// </code></example>
public sealed class UseCaseBuilder : MermaidBuilder {
    private const int ActorKind = -1, UseCaseKind = -2, TableKind = -3; // boundaries have numbers above zero
    private static readonly SourceSyntax s_syntax = new(foot: "end\n", words: [
        "usecase", "systemBoundary", "TD", "TB", "BT", "LR", "RL", "for", "json", "include", "extend", "true", "false", "allowmixing", "newpage", "package", "rectangle", "skinparam",
    ], starts: ["_e"]);
    private readonly UseCaseBuilder _diagram;
    private readonly DiagramDirection _direction;
    private readonly List<(string From, string To, Line Line)> _lines = []; // what is still to be checked
    private readonly List<string> _keys = [];
    private List<UseCaseBuilder?>? _boundaries;
    private int _styled;

    private enum Line : byte { Any, Plain, Include, Extend, Inherits, Note }

    internal UseCaseBuilder(DiagramDirection direction) : base("usecase\n", s_syntax) {
        _ = SourceWriter.DirectionName(direction);
        (_diagram, _direction) = (this, direction);
        Start();
    }

    private UseCaseBuilder(UseCaseBuilder diagram, int container) : base(diagram.Source) => (_diagram, Container) = (diagram, container);

    /// <summary>Adds an actor: a person or a system that uses the one of the diagram.</summary>
    /// <param name="name">The name that lines use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="figure">How it is drawn.</param>
    /// <param name="icon">An icon in place of a figure, as <c>pack:name</c>.</param>
    /// <param name="stereotype">What sort of actor it is, shown above it in guillemets.</param>
    /// <param name="business">Whether it is a business actor, marked with a slash.</param>
    /// <exception cref="ArgumentException">There is something with this name already, or Mermaid cannot draw these together.</exception>
    public UseCaseBuilder Actor(string name, MermaidLabel label = default, UseCaseFigure figure = UseCaseFigure.Stick, string? icon = null, string? stereotype = null, bool business = false) {
        string? type = figure switch {
            UseCaseFigure.Stick => null,
            UseCaseFigure.Hollow => "hollow",
            UseCaseFigure.Filled => "awesome",
            _ => throw new ArgumentOutOfRangeException(nameof(figure)),
        };
        ArchitectureBuilder.CheckIcon(icon);
        CheckStereotype(stereotype);
        if (icon is not null && type is not null)
            throw new ArgumentException("An actor has an icon or a figure, not both.", nameof(icon));
        if (business && (icon is not null || figure == UseCaseFigure.Filled))
            throw new ArgumentException("A business actor is a stick figure or a hollow one.", nameof(business));
        SourceText output = Item("actor ", name, ActorKind, out string id);
        if (label.Text is not null || id != name)
            Label(output, label.Text is null ? name : label, '(', ')');
        if (type is not null || icon is not null || business) {
            output.Write("@{ ");
            if (type is not null) {
                output.Write("type: ");
                output.Write(type);
            }
            if (icon is not null) {
                output.Write("icon: \"");
                output.Write(icon);
                output.Write('"');
            }
            if (business)
                output.Write(type is null ? "business: true" : ", business: true");
            output.Write(" }");
        }
        End(output, stereotype);
        return this;
    }

    /// <summary>Adds several actors who show their names.</summary>
    /// <param name="names">The names.</param>
    public UseCaseBuilder Actors(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Actor(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Actors(ReadOnlySpan{string})"/>
    public UseCaseBuilder Actors(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Actors(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds an actor for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's actor, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public UseCaseBuilder Actors<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items)
            Actor(name(item), label?.Invoke(item));
        return this;
    }

    /// <summary>Adds a use case: something that an actor does with the system.</summary>
    /// <param name="name">The name that lines use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="stereotype">What sort of use case it is, shown above it in guillemets.</param>
    /// <param name="rectangle">Whether it is drawn as a rectangle, not an ellipse.</param>
    /// <param name="business">Whether it is a business use case, marked with a slash. A rectangle has no such mark.</param>
    /// <exception cref="ArgumentException">There is something with this name already, or Mermaid cannot draw these together.</exception>
    public UseCaseBuilder UseCase(string name, MermaidLabel label = default, string? stereotype = null, bool rectangle = false, bool business = false) {
        CheckStereotype(stereotype);
        if (rectangle && business)
            throw new ArgumentException("A business use case is an ellipse.", nameof(rectangle));
        SourceText output = Item("", name, UseCaseKind, out _);
        Label(output, label.Text is null ? name : label, rectangle ? '[' : '(', rectangle ? ']' : ')');
        if (business)
            output.Write("@{ business: true }");
        End(output, stereotype);
        return this;
    }

    /// <summary>Adds several use cases that show their names.</summary>
    /// <param name="names">The names.</param>
    public UseCaseBuilder UseCases(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            UseCase(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="UseCases(ReadOnlySpan{string})"/>
    public UseCaseBuilder UseCases(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return UseCases(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a use case for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's use case, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public UseCaseBuilder UseCases<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items)
            UseCase(name(item), label?.Invoke(item));
        return this;
    }

    /// <summary>Adds a table of names and values, for example the data that an actor sends.</summary>
    /// <param name="name">Its name, which is also its title: up to 40 letters, digits and <c>_</c>.</param>
    /// <param name="rows">The rows. One with the same key as the row before it adds a value to that one.</param>
    /// <exception cref="ArgumentException">There is something with this name already, Mermaid cannot show the name, or a key comes back later.</exception>
    public UseCaseBuilder Table(string name, params ReadOnlySpan<(string Key, string Value)> rows) {
        var table = new Rows(OpenTable(name), _diagram._keys);
        foreach ((string key, string value) in rows)
            table.Add(key, value);
        table.Close();
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Table(string, ReadOnlySpan{ValueTuple{string, string}})"/>
    public UseCaseBuilder Table(string name, params (string Key, string Value)[] rows) {
        ArgumentNullException.ThrowIfNull(rows);
        return Table(name, new ReadOnlySpan<(string Key, string Value)>(rows));
    }

    /// <summary>Adds a table with a row for each item.</summary>
    /// <param name="name">Its name, which is also its title: up to 40 letters, digits and <c>_</c>.</param>
    /// <param name="items">The items.</param>
    /// <param name="key">What an item's row is called. A row with the same key as the one before it adds a value to that one.</param>
    /// <param name="value">What it says.</param>
    /// <exception cref="ArgumentException">There is something with this name already, Mermaid cannot show the name, or a key comes back later.</exception>
    public UseCaseBuilder Table<T>(string name, IEnumerable<T> items, Func<T, string> key, Func<T, string?> value) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        var table = new Rows(OpenTable(name), _diagram._keys);
        foreach (T item in items)
            table.Add(key(item), value(item) ?? "");
        table.Close();
        return this;
    }

    /// <summary>Adds a boundary, the box of a system around what <paramref name="content"/> adds, or goes on with the one of this name.</summary>
    /// <param name="name">Its name, which is also its title.</param>
    /// <param name="content">Adds the actors and use cases in it, with the builder it is given.</param>
    /// <exception cref="ArgumentException">Something else has this name, or this is a boundary's builder: none stands in another.</exception>
    public UseCaseBuilder Boundary(string name, Action<UseCaseBuilder> content) => Boundary(name, default, content);

    /// <summary>Adds a boundary whose title is not its name, or goes on with the one of this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">The title.</param>
    /// <param name="content">Adds the actors and use cases in it, with the builder it is given.</param>
    /// <param name="package">Whether it is drawn as a package, with a tab.</param>
    /// <exception cref="ArgumentException">Something else has this name, the boundary looks different, or this is a boundary's builder: none stands in another.</exception>
    public UseCaseBuilder Boundary(string name, MermaidLabel label, Action<UseCaseBuilder> content, bool package = false) {
        ArgumentNullException.ThrowIfNull(content);
        content(InBoundary(name, label, package));
        return this;
    }

    /// <summary>Adds a boundary for each item, for example for each group of a <c>GroupBy</c>.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's boundary, which is also its title.</param>
    /// <param name="content">Adds the actors and use cases in it, with the builder it is given.</param>
    public UseCaseBuilder Boundaries<T>(IEnumerable<T> items, Func<T, string> name, Action<UseCaseBuilder, T> content) {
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
    /// <param name="package">Whether it is drawn as a package, with a tab.</param>
    /// <returns>The boundary's builder, not this one.</returns>
    /// <exception cref="ArgumentException">Something else has this name, the boundary looks different, or this is a boundary's builder: none stands in another.</exception>
    public UseCaseBuilder InBoundary(string name, MermaidLabel label = default, bool package = false) {
        if (Container > 0)
            throw new ArgumentException($"The boundary '{ControlText.Visible(name)}' cannot stand in another one.", nameof(name));
        ref NameEntry entry = ref Source.Names.Use(name);
        if (entry.Number > 0) {
            Source.Containers.CheckSame(entry.Number, 0, "boundary", name, label.Text, label.IsMarkdown, direction: null);
            if (package && Source.Containers[entry.Number].Trait == 0)
                throw new ArgumentException($"The boundary '{ControlText.Visible(name)}' was added as a box, not a package.", nameof(package));
        }
        else {
            entry = ref Source.Names.Declare(name);
            MermaidLabel title = label.Text is null ? name : label;
            entry.Number = Source.Containers.Add(0, title.Text, title.IsMarkdown, package ? 1 : 0);
            SourceText output = Source.Elements;
            output.Write("systemBoundary ");
            output.Write(entry.Id!);
            Label(output, title, '[', ']');
            output.Write(package ? "@{ type: package }\n" : "\n");
            Source.Containers.EndHead();
        }
        return BuilderParts.Open(ref _diagram._boundaries, _diagram, entry.Number, static (diagram, part) => new UseCaseBuilder(diagram, part));
    }

    /// <summary>Joins an actor, a use case or a table with another.</summary>
    /// <param name="from">The name of what the line leaves.</param>
    /// <param name="to">The name of what it enters.</param>
    /// <param name="label">The text on it.</param>
    /// <param name="arrow">
    /// How it looks, for example <see cref="FlowchartArrow.Open"/>. A use case diagram has only thin lines with one arrowhead at
    /// most, and one with a circle or a cross has no length.
    /// </param>
    /// <exception cref="ArgumentException">Mermaid has no such line in a use case diagram.</exception>
    public UseCaseBuilder Edge(string from, string to, MermaidLabel label = default, FlowchartArrow arrow = default) {
        FlowchartBuilder.Check(arrow);
        bool isMarked = arrow.Start >= FlowchartArrowHead.Circle || arrow.End >= FlowchartArrowHead.Circle, isBackward = arrow.Start != FlowchartArrowHead.None;
        if (arrow.Line != FlowchartEdgeStroke.Normal || (isBackward && arrow.End != FlowchartArrowHead.None))
            throw new ArgumentException("A line of a use case diagram is thin and has an arrowhead at one end only.", nameof(arrow));
        if (isMarked && arrow.Length > 1)
            throw new ArgumentException("A line with a circle or a cross has no length.", nameof(arrow));
        SourceText output = Join(from, to, isMarked ? Line.Plain : Line.Any, out string target);
        if (!arrow.Style.IsDefault) {
            int number = ++_diagram._styled;
            output.Write("_e");
            output.Write(number);
            output.Write('@');
            Source.Tail.Write("style _e");
            Source.Tail.Write(number);
            arrow.Style.WriteTo(Source.Tail);
        }
        if (isBackward)
            output.Write(arrow.Start switch { FlowchartArrowHead.Circle => "o", FlowchartArrowHead.Cross => "x", _ => "<" });
        if (!string.IsNullOrEmpty(label.Text)) {
            output.Write("-- ");
            SourceWriter.Quoted(output, label.Text, label.IsMarkdown, TextPlace.UseCase);
            output.Write(' ');
        }
        for (int dashes = arrow.Length + 1; dashes > 0; dashes--)
            output.Write('-');
        output.Write(arrow.End switch { FlowchartArrowHead.Arrow => ">", FlowchartArrowHead.Circle => "o", FlowchartArrowHead.Cross => "x", _ => "" });
        return To(output, target);
    }

    /// <summary>Adds a line for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="from">The name of what an item's line leaves.</param>
    /// <param name="to">The name of what it enters.</param>
    /// <param name="label">The text on it; null for none.</param>
    /// <param name="arrow">How they look.</param>
    public UseCaseBuilder Edges<T>(IEnumerable<T> items, Func<T, string> from, Func<T, string> to, Func<T, string?>? label = null, FlowchartArrow arrow = default) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        foreach (T item in items)
            Edge(from(item), to(item), label?.Invoke(item), arrow);
        return this;
    }

    /// <summary>Says that a use case always runs another one as a part of itself.</summary>
    /// <param name="useCase">The name of the whole.</param>
    /// <param name="part">The name of the use case it includes.</param>
    public UseCaseBuilder Include(string useCase, string part) {
        SourceText output = Join(useCase, part, Line.Include, out string target);
        output.Write("..> : include");
        return To(output, target);
    }

    /// <summary>Says that a use case may add something to another one.</summary>
    /// <param name="addition">The name of the use case that adds.</param>
    /// <param name="useCase">The name of the one it adds to.</param>
    public UseCaseBuilder Extend(string addition, string useCase) {
        SourceText output = Join(addition, useCase, Line.Extend, out string target);
        output.Write("..> : extend");
        return To(output, target);
    }

    /// <summary>Says that an actor or a use case is a special kind of another one.</summary>
    /// <param name="child">The name of the special one.</param>
    /// <param name="parent">The name of the general one, where the arrowhead is.</param>
    public UseCaseBuilder Inherits(string child, string parent) {
        SourceText output = Join(child, parent, Line.Inherits, out string target);
        output.Write("--|>");
        return To(output, target);
    }

    /// <summary>Puts a note beside an actor or a use case.</summary>
    /// <param name="name">The name of what it is about.</param>
    /// <param name="text">What it says.</param>
    public UseCaseBuilder Note(string name, MermaidLabel text) {
        string id = Source.Names.Use(name).Id!;
        _diagram._lines.Add((name, name, Line.Note));
        SourceText output = Source.Steps;
        output.Write("note for ");
        output.Write(id);
        output.Write(' ');
        SourceWriter.Quoted(output, text.Text ?? "", text.IsMarkdown, TextPlace.UseCase);
        output.Write('\n');
        return this;
    }

    /// <summary>Gives actors, use cases, tables or boundaries colours. A later style adds to an earlier one.</summary>
    /// <param name="style">The colours and lines.</param>
    /// <param name="names">The names.</param>
    public UseCaseBuilder Style(MermaidStyle style, params ReadOnlySpan<string> names) {
        BuilderParts.Style(Source, style, names);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Style(MermaidStyle, ReadOnlySpan{string})"/>
    public UseCaseBuilder Style(MermaidStyle style, params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Style(style, new ReadOnlySpan<string>(names));
    }

    private protected override string Missing => "with Actor, UseCase, Table or Boundary.";

    private protected override void Start() {
        _lines.Clear();
        _styled = 0;
        if (_direction == DiagramDirection.LeftToRight)
            return;
        Source.Elements.Write("direction ");
        Source.Elements.Write(SourceWriter.DirectionName(_direction));
        Source.Elements.Write('\n');
    }

    private protected override string? Incomplete {
        get {
            List<(string From, string To, Line Line)> lines = _diagram._lines;
            for (int at = lines.Count - 1; at >= 0; at--) {
                (string from, string to, Line line) = lines[at];
                NameEntry first = Source.Names.Use(from), second = Source.Names.Use(to);
                if (((first.State & second.State) & NameState.Declared) == 0)
                    return null; // which the names say better
                if (first.Number > 0 || second.Number > 0)
                    return $"'{ControlText.Visible(first.Number > 0 ? from : to)}' is a boundary, which has no lines and notes. Name something in it.";
                bool fits = line switch {
                    Line.Include or Line.Extend => first.Number == UseCaseKind && second.Number == UseCaseKind,
                    Line.Inherits => first.Number == second.Number && first.Number != TableKind,
                    Line.Note => first.Number != TableKind,
                    Line.Plain => first.Number != TableKind && second.Number != TableKind,
                    _ => true,
                };
                if (!fits) {
                    return $"'{ControlText.Visible(from)}' and '{ControlText.Visible(to)}' cannot be joined like that: " + line switch {
                        Line.Include or Line.Extend => "only a use case includes or extends another one.",
                        Line.Inherits => "an actor inherits from an actor, and a use case from a use case.",
                        Line.Note => "a table has no notes.",
                        _ => "a line of a table has no circle or cross.",
                    };
                }
                lines.RemoveAt(at);
            }
            return null;
        }
    }

    private SourceText Item(string kind, string name, int number, out string id) {
        Source.Containers.Check(Container);
        ref NameEntry entry = ref Source.Names.Declare(name);
        entry.Number = number;
        id = entry.Id!;
        SourceText output = Source.Containers.Line(Container);
        output.Write(kind);
        output.Write(id);
        return output;
    }

    private SourceText Join(string from, string to, Line line, out string target) {
        string source = Source.Names.Use(from).Id!;
        target = Source.Names.Use(to).Id!;
        _diagram._lines.Add((from, to, line));
        SourceText output = Source.Steps;
        output.Write(source);
        output.Write(' ');
        return output;
    }

    private UseCaseBuilder To(SourceText output, string target) {
        output.Write(' ');
        output.Write(target);
        output.Write('\n');
        return this;
    }

    private static void Label(SourceText output, MermaidLabel label, char open, char close) {
        output.Write(open);
        SourceWriter.Quoted(output, label.Text!, label.IsMarkdown, TextPlace.UseCase);
        output.Write(close);
    }

    private static void End(SourceText output, string? stereotype) {
        if (stereotype is not null) {
            output.Write(" <<");
            SourceWriter.Text(output, stereotype, TextPlace.Item);
            output.Write(">>");
        }
        output.Write('\n');
    }

    private static void CheckStereotype(string? stereotype) {
        if (stereotype is not null && (string.IsNullOrWhiteSpace(stereotype) || stereotype.AsSpan().ContainsAny('\n', '\r')))
            throw new ArgumentException("A stereotype is one line with a text in it.", nameof(stereotype));
    }

    private SourceText OpenTable(string name) {
        ArgumentNullException.ThrowIfNull(name);
        if (Container > 0)
            throw new InvalidOperationException("A boundary holds only actors and use cases. Add the table to the diagram.");
        SourceText output = Item("json ", name, TableKind, out string id);
        if (id != name)
            throw new ArgumentException($"Mermaid shows the name of a table as its title, and it can have only letters, digits and _ and must be no word of its own: '{ControlText.Visible(name)}'.", nameof(name));
        output.Write("@{");
        return output;
    }

    /// <summary>Writes the rows of a table as an object. A key that comes again at once has a list of values.</summary>
    private ref struct Rows(SourceText output, List<string> keys) {
        private string? _key, _value;
        private bool _isList;

        internal void Add(string key, string value) {
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(value);
            if (_key is null)
                keys.Clear();
            else
                Write(isLast: key != _key);
            if (key != _key) {
                if (keys.Contains(key))
                    throw new ArgumentException($"The key '{ControlText.Visible(key)}' comes back after another one. Put its rows together.", nameof(key));
                keys.Add(key);
            }
            (_key, _value) = (key, value);
        }

        internal void Close() {
            if (_key is not null) {
                Write(isLast: true);
                output.Write('\n');
            }
            output.Write("}\n");
        }

        private void Write(bool isLast) {
            if (!_isList) {
                output.Write(keys.Count == 1 ? "\n  " : ",\n  ");
                SourceWriter.JsonString(output, _key);
                output.Write(isLast ? ": " : ": [");
            }
            SourceWriter.JsonString(output, _value);
            if (!isLast)
                output.Write(", ");
            else if (_isList)
                output.Write(']');
            _isList = !isLast;
        }
    }
}
