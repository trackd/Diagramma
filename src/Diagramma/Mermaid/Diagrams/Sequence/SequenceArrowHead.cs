namespace Diagramma.Mermaid;

/// <summary>The tip of a message arrow: <c>-&gt;</c>, <c>-&gt;&gt;</c>, <c>-x</c> or <c>-)</c>.</summary>
public enum SequenceArrowHead : byte {
    /// <summary>None.</summary>
    None,
    /// <summary>Filled.</summary>
    Filled,
    /// <summary>Cross.</summary>
    Cross,
    /// <summary>Async.</summary>
    Async,
    /// <summary>The upper half of a filled head: <c>-|\</c>, or <c>/|-</c> at the sender.</summary>
    FilledTop,
    /// <summary>The lower half of a filled head: <c>-|/</c>, or <c>\|-</c> at the sender.</summary>
    FilledBottom,
    /// <summary>The upper half of an open head: <c>-\\</c>, or <c>//-</c> at the sender.</summary>
    StickTop,
    /// <summary>The lower half of an open head: <c>-//</c>, or <c>\\-</c> at the sender.</summary>
    StickBottom,
}
