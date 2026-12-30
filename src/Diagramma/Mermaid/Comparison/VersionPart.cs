using Diagramma.Mermaid.Syntax;

namespace Diagramma.Mermaid.Comparison;

/// <summary>An element, a group or a link of one version, as <see cref="VersionReader"/> found it. The hashes are 0 for what is not there.</summary>
internal struct VersionPart {
    public DiagramPartKind Kind;
    /// <summary>What it is written as: only parts of one kind are ever the same.</summary>
    public SyntaxKind Syntax;
    /// <summary>The statement, or the first mention of what has none.</summary>
    public SourceSpan Span;
    /// <summary>All of its statement, as the parts of a drawing have it; <see cref="Span"/> can be more or less for the eye.</summary>
    public SourceSpan Statement;
    public SourceSpan Id;
    /// <summary>The text shown, without quotes; empty when that is the id.</summary>
    public SourceSpan Label;
    /// <summary>The names of a link's ends; of a note, what it is about; of a service, the group after its <c>in</c> as <see cref="To"/>.</summary>
    public SourceSpan From, To;
    /// <summary>The syntax row it was read from.</summary>
    public int Row;
    /// <summary>The part it is in, or -1.</summary>
    public int Group;
    /// <summary>The parts a link joins, or -1 when only a name is known.</summary>
    public int FromPart, ToPart;
    /// <summary>The arrow of a flowchart's link or of a message.</summary>
    public SourceSpan Operator;
    /// <summary>The shape of a flowchart's box, or the kind of a state, a use case or a participant.</summary>
    public byte Form;
    public ulong IdHash, LabelHash, FromHash, ToHash;
    /// <summary>All else that it says: its shape, members, values, arrow.</summary>
    public ulong Content;
    /// <summary>Whether <see cref="Content"/> is enough to know it by, as the members of a class are and the shape of a box is not.</summary>
    public bool Telling;
    /// <summary>Whether a statement of its own says what it is, for what any other can name too.</summary>
    public bool Declared;
    /// <summary>Whether its place among its neighbours is a part of the diagram.</summary>
    public bool Ordered;
}

/// <summary>One of the two versions: its source and what is in it.</summary>
/// <param name="Source">The source.</param>
/// <param name="Parts">The parts, in the order of the tree.</param>
/// <param name="Members">The members of classes and the fields of entities, each with its part, in their order.</param>
internal sealed record DiagramVersion(string Source, VersionPart[] Parts, VersionMember[] Members) {
    public ReadOnlySpan<char> Text(SourceSpan span) => span.Of(Source);
}

/// <summary>A member of a class or a field of an entity.</summary>
/// <param name="Part">The class or entity.</param>
/// <param name="Name">Its name; empty for an annotation, which is a member of no class.</param>
/// <param name="Text">All of it.</param>
/// <param name="Syntax">What it is written as.</param>
internal readonly record struct VersionMember(int Part, SourceSpan Name, SourceSpan Text, SyntaxKind Syntax);

/// <summary>A member of a class or an entity that is in both versions, and what happened to it, or that is in one of them.</summary>
/// <param name="Part">The class or entity in the newer version.</param>
/// <param name="Kind">What happened to it.</param>
/// <param name="Before">It in the older version, unless it is new.</param>
/// <param name="After">It in the newer version, unless it is gone.</param>
/// <param name="Behind">For a removed one, the member of the newer version that it stood behind; null when it stood before all that are left.</param>
/// <param name="First">For a removed one, the first member of the newer version, or null when that has none.</param>
internal readonly record struct MemberChange(int Part, DiagramChangeKind Kind, VersionMember Before, VersionMember After, VersionMember? Behind = null, VersionMember? First = null);
