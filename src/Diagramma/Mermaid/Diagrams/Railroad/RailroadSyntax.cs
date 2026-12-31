using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Railroad;

/// <summary>How a railroad diagram's rules are written.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum RailroadNotation : byte {
    /// <summary><c>railroad-beta</c>: functions, as in <c>sequence(terminal("a"), optional(nonterminal("b")))</c>.</summary>
    Functions,
    /// <summary><c>railroad-ebnf-beta</c>: ISO or W3C EBNF.</summary>
    Ebnf,
    /// <summary><c>railroad-abnf-beta</c>: the ABNF of RFC 5234.</summary>
    Abnf,
    /// <summary><c>railroad-peg-beta</c>: a parsing expression grammar.</summary>
    Peg,
}

/// <summary>What a <see cref="RailroadElement"/> is.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum RailroadElementKind : byte {
    /// <summary>Text as it is.</summary>
    Terminal,
    /// <summary>The name of a rule.</summary>
    NonTerminal,
    /// <summary>A description instead of a grammar.</summary>
    Special,
    /// <summary>Alternatives in brackets, or in a function.</summary>
    Group,
}

/// <summary>Whether a PEG element only looks at what comes next.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum RailroadLookahead : byte {
    /// <summary>It is read.</summary>
    None,
    /// <summary><c>&amp;</c>: it has to come next.</summary>
    Positive,
    /// <summary><c>!</c>: it must not come next.</summary>
    Negative,
}

internal struct RailroadDiagramData {
    public SourceSpan Keyword;
    public RailroadNotation Notation;
}

internal struct RailroadRuleData {
    public SourceSpan Name;
}

internal struct RailroadElementData {
    public SourceSpan Text;
    public TextForm Form;
    public RailroadElementKind Kind;
    public RailroadLookahead Lookahead;
    public bool Exception;
    public int Minimum;
    /// <summary>-1 for no limit.</summary>
    public int Maximum;
    /// <summary>EBNF's stacked loops (<c>a*?</c>, <c>[a]+</c>), two bits each and the outermost lowest: 1 may skip, 2 repeats, 3 both; 0 when there is one at most.</summary>
    public ulong Loops;
}

/// <summary>A railroad diagram. Children: an optional <see cref="Title"/>, then its rules.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RailroadDiagram : ISyntaxNode<RailroadDiagram> {
    internal RailroadDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<RailroadDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>The notation its rules are written in.</summary>
    public RailroadNotation Notation => Node.Data<RailroadDiagramData>().Notation;
    /// <summary>Its rules.</summary>
    public SyntaxChildren<RailroadRule> Rules => Node.Children<RailroadRule>();

    static bool ISyntaxNode<RailroadDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RailroadDiagram;
    static RailroadDiagram ISyntaxNode<RailroadDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>A rule, to its semicolon. Children: its alternatives.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RailroadRule : ISyntaxNode<RailroadRule> {
    internal RailroadRule(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Node.Data<RailroadRuleData>().Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>What it can be.</summary>
    public SyntaxChildren<RailroadAlternative> Alternatives => Node.Children<RailroadAlternative>();

    static bool ISyntaxNode<RailroadRule>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RailroadRule;
    static RailroadRule ISyntaxNode<RailroadRule>.Create(SyntaxNode node) => new(node);
}

/// <summary>One of the things a rule or group can be. Children: its elements, one after the other.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RailroadAlternative : ISyntaxNode<RailroadAlternative> {
    internal RailroadAlternative(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Its elements.</summary>
    public SyntaxChildren<RailroadElement> Elements => Node.Children<RailroadElement>();

    static bool ISyntaxNode<RailroadAlternative>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RailroadAlternative;
    static RailroadAlternative ISyntaxNode<RailroadAlternative>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// A terminal, rule name, description or group, with how often it comes: <c>a?</c>, <c>[a]</c> and <c>optional(a)</c> are all an
/// element with a <see cref="Minimum"/> of 0 and a <see cref="Maximum"/> of 1. Children: a group's alternatives.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RailroadElement : ISyntaxNode<RailroadElement> {
    internal RailroadElement(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref RailroadElementData Data => ref Node.Data<RailroadElementData>();
    /// <summary>What it is.</summary>
    public RailroadElementKind Kind => Data.Kind;
    /// <summary>Where <see cref="Text"/> is written in the source, without quotes; empty for a group.</summary>
    public SourceSpan TextSpan => Data.Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Text);
    /// <summary>How <see cref="Text"/> is quoted.</summary>
    public TextForm TextForm => Data.Form;
    /// <summary>How often it comes at least.</summary>
    public int Minimum => Data.Minimum;
    /// <summary>How often it comes at most, or null for no limit.</summary>
    public int? Maximum => Data.Maximum < 0 ? null : Data.Maximum;
    /// <summary>Its stacked loops, the outermost in the lowest two bits; see <see cref="RailroadElementData.Loops"/>.</summary>
    internal ulong Loops => Data.Loops;
    /// <summary>Whether it only looks at what comes next.</summary>
    public RailroadLookahead Lookahead => Data.Lookahead;
    /// <summary>Whether it is what the elements before it must not be (EBNF's <c>-</c>). A postfix behind it is about both: <c>a - b?</c> is <c>(a - b)?</c>.</summary>
    public bool IsException => Data.Exception;
    /// <summary>What a group can be.</summary>
    public SyntaxChildren<RailroadAlternative> Alternatives => Node.Children<RailroadAlternative>();

    static bool ISyntaxNode<RailroadElement>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RailroadElement;
    static RailroadElement ISyntaxNode<RailroadElement>.Create(SyntaxNode node) => new(node);
}
