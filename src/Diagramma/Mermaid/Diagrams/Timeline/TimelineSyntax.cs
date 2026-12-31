using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Timeline;

// ----- side-table rows (internal storage) -----

internal struct TimelineDiagramData {
    public SourceSpan Keyword;
    /// <summary><c>LR</c> or <c>TD</c>; empty when not written.</summary>
    public SourceSpan Direction;
}

/// <summary>A title, section or period: the trimmed text, quotes included (handles strip them).</summary>
internal struct TimelineTextData {
    public SourceSpan Text;
}

// ----- public handles -----

/// <summary><c>timeline</c>. Children: titles, periods before the first section, and sections in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct TimelineDiagram : ISyntaxNode<TimelineDiagram> {
    internal TimelineDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<TimelineDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>The <c>LR</c> or <c>TD</c> after the keyword; empty when not written.</summary>
    public SourceSpan DirectionSpan => Node.Data<TimelineDiagramData>().Direction;
    /// <summary>Which way time runs: to the right unless <c>TD</c> was written.</summary>
    public DiagramDirection Direction => Node.Document.Text(DirectionSpan).Equals("TD", StringComparison.OrdinalIgnoreCase) ? DiagramDirection.TopToBottom : DiagramDirection.LeftToRight;

    static bool ISyntaxNode<TimelineDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.TimelineDiagram;
    static TimelineDiagram ISyntaxNode<TimelineDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>section name</c>. Its span runs to its last period line, and its children are its periods.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct TimelineSection : ISyntaxNode<TimelineSection> {
    internal TimelineSection(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The periods in this section.</summary>
    public SyntaxChildren<TimelinePeriod> Periods => Node.Children<TimelinePeriod>();
    /// <summary>The trimmed name, without quotes.</summary>
    public SourceSpan NameSpan => TextForms.Inner(Node.Document, Node.Data<TimelineTextData>().Text, TextForm.Quoted);
    /// <summary>How the name was delimited.</summary>
    public TextForm NameForm => TextForms.Of(Node.Document, Node.Data<TimelineTextData>().Text, TextForm.Quoted);
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);

    static bool ISyntaxNode<TimelineSection>.Accepts(SyntaxKind kind) => kind == SyntaxKind.TimelineSection;
    static TimelineSection ISyntaxNode<TimelineSection>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>period : event : event</c>. Its span runs to the last <c>: event</c> continuation line, and its children are the events of
/// every one of those lines.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct TimelinePeriod : ISyntaxNode<TimelinePeriod> {
    internal TimelinePeriod(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Its events, including those on continuation lines.</summary>
    public SyntaxChildren<TimelineEvent> Events => Node.Children<TimelineEvent>();
    /// <summary>The trimmed text, without quotes.</summary>
    public SourceSpan TextSpan => TextForms.Inner(Node.Document, Node.Data<TimelineTextData>().Text, TextForm.Quoted);
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(TextSpan);
    /// <summary>How the text was delimited.</summary>
    public TextForm TextForm => TextForms.Of(Node.Document, Node.Data<TimelineTextData>().Text, TextForm.Quoted);

    static bool ISyntaxNode<TimelinePeriod>.Accepts(SyntaxKind kind) => kind == SyntaxKind.TimelinePeriod;
    static TimelinePeriod ISyntaxNode<TimelinePeriod>.Create(SyntaxNode node) => new(node);
}

/// <summary>One event of a period; its span is the trimmed text between colons.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct TimelineEvent : ISyntaxNode<TimelineEvent> {
    internal TimelineEvent(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The trimmed text, without quotes.</summary>
    public SourceSpan TextSpan => TextForms.Inner(Node.Document, Node.Span, TextForm.Quoted);
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(TextSpan);
    /// <summary>How the text was delimited.</summary>
    public TextForm TextForm => TextForms.Of(Node.Document, Node.Span, TextForm.Quoted);
    /// <summary>The period the event belongs to.</summary>
    public TimelinePeriod Owner => new(Node.Parent);

    static bool ISyntaxNode<TimelineEvent>.Accepts(SyntaxKind kind) => kind == SyntaxKind.TimelineEvent;
    static TimelineEvent ISyntaxNode<TimelineEvent>.Create(SyntaxNode node) => new(node);
}
