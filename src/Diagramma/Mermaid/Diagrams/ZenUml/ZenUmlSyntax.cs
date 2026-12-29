using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>The symbol of a participant in a ZenUML diagram.</summary>
public enum ZenUmlParticipantKind : byte {
    /// <summary>A box with the name.</summary>
    Participant,
    /// <summary>A person.</summary>
    Actor,
    /// <summary>What others talk to, such as a screen.</summary>
    Boundary,
    /// <summary>What decides or steers.</summary>
    Control,
    /// <summary>A thing with data.</summary>
    Entity,
    /// <summary>A database.</summary>
    Database,
    /// <summary>Several of the same kind.</summary>
    Collections,
    /// <summary>A queue.</summary>
    Queue,
    /// <summary>Who makes the calls that name no caller.</summary>
    Starter,
    /// <summary>A service in the cloud.</summary>
    Cloud,
}

/// <summary>Typed ZenUML statement alternatives.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum ZenUmlStatementKind : byte {
    /// <summary>Sync.</summary>
    Sync,
    /// <summary>Async.</summary>
    Async,
    /// <summary>Create.</summary>
    Create,
    /// <summary>Return.</summary>
    Return,
    /// <summary>Fragment.</summary>
    Fragment,
    /// <summary>Reference.</summary>
    Reference,
    /// <summary>Divider.</summary>
    Divider,
}

/// <summary>Typed ZenUML fragment alternatives.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum ZenUmlFragmentKind : byte {
    /// <summary>None.</summary>
    None,
    /// <summary>Alt.</summary>
    Alt,
    /// <summary>Loop.</summary>
    Loop,
    /// <summary>Opt.</summary>
    Opt,
    /// <summary>Par.</summary>
    Par,
    /// <summary>Try.</summary>
    Try,
    /// <summary>Critical.</summary>
    Critical,
    /// <summary>Section.</summary>
    Section,
}

/// <summary>Typed ZenUML section alternatives.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum ZenUmlSectionKind : byte {
    /// <summary>If.</summary>
    If,
    /// <summary>ElseIf.</summary>
    ElseIf,
    /// <summary>Else.</summary>
    Else,
    /// <summary>While.</summary>
    While,
    /// <summary>For.</summary>
    For,
    /// <summary>ForEach.</summary>
    ForEach,
    /// <summary>Loop.</summary>
    Loop,
    /// <summary>Opt.</summary>
    Opt,
    /// <summary>Par.</summary>
    Par,
    /// <summary>Try.</summary>
    Try,
    /// <summary>Catch.</summary>
    Catch,
    /// <summary>Finally.</summary>
    Finally,
    /// <summary>Critical.</summary>
    Critical,
    /// <summary>Section.</summary>
    Section,
    /// <summary>Frame.</summary>
    Frame,
}

internal struct ZenUmlDiagramData {
    public SourceSpan Keyword;
    public int Starter;
    public bool HasImplicitStarter;
}
internal struct ZenUmlParticipantData {
    public SourceSpan Name, Instance, Shortcode, Label, Annotator, Stereotype, Color, WidthSpan, Starter;
    public int Canonical, Definition, Group, CreatedBy, LabelOwner;
    public float Width;
    public ZenUmlParticipantKind Kind;
    public bool Explicit;
}
internal struct ZenUmlGroupData {
    public SourceSpan Label, Color;
    public int LabelStart, LabelCount;
}
internal struct ZenUmlGroupLabelData {
    public SourceSpan Span, Value;
}
internal struct ZenUmlStatementData {
    /// <summary>The label as written; a creation's is the type after <c>new</c>, which <see cref="ZenUmlStatement.LabelSpan"/> leaves out.</summary>
    public SourceSpan Label;
    public SourceSpan Method, Arguments, Assignee, AssigneeType, Comment, AdditionalComment;
    public int From, To, ChainStart, ChainCount;
    public ZenUmlStatementKind Kind;
    public ZenUmlFragmentKind Fragment;
    public bool ExplicitArrow;
    /// <summary>A call with braces behind it, though they may hold nothing.</summary>
    public bool HasBlock;
    public readonly SourceSpan CommentSource => AdditionalComment.IsEmpty ? Comment : SourceSpan.FromBounds(Comment.Start, AdditionalComment.End);
}
/// <summary>One call of a chain (`one(a).two(b)`); a chain stores all of its calls in source order.</summary>
internal struct ZenUmlCallPartData {
    public SourceSpan Name, Arguments;
}
internal struct ZenUmlSectionData {
    public SourceSpan Label, Keyword;
    public ZenUmlSectionKind Kind;
}
internal struct ZenUmlReferenceData {
    public SourceSpan Name;
    public int Participant;
}

