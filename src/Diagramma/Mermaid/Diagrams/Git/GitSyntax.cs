using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Git;

/// <summary>The direction2 after <c>gitGraph</c>.</summary>

/// <summary>The <c>type:</c> of a commit, merge or cherry-pick: how it is drawn.</summary>
public enum GitCommitType : byte {
    /// <summary>A plain dot: <c>NORMAL</c>.</summary>
    Normal,
    /// <summary>A crossed dot, for a commit that takes another one back: <c>REVERSE</c>.</summary>
    Reverse,
    /// <summary>A square, to stand out: <c>HIGHLIGHT</c>.</summary>
    Highlight,
}

/// <summary>Which of a <see cref="GitStatementData"/>'s values were written in double quotes (lowering decodes those).</summary>
[Flags]
internal enum GitQuoted : byte { None = 0, Name = 1, Id = 2, Tag = 4, Parent = 8, Message = 16 }

// ----- side-table rows (internal storage) -----

internal struct GitDiagramData {
    public SourceSpan Keyword;
    public SourceSpan DirectionSpan;
    /// <summary>The direction the statement sets.</summary>
    public DiagramDirection Direction;
}

/// <summary>Shared by every statement. Spans exclude quotes.</summary>
/// <summary>A tag after the first.</summary>
internal struct GitTagData {
    public SourceSpan Text;
    public bool Quoted;
}

internal struct GitStatementData {
    public SourceSpan Command;
    /// <summary>The branch of <c>branch</c>, <c>checkout</c>, <c>switch</c> and <c>merge</c>.</summary>
    public SourceSpan Name;
    public SourceSpan Id;
    public SourceSpan Tag;
    public SourceSpan Message;
    public SourceSpan Parent;
    public SourceSpan TypeSpan;
    public SourceSpan OrderSpan;
    public int Order;
    public GitCommitType Type;
    public GitQuoted Quoted;
    public bool HasOrder;
    /// <summary>The statement parsed but failed a check of Mermaid's builder, so it changes nothing.</summary>
    public bool Rejected;
}

// ----- public handles -----

