using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Quadrant;

/// <summary>Which axis an axis statement labels.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum QuadrantAxisKind : byte {
    /// <summary>X.</summary>
    X,
    /// <summary>Y.</summary>
    Y,
}

// ----- side-table rows (internal storage) -----

internal struct QuadrantDiagramData {
    public SourceSpan Keyword;
}

internal struct QuadrantTextData {
    public SourceSpan Text;
}

internal struct QuadrantAxisData {
    public SourceSpan Low;
    public SourceSpan Arrow;
    public SourceSpan High;
    /// <summary>Which axis this statement labels.</summary>
    public QuadrantAxisKind Axis;
}

internal struct QuadrantLabelData {
    public SourceSpan Text;
    public byte Index;
}

internal struct QuadrantPointData {
    public SourceSpan Name;
    public SourceSpan Class;
    public SourceSpan XText;
    public SourceSpan YText;
    public double X;
    public double Y;
}

// ----- public handles -----

/// <summary><c>quadrantChart</c>. Children: statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct QuadrantDiagram : ISyntaxNode<QuadrantDiagram> {
    internal QuadrantDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<QuadrantDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    static bool ISyntaxNode<QuadrantDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.QuadrantDiagram;
    static QuadrantDiagram ISyntaxNode<QuadrantDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>x-axis low [--> high]</c> or <c>y-axis …</c>. The last one per axis wins; spans are empty when absent.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct QuadrantAxis : ISyntaxNode<QuadrantAxis> {
    internal QuadrantAxis(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref QuadrantAxisData Data => ref Node.Data<QuadrantAxisData>();
    /// <summary>Which axis this statement labels.</summary>
    public QuadrantAxisKind Axis => Data.Axis;
    /// <summary>Where <see cref="Low"/> is written in the source.</summary>
    public SourceSpan LowSpan => Data.Low;
    /// <summary>The text of <see cref="LowSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Low => Node.Document.Text(LowSpan);
    /// <summary>Where <see cref="Arrow"/> is written in the source.</summary>
    public SourceSpan ArrowSpan => Data.Arrow;
    /// <summary>The text of <see cref="ArrowSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Arrow => Node.Document.Text(ArrowSpan);
    /// <summary>Where <see cref="High"/> is written in the source.</summary>
    public SourceSpan HighSpan => Data.High;
    /// <summary>The text of <see cref="HighSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> High => Node.Document.Text(HighSpan);
    /// <summary>True when the high was written.</summary>
    public bool HasHigh => !Data.Arrow.IsEmpty;

    static bool ISyntaxNode<QuadrantAxis>.Accepts(SyntaxKind kind) => kind == SyntaxKind.QuadrantAxis;
    static QuadrantAxis ISyntaxNode<QuadrantAxis>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>quadrant-N text</c> with N from 1 (top right) to 4 (bottom right), counter-clockwise.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct QuadrantLabel : ISyntaxNode<QuadrantLabel> {
    internal QuadrantLabel(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The quadrant number, 1 to 4.</summary>
    public int Index => Node.Data<QuadrantLabelData>().Index;
    /// <summary>Where <see cref="Text"/> is written in the source.</summary>
    public SourceSpan TextSpan => Node.Data<QuadrantLabelData>().Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(TextSpan);

    static bool ISyntaxNode<QuadrantLabel>.Accepts(SyntaxKind kind) => kind == SyntaxKind.QuadrantLabel;
    static QuadrantLabel ISyntaxNode<QuadrantLabel>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>name[:::class]: [x, y] [key: value, …]</c> with x and y from 0 to 1. Children: a <see cref="StyleClassReference"/> for the class, then one <see cref="StyleDeclaration"/> per inline
/// style.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct QuadrantPoint : ISyntaxNode<QuadrantPoint> {
    internal QuadrantPoint(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref QuadrantPointData Data => ref Node.Data<QuadrantPointData>();
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>The class after <c>:::</c>; empty when absent.</summary>
    public SourceSpan ClassSpan => Data.Class;
    /// <summary>The text of <see cref="ClassSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Class => Node.Document.Text(ClassSpan);
    /// <summary>True when the class was written.</summary>
    public bool HasClass => !ClassSpan.IsEmpty;
    /// <summary>Where <see cref="X"/> is written in the source.</summary>
    public SourceSpan XSpan => Data.XText;
    /// <summary>Where <see cref="Y"/> is written in the source.</summary>
    public SourceSpan YSpan => Data.YText;
    /// <summary>The value written at <see cref="XSpan"/>.</summary>
    public double X => Data.X;
    /// <summary>The value written at <see cref="YSpan"/>.</summary>
    public double Y => Data.Y;

    static bool ISyntaxNode<QuadrantPoint>.Accepts(SyntaxKind kind) => kind == SyntaxKind.QuadrantPoint;
    static QuadrantPoint ISyntaxNode<QuadrantPoint>.Create(SyntaxNode node) => new(node);
}
