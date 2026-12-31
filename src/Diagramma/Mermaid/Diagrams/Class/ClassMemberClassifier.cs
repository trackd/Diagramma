namespace Diagramma.Mermaid;

/// <summary>A trailing <c>$</c> (static) or <c>*</c> (abstract).</summary>
public enum ClassMemberClassifier : byte {
    /// <summary>None.</summary>
    None,
    /// <summary>Static.</summary>
    Static,
    /// <summary>Abstract.</summary>
    Abstract,
}
