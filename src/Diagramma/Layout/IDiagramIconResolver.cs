namespace Diagramma.Layout;

/// <summary>An icon: one character of an icon font.</summary>
/// <remarks>
/// The font must stay usable for as long as a scene uses it. An SVG only names the family of the font: the page that shows it must have the font.
/// </remarks>
public readonly record struct DiagramIcon {
    /// <summary>The character of the icon in the font: one code point.</summary>
    public required string Glyph { get; init; }

    /// <summary>The icon font; the built-in sans serif font when null.</summary>
    public ILabelFontFace? Face { get; init; }
}

/// <summary>
/// Finds the icons that a source names, for flowcharts, swimlanes, agentflows, mindmaps, Kanban boards, architecture diagrams and tree views.
/// </summary>
/// <remarks>It is called on the thread that draws, often many times for one drawing, and may draw a diagram itself.</remarks>
public interface IDiagramIconResolver {
    /// <summary>Finds one icon.</summary>
    /// <param name="reference">The name of the icon as the source has it, such as <c>fa:fa-car</c>, without blanks around it.</param>
    /// <param name="span">Where the name stands in the source.</param>
    /// <param name="icon">The character, and the font that it is in.</param>
    /// <returns>True when the icon is known; false to draw a built-in one, if there is one.</returns>
    bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out DiagramIcon icon);
}
