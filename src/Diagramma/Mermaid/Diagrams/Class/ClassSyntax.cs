using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Class;

/// <summary>What one end of a relation is drawn with: <c>&lt;|</c>/<c>|&gt;</c>, <c>*</c>, <c>o</c>, <c>&lt;</c>/<c>&gt;</c> or <c>()</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum ClassRelationEnd : byte {
    /// <summary>None.</summary>
    None,
    /// <summary>Inheritance.</summary>
    Inheritance,
    /// <summary>Composition.</summary>
    Composition,
    /// <summary>Aggregation.</summary>
    Aggregation,
    /// <summary>Arrow.</summary>
    Arrow,
    /// <summary>Lollipop.</summary>
    Lollipop,
}

/// <summary>A relation's line: <c>--</c> or <c>..</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum ClassLineStyle : byte {
    /// <summary>Solid.</summary>
    Solid,
    /// <summary>Dashed.</summary>
    Dashed,
}

/// <summary>A member's visibility prefix: <c>+</c>, <c>-</c>, <c>#</c> or <c>~</c>.</summary>
public enum ClassMemberVisibility : byte {
    /// <summary>None.</summary>
    None,
    /// <summary>Public.</summary>
    Public,
    /// <summary>Private.</summary>
    Private,
    /// <summary>Protected.</summary>
    Protected,
    /// <summary>Package.</summary>
    Package,
}

/// <summary>Whether a member is an attribute or a method (it has parentheses).</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum ClassMemberKind : byte {
    /// <summary>Attribute.</summary>
    Attribute,
    /// <summary>Method.</summary>
    Method,
}

/// <summary>A trailing <c>$</c> (static) or <c>*</c> (abstract).</summary>
public enum ClassMemberClassifier : byte {
    /// <summary>None.</summary>
    None,
    /// <summary>Static.</summary>
    Static,
    /// <summary>Abstract.</summary>
    Abstract,
}


// ----- side-table rows (internal storage) -----

internal struct ClassDiagramData {
    public SourceSpan Keyword;
}

internal struct ClassNodeData {
    public SourceSpan Id;
    /// <summary>The first mention that makes it a class; default when only lollipops (<c>A --() Id</c>) name it.</summary>
    public SourceSpan Class;

    /// <summary>Whether something names it as a class: the interface at the end of a lollipop is none.</summary>
    public readonly bool IsClass => Class.End > 0;
}

/// <summary>A class written in a statement: the row, its id and any <c>~generic~</c> written with it.</summary>
internal struct ClassReference {
    public int Row;
    public SourceSpan Id;
    public SourceSpan Generics;
}

internal struct ClassDeclarationData {
    public ClassReference Owner;
    public SourceSpan Label;
    public bool HasLabel;
    public bool Body;
}

internal struct ClassMemberData {
    public ClassReference Owner;
    public SourceSpan Text;
    public SourceSpan Name;
    public SourceSpan Parameters;
    public SourceSpan ReturnType;
    /// <summary>The visibility prefix, or <see cref="ClassMemberVisibility.None"/>.</summary>
    public ClassMemberVisibility Visibility;
    public ClassMemberKind Kind;
    /// <summary>The <c>$</c> (static) or <c>*</c> (abstract) suffix, or <see cref="ClassMemberClassifier.None"/>.</summary>
    public ClassMemberClassifier Classifier;
    /// <summary>Written as <c>Class : member</c> rather than inside a body.</summary>
    public bool Statement;
}

internal struct ClassAnnotationData {
    public ClassReference Owner;
    public SourceSpan Name;
}

internal struct ClassRelationData {
    public ClassReference From;
    public ClassReference To;
    public SourceSpan Operator;
    public SourceSpan FromCardinality;
    public SourceSpan ToCardinality;
    public SourceSpan Label;
    /// <summary>The marker at the <c>From</c> end.</summary>
    public ClassRelationEnd FromEnd;
    /// <summary>The marker at the <c>To</c> end.</summary>
    public ClassRelationEnd ToEnd;
    /// <summary>Whether the line is solid or dashed.</summary>
    public ClassLineStyle Line;

    /// <summary>Whether the <c>From</c> end names the interface of a lollipop. A marker at the other end makes both ends classes.</summary>
    public readonly bool IsFromInterface => FromEnd == ClassRelationEnd.Lollipop && ToEnd == ClassRelationEnd.None;
    /// <summary>Whether the <c>To</c> end names the interface of a lollipop.</summary>
    public readonly bool IsToInterface => ToEnd == ClassRelationEnd.Lollipop && FromEnd == ClassRelationEnd.None;
}

internal struct ClassNoteData {
    public SourceSpan Target;
    public SourceSpan Text;
    public bool Block;
}

