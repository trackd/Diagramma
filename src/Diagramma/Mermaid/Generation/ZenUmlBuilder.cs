using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Rendering;

namespace Diagramma.Mermaid;

/// <summary>Builds a ZenUML sequence diagram, in which a call holds what it leads to. Start with <see cref="MermaidDiagram.ZenUml"/>.</summary>
/// <remarks>
/// Whoever takes part needs no adding: a call to a new name adds it. Add participants first for their order, a label or a symbol. The
/// calls, messages and blocks stand in the order in which they are added, inside the lambda that adds them.
/// </remarks>
/// <example><code>
/// var checkout = MermaidDiagram.ZenUml()
///     .Participants("Customer", "Shop", "Bank")
///     .Call("Customer", "Shop", "checkout()", shop =&gt; shop
///         .Call("Shop", "Bank", "charge()"));
/// Console.WriteLine(checkout.ToMermaid());
/// </code></example>
public partial class ZenUmlBuilder : MermaidBuilder {
    private const int DeepestBlock = 250;
    private static readonly SourceSyntax s_syntax = new(foot: "}\n", namesAreIds: false);
    private readonly ZenUmlBuilder? _diagram;
    private List<ZenUmlBuilder?>? _groups;

    internal ZenUmlBuilder() : base("zenuml\n", s_syntax) { }

    private ZenUmlBuilder(ZenUmlBuilder diagram, int group) : base(diagram.Source) {
        _diagram = diagram;
        Container = group;
    }

    private protected ZenUmlBuilder(ZenUmlBuilder diagram) : base(diagram.Source) => _diagram = diagram;

    private protected ZenUmlBuilder Diagram => _diagram ?? this;

    /// <summary>Adds a participant.</summary>
    /// <param name="name">The name that calls use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="kind">The symbol it has.</param>
    /// <param name="stereotype">A word above its name, such as <c>service</c>; none when left out.</param>
    /// <param name="fill">The background; the theme's when left out.</param>
    /// <exception cref="ArgumentException">There is a participant with this name already.</exception>
    public ZenUmlBuilder Participant(string name, string? label = null, ZenUmlParticipantKind kind = ZenUmlParticipantKind.Participant, string? stereotype = null, RgbaColor? fill = null) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (stereotype is not null && (stereotype.AsSpan().ContainsAny("<>\r\n") || string.IsNullOrWhiteSpace(stereotype)))
            throw new ArgumentException("A stereotype is one line without < and >.", nameof(stereotype));
        RgbaColor.ThrowIfNone(fill ?? default, nameof(fill));
        _ = Source.Names.Declare(name);
        SourceText output = Source.Containers.Line(Container);
        if (kind != ZenUmlParticipantKind.Participant) {
            output.Write(Annotator(kind));
            output.Write(' ');
        }
        if (stereotype is not null) {
            output.Write("<<");
            output.Write(stereotype);
            output.Write(">> ");
        }
        ZenUmlSource.Name(output, name);
        if (!string.IsNullOrWhiteSpace(label) && label != name) {
            output.Write(" as ");
            ZenUmlSource.Name(output, label);
        }
        WriteFill(output, fill);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a person, drawn as a stick figure.</summary>
    /// <param name="name">The name that calls use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    public ZenUmlBuilder Actor(string name, string? label = null) => Participant(name, label, ZenUmlParticipantKind.Actor);

    /// <summary>Adds a database, drawn as a cylinder.</summary>
    /// <inheritdoc cref="Actor"/>
    public ZenUmlBuilder Database(string name, string? label = null) => Participant(name, label, ZenUmlParticipantKind.Database);

    /// <summary>Adds a queue.</summary>
    /// <inheritdoc cref="Actor"/>
    public ZenUmlBuilder Queue(string name, string? label = null) => Participant(name, label, ZenUmlParticipantKind.Queue);

