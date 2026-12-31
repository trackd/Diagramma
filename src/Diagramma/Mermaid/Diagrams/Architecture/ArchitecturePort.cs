namespace Diagramma.Mermaid;

/// <summary>The side of a service or junction an <see cref="ArchitectureEdge"/> attaches to.</summary>
public enum ArchitecturePort : byte {
    /// <summary>Left.</summary>
    Left,
    /// <summary>Right.</summary>
    Right,
    /// <summary>Top.</summary>
    Top,
    /// <summary>Bottom.</summary>
    Bottom,
}
