namespace Diagramma.Mermaid;

/// <summary>Where a component comes from.</summary>
public enum WardleyStrategy : byte {
    /// <summary>It does not say.</summary>
    None,
    /// <summary><c>(build)</c>.</summary>
    Build,
    /// <summary><c>(buy)</c>.</summary>
    Buy,
    /// <summary><c>(outsource)</c>.</summary>
    Outsource,
    /// <summary><c>(market)</c>.</summary>
    Market,
}
