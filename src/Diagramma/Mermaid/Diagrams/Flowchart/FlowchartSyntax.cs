using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Flowchart;


/// <summary>Node shapes as written in source (bracket forms and <c>@{ shape: … }</c> names).</summary>
public enum FlowchartNodeShape : ushort {
    /// <summary>Rectangle.</summary>
    Rectangle,
    /// <summary>Rounded.</summary>
    Rounded,
    /// <summary>Stadium.</summary>
    Stadium,
    /// <summary>Subroutine.</summary>
    Subroutine,
    /// <summary>Cylinder.</summary>
    Cylinder,
    /// <summary>Circle.</summary>
    Circle,
    /// <summary>Double circle.</summary>
    DoubleCircle,
    /// <summary>Rhombus.</summary>
    Rhombus,
    /// <summary>Hexagon.</summary>
    Hexagon,
    /// <summary>Lean right.</summary>
    LeanRight,
    /// <summary>Lean left.</summary>
    LeanLeft,
    /// <summary>Trapezoid.</summary>
    Trapezoid,
    /// <summary>Trapezoid alternate.</summary>
    TrapezoidAlternate,
    /// <summary>A rectangle with a notch on its left, <c>&gt;text]</c>.</summary>
    Asymmetric,
    /// <summary>Text without a border (<c>shape: text</c>).</summary>
    Text,
    /// <summary>A start state's dot (<c>shape: sm-circ</c>).</summary>
    Start,
    /// <summary>A stop state's ringed dot (<c>shape: fr-circ</c>).</summary>
    Stop,
    /// <summary>A fork or join bar (<c>shape: fork</c>).</summary>
    Fork,
    /// <summary>An ellipse (<c>(-text-)</c>).</summary>
    Ellipse,
    /// <summary>A document with a wavy bottom (<c>shape: doc</c>).</summary>
    Document,
    /// <summary>An upward-pointing triangle (<c>shape: tri</c>).</summary>
    Triangle,
    /// <summary>A downward-pointing triangle (<c>shape: flip-tri</c>).</summary>
    InvertedTriangle,
    /// <summary>A rectangle with a semicircular right end (<c>shape: delay</c>).</summary>
    Delay,
    /// <summary>A cloud (<c>shape: cloud</c>).</summary>
    Cloud,
    /// <summary>A starburst (<c>shape: bang</c>).</summary>
    Bang,
    /// <summary>An hourglass (<c>shape: hourglass</c>, <c>collate</c>).</summary>
    Hourglass,
    /// <summary>A lightning bolt (<c>shape: bolt</c>, <c>com-link</c>, <c>lightning-bolt</c>).</summary>
    Bolt,
    /// <summary>A circle with a cross (<c>shape: cross-circ</c>, <c>summary</c>).</summary>
    CrossedCircle,
    /// <summary>A small hollow circle (<c>shape: sm-circ</c>, <c>start</c>).</summary>
    SmallCircle,
    /// <summary>A state choice diamond (<c>shape: choice</c>).</summary>
    Choice,
    /// <summary>An anchor point (<c>shape: anchor</c>).</summary>
    Anchor,
    /// <summary>A data store, open on its sides (<c>shape: datastore</c>, <c>data-store</c>).</summary>
    Datastore,
    /// <summary>A card with a cut corner (<c>shape: notch-rect</c>, <c>card</c>).</summary>
    NotchedRectangle,
    /// <summary>A loop limit (<c>shape: notch-pent</c>, <c>loop-limit</c>).</summary>
    NotchedPentagon,
    /// <summary>A rectangle with a line along its left (<c>shape: lin-rect</c>, <c>shaded-process</c>).</summary>
    LinedRectangle,
    /// <summary>A rectangle divided near its top (<c>shape: div-rect</c>, <c>divided-process</c>).</summary>
    DividedRectangle,
    /// <summary>Internal storage, a rectangle with two inner lines (<c>shape: win-pane</c>).</summary>
    WindowPane,
    /// <summary>A rectangle with a folded corner tag (<c>shape: tag-rect</c>, <c>tagged-process</c>).</summary>
    TaggedRectangle,
    /// <summary>Manual input, a rectangle with a sloped top (<c>shape: sl-rect</c>, <c>manual-input</c>).</summary>
    SlopedRectangle,
    /// <summary>A folder (<c>shape: folder</c>, <c>directory</c>).</summary>
    Folder,
    /// <summary>A document with a folded corner tag (<c>shape: tag-doc</c>).</summary>
    TaggedDocument,
    /// <summary>A document with a line along its left (<c>shape: lin-doc</c>).</summary>
    LinedDocument,
    /// <summary>A cylinder on its side, direct access storage (<c>shape: h-cyl</c>, <c>das</c>).</summary>
    HorizontalCylinder,
    /// <summary>A disk, a cylinder with an extra line (<c>shape: lin-cyl</c>, <c>disk</c>).</summary>
    LinedCylinder,
    /// <summary>A comment with a brace on its left (<c>shape: brace</c>, <c>brace-l</c>, <c>comment</c>).</summary>
    Brace,
    /// <summary>A comment with a brace on its right (<c>shape: brace-r</c>).</summary>
    BraceRight,
    /// <summary>A comment between braces (<c>shape: braces</c>).</summary>
    Braces,
    /// <summary>A display, with a pointed left and a curved right (<c>shape: curv-trap</c>, <c>display</c>).</summary>
    CurvedTrapezoid,
    /// <summary>Stored data, a bow-tie rectangle (<c>shape: bow-rect</c>, <c>stored-data</c>).</summary>
    BowRectangle,
    /// <summary>Paper tape, a waving flag (<c>shape: flag</c>, <c>paper-tape</c>).</summary>
    Flag,
    /// <summary>A bucket (<c>shape: bucket</c>).</summary>
    Bucket,
    /// <summary>Several documents (<c>shape: docs</c>, <c>st-doc</c>).</summary>
    StackedDocument,
    /// <summary>Several processes (<c>shape: st-rect</c>, <c>procs</c>).</summary>
    StackedRectangle,
    /// <summary>A console window (<c>shape: console</c>).</summary>
    Console,
    /// <summary>A browser window (<c>shape: browser</c>).</summary>
    Browser,
    /// <summary>A person (<c>shape: person</c>).</summary>
    Person,
}

