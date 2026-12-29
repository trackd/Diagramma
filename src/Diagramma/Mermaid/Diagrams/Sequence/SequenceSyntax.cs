using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Mermaid.Diagrams.Sequence;

/// <summary>What a participant is: from its keyword (<c>participant</c> or <c>actor</c>), or the <c>type</c> in its settings.</summary>
public enum SequenceParticipantKind : byte {

    /// <summary>Participant.</summary>
    Participant,

    /// <summary>Actor.</summary>
    Actor,

    /// <summary>Boundary.</summary>
    Boundary,

    /// <summary>Control.</summary>
    Control,

    /// <summary>Entity.</summary>
    Entity,

    /// <summary>Database.</summary>
    Database,

    /// <summary>Collections.</summary>
    Collections,

    /// <summary>Queue.</summary>
    Queue,

}

/// <summary>The shaft of a message arrow: <c>-</c> or <c>--</c>.</summary>
public enum SequenceLineStyle : byte {
    /// <summary>Solid.</summary>
    Solid,
    /// <summary>Dotted.</summary>
    Dotted,
}

/// <summary>The tip of a message arrow: <c>-&gt;</c>, <c>-&gt;&gt;</c>, <c>-x</c> or <c>-)</c>.</summary>
public enum SequenceArrowHead : byte {
    /// <summary>None.</summary>
    None,
    /// <summary>Filled.</summary>
    Filled,
    /// <summary>Cross.</summary>
    Cross,
    /// <summary>Async.</summary>
    Async,
    /// <summary>The upper half of a filled head: <c>-|\</c>, or <c>/|-</c> at the sender.</summary>
    FilledTop,
    /// <summary>The lower half of a filled head: <c>-|/</c>, or <c>\|-</c> at the sender.</summary>
    FilledBottom,
    /// <summary>The upper half of an open head: <c>-\\</c>, or <c>//-</c> at the sender.</summary>
    StickTop,
    /// <summary>The lower half of an open head: <c>-//</c>, or <c>\\-</c> at the sender.</summary>
    StickBottom,
}

/// <summary>A message's <c>+</c>/<c>-</c> suffix: activate the receiver or deactivate the sender.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum SequenceActivationChange : byte {
    /// <summary>None.</summary>
    None,
    /// <summary>Activate.</summary>
    Activate,
    /// <summary>Deactivate.</summary>
    Deactivate,
}

/// <summary>Where a note goes: <c>left of</c>, <c>right of</c> or <c>over</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum SequenceNotePlacement : byte {

    /// <summary>Left of.</summary>
    LeftOf,

    /// <summary>Right of.</summary>
    RightOf,

    /// <summary>Over.</summary>
    Over,

}

/// <summary>Whether a message or note explicitly asks to wrap its text.</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum SequenceTextWrap : byte {
    /// <summary>No explicit setting.</summary>
    Default,
    /// <summary><c>wrap:</c>.</summary>
    Wrap,
    /// <summary><c>nowrap:</c>.</summary>
    NoWrap,
}

/// <summary>The keyword that opens a sequence block.</summary>
public enum SequenceBlockKind : byte {

    /// <summary>Loop.</summary>
    Loop,

    /// <summary>Alt.</summary>
    Alt,

    /// <summary>Opt.</summary>
    Opt,

    /// <summary>Par.</summary>
    Par,

    /// <summary>Critical.</summary>
    Critical,

    /// <summary>Break.</summary>
    Break,

    /// <summary>Rect.</summary>
    Rect,

}

/// <summary>The divider that opens another section of a block: <c>else</c> (alt), <c>and</c> (par) or <c>option</c> (critical).</summary>
[Experimental(Experiments.SyntaxTrees)]
public enum SequenceBranchKind : byte {
    /// <summary>Else.</summary>
    Else,
    /// <summary>And.</summary>
    And,
    /// <summary>Option.</summary>
    Option,
}

// ----- side-table rows (internal storage) -----

internal struct SequenceDiagramData {
    public SourceSpan Keyword;
    /// <summary>The rows of ids that hold a directive or comment line, by their text without it. Null when there is none, as nearly always.</summary>
    public Dictionary<string, int>? CutIds;

    /// <summary>The row that <paramref name="id"/>, without anything cut from it, stands for, or -1.</summary>
    internal readonly int Find(MermaidDocument document, ReadOnlySpan<char> id) {
        int row = document.FindId(id);
        return row >= 0 || CutIds is null ? row : CutIds.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(id, out row) ? row : -1;
    }
}

