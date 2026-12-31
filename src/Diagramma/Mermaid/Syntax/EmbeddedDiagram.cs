using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Syntax;

/// <summary>One <c>mermaid id { … }</c> block.</summary>
internal struct EmbeddedDiagramData {
    /// <summary>The flowchart node or state the block is.</summary>
    public int Owner;
    public SourceSpan Id;
    /// <summary>Without its brackets and quotes; empty when none was written.</summary>
    public SourceSpan Title;
    /// <summary>From <c>mermaid</c> to the <c>{</c>.</summary>
    public SourceSpan Opener;
    public SourceSpan Body;
    public bool Folded;
    /// <summary>One-based index of the document its body was parsed into; 0 when it was not.</summary>
    public int Inner;
}

/// <summary>
/// A diagram written inside a flowchart or state diagram, <c>mermaid id["Title"] {</c> … <c>}</c>. Its parent is the
/// <see cref="FlowchartNode"/> or <see cref="StateNode"/> that edges refer to.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EmbeddedDiagram : ISyntaxNode<EmbeddedDiagram> {
    internal EmbeddedDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref EmbeddedDiagramData Data => ref Node.Data<EmbeddedDiagramData>();

    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>True when the block has a title that is not blank.</summary>
    public bool HasTitle => !Data.Title.IsEmpty;
    /// <summary>The title without its brackets and quotes; empty when absent.</summary>
    public SourceSpan TitleSpan => Data.Title;
    /// <summary>The text of <see cref="TitleSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Title => Node.Document.Text(Data.Title);
    /// <summary>The lines between the opener and the closing <c>}</c>, as written.</summary>
    public SourceSpan BodySpan => Data.Body;
    /// <summary>The text of <see cref="BodySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Body => Node.Document.Text(BodySpan);
    /// <summary>Whether <c>id@{ view: collapsed }</c> folds it: it is drawn without its diagram, which is not read.</summary>
    public bool IsFolded => Data.Folded;
    /// <summary>
    /// The diagram in the block, or null when it is folded or could not be read. It belongs to this document and is
    /// reset and disposed with it. Its source is the body without the indentation its lines share, and its spans are in that
    /// source; <see cref="MermaidDocument.ToOuterSource"/> maps them. Its diagnostics are also in the outer document, mapped.
    /// </summary>
    public MermaidDocument? Document => Node.Document.Embedded(Data.Inner);

    static bool ISyntaxNode<EmbeddedDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EmbeddedDiagram;
    static EmbeddedDiagram ISyntaxNode<EmbeddedDiagram>.Create(SyntaxNode node) => new(node);
}
