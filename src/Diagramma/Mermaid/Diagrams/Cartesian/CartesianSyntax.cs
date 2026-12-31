using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Cartesian;

/// <summary>Which axis an axis statement sets.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum CartesianAxisKind : byte {

    /// <summary>X.</summary>
    X,

    /// <summary>Y.</summary>
    Y,

}

/// <summary>What an axis statement gives after its optional title.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum CartesianAxisForm : byte {
    /// <summary>Title only.</summary>
    TitleOnly,
    /// <summary>Categories.</summary>
    Categories,
    /// <summary>Range.</summary>
    Range,
}

/// <summary>How a series is drawn.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum CartesianSeriesKind : byte {

    /// <summary>Bar.</summary>
    Bar,

    /// <summary>Line.</summary>
    Line,

}

// ----- side-table rows (internal storage) -----

internal struct CartesianDiagramData {
    public SourceSpan Keyword;
    public SourceSpan Orientation;
}

internal struct CartesianAxisData {
    /// <summary>Inside the quotes, or the bare first word.</summary>
    public SourceSpan Title;
    public SourceSpan Minimum;
    public SourceSpan Maximum;
    public double MinimumValue;
    public double MaximumValue;
    /// <summary>Which axis this statement sets.</summary>
    public CartesianAxisKind Axis;
    /// <summary>What the axis statement holds: a title only, categories or a numeric range.</summary>
    public CartesianAxisForm Form;
    public bool HasTitle;
}

internal struct CartesianSeriesData {
    public SourceSpan Name;
    public CartesianSeriesKind Kind;
    public bool HasName;
}

internal struct CartesianValueData {
    public double Number;
}

// ----- public handles -----

/// <summary><c>xychart[-beta] [horizontal]</c>. Children: statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct CartesianDiagram : ISyntaxNode<CartesianDiagram> {
    internal CartesianDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<CartesianDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>The <c>horizontal</c> or <c>vertical</c> keyword; empty when orientation is unspecified.</summary>
    public SourceSpan OrientationSpan => Node.Data<CartesianDiagramData>().Orientation;
    /// <summary>The text of <see cref="OrientationSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Orientation => Node.Document.Text(OrientationSpan);
    /// <summary>True when it is horizontal.</summary>
    public bool IsHorizontal => Orientation.SequenceEqual("horizontal");

    static bool ISyntaxNode<CartesianDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.CartesianDiagram;
    static CartesianDiagram ISyntaxNode<CartesianDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>x-axis [title] [a, b, …]</c>, <c>x-axis [title] min --> max</c> or <c>y-axis [title] [min --> max]</c>. A later statement
/// for the same axis changes only what it gives. Categories are <see cref="CartesianCategory"/> children.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct CartesianAxis : ISyntaxNode<CartesianAxis> {
    internal CartesianAxis(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref CartesianAxisData Data => ref Node.Data<CartesianAxisData>();
    /// <summary>Which axis this statement sets.</summary>
    public CartesianAxisKind Axis => Data.Axis;
    /// <summary>What the axis statement holds: a title only, categories or a numeric range.</summary>
    public CartesianAxisForm Form => Data.Form;
    /// <summary>True when the title was written.</summary>
    public bool HasTitle => Data.HasTitle;
    /// <summary>Where <see cref="Title"/> is written in the source.</summary>
    public SourceSpan TitleSpan => Data.Title;
    /// <summary>The text of <see cref="TitleSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Title => Node.Document.Text(TitleSpan);
    /// <summary>Where <see cref="Minimum"/> is written in the source.</summary>
    public SourceSpan MinimumSpan => Data.Minimum;
    /// <summary>Where <see cref="Maximum"/> is written in the source.</summary>
    public SourceSpan MaximumSpan => Data.Maximum;
    /// <summary>The value written at <see cref="MinimumSpan"/>.</summary>
    public double Minimum => Data.MinimumValue;
    /// <summary>The value written at <see cref="MaximumSpan"/>.</summary>
    public double Maximum => Data.MaximumValue;

    static bool ISyntaxNode<CartesianAxis>.Accepts(SyntaxKind kind) => kind == SyntaxKind.CartesianAxis;
    static CartesianAxis ISyntaxNode<CartesianAxis>.Create(SyntaxNode node) => new(node);
}

