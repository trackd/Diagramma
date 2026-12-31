using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.State;

/// <summary>What a state is drawn as: a plain state, a <c>[*]</c> start or end marker, or a <c>&lt;&lt;choice&gt;&gt;</c>, <c>&lt;&lt;fork&gt;&gt;</c> or <c>&lt;&lt;join&gt;&gt;</c> stereotype.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum StateNodeKind : byte {
    /// <summary>State.</summary>
    State,
    /// <summary>Initial.</summary>
    Initial,
    /// <summary>Final.</summary>
    Final,
    /// <summary>Choice.</summary>
    Choice,
    /// <summary>Fork.</summary>
    Fork,
    /// <summary>Join.</summary>
    Join,
}


// ----- side-table rows (internal storage) -----

internal struct StateDiagramData {
    public SourceSpan Keyword;
}

/// <summary>Shared by <see cref="SyntaxKind.StateNode"/> and <see cref="SyntaxKind.StateComposite"/> rows.</summary>
internal struct StateNodeData {
    /// <summary>Empty for <c>[*]</c> markers.</summary>
    public SourceSpan Id;
    /// <summary>For a marker, the <c>[*]</c> it was first written as; otherwise <see cref="Id"/>.</summary>
    public SourceSpan Marker;
    /// <summary>The last authored label (quoted declaration, description or composite header), without quotes.</summary>
    public SourceSpan Label;
    /// <summary>One-based links into the source-label table; zero when no label was authored.</summary>
    public int FirstLabel, LastLabel;
    public bool HasLabel;
    /// <summary>A composite whose quoted title is blank: it has none, and not its id either.</summary>
    public bool BlankTitle;
    public StateNodeKind Kind;
    /// <summary>The composite or region that was the open scope when a marker was created; names the marker in the scene.</summary>
    public int Scope;
    /// <summary>Only a lone <c>state X</c> names it, or its region was joined with one that has the same marker.</summary>
    public bool Undrawn;
    /// <summary>One-based index of the embedded diagram the state is, or 0.</summary>
    public int Embedded;
}

/// <summary><c>id@{ view: collapsed }</c>, checked once all is read: it may come before its block.</summary>
internal struct StateFoldData {
    public SourceSpan Id;
}

internal struct StateLabelData {
    public SourceSpan Text;
    public int Next;
    public bool Markdown;
}

internal struct StateTransitionData {
    public int From;
    public int To;
    public SourceSpan FromSpan;
    public SourceSpan ToSpan;
    public SourceSpan Operator;
    public SourceSpan Label;
}

/// <summary>Shared by <c>state …</c> declarations and <c>Id : text</c> descriptions.</summary>
internal struct StateDeclarationData {
    public int State;
    public SourceSpan Id;
    public SourceSpan Label;
    public SourceSpan Stereotype;
    public StateNodeKind Kind;
    public bool Quoted;
}

internal struct StateNoteData {
    public SourceSpan Target;
    /// <summary>The id of a floating note, <c>note "text" as id</c>; empty for others.</summary>
    public SourceSpan Id;
    public SourceSpan Text;
    public bool Left;
    public bool Block;
}

internal struct StateDirectionData {
    public SourceSpan Value;
    /// <summary>The direction the statement sets.</summary>
    public DiagramDirection Direction;
    /// <summary>The diagram, composite or region that was open when the statement was read.</summary>
    public int Scope;
}

internal struct StateRegionData {
    /// <summary>The composite is drawn without regions; its statements are no longer in this one.</summary>
    public bool Joined;
}

/// <summary>Open composite stack entry, kept as a side table so it is pooled with the document.</summary>
internal struct StateScope {
    /// <summary>The composite row, the diagram for the root entry, or -1 for the block of a rejected header.</summary>
    public int Row;
    /// <summary>Where statements go: the composite or its latest region.</summary>
    public int Container;
    /// <summary>The <c>[*]</c> start and end markers of <see cref="Container"/>, or -1.</summary>
    public int Start;
    public int End;
    /// <summary>The last child the composite had before this block reopened it, or -1.</summary>
    public int Last;
    /// <summary>The statements read in <see cref="Container"/>.</summary>
    public int Statements;
    public bool Reopened;
    /// <summary>The offset of the block's <c>{</c>, where Mermaid 13 reports it left unclosed (UNCLOSED_COMPOSITE).</summary>
    public int Brace;
}

// ----- public handles -----

