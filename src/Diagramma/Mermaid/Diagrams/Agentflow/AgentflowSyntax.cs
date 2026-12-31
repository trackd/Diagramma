using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Agentflow;

/// <summary>
/// An <c>agentflow</c> or <c>agentflow-beta</c> diagram. Nodes, flow containers, edges, metadata and styles use the shared
/// <see cref="FlowchartNode"/>, <see cref="FlowchartEdge"/> and style handles, retaining original source spans.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct AgentflowDiagram : ISyntaxNode<AgentflowDiagram> {
    internal AgentflowDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The layout direction; top to bottom when omitted.</summary>
    public DiagramDirection Direction => Node.Data<FlowchartDiagramData>().Direction;
    /// <summary>The source span of the header keyword.</summary>
    public SourceSpan KeywordSpan => Node.Data<FlowchartDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    static bool ISyntaxNode<AgentflowDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.AgentflowDiagram;
    static AgentflowDiagram ISyntaxNode<AgentflowDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>How an Agentflow label's text is interpreted.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum AgentflowLabelType : byte {
    /// <summary>Plain text from an unquoted label or explicit text metadata.</summary>
    Text,
    /// <summary>A quoted string rendered without interpreting markdown emphasis.</summary>
    [SuppressMessage("Naming", "CA1720:Identifier contains type name", Justification = "Matches Agentflow's authored string label type.")]
    String,
    /// <summary>Markdown content; pixel rendering supports inline emphasis, code runs and bullet lists.</summary>
    Markdown,
}

/// <summary>A retained Agentflow vertex or flow, including members hidden by a collapsed flow.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct AgentflowNode : ISyntaxNode<AgentflowNode> {
    internal AgentflowNode(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref readonly FlowchartNodeData Data => ref Node.Data<FlowchartNodeData>();
    /// <summary>The source span of the identifier; empty for generated anonymous-flow identifiers.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The written identifier, or the generated anonymous-flow identifier.</summary>
    public ReadOnlySpan<char> Id => Data.GeneratedId is { } generated ? generated.AsSpan() : Node.Document.Text(Data.Id);
    /// <summary>Resolved classes in declaration order, including implicit clickable classes. Written class spans remain on the syntax statements.</summary>
    public ReadOnlySpan<string> Classes => Data.AgentflowClasses is { } classes
        ? System.Runtime.InteropServices.CollectionsMarshal.AsSpan(classes) : ReadOnlySpan<string>.Empty;
    /// <summary>The label after YAML scalar decoding and non-text value conversion, preserving markup for the host.</summary>
    public string GetLabelText() => FlowchartLabels.AgentflowNormalized(Node.Document, in Data);
    /// <summary>The resolved text interpretation, independent of the authored quote delimiters.</summary>
    public AgentflowLabelType LabelType => (AgentflowLabelType)Data.AgentflowLabelType;
    /// <summary>Whether this is a flow container.</summary>
    public bool IsFlow => Node.Kind == SyntaxKind.FlowchartSubgraph;
    /// <summary>Whether it was declared with <c>connector</c>.</summary>
    public bool IsConnector => Data.AgentflowConnector;
    /// <summary>Whether a global block exempts it from flow membership.</summary>
    public bool IsGlobal => Data.AgentflowGlobal;
    /// <summary>Whether this flow is rendered as a collapsed card.</summary>
    public bool IsCollapsed => IsFlow && Data.AgentflowCollapsed;
    /// <summary>
    /// The semantic parent flow; false at the top level. Hidden flows do not assign parents to their members; source nesting
    /// remains on <see cref="SyntaxNode.Parent"/>.
    /// </summary>
    public bool TryGetParent(out AgentflowNode parent) {
        int row = Data.AgentflowParent;
        parent = row > 0 ? new(new SyntaxNode(Node.Document, row)) : default;
        return row > 0;
    }
    /// <summary>The outermost collapsed flow hiding this node; false when it is visible.</summary>
    public bool TryGetCollapsedInto(out AgentflowNode flow) {
        int row = Data.AgentflowCollapseOwner;
        flow = row > 0 ? new(new SyntaxNode(Node.Document, row)) : default;
        return row > 0;
    }
    static bool ISyntaxNode<AgentflowNode>.Accepts(SyntaxKind kind) => kind is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph;
    static AgentflowNode ISyntaxNode<AgentflowNode>.Create(SyntaxNode node) => new(node);
}

/// <summary>An Agentflow connection with a resolved identity and ordered classes.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct AgentflowEdge : ISyntaxNode<AgentflowEdge> {
    internal AgentflowEdge(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref readonly FlowchartEdgeData Data => ref Node.Data<FlowchartEdgeData>();
    /// <summary>The authored identifier range; empty for an unnamed connection.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The resolved authored or generated identifier.</summary>
    public ReadOnlySpan<char> Id => Data.AgentflowGeneratedId is { } generated ? generated.AsSpan() : Node.Document.Text(Data.Id);
    /// <summary>Whether this connection retained its authored identifier rather than receiving a generated one.</summary>
    public bool IsUserDefinedId => !Data.Id.IsEmpty && Data.AgentflowGeneratedId is null;
    /// <summary>The retained source endpoint, before collapsed projection.</summary>
    public AgentflowNode From => new(new SyntaxNode(Node.Document, Data.From));
    /// <summary>The retained target endpoint, before collapsed projection.</summary>
    public AgentflowNode To => new(new SyntaxNode(Node.Document, Data.To));
    /// <summary>Where this link names <see cref="From"/>.</summary>
    public SourceSpan FromSpan => Data.FromId;
    /// <summary>Where this link names <see cref="To"/>.</summary>
    public SourceSpan ToSpan => Data.ToId;
    /// <summary>Resolved classes in declaration order; source class references remain separate syntax.</summary>
    public ReadOnlySpan<string> Classes => Data.AgentflowClasses is { } classes
        ? System.Runtime.InteropServices.CollectionsMarshal.AsSpan(classes) : ReadOnlySpan<string>.Empty;
    static bool ISyntaxNode<AgentflowEdge>.Accepts(SyntaxKind kind) => kind == SyntaxKind.FlowchartEdge;
    static AgentflowEdge ISyntaxNode<AgentflowEdge>.Create(SyntaxNode node) => new(node);
}

/// <summary>A retained <c>global ... end</c> statement; its source range includes the block's contents.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct AgentflowGlobal : ISyntaxNode<AgentflowGlobal> {
    internal AgentflowGlobal(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    static bool ISyntaxNode<AgentflowGlobal>.Accepts(SyntaxKind kind) => kind == SyntaxKind.AgentflowGlobal;
    static AgentflowGlobal ISyntaxNode<AgentflowGlobal>.Create(SyntaxNode node) => new(node);
}
