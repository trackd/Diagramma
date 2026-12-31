using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Journey;

// ----- side-table rows (internal storage) -----

internal struct JourneyDiagramData {
    public SourceSpan Keyword;
}

/// <summary>A title or section name: the text after the keyword, trimmed, quotes included.</summary>
internal struct JourneyTextData {
    public SourceSpan Keyword;
    public SourceSpan Text;
}

internal struct JourneyTaskData {
    public SourceSpan Name;
    public SourceSpan Score;
    public SourceSpan Actors;
    public double Value;
}

// ----- public handles -----

/// <summary><c>journey</c>. Children: titles, tasks before the first section, and sections in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct JourneyDiagram : ISyntaxNode<JourneyDiagram> {
    internal JourneyDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<JourneyDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    static bool ISyntaxNode<JourneyDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.JourneyDiagram;
    static JourneyDiagram ISyntaxNode<JourneyDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>section name</c>. Its span runs to its last task, and its children are the tasks up to the next section.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct JourneySection : ISyntaxNode<JourneySection> {
    internal JourneySection(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The tasks in this section.</summary>
    public SyntaxChildren<JourneyTask> Tasks => Node.Children<JourneyTask>();
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Node.Data<JourneyTextData>().Text;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);

    static bool ISyntaxNode<JourneySection>.Accepts(SyntaxKind kind) => kind == SyntaxKind.JourneySection;
    static JourneySection ISyntaxNode<JourneySection>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>name: score[: actor, …]</c>. Children: one <see cref="JourneyActor"/> per comma-separated actor.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct JourneyTask : ISyntaxNode<JourneyTask> {
    internal JourneyTask(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref JourneyTaskData Data => ref Node.Data<JourneyTaskData>();
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>Where <see cref="Score"/> is written in the source.</summary>
    public SourceSpan ScoreSpan => Data.Score;
    /// <summary>The parsed score (Mermaid uses 1 to 5; the renderer rounds and clamps to 0..5).</summary>
    public double Score => Data.Value;
    /// <summary>Everything after the second colon; empty when there are no actors.</summary>
    public SourceSpan ActorsSpan => Data.Actors;
    /// <summary>The text of <see cref="ActorsSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Actors => Node.Document.Text(ActorsSpan);
    /// <summary>True when the actors was written.</summary>
    public bool HasActors => !ActorsSpan.IsEmpty;

    static bool ISyntaxNode<JourneyTask>.Accepts(SyntaxKind kind) => kind == SyntaxKind.JourneyTask;
    static JourneyTask ISyntaxNode<JourneyTask>.Create(SyntaxNode node) => new(node);
}

/// <summary>One actor of a task; its span is the trimmed name.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct JourneyActor : ISyntaxNode<JourneyActor> {
    internal JourneyActor(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Node.Span;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Text;

    static bool ISyntaxNode<JourneyActor>.Accepts(SyntaxKind kind) => kind == SyntaxKind.JourneyActor;
    static JourneyActor ISyntaxNode<JourneyActor>.Create(SyntaxNode node) => new(node);
}
