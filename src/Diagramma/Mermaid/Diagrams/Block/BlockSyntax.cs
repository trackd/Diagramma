using Diagramma.Mermaid.Diagrams.Flowchart;
using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Block;

/// <summary>The delimiters around a <see cref="BlockNode"/>'s label.</summary>
public enum BlockShape : byte {
    /// <summary><c>[label]</c>.</summary>
    Rectangle,
    /// <summary><c>(label)</c>.</summary>
    Rounded,
    /// <summary><c>{label}</c>.</summary>
    Diamond,
    /// <summary><c>{{label}}</c>.</summary>
    Hexagon,
    /// <summary><c>[/label/]</c>.</summary>
    LeanRight,
    /// <summary><c>[\label\]</c>.</summary>
    LeanLeft,
    /// <summary><c>[/label\]</c>.</summary>
    Trapezoid,
    /// <summary><c>[\label/]</c>.</summary>
    TrapezoidAlternate,
    /// <summary><c>[[label]]</c>.</summary>
    Subroutine,
    /// <summary><c>[(label)]</c>.</summary>
    Cylinder,
    /// <summary><c>(((label)))</c>.</summary>
    DoubleCircle,
    /// <summary><c>((label))</c>.</summary>
    Circle,
    /// <summary><c>([label])</c>.</summary>
    Stadium,
    /// <summary><c>&gt;label]</c>.</summary>
    Asymmetric,
}

/// <summary>The directions of a block arrow, <c>id&lt;["label"]&gt;(right)</c>.</summary>
public enum BlockArrowDirection : byte {
    /// <summary>Up.</summary>
    Up,
    /// <summary>Down.</summary>
    Down,
    /// <summary>Left.</summary>
    Left,
    /// <summary>Right.</summary>
    Right,
    /// <summary>Up down.</summary>
    UpDown,
    /// <summary>Left right.</summary>
    LeftRight,
    /// <summary>Up and left.</summary>
    UpLeft,
    /// <summary>Up and right.</summary>
    UpRight,
    /// <summary>Down and left.</summary>
    DownLeft,
    /// <summary>Down and right.</summary>
    DownRight,
    /// <summary>Up, down and left.</summary>
    UpDownLeft,
    /// <summary>Up, down and right.</summary>
    UpDownRight,
    /// <summary>Up, left and right.</summary>
    UpLeftRight,
    /// <summary>Down, left and right.</summary>
    DownLeftRight,
    /// <summary>All four directions.</summary>
    All,
}

// Keep the public enum's existing values while combining finite direction tokens.
internal static class BlockArrows {
    internal static BlockArrowDirection? FromMask(int mask) => mask switch {
        1 => BlockArrowDirection.Up,
        2 => BlockArrowDirection.Down,
        3 => BlockArrowDirection.UpDown,
        4 => BlockArrowDirection.Left,
        5 => BlockArrowDirection.UpLeft,
        6 => BlockArrowDirection.DownLeft,
        7 => BlockArrowDirection.UpDownLeft,
        8 => BlockArrowDirection.Right,
        9 => BlockArrowDirection.UpRight,
        10 => BlockArrowDirection.DownRight,
        11 => BlockArrowDirection.UpDownRight,
        12 => BlockArrowDirection.LeftRight,
        13 => BlockArrowDirection.UpLeftRight,
        14 => BlockArrowDirection.DownLeftRight,
        15 => BlockArrowDirection.All,
        _ => null,
    };

    internal static int Mask(BlockArrowDirection? direction) => direction switch {
        BlockArrowDirection.Up => 1,
        BlockArrowDirection.Down => 2,
        BlockArrowDirection.UpDown => 3,
        BlockArrowDirection.Left => 4,
        BlockArrowDirection.UpLeft => 5,
        BlockArrowDirection.DownLeft => 6,
        BlockArrowDirection.UpDownLeft => 7,
        BlockArrowDirection.Right => 8,
        BlockArrowDirection.UpRight => 9,
        BlockArrowDirection.DownRight => 10,
        BlockArrowDirection.UpDownRight => 11,
        BlockArrowDirection.LeftRight => 12,
        BlockArrowDirection.UpLeftRight => 13,
        BlockArrowDirection.DownLeftRight => 14,
        BlockArrowDirection.All => 15,
        _ => 0,
    };