/// <summary>How a link's line is drawn, here and in block diagrams: <c>--</c>, <c>-.</c>, <c>==</c> or <c>~~~</c>.</summary>
public enum FlowchartEdgeStroke : byte {

    /// <summary>Normal.</summary>
    Normal,

    /// <summary>Dotted.</summary>
    Dotted,

    /// <summary>Thick.</summary>
    Thick,

    /// <summary>Not drawn; it only places its ends.</summary>
    Invisible,

}

/// <summary>What is at an end of a link, here and in block, use case and architecture diagrams: none (<c>---</c>), an arrow (<c>--&gt;</c>), a circle (<c>--o</c>) or a cross (<c>--x</c>).</summary>
public enum FlowchartArrowHead : byte {

    /// <summary>None.</summary>
    None,

    /// <summary>Arrow.</summary>
    Arrow,

    /// <summary>Circle.</summary>
    Circle,

    /// <summary>Cross.</summary>
    Cross,

}

[Flags]
internal enum FlowchartLabelFlags : byte {
    None = 0,
    /// <summary>A label was written; otherwise the node displays its id.</summary>
    Present = 1,
    /// <summary>The label was quoted; the span excludes the quotes.</summary>
    Quoted = 2,
    SingleQuoted = 4,
    AgentflowDoubleQuoted = 8,
    MetadataMarkdown = 16,
    Metadata = 32,
    /// <summary>A quoted string with plain text behind it (<c>"a" b</c>); the span includes the quotes, which are not the label's.</summary>
    StringFirst = 64,
    /// <summary>Backticks around the text are part of it and do not make it markdown.</summary>
    Literal = 128,
}

