namespace Diagramma.Mermaid;

/// <summary>The keyword that opens a sequence block.</summary>
public enum SequenceBlockKind : byte {

    /// <summary>Loop.</summary>
    Loop,

    /// <summary>Alt.</summary>
    Alt,

    /// <summary>Opt.</summary>
    Opt,

    /// <summary>Par.</summary>
    Par,

    /// <summary>Critical.</summary>
    Critical,

    /// <summary>Break.</summary>
    Break,

    /// <summary>Rect.</summary>
    Rect,

}
