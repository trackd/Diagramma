namespace Diagramma.Mermaid;

/// <summary>The block keyword of a <see cref="RequirementDefinition"/>.</summary>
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
