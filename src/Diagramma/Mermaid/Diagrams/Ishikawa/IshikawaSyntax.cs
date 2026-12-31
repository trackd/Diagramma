using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Ishikawa;

internal struct IshikawaDiagramData {
    public SourceSpan Keyword;
}

internal struct IshikawaNodeData {
    public SourceSpan Text;
    /// <summary>The blanks before the text, a tab counting as one, which decide nesting.</summary>
    public int Indent;
}

/// <summary><c>ishikawa</c>, a fishbone diagram. Child: the effect, an <see cref="IshikawaNode"/>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct IshikawaDiagram : ISyntaxNode<IshikawaDiagram> {
    internal IshikawaDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<IshikawaDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    static bool ISyntaxNode<IshikawaDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.IshikawaDiagram;
    static IshikawaDiagram ISyntaxNode<IshikawaDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>The effect (the first line), a cause, or a cause of one. Children: its causes. The span is its own line.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct IshikawaNode : ISyntaxNode<IshikawaNode> {
    internal IshikawaNode(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref IshikawaNodeData Data => ref Node.Data<IshikawaNodeData>();
    /// <summary>Where <see cref="Text"/> is written in the source.</summary>
    public SourceSpan TextSpan => Data.Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Text);
    /// <summary>The blanks before the text, a tab counting as one, which decide nesting: a cause with fewer than the first cause is one of the effect's.</summary>
    public int Indent => Data.Indent;
    /// <summary>Its causes.</summary>
    public SyntaxChildren<IshikawaNode> Causes => Node.Children<IshikawaNode>();

    static bool ISyntaxNode<IshikawaNode>.Accepts(SyntaxKind kind) => kind == SyntaxKind.IshikawaNode;
    static IshikawaNode ISyntaxNode<IshikawaNode>.Create(SyntaxNode node) => new(node);
}
