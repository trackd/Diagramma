using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Usecase;

/// <summary>What a <see cref="UsecaseElement"/> is.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum UsecaseElementKind : byte {
    /// <summary>An end of a relation or a name alone, which a declaration elsewhere may say more about. A use case if none does.</summary>
    Reference,
    /// <summary><c>actor A</c>.</summary>
    Actor,
    /// <summary><c>A(label)</c> or <c>"label"</c>: a use case in an ellipse.</summary>
    Ellipse,
    /// <summary><c>A[label]</c>: a use case in a rectangle.</summary>
    Rectangle,
}

/// <summary>What a <see cref="UsecaseRelation"/> says.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum UsecaseRelationKind : byte {
    /// <summary>A line, with or without an end.</summary>
    Association,
    /// <summary><c>..&gt; : include</c>.</summary>
    Include,
    /// <summary><c>..&gt; : extend</c>.</summary>
    Extend,
    /// <summary><c>--|&gt;</c>.</summary>
    Generalization,
}

internal struct UsecaseDirectionData {
    public DiagramDirection Direction;
}

internal struct UsecaseElementData {
    public SourceSpan Id, Label, Stereotype;
    public TextForm Form;
    public UsecaseElementKind Kind;
    public bool HasLabel, HasStereotype, Quoted;
}

internal struct UsecaseBoundaryData {
    public SourceSpan Id, Label;
    public TextForm Form;
    public bool HasLabel, Quoted;
}

internal struct UsecaseRelationData {
    public SourceSpan Id, Label;
    public TextForm Form;
    public UsecaseRelationKind Kind;
    public FlowchartArrowHead Start, End;
    public int Length;
    public bool HasLabel;
}

internal struct UsecaseNoteData {
    public SourceSpan Target, Text;
    public TextForm Form;
}

internal struct UsecaseJsonData {
    public SourceSpan Id, Body;
}

internal struct UsecaseMetadataData {
    public SourceSpan Key, Value;
}

internal struct UsecaseAssignmentData {
    public SourceSpan Target;
    public bool Quoted;
}

