using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.TreeView;

internal struct TreeViewNodeData {
    public SourceSpan Name;
    public TextForm Form;
    public SourceSpan Icon;
    public SourceSpan Description;
    public bool HasIcon, HasDescription, Folder;
    /// <summary>The indentation in columns, which decides nesting; 4 for each level of one that is drawn with boxes.</summary>
    public int Indent;
}

/// <summary><c>treeView-beta</c>. Children: an optional <see cref="Title"/>, then the topmost <see cref="TreeViewNode"/>s.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct TreeViewDiagram : ISyntaxNode<TreeViewDiagram> {
    internal TreeViewDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The topmost nodes.</summary>
    public SyntaxChildren<TreeViewNode> Nodes => Node.Children<TreeViewNode>();

    static bool ISyntaxNode<TreeViewDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.TreeViewDiagram;
    static TreeViewDiagram ISyntaxNode<TreeViewDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>A file, folder or other node: <c>name :::class icon(pack:name) ## description</c>. Children: a <see cref="StyleClassReference"/> for each class, then the nodes in it. It may come after box drawing characters, as in the output of <c>tree</c>. The span is its own line, without those.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct TreeViewNode : ISyntaxNode<TreeViewNode> {
    internal TreeViewNode(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref TreeViewNodeData Data => ref Node.Data<TreeViewNodeData>();
    /// <summary>Whether it is a folder: its name ends in a slash, which <see cref="Name"/> leaves out.</summary>
    public bool IsFolder => Data.Folder;
    /// <summary>Where <see cref="Name"/> is written in the source, without quotes and a folder's slash.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>How <see cref="Name"/> is quoted.</summary>
    public TextForm NameForm => Data.Form;
    /// <summary>Whether an icon was written.</summary>
    public bool HasIcon => Data.HasIcon;
    /// <summary>Where <see cref="Icon"/> is written in the source.</summary>
    public SourceSpan IconSpan => Data.Icon;
    /// <summary>The icon's name, with its pack if it has one.</summary>
    public ReadOnlySpan<char> Icon => Node.Document.Text(Data.Icon);
    /// <summary>Whether a description was written.</summary>
    public bool HasDescription => Data.HasDescription;
    /// <summary>Where <see cref="Description"/> is written in the source.</summary>
    public SourceSpan DescriptionSpan => Data.Description;
    /// <summary>The text after <c>##</c>.</summary>
    public ReadOnlySpan<char> Description => Node.Document.Text(Data.Description);
    /// <summary>The indentation in columns, which decides nesting.</summary>
    public int Indent => Data.Indent;
    /// <summary>The nodes in it.</summary>
    public SyntaxChildren<TreeViewNode> Nodes => Node.Children<TreeViewNode>();

    static bool ISyntaxNode<TreeViewNode>.Accepts(SyntaxKind kind) => kind == SyntaxKind.TreeViewNode;
    static TreeViewNode ISyntaxNode<TreeViewNode>.Create(SyntaxNode node) => new(node);
}
