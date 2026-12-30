using Diagramma.Mermaid.Syntax;

namespace Diagramma.Mermaid.Comparison;

/// <summary>An element, a group or a link of one version, as <see cref="VersionReader"/> found it. The hashes are 0 for what is not there.</summary>
internal struct VersionPart {
    public DiagramPartKind Kind;
    /// <summary>What it is written as: only parts of one kind are ever the same.</summary>
    public SyntaxKind Syntax;
    /// <summary>The statement, or the first mention of what has none.</summary>
    public SourceSpan Span;
    public SourceSpan Id;
    /// <summary>The text shown, without quotes; empty when that is the id.</summary>
    public SourceSpan Label;
    /// <summary>The names of a link's ends.</summary>
    public SourceSpan From, To;
    /// <summary>The syntax row it was read from.</summary>
    public int Row;
    /// <summary>The part it is in, or -1.</summary>
    public int Group;
    /// <summary>The parts a link joins, or -1 when only a name is known.</summary>
    public int FromPart, ToPart;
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
