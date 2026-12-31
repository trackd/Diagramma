namespace Diagramma.Mermaid;

/// <summary>Which way something flows along a link.</summary>
public enum WardleyFlow : byte {
    /// <summary>Nothing does: it only depends.</summary>
    None,
    /// <summary>From its start to its end.</summary>
    Forward,
    /// <summary>From its end to its start.</summary>
    Backward,
    /// <summary>Both ways.</summary>
    Both,
}
