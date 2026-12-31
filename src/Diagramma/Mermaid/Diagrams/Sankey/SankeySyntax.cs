using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Sankey;

// ----- side-table rows (internal storage) -----

internal struct SankeyDiagramData {
    public SourceSpan Keyword;
}

internal struct SankeyNodeData {
    /// <summary>The name as first written, without the quotes; a doubled quote inside stays doubled.</summary>
    public SourceSpan Name;
    public int Ordinal;
    public bool Quoted;
}

/// <summary>A node written in a link: the row and the name span as written there.</summary>
internal struct SankeyReference {
    public int Row;
    public SourceSpan Name;
}

internal struct SankeyLinkData {
    public SankeyReference Source;
    public SankeyReference Target;
    public SourceSpan Value;
    public double Number;
}

// ----- public handles -----

/// <summary><c>sankey-beta</c> or <c>sankey</c>. Children: nodes (at first mention) and links in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SankeyDiagram : ISyntaxNode<SankeyDiagram> {
    internal SankeyDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<SankeyDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The node with this name, as it reads after CSV unquoting (quoted names keep doubled quotes doubled).</summary>
    public bool TryFindNode(ReadOnlySpan<char> name, out SankeyNode node) {
        int row = Node.Document.FindId(name);
        node = row < 0 ? default : new SankeyNode(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }

    static bool ISyntaxNode<SankeyDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SankeyDiagram;
    static SankeyDiagram ISyntaxNode<SankeyDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>A node, unique by name, created at its first mention.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SankeyNode : ISyntaxNode<SankeyNode> {
    internal SankeyNode(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Node.Data<SankeyNodeData>().Name;
    /// <summary>The name between the quotes, or the trimmed field.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>How the name was delimited.</summary>
    public TextForm NameForm => Node.Data<SankeyNodeData>().Quoted ? TextForm.Quoted : TextForm.Plain;
    /// <summary>Zero-based order of first mention.</summary>
    public int Ordinal => Node.Data<SankeyNodeData>().Ordinal;

    static bool ISyntaxNode<SankeyNode>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SankeyNode;
    static SankeyNode ISyntaxNode<SankeyNode>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>source,target,value</c>: a CSV row. A value that is not a number, negative or infinite warns and counts as zero.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SankeyLink : ISyntaxNode<SankeyLink> {
    internal SankeyLink(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref SankeyLinkData Data => ref Node.Data<SankeyLinkData>();
    /// <summary>The value written at <see cref="FromSpan"/>.</summary>
    public SankeyNode From => new(new SyntaxNode(Node.Document, Data.Source.Row));
    /// <summary>The value written at <see cref="ToSpan"/>.</summary>
    public SankeyNode To => new(new SyntaxNode(Node.Document, Data.Target.Row));
    /// <summary>Where <see cref="From"/> is written in the source.</summary>
    public SourceSpan FromSpan => Data.Source.Name;
    /// <summary>Where <see cref="To"/> is written in the source.</summary>
    public SourceSpan ToSpan => Data.Target.Name;
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The numeric prefix at <see cref="ValueSpan"/>; 0 when it is not a number, negative or infinite, as Mermaid 13 counts it.</summary>
    public double Value => Data.Number;

    static bool ISyntaxNode<SankeyLink>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SankeyLink;
    static SankeyLink ISyntaxNode<SankeyLink>.Create(SyntaxNode node) => new(node);
}
