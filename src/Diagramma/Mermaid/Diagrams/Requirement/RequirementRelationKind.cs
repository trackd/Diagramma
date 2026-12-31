namespace Diagramma.Mermaid;

/// <summary>The relationship type between the two dashes of a <see cref="RequirementRelationship"/>.</summary>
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
