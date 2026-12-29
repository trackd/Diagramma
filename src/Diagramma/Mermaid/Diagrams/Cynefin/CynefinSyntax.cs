using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Cynefin;

/// <summary>A domain of the Cynefin framework.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum CynefinDomainKind : byte {
    /// <summary><c>complex</c>, at the top left.</summary>
    Complex,
    /// <summary><c>complicated</c>, at the top right.</summary>
    Complicated,
    /// <summary><c>clear</c>, at the bottom right.</summary>
    Clear,
    /// <summary><c>chaotic</c>, at the bottom left.</summary>
    Chaotic,
    /// <summary><c>confusion</c>, in the middle.</summary>
    Confusion,
}

internal struct CynefinDomainData {
    public SourceSpan Name;
    public CynefinDomainKind Kind;
    public bool Superseded;
}

internal struct CynefinItemData {
    public SourceSpan Label;
    public TextForm Form;
}

internal struct CynefinTransitionData {
    public SourceSpan From, To, Label;
    public CynefinDomainKind FromKind, ToKind;
    public TextForm Form;
    public bool HasLabel;
}

/// <summary><c>cynefin-beta</c>. Children: an optional <see cref="Title"/>, its domains and transitions, as written.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct CynefinDiagram : ISyntaxNode<CynefinDiagram> {
    internal CynefinDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The domains, as often as they are written.</summary>
    public SyntaxChildren<CynefinDomain> Domains => Node.Children<CynefinDomain>();
    /// <summary>The transitions.</summary>
    public SyntaxChildren<CynefinTransition> Transitions => Node.Children<CynefinTransition>();

    static bool ISyntaxNode<CynefinDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.CynefinDiagram;
    static CynefinDiagram ISyntaxNode<CynefinDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>A domain's name on a line, with items below it. Children: its items. The span is its name.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct CynefinDomain : ISyntaxNode<CynefinDomain> {
    internal CynefinDomain(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Which domain it is.</summary>
    public CynefinDomainKind Kind => Node.Data<CynefinDomainData>().Kind;
    /// <summary>True when this is the last authored block for its domain.</summary>
    public bool IsEffective => !Node.Data<CynefinDomainData>().Superseded;
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Node.Data<CynefinDomainData>().Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>What is in it.</summary>
    public SyntaxChildren<CynefinItem> Items => Node.Children<CynefinItem>();

    static bool ISyntaxNode<CynefinDomain>.Accepts(SyntaxKind kind) => kind == SyntaxKind.CynefinDomain;
    static CynefinDomain ISyntaxNode<CynefinDomain>.Create(SyntaxNode node) => new(node);
}

/// <summary>A quoted item of a domain.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct CynefinItem : ISyntaxNode<CynefinItem> {
    internal CynefinItem(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Label"/> is written in the source, without quotes.</summary>
    public SourceSpan LabelSpan => Node.Data<CynefinItemData>().Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>How <see cref="Label"/> is quoted.</summary>
    public TextForm LabelForm => Node.Data<CynefinItemData>().Form;
    /// <summary>The domain it is in.</summary>
    public CynefinDomain Owner => new(Node.Parent);

    static bool ISyntaxNode<CynefinItem>.Accepts(SyntaxKind kind) => kind == SyntaxKind.CynefinItem;
    static CynefinItem ISyntaxNode<CynefinItem>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>from --&gt; to : "label"</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct CynefinTransition : ISyntaxNode<CynefinTransition> {
    internal CynefinTransition(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref CynefinTransitionData Data => ref Node.Data<CynefinTransitionData>();
    /// <summary>Where it starts.</summary>
    public CynefinDomainKind From => Data.FromKind;
    /// <summary>Where <see cref="From"/> is written in the source.</summary>
    public SourceSpan FromSpan => Data.From;
    /// <summary>Where it ends.</summary>
    public CynefinDomainKind To => Data.ToKind;
    /// <summary>Where <see cref="To"/> is written in the source.</summary>
    public SourceSpan ToSpan => Data.To;
    /// <summary>Whether a label was written.</summary>
    public bool HasLabel => Data.HasLabel;
    /// <summary>Where <see cref="Label"/> is written in the source, without quotes.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>How <see cref="Label"/> is quoted.</summary>
    public TextForm LabelForm => Data.Form;

    static bool ISyntaxNode<CynefinTransition>.Accepts(SyntaxKind kind) => kind == SyntaxKind.CynefinTransition;
    static CynefinTransition ISyntaxNode<CynefinTransition>.Create(SyntaxNode node) => new(node);
}