/// <summary>
/// How an Agentflow label's text reads. The values are those of the public <c>AgentflowLabelType</c>, which
/// <c>AgentflowNode.LabelType</c> returns by value.
/// </summary>
internal enum FlowchartLabelType : byte {
    Text = 0,
    String = 1,
    Markdown = 2,
}

/// <summary>Maps the stored label flags (the span already excludes the quotes) to <see cref="TextForm"/>.</summary>
internal static class FlowchartLabels {
    /// <summary>An Agentflow label after YAML scalar decoding and non-text value conversion, preserving markup for the host.</summary>
    internal static string AgentflowNormalized(MermaidDocument document, in FlowchartNodeData data) =>
        data.AgentflowScalarLabel ?? data.AgentflowBlockLabel ?? Scalar(document.Text(
            (data.LabelForm & FlowchartLabelFlags.Present) != 0 ? Inner(document, data.Label, data.LabelForm, out _) : data.Id), data.LabelForm);

    internal static string Scalar(ReadOnlySpan<char> value, FlowchartLabelFlags flags) {
        if ((flags & (FlowchartLabelFlags.SingleQuoted | FlowchartLabelFlags.AgentflowDoubleQuoted)) != 0 &&
            AgentflowQuotedScalar.TryDecode(value, (flags & FlowchartLabelFlags.SingleQuoted) != 0, out string decoded))
            return decoded;
        if ((flags & FlowchartLabelFlags.StringFirst) != 0 && value[1..].IndexOf('"') is var close and >= 0)
            return string.Concat(value.Slice(1, close), value[(close + 2)..]);
        return value.ToString();
    }

    internal static SourceSpan Inner(MermaidDocument document, SourceSpan label, FlowchartLabelFlags flags, out TextForm form) {
        form = (flags & FlowchartLabelFlags.SingleQuoted) != 0 ? TextForm.SingleQuoted : (flags & FlowchartLabelFlags.Quoted) != 0 ? TextForm.Quoted : TextForm.Plain;
        // The parser has read which metadata labels are markdown strings, in quotes of either kind or in a block.
        return (flags & FlowchartLabelFlags.Literal) == 0
            && ((flags & FlowchartLabelFlags.Metadata) != 0 || (form == TextForm.Quoted && (flags & FlowchartLabelFlags.AgentflowDoubleQuoted) == 0))
            ? TextForms.Markdown(document, label, TextForm.Markdown, ref form) : label;
    }

    /// <summary>A node's label as written, without its quotes, or the text that YAML makes of it where the two differ.</summary>
    internal static ReadOnlySpan<char> Written(MermaidDocument document, in FlowchartNodeData data) =>
        data.AgentflowBlockLabel is { } block ? block : document.Text(Inner(document, data.Label, data.LabelForm, out _));

    /// <summary>A node's label with YAML's escapes read: a <c>\n</c> in a double-quoted metadata string is a line feed there, not a written break.</summary>
    internal static ReadOnlySpan<char> Unescaped(MermaidDocument document, in FlowchartNodeData data) =>
        data.AgentflowBlockLabel is { } block ? block : (data.LabelForm & FlowchartLabelFlags.AgentflowDoubleQuoted) == 0 ? document.Text(data.Label)
            : Scalar(document.Text(data.Label), data.LabelForm);

    internal static TextForm Form(MermaidDocument document, SourceSpan label, FlowchartLabelFlags flags) {
        Inner(document, label, flags, out TextForm form);
        return form;
    }
}

// ----- side-table rows (internal storage) -----

internal struct FlowchartDiagramData {
    public SourceSpan Keyword;
    public SourceSpan DirectionSpan;
    /// <summary>The direction the statement sets.</summary>
    public DiagramDirection Direction;
}

