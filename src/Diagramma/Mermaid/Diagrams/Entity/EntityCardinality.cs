namespace Diagramma.Mermaid;

/// <summary>A relationship end: <c>||</c>, <c>|o</c>/<c>o|</c>, <c>}o</c>/<c>o{</c> or <c>}|</c>/<c>|{</c>.</summary>
public enum EntityCardinality : byte {
    /// <summary>Exactly one.</summary>
    ExactlyOne,
    /// <summary>Zero or one.</summary>
    ZeroOrOne,
    /// <summary>Zero or more.</summary>
    ZeroOrMore,
    /// <summary>One or more.</summary>
    OneOrMore,
    /// <summary><c>u</c>: the parent end, which has no symbol.</summary>
    Parent,
}
