using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Pie;

// ----- side-table rows (internal storage) -----

internal struct PieDiagramData {
    public SourceSpan Keyword;
    public SourceSpan ShowData;
}

internal struct PieSliceData {
    /// <summary>Between the quotes.</summary>
    public SourceSpan Label;
    public SourceSpan Value;
    public double Number;
}

// ----- public handles -----

/// <summary><c>pie [showData] [title text]</c>. Children: titles (including one on the header line) and slices in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct PieDiagram : ISyntaxNode<PieDiagram> {
    internal PieDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<PieDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>The <c>showData</c> keyword; empty when absent.</summary>
    public SourceSpan ShowDataSpan => Node.Data<PieDiagramData>().ShowData;
    /// <summary>The value written at <see cref="ShowDataSpan"/>.</summary>
    public bool HasShowData => !ShowDataSpan.IsEmpty;

    static bool ISyntaxNode<PieDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.PieDiagram;
    static PieDiagram ISyntaxNode<PieDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>"label" : value</c>, with a nonnegative value. Numeric overflow is retained with a warning and omitted from rendering.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct PieSlice : ISyntaxNode<PieSlice> {
    internal PieSlice(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref PieSliceData Data => ref Node.Data<PieSliceData>();
    /// <summary>The label between the quotes.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>The label with string escapes decoded; Mermaid entities remain for display-time decoding.</summary>
    public string GetLabelText() => PieLabels.Decode(Label);
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The value written at <see cref="ValueSpan"/>; positive infinity when the source number overflows <see cref="double"/>.</summary>
    public double Value => Data.Number;

    static bool ISyntaxNode<PieSlice>.Accepts(SyntaxKind kind) => kind == SyntaxKind.PieSlice;
    static PieSlice ISyntaxNode<PieSlice>.Create(SyntaxNode node) => new(node);
}

internal static class PieLabels {
    internal static string Decode(ReadOnlySpan<char> label) {
        if (!label.Contains('\\'))
            return label.ToString();
        var text = new StringBuilder(label.Length);
        for (int i = 0; i < label.Length; i++) {
            char character = label[i];
            if (character == '\\' && i + 1 < label.Length)
                character = label[++i] switch { 'n' => '\n', 'r' => '\r', 't' => '\t', 'b' => '\b', 'f' => '\f', 'v' => '\v', '0' => '\0', _ => label[i] };
            text.Append(character);
        }
        return text.ToString();
    }
}