/// <summary><c>gitGraph</c> with an optional direction2. Children: statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GitDiagram : ISyntaxNode<GitDiagram> {
    internal GitDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<GitDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>The direction2 as written; empty for the default left to right.</summary>
    public SourceSpan DirectionSpan => Node.Data<GitDiagramData>().DirectionSpan;
    /// <summary>The value written at <see cref="DirectionSpan"/>.</summary>
    public DiagramDirection Direction => Node.Data<GitDiagramData>().Direction;

    static bool ISyntaxNode<GitDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GitDiagram;
    static GitDiagram ISyntaxNode<GitDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>commit [id: "x"] [type: NORMAL|REVERSE|HIGHLIGHT] [tag: "x"]</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GitCommit : ISyntaxNode<GitCommit> {
    internal GitCommit(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref GitStatementData Data => ref Node.Data<GitStatementData>();
    /// <summary>The explicit id; empty when generated.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>True when the id was written.</summary>
    public bool HasId => !IdSpan.IsEmpty;
    /// <summary>Where <see cref="Tag"/> is written in the source: the first tag. The others are <see cref="GitTag"/> children.</summary>
    public SourceSpan TagSpan => Data.Tag;
    /// <summary>The text of <see cref="TagSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Tag => Node.Document.Text(TagSpan);
    /// <summary>Where <see cref="Message"/> is written in the source: after <c>msg:</c>, or a string without a key.</summary>
    public SourceSpan MessageSpan => Data.Message;
    /// <summary>The text of <see cref="MessageSpan"/>, undecoded; empty when there is none.</summary>
    public ReadOnlySpan<char> Message => Node.Document.Text(MessageSpan);
    /// <summary>The <c>type:</c> value, or <see cref="GitCommitType.Normal"/> when none was written.</summary>
    public GitCommitType Type => Data.Type;

    static bool ISyntaxNode<GitCommit>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GitCommit;
    static GitCommit ISyntaxNode<GitCommit>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>branch name [order: n]</c>: creates a branch at the current head and checks it out.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GitBranch : ISyntaxNode<GitBranch> {
    internal GitBranch(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref GitStatementData Data => ref Node.Data<GitStatementData>();
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>The <c>order:</c> value, or null when none was written.</summary>
    public int? Order => Data.HasOrder ? Data.Order : null;

    static bool ISyntaxNode<GitBranch>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GitBranch;
    static GitBranch ISyntaxNode<GitBranch>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>checkout name</c> or <c>switch name</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GitCheckout : ISyntaxNode<GitCheckout> {
    internal GitCheckout(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref GitStatementData Data => ref Node.Data<GitStatementData>();
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>True when it is switch.</summary>
    public bool IsSwitch => Node.Document.Text(Data.Command) is "switch";

    static bool ISyntaxNode<GitCheckout>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GitCheckout;
    static GitCheckout ISyntaxNode<GitCheckout>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>merge name [id: "x"] [type: …] [tag: "x"]</c>: a commit on the current branch whose second parent is the head of <c>name</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GitMerge : ISyntaxNode<GitMerge> {
    internal GitMerge(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref GitStatementData Data => ref Node.Data<GitStatementData>();
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>True when an id was written.</summary>
    public bool HasId => !IdSpan.IsEmpty;
    /// <summary>Where <see cref="Tag"/> is written in the source: the first tag. The others are <see cref="GitTag"/> children.</summary>
    public SourceSpan TagSpan => Data.Tag;
    /// <summary>The text of <see cref="TagSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Tag => Node.Document.Text(TagSpan);
    /// <summary>The <c>type:</c> value, or <see cref="GitCommitType.Normal"/> when none was written.</summary>
    public GitCommitType Type => Data.Type;
    /// <summary>True when <c>type:</c> was written: a merge without one is drawn as a merge, and with <see cref="GitCommitType.Normal"/> as a plain commit.</summary>
    public bool HasType => !Data.TypeSpan.IsEmpty;

    static bool ISyntaxNode<GitMerge>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GitMerge;
    static GitMerge ISyntaxNode<GitMerge>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>cherry-pick id: "x" [parent: "y"] [tag: "x"]</c>: copies commit <c>x</c> (from another branch) onto the current branch.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GitCherryPick : ISyntaxNode<GitCherryPick> {
    internal GitCherryPick(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref GitStatementData Data => ref Node.Data<GitStatementData>();
    /// <summary>The picked commit.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>For a merge commit, which of its parents to pick against.</summary>
    public SourceSpan ParentSpan => Data.Parent;
    /// <summary>The text of <see cref="ParentSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Parent => Node.Document.Text(ParentSpan);
    /// <summary>Where <see cref="Tag"/> is written in the source: the first tag. The others are <see cref="GitTag"/> children.</summary>
    public SourceSpan TagSpan => Data.Tag;
    /// <summary>The text of <see cref="TagSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Tag => Node.Document.Text(TagSpan);
    /// <summary>True when <c>tag:</c> was written, also an empty one: a pick without any has a tag that names the commit.</summary>
    public bool HasTag => (Data.Quoted & GitQuoted.Tag) != 0;
    /// <summary>The <c>type:</c> value, or <see cref="GitCommitType.Normal"/> when none was written.</summary>
    public GitCommitType Type => Data.Type;

    static bool ISyntaxNode<GitCherryPick>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GitCherryPick;
    static GitCherryPick ISyntaxNode<GitCherryPick>.Create(SyntaxNode node) => new(node);
}

/// <summary>A commit's second or later <c>tag:</c>; its parent is the commit, merge or cherry-pick.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct GitTag : ISyntaxNode<GitTag> {
    internal GitTag(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Text"/> is written in the source, without quotes.</summary>
    public SourceSpan TextSpan => Node.Data<GitTagData>().Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(TextSpan);

    static bool ISyntaxNode<GitTag>.Accepts(SyntaxKind kind) => kind == SyntaxKind.GitTag;
    static GitTag ISyntaxNode<GitTag>.Create(SyntaxNode node) => new(node);
}

