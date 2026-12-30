using System.Collections.Frozen;
using System.Linq;

namespace Diagramma.Mermaid;

/// <summary>Builds an event model: what happens in a system, step by step. Start with <see cref="MermaidDiagram.EventModeling"/>.</summary>
/// <remarks>
/// The steps stand on the time line in the order of the calls. Mermaid joins each to the nearest step before it in another lane, so
/// most need no <c>from</c>. A name of two parts, such as <c>Cart.ItemAdded</c>, puts a step in a lane of its own for <c>Cart</c>.
/// Mermaid draws only ASCII letters, digits and <c>_</c> in a name and has no labels, so any other name is an error.
/// </remarks>
/// <example><code>
/// var borrow = MermaidDiagram.EventModeling()
///     .Ui("BookPage")
///     .Command("BorrowBook")
///     .Event("BookBorrowed");
/// Console.WriteLine(borrow.ToMermaid());
/// </code></example>
public sealed class EventModelingBuilder : MermaidBuilder {
    private const int MostSteps = 999; // a step's number has three digits
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);
    private static readonly FrozenSet<string> s_words = FrozenSet.ToFrozenSet([
        "resetframe", "readmodel", "processor", "timeframe", "command", "entity", "event", "jsobj", "figma", "given", "json", "salt", "html", "text", "data", "note", "when", "then", "rmo",
        "cmd", "evt", "pcr", "uri", "gwt", "ui", "md", "tf", "rf", "eventmodeling",
    ], StringComparer.Ordinal);
    private int _steps;
    private bool _isNew;

    internal EventModelingBuilder() : base("eventmodeling\n", s_syntax) { }

    /// <summary>Adds a screen that a person uses.</summary>
    /// <param name="step">What it is called, such as <c>Cart</c> or <c>Shop.Cart</c>. The same may come again later.</param>
    /// <param name="data">An example of what it shows, drawn below the name; it may have several lines.</param>
    /// <param name="name">A name for <c>from</c>, where a step comes more than once; else that means the last one.</param>
    /// <param name="from">The earlier steps an arrow comes from. Left out, it is the nearest in another lane.</param>
    /// <exception cref="ArgumentException">Mermaid cannot draw the name, or there is no such step to come from.</exception>
    public EventModelingBuilder Ui(string step, string? data = null, string? name = null, params ReadOnlySpan<string> from) => Add("ui", step, data, name, from);

    /// <summary>The same with an array or without an origin, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Ui(string, string?, string?, ReadOnlySpan{string})"/>
    public EventModelingBuilder Ui(string step, string? data = null, string? name = null, string[]? from = null) => Ui(step, data, name, new ReadOnlySpan<string>(from));

    /// <summary>Adds an automation: a program that acts by itself.</summary>
    /// <inheritdoc cref="Ui(string, string?, string?, ReadOnlySpan{string})"/>
    public EventModelingBuilder Processor(string step, string? data = null, string? name = null, params ReadOnlySpan<string> from) => Add("pcr", step, data, name, from);

    /// <summary>The same with an array or without an origin, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Processor(string, string?, string?, ReadOnlySpan{string})"/>
    public EventModelingBuilder Processor(string step, string? data = null, string? name = null, string[]? from = null) => Processor(step, data, name, new ReadOnlySpan<string>(from));

    /// <summary>Adds a command: what somebody wants to be done.</summary>
    /// <inheritdoc cref="Ui(string, string?, string?, ReadOnlySpan{string})"/>
    public EventModelingBuilder Command(string step, string? data = null, string? name = null, params ReadOnlySpan<string> from) => Add("cmd", step, data, name, from);

    /// <summary>The same with an array or without an origin, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Command(string, string?, string?, ReadOnlySpan{string})"/>
    public EventModelingBuilder Command(string step, string? data = null, string? name = null, string[]? from = null) => Command(step, data, name, new ReadOnlySpan<string>(from));

    /// <summary>Adds a read model: what somebody can look up.</summary>
    /// <inheritdoc cref="Ui(string, string?, string?, ReadOnlySpan{string})"/>
    public EventModelingBuilder ReadModel(string step, string? data = null, string? name = null, params ReadOnlySpan<string> from) => Add("rmo", step, data, name, from);

    /// <summary>The same with an array or without an origin, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="ReadModel(string, string?, string?, ReadOnlySpan{string})"/>
    public EventModelingBuilder ReadModel(string step, string? data = null, string? name = null, string[]? from = null) => ReadModel(step, data, name, new ReadOnlySpan<string>(from));

    /// <summary>Adds an event: what has happened.</summary>
    /// <inheritdoc cref="Ui(string, string?, string?, ReadOnlySpan{string})"/>
    public EventModelingBuilder Event(string step, string? data = null, string? name = null, params ReadOnlySpan<string> from) => Add("evt", step, data, name, from);

    /// <summary>The same with an array or without an origin, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Event(string, string?, string?, ReadOnlySpan{string})"/>
    public EventModelingBuilder Event(string step, string? data = null, string? name = null, string[]? from = null) => Event(step, data, name, new ReadOnlySpan<string>(from));

    /// <summary>Begins another flow: no arrow comes to the next step from those before, unless it says so with <c>from</c>.</summary>
    public EventModelingBuilder NewFlow() {
        _isNew = true;
        return this;
    }

    private EventModelingBuilder Add(string kind, string step, string? data, string? name, ReadOnlySpan<string> from) {
        Check(step);
        if (_steps == MostSteps)
            throw new InvalidOperationException("Mermaid's event models have at most 999 steps.");
        foreach (string source in from) {
            if (Source.Names.NumberOf(source) == 0)
                throw new ArgumentException($"There is no step '{ControlText.Visible(source)}' before '{step}' that it could come from.", nameof(from));
        }
        if (name is not null)
            Source.Names.Declare(name).Number = ++_steps;
        else
            _steps++;

        SourceText output = Source.Elements;
        output.Write(_isNew ? "rf " : "tf ");
        _isNew = false;
        Number(output, _steps);
        output.Write(' ');
        output.Write(kind);
        // After a blank these words begin a statement; at the start of a line they are names.
        output.Write(step.StartsWith("title", StringComparison.Ordinal) || step.StartsWith("acc", StringComparison.Ordinal) ? '\n' : ' ');
        output.Write(step);
        foreach (string source in from) {
            output.Write(" ->> ");
            Number(output, Source.Names.NumberOf(source));
        }
        if (!string.IsNullOrWhiteSpace(data))
            Data(output, data);
        output.Write('\n');

        if (step != name) {
            ref NameEntry last = ref Source.Names.Use(step);
            if (last.Number == 0)
                last = ref Source.Names.Declare(step);
            last.Number = _steps;
        }
        return this;
    }

    private void Data(SourceText output, ReadOnlySpan<char> data) {
        data = data.Trim("\r\n");
        if (!data.ContainsAny('\r', '\n')) {
            output.Write(" { ");
            SourceWriter.Text(output, data, TextPlace.Data);
            output.Write(" }");
            return;
        }
        output.Write(" [[d");
        output.Write(_steps);
        output.Write("]]");
        output = Source.Tail;
        output.Write("data d");
        output.Write(_steps);
        output.Write(" {\n");
        foreach (ReadOnlySpan<char> line in data.EnumerateLines()) {
            output.Write("  "); // Mermaid drops what all lines have, and a } at the start of a line would end the data
            ReadOnlySpan<char> text = line.TrimStart(' ');
            output.Write(line[..^text.Length]);
            SourceWriter.Text(output, text.TrimEnd(), TextPlace.Data);
            output.Write('\n');
        }
        output.Write("}\n");
    }

    private static void Number(SourceText output, int step) {
        if (step < 10)
            output.Write('0');
        output.Write(step);
    }

    private static void Check(string step) {
        ArgumentNullException.ThrowIfNull(step);
        foreach (Range range in step.AsSpan().Split('.'))
            SourceWriter.CheckIdentifier(step, step.AsSpan(range), hyphens: false, s_words);
    }

    private protected override void Start() => (_steps, _isNew) = (0, false);
}