/// <summary><c>stateDiagram</c> or <c>stateDiagram-v2</c>. Children: states (at first mention) and statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StateDiagram : ISyntaxNode<StateDiagram> {
    internal StateDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<StateDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>True when it is version2.</summary>
    public bool IsVersion2 => Keyword is "stateDiagram-v2";

    /// <summary>The named state with this id. <c>[*]</c> markers are scoped to their composite and have no id.</summary>
    public bool TryFindState(ReadOnlySpan<char> id, out StateNode state) {
        int row = Node.Document.FindId(id);
        state = row < 0 ? default : new StateNode(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }

    static bool ISyntaxNode<StateDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StateDiagram;
    static StateDiagram ISyntaxNode<StateDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// A state, unique by id, or a <c>[*]</c> marker, unique per scope (a source marker is <see cref="StateNodeKind.Initial"/>, a
/// target one <see cref="StateNodeKind.Final"/>). Created at its first mention as a child of the open scope and spanning that
/// mention. A state moves into the last composite or region that mentions it, unless it contains that one; a composite
/// state is also a <see cref="StateNode"/>. Authored labels describe an ordinary state; otherwise the last stereotype
/// determines <see cref="Kind"/>. <see cref="Label"/> keeps the last authored label.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StateNode : ISyntaxNode<StateNode> {
    internal StateNode(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref StateNodeData Data => ref Node.Data<StateNodeData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>Which <see cref="StateNodeKind"/> this is.</summary>
    public StateNodeKind Kind => Data.Kind;
    /// <summary>True when it is marker.</summary>
    public bool IsMarker => Data.Kind is StateNodeKind.Initial or StateNodeKind.Final;
    /// <summary>True when it is composite.</summary>
    public bool IsComposite => Node.Kind == SyntaxKind.StateComposite;
    /// <summary>True when the label was written.</summary>
    public bool HasLabel => Data.HasLabel;
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The last label written, still encoded; the id when none was written.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.HasLabel ? Data.Label : Data.Id);

    /// <summary>The composite that contains this state, directly or through one of its regions; false at the top level.</summary>
    public bool TryGetParent(out StateComposite parent) {
        SyntaxNode container = Node.Parent;
        if (container.Kind == SyntaxKind.StateRegion)
            container = container.Parent;
        bool found = container.Kind == SyntaxKind.StateComposite;
        parent = found ? new StateComposite(container) : default;
        return found;
    }

    /// <summary>The concurrent region that contains this state, if its composite is split by <c>--</c>.</summary>
    public bool TryGetRegion(out StateRegion region) {
        SyntaxNode parent = Node.Parent;
        bool found = parent.Kind == SyntaxKind.StateRegion;
        region = found ? new StateRegion(parent) : default;
        return found;
    }

    static bool ISyntaxNode<StateNode>.Accepts(SyntaxKind kind) => kind is SyntaxKind.StateNode or SyntaxKind.StateComposite;
    static StateNode ISyntaxNode<StateNode>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>state X { … }</c>; its span runs from <c>state</c> to <c>}</c>. Children: the statements inside, or, once a <c>--</c>
/// divider is read, one <see cref="StateRegion"/> per concurrent region.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StateComposite : ISyntaxNode<StateComposite> {
    internal StateComposite(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The state this statement names.</summary>
    public StateNode State => new(Node);
    /// <summary>True when the regions was written.</summary>
    public bool HasRegions => Node.Children().GetEnumerator() is var e && e.MoveNext() && e.Current.Kind == SyntaxKind.StateRegion && !e.Current.Data<StateRegionData>().Joined;

    static bool ISyntaxNode<StateComposite>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StateComposite;
    static StateComposite ISyntaxNode<StateComposite>.Create(SyntaxNode node) => new(node);
}

