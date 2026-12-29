using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Requirement;

/// <summary>The block keyword of a <see cref="RequirementDefinition"/>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum RequirementKind : byte {
    /// <summary>Requirement.</summary>
    Requirement,
    /// <summary>Functional requirement.</summary>
    FunctionalRequirement,
    /// <summary>Interface requirement.</summary>
    InterfaceRequirement,
    /// <summary>Performance requirement.</summary>
    PerformanceRequirement,
    /// <summary>Physical requirement.</summary>
    PhysicalRequirement,
    /// <summary>Design constraint.</summary>
    DesignConstraint,
    /// <summary>Element.</summary>
    Element,
}

/// <summary>The key of a <see cref="RequirementField"/>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum RequirementFieldKind : byte {
    /// <summary>Id.</summary>
    Id,
    /// <summary>Text.</summary>
    Text,
    /// <summary>Risk.</summary>
    Risk,
    /// <summary>Verify method.</summary>
    VerifyMethod,
    /// <summary>Type.</summary>
    Type,
    /// <summary>Doc ref.</summary>
    DocRef,
}

/// <summary>The relationship type between the two dashes of a <see cref="RequirementRelationship"/>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum RequirementRelationKind : byte {
    /// <summary>Contains.</summary>
    Contains,
    /// <summary>Copies.</summary>
    Copies,
    /// <summary>Derives.</summary>
    Derives,
    /// <summary>Satisfies.</summary>
    Satisfies,
    /// <summary>Verifies.</summary>
    Verifies,
    /// <summary>Refines.</summary>
    Refines,
    /// <summary>Traces.</summary>
    Traces,
}

// ----- side-table rows (internal storage) -----

internal struct RequirementDiagramData {
    public SourceSpan Keyword;
}

internal struct RequirementDirectionData {
    public SourceSpan Value;
}

internal struct RequirementDefinitionData {
    public SourceSpan Keyword;
    /// <summary>Without quotes.</summary>
    public SourceSpan Name;
    public SourceSpan Class;
    public RequirementKind Kind;
    public bool IsQuoted;
    public bool IsClosed;
    public bool IsDuplicate;
    /// <summary>On the first definition of a name: the row of the element of that name when this is a requirement, or the other way round; else 0.</summary>
    public int Other;
}

internal struct RequirementFieldData {
    public SourceSpan Key;
    /// <summary>Everything after the colon, trimmed (quotes kept; lowering decodes).</summary>
    public SourceSpan Value;
    public RequirementFieldKind Kind;
    public bool IsDuplicate;
}

internal struct RequirementRelationshipData {
    /// <summary>Without quotes.</summary>
    public SourceSpan Source;
    public SourceSpan Target;
    public SourceSpan Relation;
    public RequirementRelationKind Kind;
    public bool IsReversed;
}

// ----- public handles -----

