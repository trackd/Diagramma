using Diagramma.Mermaid.Diagrams.Flowchart;
using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Architecture;

/// <summary>The side of a service or junction an <see cref="ArchitectureEdge"/> attaches to.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum ArchitecturePort : byte {
    /// <summary>Left.</summary>
    Left,
    /// <summary>Right.</summary>
    Right,
    /// <summary>Top.</summary>
    Top,
    /// <summary>Bottom.</summary>
    Bottom,
}

// ----- side-table rows (internal storage) -----

internal struct ArchitectureDiagramData {
    public SourceSpan Keyword;
}

/// <summary>Shared by groups, services and junctions.</summary>
internal struct ArchitectureItemData {
    public SourceSpan Id;
    /// <summary>Inside the parentheses; empty when absent.</summary>
    public SourceSpan Icon;
    /// <summary>Inside the brackets; empty when absent (see <see cref="HasTitle"/>).</summary>
    public SourceSpan Title;
    /// <summary>The id after <c>in</c>; empty at the top level.</summary>
    public SourceSpan Parent;
    public bool HasIcon;
    public bool HasTitle;
    /// <summary>The icon is text, written in quotes.</summary>
    public bool IconText;
    public TextForm TitleForm;
    public TextForm IconForm;
}

internal struct ArchitectureEdgeData {
    /// <summary>The title of <c>-[title]-</c>, without quotes; empty for <c>--</c>.</summary>
    public SourceSpan Title;
    public SourceSpan From;
    public SourceSpan To;
    public SourceSpan Operator;
    /// <summary>The side of the source the edge leaves from.</summary>
    public ArchitecturePort FromPort;
    /// <summary>The side of the target the edge enters.</summary>
    public ArchitecturePort ToPort;
    /// <summary>True when the edge has an arrowhead at the source (<c>&lt;</c>).</summary>
    public bool FromArrow;
    /// <summary>True when the edge has an arrowhead at the target (<c>&gt;</c>).</summary>
    public bool ToArrow;
    /// <summary>True when the source is a group, written <c>{group}</c>.</summary>
    public bool FromGroup;
    /// <summary>True when the target is a group, written <c>{group}</c>.</summary>
    public bool ToGroup;
    public TextForm TitleForm;
}

// ----- public handles -----

