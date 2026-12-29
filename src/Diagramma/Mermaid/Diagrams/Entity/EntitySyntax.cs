using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Entity;

/// <summary>A relationship end: <c>||</c>, <c>|o</c>/<c>o|</c>, <c>}o</c>/<c>o{</c> or <c>}|</c>/<c>|{</c>.</summary>
public enum EntityCardinality : byte {
    /// <summary>Exactly one.</summary>
    ExactlyOne,
    /// <summary>Zero or one.</summary>
    ZeroOrOne,
    /// <summary>Zero or more.</summary>
    ZeroOrMore,
    /// <summary>One or more.</summary>
    OneOrMore,
    /// <summary><c>u</c>: the parent end, which has no symbol.</summary>
    Parent,
}

/// <summary>The keys of an attribute: <c>PK</c>, <c>FK</c> and <c>UK</c>.</summary>
[Flags]
public enum EntityKeys : byte {
    /// <summary>None.</summary>
    None = 0,
    /// <summary>Primary.</summary>
    Primary = 1,
    /// <summary>Foreign.</summary>
    Foreign = 2,
    /// <summary>Unique.</summary>
    Unique = 4,
}


// ----- side-table rows (internal storage) -----

internal struct EntityDiagramData {
    public SourceSpan Keyword;
}

internal struct EntityNodeData {
    /// <summary>The name as written, quotes included.</summary>
    public SourceSpan Name;
    /// <summary>The row of the closed subgraph that has this name now, or 0.</summary>
    public int Subgraph;
}

internal struct EntitySubgraphData {
    public SourceSpan Name;
    public SourceSpan Title;
    /// <summary>How many names the title between brackets is made of: <c>["A" B]</c> reads <c>A B</c>.</summary>
    public int TitleNames;
}

/// <summary>A named ER subgraph. Children retain declarations, directions, relationships and nested subgraphs.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EntitySubgraph : ISyntaxNode<EntitySubgraph> {
    internal EntitySubgraph(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The authored identifier without surrounding quotes.</summary>
    public SourceSpan NameSpan => Node.Data<EntitySubgraphData>().Name;
    /// <summary>The text of <see cref="NameSpan"/>.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>The authored title, or identifier when no title was supplied.</summary>
    public SourceSpan TitleSpan => Node.Data<EntitySubgraphData>().Title;
    /// <summary>The text of <see cref="TitleSpan"/>.</summary>
    public ReadOnlySpan<char> Title => Node.Document.Text(TitleSpan);
    static bool ISyntaxNode<EntitySubgraph>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EntitySubgraph;
    static EntitySubgraph ISyntaxNode<EntitySubgraph>.Create(SyntaxNode node) => new(node);
}

/// <summary>An entity written in a statement: the row, its name as written and any <c>[alias]</c>.</summary>
internal struct EntityReference {
    public int Row;
    public SourceSpan Name;
    public SourceSpan Alias;
    public bool HasAlias;
    public SourceSpan Class;
}

internal struct EntityDeclarationData {
    public EntityReference Entity;
    public bool Body;
}

internal struct EntityFieldData {
    public int Entity;
    public SourceSpan Type;
    public SourceSpan Name;
    public SourceSpan Keys;
    public SourceSpan Comment;
    public EntityKeys KeyFlags;
}

internal struct EntityRelationshipData {
    public EntityReference From;
    public EntityReference To;
    public SourceSpan Operator;
    public SourceSpan Label;
    /// <summary>The cardinality at the <c>From</c> end.</summary>
    public EntityCardinality FromCardinality;
    /// <summary>The cardinality at the <c>To</c> end.</summary>
    public EntityCardinality ToCardinality;
    public bool Identifying;
}

internal struct EntityDirectionData {
    public SourceSpan Value;
    /// <summary>The direction the statement sets.</summary>
    public DiagramDirection Direction;
}

// ----- public handles -----

