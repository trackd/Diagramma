using System.Collections.Frozen;

namespace Diagramma.Mermaid;

/// <summary>Builds a railroad diagram: the rules of a grammar as tracks. Start with <see cref="MermaidDiagram.Railroad"/>.</summary>
/// <remarks>Mermaid writes a rule's name as an identifier: ASCII letters, digits, <c>_</c> and <c>-</c>. Any other name is an error.</remarks>
/// <example><code>
/// var number = MermaidDiagram.Railroad()
///     .Rule("number", number =&gt; number
///         .Optional(sign =&gt; sign.Terminal("-"))
///         .OneOrMore(digits =&gt; digits.Rule("digit")));
/// Console.WriteLine(number.ToMermaid());
/// </code></example>
public sealed class RailroadBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);
    private static readonly FrozenSet<string> s_words = FrozenSet.ToFrozenSet(["nonterminal", "zeroOrMore", "oneOrMore", "sequence", "optional", "terminal", "special", "choice"], StringComparer.Ordinal);
    private readonly RailroadPartBuilder _parts;

    internal RailroadBuilder() : base("railroad\n", s_syntax) {
        _parts = new RailroadPartBuilder(Source);
    }

    /// <summary>Adds a rule.</summary>
    /// <param name="name">What it is called.</param>
    /// <param name="parts">Adds its parts, one after the other. It runs at once, so a loop can stand in it.</param>
    /// <exception cref="ArgumentException">There is a rule with this name, or Mermaid cannot write it.</exception>
    public RailroadBuilder Rule(string name, Action<RailroadPartBuilder> parts) {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(parts);
        SourceWriter.CheckIdentifier(name, name, hyphens: true, s_words);
        if (_parts.IsOpen)
            throw new InvalidOperationException("A rule cannot stand in another rule. Name it there with the Rule of the lambda, and add it to the diagram.");
        _ = Source.Names.Declare(name);
        Source.Elements.Write(name);
        Source.Elements.Write(" = ");
        _parts.Rule(parts);
        Source.Elements.Write(" ;\n");
        return this;
    }

    private protected override string? Incomplete => _parts.IsOpen ? "A rule has not ended." : null;

    private protected override void Start() => _parts.Reset();
}

/// <summary>Adds the parts of a rule of a <see cref="RailroadBuilder"/>. In a choice each part is one of the alternatives; elsewhere they follow each other.</summary>
public sealed class RailroadPartBuilder {
    private readonly MermaidSource _source;
    private int _depth;
    private bool _hasPart; // the innermost list has a part already

    internal RailroadPartBuilder(MermaidSource source) {
        _source = source;
    }

    internal bool IsOpen => _depth > 0;

    /// <summary>Adds text that stands in the input as it is, in a rounded box.</summary>
    /// <param name="text">The text. A line break or a tab in it is drawn as <c>\n</c>, <c>\r</c> or <c>\t</c>.</param>
    public RailroadPartBuilder Terminal(string text) => Leaf("terminal(", text);

    /// <summary>Adds several texts that stand in the input as they are.</summary>
    /// <param name="texts">The texts.</param>
    public RailroadPartBuilder Terminals(params ReadOnlySpan<string> texts) {
        foreach (string text in texts)
            Terminal(text);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Terminals(ReadOnlySpan{string})"/>
    public RailroadPartBuilder Terminals(params string[] texts) {
        ArgumentNullException.ThrowIfNull(texts);
        return Terminals(new ReadOnlySpan<string>(texts));
    }

    /// <summary>Adds what a rule stands for, in a square box.</summary>
    /// <param name="name">The rule's name. It may be one that the diagram does not have.</param>
    public RailroadPartBuilder Rule(string name) => Leaf("nonterminal(", name);

    /// <summary>Adds what several rules stand for.</summary>
    /// <param name="names">The names of the rules.</param>
    public RailroadPartBuilder Rules(params ReadOnlySpan<string> names) {
        foreach (string name in names)
            Rule(name);
        return this;
    }

    /// <summary>The same from an array, for languages without spans, such as PowerShell.</summary>
    /// <inheritdoc cref="Rules(ReadOnlySpan{string})"/>
    public RailroadPartBuilder Rules(params string[] names) {
        ArgumentNullException.ThrowIfNull(names);
        return Rules(new ReadOnlySpan<string>(names));
    }

    /// <summary>Adds a description in words, in a dashed box.</summary>
    /// <param name="text">The description, such as <c>any letter</c>.</param>
    public RailroadPartBuilder Special(string text) => Leaf("special(", text);

    /// <summary>Adds parts that may be left out.</summary>
    /// <param name="parts">Adds the parts.</param>
    public RailroadPartBuilder Optional(Action<RailroadPartBuilder> parts) => Group("optional(sequence(", "))", parts);

    /// <summary>Adds parts that come once or more often.</summary>
    /// <param name="parts">Adds the parts.</param>
    public RailroadPartBuilder OneOrMore(Action<RailroadPartBuilder> parts) => Group("oneOrMore(sequence(", "))", parts);

    /// <summary>Adds parts that come any number of times, or not at all.</summary>
    /// <param name="parts">Adds the parts.</param>
    public RailroadPartBuilder ZeroOrMore(Action<RailroadPartBuilder> parts) => Group("zeroOrMore(sequence(", "))", parts);

    /// <summary>Adds a choice: one of the parts is taken.</summary>
    /// <param name="alternatives">Adds the alternatives. One with several parts is a <see cref="Sequence"/>.</param>
    public RailroadPartBuilder Choice(Action<RailroadPartBuilder> alternatives) => Group("choice(", ")", alternatives);

    /// <summary>Adds parts that follow each other, as one alternative of a choice.</summary>
    /// <param name="parts">Adds the parts.</param>
    public RailroadPartBuilder Sequence(Action<RailroadPartBuilder> parts) => Group("sequence(", ")", parts);

    internal void Reset() => (_depth, _hasPart) = (0, false);

    internal void Rule(Action<RailroadPartBuilder> parts) {
        _hasPart = false;
        Group("sequence(", ")", parts, isRule: true);
    }

    private RailroadPartBuilder Leaf(string open, string text) {
        ArgumentNullException.ThrowIfNull(text);
        SourceText output = Next();
        output.Write(open);
        output.Write('"');
        SourceWriter.Text(output, text.Length == 0 ? " " : text, TextPlace.Railroad);
        output.Write("\")");
        return this;
    }

    private RailroadPartBuilder Group(string open, string close, Action<RailroadPartBuilder> parts, bool isRule = false) {
        ArgumentNullException.ThrowIfNull(parts);
        SourceText output = isRule ? _source.Elements : Next();
        output.Write(open);
        _hasPart = false;
        _depth++;
        parts(this);
        _depth--;
        if (!_hasPart)
            throw new InvalidOperationException("A rule, a choice and everything else in a rule needs at least one part.");
        output.Write(close);
        return this;
    }

    private SourceText Next() {
        if (_depth == 0)
            throw new InvalidOperationException("The rule has ended. Add its parts in the lambda.");
        SourceText output = _source.Elements;
        if (_hasPart)
            output.Write(", ");
        _hasPart = true;
        return output;
    }
}