/// <summary><c>architecture</c> or <c>architecture-beta</c>. Children: top-level groups, services and junctions, and every edge, in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ArchitectureDiagram : ISyntaxNode<ArchitectureDiagram> {
    internal ArchitectureDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<ArchitectureDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The group, service or junction with this id.</summary>
    public bool TryFindItem(ReadOnlySpan<char> id, out SyntaxNode item) {
        int row = Node.Document.FindId(id);
        item = row < 0 ? default : new SyntaxNode(Node.Document, row);
        return row >= 0;
    }

    static bool ISyntaxNode<ArchitectureDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ArchitectureDiagram;
    static ArchitectureDiagram ISyntaxNode<ArchitectureDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>group id(icon)[title] in parent</c>. Children: the groups, services and junctions declared <c>in</c> it.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ArchitectureGroup : ISyntaxNode<ArchitectureGroup> {
    internal ArchitectureGroup(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ArchitectureItemData Data => ref Node.Data<ArchitectureItemData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>Where <see cref="Icon"/> is written in the source.</summary>
    public SourceSpan IconSpan => Data.Icon;
    /// <summary>The text of <see cref="IconSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Icon => Node.Document.Text(IconSpan);
    /// <summary>True when the icon was written.</summary>
    public bool HasIcon => Data.HasIcon;
    /// <summary>Where <see cref="Title"/> is written in the source.</summary>
    public SourceSpan TitleSpan => Data.Title;
    /// <summary>The text of <see cref="TitleSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Title => Node.Document.Text(TitleSpan);
    /// <summary>The title's authored delimiters and explicit Markdown marker.</summary>
    public TextForm TitleForm => Data.TitleForm;
    /// <summary>True when the title was written.</summary>
    public bool HasTitle => Data.HasTitle;
    /// <summary>Where <see cref="Parent"/> is written in the source.</summary>
    public SourceSpan ParentSpan => Data.Parent;
    /// <summary>The text of <see cref="ParentSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Parent => Node.Document.Text(ParentSpan);

    static bool ISyntaxNode<ArchitectureGroup>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ArchitectureGroup;
    static ArchitectureGroup ISyntaxNode<ArchitectureGroup>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>service id(icon)[title] in group</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ArchitectureService : ISyntaxNode<ArchitectureService> {
    internal ArchitectureService(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ArchitectureItemData Data => ref Node.Data<ArchitectureItemData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>True for a quoted text icon, as in <c>service s "text"</c>; the parenthesized extension is also accepted.</summary>
    public bool HasIconText => Data.IconText;
    /// <summary>The text icon's authored delimiters and explicit Markdown marker.</summary>
    public TextForm IconForm => Data.IconForm;
    /// <summary>A built-in icon (cloud, database, disk, internet, server) or an iconify name such as <c>logos:aws-s3</c>.</summary>
    public SourceSpan IconSpan => Data.Icon;
    /// <summary>The text of <see cref="IconSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Icon => Node.Document.Text(Data.Icon);
    /// <summary>True when the icon was written.</summary>
    public bool HasIcon => Data.HasIcon;
    /// <summary>Where <see cref="Title"/> is written in the source.</summary>
    public SourceSpan TitleSpan => Data.Title;
    /// <summary>The text of <see cref="TitleSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Title => Node.Document.Text(Data.Title);
    /// <summary>The title's authored delimiters and explicit Markdown marker.</summary>
    public TextForm TitleForm => Data.TitleForm;
    /// <summary>True when the title was written.</summary>
    public bool HasTitle => Data.HasTitle;
    /// <summary>Where <see cref="Parent"/> is written in the source.</summary>
    public SourceSpan ParentSpan => Data.Parent;
    /// <summary>The text of <see cref="ParentSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Parent => Node.Document.Text(ParentSpan);

    static bool ISyntaxNode<ArchitectureService>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ArchitectureService;
    static ArchitectureService ISyntaxNode<ArchitectureService>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>junction id in group</c>: a point where edges meet.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ArchitectureJunction : ISyntaxNode<ArchitectureJunction> {
    internal ArchitectureJunction(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ArchitectureItemData Data => ref Node.Data<ArchitectureItemData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>Where <see cref="Parent"/> is written in the source.</summary>
    public SourceSpan ParentSpan => Data.Parent;
    /// <summary>The text of <see cref="ParentSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Parent => Node.Document.Text(ParentSpan);

    static bool ISyntaxNode<ArchitectureJunction>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ArchitectureJunction;
    static ArchitectureJunction ISyntaxNode<ArchitectureJunction>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>from{group}:R &lt;--&gt; L:to{group}</c>: ports on both ends, an optional arrow head on either end, and the optional
/// <c>{group}</c> modifier that attaches pixel edges to the end's group border instead.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ArchitectureEdge : ISyntaxNode<ArchitectureEdge> {
    internal ArchitectureEdge(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ArchitectureEdgeData Data => ref Node.Data<ArchitectureEdgeData>();
    /// <summary>Where <see cref="From"/> is written in the source.</summary>
    public SourceSpan FromSpan => Data.From;
    /// <summary>The text of <see cref="FromSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> From => Node.Document.Text(Data.From);
    /// <summary>Where <see cref="To"/> is written in the source.</summary>
    public SourceSpan ToSpan => Data.To;
    /// <summary>The text of <see cref="ToSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> To => Node.Document.Text(Data.To);
    /// <summary>Where <see cref="Operator"/> is written in the source.</summary>
    public SourceSpan OperatorSpan => Data.Operator;
    /// <summary>The text of <see cref="OperatorSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Operator => Node.Document.Text(OperatorSpan);
    /// <summary>Where <see cref="Title"/> is written in the source.</summary>
    public SourceSpan TitleSpan => Data.Title;
    /// <summary>The title of <c>-[title]-</c>, without quotes; empty for <c>--</c>.</summary>
    public ReadOnlySpan<char> Title => Node.Document.Text(TitleSpan);
    /// <summary>The title's authored delimiters and explicit Markdown marker.</summary>
    public TextForm TitleForm => Data.TitleForm;
    /// <summary>The side of the source the edge leaves from.</summary>
    public ArchitecturePort FromPort => Data.FromPort;
    /// <summary>The side of the target the edge enters.</summary>
    public ArchitecturePort ToPort => Data.ToPort;
    /// <summary>What is at the source's end: an arrow or nothing.</summary>
    public FlowchartArrowHead FromEnd => Data.FromArrow ? FlowchartArrowHead.Arrow : FlowchartArrowHead.None;
    /// <summary>What is at the target's end: an arrow or nothing.</summary>
    public FlowchartArrowHead ToEnd => Data.ToArrow ? FlowchartArrowHead.Arrow : FlowchartArrowHead.None;
    /// <summary>True when the source is a group, written <c>{group}</c>.</summary>
    public bool IsFromGroup => Data.FromGroup;
    /// <summary>True when the target is a group, written <c>{group}</c>.</summary>
    public bool IsToGroup => Data.ToGroup;

    static bool ISyntaxNode<ArchitectureEdge>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ArchitectureEdge;
    static ArchitectureEdge ISyntaxNode<ArchitectureEdge>.Create(SyntaxNode node) => new(node);
}