internal struct ClassNamespaceData {
    public SourceSpan Name;
    public SourceSpan Label;
    public bool InvalidBody;
}

internal struct ClassDirectionData {
    public SourceSpan Value;
    /// <summary>The direction the statement sets.</summary>
    public DiagramDirection Direction;
}

internal struct ClassReferenceStatementData {
    public SourceSpan Name;
    public SourceSpan Generics;
}

// ----- public handles -----

/// <summary>A bare class name statement at diagram scope, consumed without declaring or updating a class.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ClassReferenceStatement : ISyntaxNode<ClassReferenceStatement> {
    internal ClassReferenceStatement(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ClassReferenceStatementData Data => ref Node.Data<ClassReferenceStatementData>();
    /// <summary>The authored name without surrounding backticks; whitespace remains as written.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The undecoded text of <see cref="NameSpan"/>.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>Whether a generic clause is written, including an explicitly empty clause.</summary>
    public bool HasGenerics => Data.Generics.Start > 0;
    /// <summary>The text between the generic tildes, or an empty span when omitted.</summary>
    public SourceSpan GenericsSpan => Data.Generics;
    /// <summary>The undecoded text of <see cref="GenericsSpan"/>.</summary>
    public ReadOnlySpan<char> Generics => Node.Document.Text(GenericsSpan);
    static bool ISyntaxNode<ClassReferenceStatement>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ClassReferenceStatement;
    static ClassReferenceStatement ISyntaxNode<ClassReferenceStatement>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>classDiagram</c> or <c>classDiagram-v2</c>. Children: classes (at first mention), namespaces and statements in source order.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ClassDiagram : ISyntaxNode<ClassDiagram> {
    internal ClassDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<ClassDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The class created by a declaration or defining mention; bare reference statements do not register a class.</summary>
    public bool TryFindClass(ReadOnlySpan<char> id, out ClassNode node) {
        int row = ClassNames.Find(Node.Document, id, literal: true);
        node = row < 0 ? default : new ClassNode(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }

    static bool ISyntaxNode<ClassDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ClassDiagram;
    static ClassDiagram ISyntaxNode<ClassDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// A class, unique by id, created at its first defining mention as a child of the open namespace or the diagram and spanning that
/// mention. A later defining mention inside a namespace updates its owner; diagram-scope mentions do not detach it. Its label,
/// generics, annotations and members come from the statements that name it, in source order.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ClassNode : ISyntaxNode<ClassNode> {
    internal ClassNode(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Node.Data<ClassNodeData>().Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);

    /// <summary>The namespace that contains this class, if any.</summary>
    public bool TryGetNamespace(out ClassNamespace ns) {
        SyntaxNode parent = Node.Parent;
        bool found = parent.Is<ClassNamespace>();
        ns = found ? new ClassNamespace(parent) : default;
        return found;
    }

    static bool ISyntaxNode<ClassNode>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ClassNode;
    static ClassNode ISyntaxNode<ClassNode>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>class Id[~T~]["label"] [&lt;&lt;annotation&gt;&gt;] [{ … }]</c>. With a body the span runs to <c>}</c> and the children are its
/// <see cref="ClassMember"/> and <see cref="ClassAnnotation"/> rows; <c>:::name</c> adds a <see cref="StyleClassReference"/>.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ClassDeclaration : ISyntaxNode<ClassDeclaration> {
    internal ClassDeclaration(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The inline annotation and annotation lines written in its body, in source order.</summary>
    public SyntaxChildren<ClassAnnotation> Annotations => Node.Children<ClassAnnotation>();
    /// <summary>The members written in its body, in source order.</summary>
    public SyntaxChildren<ClassMember> Members => Node.Children<ClassMember>();
    private ref ClassDeclarationData Data => ref Node.Data<ClassDeclarationData>();
    /// <summary>The class this belongs to.</summary>
    public ClassNode Owner => new(new SyntaxNode(Node.Document, Data.Owner.Row));
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Owner.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>The text between <c>~</c> and <c>~</c>; empty when none was written.</summary>
    public SourceSpan GenericsSpan => Data.Owner.Generics;
    /// <summary>The text of <see cref="GenericsSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Generics => Node.Document.Text(GenericsSpan);
    /// <summary>True when the generics was written.</summary>
    public bool HasGenerics => !GenericsSpan.IsEmpty;
    /// <summary>True when the label was written.</summary>
    public bool HasLabel => Data.HasLabel;
    /// <summary>The text inside <c>[ ]</c>, without quote and optional Markdown delimiters.</summary>
    public SourceSpan LabelSpan => TextForms.Inner(Node.Document, Data.Label, TextForm.Quoted | TextForm.Markdown);
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>How the label was delimited.</summary>
    public TextForm LabelForm => TextForms.Of(Node.Document, Data.Label, TextForm.Quoted | TextForm.Markdown);
    /// <summary>True when the body was written.</summary>
    public bool HasBody => Data.Body;

    static bool ISyntaxNode<ClassDeclaration>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ClassDeclaration;
    static ClassDeclaration ISyntaxNode<ClassDeclaration>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// An attribute or method, inside a body or as <c>Class : member</c>. <see cref="TextSpan"/> is the whole member;
/// <see cref="NameSpan"/> excludes visibility and classifier (for a method, the text before <c>(</c>).
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ClassMember : ISyntaxNode<ClassMember> {
    internal ClassMember(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ClassMemberData Data => ref Node.Data<ClassMemberData>();
    /// <summary>The class this belongs to.</summary>
    public ClassNode Owner => new(new SyntaxNode(Node.Document, Data.Owner.Row));
    /// <summary>Where <see cref="Text"/> is written in the source.</summary>
    public SourceSpan TextSpan => Data.Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Text);
    /// <summary>Where <see cref="Name"/> is written in the source.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>Where <see cref="Parameters"/> is written in the source.</summary>
    public SourceSpan ParametersSpan => Data.Parameters;
    /// <summary>The text of <see cref="ParametersSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Parameters => Node.Document.Text(ParametersSpan);
    /// <summary>Where <see cref="ReturnType"/> is written in the source.</summary>
    public SourceSpan ReturnTypeSpan => Data.ReturnType;
    /// <summary>The text of <see cref="ReturnTypeSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> ReturnType => Node.Document.Text(ReturnTypeSpan);
    /// <summary>The visibility prefix, or <see cref="ClassMemberVisibility.None"/>.</summary>
    public ClassMemberVisibility Visibility => Data.Visibility;
    /// <summary>Which <see cref="ClassMemberKind"/> this is.</summary>
    public ClassMemberKind Kind => Data.Kind;
    /// <summary>The <c>$</c> (static) or <c>*</c> (abstract) suffix, or <see cref="ClassMemberClassifier.None"/>.</summary>
    public ClassMemberClassifier Classifier => Data.Classifier;

    static bool ISyntaxNode<ClassMember>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ClassMember;
    static ClassMember ISyntaxNode<ClassMember>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>&lt;&lt;name&gt;&gt;</c>, inline after a class declaration, inside a body,
/// as <c>&lt;&lt;name&gt;&gt; Class</c> or as <c>Class : &lt;&lt;name&gt;&gt;</c>.
/// The standalone form requires an existing class and is only allowed at diagram scope.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ClassAnnotation : ISyntaxNode<ClassAnnotation> {
    internal ClassAnnotation(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The class this belongs to.</summary>
    public ClassNode Owner => new(new SyntaxNode(Node.Document, Node.Data<ClassAnnotationData>().Owner.Row));
    /// <summary>Where <see cref="Name"/> is written in the source, excluding delimiter whitespace for inline and standalone forms.</summary>
    public SourceSpan NameSpan => Node.Data<ClassAnnotationData>().Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);

    static bool ISyntaxNode<ClassAnnotation>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ClassAnnotation;
    static ClassAnnotation ISyntaxNode<ClassAnnotation>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>From ["card"] op ["card"] To [: label]</c>. Each end has its own marker (<see cref="FromEnd"/>, <see cref="ToEnd"/>);
/// cardinality spans exclude quotes and are empty when absent.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ClassRelation : ISyntaxNode<ClassRelation> {
    internal ClassRelation(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ClassRelationData Data => ref Node.Data<ClassRelationData>();
    /// <summary>The value written at <see cref="FromSpan"/>.</summary>
    public ClassNode From => new(new SyntaxNode(Node.Document, Data.From.Row));
    /// <summary>The value written at <see cref="ToSpan"/>.</summary>
    public ClassNode To => new(new SyntaxNode(Node.Document, Data.To.Row));
    /// <summary>Where <see cref="From"/> is written in the source.</summary>
    public SourceSpan FromSpan => Data.From.Id;
    /// <summary>Where <see cref="To"/> is written in the source.</summary>
    public SourceSpan ToSpan => Data.To.Id;
    /// <summary>Where <see cref="Operator"/> is written in the source.</summary>
    public SourceSpan OperatorSpan => Data.Operator;
    /// <summary>The text of <see cref="OperatorSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Operator => Node.Document.Text(OperatorSpan);
    /// <summary>The marker at the <c>From</c> end.</summary>
    public ClassRelationEnd FromEnd => Data.FromEnd;
    /// <summary>The marker at the <c>To</c> end.</summary>
    public ClassRelationEnd ToEnd => Data.ToEnd;
    /// <summary>Whether the line is solid or dashed.</summary>
    public ClassLineStyle Line => Data.Line;
    /// <summary>True when it is two way.</summary>
    public bool IsTwoWay => Data.FromEnd != ClassRelationEnd.None && Data.ToEnd != ClassRelationEnd.None;
    /// <summary>Where <see cref="FromCardinality"/> is written in the source.</summary>
    public SourceSpan FromCardinalitySpan => Data.FromCardinality;
    /// <summary>The text of <see cref="FromCardinalitySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> FromCardinality => Node.Document.Text(FromCardinalitySpan);
    /// <summary>True when a quoted cardinality was written at the <c>From</c> end.</summary>
    public bool HasFromCardinality => Data.FromCardinality.Start > 0;
    /// <summary>Where <see cref="ToCardinality"/> is written in the source.</summary>
    public SourceSpan ToCardinalitySpan => Data.ToCardinality;
    /// <summary>The text of <see cref="ToCardinalitySpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> ToCardinality => Node.Document.Text(ToCardinalitySpan);
    /// <summary>True when a quoted cardinality was written at the <c>To</c> end.</summary>
    public bool HasToCardinality => Data.ToCardinality.Start > 0;
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>True when it has a label that is not empty.</summary>
    public bool HasLabel => !Data.Label.IsEmpty;

    static bool ISyntaxNode<ClassRelation>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ClassRelation;
    static ClassRelation ISyntaxNode<ClassRelation>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>note for Class "text"</c> (the text may run over several lines) or a floating <c>note "text"</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ClassNote : ISyntaxNode<ClassNote> {
    internal ClassNote(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ClassNoteData Data => ref Node.Data<ClassNoteData>();
    /// <summary>True when the target was written.</summary>
    public bool HasTarget => !Data.Target.IsEmpty;
    /// <summary>Where <see cref="Target"/> is written in the source.</summary>
    public SourceSpan TargetSpan => Data.Target;
    /// <summary>The text of <see cref="TargetSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Target => Node.Document.Text(TargetSpan);
    /// <summary>Between the quotes.</summary>
    public SourceSpan TextSpan => Data.Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Text);

    /// <summary>The class the note is attached to; false for a floating note.</summary>
    public bool TryGetTarget(out ClassNode target) {
        int row = HasTarget ? ClassNames.Find(Node.Document, Data.Target) : -1;
        target = row < 0 ? default : new ClassNode(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }

    static bool ISyntaxNode<ClassNote>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ClassNote;
    static ClassNote ISyntaxNode<ClassNote>.Create(SyntaxNode node) => new(node);
}

/// <summary>A written <c>namespace Name["caption"] { … }</c> declaration, with an optional caption.
/// Dotted names and reopened declarations share logical pixel containers; each declaration retains its own source span.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ClassNamespace : ISyntaxNode<ClassNamespace> {
    internal ClassNamespace(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where the authored namespace path is written, excluding backtick delimiters.</summary>
    public SourceSpan NameSpan => Node.Data<ClassNamespaceData>().Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>The name delimiter: plain identifier words or backticks that preserve whitespace.</summary>
    public TextForm NameForm => ClassNames.Literal(Node.Document, NameSpan) ? TextForm.Backtick : TextForm.Plain;
    /// <summary>True when a quoted caption was written after the name.</summary>
    public bool HasLabel => Node.Data<ClassNamespaceData>().Label.Start > 0;
    /// <summary>The caption without its quote and optional Markdown delimiters; empty when none was written.</summary>
    public SourceSpan LabelSpan => TextForms.Inner(Node.Document, Node.Data<ClassNamespaceData>().Label, TextForm.Quoted | TextForm.Markdown);
    /// <summary>The undecoded text of <see cref="LabelSpan"/>.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>How the caption was delimited, including explicit Markdown backticks.</summary>
    public TextForm LabelForm => TextForms.Of(Node.Document, Node.Data<ClassNamespaceData>().Label, TextForm.Quoted | TextForm.Markdown);

    static bool ISyntaxNode<ClassNamespace>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ClassNamespace;
    static ClassNamespace ISyntaxNode<ClassNamespace>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>direction TB|BT|LR|RL</c> in a class diagram. The last one wins.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ClassDirection : ISyntaxNode<ClassDirection> {
    internal ClassDirection(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The direction the statement sets.</summary>
    public DiagramDirection Direction => Node.Data<ClassDirectionData>().Direction;
    /// <summary>Where <see cref="Value"/> is written in the source.</summary>
    public SourceSpan ValueSpan => Node.Data<ClassDirectionData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);

    static bool ISyntaxNode<ClassDirection>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ClassDirection;
    static ClassDirection ISyntaxNode<ClassDirection>.Create(SyntaxNode node) => new(node);
}
