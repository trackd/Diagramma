namespace Diagramma.Layout;

/// <summary>A font-based icon shared by SVG and CPU rendering.</summary>
/// <remarks>
/// The face must remain usable for the lifetime of every scene arranged with it.
/// CPU output uses the face's rasterizer; SVG names its font family, which the viewing host supplies.
/// </remarks>
public readonly record struct DiagramIcon {
    /// <summary>One Unicode scalar identifying the glyph in the icon font.</summary>
    public required string Glyph { get; init; }

    /// <summary>The immutable host icon face, or null for the embedded sans font.</summary>
    public ILabelFontFace? Face { get; init; }
}

/// <summary>Resolves external icon-font references for Flowchart-family metadata, Mindmap, Kanban, Architecture and TreeView pixel layouts.</summary>
public interface IDiagramIconResolver {
    /// <summary>Tries to resolve an icon without copying its source reference.</summary>
    /// <param name="reference">The trimmed icon reference, including font-pack classes where supported. Flowchart metadata and TreeView configuration values are decoded.</param>
    /// <param name="span">The value's UTF-16 range in the original source, retaining authored escape sequences.</param>
    /// <param name="icon">One glyph and the optional font face that measures and rasterizes it.</param>
    /// <returns>True when available; false to try the portable fallback. Unusable answers also use that fallback.</returns>
    bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon);
}
