namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>
/// The lines Mermaid 13 draws of a label (core text/label-source.ts <c>labelSource</c>): a blank line between written lines goes, and
/// so do the blanks and <c>&lt;br&gt;</c>s at the end. Two <c>&lt;br&gt;</c>s in the middle keep the empty line between them.
/// </summary>
internal static class AgentflowLabelLines {
    /// <summary>The lines of a label as written, before its tags are read.</summary>
    internal static string Read(string label) {
        ReadOnlySpan<char> text = WithoutEndBreaks(label);
        return HasBlankLine(text) ? Join(text) : text.Length == label.Length ? label : text.ToString();
    }

    /// <summary><see cref="Read(string)"/> of a label in the source, in which a carriage return ends a line too.</summary>
    internal static ReadOnlySpan<char> Read(ReadOnlySpan<char> label) {
        ReadOnlySpan<char> text = WithoutEndBreaks(label);
        return text.Contains('\r') || HasBlankLine(text) ? Join(text) : text;
    }

    /// <summary>The lines of a decoded label, in which a <c>&lt;br&gt;</c> or a <c>\n</c> written in <paramref name="source"/> is a newline already.</summary>
    internal static string ReadDecoded(string label, ReadOnlySpan<char> source) {
        ReadOnlySpan<char> text = label.AsSpan().TrimEnd();
        return !source.Contains("<br", StringComparison.OrdinalIgnoreCase) && !source.Contains("\\n", StringComparison.OrdinalIgnoreCase) && HasBlankLine(text) ? Join(text)
            : text.Length == label.Length ? label : text.ToString();
    }

    /// <summary>A label whose written breaks are line feeds already, without the breaks at its end.</summary>
    internal static string WithoutEnd(string label) => WithoutEndBreaks(label) is var text && text.Length == label.Length ? label : text.ToString();

    /// <summary>The lines of a label read as markdown, which has no blank ones (core text/label.ts).</summary>
    internal static string WithoutBlankLines(string label) => HasBlankLine(label) ? Join(label) : label;

    private static ReadOnlySpan<char> WithoutEndBreaks(ReadOnlySpan<char> text) {
        while (true) {
            text = text.TrimEnd();
            if (!text.EndsWith('>'))
                return text;
            int open = text.LastIndexOf('<');
            if (open < 0 || !text[(open + 1)..].StartsWith("br", StringComparison.OrdinalIgnoreCase) || text[(open + 3)..^1].TrimEnd('/').Trim().Length > 0)
                return text;
            text = text[..open];
        }
    }

    private static bool HasBlankLine(ReadOnlySpan<char> text) {
        if (!text.Contains('\n'))
            return false;
        foreach (Range line in text.Split('\n')) {
            if (text[line].IsWhiteSpace())
                return true;
        }

        return false;
    }

    private static string Join(ReadOnlySpan<char> text) {
        var builder = new StringBuilder(text.Length);
        foreach (Range range in text.SplitAny('\n', '\r')) {
            ReadOnlySpan<char> line = text[range];
            if (line.IsWhiteSpace())
                continue;
            if (builder.Length > 0)
                builder.Append('\n');
            builder.Append(line);
        }
        return builder.ToString();
    }
}