    /// <summary>Adds several participants that show their names.</summary>
    /// <param name="names">The names.</param>
    public ZenUmlBuilder Participants(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Participant(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Participants(ReadOnlySpan{string})"/>
    public ZenUmlBuilder Participants(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Participants(new ReadOnlySpan<string>(names));
    }

    /// <summary>Draws a titled box around participants.</summary>
    /// <param name="title">The title.</param>
    /// <param name="content">Adds the participants in it.</param>
    /// <param name="fill">The background; the theme's when left out.</param>
    public ZenUmlBuilder Group(string title, Action<ZenUmlBuilder> content, RgbaColor? fill = null) {
        ArgumentNullException.ThrowIfNull(content);
        content(InGroup(title, fill));
        return this;
    }

    /// <summary>Adds a titled box and returns its builder, for participants that are added to it in a loop or later.</summary>
    /// <param name="title">The title.</param>
    /// <param name="fill">The background; the theme's when left out.</param>
    public ZenUmlBuilder InGroup(string title, RgbaColor? fill = null) {
        ArgumentNullException.ThrowIfNull(title);
        if (Container != 0)
            throw new InvalidOperationException("A group cannot stand in another group.");
        RgbaColor.ThrowIfNone(fill ?? default, nameof(fill));
        int group = Source.Containers.Add(0, title, needsContent: true);
        SourceText output = Source.Elements;
        output.Write("group ");
        ZenUmlSource.Quoted(output, title.Length == 0 ? " " : title);
        WriteFill(output, fill);
        output.Write(" {\n");
        Source.Containers.EndHead();
        ZenUmlBuilder diagram = Diagram;
        return BuilderParts.Open(ref diagram._groups, diagram, group, static (diagram, part) => new ZenUmlBuilder(diagram, part));
    }

    /// <summary>Adds a call that waits for its answer.</summary>
    /// <param name="from">Who calls; null for somebody outside the diagram or, in the lambda of another call, for who was called there.</param>
    /// <param name="to">Who is called; may be the caller.</param>
    /// <param name="call">What is called, such as <c>read(id)</c>.</param>
    /// <param name="body">Adds what the call leads to; nothing when left out.</param>
    /// <param name="returns">The answer; none when left out.</param>
    public ZenUmlBuilder Call(string? from, string to, string call, Action<ZenUmlBuilder>? body = null, string? returns = null) {
        ArgumentException.ThrowIfNullOrWhiteSpace(call);
        SourceText output = Sender(from, to, returns);
        ZenUmlSource.Name(output, to);
        output.Write('.');
        ZenUmlSource.Call(output, call);
        return Body(output, body);
    }

    /// <summary>Adds a call that creates a participant.</summary>
    /// <param name="from">Who creates it; null for somebody outside the diagram or, in the lambda of another call, for who was called there.</param>
    /// <param name="name">The new participant.</param>
    /// <param name="body">Adds what the call leads to; nothing when left out.</param>
    /// <param name="arguments">What it is made with, such as <c>name, 5</c>; nothing when left out.</param>
    public ZenUmlBuilder Create(string? from, string name, Action<ZenUmlBuilder>? body = null, string? arguments = null) {
        SourceText output = Sender(from, name);
        output.Write("new ");
        ZenUmlSource.Name(output, name);
        if (!string.IsNullOrWhiteSpace(arguments))
            ZenUmlSource.Expression(output, arguments);
        return Body(output, body);
    }

    /// <summary>Adds a message that nobody waits for.</summary>
    /// <param name="from">Who sends it.</param>
    /// <param name="to">Who gets it.</param>
    /// <param name="text">The text on the arrow.</param>
    /// <exception cref="ArgumentException">The message stands in a block and has a <c>}</c> without its <c>{</c>, which Mermaid cannot read.</exception>
    public ZenUmlBuilder Send(string from, string to, string text) => Message(from, to, "->", text);

    /// <summary>Adds an answer, with a dashed arrow. In the lambda of a call <see cref="Return"/> is shorter.</summary>
    /// <param name="from">Who answers.</param>
    /// <param name="to">Who gets the answer.</param>
    /// <param name="text">The text on the arrow.</param>
    /// <exception cref="ArgumentException">The message stands in a block and has a <c>}</c> without its <c>{</c>, which Mermaid cannot read.</exception>
    public ZenUmlBuilder Reply(string from, string to, string text) => Message(from, to, "-->", text);

    /// <summary>Adds the answer of the call that this stands in.</summary>
    /// <param name="value">The answer.</param>
    public ZenUmlBuilder Return(string value) {
        ArgumentNullException.ThrowIfNull(value);
        SourceText output = Step();
        output.Write("return ");
        ZenUmlSource.Name(output, value.Length == 0 ? " " : value);
        output.Write('\n');
        return Diagram;
    }

    /// <summary>Writes a text above the next call, message or block. Mermaid reads markdown in it.</summary>
    /// <param name="text">The text; it may have several lines.</param>
    public ZenUmlBuilder Comment(string text) {
        ArgumentNullException.ThrowIfNull(text);
        foreach (ReadOnlySpan<char> line in text.AsSpan().EnumerateLines()) {
            SourceText output = Step();
            output.Write("// ");
            ZenUmlSource.Line(output, line);
            output.Write('\n');
        }
        return Diagram;
    }

    /// <summary>Draws a line across the diagram, with a text on it.</summary>
    /// <param name="text">The text.</param>
    public ZenUmlBuilder Divider(string text) {
        ArgumentNullException.ThrowIfNull(text);
        SourceText output = Step();
        output.Write("== ");
        ZenUmlSource.Line(output, text);
        output.Write(" ==\n");
        return Diagram;
    }

    /// <summary>Points to another diagram, with a box over the participants that take part in it.</summary>
    /// <param name="text">What the other diagram shows.</param>
    /// <param name="participants">Who takes part.</param>
    public ZenUmlBuilder Reference(string text, params ReadOnlySpan<string> participants) {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        foreach (string participant in participants)
            ArgumentException.ThrowIfNullOrWhiteSpace(participant, nameof(participants));
        SourceText output = Step();
        output.Write("ref(");
        ZenUmlSource.Quoted(output, text);
        foreach (string participant in participants) {
            output.Write(", ");
            ZenUmlSource.Name(output, participant);
        }
        output.Write(")\n");
        return Diagram;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Reference(string, ReadOnlySpan{string})"/>
    public ZenUmlBuilder Reference(string text, params string[] participants) {
        ArgumentNullException.ThrowIfNull(participants);
        return Reference(text, new ReadOnlySpan<string>(participants));
    }

    private protected override void WriteRaw(string source) => SourceWriter.Raw(Source.Steps, source);

    private protected override void Start() => (_branches, _branchAt) = (Branches.None, 0);

    private ZenUmlBuilder Message(string from, string to, string arrow, string text) {
        ArgumentException.ThrowIfNullOrWhiteSpace(from);
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        ArgumentNullException.ThrowIfNull(text);
        if (Source.Depth > 0)
            ZenUmlSource.CheckBraces(text);
        SourceText output = Step();
        ZenUmlSource.Name(output, from);
        output.Write(arrow);
        ZenUmlSource.Name(output, to);
        output.Write(": ");
        ZenUmlSource.Line(output, text);
        output.Write('\n');
        return Diagram;
    }

    private SourceText Sender(string? from, string to, string? returns = null) {
        ArgumentException.ThrowIfNullOrWhiteSpace(to);
        if (from is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
        SourceText output = Step();
        if (!string.IsNullOrWhiteSpace(returns)) {
            ZenUmlSource.Name(output, returns);
            output.Write(" = ");
        }
        if (from is not null) {
            ZenUmlSource.Name(output, from);
            output.Write("->");
        }
        return output;
    }

    private ZenUmlBuilder Body(SourceText output, Action<ZenUmlBuilder>? body) {
        if (body is null)
            output.Write('\n');
        else
            Block(output, body);
        return Diagram;
    }

    private SourceText Step() {
        SourceText output = Source.Steps;
        for (int depth = 0; depth < Source.Depth; depth++)
            output.Write("  ");
        return output;
    }

    private static void WriteFill(SourceText output, RgbaColor? fill) {
        if (fill is not { } color)
            return;
        output.Write(' ');
        MermaidStyle.WriteColor(output, color);
    }

    private static string Annotator(ZenUmlParticipantKind kind) => kind switch {
        ZenUmlParticipantKind.Actor => "@Actor",
        ZenUmlParticipantKind.Boundary => "@Boundary",
        ZenUmlParticipantKind.Control => "@Control",
        ZenUmlParticipantKind.Entity => "@Entity",
        ZenUmlParticipantKind.Database => "@Database",
        ZenUmlParticipantKind.Collections => "@Collections",
        ZenUmlParticipantKind.Queue => "@Queue",
        ZenUmlParticipantKind.Starter => "@Starter",
        _ => "@Cloud",
    };
}