/// <summary>One x-axis category; its row span is the trimmed text between commas, quotes included.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct CartesianCategory : ISyntaxNode<CartesianCategory> {
    internal CartesianCategory(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The category text, without quotes.</summary>
    public SourceSpan TextSpan => TextForms.Inner(Node.Document, Node.Span, TextForm.Quoted);
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(TextSpan);
    /// <summary>How the text was delimited.</summary>
    public TextForm TextForm => TextForms.Of(Node.Document, Node.Span, TextForm.Quoted);

    static bool ISyntaxNode<CartesianCategory>.Accepts(SyntaxKind kind) => kind == SyntaxKind.CartesianCategory;
    static CartesianCategory ISyntaxNode<CartesianCategory>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>bar [name] [v, …]</c> or <c>line [name] [v, …]</c>. Children: one <see cref="CartesianValue"/> per value.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct CartesianSeries : ISyntaxNode<CartesianSeries> {
    internal CartesianSeries(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>One value per data point, in source order.</summary>
    public SyntaxChildren<CartesianValue> Values => Node.Children<CartesianValue>();
    private ref CartesianSeriesData Data => ref Node.Data<CartesianSeriesData>();
    /// <summary>Which <see cref="CartesianSeriesKind"/> this is.</summary>
    public CartesianSeriesKind Kind => Data.Kind;
    /// <summary>True when the name was written.</summary>
    public bool HasName => Data.HasName;
    /// <summary>The name before <c>[</c>, without quotes.</summary>
    public SourceSpan NameSpan => TextForms.Inner(Node.Document, Data.Name, TextForm.Quoted);
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>How the name was delimited.</summary>
    public TextForm NameForm => TextForms.Of(Node.Document, Data.Name, TextForm.Quoted);

    static bool ISyntaxNode<CartesianSeries>.Accepts(SyntaxKind kind) => kind == SyntaxKind.CartesianSeries;
    static CartesianSeries ISyntaxNode<CartesianSeries>.Create(SyntaxNode node) => new(node);
}

/// <summary>One finite value of a series.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct CartesianValue : ISyntaxNode<CartesianValue> {
    internal CartesianValue(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The parsed value.</summary>
    public double Value => Node.Data<CartesianValueData>().Number;
    /// <summary>The numeric token, excluding any following point label.</summary>
    public SourceSpan ValueSpan => TryGetLabel(out CartesianValueLabel label)
        ? SourceLines.Trim(Node.Document.SourceText, Node.Span.Start, label.Node.Span.Start)
        : Node.Span;

    /// <summary>Finds the optional authored point label without copying its source.</summary>
    public bool TryGetLabel(out CartesianValueLabel label) {
        foreach (SyntaxNode child in Node.Children()) {
            if (child.Kind == SyntaxKind.CartesianValueLabel) {
                label = new(child);
                return true;
            }
        }
        label = default;
        return false;
    }

    static bool ISyntaxNode<CartesianValue>.Accepts(SyntaxKind kind) => kind == SyntaxKind.CartesianValue;
    static CartesianValue ISyntaxNode<CartesianValue>.Create(SyntaxNode node) => new(node);
}

/// <summary>A quoted caption attached to one plotted value.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct CartesianValueLabel : ISyntaxNode<CartesianValueLabel> {
    internal CartesianValueLabel(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The caption inside the authored quotes.</summary>
    public SourceSpan TextSpan => TextForms.Inner(Node.Document, Node.Span, TextForm.Quoted);
    /// <summary>The undecoded caption text.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(TextSpan);
    static bool ISyntaxNode<CartesianValueLabel>.Accepts(SyntaxKind kind) => kind == SyntaxKind.CartesianValueLabel;
    static CartesianValueLabel ISyntaxNode<CartesianValueLabel>.Create(SyntaxNode node) => new(node);
}