internal struct FlowchartNodeData {
    public SourceSpan Id;
    public string? GeneratedId;
    public List<string>? AgentflowClasses;
    // Earlier metadata belongs to the omitted reserved placeholder, not its later declaration.
    public int AgentflowReservedUntil;
    public int AgentflowAlias;
    public SourceSpan Label;
    public string? AgentflowBlockLabel;
    public string? AgentflowScalarLabel;
    public FlowchartLabelType AgentflowLabelType;
    public string? AgentflowShapeName;
    public SourceSpan AgentflowShapeSpan;
    public FlowchartLabelFlags LabelForm;
    /// <summary>The shape of the last declaration.</summary>
    public FlowchartNodeShape Shape;
    public DiagramDirection? Direction;
    /// <summary>A flowchart subgraph that listed it has closed: the node stays in that one.</summary>
    public bool Claimed;
    /// <summary>One-based index of the embedded diagram the node is, or 0.</summary>
    public int Embedded;
    /// <summary>A mention with brackets gave it a shape, which a subgraph or an embedded diagram has none of.</summary>
    public bool Bracketed;
    public bool AgentflowConnector;
    public bool AgentflowConnectorReplaced;
    public bool AgentflowGlobal;
    public bool AgentflowClaimed;
    public int AgentflowClaimedTo; // the last child row an `end` has claimed
    /// <summary>The subgraph's place, from 1, in the order of their first <c>end</c>s; 0 for one with none.</summary>
    public int CloseOrder;
    public int AgentflowPaletteOrder;
    public int AgentflowParent;
    public int AgentflowCollapseOwner;
    public SourceSpan AgentflowOpener;
    public bool AgentflowCollapsed;
    public bool AgentflowRefdoc;
    public SourceSpan AgentflowConnectorDeclaration;
}

internal struct FlowchartEdgeData {
    public string? AgentflowGeneratedId;
    public List<string>? AgentflowClasses;
    public int From;
    public int To;
    public int Chain;
    /// <summary>The ids as this link mentions them, where the nodes have only their first mention.</summary>
    public SourceSpan FromId;
    public SourceSpan ToId;
    /// <summary>The line style.</summary>
    public FlowchartEdgeStroke Stroke;
    /// <summary>The head at the target end.</summary>
    public FlowchartArrowHead Head;
    /// <summary>The head at the source end.</summary>
    public FlowchartArrowHead StartHead;
    /// <summary>How many ranks the link spans at least.</summary>
    public int Length;
    public SourceSpan Id;
    public SourceSpan Operator;
    public SourceSpan Label;
    public FlowchartLabelFlags LabelForm;
}

/// <summary>A node property (key/value).</summary>
internal struct FlowchartPairData {
    public SourceSpan Key;
    public SourceSpan Value;
    internal string? DecodedKey;
    internal string? ProjectedValue;
    internal readonly ReadOnlySpan<char> Name(MermaidDocument document) => DecodedKey is { } key ? key.AsSpan() : document.Text(Key);
    internal readonly ReadOnlySpan<char> ValueText(MermaidDocument document) => ProjectedValue is { } value ? value.AsSpan() : document.Text(Value);
    /// <summary>True when the value was written in quotes.</summary>
    public bool QuotedValue;
}


// ----- public handles -----

/// <summary>The <c>graph</c>/<c>flowchart</c> diagram. Children: nodes, subgraphs, edges and statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct FlowchartDiagram : ISyntaxNode<FlowchartDiagram> {
    internal FlowchartDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<FlowchartDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>The direction after the header keyword (<c>TD</c> when none was written).</summary>
    public DiagramDirection Direction => Node.Data<FlowchartDiagramData>().Direction;
    /// <summary>Where <see cref="Direction"/> is written in the source.</summary>
    public SourceSpan DirectionSpan => Node.Data<FlowchartDiagramData>().DirectionSpan;

    /// <summary>The node or subgraph declared with this id.</summary>
    public bool TryFindNode(ReadOnlySpan<char> id, out FlowchartNode node) {
        int row = Node.Document.FindId(id);
        bool found = row >= 0 && new SyntaxNode(Node.Document, row).Is<FlowchartNode>();
        node = found ? new FlowchartNode(new SyntaxNode(Node.Document, row)) : default;
        return found;
    }

    static bool ISyntaxNode<FlowchartDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.FlowchartDiagram;
    static FlowchartDiagram ISyntaxNode<FlowchartDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// A node, unique by id; also matches subgraphs, which edges can target. Label and shape hold the last declaration in source
