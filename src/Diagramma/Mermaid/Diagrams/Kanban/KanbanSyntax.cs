using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Kanban;

/// <summary>The key of a <see cref="KanbanMetadata"/> entry.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum KanbanMetadataKind : byte {
    /// <summary>A key Mermaid does not define; kept in the tree, not rendered.</summary>
    Unknown,
    /// <summary>Assigned.</summary>
    Assigned,
    /// <summary>Ticket.</summary>
    Ticket,
    /// <summary>Priority.</summary>
    Priority,
    /// <summary><c>label</c>: replaces the item's text.</summary>
    Label,
}

// ----- side-table rows (internal storage) -----

internal struct KanbanDiagramData {
    public SourceSpan Keyword;
}

internal struct KanbanItemData {
    /// <summary>The written id, or the whole text of a bare item that is an identifier; empty otherwise.</summary>
    public SourceSpan Id;
    /// <summary>Inside the brackets, or the whole text of a bare item.</summary>
    public SourceSpan Label;
    /// <summary>The indentation in columns, which decides nesting.</summary>
    public int Indent;
    /// <summary>1-based position among all columns and cards.</summary>
    public int Ordinal;
    public bool HasBrackets;
}

internal struct KanbanMetadataData {
    public SourceSpan Key;
    /// <summary>Trimmed, without single quotes (double quotes are kept; layout decodes).</summary>
    public SourceSpan Value;
    public KanbanMetadataKind Kind;
}

// ----- public handles -----

/// <summary><c>kanban</c>. Children: its columns in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct KanbanDiagram : ISyntaxNode<KanbanDiagram> {
    internal KanbanDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<KanbanDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The column or card with this id.</summary>
    public bool TryFindItem(ReadOnlySpan<char> id, out SyntaxNode item) {
        int row = Node.Document.FindId(id);
        item = row < 0 ? default : new SyntaxNode(Node.Document, row);
        return row >= 0;
    }

    static bool ISyntaxNode<KanbanDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.KanbanDiagram;
    static KanbanDiagram ISyntaxNode<KanbanDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>An item at the first item's indentation. Children: any metadata (not rendered on a column), then its cards. The span runs to its last card.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct KanbanColumn : ISyntaxNode<KanbanColumn> {
    internal KanbanColumn(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The cards in this column.</summary>
    public SyntaxChildren<KanbanCard> Cards => Node.Children<KanbanCard>();
    private ref KanbanItemData Data => ref Node.Data<KanbanItemData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>True when the brackets was written.</summary>
    public bool HasBrackets => Data.HasBrackets;
    /// <summary>The indentation in columns, which decides nesting.</summary>
    public int Indent => Data.Indent;

    static bool ISyntaxNode<KanbanColumn>.Accepts(SyntaxKind kind) => kind == SyntaxKind.KanbanColumn;
    static KanbanColumn ISyntaxNode<KanbanColumn>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>id[label]</c>, <c>[label]</c> or bare text, more indented than its column, then optional <c>@{ … }</c>. Children: its metadata.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct KanbanCard : ISyntaxNode<KanbanCard> {
    internal KanbanCard(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref KanbanItemData Data => ref Node.Data<KanbanItemData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>True when the brackets was written.</summary>
    public bool HasBrackets => Data.HasBrackets;
    /// <summary>The indentation in columns, which decides nesting.</summary>
    public int Indent => Data.Indent;
    /// <summary>The column the card is in.</summary>
    public KanbanColumn Owner => new(Node.Parent);

    static bool ISyntaxNode<KanbanCard>.Accepts(SyntaxKind kind) => kind == SyntaxKind.KanbanCard;
    static KanbanCard ISyntaxNode<KanbanCard>.Create(SyntaxNode node) => new(node);
}

/// <summary>One <c>key: value</c> entry of an <c>@{ … }</c> block.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct KanbanMetadata : ISyntaxNode<KanbanMetadata> {
    internal KanbanMetadata(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref KanbanMetadataData Data => ref Node.Data<KanbanMetadataData>();
    /// <summary>Which <see cref="KanbanMetadataKind"/> this is.</summary>
    public KanbanMetadataKind Kind => Data.Kind;
    /// <summary>Where <see cref="Key"/> is written in the source.</summary>
    public SourceSpan KeySpan => Data.Key;
    /// <summary>The text of <see cref="KeySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Key => Node.Document.Text(Data.Key);
    /// <summary>The value, without single quotes.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(Data.Value);

    static bool ISyntaxNode<KanbanMetadata>.Accepts(SyntaxKind kind) => kind == SyntaxKind.KanbanMetadata;
    static KanbanMetadata ISyntaxNode<KanbanMetadata>.Create(SyntaxNode node) => new(node);
}
