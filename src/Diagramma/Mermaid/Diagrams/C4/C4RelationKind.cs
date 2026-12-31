namespace Diagramma.Mermaid;

/// <summary>Where a C4 relation has its arrowheads, or which way it goes.</summary>
public enum C4RelationKind : byte {
    /// <summary>An arrowhead at its end.</summary>
    OneWay,
    /// <summary>An arrowhead at both ends.</summary>
    TwoWay,
    /// <summary>An arrowhead at its start.</summary>
    Back,
    /// <summary>An arrowhead at its end, and leaves at the top in text output.</summary>
    Up,
    /// <summary>An arrowhead at its end, and leaves at the bottom in text output.</summary>
    Down,
    /// <summary>An arrowhead at its end, and leaves at the left in text output.</summary>
    Left,
    /// <summary>An arrowhead at its end, and leaves at the right in text output.</summary>
    Right,
}