internal struct SequenceParticipantData {
    public SourceSpan Id;
    public SourceSpan Alias;
    public SourceSpan WrapSpan;
    public SequenceTextWrap Wrap;
    public TextForm AliasForm;
    public bool HasAlias;
    public SequenceParticipantKind Kind;
    public bool Implicit;
    public bool Created;
    /// <summary>Open activations while <see cref="SequenceSyntaxParser"/> checks them.</summary>
    public int Active;
}

internal struct SequenceBoxData {
    public SourceSpan Color;
    public SourceSpan Label;
    /// <summary><see cref="Label"/> without its wrapping prefix.</summary>
    public SourceSpan Title;
    public SequenceTextWrap Wrap;
}

internal struct SequenceMessageData {
    public int From;
    public int To;
    public SourceSpan FromSpan;
    public SourceSpan ToSpan;
    public SourceSpan Operator;
    public SourceSpan Text;
    public SourceSpan WrapSpan;
    public SequenceTextWrap Wrap;
    /// <summary>Whether the message line is solid or dotted.</summary>
    public SequenceLineStyle Line;
    /// <summary>The head at the receiving end.</summary>
    public SequenceArrowHead Head;
    public bool Bidirectional;
    public bool Reverse;
    public bool FromCentral;
    public bool ToCentral;
    /// <summary>The <c>+</c> or <c>-</c> after the arrow, which activates the receiver or deactivates the sender.</summary>
    public SequenceActivationChange Activation;
}

/// <summary>Shared by <c>activate</c>/<c>deactivate</c> and <c>destroy</c>: one participant reference.</summary>
internal struct SequenceTargetData {
    /// <summary>The participant's row, or -1 when no statement adds it.</summary>
    public int Participant;
    public SourceSpan Id;
    public bool Activate;
    /// <summary>Open activations of a participant that nothing adds, at the first statement that names it.</summary>
    public int Active;
}

internal struct SequenceNoteData {
    public int First;
    public int Second;
    public SourceSpan FirstSpan;
    public SourceSpan SecondSpan;
    public SourceSpan Text;
    public SourceSpan WrapSpan;
    public SequenceTextWrap Wrap;
    /// <summary>Where the note goes.</summary>
    public SequenceNotePlacement Placement;
}

/// <summary>Shared by blocks and branches. <see cref="Header"/> runs from the keyword to the end of its line.</summary>
internal struct SequenceBlockData {
    public SourceSpan Keyword;
    public SourceSpan Label;
    public SourceSpan Header;
    public SequenceBlockKind Block;
    public SequenceBranchKind Branch;
}

internal struct SequenceAutonumberData {
    public SourceSpan StartSpan;
    public SourceSpan StepSpan;
    public double Start;
    public double Step;
    public bool Off;
}

/// <summary>Open block or box stack entry, kept as a side table so it is pooled with the document.</summary>
internal struct SequenceScope {
    /// <summary>The block or box row.</summary>
    public int Row;
    /// <summary>Where statements go: the block itself, or its latest branch.</summary>
    public int Container;
}

// ----- public handles -----

/// <summary>The <c>sequenceDiagram</c>. Children: statements in source order, plus participants first mentioned by a message.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SequenceDiagram : ISyntaxNode<SequenceDiagram> {
    internal SequenceDiagram(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<SequenceDiagramData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);

    /// <summary>The participant with this id, declared or mentioned.</summary>
    public bool TryFindParticipant(ReadOnlySpan<char> id, out SequenceParticipant participant) {
        int row = Node.Data<SequenceDiagramData>().Find(Node.Document, id);
        // An `activate` of a participant that nothing adds has the id too.
        bool found = row >= 0 && Node.Document.Row(row).Kind == SyntaxKind.SequenceParticipant;
        participant = found ? new SequenceParticipant(new SyntaxNode(Node.Document, row)) : default;
        return found;
    }

    static bool ISyntaxNode<SequenceDiagram>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SequenceDiagram;
    static SequenceDiagram ISyntaxNode<SequenceDiagram>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// A participant or actor, unique by id. Created where it is first declared, or, when a message, note or menu mentions it
