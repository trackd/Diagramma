using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Info;

internal struct InfoData {
    public bool ShowInfo;
}

/// <summary>An <c>info</c> diagram, optionally followed by <c>showInfo</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct InfoDiagram : ISyntaxNode<InfoDiagram> {
    internal InfoDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Whether the optional <c>showInfo</c> keyword was written.</summary>
    public bool HasShowInfo => Node.Data<InfoData>().ShowInfo;
    static bool ISyntaxNode<InfoDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.InfoDiagram;
    static InfoDiagram ISyntaxNode<InfoDiagram>.Create(SyntaxNode node) => new(node);
}
