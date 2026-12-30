using Diagramma.Layout.Pixels;

namespace Diagramma.Layout.Cells;

internal readonly record struct Note(string Target, string Text, bool Left) {
    internal SourceSpan? SourceSpan { get; init; }
    /// <summary>The styled lines of a markdown note in pixels, or null for plain text.</summary>
    internal List<PixelTextLine>? Runs { get; init; }
    /// <summary>What the source sets over the theme's note.</summary>
    internal Rendering.SceneStyle Style { get; init; }
    /// <summary>The colour of its line where that is not the theme's, or default.</summary>
    internal TextColor Line { get; init; }
}

internal static class NoteLayout {
    /// <summary>Starts the id of each note box in a cell drawing: `$note0`, `$note1`, …</summary>
    internal const string NotePrefix = "$note";
}