/// first, as an <see cref="IsImplicit"/> child of the diagram spanning that mention. A later declaration moves the row to its
/// own position and span, but not out of a box; kind and alias keep the last declaration with an alias, or else the first mention.
/// Row order is first-mention order.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SequenceParticipant : ISyntaxNode<SequenceParticipant> {
    internal SequenceParticipant(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref SequenceParticipantData Data => ref Node.Data<SequenceParticipantData>();
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Data.Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(Data.Id);
    /// <summary>Where <see cref="Alias"/> is written in the source.</summary>
    public SourceSpan AliasSpan => Data.Alias;
    /// <summary>The text of <see cref="AliasSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Alias => Node.Document.Text(AliasSpan);
    /// <summary>True when the alias was written.</summary>
    public bool HasAlias => Data.HasAlias;
    /// <summary>The explicit wrapping mode of the alias, if present.</summary>
    public SequenceTextWrap Wrap => Data.Wrap;
    /// <summary>Where the alias wrapping prefix is written, or empty when absent.</summary>
    public SourceSpan WrapSpan => Data.WrapSpan;
    /// <summary>The alias after <c>as</c>, or the id when none was written.</summary>
    public SourceSpan LabelSpan => HasAlias ? Data.Alias : Data.Id;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);
    /// <summary>Displayed label text, decoding inline metadata string escapes and Mermaid text on request. Source spans remain unchanged.</summary>
    public string GetLabelText() => SequenceLabelText.Decode(Node.Document, LabelSpan, HasAlias ? Data.AliasForm : TextForm.Plain);
    /// <summary>Which <see cref="SequenceParticipantKind"/> this is.</summary>
    public SequenceParticipantKind Kind => Data.Kind;
    /// <summary>Never declared with <c>participant</c> or <c>actor</c>.</summary>
    public bool IsImplicit => Data.Implicit;
    /// <summary>Declared with <c>create</c>.</summary>
    public bool IsCreated => Data.Created;

    /// <summary>The enclosing <c>box</c>, if any.</summary>
    public bool TryGetBox(out SequenceBox box) {
        SyntaxNode parent = Node.Parent;
        bool found = parent.Is<SequenceBox>();
        box = found ? new SequenceBox(parent) : default;
        return found;
    }

    static bool ISyntaxNode<SequenceParticipant>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SequenceParticipant;
    static SequenceParticipant ISyntaxNode<SequenceParticipant>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>box [color] [label]</c> … <c>end</c>. Children: the participants declared inside it.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SequenceBox : ISyntaxNode<SequenceBox> {
    internal SequenceBox(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Zero-based order among the boxes of the diagram. A box has no id of its own in the source, and two can have one label.</summary>
    public int Ordinal => Node.Row.Payload;
    /// <summary>A leading <c>#hex</c>, <c>rgb(…)</c>, <c>rgba(…)</c>, <c>hsl(…)</c>, <c>hsla(…)</c> or <c>transparent</c>; empty otherwise.</summary>
    public SourceSpan ColorSpan => Node.Data<SequenceBoxData>().Color;
    /// <summary>The text of <see cref="ColorSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Color => Node.Document.Text(ColorSpan);
    /// <summary>Where <see cref="Label"/> is written in the source. It includes a named color and any wrapping prefix, which are resolved during rendering.</summary>
    public SourceSpan LabelSpan => Node.Data<SequenceBoxData>().Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);

    static bool ISyntaxNode<SequenceBox>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SequenceBox;
    static SequenceBox ISyntaxNode<SequenceBox>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>From&lt;arrow&gt;[+|-]To: text</c>. <see cref="Operator"/> spans the arrow, including <c>&lt;&lt;</c> for bidirectional
/// messages but not the activation suffix. <see cref="TextSpan"/> is trimmed and may be empty.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SequenceMessage : ISyntaxNode<SequenceMessage> {
    internal SequenceMessage(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref SequenceMessageData Data => ref Node.Data<SequenceMessageData>();
    /// <summary>The value written at <see cref="FromSpan"/>.</summary>
    public SequenceParticipant From => new(new SyntaxNode(Node.Document, Data.From));
    /// <summary>The value written at <see cref="ToSpan"/>.</summary>
    public SequenceParticipant To => new(new SyntaxNode(Node.Document, Data.To));
    /// <summary>Where <see cref="From"/> is written in the source.</summary>
    public SourceSpan FromSpan => Data.FromSpan;
    /// <summary>Where <see cref="To"/> is written in the source.</summary>
    public SourceSpan ToSpan => Data.ToSpan;
    /// <summary>Where <see cref="Operator"/> is written in the source.</summary>
    public SourceSpan OperatorSpan => Data.Operator;
    /// <summary>The text of <see cref="OperatorSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Operator => Node.Document.Text(OperatorSpan);
    /// <summary>Whether the message line is solid or dotted.</summary>
    public SequenceLineStyle Line => Data.Line;
    /// <summary>The head at the receiving end.</summary>
    public SequenceArrowHead Head => Data.Head;
    /// <summary><c>&lt;&lt;-&gt;&gt;</c> or <c>&lt;&lt;--&gt;&gt;</c>.</summary>
    public bool IsBidirectional => Data.Bidirectional;
    /// <summary>True when the head is at the sender, as in <c>A //- B</c>.</summary>
    public bool IsReverse => Data.Reverse;
    /// <summary>A <c>()</c> before the arrow: a circle on the sender's lifeline.</summary>
    public bool IsFromCentral => Data.FromCentral;
    /// <summary>A <c>()</c> after the arrow: a circle on the receiver's lifeline.</summary>
    public bool IsToCentral => Data.ToCentral;
    /// <summary>The <c>+</c> or <c>-</c> after the arrow, which activates the receiver or deactivates the sender.</summary>
    public SequenceActivationChange Activation => Data.Activation;
    /// <summary>Where <see cref="Text"/> is written in the source.</summary>
    public SourceSpan TextSpan => Data.Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Text);
    /// <summary>The explicit text wrapping mode, if present.</summary>
    public SequenceTextWrap Wrap => Data.Wrap;
    /// <summary>Where the wrapping prefix is written, or empty when absent.</summary>
    public SourceSpan WrapSpan => Data.WrapSpan;
    /// <summary>True when it is self.</summary>
    public bool IsSelf => Data.From == Data.To;

    static bool ISyntaxNode<SequenceMessage>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SequenceMessage;
    static SequenceMessage ISyntaxNode<SequenceMessage>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>activate X</c> or <c>deactivate X</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SequenceActivation : ISyntaxNode<SequenceActivation> {
    internal SequenceActivation(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The participant the statement names. The statement does not add it, so there is none when nothing else in the diagram does.</summary>
    public bool TryGetParticipant(out SequenceParticipant participant) {
        int row = Node.Data<SequenceTargetData>().Participant;
        participant = row < 0 ? default : new SequenceParticipant(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Node.Data<SequenceTargetData>().Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);
    /// <summary>True when it is activate.</summary>
    public bool IsActivate => Node.Data<SequenceTargetData>().Activate;

    static bool ISyntaxNode<SequenceActivation>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SequenceActivation;
    static SequenceActivation ISyntaxNode<SequenceActivation>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>destroy X</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SequenceDestroy : ISyntaxNode<SequenceDestroy> {
    internal SequenceDestroy(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>The participant the statement names. The statement does not add it, so there is none when nothing else in the diagram does.</summary>
    public bool TryGetParticipant(out SequenceParticipant participant) {
        int row = Node.Data<SequenceTargetData>().Participant;
        participant = row < 0 ? default : new SequenceParticipant(new SyntaxNode(Node.Document, row));
        return row >= 0;
    }
    /// <summary>Where <see cref="Id"/> is written in the source.</summary>
    public SourceSpan IdSpan => Node.Data<SequenceTargetData>().Id;
    /// <summary>The text of <see cref="IdSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Id => Node.Document.Text(IdSpan);

    static bool ISyntaxNode<SequenceDestroy>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SequenceDestroy;
    static SequenceDestroy ISyntaxNode<SequenceDestroy>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>Note left of A: …</c>, <c>Note right of A: …</c> or <c>Note over A[,B]: …</c>. With one participant, <see cref="Second"/> is <see cref="First"/>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SequenceNote : ISyntaxNode<SequenceNote> {
    internal SequenceNote(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref SequenceNoteData Data => ref Node.Data<SequenceNoteData>();
    /// <summary>Where the note goes.</summary>
    public SequenceNotePlacement Placement => Data.Placement;
    /// <summary>The value written at <see cref="FirstSpan"/>.</summary>
    public SequenceParticipant First => new(new SyntaxNode(Node.Document, Data.First));
    /// <summary>The value written at <see cref="SecondSpan"/>.</summary>
    public SequenceParticipant Second => new(new SyntaxNode(Node.Document, Data.Second));
    /// <summary>Where <see cref="First"/> is written in the source.</summary>
    public SourceSpan FirstSpan => Data.FirstSpan;
    /// <summary>Where <see cref="Second"/> is written in the source.</summary>
    public SourceSpan SecondSpan => Data.SecondSpan;
    /// <summary>Where <see cref="Text"/> is written in the source.</summary>
    public SourceSpan TextSpan => Data.Text;
    /// <summary>The text of <see cref="TextSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Text => Node.Document.Text(Data.Text);
    /// <summary>The explicit text wrapping mode, if present.</summary>
    public SequenceTextWrap Wrap => Data.Wrap;
    /// <summary>Where the wrapping prefix is written, or empty when absent.</summary>
    public SourceSpan WrapSpan => Data.WrapSpan;

    static bool ISyntaxNode<SequenceNote>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SequenceNote;
    static SequenceNote ISyntaxNode<SequenceNote>.Create(SyntaxNode node) => new(node);
}

/// <summary>
/// <c>loop</c>, <c>alt</c>, <c>opt</c>, <c>par</c>, <c>critical</c>, <c>break</c> or <c>rect</c>; its span runs to <c>end</c>.
/// Children: the first section's statements, then one <see cref="SequenceBranch"/> per divider. For <c>rect</c> the label is the color.
/// </summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SequenceBlock : ISyntaxNode<SequenceBlock> {
    internal SequenceBlock(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Which <see cref="SequenceBlockKind"/> this is.</summary>
    public SequenceBlockKind Kind => Node.Data<SequenceBlockData>().Block;
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<SequenceBlockData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>Where <see cref="Header"/> is written in the source.</summary>
    public SourceSpan HeaderSpan => Node.Data<SequenceBlockData>().Header;
    /// <summary>The text of <see cref="HeaderSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Header => Node.Document.Text(HeaderSpan);
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Node.Data<SequenceBlockData>().Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);

    static bool ISyntaxNode<SequenceBlock>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SequenceBlock;
    static SequenceBlock ISyntaxNode<SequenceBlock>.Create(SyntaxNode node) => new(node);
}

/// <summary>An <c>else</c>, <c>and</c> or <c>option</c> section; its parent is the block and its children are the section's statements.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SequenceBranch : ISyntaxNode<SequenceBranch> {
    internal SequenceBranch(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    /// <summary>Which <see cref="SequenceBranchKind"/> this is.</summary>
    public SequenceBranchKind Kind => Node.Data<SequenceBlockData>().Branch;
    /// <summary>The block this branch belongs to.</summary>
    public SequenceBlock Owner => new(Node.Parent);
    /// <summary>Where <see cref="Keyword"/> is written in the source.</summary>
    public SourceSpan KeywordSpan => Node.Data<SequenceBlockData>().Keyword;
    /// <summary>The text of <see cref="KeywordSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Keyword => Node.Document.Text(KeywordSpan);
    /// <summary>Where <see cref="Header"/> is written in the source.</summary>
    public SourceSpan HeaderSpan => Node.Data<SequenceBlockData>().Header;
    /// <summary>The text of <see cref="HeaderSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Header => Node.Document.Text(HeaderSpan);
    /// <summary>Where <see cref="Label"/> is written in the source.</summary>
    public SourceSpan LabelSpan => Node.Data<SequenceBlockData>().Label;
    /// <summary>The text of <see cref="LabelSpan"/>, undecoded.</summary>
    public ReadOnlySpan<char> Label => Node.Document.Text(LabelSpan);

    static bool ISyntaxNode<SequenceBranch>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SequenceBranch;
    static SequenceBranch ISyntaxNode<SequenceBranch>.Create(SyntaxNode node) => new(node);
}

/// <summary><c>autonumber</c>, <c>autonumber start [step]</c> or <c>autonumber off</c>.</summary>
[Experimental(Experiments.SyntaxTrees)]
public readonly struct SequenceAutonumber : ISyntaxNode<SequenceAutonumber> {
    internal SequenceAutonumber(SyntaxNode node) => Node = node;

    /// <inheritdoc/>
    public SyntaxNode Node { get; }
    private ref SequenceAutonumberData Data => ref Node.Data<SequenceAutonumberData>();
    /// <summary>True when it is off.</summary>
    public bool IsOff => Data.Off;
    /// <summary>The first number, including fractional values, or null to continue the previous counter.</summary>
    public double? Start => Data.StartSpan.IsEmpty ? null : Data.Start;
    /// <summary>The increment, including fractional values, or null when not explicitly written.</summary>
    public double? Step => Data.StepSpan.IsEmpty ? null : Data.Step;
    /// <summary>Where <see cref="Start"/> is written in the source.</summary>
    public SourceSpan StartSpan => Data.StartSpan;
    /// <summary>Where <see cref="Step"/> is written in the source.</summary>
    public SourceSpan StepSpan => Data.StepSpan;

    static bool ISyntaxNode<SequenceAutonumber>.Accepts(SyntaxKind kind) => kind == SyntaxKind.SequenceAutonumber;
    static SequenceAutonumber ISyntaxNode<SequenceAutonumber>.Create(SyntaxNode node) => new(node);
}