/// <summary><c>requirementDiagram</c>. Children: direction, definitions, relationships and style statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RequirementDiagram : ISyntaxNode<RequirementDiagram> {
    internal RequirementDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<RequirementDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The requirement or element with this name (without quotes).</summary>
    public bool TryFindDefinition(ReadOnlySpan<char> name, out RequirementDefinition definition) {
        int row = RequirementSyntaxParser.FindDefinition(Node.Document, name);
        definition = row < 0 ? default : new RequirementDefinition(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }

    static bool ISyntaxNode<RequirementDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RequirementDiagram;
    static RequirementDiagram ISyntaxNode<RequirementDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>direction TB|TD|BT|LR|RL</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RequirementDirection : ISyntaxNode<RequirementDirection> {
    internal RequirementDirection(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Node.Data<RequirementDirectionData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>The direction the value names (<c>TB</c>, <c>BT</c>, <c>LR</c> or <c>RL</c>).</summary>
    public DiagramDirection Direction => Value switch { "BT" => DiagramDirection.BottomToTop, "LR" => DiagramDirection.LeftToRight, "RL" => DiagramDirection.RightToLeft, _ => DiagramDirection.TopToBottom };

    static bool ISyntaxNode<RequirementDirection>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RequirementDirection;
    static RequirementDirection ISyntaxNode<RequirementDirection>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>requirement name { … }</c> or any other requirement kind, or <c>element name { … }</c>, optionally <c>name:::class</c>. The span
/// runs from the keyword to the closing brace; children are its <see cref="RequirementField"/>s.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RequirementDefinition : ISyntaxNode<RequirementDefinition> {
    internal RequirementDefinition(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Every authored field, including repeated fields retained for source inspection.</summary>
    public SyntaxChildren<RequirementField> Fields => Node.Children<RequirementField>();
    private ref RequirementDefinitionData Data => ref Node.Data<RequirementDefinitionData>();
    /// <summary>Which <see cref="RequirementKind"/> this is.</summary>
    public RequirementKind Kind => Data.Kind;
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Data.Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>The name without quotes.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(Data.Name);
    /// <summary>How the name was delimited.</summary>
    public TextForm NameForm => Data.IsQuoted ? TextForm.Quoted : TextForm.Plain;
    /// <summary>The class after <c>:::</c>; empty when absent.</summary>
    public SourceSpan ClassSpan => Data.Class;
    /// <summary>The text of <see cref="ClassSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Class => Node.Document.Text(ClassSpan);
    /// <summary>True when the class was written.</summary>
    public bool HasClass => !ClassSpan.IsEmpty;
    /// <summary>True when it is element.</summary>
    public bool IsElement => Data.Kind == RequirementKind.Element;
    /// <summary>False when the source ended before the closing brace.</summary>
    public bool IsClosed => Data.IsClosed;
    /// <summary>Whether this is the first definition of its name in the requirement or element namespace.</summary>
    public bool IsEffective => !Data.IsDuplicate;

    static bool ISyntaxNode<RequirementDefinition>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RequirementDefinition;
    static RequirementDefinition ISyntaxNode<RequirementDefinition>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>key: value</c> inside a definition: id, text, risk and verifymethod for requirements, type and docref for elements.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RequirementField : ISyntaxNode<RequirementField> {
    internal RequirementField(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref RequirementFieldData Data => ref Node.Data<RequirementFieldData>();
    /// <summary>Which <see cref="RequirementFieldKind"/> this is.</summary>
    public RequirementFieldKind Kind => Data.Kind;
    /// <summary>Whether this is the first field of its kind in an effective definition.</summary>
    public bool IsEffective => !Data.IsDuplicate && !Node.Parent.Data<RequirementDefinitionData>().IsDuplicate;
    /// <summary>Where <see cref="Key"/> is written in the source.</summary>
    public SourceSpan KeySpan => Data.Key;
    /// <summary>The text of <see cref="KeySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Key => Node.Document.Text(KeySpan);
    /// <summary>The value after the colon, trimmed, without quotes.</summary>
    public SourceSpan ValueSpan => TextForms.Inner(Node.Document, Data.Value, TextForm.Quoted);
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);
    /// <summary>How the value was delimited.</summary>
    public TextForm ValueForm => TextForms.Of(Node.Document, Data.Value, TextForm.Quoted);

    static bool ISyntaxNode<RequirementField>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RequirementField;
    static RequirementField ISyntaxNode<RequirementField>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>source - relation -> target</c> or <c>target &lt;- relation - source</c>. <see cref="From"/> and <see cref="To"/> follow the
/// arrow, whichever way it was written.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct RequirementRelationship : ISyntaxNode<RequirementRelationship> {
    internal RequirementRelationship(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref RequirementRelationshipData Data => ref Node.Data<RequirementRelationshipData>();
    /// <summary>Which <see cref="RequirementRelationKind"/> this is.</summary>
    public RequirementRelationKind Kind => Data.Kind;
    /// <summary>Where <see cref="Relation"/> is written in the source.</summary>
    public SourceSpan RelationSpan => Data.Relation;
    /// <summary>The text of <see cref="RelationSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Relation => Node.Document.Text(RelationSpan);
    /// <summary>The name the arrow starts from, without quotes.</summary>
    public SourceSpan FromSpan => Data.Source;
    /// <summary>The text of <see cref="FromSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> From => Node.Document.Text(Data.Source);
    /// <summary>The name the arrow points to, without quotes.</summary>
    public SourceSpan ToSpan => Data.Target;
    /// <summary>The text of <see cref="ToSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> To => Node.Document.Text(Data.Target);
    /// <summary>True when written <c>target &lt;- relation - source</c>.</summary>
    public bool IsReversed => Data.IsReversed;

    static bool ISyntaxNode<RequirementRelationship>.Accepts(SyntaxKind kind) => kind == SyntaxKind.RequirementRelationship;
    static RequirementRelationship ISyntaxNode<RequirementRelationship>.Create(SyntaxNode node) => new(node);
}