    internal static bool IsMixed(BlockArrowDirection? direction) => direction >= BlockArrowDirection.UpLeft;
}

// ----- side-table rows (internal storage) -----

internal struct BlockDiagramData {
    public SourceSpan Keyword;
}

internal struct BlockColumnsData {
    public SourceSpan Value;
    public int Count;
}

internal struct BlockCompositeData {
    /// <summary>Empty for an anonymous <c>block</c>.</summary>
    public SourceSpan Id;
    public SourceSpan ColumnsValue;
    /// <summary>The 1-based column of the span's start.</summary>
    public int Columns;
    public bool IsClosed;
    /// <summary>The header's label, as <see cref="BlockNodeData.Label"/>; empty when not written.</summary>
    public SourceSpan Label;
    public BlockShape? Shape;
}

internal struct BlockNodeData {
    public SourceSpan Id;
    /// <summary>Inside the delimiters; quotes kept (lowering decodes).</summary>
    public SourceSpan Label;
    public SourceSpan ArrowLabel;
    public SourceSpan ArrowDirections;
    public SourceSpan ColumnsValue;
    /// <summary>The 1-based column of the span's start.</summary>
    public int Columns;
    /// <summary>The shape the delimiters around the label give; null without them, where the node keeps its earlier label and shape.</summary>
    public BlockShape? Shape;
    /// <summary>The direction of a block arrow, null for other shapes.</summary>
    public BlockArrowDirection? Arrow;
}

internal struct BlockSpaceData {
    public SourceSpan ColumnsValue;
    /// <summary>The 1-based column of the span's start.</summary>
    public int Columns;
}

internal struct BlockEdgeData {
    public SourceSpan From;
    public SourceSpan To;
    /// <summary>Between <c>--</c> and <c>--&gt;</c>, or between the pipes of <c>--&gt;|label|</c>.</summary>
    public SourceSpan Label;
    public bool IsPiped;
    public FlowchartEdgeStroke Line;
    public FlowchartArrowHead FromEnd;
    public FlowchartArrowHead ToEnd;
}

internal struct BlockPropertyData {
    public SourceSpan Key;
    public SourceSpan Value;
}

// ----- public handles -----

