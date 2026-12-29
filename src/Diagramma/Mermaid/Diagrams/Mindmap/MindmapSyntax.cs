using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Mindmap;

/// <summary>The delimiters around a <see cref="MindmapNode"/>'s label.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum MindmapNodeShape : byte {
    /// <summary>Bare text.</summary>
    Default,
    /// <summary><c>id[label]</c>.</summary>
    Square,
    /// <summary><c>id(label)</c>.</summary>
    Rounded,
    /// <summary><c>id((label))</c>.</summary>
    Circle,
    /// <summary><c>id))label((</c>; not rendered.</summary>
    Bang,
    /// <summary><c>id)label(</c>; not rendered.</summary>
    Cloud,
    /// <summary><c>id{{label}}</c>.</summary>
    Hexagon,
    /// <summary><c>id[[label]]</c>, drawn as a subroutine box.</summary>
    Subroutine,
}

// ----- side-table rows (internal storage) -----

internal struct MindmapDiagramData {
    public SourceSpan Keyword;
}

internal struct MindmapNodeData {
    public SourceSpan Id;
    /// <summary>Inside the delimiters; quotes kept.</summary>
    public SourceSpan Label;
    /// <summary>The indentation in columns, which decides nesting.</summary>
    public int Indent;
    public int Ordinal;
    public int ParentOrdinal;
    /// <summary>The shape its delimiters give.</summary>
    public MindmapNodeShape Shape;
}

internal struct MindmapIconData {
    /// <summary>Between the parentheses.</summary>
    public SourceSpan Value;
    /// <summary>The last word of <see cref="Value"/>, which names the glyph.</summary>
    public SourceSpan Name;
}

internal struct MindmapClassData {
    public SourceSpan Names;
}

// ----- public handles -----

/// <summary><c>mindmap</c>. Its one child is the root <see cref="MindmapNode"/>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct MindmapDiagram : ISyntaxNode<MindmapDiagram> {
    internal MindmapDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<MindmapDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The node with this explicit id.</summary>
    public bool TryFindNode(ReadOnlySpan<char> id, out MindmapNode node) {
        int row = Node.Document.FindId(id);
        node = row < 0 ? default : new MindmapNode(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }

    static bool ISyntaxNode<MindmapDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.MindmapDiagram;
    static MindmapDiagram ISyntaxNode<MindmapDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// One line of the indentation tree: bare text, a shaped label, or <c>id</c> plus a shaped label. Children: its <see cref="MindmapIcon"/> and
/// <see cref="MindmapClass"/> decorations, then the more indented nodes below it. The span runs to its last descendant.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct MindmapNode : ISyntaxNode<MindmapNode> {
    internal MindmapNode(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref MindmapNodeData Data => ref Node.Data<MindmapNodeData>();
    /// <summary>The explicit id; empty for bare text and for a shape on its own.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>The label inside the shape delimiters, without quotes or markdown backticks.</summary>
    public SourceSpan LabelSpan => TextForms.Inner(Node.Document, Data.Label, TextForm.Quoted | TextForm.Markdown);
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>How the label was delimited.</summary>
    public TextForm LabelForm => TextForms.Of(Node.Document, Data.Label, TextForm.Quoted | TextForm.Markdown);
    /// <summary>The shape its delimiters give.</summary>
    public MindmapNodeShape Shape => Data.Shape;
    /// <summary>Leading white space in columns, with each tab counted as 4.</summary>
    public int Indent => Data.Indent;

    static bool ISyntaxNode<MindmapNode>.Accepts(SyntaxKind kind) => kind == SyntaxKind.MindmapNode;
    static MindmapNode ISyntaxNode<MindmapNode>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>::icon(fa fa-book)</c> on its own line; a child of the node before it.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct MindmapIcon : ISyntaxNode<MindmapIcon> {
    internal MindmapIcon(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Node.Data<MindmapIconData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>The last word of the value, such as <c>fa-book</c>.</summary>
    public SourceSpan NameSpan => Node.Data<MindmapIconData>().Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);

    static bool ISyntaxNode<MindmapIcon>.Accepts(SyntaxKind kind) => kind == SyntaxKind.MindmapIcon;
    static MindmapIcon ISyntaxNode<MindmapIcon>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>:::class names</c>, on its own line or after a label; a child of its node. The last one of a node
/// is the one that counts. The terminal does not draw it.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct MindmapClass : ISyntaxNode<MindmapClass> {
    internal MindmapClass(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The space-separated class names.</summary>
    public SourceSpan NamesSpan => Node.Data<MindmapClassData>().Names;
    /// <summary>The text of <see cref="NamesSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Names => Node.Document.Text(NamesSpan);

    static bool ISyntaxNode<MindmapClass>.Accepts(SyntaxKind kind) => kind == SyntaxKind.MindmapClass;
    static MindmapClass ISyntaxNode<MindmapClass>.Create(SyntaxNode node) => new(node);
}
