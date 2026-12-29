using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>What a C4 diagram is about.</summary>
public enum C4DiagramKind : byte {
    /// <summary>The people and systems around one system.</summary>
    Context,
    /// <summary>The applications and stores of a system.</summary>
    Container,
    /// <summary>The parts of a container.</summary>
    Component,
    /// <summary>How parts work together step by step: its relations are numbered.</summary>
    Dynamic,
    /// <summary>What runs on which machine.</summary>
    Deployment,
}

/// <summary>The macro of a <see cref="C4Element"/>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum C4ElementKind : byte {
    /// <summary>Person.</summary>
    Person,
    /// <summary>Person ext.</summary>
    PersonExt,
    /// <summary>System.</summary>
    System,
    /// <summary>System ext.</summary>
    SystemExt,
    /// <summary>System db.</summary>
    SystemDb,
    /// <summary>System db ext.</summary>
    SystemDbExt,
    /// <summary>System queue.</summary>
    SystemQueue,
    /// <summary>System queue ext.</summary>
    SystemQueueExt,
    /// <summary>Container.</summary>
    Container,
    /// <summary>Container ext.</summary>
    ContainerExt,
    /// <summary>Container db.</summary>
    ContainerDb,
    /// <summary>Container db ext.</summary>
    ContainerDbExt,
    /// <summary>Container queue.</summary>
    ContainerQueue,
    /// <summary>Container queue ext.</summary>
    ContainerQueueExt,
    /// <summary>Component.</summary>
    Component,
    /// <summary>Component ext.</summary>
    ComponentExt,
    /// <summary>Component db.</summary>
    ComponentDb,
    /// <summary>Component db ext.</summary>
    ComponentDbExt,
    /// <summary>Component queue.</summary>
    ComponentQueue,
    /// <summary>Component queue ext.</summary>
    ComponentQueueExt,
}

/// <summary>The macro of a <see cref="C4Boundary"/>: the four boundaries and the four deployment nodes.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum C4BoundaryKind : byte {
    /// <summary>Boundary.</summary>
    Boundary,
    /// <summary>Enterprise boundary.</summary>
    EnterpriseBoundary,
    /// <summary>System boundary.</summary>
    SystemBoundary,
    /// <summary>Container boundary.</summary>
    ContainerBoundary,
    /// <summary>Deployment node.</summary>
    DeploymentNode,
    /// <summary>Node.</summary>
    Node,
    /// <summary>Node left.</summary>
    NodeLeft,
    /// <summary>Node right.</summary>
    NodeRight,
}

/// <summary>Where a C4 relation has its arrowheads, or which way it goes.</summary>
public enum C4RelationKind : byte {
    /// <summary>An arrowhead at its end.</summary>
    OneWay,
    /// <summary>An arrowhead at both ends.</summary>
    TwoWay,
    /// <summary>An arrowhead at its start.</summary>
    Back,
    /// <summary>An arrowhead at its end, and leaves at the top in text output.</summary>
    Up,
    /// <summary>An arrowhead at its end, and leaves at the bottom in text output.</summary>
    Down,
    /// <summary>An arrowhead at its end, and leaves at the left in text output.</summary>
    Left,
    /// <summary>An arrowhead at its end, and leaves at the right in text output.</summary>
    Right,
}

/// <summary>The macro of a <see cref="C4Style"/>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum C4StyleKind : byte {
    /// <summary>Update element style.</summary>
    UpdateElementStyle,
    /// <summary>Update rel style.</summary>
    UpdateRelStyle,
    /// <summary>Update layout config.</summary>
    UpdateLayoutConfig,
}

// ----- side-table rows (internal storage) -----

internal struct C4DiagramData {
    public SourceSpan Keyword;
    public C4DiagramKind Kind;
    public bool SharedDeclarations;
    public bool StructuralUpdates;
    public bool HasDirections;
}

