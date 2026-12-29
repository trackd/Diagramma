using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Radar;

/// <summary>Which option a radar option statement sets.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum RadarOptionKind : byte {

    /// <summary>Min.</summary>
    Min,

    /// <summary>Max.</summary>
    Max,

    /// <summary>Ticks.</summary>
    Ticks,

    /// <summary>Graticule.</summary>
    Graticule,

    /// <summary>Show legend.</summary>
    ShowLegend,

}

/// <summary>The shape of the radar grid.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum RadarGraticule : byte {

    /// <summary>Circle.</summary>
    Circle,

    /// <summary>Polygon.</summary>
    Polygon,

}

// ----- side-table rows (internal storage) -----

internal struct RadarDiagramData {
    public SourceSpan Keyword;
}

/// <summary>An axis or curve name: <c>id</c> or <c>id["label"]</c>.</summary>
internal struct RadarIdentityData {
    public SourceSpan Id;
    /// <summary>Between <c>["</c> and <c>"]</c>; empty when there is no label.</summary>
    public SourceSpan Label;
    public bool HasLabel;
}

internal struct RadarValueData {
    public SourceSpan Key;
    public SourceSpan Value;
    public double Number;
    public bool Keyed;
}

internal struct RadarOptionData {
    public SourceSpan Value;
    public double Number;
    public RadarOptionKind Kind;
}

// ----- public handles -----

/// <summary><c>radar-beta</c>. Children: statements in source order (each axis and curve of a list is its own row).</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RadarDiagram : ISyntaxNode<RadarDiagram> {
    internal RadarDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<RadarDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The axis declared with this id.</summary>
    public bool TryFindAxis(ReadOnlySpan<char> id, out RadarAxis axis) {
        int row = Node.Document.FindId(id);
        axis = row < 0 ? default : new RadarAxis(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }

    static bool ISyntaxNode<RadarDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RadarDiagram;
    static RadarDiagram ISyntaxNode<RadarDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>One axis of an <c>axis a, b["Label"], …</c> statement; ids are unique.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RadarAxis : ISyntaxNode<RadarAxis> {
    internal RadarAxis(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref RadarIdentityData Data => ref Node.Data<RadarIdentityData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>True when the label was written.</summary>
    public bool HasLabel => Data.HasLabel;
    /// <summary>The label inside <c>["…"]</c>, or the id.</summary>
    public SourceSpan LabelSpan => Data.HasLabel ? Data.Label : Data.Id;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);

    static bool ISyntaxNode<RadarAxis>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RadarAxis;
    static RadarAxis ISyntaxNode<RadarAxis>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// One curve of a <c>curve id["Label"]{…}, …</c> statement; ids are unique. Children: one <see cref="RadarValue"/> per value,
/// either all positional or all keyed by axis id.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RadarCurve : ISyntaxNode<RadarCurve> {
    internal RadarCurve(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>One value per axis entry, in source order.</summary>
    public SyntaxChildren<RadarValue> Values => Node.Children<RadarValue>();
    private ref RadarIdentityData Data => ref Node.Data<RadarIdentityData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>True when the label was written.</summary>
    public bool HasLabel => Data.HasLabel;
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Data.HasLabel ? Data.Label : Data.Id;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);

    static bool ISyntaxNode<RadarCurve>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RadarCurve;
    static RadarCurve ISyntaxNode<RadarCurve>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>value</c> or <c>axis: value</c> inside a curve's braces.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RadarValue : ISyntaxNode<RadarValue> {
    internal RadarValue(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref RadarValueData Data => ref Node.Data<RadarValueData>();
    /// <summary>True when it is keyed.</summary>
    public bool IsKeyed => Data.Keyed;
    /// <summary>The axis id before the colon; empty for a positional value.</summary>
    public SourceSpan KeySpan => Data.Key;
    /// <summary>The text of <see cref="KeySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Key => Node.Document.Text(KeySpan);
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The value written at <see cref="ValueSpan"/>.</summary>
    public double Value => Data.Number;

    static bool ISyntaxNode<RadarValue>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RadarValue;
    static RadarValue ISyntaxNode<RadarValue>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>min n</c>, <c>max n</c>, <c>ticks n</c> (0–32, as in Mermaid; more is clamped to 32 with a warning), <c>graticule circle|polygon</c> or <c>showLegend true|false</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RadarOption : ISyntaxNode<RadarOption> {
    internal RadarOption(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref RadarOptionData Data => ref Node.Data<RadarOptionData>();
    /// <summary>Which <see cref="RadarOptionKind"/> this is.</summary>
    public RadarOptionKind Kind => Data.Kind;
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Data.Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>The number for min, max and ticks.</summary>
    public double Number => Data.Number;
    /// <summary>The grid shape, when <c>Kind</c> is <see cref="RadarOptionKind.Graticule"/>.</summary>
    public RadarGraticule Graticule => Node.Document.Text(Data.Value) is "polygon" ? RadarGraticule.Polygon : RadarGraticule.Circle;
    /// <summary>Whether to show the legend, when <c>Kind</c> is <see cref="RadarOptionKind.ShowLegend"/>.</summary>
    public bool IsLegendShown => Node.Document.Text(Data.Value) is "true";

    static bool ISyntaxNode<RadarOption>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RadarOption;
    static RadarOption ISyntaxNode<RadarOption>.Create(SyntaxNode node) => new(node);
}