/// <summary><c>block-beta</c> or <c>block</c>. Children: top-level statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct BlockDiagram : ISyntaxNode<BlockDiagram> {
    internal BlockDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<BlockDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The composite block, or the first mention of the node, with this id.</summary>
    public bool TryFindBlock(ReadOnlySpan<char> id, out SyntaxNode block) {
        int row = Node.Document.FindId(id);
        block = row < 0 ? default : new SyntaxNode(Node.Document, row);
        return row >= 0;
    }

    static bool ISyntaxNode<BlockDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.BlockDiagram;
    static BlockDiagram ISyntaxNode<BlockDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>columns n</c>: the column count of the enclosing block.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct BlockColumns : ISyntaxNode<BlockColumns> {
    internal BlockColumns(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Node.Data<BlockColumnsData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>The column count; 0 for <c>columns auto</c>.</summary>
    public int Count => Node.Data<BlockColumnsData>().Count;

    static bool ISyntaxNode<BlockColumns>.Accepts(SyntaxKind kind) => kind == SyntaxKind.BlockColumns;
    static BlockColumns ISyntaxNode<BlockColumns>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>block:id:span</c> … <c>end</c>, or an anonymous <c>block</c>. Children: the statements inside; the span runs to <c>end</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct BlockComposite : ISyntaxNode<BlockComposite> {
    internal BlockComposite(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref BlockCompositeData Data => ref Node.Data<BlockCompositeData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>The written <c>:n</c> after the id; empty when not written.</summary>
    public SourceSpan ColumnsSpan => Data.ColumnsValue;
    /// <summary>True when the columns was written.</summary>
    public bool HasColumns => !ColumnsSpan.IsEmpty;
    /// <summary>How many columns of its parent it spans (1 when not written).</summary>
    public int Columns => Data.Columns;
    /// <summary>True when it is closed.</summary>
    public bool IsClosed => Data.IsClosed;
    /// <summary>The title, without quotes or markdown backticks; empty when none was written.</summary>
    public SourceSpan LabelSpan => TextForms.Inner(Node.Document, Data.Label, TextForm.Quoted | TextForm.Markdown);
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>How the title was delimited.</summary>
    public TextForm LabelForm => TextForms.Of(Node.Document, Data.Label, TextForm.Quoted | TextForm.Markdown);

    static bool ISyntaxNode<BlockComposite>.Accepts(SyntaxKind kind) => kind == SyntaxKind.BlockComposite;
    static BlockComposite ISyntaxNode<BlockComposite>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// A node, unique by id: the row of its first mention, which places it in the enclosing block. <see cref="BlockMention"/>
/// views the same row with what that mention wrote; later mentions are <see cref="SyntaxKind.BlockMention"/> rows that update
/// its label, shape and span.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct BlockNode : ISyntaxNode<BlockNode> {
    internal BlockNode(SyntaxNode node) => Node = node;

    /// <summary>The underlying row.</summary>
    public SyntaxNode Node { get; }
    /// <summary>The id as first written.</summary>
    public SourceSpan IdSpan => Node.Data<BlockNodeData>().Id;
    /// <summary>The text of <see cref="IdSpan"/>.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>The first mention, with the label, shape and span written there.</summary>
    public BlockMention FirstMention => new(Node);

    static bool ISyntaxNode<BlockNode>.Accepts(SyntaxKind kind) => kind == SyntaxKind.BlockNode;
    static BlockNode ISyntaxNode<BlockNode>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// One mention of a node: <c>id</c>, then optional <c>@{ … }</c> attributes, a shaped label, <c>:::class</c>es, a block arrow
/// <c>&lt;["label"]&gt;(dir)</c> and a <c>:span</c>. Matches the first mention (a <see cref="BlockNode"/> row) and every later one,
/// in source order. Children: its <see cref="BlockProperty"/>s and <see cref="StyleClassReference"/>s.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct BlockMention : ISyntaxNode<BlockMention> {
    internal BlockMention(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref BlockNodeData Data => ref Node.Data<BlockNodeData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>The shape the delimiters around the label give; null without them, where the node keeps its earlier label and shape.</summary>
    public BlockShape? Shape => Data.Shape;
    /// <summary>The label inside the shape delimiters, without quotes or markdown backticks; empty when <see cref="Shape"/> is null.</summary>
    public SourceSpan LabelSpan => TextForms.Inner(Node.Document, Data.Label, TextForm.Quoted | TextForm.Markdown);
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>How the label was delimited.</summary>
    public TextForm LabelForm => TextForms.Of(Node.Document, Data.Label, TextForm.Quoted | TextForm.Markdown);
    /// <summary>True when the label was written.</summary>
    public bool HasLabel => Data.Shape is not null;
    /// <summary>The direction of a block arrow, null for other shapes.</summary>
    public BlockArrowDirection? Arrow => Data.Arrow;
    /// <summary>The authored arrow direction list, without its parentheses.</summary>
    public SourceSpan ArrowDirectionsSpan => Data.ArrowDirections;
    /// <summary>The text of <see cref="ArrowDirectionsSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> ArrowDirections => Node.Document.Text(ArrowDirectionsSpan);
    /// <summary>Where <see cref="ArrowLabel"/> is written in the source.</summary>
    public SourceSpan ArrowLabelSpan => Data.ArrowLabel;
    /// <summary>The text of <see cref="ArrowLabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> ArrowLabel => Node.Document.Text(ArrowLabelSpan);
    /// <summary>The written <c>:n</c>; empty when not written.</summary>
    public SourceSpan ColumnsSpan => Data.ColumnsValue;
    /// <summary>True when the columns was written.</summary>
    public bool HasColumns => !ColumnsSpan.IsEmpty;
    /// <summary>How many columns of its block it spans (1 when not written).</summary>
    public int Columns => Data.Columns;

    /// <summary>The node this mention names; false when the id names a composite block instead.</summary>
    public bool TryGetTarget(out BlockNode target) {
        int row = Node.Document.FindId(Id);
        bool found = row >= 0 && Node.Document.Row(row).Kind == SyntaxKind.BlockNode;
        target = found ? new BlockNode(new SyntaxNode(Node.Document, row)) : default;
        return found;
    }
    /// <summary>True for the mention that placed the node.</summary>
    public bool IsFirst => Node.Kind == SyntaxKind.BlockNode;

    static bool ISyntaxNode<BlockMention>.Accepts(SyntaxKind kind) => kind is SyntaxKind.BlockNode or SyntaxKind.BlockMention;
    static BlockMention ISyntaxNode<BlockMention>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>space</c> or <c>space:n</c>: an empty cell.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct BlockSpace : ISyntaxNode<BlockSpace> {
    internal BlockSpace(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The written <c>:n</c>; empty when not written.</summary>
    public SourceSpan ColumnsSpan => Node.Data<BlockSpaceData>().ColumnsValue;
    /// <summary>True when the columns was written.</summary>
    public bool HasColumns => !ColumnsSpan.IsEmpty;
    /// <summary>How many columns the empty cell spans (1 when not written).</summary>
    public int Columns => Node.Data<BlockSpaceData>().Columns;

    static bool ISyntaxNode<BlockSpace>.Accepts(SyntaxKind kind) => kind == SyntaxKind.BlockSpace;
    static BlockSpace ISyntaxNode<BlockSpace>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>from --&gt; to</c>, <c>from -- "label" --&gt; to</c> or <c>from --&gt;|label| to</c>, with any of the lines of
/// <see cref="FlowchartEdgeStroke"/> and ends of <see cref="FlowchartArrowHead"/>. The target's own mention follows it.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct BlockEdge : ISyntaxNode<BlockEdge> {
    internal BlockEdge(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref BlockEdgeData Data => ref Node.Data<BlockEdgeData>();
    /// <summary>Where <see cref="From"/> is written in the source.</summary>
    public SourceSpan FromSpan => Data.From;
    /// <summary>The text of <see cref="FromSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> From => Node.Document.Text(Data.From);
    /// <summary>Where <see cref="To"/> is written in the source.</summary>
    public SourceSpan ToSpan => Data.To;
    /// <summary>The text of <see cref="ToSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> To => Node.Document.Text(Data.To);
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>True when the link has a label that is not empty.</summary>
    public bool HasLabel => !Data.Label.IsEmpty;
    /// <summary>True when it is piped.</summary>
    public bool IsPiped => Data.IsPiped;
    /// <summary>How the line is drawn.</summary>
    public FlowchartEdgeStroke Line => Data.Line;
    /// <summary>What is at the source's end.</summary>
    public FlowchartArrowHead FromEnd => Data.FromEnd;
    /// <summary>What is at the target's end.</summary>
    public FlowchartArrowHead ToEnd => Data.ToEnd;

    static bool ISyntaxNode<BlockEdge>.Accepts(SyntaxKind kind) => kind == SyntaxKind.BlockEdge;
    static BlockEdge ISyntaxNode<BlockEdge>.Create(SyntaxNode node) => new(node);
}

/// <summary>One <c>key: value</c> of a node's <c>@{ … }</c>; <c>shape</c> and <c>label</c> are rendered.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct BlockProperty : ISyntaxNode<BlockProperty> {
    internal BlockProperty(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Key"/> is written in the source.</summary>
    public SourceSpan KeySpan => Node.Data<BlockPropertyData>().Key;
    /// <summary>The text of <see cref="KeySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Key => Node.Document.Text(KeySpan);
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Node.Data<BlockPropertyData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);

    static bool ISyntaxNode<BlockProperty>.Accepts(SyntaxKind kind) => kind == SyntaxKind.BlockProperty;
    static BlockProperty ISyntaxNode<BlockProperty>.Create(SyntaxNode node) => new(node);
}
