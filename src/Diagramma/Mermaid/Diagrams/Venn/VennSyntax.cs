using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Venn;

internal struct VennAreaData {
    public SourceSpan Label;
    public TextForm LabelForm;
    public SourceSpan Size;
    public double SizeValue;
    public bool HasLabel, HasSize, Union;
}

internal struct VennMemberData {
    public SourceSpan Name;
    public TextForm Form;
}

internal struct VennTextData {
    public SourceSpan Id, Label;
    public TextForm IdForm, LabelForm;
    public bool HasLabel;
    /// <summary>The set or union an indented text is in, or -1 for one that names its sets.</summary>
    public int Owner;
}

/// <summary><c>venn-beta</c>. Children: an optional <see cref="Title"/>, its areas, texts and styles, as written.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct VennDiagram : ISyntaxNode<VennDiagram> {
    internal VennDiagram(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The sets and unions.</summary>
    public SyntaxChildren<VennArea> Areas => Node.Children<VennArea>();
    /// <summary>The texts.</summary>
    public SyntaxChildren<VennText> Texts => Node.Children<VennText>();
    /// <summary>The styles.</summary>
    public SyntaxChildren<VennStyle> Styles => Node.Children<VennStyle>();

    static bool ISyntaxNode<VennDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.VennDiagram;
    static VennDiagram ISyntaxNode<VennDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>set A ["label"] : size</c>, or <c>union A,B ["label"] : size</c>, which is where they overlap. Children: the names of its sets.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct VennArea : ISyntaxNode<VennArea> {
    internal VennArea(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref VennAreaData Data => ref Node.Data<VennAreaData>();
    /// <summary>Whether it is where several sets overlap.</summary>
    public bool IsUnion => Data.Union;
    /// <summary>The set's name, or those of the sets that overlap.</summary>
    public SyntaxChildren<VennMember> Members => Node.Children<VennMember>();
    /// <summary>Whether a label was written.</summary>
    public bool HasLabel => Data.HasLabel;
    /// <summary>Where <see cref="Label"/> is written in the source, without brackets and quotes.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>How <see cref="Label"/> is quoted.</summary>
    public TextForm LabelForm => Data.LabelForm;
    /// <summary>Where <see cref="Size"/> is written in the source.</summary>
    public SourceSpan SizeSpan => Data.Size;
    /// <summary>Its size, or null when none was written.</summary>
    public double? Size => Data.HasSize ? Data.SizeValue : null;

    static bool ISyntaxNode<VennArea>.Accepts(SyntaxKind kind) => kind == SyntaxKind.VennArea;
    static VennArea ISyntaxNode<VennArea>.Create(SyntaxNode node) => new(node);
}

/// <summary>A set's name in an area, text or style.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct VennMember : ISyntaxNode<VennMember> {
    internal VennMember(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Name"/> is written in the source, without quotes.</summary>
    public SourceSpan NameSpan => Node.Data<VennMemberData>().Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>How <see cref="Name"/> is quoted.</summary>
    public TextForm NameForm => Node.Data<VennMemberData>().Form;

    static bool ISyntaxNode<VennMember>.Accepts(SyntaxKind kind) => kind == SyntaxKind.VennMember;
    static VennMember ISyntaxNode<VennMember>.Create(SyntaxNode node) => new(node);
}

/// <summary>Text in an area: <c>text A,B id ["label"]</c>, or indented below the area without its names. Children: the names of its sets, if it has them.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct VennText : ISyntaxNode<VennText> {
    internal VennText(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref VennTextData Data => ref Node.Data<VennTextData>();
    /// <summary>Where <see cref="Id"/> is written in the source, without quotes.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded. It is shown when there is no label.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>How <see cref="Id"/> is quoted.</summary>
    public TextForm IdForm => Data.IdForm;
    /// <summary>Whether a label was written.</summary>
    public bool HasLabel => Data.HasLabel;
    /// <summary>Where <see cref="Label"/> is written in the source, without brackets and quotes.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(Data.Label);
    /// <summary>How <see cref="Label"/> is quoted.</summary>
    public TextForm LabelForm => Data.LabelForm;
    /// <summary>The names of the sets it is in, when it has them.</summary>
    public SyntaxChildren<VennMember> Members => Node.Children<VennMember>();

    /// <summary>The area an indented text is below.</summary>
    public bool TryGetArea(out VennArea area) {
        area = Data.Owner < 0 ? default : new VennArea(new SyntaxNode(Node.Document, Data.Owner));
        return Data.Owner >= 0;
    }

    static bool ISyntaxNode<VennText>.Accepts(SyntaxKind kind) => kind == SyntaxKind.VennText;
    static VennText ISyntaxNode<VennText>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>style A,B fill:#f00, color:#fff</c>. Children: the names of its sets, then its declarations.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct VennStyle : ISyntaxNode<VennStyle> {
    internal VennStyle(SyntaxNode node) {
        Node = node;
    }

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The set it is for, or those whose overlap it is for.</summary>
    public SyntaxChildren<VennMember> Members => Node.Children<VennMember>();
    /// <summary>What it sets.</summary>
    public SyntaxChildren<StyleDeclaration> Declarations => Node.Children<StyleDeclaration>();

    static bool ISyntaxNode<VennStyle>.Accepts(SyntaxKind kind) => kind == SyntaxKind.VennStyle;
    static VennStyle ISyntaxNode<VennStyle>.Create(SyntaxNode node) => new(node);
}
