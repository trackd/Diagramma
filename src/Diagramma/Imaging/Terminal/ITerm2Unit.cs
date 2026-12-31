namespace Diagramma;

/// <summary>The unit of an iTerm2 width or height.</summary>
public enum ITerm2Unit : byte {
    /// <summary><c>auto</c>: the image's own size.</summary>
    Auto,
    /// <summary>Character cells (a bare number).</summary>
    Cells,
    /// <summary>Pixels (<c>Npx</c>).</summary>
    Pixels,
    /// <summary>Percent of the session's width or height (<c>N%</c>).</summary>
    Percent,
}