/// <summary>Shared by elements, boundaries, relationships and styles: the macro and its argument list.</summary>
internal struct C4CallData {
    public SourceSpan Macro;
    /// <summary>The alias of an element or boundary, its first argument without quotes: unset when that is named, and an empty span at its place when it has no text.</summary>
    public SourceSpan Id;
    public byte Kind;
    public bool IsClosed;
    /// <summary>Whether a statement other than a <c>direction</c> was read between the braces.</summary>
    public bool HasStatements;
    /// <summary>Where a boundary's <c>{</c> stands in the source, or 0 when it has none.</summary>
    public int Brace;
    /// <summary>The preceding element declaration's row plus one; zero when this is its first declaration.</summary>
    public int PreviousDefinition;
}

internal struct C4ArgumentData {
    /// <summary>The argument as written, trimmed.</summary>
    public SourceSpan Raw;
    /// <summary>The <c>$name</c> of a named argument; empty when positional.</summary>
    public SourceSpan Name;
    /// <summary>After <c>=</c> for a named argument, else <see cref="Raw"/>.</summary>
    public SourceSpan Value;
}

// ----- public handles -----

/// <summary><c>C4Context</c>, <c>C4Container</c>, <c>C4Component</c>, <c>C4Dynamic</c> or <c>C4Deployment</c>. Children: statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4Diagram : ISyntaxNode<C4Diagram> {
    internal C4Diagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<C4DiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>Which <see cref="C4DiagramKind"/> this is.</summary>
    public C4DiagramKind Kind => Node.Data<C4DiagramData>().Kind;

    /// <summary>The element or boundary declared with this positional alias, without applying pixel style updates.</summary>
    public bool TryFindElement(ReadOnlySpan<char> alias, out SyntaxNode element) {
        int row = Node.Document.FindId(alias);
        if (row >= 0 && Node.Document.Row(row).Kind == SyntaxKind.C4Boundary && Node.Data<C4DiagramData>().SharedDeclarations) {
            int declaration = C4SyntaxParser.LastDefinition(Node.Document, alias, SyntaxKind.C4Element);
            if (declaration >= 0)
                row = declaration;
        }
        element = row < 0 ? default : new SyntaxNode(Node.Document, row);
        return row >= 0;
    }

    static bool ISyntaxNode<C4Diagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4Diagram;
    static C4Diagram ISyntaxNode<C4Diagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>Person(alias, label, …)</c>, <c>System…</c>, <c>Container…</c> or <c>Component…</c>. Children: its <see cref="C4Argument"/>s.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4Element : ISyntaxNode<C4Element> {
    internal C4Element(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref C4CallData Data => ref Node.Data<C4CallData>();
    /// <summary>Which <see cref="C4ElementKind"/> this is.</summary>
    public C4ElementKind Kind => (C4ElementKind)Data.Kind;
    /// <summary>Where <see cref="Macro"/> is written in the source.</summary>
    public SourceSpan MacroSpan => Data.Macro;
    /// <summary>The text of <see cref="MacroSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Macro => Node.Document.Text(MacroSpan);
    /// <summary>Whether a positional alias is written; a named first argument leaves it absent.</summary>
    public bool HasAlias => !Data.Id.IsEmpty;
    /// <summary>The positional alias without quotes, or an empty span when the first argument is named.</summary>
    public SourceSpan AliasSpan => Data.Id;
    /// <summary>The text of <see cref="AliasSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Alias => Node.Document.Text(Data.Id);
    /// <summary>True when it is external.</summary>
    public bool IsExternal => Node.Document.Text(Data.Macro).EndsWith("_Ext");
    /// <summary>True when no positional alias is written, or this is its last authored definition; pixel identity updates are separate.</summary>
    public bool IsEffective => !HasAlias || C4SyntaxParser.LastDefinition(Node.Document, Alias, SyntaxKind.C4Element) == Node.Index;

    static bool ISyntaxNode<C4Element>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4Element;
    static C4Element ISyntaxNode<C4Element>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>Boundary(alias, label, …) {</c>, the other boundaries, or a deployment node. Children: its <see cref="C4Argument"/>s, then the
/// statements inside the braces. The span runs to the closing brace.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4Boundary : ISyntaxNode<C4Boundary> {
    internal C4Boundary(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref C4CallData Data => ref Node.Data<C4CallData>();
    /// <summary>Which <see cref="C4BoundaryKind"/> this is.</summary>
    public C4BoundaryKind Kind => (C4BoundaryKind)Data.Kind;
    /// <summary>Where <see cref="Macro"/> is written in the source.</summary>
    public SourceSpan MacroSpan => Data.Macro;
    /// <summary>The text of <see cref="MacroSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Macro => Node.Document.Text(MacroSpan);
    /// <summary>Whether a positional alias is written; a named first argument leaves it absent.</summary>
    public bool HasAlias => !Data.Id.IsEmpty;
    /// <summary>Where the positional <see cref="Alias"/> is written, or an empty span when the first argument is named.</summary>
    public SourceSpan AliasSpan => Data.Id;
    /// <summary>The text of <see cref="AliasSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Alias => Node.Document.Text(Data.Id);
    /// <summary>False when the source ended before the closing brace.</summary>
    public bool IsClosed => Data.IsClosed;

    static bool ISyntaxNode<C4Boundary>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4Boundary;
    static C4Boundary ISyntaxNode<C4Boundary>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>Rel(from, to, label, ?techn, ?descr, …)</c> and its variants; <c>RelIndex</c> takes an index first. Children: its arguments.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4Relationship : ISyntaxNode<C4Relationship> {
    internal C4Relationship(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref C4CallData Data => ref Node.Data<C4CallData>();
    /// <summary>Which <see cref="C4RelationKind"/> this is.</summary>
    public C4RelationKind Kind => HasIndex ? C4RelationKind.OneWay : (C4RelationKind)Data.Kind;
    /// <summary>Whether it is a <c>RelIndex</c>, whose first argument is a number.</summary>
    public bool HasIndex => (C4RelationKind)Data.Kind == C4Arguments.IndexedRelation;
    /// <summary>Where <see cref="Macro"/> is written in the source.</summary>
    public SourceSpan MacroSpan => Data.Macro;
    /// <summary>The text of <see cref="MacroSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Macro => Node.Document.Text(MacroSpan);

    static bool ISyntaxNode<C4Relationship>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4Relationship;
    static C4Relationship ISyntaxNode<C4Relationship>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>UpdateElementStyle</c>, <c>UpdateRelStyle</c> or <c>UpdateLayoutConfig</c>. Children: its arguments.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4Style : ISyntaxNode<C4Style> {
    internal C4Style(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref C4CallData Data => ref Node.Data<C4CallData>();
    /// <summary>Which <see cref="C4StyleKind"/> this is.</summary>
    public C4StyleKind Kind => (C4StyleKind)Data.Kind;
    /// <summary>Where <see cref="Macro"/> is written in the source.</summary>
    public SourceSpan MacroSpan => Data.Macro;
    /// <summary>The text of <see cref="MacroSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Macro => Node.Document.Text(MacroSpan);

    static bool ISyntaxNode<C4Style>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4Style;
    static C4Style ISyntaxNode<C4Style>.Create(SyntaxNode node) => new(node);
}

/// <summary>One comma-separated argument (commas inside quotes do not split): positional, or <c>$name=value</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct C4Argument : ISyntaxNode<C4Argument> {
    internal C4Argument(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref C4ArgumentData Data => ref Node.Data<C4ArgumentData>();
    /// <summary>True when it is named.</summary>
    public bool IsNamed => !Data.Name.IsEmpty;
    /// <summary>The name including <c>$</c>; empty when positional.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>True when the name was written.</summary>
    public bool HasName => !NameSpan.IsEmpty;
    /// <summary>The value, without quotes.</summary>
    public SourceSpan ValueSpan => TextForms.Inner(Node.Document, Data.Value, TextForm.Quoted);
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>How the value was delimited.</summary>
    public TextForm ValueForm => TextForms.Of(Node.Document, Data.Value, TextForm.Quoted);

    static bool ISyntaxNode<C4Argument>.Accepts(SyntaxKind kind) => kind == SyntaxKind.C4Argument;
    static C4Argument ISyntaxNode<C4Argument>.Create(SyntaxNode node) => new(node);
}
