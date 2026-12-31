namespace Diagramma.Mermaid;

/// <summary>The keys of an attribute: <c>PK</c>, <c>FK</c> and <c>UK</c>.</summary>
[Flags]
public enum EntityKeys : byte {
    /// <summary>None.</summary>
    None = 0,
    /// <summary>Primary.</summary>
    Primary = 1,
    /// <summary>Foreign.</summary>
    Foreign = 2,
    /// <summary>Unique.</summary>
    Unique = 4,
}
