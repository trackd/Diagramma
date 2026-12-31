namespace Diagramma.Mermaid;

/// <summary>A member's visibility prefix: <c>+</c>, <c>-</c>, <c>#</c> or <c>~</c>.</summary>
public enum ClassMemberVisibility : byte {
    /// <summary>None.</summary>
    None,
    /// <summary>Public.</summary>
    Public,
    /// <summary>Private.</summary>
    Private,
    /// <summary>Protected.</summary>
    Protected,
    /// <summary>Package.</summary>
    Package,
}
