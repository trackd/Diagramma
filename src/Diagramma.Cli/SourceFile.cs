using System.Text;

namespace Diagramma.Cli;

/// <summary>A diagram's text and where it stands.</summary>
/// <param name="Name">The file, as messages name it.</param>
/// <param name="Text">The diagram.</param>
/// <param name="Block">Where it is in a Markdown file; null for a file of its own.</param>
internal sealed record SourceText(string Name, string Text, MarkdownBlock? Block = null) {
    /// <summary>Whether Diagramma wrote the text itself: then warnings are of no use to anybody.</summary>
    internal bool IsGenerated { get; init; }

    /// <summary>The line and the column of a place in the diagram, in its file, both from 1.</summary>
    internal (int Line, int Column) Place(int offset) {
        ReadOnlySpan<char> before = Text.AsSpan(0, Math.Clamp(offset, 0, Text.Length));
        int line = 0, start = 0;
        for (int i = 0; i < before.Length; i++) {
            if (before[i] == '\n' || before[i] == '\r' && (i + 1 == Text.Length || Text[i + 1] != '\n'))
                (line, start) = (line + 1, i + 1);
        }
        int column = before.Length - start + 1;
        return Block is null ? (line + 1, column) : (Block.Line + 2 + line, column + (line < Block.Before.Count ? Block.Before[line] : 0));
    }
}

/// <summary>Reads files and what is piped in.</summary>
internal static class SourceFile {
    /// <summary>More than any diagram's source; a file named by mistake is not read into memory.</summary>
    private const int MaxLength = 64 * 1024 * 1024;

    internal static string Read(string path) {
        if (Directory.Exists(path))
            throw new ToolException($"'{Names.Clean(path)}' is a folder.");
        try {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Read(stream, path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException) {
            throw new ToolException($"There is no file '{Names.Clean(path)}'.", exception);
        }
    }

    internal static string Read(Stream stream, string name) {
        using var buffer = new MemoryStream();
        byte[] part = new byte[81920];
        for (int read; (read = stream.Read(part)) > 0;) {
            buffer.Write(part, 0, read);
            if (buffer.Length > MaxLength)
                throw new ToolException($"'{Names.Clean(name)}' is larger than {MaxLength / 1024 / 1024} MB, which no diagram is.");
        }
        buffer.Position = 0;
        using var reader = new StreamReader(buffer, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