/// <summary><c>usecase-beta</c>. Children: its statements, as written.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct UsecaseDiagram : ISyntaxNode<UsecaseDiagram> {
    internal UsecaseDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The boundaries.</summary>
    public SyntaxChildren<UsecaseBoundary> Boundaries => Node.Children<UsecaseBoundary>();
    /// <summary>The relations.</summary>
    public SyntaxChildren<UsecaseRelation> Relations => Node.Children<UsecaseRelation>();

    static bool ISyntaxNode<UsecaseDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.UsecaseDiagram;
    static UsecaseDiagram ISyntaxNode<UsecaseDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>direction LR</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct UsecaseDirection : ISyntaxNode<UsecaseDirection> {
    internal UsecaseDirection(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The direction it sets.</summary>
    public DiagramDirection Direction => Node.Data<UsecaseDirectionData>().Direction;

    static bool ISyntaxNode<UsecaseDirection>.Accepts(SyntaxKind kind) => kind == SyntaxKind.UsecaseDirection;
    static UsecaseDirection ISyntaxNode<UsecaseDirection>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// A mention of an actor or use case: a declaration, or an end of a relation, which may declare one too. There can be several of
/// one id. Children: its <see cref="UsecaseMetadata"/>, then a <see cref="StyleClassReference"/> for each class.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct UsecaseElement : ISyntaxNode<UsecaseElement> {
    internal UsecaseElement(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref UsecaseElementData Data => ref Node.Data<UsecaseElementData>();
    /// <summary>What it is, as far as this mention says.</summary>
    public UsecaseElementKind Kind => Data.Kind;
    /// <summary>Where <see cref="Id"/> is written in the source, without quotes.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>Its id; of a quoted name the text, of which every character that is not a letter, digit or <c>_</c> counts as <c>_</c>.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>Whether only a label was written, in quotes, of which the id is made.</summary>
    public bool IsQuoted => Data.Quoted;
    /// <summary>Whether a label was written.</summary>
    public bool HasLabel => Data.HasLabel;
    /// <summary>Where <see cref="Label"/> is written in the source, without delimiters.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>How <see cref="Label"/> is quoted.</summary>
    public TextForm LabelForm => Data.Form;
    /// <summary>Whether a stereotype was written.</summary>
    public bool HasStereotype => Data.HasStereotype;
    /// <summary>Where <see cref="Stereotype"/> is written in the source.</summary>
    public SourceSpan StereotypeSpan => Data.Stereotype;
    /// <summary>The text between <c>&lt;&lt;</c> and <c>&gt;&gt;</c>.</summary>
    public ReadOnlySpan<char> Stereotype => Node.Document.Text(Data.Stereotype);
    /// <summary>What its metadata says.</summary>
    public SyntaxChildren<UsecaseMetadata> Metadata => Node.Children<UsecaseMetadata>();

    static bool ISyntaxNode<UsecaseElement>.Accepts(SyntaxKind kind) => kind == SyntaxKind.UsecaseElement;
    static UsecaseElement ISyntaxNode<UsecaseElement>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>systemBoundary id["title"] … end</c>. Children: its <see cref="UsecaseMetadata"/>, its classes, and the elements in it.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct UsecaseBoundary : ISyntaxNode<UsecaseBoundary> {
    internal UsecaseBoundary(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref UsecaseBoundaryData Data => ref Node.Data<UsecaseBoundaryData>();
    /// <summary>Where <see cref="Id"/> is written in the source, without quotes.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>Its id, or the quoted title it is made of.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>Whether only a title was written, in quotes, of which the id is made.</summary>
    public bool IsQuoted => Data.Quoted;
    /// <summary>Whether a title was written.</summary>
    public bool HasTitle => Data.HasLabel;
    /// <summary>Where <see cref="Title"/> is written in the source, without delimiters.</summary>
    public SourceSpan TitleSpan => Data.Label;
    /// <summary>The text of <see cref="TitleSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Title => Node.Document.Text(Data.Label);
    /// <summary>How <see cref="Title"/> is quoted.</summary>
    public TextForm TitleForm => Data.Form;
    /// <summary>What is in it.</summary>
    public SyntaxChildren<UsecaseElement> Elements => Node.Children<UsecaseElement>();

    static bool ISyntaxNode<UsecaseBoundary>.Accepts(SyntaxKind kind) => kind == SyntaxKind.UsecaseBoundary;
    static UsecaseBoundary ISyntaxNode<UsecaseBoundary>.Create(SyntaxNode node) => new(node);
}

/// <summary>A relation. Children: the two elements it joins.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct UsecaseRelation : ISyntaxNode<UsecaseRelation> {
    internal UsecaseRelation(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref UsecaseRelationData Data => ref Node.Data<UsecaseRelationData>();
    /// <summary>What it says.</summary>
    public UsecaseRelationKind Kind => Data.Kind;
    /// <summary>What is at the end it starts from.</summary>
    public FlowchartArrowHead FromEnd => Data.Start;
    /// <summary>What is at the end it goes to.</summary>
    public FlowchartArrowHead ToEnd => Data.End;
    /// <summary>How many ranks it spans at least.</summary>
    public int Length => Data.Length;
    /// <summary>Where <see cref="Id"/> is written in the source; empty when there is none.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>Its id, before the <c>@</c>.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>Whether an id was written.</summary>
    public bool HasId => !Data.Id.IsEmpty;
    /// <summary>Whether a label was written.</summary>
    public bool HasLabel => Data.HasLabel;
    /// <summary>Where <see cref="Label"/> is written in the source, without quotes.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>How <see cref="Label"/> is quoted.</summary>
    public TextForm LabelForm => Data.Form;
    /// <summary>The elements it joins, from its start.</summary>
    public SyntaxChildren<UsecaseElement> Ends => Node.Children<UsecaseElement>();

    static bool ISyntaxNode<UsecaseRelation>.Accepts(SyntaxKind kind) => kind == SyntaxKind.UsecaseRelation;
    static UsecaseRelation ISyntaxNode<UsecaseRelation>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>note for id "text"</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct UsecaseNote : ISyntaxNode<UsecaseNote> {
    internal UsecaseNote(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref UsecaseNoteData Data => ref Node.Data<UsecaseNoteData>();
    /// <summary>Where <see cref="Target"/> is written in the source.</summary>
    public SourceSpan TargetSpan => Data.Target;
    /// <summary>The id of what it is on.</summary>
    public ReadOnlySpan<char> Target => Node.Document.Text(Data.Target);
    /// <summary>Where <see cref="Text"/> is written in the source, without quotes.</summary>
    public SourceSpan TextSpan => Data.Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Text);
    /// <summary>How <see cref="Text"/> is quoted.</summary>
    public TextForm TextForm => Data.Form;

    static bool ISyntaxNode<UsecaseNote>.Accepts(SyntaxKind kind) => kind == SyntaxKind.UsecaseNote;
    static UsecaseNote ISyntaxNode<UsecaseNote>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>json id@{ … }</c>: a table of a JSON object. Children: a <see cref="StyleClassReference"/> for each class.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct UsecaseJson : ISyntaxNode<UsecaseJson> {
    internal UsecaseJson(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Node.Data<UsecaseJsonData>().Id;
    /// <summary>Its id, which is its title too.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>Where <see cref="Body"/> is written in the source.</summary>
    public SourceSpan BodySpan => Node.Data<UsecaseJsonData>().Body;
    /// <summary>The object, in braces.</summary>
    public ReadOnlySpan<char> Body => Node.Document.Text(BodySpan);

    static bool ISyntaxNode<UsecaseJson>.Accepts(SyntaxKind kind) => kind == SyntaxKind.UsecaseJson;
    static UsecaseJson ISyntaxNode<UsecaseJson>.Create(SyntaxNode node) => new(node);
}

/// <summary>One <c>key: value</c> of an <c>@{ … }</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct UsecaseMetadata : ISyntaxNode<UsecaseMetadata> {
    internal UsecaseMetadata(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Key"/> is written in the source, without quotes.</summary>
    public SourceSpan KeySpan => Node.Data<UsecaseMetadataData>().Key;
    /// <summary>The text of <see cref="KeySpan"/>.</summary>
    public ReadOnlySpan<char> Key => Node.Document.Text(KeySpan);
    /// <summary>Where <see cref="Value"/> is written in the source, without quotes.</summary>
    public SourceSpan ValueSpan => Node.Data<UsecaseMetadataData>().Value;
    /// <summary>The text of <see cref="ValueSpan"/>.</summary>
    public ReadOnlySpan<char> Value => Node.Document.Text(ValueSpan);

    static bool ISyntaxNode<UsecaseMetadata>.Accepts(SyntaxKind kind) => kind == SyntaxKind.UsecaseMetadata;
    static UsecaseMetadata ISyntaxNode<UsecaseMetadata>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>id@{ … }</c>: metadata of something that is declared elsewhere. Children: its metadata.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct UsecaseAssignment : ISyntaxNode<UsecaseAssignment> {
    internal UsecaseAssignment(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Target"/> is written in the source, without quotes.</summary>
    public SourceSpan TargetSpan => Node.Data<UsecaseAssignmentData>().Target;
    /// <summary>The id of an actor, use case, boundary or relation.</summary>
    public ReadOnlySpan<char> Target => Node.Document.Text(TargetSpan);
    /// <summary>What it says.</summary>
    public SyntaxChildren<UsecaseMetadata> Metadata => Node.Children<UsecaseMetadata>();

    static bool ISyntaxNode<UsecaseAssignment>.Accepts(SyntaxKind kind) => kind == SyntaxKind.UsecaseAssignment;
    static UsecaseAssignment ISyntaxNode<UsecaseAssignment>.Create(SyntaxNode node) => new(node);
}
