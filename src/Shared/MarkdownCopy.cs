namespace Diagramma.Shared;

/// <summary>Writes a Markdown text with pictures in the places of its diagrams.</summary>
internal static class MarkdownCopy {
    /// <summary>The image that shows a picture.</summary>
    /// <param name="title">The diagram's accessible title.</param>
    /// <param name="description">The diagram's accessible description.</param>
    /// <param name="path">The picture, from the folder of the Markdown.</param>
    internal static string Image(string? title, string? description, string path) {
        string alt = string.IsNullOrEmpty(description) ? "diagram" : OneLine(description);
        string url = "./" + path.Replace('\\', '/').Replace(" ", "%20", StringComparison.Ordinal).Replace("(", "%28", StringComparison.Ordinal).Replace(")", "%29", StringComparison.Ordinal);
        return $"![{Escaped(alt, "[]\\")}]({url}{(string.IsNullOrEmpty(title) ? "" : $" \"{Escaped(OneLine(title), "\"\\")}\"")})";

        static string OneLine(string text) {
            return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }

        static string Escaped(string text, string marks) {
            return string.Concat(text.Select(c => marks.Contains(c, StringComparison.Ordinal) ? $"\\{c}" : $"{c}"));
        }
    }

    /// <summary>The text with an image in the place of each block. The rest of it stays as it is, the ends of its lines too.</summary>
    /// <param name="text">The Markdown.</param>
    /// <param name="blocks">Blocks of it, in its order.</param>
    /// <param name="images">An image for each of them.</param>
    internal static string Replace(string text, IReadOnlyList<MarkdownBlock> blocks, IReadOnlyList<string> images) {
        var written = new StringBuilder();
        int next = 0;
        for (int line = 0, at = 0; at < text.Length; line++) {
            int end = at + text.AsSpan(at).IndexOfAny('\r', '\n');
            if (end < at)
                end = text.Length;
            int after = Math.Min(text.Length, end + (text.AsSpan(end).StartsWith("\r\n") ? 2 : 1));
            MarkdownBlock? block = next < blocks.Count ? blocks[next] : null;
            if (block is null || line < block.Line)
                written.Append(text, at, after - at);
            else if (line == block.EndLine)
                written.Append(block.Prefix).Append(images[next++]).Append(text, end, after - end);
            at = after;
        }
        return written.ToString();
    }
}