/// order. Children: its <c>@{}</c> properties and <c>:::</c> class references (and, for a subgraph, its statements).
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct FlowchartNode : ISyntaxNode<FlowchartNode> {
    internal FlowchartNode(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref FlowchartNodeData Data => ref Node.Data<FlowchartNodeData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded, or an anonymous Agentflow's generated identifier.</summary>
    public ReadOnlySpan<char> Id => Data.GeneratedId is { } generated ? generated.AsSpan() : Node.Document.Text(Data.Id);
    /// <summary>True when a label was written; otherwise the node displays its id.</summary>
    public bool HasLabel => (Data.LabelForm & FlowchartLabelFlags.Present) != 0;
    /// <summary>The written label without quotes or markdown backticks, or the id when none was written.</summary>
    public SourceSpan LabelSpan => HasLabel ? FlowchartLabels.Inner(Node.Document, Data.Label, Data.LabelForm, out _) : Data.Id;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>How the label was delimited.</summary>
    /// <remarks>
    /// This retains authored quotes/backticks even when metadata <c>labelType: markdown</c> or
    /// <c>markdownAlwaysOn</c> enables pixel formatting. Ordinary Flowchart metadata defaults to plain text, but for a
    /// markdown string (<c>"`…`"</c>);
    /// Agentflow metadata retains its markdown default. These rules do not depend on the visual theme.
    /// </remarks>
    public TextForm LabelForm => FlowchartLabels.Form(Node.Document, Data.Label, Data.LabelForm);
    /// <summary>The shape of the last declaration.</summary>
    public FlowchartNodeShape Shape => Data.Shape;
    /// <summary>True when it is subgraph.</summary>
    public bool IsSubgraph => Node.Kind == SyntaxKind.FlowchartSubgraph;

    /// <summary>The enclosing subgraph, if any.</summary>
    public bool TryGetSubgraph(out FlowchartSubgraph subgraph) {
        SyntaxNode parent = Node.Parent;
        bool found = parent.Is<FlowchartSubgraph>();
        subgraph = found ? new FlowchartSubgraph(parent) : default;
        return found;
    }

    static bool ISyntaxNode<FlowchartNode>.Accepts(SyntaxKind kind) => kind is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph;
    static FlowchartNode ISyntaxNode<FlowchartNode>.Create(SyntaxNode node) => new(node);
}

/// <summary>A subgraph; its span runs from <c>subgraph</c> to <c>end</c>. Children are the statements inside it.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct FlowchartSubgraph : ISyntaxNode<FlowchartSubgraph> {
    internal FlowchartSubgraph(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The subgraph as a node, which edges can target.</summary>
    public FlowchartNode AsNode => new(Node);
    /// <summary>The <c>direction</c> written inside the subgraph, or null when it inherits the diagram's.</summary>
    public DiagramDirection? Direction => Node.Data<FlowchartNodeData>().Direction;
    /// <summary>Whether the group is presented as one collapsed container.</summary>
    public bool IsCollapsed => Node.Data<FlowchartNodeData>().AgentflowCollapsed;

    static bool ISyntaxNode<FlowchartSubgraph>.Accepts(SyntaxKind kind) => kind == SyntaxKind.FlowchartSubgraph;
    static FlowchartSubgraph ISyntaxNode<FlowchartSubgraph>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// One link. Edges written as a chain (<c>A --> B --> C</c>) share <see cref="Chain"/>, the first edge of the statement.
/// <see cref="Operator"/> spans the link token, including inline text for <c>-- text --></c>.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct FlowchartEdge : ISyntaxNode<FlowchartEdge> {
    internal FlowchartEdge(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref FlowchartEdgeData Data => ref Node.Data<FlowchartEdgeData>();
    /// <summary>The node the link starts at.</summary>
    public FlowchartNode From => new(new SyntaxNode(Node.Document, Data.From));
    /// <summary>The node the link points to.</summary>
    public FlowchartNode To => new(new SyntaxNode(Node.Document, Data.To));
    /// <summary>Where this link names <see cref="From"/>. The links of <c>A &amp; B --&gt; C</c> each have their own.</summary>
    public SourceSpan FromSpan => Data.FromId;
    /// <summary>Where this link names <see cref="To"/>.</summary>
    public SourceSpan ToSpan => Data.ToId;
    /// <summary>The first edge of the statement this edge was written in.</summary>
    public FlowchartEdge Chain => new(new SyntaxNode(Node.Document, Data.Chain));
    /// <summary>How the line is drawn.</summary>
    public FlowchartEdgeStroke Line => Data.Stroke;
    /// <summary>What is at the target's end.</summary>
    public FlowchartArrowHead ToEnd => Data.Head;
    /// <summary>What is at the source's end (<c>&lt;--&gt;</c>, <c>o--o</c>, <c>x--x</c>).</summary>
    public FlowchartArrowHead FromEnd => Data.StartHead;
    /// <summary>How many ranks the link spans at least: 1 for <c>--&gt;</c>, 2 for <c>---&gt;</c> and so on.</summary>
    public int Length => Data.Length;
    /// <summary>The id written before the operator (<c>e1-&gt;</c>); empty when none was.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>True when an id was written.</summary>
    public bool HasId => !Data.Id.IsEmpty;
    /// <summary>Where <see cref="Operator"/> is written in the source.</summary>
    public SourceSpan OperatorSpan => Data.Operator;
    /// <summary>The text of <see cref="OperatorSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Operator => Node.Document.Text(OperatorSpan);
    /// <summary>True when the link has a label.</summary>
    public bool HasLabel => (Data.LabelForm & FlowchartLabelFlags.Present) != 0;
    /// <summary>The label without quotes or markdown backticks; empty when absent.</summary>
    public SourceSpan LabelSpan => FlowchartLabels.Inner(Node.Document, Data.Label, Data.LabelForm, out _);
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>How the label was delimited.</summary>
    public TextForm LabelForm => FlowchartLabels.Form(Node.Document, Data.Label, Data.LabelForm);

    static bool ISyntaxNode<FlowchartEdge>.Accepts(SyntaxKind kind) => kind == SyntaxKind.FlowchartEdge;
    static FlowchartEdge ISyntaxNode<FlowchartEdge>.Create(SyntaxNode node) => new(node);
}

/// <summary>One <c>key: value</c> pair of a node's or edge's <c>@{ … }</c> block. Its parent is the node or edge.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct FlowchartNodeProperty : ISyntaxNode<FlowchartNodeProperty> {
    internal FlowchartNodeProperty(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>True when the property belongs to an edge: then <c>Node.Parent</c> is a <see cref="FlowchartEdge"/>.</summary>
    public bool IsOnEdge => Node.Parent.Kind == SyntaxKind.FlowchartEdge;
    /// <summary>The node the property belongs to; not for one that <see cref="IsOnEdge"/>.</summary>
    public FlowchartNode Owner => new(Node.Parent);
    /// <summary>Where <see cref="Key"/> is written in the source.</summary>
    public SourceSpan KeySpan => Node.Data<FlowchartPairData>().Key;
    /// <summary>The text of <see cref="KeySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Key => Node.Document.Text(KeySpan);
    /// <summary>The key used for metadata lookup, with Agentflow YAML escapes decoded; <see cref="KeySpan"/> stays authored.</summary>
    public string GetKeyText() => Node.Data<FlowchartPairData>().Name(Node.Document).ToString();
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Node.Data<FlowchartPairData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>True when the value was written in quotes.</summary>
    public bool HasQuotedValue => Node.Data<FlowchartPairData>().QuotedValue;

    static bool ISyntaxNode<FlowchartNodeProperty>.Accepts(SyntaxKind kind) => kind == SyntaxKind.FlowchartNodeProperty;
    static FlowchartNodeProperty ISyntaxNode<FlowchartNodeProperty>.Create(SyntaxNode node) => new(node);
}
