namespace Diagramma.Mermaid;

/// <summary>A domain of the Cynefin framework.</summary>
public enum CynefinDomainKind : byte {
    /// <summary><c>complex</c>, at the top left.</summary>
    Complex,
    /// <summary><c>complicated</c>, at the top right.</summary>
    Complicated,
    /// <summary><c>clear</c>, at the bottom right.</summary>
    Clear,
    /// <summary><c>chaotic</c>, at the bottom left.</summary>
    Chaotic,
    /// <summary><c>confusion</c>, in the middle.</summary>
    Confusion,
}