/// <summary>One concurrent region of a composite, split by <c>--</c>. The first region holds the statements before the first divider. When nothing follows the last divider, the composite is drawn without regions and holds the statements itself.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StateRegion : ISyntaxNode<StateRegion> {
    internal StateRegion(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The composite this region divides.</summary>
    public StateComposite Owner => new(Node.Parent);

    static bool ISyntaxNode<StateRegion>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StateRegion;
    static StateRegion ISyntaxNode<StateRegion>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>From --&gt; To [: label]</c>. <see cref="LabelSpan"/> is trimmed and may be empty.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StateTransition : ISyntaxNode<StateTransition> {
    internal StateTransition(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref StateTransitionData Data => ref Node.Data<StateTransitionData>();
    /// <summary>The value written at <see cref="FromSpan"/>.</summary>
    public StateNode From => new(new SyntaxNode(Node.Document, Data.From));
    /// <summary>The value written at <see cref="ToSpan"/>.</summary>
    public StateNode To => new(new SyntaxNode(Node.Document, Data.To));
    /// <summary>Where <see cref="From"/> is written in the source.</summary>
    public SourceSpan FromSpan => Data.FromSpan;
    /// <summary>Where <see cref="To"/> is written in the source.</summary>
    public SourceSpan ToSpan => Data.ToSpan;
    /// <summary>Where <see cref="Operator"/> is written in the source.</summary>
    public SourceSpan OperatorSpan => Data.Operator;
    /// <summary>The text of <see cref="OperatorSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Operator => Node.Document.Text(OperatorSpan);
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);

    static bool ISyntaxNode<StateTransition>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StateTransition;
    static StateTransition ISyntaxNode<StateTransition>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>state "label" as Id</c>, <c>state Id &lt;&lt;choice|fork|join&gt;&gt;</c>, a bare <c>Id</c>, or <c>state Id</c>, which on its own is not drawn.
/// Children: <see cref="StyleClassReference"/> for <c>:::</c>.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StateDeclaration : ISyntaxNode<StateDeclaration> {
    internal StateDeclaration(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref StateDeclarationData Data => ref Node.Data<StateDeclarationData>();
    /// <summary>The state this statement names.</summary>
    public StateNode State => new(new SyntaxNode(Node.Document, Data.State));
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>The quoted label without its quotes; empty when none was written.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>True when the label was written.</summary>
    public bool HasLabel => Data.Quoted;
    /// <summary>Where <see cref="Stereotype"/> is written in the source.</summary>
    public SourceSpan StereotypeSpan => Data.Stereotype;
    /// <summary><see cref="StateNodeKind.State"/> unless a stereotype was written.</summary>
    public StateNodeKind Stereotype => Data.Kind;

    static bool ISyntaxNode<StateDeclaration>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StateDeclaration;
    static StateDeclaration ISyntaxNode<StateDeclaration>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>Id : text</c>. The text becomes the state's label.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StateDescription : ISyntaxNode<StateDescription> {
    internal StateDescription(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref StateDeclarationData Data => ref Node.Data<StateDeclarationData>();
    /// <summary>The state this statement names.</summary>
    public StateNode State => new(new SyntaxNode(Node.Document, Data.State));
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>Where <see cref="Text"/> is written in the source.</summary>
    public SourceSpan TextSpan => Data.Label;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Label);

    static bool ISyntaxNode<StateDescription>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StateDescription;
    static StateDescription ISyntaxNode<StateDescription>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>note left of X : text</c>, or a <c>note right of X</c> … <c>end note</c> block whose <see cref="TextSpan"/> covers its
/// lines. The target is resolved by id when asked, since a note may come before the state.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StateNote : ISyntaxNode<StateNote> {
    internal StateNote(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref StateNoteData Data => ref Node.Data<StateNoteData>();
    /// <summary>True when it is left.</summary>
    public bool IsLeft => Data.Left;
    /// <summary>True when it is block.</summary>
    public bool IsBlock => Data.Block;
    /// <summary>Where <see cref="Target"/> is written in the source.</summary>
    public SourceSpan TargetSpan => Data.Target;
    /// <summary>The text of <see cref="TargetSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Target => Node.Document.Text(TargetSpan);
    /// <summary>Where <see cref="Text"/> is written in the source.</summary>
    public SourceSpan TextSpan => Data.Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Text);

    /// <summary>Where the id of a floating note, <c>note "text" as id</c>, is written; empty for others.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>True for a note with an id.</summary>
    public bool HasId => !IdSpan.IsEmpty;
    /// <summary>True for <c>note "text" as id</c>, which is not drawn.</summary>
    public bool IsFloating => !Data.Id.IsEmpty;

    /// <summary>The state the note is attached to; false for a floating note.</summary>
    public bool TryGetTarget(out StateNode state) {
        int row = IsFloating ? -1 : Node.Document.FindId(Node.Document.Text(Data.Target));
        state = row < 0 ? default : new StateNode(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }

    static bool ISyntaxNode<StateNote>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StateNote;
    static StateNote ISyntaxNode<StateNote>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>direction TD|TB|BT|LR|RL</c>, applying to <see cref="Scope"/>: the diagram, a composite or a region.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct StateDirection : ISyntaxNode<StateDirection> {
    internal StateDirection(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The direction the statement sets.</summary>
    public DiagramDirection Direction => Node.Data<StateDirectionData>().Direction;
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Node.Data<StateDirectionData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>The scope open when the statement was read. A direction before a composite's first <c>--</c> is its first region's.</summary>
    public SyntaxNode Scope => new(Node.Document, Node.Data<StateDirectionData>().Scope);

    static bool ISyntaxNode<StateDirection>.Accepts(SyntaxKind kind) => kind == SyntaxKind.StateDirection;
    static StateDirection ISyntaxNode<StateDirection>.Create(SyntaxNode node) => new(node);
}