/// <summary>A ZenUML document. Its typed statements preserve nesting and original source ownership.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ZenUmlDiagram : ISyntaxNode<ZenUmlDiagram> {
    internal ZenUmlDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>All participant mentions and declarations in source order.</summary>
    public SyntaxDescendants<ZenUmlParticipant> Participants => Node.Descendants<ZenUmlParticipant>();
    /// <summary>Top-level statements.</summary>
    public SyntaxChildren<ZenUmlStatement> Statements => Node.Children<ZenUmlStatement>();
    /// <summary>Participant groups.</summary>
    public SyntaxDescendants<ZenUmlGroup> Groups => Node.Descendants<ZenUmlGroup>();
    /// <summary>True when a top-level call has an implicit external caller.</summary>
    public bool HasImplicitStarter => Node.Data<ZenUmlDiagramData>().HasImplicitStarter;
    /// <summary>The explicitly declared starter; false when none was declared.</summary>
    public bool TryGetStarter(out ZenUmlParticipant starter) {
        int row = Node.Data<ZenUmlDiagramData>().Starter;
        starter = row >= 0 ? new(new(Node.Document, row)) : default;
        return row >= 0;
    }
    static bool ISyntaxNode<ZenUmlDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ZenUmlDiagram;
    static ZenUmlDiagram ISyntaxNode<ZenUmlDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>A declaration or mention. Canonical identity is the first mention; effective declaration fields are source-backed.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ZenUmlParticipant : ISyntaxNode<ZenUmlParticipant> {
    internal ZenUmlParticipant(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ZenUmlParticipantData Data => ref Node.Data<ZenUmlParticipantData>();
    private ref ZenUmlParticipantData Identity => ref Node.Document.Table<ZenUmlParticipantData>().Items[Node.Document.Row(Data.Canonical).Payload];
    private ref ZenUmlParticipantData Effective => ref Node.Document.Table<ZenUmlParticipantData>().Items[Node.Document.Row(Identity.Definition).Payload];
    /// <summary>The original name span, without quote delimiters.</summary>
    public SourceSpan NameSpan => Data.Name;
    /// <summary>The name as written.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>The effective label span, or the effective name when no alias was supplied.</summary>
    public SourceSpan LabelSpan => Effective.Label.Start == 0 ? Effective.Name : Effective.Label;
    internal SourceSpan LabelInstanceSpan => Effective.Label.Start == 0 ? Effective.Instance : default;
    /// <summary>The effective label as written.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>The decoded identity, including instance-qualified creations. Raw components remain in <see cref="NameSpan"/> and <see cref="InstanceSpan"/>; incomplete quoted payloads remain literal.</summary>
    public string GetNameText() => ZenUmlText.Identity(Node.Document, NameSpan, InstanceSpan);
    /// <summary>The original assignment name for an instance-qualified creation, or an empty span.</summary>
    public SourceSpan InstanceSpan => Data.Instance;
    /// <summary>The text of <see cref="InstanceSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Instance => Node.Document.Text(InstanceSpan);
    /// <summary>The first shortcode prefix for this identity, including brackets.</summary>
    public SourceSpan ShortcodeSpan => Identity.Shortcode;
    /// <summary>The source-backed shortcode name, without brackets.</summary>
    public ReadOnlySpan<char> Shortcode => ShortcodeSpan.IsEmpty ? default : Node.Document.Text(ShortcodeSpan)[1..^1].Trim();
    /// <summary>The normalized display label, preserving literal incomplete quoted tokens.</summary>
    public string GetLabelText() => Effective.Label.Start == 0
        ? ZenUmlText.Identity(Node.Document, Effective.Name, Effective.Instance) : ZenUmlText.Decode(Node.Document, LabelSpan);
    /// <summary>The first mention of this identity.</summary>
    public ZenUmlParticipant Canonical => new(new(Node.Document, Data.Canonical));
    /// <summary>True for the first mention of this identity.</summary>
    public bool IsCanonical => Data.Canonical == Node.Index;
    /// <summary>The effective kind.</summary>
    public ZenUmlParticipantKind Kind => Effective.Kind;
    /// <summary>Whether the identity was explicitly declared.</summary>
    public bool IsExplicit => Effective.Explicit;
    /// <summary>Whether this source occurrence is a declaration rather than a mention.</summary>
    public bool IsDeclaration => Data.Explicit;
    /// <summary>Whether the identity has been explicitly marked as a starter, independently of its visual kind.</summary>
    public bool IsStarter => Effective.Starter.Start > 0;
    /// <summary>The effective starter marker, without its at sign.</summary>
    public SourceSpan StarterSpan => Effective.Starter;
    /// <summary>The text of <see cref="StarterSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Starter => Node.Document.Text(StarterSpan);
    /// <summary>The source annotator, without its at sign.</summary>
    public SourceSpan AnnotatorSpan => Effective.Annotator;
    /// <summary>The text of <see cref="AnnotatorSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Annotator => Node.Document.Text(AnnotatorSpan);
    /// <summary>The source stereotype, without its angle brackets.</summary>
    public SourceSpan StereotypeSpan => Effective.Stereotype;
    /// <summary>The text of <see cref="StereotypeSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Stereotype => Node.Document.Text(StereotypeSpan);
    /// <summary>The source color.</summary>
    public SourceSpan ColorSpan => Effective.Color;
    /// <summary>The text of <see cref="ColorSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Color => Node.Document.Text(ColorSpan);
    /// <summary>The explicit width, if any.</summary>
    public float? Width => Effective.Width > 0 ? Effective.Width : null;
    /// <summary>The source token that supplied the effective width.</summary>
    public SourceSpan WidthSpan => Effective.WidthSpan;
    /// <summary>The effective participant group; false outside a group.</summary>
    public bool TryGetGroup(out ZenUmlGroup group) {
        int row = Effective.Group;
        group = row >= 0 ? new(new(Node.Document, row)) : default;
        return row >= 0;
    }
    /// <summary>The statement that creates it; false when none does.</summary>
    public bool TryGetCreation(out ZenUmlStatement creation) {
        int row = Identity.CreatedBy;
        creation = row >= 0 ? new(new(Node.Document, row)) : default;
        return row >= 0;
    }
    static bool ISyntaxNode<ZenUmlParticipant>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ZenUmlParticipant;
    static ZenUmlParticipant ISyntaxNode<ZenUmlParticipant>.Create(SyntaxNode node) => new(node);
}

/// <summary>A named group of participants.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ZenUmlGroup : ISyntaxNode<ZenUmlGroup> {
    internal ZenUmlGroup(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ZenUmlGroupData Data => ref Node.Data<ZenUmlGroupData>();
    /// <summary>The original region spanning the label parts. It can include header syntax between parts.</summary>
    public SourceSpan LabelSpan => Data.Label;
    /// <summary>The original source region spanning the label parts.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>The normalized display label, preserving literal incomplete quoted tokens.</summary>
    public string GetLabelText() => ZenUmlText.GroupLabel(Node.Document, Data.LabelStart, Data.LabelCount);
    /// <summary>The source-backed pieces that form the group label, in order.</summary>
    public ZenUmlGroupLabelParts LabelParts => new(Node.Document, Data.LabelStart, Data.LabelCount);
    /// <summary>The authored hex color, empty when it is no hex color.</summary>
    public SourceSpan ColorSpan => Node.Data<ZenUmlGroupData>().Color;
    /// <summary>The text of <see cref="ColorSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Color => Node.Document.Text(ColorSpan);
    static bool ISyntaxNode<ZenUmlGroup>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ZenUmlGroup;
    static ZenUmlGroup ISyntaxNode<ZenUmlGroup>.Create(SyntaxNode node) => new(node);
}

/// <summary>A source-backed call, message, fragment, reference or divider.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ZenUmlStatement : ISyntaxNode<ZenUmlStatement> {
    internal ZenUmlStatement(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref ZenUmlStatementData Data => ref Node.Data<ZenUmlStatementData>();
    /// <summary>The statement kind.</summary>
    public ZenUmlStatementKind Kind => Data.Kind;
    /// <summary>The fragment kind, when applicable.</summary>
    public ZenUmlFragmentKind Fragment => Data.Fragment;
    /// <summary>The sender; false for the implicit caller.</summary>
    public bool TryGetFrom(out ZenUmlParticipant from) {
        int row = Data.From;
        from = row >= 0 ? new(new(Node.Document, row)) : default;
        return row >= 0;
    }
    /// <summary>The receiver; false for the implicit caller.</summary>
    public bool TryGetTo(out ZenUmlParticipant to) {
        int row = Data.To;
        to = row >= 0 ? new(new(Node.Document, row)) : default;
        return row >= 0;
    }
    /// <summary>The original label source.</summary>
    public SourceSpan LabelSpan => Data.Kind == ZenUmlStatementKind.Create ? default : Data.Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>The decoded label or trimmed condition, materialized on request.</summary>
    public string GetLabelText() => Kind == ZenUmlStatementKind.Fragment ? ZenUmlText.DecoratedLabel(Node.Document, LabelSpan) : ZenUmlText.Label(Node.Document, LabelSpan);
    /// <summary>The original method source. For a chain such as <c>one(a).two(b)</c> it runs from the first method name to the last.</summary>
    public SourceSpan MethodSpan => Data.Method;
    /// <summary>The text of <see cref="MethodSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Method => Node.Document.Text(MethodSpan);
    /// <summary>The decoded method name, or literal payload of an incomplete quoted token. A chain includes the calls before the last one.</summary>
    public string GetMethodText() => Data.ChainCount > 0 ? ZenUmlText.Chain(Node.Document, Data.ChainStart, Data.ChainCount) : ZenUmlText.Decorated(Node.Document, MethodSpan, ZenUmlShortcodes.Before(Node.Document, MethodSpan), false);
    /// <summary>The original arguments source; for a chain, the arguments of its last call.</summary>
    public SourceSpan ArgumentsSpan => Data.Arguments;
    /// <summary>Arguments without exterior white space; <see cref="ArgumentsSpan"/> retains their full source.</summary>
    public ReadOnlySpan<char> Arguments => Node.Document.Text(ArgumentsSpan).Trim();
    /// <summary>The original assignment target.</summary>
    public SourceSpan AssigneeSpan => Data.Assignee;
    /// <summary>The text of <see cref="AssigneeSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Assignee => Node.Document.Text(AssigneeSpan);
    /// <summary>The decoded assignment target, materialized on request. The original spelling remains in <see cref="AssigneeSpan"/>.</summary>
    public string GetAssigneeText() => ZenUmlText.Label(Node.Document, AssigneeSpan);
    /// <summary>The original assignment type.</summary>
    public SourceSpan AssigneeTypeSpan => Data.AssigneeType;
    /// <summary>The text of <see cref="AssigneeTypeSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> AssigneeType => Node.Document.Text(AssigneeTypeSpan);
    /// <summary>The decoded assignment type, materialized on request. The original spelling remains in <see cref="AssigneeTypeSpan"/>.</summary>
    public string GetAssigneeTypeText() => ZenUmlText.Label(Node.Document, AssigneeTypeSpan);
    /// <summary>The first attached line-comment block, excluding any reply annotation.</summary>
    public SourceSpan CommentSpan => Data.Comment;
    /// <summary>The text of <see cref="CommentSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Comment => Node.Document.Text(CommentSpan);
    /// <summary>A second attached line-comment block after a reply annotation; empty when the comment is contiguous.</summary>
    public SourceSpan AdditionalCommentSpan => Data.AdditionalComment;
    /// <summary>The text of <see cref="AdditionalCommentSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> AdditionalComment => Node.Document.Text(AdditionalCommentSpan);
    /// <summary>The attached line-comment text, materialized on request.</summary>
    public string GetCommentText() => ZenUmlText.Comment(Node.Document, CommentSpan, AdditionalCommentSpan);
    /// <summary>Whether the source explicitly selects a return arrow.</summary>
    public bool HasExplicitArrow => Data.ExplicitArrow;
    /// <summary>Nested statements of a synchronous call.</summary>
    public SyntaxChildren<ZenUmlStatement> Statements => Node.Children<ZenUmlStatement>();
    /// <summary>Fragment sections.</summary>
    public SyntaxChildren<ZenUmlSection> Sections => Node.Children<ZenUmlSection>();
    /// <summary>Participants named by a reference.</summary>
    public SyntaxChildren<ZenUmlReference> References => Node.Children<ZenUmlReference>();
    static bool ISyntaxNode<ZenUmlStatement>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ZenUmlStatement;
    static ZenUmlStatement ISyntaxNode<ZenUmlStatement>.Create(SyntaxNode node) => new(node);
}

/// <summary>One source-ordered branch or section of a fragment.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ZenUmlSection : ISyntaxNode<ZenUmlSection> {
    internal ZenUmlSection(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The section kind.</summary>
    public ZenUmlSectionKind Kind => Node.Data<ZenUmlSectionData>().Kind;
    /// <summary>The original section keyword, or an empty span for an anonymous section.</summary>
    public SourceSpan KeywordSpan => Node.Data<ZenUmlSectionData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>The condition or section label.</summary>
    public SourceSpan LabelSpan => Node.Data<ZenUmlSectionData>().Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>The decoded label or trimmed condition, materialized on request.</summary>
    public string GetLabelText() => ZenUmlText.DecoratedLabel(Node.Document, LabelSpan);
    /// <summary>Nested statements.</summary>
    public SyntaxChildren<ZenUmlStatement> Statements => Node.Children<ZenUmlStatement>();
    static bool ISyntaxNode<ZenUmlSection>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ZenUmlSection;
    static ZenUmlSection ISyntaxNode<ZenUmlSection>.Create(SyntaxNode node) => new(node);
}

/// <summary>One participant named in a reference frame.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct ZenUmlReference : ISyntaxNode<ZenUmlReference> {
    internal ZenUmlReference(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The original reference name.</summary>
    public SourceSpan NameSpan => Node.Data<ZenUmlReferenceData>().Name;
    /// <summary>The text of <see cref="NameSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Name => Node.Document.Text(NameSpan);
    /// <summary>The participant it names; false when there is none.</summary>
    public bool TryGetParticipant(out ZenUmlParticipant participant) {
        int row = Node.Data<ZenUmlReferenceData>().Participant;
        participant = row >= 0 ? new(new(Node.Document, row)) : default;
        return row >= 0;
    }
    static bool ISyntaxNode<ZenUmlReference>.Accepts(SyntaxKind kind) => kind == SyntaxKind.ZenUmlReference;
    static ZenUmlReference ISyntaxNode<ZenUmlReference>.Create(SyntaxNode node) => new(node);
}

