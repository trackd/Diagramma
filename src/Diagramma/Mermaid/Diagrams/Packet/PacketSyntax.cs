using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Packet;

// ----- side-table rows (internal storage) -----

internal struct PacketDiagramData {
    public SourceSpan Keyword;
}

internal struct PacketFieldData {
    public SourceSpan Bounds;
    public SourceSpan Label;
    public int Start;
    public int End;
    public bool Relative;
}

// ----- public handles -----

/// <summary><c>packet</c> or <c>packet-beta</c>. Children: titles and fields in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct PacketDiagram : ISyntaxNode<PacketDiagram> {
    internal PacketDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<PacketDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>True when it is beta.</summary>
    public bool IsBeta => Keyword is "packet-beta";

    static bool ISyntaxNode<PacketDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.PacketDiagram;
    static PacketDiagram ISyntaxNode<PacketDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>start[-end]: "label"</c> or <c>+count: "label"</c> (relative to the previous field). <see cref="Start"/> and
/// <see cref="End"/> are the resolved, inclusive bit positions.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct PacketField : ISyntaxNode<PacketField> {
    internal PacketField(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref PacketFieldData Data => ref Node.Data<PacketFieldData>();
    /// <summary>The text before the colon: <c>0-15</c>, <c>16</c> or <c>+8</c>.</summary>
    public SourceSpan BoundsSpan => Data.Bounds;
    /// <summary>The text of <see cref="BoundsSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Bounds => Node.Document.Text(BoundsSpan);
    /// <summary>True when it is relative.</summary>
    public bool IsRelative => Data.Relative;
    /// <summary>The first bit of the field.</summary>
    public int Start => Data.Start;
    /// <summary>The last bit of the field.</summary>
    public int End => Data.End;
    /// <summary>How many bits the field covers.</summary>
    public int Bits => Data.End - Data.Start + 1;
    /// <summary>The label between the quotes.</summary>
    public SourceSpan LabelSpan => new(Data.Label.Start + 1, Data.Label.Length - 2);
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);

    static bool ISyntaxNode<PacketField>.Accepts(SyntaxKind kind) => kind == SyntaxKind.PacketField;
    static PacketField ISyntaxNode<PacketField>.Create(SyntaxNode node) => new(node);
}
