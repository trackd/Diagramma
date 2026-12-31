namespace Diagramma.Shared.Output;

/// <summary>A diagram's text and where it stands.</summary>
/// <param name="Name">The file, as messages name it.</param>
/// <param name="Text">The diagram.</param>
/// <param name="Block">Where it is in a Markdown file; null for a file of its own.</param>
internal sealed record SourceText(string Name, string Text, MarkdownBlock? Block = null) {
    /// <summary>Whether Diagramma wrote the text itself: then warnings are of no use to anybody.</summary>
    internal bool IsGenerated { get; init; }
    /// <summary>Whether it was read from a picture, so that the text itself is something to write.</summary>
    internal bool IsFromPicture { get; init; }
    /// <summary>The older version, when what is drawn is what changed since.</summary>
    internal SourceText? Before { get; init; }

    /// <summary>The line and the column of a place in the diagram, in its file, both from 1.</summary>
    internal (int Line, int Column) Place(int offset) {
        ReadOnlySpan<char> before = Text.AsSpan(0, Math.Clamp(offset, 0, Text.Length));
        int line = 0, start = 0;
        for (int i = 0; i < before.Length; i++) {
            if (before[i] == '\n' || (before[i] == '\r' && (i + 1 == Text.Length || Text[i + 1] != '\n')))
                (line, start) = (line + 1, i + 1);
        }
        int column = before.Length - start + 1;
        return Block is null ? (line + 1, column) : (Block.Line + 2 + line, column + (line < Block.Before.Count ? Block.Before[line] : 0));
    }
}
