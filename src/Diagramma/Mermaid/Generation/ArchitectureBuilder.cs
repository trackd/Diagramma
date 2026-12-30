using Diagramma.Mermaid.Diagrams.Architecture;

namespace Diagramma.Mermaid;

/// <summary>The ends of an edge of an architecture diagram that have an arrowhead.</summary>
[Flags]
public enum ArchitectureArrows : byte {
    /// <summary>A line without arrowheads.</summary>
    None = 0,
    /// <summary>Where the edge starts.</summary>
    Start = 1,
    /// <summary>Where it ends.</summary>
    End = 2,
    /// <summary>Both ends.</summary>
    Both = Start | End,
}

/// <summary>Builds an architecture diagram: services in groups, joined at their sides. Start with <see cref="MermaidDiagram.Architecture"/>.</summary>
/// <remarks>
/// Services, junctions and groups are known by their name, and an edge or a row may come before what it names. The sides that the
/// edges join decide where the services stand: an edge from the right of one to the left of another puts them side by side.
/// </remarks>
/// <example><code>
/// var cloud = MermaidDiagram.Architecture()
///     .Service("web", "Web", "server")
///     .Service("db", "Orders", "database")
///     .Edge("web", "db");
/// Console.WriteLine(cloud.ToMermaid());
/// </code></example>
public sealed class ArchitectureBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(starts: ["L", "R", "T", "B", "title"], words: ["architecture", "group", "service", "junction", "align", "row", "column", "in"]);
    private readonly ArchitectureBuilder _diagram;
    private readonly List<(string From, string To, bool FromGroup, bool ToGroup)> _ends = []; // what is still to be checked
    private List<ArchitectureBuilder?>? _groups;

    internal ArchitectureBuilder() : base("architecture\n", s_syntax) => _diagram = this;

    private ArchitectureBuilder(ArchitectureBuilder diagram, int container) : base(diagram.Source) => (_diagram, Container) = (diagram, container);

    /// <summary>Adds a service: a picture with a label under it.</summary>
    /// <param name="name">The name that edges use.</param>
    /// <param name="label">What it shows; its name when left out, and nothing for an empty text.</param>
    /// <param name="icon">
    /// The picture: <c>cloud</c>, <c>database</c>, <c>disk</c>, <c>internet</c> or <c>server</c>, or one of an icon pack as
    /// <c>pack:name</c>. None when left out.
    /// </param>
    /// <param name="iconText">A text in place of a picture.</param>
    /// <exception cref="ArgumentException">There is something with this name already, or the icon is no name of one.</exception>
    public ArchitectureBuilder Service(string name, MermaidLabel label = default, string? icon = null, MermaidLabel iconText = default) {
        CheckIcon(icon);
        if (icon is not null && iconText.Text is not null)
            throw new ArgumentException("A service has a picture or a text in its place, not both.", nameof(iconText));
        SourceText output = Item("service ", name);
        if (iconText.Text is not null) {
            output.Write(' ');
            SourceWriter.Quoted(output, iconText.Text, iconText.IsMarkdown, TextPlace.Item);
        }
        Look(output, name, label, icon);
        End(output, Container);
        return this;
    }

    /// <summary>Adds services that show their names, without a picture.</summary>
    /// <param name="names">The names.</param>
    public ArchitectureBuilder Services(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Service(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Services(ReadOnlySpan{string})"/>
    public ArchitectureBuilder Services(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Services(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a service for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's service, which must be its own.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="icon">Its picture, or null.</param>
    public ArchitectureBuilder Services<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string?>? label = null, Func<T, string?>? icon = null) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        foreach (T item in items)
            Service(name(item), label?.Invoke(item), icon?.Invoke(item));
        return this;
    }

    /// <summary>Adds a junction: a point where up to four edges meet.</summary>
    /// <param name="name">The name that edges use. It is not shown.</param>
    /// <exception cref="ArgumentException">There is something with this name already.</exception>
    public ArchitectureBuilder Junction(string name) {
        End(Item("junction ", name), Container);
        return this;
    }

    /// <summary>Adds a group, a titled box around what <paramref name="content"/> adds, or goes on with the one of this name.</summary>
    /// <param name="name">Its name, which is also its title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    /// <exception cref="ArgumentException">Something else has this name, or the group stands elsewhere.</exception>
    public ArchitectureBuilder Group(string name, Action<ArchitectureBuilder> content) => Group(name, default, null, content);

    /// <summary>Adds a group whose title is not its name, or goes on with the one of this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">The title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    /// <exception cref="ArgumentException">Something else has this name, or the group stands elsewhere or has another title.</exception>
    public ArchitectureBuilder Group(string name, MermaidLabel label, Action<ArchitectureBuilder> content) => Group(name, label, null, content);

    /// <summary>Adds a group with a picture beside its title, or goes on with the one of this name.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">The title.</param>
    /// <param name="icon">The picture, as for <see cref="Service"/>.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    /// <exception cref="ArgumentException">Something else has this name, or the group stands elsewhere or looks different.</exception>
    public ArchitectureBuilder Group(string name, MermaidLabel label, string? icon, Action<ArchitectureBuilder> content) {
        ArgumentNullException.ThrowIfNull(content);
        content(InGroup(name, label, icon));
        return this;
    }

    /// <summary>Adds a group for each item, for example for each group of a <c>GroupBy</c>.</summary>
    /// <param name="items">The items.</param>
    /// <param name="name">The name of an item's group, which is also its title.</param>
    /// <param name="content">Adds what stands in it, with the builder it is given.</param>
    public ArchitectureBuilder Groups<T>(IEnumerable<T> items, Func<T, string> name, Action<ArchitectureBuilder, T> content) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(content);
        foreach (T item in items)
            content(InGroup(name(item)), item);
        return this;
    }

    /// <summary>The builder of a group, which is added if there is none of this name. It can be kept in a variable and used at any time.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="label">The title; its name when left out, and none for an empty text.</param>
    /// <param name="icon">The picture beside the title, as for <see cref="Service"/>; none when left out.</param>
    /// <returns>The group's builder, not this one.</returns>
    /// <exception cref="ArgumentException">Something else has this name, or the group stands elsewhere or looks different.</exception>
    public ArchitectureBuilder InGroup(string name, MermaidLabel label = default, string? icon = null) {
        CheckIcon(icon);
        int trait = icon is null ? 0 : string.GetHashCode(icon) | 1;
        Source.Containers.Check(Container);
        ref NameEntry entry = ref Source.Names.Use(name);
        if (entry.Number > 0) {
            Source.Containers.CheckSame(entry.Number, Container, "group", name, label.Text, label.IsMarkdown, direction: null);
            if (icon is not null && Source.Containers[entry.Number].Trait != trait)
                throw new ArgumentException($"The group '{ControlText.Visible(name)}' was added with another icon. Leave it out to go on with it.", nameof(icon));
        }
        else {
            entry = ref Source.Names.Declare(name);
            entry.Number = Source.Containers.Add(Container, label.Text ?? name, label.IsMarkdown, trait);
            Source.Containers[entry.Number].Id = entry.Id;
            SourceText output = Source.Elements;
            output.Write("group ");
            output.Write(entry.Id!);
            Look(output, name, label, icon);
            End(output, Container);
            Source.Containers.EndHead();
        }
        return BuilderParts.Open(ref _diagram._groups, _diagram, entry.Number, static (diagram, part) => new ArchitectureBuilder(diagram, part));
    }

    /// <summary>Joins two services or junctions. The sides also say where they stand: here <paramref name="to"/> stands to the right of <paramref name="from"/>.</summary>
    /// <param name="from">The name of the service or junction it leaves.</param>
    /// <param name="to">The name of the service or junction it enters.</param>
    /// <param name="label">The text on it.</param>
    /// <param name="fromPort">The side it leaves at.</param>
    /// <param name="toPort">The side it enters at.</param>
    /// <param name="arrows">The ends that have an arrowhead.</param>
    /// <param name="fromGroup">Whether it leaves the box of the group that <paramref name="from"/> stands in, not the service itself.</param>
    /// <param name="toGroup">Whether it enters the box of the group that <paramref name="to"/> stands in, not the service itself.</param>
    public ArchitectureBuilder Edge(string from, string to, MermaidLabel label = default, ArchitecturePort fromPort = ArchitecturePort.Right,
        ArchitecturePort toPort = ArchitecturePort.Left, ArchitectureArrows arrows = ArchitectureArrows.None, bool fromGroup = false, bool toGroup = false) {
        char start = Side(fromPort, nameof(fromPort)), end = Side(toPort, nameof(toPort));
        if (arrows > ArchitectureArrows.Both)
            throw new ArgumentOutOfRangeException(nameof(arrows));
        string source = Source.Names.Use(from).Id!, target = Source.Names.Use(to).Id!;
        _diagram._ends.Add((from, to, fromGroup, toGroup));
        SourceText output = Source.Steps;
        output.Write(source);
        output.Write(fromGroup ? "{group}:" : ":");
        output.Write(start);
        output.Write((arrows & ArchitectureArrows.Start) != 0 ? " <" : " ");
        if (string.IsNullOrEmpty(label.Text))
            output.Write("--");
        else {
            output.Write("-[");
            SourceWriter.Quoted(output, label.Text, label.IsMarkdown, TextPlace.Item);
            output.Write("]-");
        }
        output.Write((arrows & ArchitectureArrows.End) != 0 ? "> " : " ");
        output.Write(end);
        output.Write(':');
        output.Write(target);
        output.Write(toGroup ? "{group}\n" : "\n");
        return this;
    }

    /// <summary>Adds an edge for each item, all of them between the same sides.</summary>
    /// <param name="items">The items.</param>
    /// <param name="from">The name of the service an item's edge leaves.</param>
    /// <param name="to">The name of the service it enters.</param>
    /// <param name="label">The text on an item's edge; null for none.</param>
    /// <param name="fromPort">The side they leave at.</param>
    /// <param name="toPort">The side they enter at.</param>
    /// <param name="arrows">The ends that have an arrowhead.</param>
    public ArchitectureBuilder Edges<T>(IEnumerable<T> items, Func<T, string> from, Func<T, string> to, Func<T, string?>? label = null,
        ArchitecturePort fromPort = ArchitecturePort.Right, ArchitecturePort toPort = ArchitecturePort.Left, ArchitectureArrows arrows = ArchitectureArrows.None) {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        foreach (T item in items)
            Edge(from(item), to(item), label?.Invoke(item), fromPort, toPort, arrows);
        return this;
    }

    /// <summary>Puts services and junctions at one height, from left to right.</summary>
    /// <param name="names">Two or more names, each once. Their order must not contradict the edges between them.</param>
    public ArchitectureBuilder AlignRow(params ReadOnlySpan<string> names) => Align("align row", names);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="AlignRow(ReadOnlySpan{string})"/>
    public ArchitectureBuilder AlignRow(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return AlignRow(new ReadOnlySpan<string>(names));
    }

    /// <summary>Puts services and junctions under each other, from top to bottom.</summary>
    /// <param name="names">Two or more names, each once. Their order must not contradict the edges between them.</param>
    public ArchitectureBuilder AlignColumn(params ReadOnlySpan<string> names) => Align("align column", names);

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="AlignColumn(ReadOnlySpan{string})"/>
    public ArchitectureBuilder AlignColumn(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return AlignColumn(new ReadOnlySpan<string>(names));
    }

    private protected override string Missing => "with Service, Junction or Group.";

    private protected override void Start() => _ends.Clear();

    private protected override string? Incomplete {
        get {
            List<(string From, string To, bool FromGroup, bool ToGroup)> ends = _diagram._ends;
            for (int at = ends.Count - 1; at >= 0; at--) {
                (string from, string to, bool fromGroup, bool toGroup) = ends[at];
                NameEntry first = Source.Names.Use(from), second = Source.Names.Use(to);
                if (((first.State & second.State) & NameState.Declared) == 0)
                    return null; // which the names say better
                if (first.Number > 0 || second.Number > 0)
                    return $"'{ControlText.Visible(first.Number > 0 ? from : to)}' is a group, which nothing can be joined or lined up with. Name a service in it; an edge can then say fromGroup or toGroup.";
                if ((fromGroup && first.Number == Outside) || (toGroup && second.Number == Outside))
                    return $"'{ControlText.Visible(fromGroup && first.Number == Outside ? from : to)}' stands in no group, so an edge cannot meet the border of one.";
                if ((fromGroup || toGroup) && first.Number == second.Number)
                    return $"'{ControlText.Visible(from)}' and '{ControlText.Visible(to)}' stand in the same group, so the edge between them cannot leave it.";
                ends.RemoveAt(at);
            }
            return null;
        }
    }

    private const int Outside = -1;

    private ArchitectureBuilder Align(string how, ReadOnlySpan<string> names) {
        if (names.Length < 2)
            throw new ArgumentException("There is nothing to line up with fewer than two names.", nameof(names));
        for (int at = 1; at < names.Length; at++) {
            if (names[..at].Contains(names[at]))
                throw new ArgumentException($"'{ControlText.Visible(names[at])}' is there twice.", nameof(names));
        }
        SourceText output = Source.Tail;
        foreach (string name in names)
            _ = Source.Names.Use(name);
        output.Write(how);
        foreach (string name in names) {
            _diagram._ends.Add((name, name, false, false));
            output.Write(' ');
            output.Write(Source.Names.Use(name).Id!);
        }
        output.Write('\n');
        return this;
    }

    private SourceText Item(string kind, string name) {
        Source.Containers.Check(Container);
        ref NameEntry entry = ref Source.Names.Declare(name);
        entry.Number = Outside - Container; // groups have numbers above zero
        SourceText output = Source.Containers.Line(Container);
        output.Write(kind);
        output.Write(entry.Id!);
        return output;
    }

    private static void Look(SourceText output, string name, MermaidLabel label, string? icon) {
        if (icon is not null) {
            output.Write('(');
            output.Write(icon);
            output.Write(')');
        }
        if (label.Text is "")
            return;
        output.Write('[');
        SourceWriter.Quoted(output, label.Text ?? name, label.IsMarkdown, TextPlace.Item);
        output.Write(']');
    }

    /// <summary>Ends the line of something that stands in a group.</summary>
    private void End(SourceText output, int group) {
        if (group > 0) {
            output.Write(" in ");
            output.Write(Source.Containers[group].Id!);
        }
        output.Write('\n');
    }

    private static char Side(ArchitecturePort port, string argument) => port switch {
        ArchitecturePort.Left => 'L',
        ArchitecturePort.Right => 'R',
        ArchitecturePort.Top => 'T',
        ArchitecturePort.Bottom => 'B',
        _ => throw new ArgumentOutOfRangeException(argument),
    };

    internal static void CheckIcon(string? icon) {
        if (icon is null)
            return;
        bool any = false;
        foreach (char value in icon) {
            any = char.IsAsciiLetterOrDigit(value) || value is '_' or '-' or ':';
            if (!any)
                break;
        }
        if (!any)
            throw new ArgumentException($"'{ControlText.Visible(icon)}' is no name of an icon, which has only letters, digits, and the marks _ - and :", nameof(icon));
    }
}