/// <summary><c>erDiagram</c>. Children: entities (at first mention) and statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EntityDiagram : ISyntaxNode<EntityDiagram> {
    internal EntityDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<EntityDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The entity with this name, without quotes.</summary>
    public bool TryFindEntity(ReadOnlySpan<char> name, out EntityNode entity) {
        int row = Node.Document.FindId(name);
        bool found = row >= 0 && Node.Document.Row(row).Kind == SyntaxKind.EntityNode;
        entity = found ? new EntityNode(new SyntaxNode(Node.Document, row)) : default;
        return found;
    }

    static bool ISyntaxNode<EntityDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EntityDiagram;
    static EntityDiagram ISyntaxNode<EntityDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>An entity, unique by name (<c>A</c> and <c>"A"</c> are one entity), created at its first mention.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EntityNode : ISyntaxNode<EntityNode> {
    internal EntityNode(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The name as first written, without quotes.</summary>
    public SourceSpan NameSpan => TextForms.Inner(Node.Document, Node.Data<EntityNodeData>().Name, TextForm.Quoted);
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>How the name was delimited.</summary>
    public TextForm NameForm => TextForms.Of(Node.Document, Node.Data<EntityNodeData>().Name, TextForm.Quoted);

    static bool ISyntaxNode<EntityNode>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EntityNode;
    static EntityNode ISyntaxNode<EntityNode>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>Name[alias] [{ … }]</c>. With a body the span runs to <c>}</c> and the children are its <see cref="EntityField"/> rows.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EntityDeclaration : ISyntaxNode<EntityDeclaration> {
    internal EntityDeclaration(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The attributes written in its body, in source order.</summary>
    public SyntaxChildren<EntityField> Fields => Node.Children<EntityField>();
    private ref EntityDeclarationData Data => ref Node.Data<EntityDeclarationData>();
    /// <summary>The entity this declaration declares.</summary>
    public EntityNode Entity => new(new SyntaxNode(Node.Document, Data.Entity.Row));
    /// <summary>The name as written here, without quotes.</summary>
    public SourceSpan NameSpan => TextForms.Inner(Node.Document, Data.Entity.Name, TextForm.Quoted);
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>How the name was delimited.</summary>
    public TextForm NameForm => TextForms.Of(Node.Document, Data.Entity.Name, TextForm.Quoted);
    /// <summary>True when the alias was written.</summary>
    public bool HasAlias => Data.Entity.HasAlias;
    /// <summary>The text inside <c>[ ]</c>.</summary>
    public SourceSpan AliasSpan => Data.Entity.Alias;
    /// <summary>The text of <see cref="AliasSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Alias => Node.Document.Text(AliasSpan);
    /// <summary>True when the body was written.</summary>
    public bool HasBody => Data.Body;

    static bool ISyntaxNode<EntityDeclaration>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EntityDeclaration;
    static EntityDeclaration ISyntaxNode<EntityDeclaration>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>type name [PK|FK|UK, …] ["comment"]</c> inside an entity body. Spans are empty when a part is absent.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EntityField : ISyntaxNode<EntityField> {
    internal EntityField(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref EntityFieldData Data => ref Node.Data<EntityFieldData>();
    /// <summary>The entity whose body holds this attribute.</summary>
    public EntityNode Owner => new(new SyntaxNode(Node.Document, Data.Entity));
    /// <summary>Where <see cref="Type"/> is written in the source.</summary>
    public SourceSpan TypeSpan => Data.Type;
    /// <summary>The text of <see cref="TypeSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Type => Node.Document.Text(TypeSpan);
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>Where <see cref="Keys"/> is written in the source.</summary>
    public SourceSpan KeysSpan => Data.Keys;
    /// <summary>The value written at <see cref="KeysSpan"/>.</summary>
    public EntityKeys Keys => Data.KeyFlags;
    /// <summary>Between the quotes.</summary>
    public SourceSpan CommentSpan => Data.Comment;
    /// <summary>The text of <see cref="CommentSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Comment => Node.Document.Text(CommentSpan);
    /// <summary>True when a quoted comment was written (it may be empty).</summary>
    public bool HasComment => Data.Comment.Start > 0;

    static bool ISyntaxNode<EntityField>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EntityField;
    static EntityField ISyntaxNode<EntityField>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>From &lt;card&gt;--&lt;card&gt; To : label</c>; <c>--</c> is identifying, <c>..</c> non-identifying. <see cref="Operator"/>
/// spans both cardinalities and the line.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EntityRelationship : ISyntaxNode<EntityRelationship> {
    internal EntityRelationship(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref EntityRelationshipData Data => ref Node.Data<EntityRelationshipData>();
    /// <summary>The source entity; false for a subgraph. <see cref="FromTarget"/> is either kind.</summary>
    public bool TryGetFrom(out EntityNode from) {
        from = IsFromSubgraph ? default : new(FromTarget);
        return !IsFromSubgraph;
    }
    /// <summary>The target entity; false for a subgraph. <see cref="ToTarget"/> is either kind.</summary>
    public bool TryGetTo(out EntityNode to) {
        to = IsToSubgraph ? default : new(ToTarget);
        return !IsToSubgraph;
    }
    /// <summary>The source entity or subgraph.</summary>
    public SyntaxNode FromTarget => new(Node.Document, Data.From.Row);
    /// <summary>The target entity or subgraph.</summary>
    public SyntaxNode ToTarget => new(Node.Document, Data.To.Row);
    /// <summary>Whether the source names a subgraph rather than an entity.</summary>
    public bool IsFromSubgraph => FromTarget.Kind == SyntaxKind.EntitySubgraph;
    /// <summary>Whether the target names a subgraph rather than an entity.</summary>
    public bool IsToSubgraph => ToTarget.Kind == SyntaxKind.EntitySubgraph;
    /// <summary>Where the source's name is written in the source.</summary>
    public SourceSpan FromSpan => Data.From.Name;
    /// <summary>The source's name as written.</summary>
    public ReadOnlySpan<char> From => Node.Document.Text(FromSpan);
    /// <summary>Where the target's name is written in the source.</summary>
    public SourceSpan ToSpan => Data.To.Name;
    /// <summary>The target's name as written.</summary>
    public ReadOnlySpan<char> To => Node.Document.Text(ToSpan);
    /// <summary>Where <see cref="Operator"/> is written in the source.</summary>
    public SourceSpan OperatorSpan => Data.Operator;
    /// <summary>The text of <see cref="OperatorSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Operator => Node.Document.Text(OperatorSpan);
    /// <summary>The cardinality at the <c>From</c> end.</summary>
    public EntityCardinality FromCardinality => Data.FromCardinality;
    /// <summary>The cardinality at the <c>To</c> end.</summary>
    public EntityCardinality ToCardinality => Data.ToCardinality;
    /// <summary>True when it is identifying.</summary>
    public bool IsIdentifying => Data.Identifying;
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);

    static bool ISyntaxNode<EntityRelationship>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EntityRelationship;
    static EntityRelationship ISyntaxNode<EntityRelationship>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>direction TB|BT|LR|RL</c> in an ER diagram. The last one wins.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct EntityDirection : ISyntaxNode<EntityDirection> {
    internal EntityDirection(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The direction the statement sets.</summary>
    public DiagramDirection Direction => Node.Data<EntityDirectionData>().Direction;
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Node.Data<EntityDirectionData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);

    static bool ISyntaxNode<EntityDirection>.Accepts(SyntaxKind kind) => kind == SyntaxKind.EntityDirection;
    static EntityDirection ISyntaxNode<EntityDirection>.Create(SyntaxNode node) => new(node);
}
