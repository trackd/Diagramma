using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Rendering;

namespace Diagramma.Mermaid;

/// <summary>Builds a sequence diagram: participants, and what they say to each other. Start with <see cref="MermaidDiagram.Sequence"/>.</summary>
/// <remarks>
/// Participants are known by their name and stand from left to right in the order they are added. Messages and notes stand in
/// the order of the calls, so a step added inside the lambda of a block stands in that block, whichever variable it is added with.
/// </remarks>
/// <example><code>
/// var login = MermaidDiagram.Sequence()
///     .Participants("Browser", "Server")
///     .Call("Browser", "Server", "log in")
///     .Reply("Server", "Browser", "welcome");
/// Console.WriteLine(login.ToMermaid());
/// </code></example>
public partial class SequenceBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(foot: "end\n");
    private readonly SequenceBuilder? _diagram;
    private List<SequenceBuilder>? _boxes;

    internal SequenceBuilder() : base("sequenceDiagram\n", s_syntax) { }

    /// <summary>The builder of a box.</summary>
    private SequenceBuilder(MermaidSource source, int box) : base(source) => Container = box;

    private protected SequenceBuilder(SequenceBuilder diagram) : base(diagram.Source) => _diagram = diagram;

    /// <summary>This builder without the method more that it has straight after a block.</summary>
    private protected SequenceBuilder Diagram => _diagram ?? this;

    /// <summary>Adds a participant, drawn as a box.</summary>
    /// <param name="name">The name that messages use.</param>
    /// <param name="label">What it shows; its name when left out.</param>
    /// <param name="kind">How it is drawn.</param>
    /// <exception cref="ArgumentException">There is a participant with this name already.</exception>
    public SequenceBuilder Participant(string name, string? label = null, SequenceParticipantKind kind = SequenceParticipantKind.Participant) {
        Source.Containers.Check(Container);
        CheckKind(kind);
        string id = Source.Names.Declare(name).Id!;
        WriteParticipant(Source.Containers.Line(Container), id, label ?? name, kind);
        return Diagram;
    }

    /// <summary>Adds a person, drawn as a stick figure.</summary>
    /// <inheritdoc cref="Participant"/>
    public SequenceBuilder Actor(string name, string? label = null) => Participant(name, label, SequenceParticipantKind.Actor);

    /// <summary>Adds a database, drawn as a cylinder.</summary>
    /// <inheritdoc cref="Participant"/>
    public SequenceBuilder Database(string name, string? label = null) => Participant(name, label, SequenceParticipantKind.Database);

    /// <summary>Adds a queue.</summary>
    /// <inheritdoc cref="Participant"/>
    public SequenceBuilder Queue(string name, string? label = null) => Participant(name, label, SequenceParticipantKind.Queue);

    /// <summary>Adds several participants that show their names.</summary>
    /// <param name="names">The names.</param>
    public SequenceBuilder Participants(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Participant(name);
        return Diagram;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Participants(ReadOnlySpan{string})"/>
    public SequenceBuilder Participants(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Participants(new ReadOnlySpan<string>(names));
    }

    /// <summary>Draws a titled box around the participants that <paramref name="content"/> adds, or goes on with the box of this title.</summary>
    /// <param name="title">The title. Each box without one, which has an empty title, is another box.</param>
    /// <param name="content">Adds the participants in it, with the builder it is given.</param>
    /// <param name="fill">The background; none when left out.</param>
    /// <exception cref="ArgumentException">The box has another background.</exception>
    public SequenceBuilder Box(string title, Action<SequenceBuilder> content, RgbaColor? fill = null) {
        ArgumentNullException.ThrowIfNull(content);
        content(InBox(title, fill));
        return Diagram;
    }

    /// <summary>The builder of a box, which is added if there is none of this title. It can be kept in a variable and used at any time.</summary>
    /// <param name="title">The title. Each box without one, which has an empty title, is another box.</param>
    /// <param name="fill">The background; none when left out.</param>
    /// <returns>The box's builder, not this one.</returns>
    /// <exception cref="ArgumentException">The box has another background.</exception>
    public SequenceBuilder InBox(string title, RgbaColor? fill = null) {
        ArgumentNullException.ThrowIfNull(title);
        if (Container != 0)
            throw new InvalidOperationException("A box cannot stand in another box.");
        int trait = 0;
        if (fill is { } given) {
            RgbaColor.ThrowIfNone(given, nameof(fill));
            trait = (given.Rgb << 8 | given.Alpha) ^ int.MinValue;
        }
        SourceContainers boxes = Source.Containers;
        for (int index = 1; title.Length > 0 && index < boxes.Count; index++) {
            if (boxes[index].Label != title)
                continue;
            if (trait != 0 && trait != boxes[index].Trait)
                throw new ArgumentException($"The box '{ControlText.Visible(title)}' was added with another background. Leave it out to go on with it.", nameof(fill));
            return OpenBox(index);
        }
        int box = boxes.Add(0, title, trait: trait);
        SourceText output = Source.Elements;
        output.Write("box ");
        // Without a colour, a title could start with a word that is one.
        if (fill is { } color)
            WriteColor(output, color);
        else
            output.Write("transparent");
        if (title.Length > 0) {
            output.Write(' ');
            SourceWriter.Text(output, title, TextPlace.Sequence);
        }
        output.Write('\n');
        boxes.EndHead();
        return OpenBox(box);
    }

    private SequenceBuilder OpenBox(int container) {
        List<SequenceBuilder> boxes = Diagram._boxes ??= [];
        while (boxes.Count < container)
            boxes.Add(new SequenceBuilder(Source, boxes.Count + 1));
        return boxes[container - 1];
    }

    /// <summary>Adds a call: a solid arrow.</summary>
    /// <param name="from">Who calls.</param>
    /// <param name="to">Who is called; may be the caller.</param>
    /// <param name="text">The text on the arrow.</param>
    public SequenceBuilder Call(string from, string to, string text) => Message(from, to, text);

    /// <summary>Adds a call whose target is shown as active while the steps of <paramref name="body"/> last.</summary>
    /// <param name="from">Who calls.</param>
    /// <param name="to">Who is called.</param>
    /// <param name="text">The text on the arrow.</param>
    /// <param name="body">Adds what the target does, and its answer.</param>
    public SequenceBuilder Call(string from, string to, string text, Action<SequenceBuilder> body) {
        ArgumentNullException.ThrowIfNull(body);
        Message(from, to, text);
        Activate(to);
        try {
            body(Diagram);
        }
        finally {
            if ((Source.Names.Use(to).State & NameState.Destroyed) == 0)
                Deactivate(to);
        }
        return Diagram;
    }

    /// <summary>Adds an answer: a dotted arrow.</summary>
    /// <param name="from">Who answers.</param>
    /// <param name="to">Who gets the answer.</param>
    /// <param name="text">The text on the arrow.</param>
    public SequenceBuilder Reply(string from, string to, string text) => Message(from, to, text, new SequenceArrow { Line = SequenceLineStyle.Dotted });

    /// <summary>Adds a message that nobody waits for: a solid line with an open arrowhead.</summary>
    /// <param name="from">Who sends it.</param>
    /// <param name="to">Who gets it.</param>
    /// <param name="text">The text on the arrow.</param>
    public SequenceBuilder Send(string from, string to, string text) => Message(from, to, text, new SequenceArrow { Head = SequenceArrowHead.Async });

    /// <summary>Adds a message with any arrow.</summary>
    /// <param name="from">Who sends it.</param>
    /// <param name="to">Who gets it.</param>
    /// <param name="text">The text on the arrow.</param>
    /// <param name="arrow">How it looks.</param>
    public SequenceBuilder Message(string from, string to, string text, SequenceArrow arrow = default) {
        ArgumentNullException.ThrowIfNull(text);
        Check(arrow);
        string sender = Use(from).Id!, receiver = Use(to).Id!;
        SourceText output = Source.Steps;
        output.Write(sender);
        if (arrow.CircleAtSender)
            output.Write("()");
        WriteArrow(output, arrow);
        if (arrow.CircleAtReceiver)
            output.Write("()");
        output.Write(receiver);
        WriteText(output, ": ", text);
        return Diagram;
    }

    /// <summary>Adds a participant at this point of the diagram, with the message that creates it.</summary>
    /// <param name="from">Who creates it.</param>
    /// <param name="name">The name of the new participant, which nothing may use earlier.</param>
    /// <param name="text">The text on the arrow.</param>
    /// <param name="label">What the new participant shows; its name when left out.</param>
    /// <param name="kind">How it is drawn.</param>
    public SequenceBuilder Create(string from, string name, string text, string? label = null, SequenceParticipantKind kind = SequenceParticipantKind.Participant) {
        ArgumentNullException.ThrowIfNull(text);
        _ = Use(from);
        if ((Source.Names.Use(name).State & (NameState.Mentioned | NameState.Declared)) != 0)
            throw new InvalidOperationException($"'{ControlText.Visible(name)}' already took part in the diagram, so it cannot be created here.");
        CheckKind(kind);
        string id = Source.Names.Declare(name).Id!;
        Source.Steps.Write("create ");
        WriteParticipant(Source.Steps, id, label ?? name, kind);
        return Message(from, name, text);
    }

    /// <summary>Ends a participant with a message to it. No later step may name it.</summary>
    /// <param name="from">Who ends it.</param>
    /// <param name="to">The participant that ends.</param>
    /// <param name="text">The text on the arrow.</param>
    public SequenceBuilder Destroy(string from, string to, string text) => Destroy(from, to, to, text, SequenceArrowHead.Cross);

    /// <summary>Ends a participant with its own last message. No later step may name it.</summary>
    /// <param name="from">The participant that ends.</param>
    /// <param name="to">Who gets the message.</param>
    /// <param name="text">The text on the arrow.</param>
    public SequenceBuilder DestroySelf(string from, string to, string text) => Destroy(from, to, from, text, SequenceArrowHead.Filled);

    /// <summary>Shows a participant as active from here on. <see cref="Call(string, string, string, Action{SequenceBuilder})"/> does this for you.</summary>
    /// <param name="name">The participant.</param>
    public SequenceBuilder Activate(string name) {
        ref NameEntry entry = ref Use(name);
        entry.Number++;
        WriteStep("activate ", entry.Id!);
        return Diagram;
    }

    /// <summary>Ends the latest activation of a participant.</summary>
    /// <param name="name">The participant.</param>
    public SequenceBuilder Deactivate(string name) {
        ref NameEntry entry = ref Use(name);
        if (entry.Number == 0)
            throw new InvalidOperationException($"'{ControlText.Visible(name)}' is not active at this point.");
        entry.Number--;
        WriteStep("deactivate ", entry.Id!);
        return Diagram;
    }

    /// <summary>Adds a note left of a participant.</summary>
    /// <param name="name">The participant.</param>
    /// <param name="text">The note.</param>
    public SequenceBuilder NoteLeft(string name, string text) => Note("Note left of ", name, name, text);

    /// <summary>Adds a note right of a participant.</summary>
    /// <param name="name">The participant.</param>
    /// <param name="text">The note.</param>
    public SequenceBuilder NoteRight(string name, string text) => Note("Note right of ", name, name, text);

    /// <summary>Adds a note over a participant.</summary>
    /// <param name="name">The participant.</param>
    /// <param name="text">The note.</param>
    public SequenceBuilder NoteOver(string name, string text) => Note("Note over ", name, name, text);

    /// <summary>Adds a note over everyone from one participant to another.</summary>
    /// <param name="first">The participant at one end.</param>
    /// <param name="last">The participant at the other end.</param>
    /// <param name="text">The note.</param>
    public SequenceBuilder NoteOver(string first, string last, string text) => Note("Note over ", first, last, text);

    /// <summary>Adds a link to the menu of a participant.</summary>
    /// <param name="name">The participant.</param>
    /// <param name="label">The entry in the menu.</param>
    /// <param name="url">
    /// Where it leads. It is checked as the SVG writer checks links: an address that is not http, https, mailto or relative,
    /// such as <c>javascript:</c> in any spelling or encoding, is written as <c>about:blank</c>, as Mermaid's own sanitizer does.
    /// </param>
    /// <remarks>
    /// A sequence diagram has no tooltip or target for a link. Its URL stands without quotes, so <c>#</c> and <c>;</c> are
    /// percent-encoded: a fragment such as <c>#top</c> does not work here.
    /// </remarks>
    public SequenceBuilder Link(string name, string label, string url) {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(url);
        string id = Use(name).Id!;
        SourceText output = Source.Steps;
        output.Write("link ");
        output.Write(id);
        output.Write(": ");
        SourceWriter.Text(output, label.Length == 0 ? " " : label, TextPlace.Link);
        output.Write(" @ ");
        SourceLinks.Write(output, url, unquoted: true);
        output.Write('\n');
        return Diagram;
    }

    /// <summary>Numbers the messages from here on. If they had numbers before, it goes on counting.</summary>
    public SequenceBuilder AutoNumber() {
        Source.Steps.Write("autonumber\n");
        return Diagram;
    }

    /// <summary>Numbers the messages from here on, from a number of your own.</summary>
    /// <param name="start">The number of the next message.</param>
    /// <param name="step">How much each number is above the last.</param>
    public SequenceBuilder AutoNumber(int start, int step = 1) {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfLessThan(step, 1);
        SourceText output = Source.Steps;
        output.Write("autonumber ");
        output.Write(start);
        if (step != 1) {
            output.Write(' ');
            output.Write(step);
        }
        output.Write('\n');
        return Diagram;
    }

    private protected override void WriteRaw(string source) => SourceWriter.Raw(Source.Steps, source);

    private protected override string Missing => "with Participant, Actor, Database or Queue.";

    private static void WriteParticipant(SourceText output, string id, string label, SequenceParticipantKind kind) {
        output.Write(kind == SequenceParticipantKind.Actor ? "actor " : "participant ");
        output.Write(id);
        if (kind > SequenceParticipantKind.Actor) {
            output.Write("@{\"type\":\"");
            output.Write(kind switch {
                SequenceParticipantKind.Boundary => "boundary",
                SequenceParticipantKind.Control => "control",
                SequenceParticipantKind.Entity => "entity",
                SequenceParticipantKind.Database => "database",
                SequenceParticipantKind.Collections => "collections",
                _ => "queue",
            });
            output.Write("\"}");
        }
        if (id == label)
            output.Write('\n');
        else
            WriteText(output, " as ", label);
    }

    /// <summary>A participant, checked to exist still at this point.</summary>
    private ref NameEntry Use(string name) {
        ref NameEntry entry = ref Source.Names.Use(name);
        if ((entry.State & NameState.Destroyed) != 0)
            throw new InvalidOperationException($"'{ControlText.Visible(name)}' was destroyed earlier in the diagram.");
        entry.State |= NameState.Mentioned;
        return ref entry;
    }

    private SequenceBuilder Destroy(string from, string to, string destroyed, string text, SequenceArrowHead head) {
        ArgumentNullException.ThrowIfNull(text);
        _ = Use(from);
        _ = Use(to);
        WriteStep("destroy ", Use(destroyed).Id!);
        Message(from, to, text, new SequenceArrow { Head = head });
        Use(destroyed).State |= NameState.Destroyed;
        return Diagram;
    }

    private SequenceBuilder Note(string place, string first, string last, string text) {
        ArgumentNullException.ThrowIfNull(text);
        string left = Use(first).Id!, right = Use(last).Id!;
        Source.Steps.Write(place);
        Source.Steps.Write(left);
        if (!ReferenceEquals(left, right)) {
            Source.Steps.Write(',');
            Source.Steps.Write(right);
        }
        WriteText(Source.Steps, ": ", text);
        return Diagram;
    }

    private void WriteStep(string keyword, string id) {
        Source.Steps.Write(keyword);
        Source.Steps.Write(id);
        Source.Steps.Write('\n');
    }

    private static void WriteText(SourceText output, string before, string text) {
        output.Write(before);
        SourceWriter.Text(output, text, TextPlace.Sequence);
        output.Write('\n');
    }

    private static void CheckKind(SequenceParticipantKind kind) =>
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)kind, (int)SequenceParticipantKind.Queue, nameof(kind));

    private static void Check(in SequenceArrow arrow) {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)arrow.Head, (int)SequenceArrowHead.StickBottom, nameof(arrow));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)arrow.Line, (int)SequenceLineStyle.Dotted, nameof(arrow));
        if (arrow.TwoWay && (arrow.Head != SequenceArrowHead.Filled || arrow.AtSender))
            throw new ArgumentException("Only filled arrowheads can stand at both ends.", nameof(arrow));
        if (arrow.AtSender && arrow.Head < SequenceArrowHead.FilledTop)
            throw new ArgumentException("Only half arrowheads can stand at the sender.", nameof(arrow));
    }

    private static void WriteArrow(SourceText output, in SequenceArrow arrow) {
        string line = arrow.Line == SequenceLineStyle.Dotted ? "--" : "-";
        if (arrow.AtSender) {
            output.Write(arrow.Head switch {
                SequenceArrowHead.FilledTop => "/|",
                SequenceArrowHead.FilledBottom => "\\|",
                SequenceArrowHead.StickTop => "//",
                _ => "\\\\",
            });
            output.Write(line);
            return;
        }
        if (arrow.TwoWay)
            output.Write("<<");
        output.Write(line);
        output.Write(arrow.Head switch {
            SequenceArrowHead.None => ">",
            SequenceArrowHead.Cross => "x",
            SequenceArrowHead.Async => ")",
            SequenceArrowHead.FilledTop => "|\\",
            SequenceArrowHead.FilledBottom => "|/",
            SequenceArrowHead.StickTop => "\\\\",
            SequenceArrowHead.StickBottom => "//",
            _ => ">>",
        });
    }

    private static void WriteColor(SourceText output, RgbaColor color) {
        output.Write(color.Alpha == 255 ? "rgb(" : "rgba(");
        output.Write(color.Rgb >> 16);
        output.Write(',');
        output.Write((color.Rgb >> 8) & 255);
        output.Write(',');
        output.Write(color.Rgb & 255);
        if (color.Alpha != 255) {
            output.Write(',');
            Span<char> opacity = stackalloc char[8];
            _ = (color.Alpha / 255d).TryFormat(opacity, out int written, "0.###", CultureInfo.InvariantCulture);
            output.Write(opacity[..written]);
        }
        output.Write(')');
    }
}
