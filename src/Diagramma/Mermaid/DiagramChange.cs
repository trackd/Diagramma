using Diagramma.Mermaid.Syntax;

namespace Diagramma.Mermaid;

/// <summary>What happened to a part of a diagram between two versions.</summary>
public enum DiagramChangeKind : byte {
    /// <summary>Only the newer version has it.</summary>
    Added,
    /// <summary>Only the older version has it.</summary>
    Removed,
    /// <summary>Both have it, with another text, shape, arrow, member, value or id. It can have moved too.</summary>
    Changed,
    /// <summary>It is the same, in another group, or in another place where the order is a part of the diagram, as in a sequence diagram.</summary>
    Moved,
}

/// <summary>Which part of a diagram a <see cref="DiagramChange"/> is about.</summary>
public enum DiagramPartKind : byte {
    /// <summary>A box, a participant, a note, a task, a slice or whatever else the type is made of.</summary>
    Element,
    /// <summary>What holds elements: a subgraph, a namespace, a boundary, a section, a loop.</summary>
    Group,
    /// <summary>A link, a relation, a transition or a message.</summary>
    Link,
    /// <summary>A member of a class or a field of an entity.</summary>
    Member,
}

/// <summary>One difference between two versions of a diagram.</summary>
public readonly record struct DiagramChange {
    internal DiagramChange(DiagramChangeKind kind, DiagramPartKind part, string name, SourceSpan? before, SourceSpan? after) =>
        (Kind, Part, Name, Before, After) = (kind, part, name, before, after);

    /// <summary>What happened.</summary>
    public DiagramChangeKind Kind { get; }

    /// <summary>What it happened to.</summary>
    public DiagramPartKind Part { get; }

    /// <summary>
    /// The text that the part shows, or its id when it shows none; for a link, the names of its two ends and its label: <c>Pay --&gt; Ship: paid</c>; for a
    /// member, that of its class or entity and its own: <c>Order.total</c>. It is the name in the newer version, but for a removed part.
    /// </summary>
    public string Name { get; }

    /// <summary>Where the part is in the older source; null for an added one.</summary>
    public SourceSpan? Before { get; }

    /// <summary>Where the part is in the newer source; null for a removed one.</summary>
    public SourceSpan? After { get; }

    /// <summary>The kind, the part and the name, as in <c>Changed Element Pay</c>.</summary>
    public override string ToString() => $"{Kind} {Part} {Name}";
}
