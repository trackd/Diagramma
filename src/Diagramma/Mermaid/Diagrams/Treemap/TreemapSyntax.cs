using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Treemap;

// ----- side-table rows (internal storage) -----

internal struct TreemapDiagramData {
    public SourceSpan Keyword;
}

internal struct TreemapItemData {
    /// <summary>Between the quotes.</summary>
    public SourceSpan Label;
    public SourceSpan Value;
    public SourceSpan Class;
    public double Number;
    /// <summary>The length of the blank run before the item, which decides nesting.</summary>
    public int Indent;
    public int Ordinal;
    public int ParentOrdinal;
    public bool HasValue;
}

// ----- public handles -----

/// <summary><c>treemap-beta</c> or <c>treemap</c>. Children: top-level items and <c>classDef</c> statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct TreemapDiagram : ISyntaxNode<TreemapDiagram> {
    internal TreemapDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<TreemapDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    static bool ISyntaxNode<TreemapDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.TreemapDiagram;
    static TreemapDiagram ISyntaxNode<TreemapDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>"label"</c> (a section, whose children are the more indented items below it) or <c>"label": value</c> (a leaf), either
/// optionally followed by <c>:::class</c>.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct TreemapItem : ISyntaxNode<TreemapItem> {
    internal TreemapItem(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref TreemapItemData Data => ref Node.Data<TreemapItemData>();
    /// <summary>The label between the quotes.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>True when it is leaf.</summary>
    public bool IsLeaf => Data.HasValue;
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The leaf's value; 0 for a section (its size is the sum of its leaves).</summary>
    public double Value => Data.Number;
    /// <summary>The class after <c>:::</c>; empty when absent.</summary>
    public SourceSpan ClassSpan => Data.Class;
    /// <summary>The text of <see cref="ClassSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Class => Node.Document.Text(ClassSpan);
    /// <summary>True when the class was written.</summary>
    public bool HasClass => !ClassSpan.IsEmpty;
    /// <summary>The blanks before it, which decide nesting, counted as Mermaid counts them (a tab is one).</summary>
    public int Indent => Data.Indent;

    static bool ISyntaxNode<TreemapItem>.Accepts(SyntaxKind kind) => kind == SyntaxKind.TreemapItem;
    static TreemapItem ISyntaxNode<TreemapItem>.Create(SyntaxNode node) => new(node);
}
