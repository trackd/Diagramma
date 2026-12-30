namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>Decodes the YAML quoted scalars accepted in Agentflow metadata.</summary>
internal static class AgentflowQuotedScalar {
    internal static bool TryDecode(ReadOnlySpan<char> source, bool single, out string value) {
        string text = source.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        if (single) {
            for (int index = 0; index < text.Length; index++) {
                if (text[index] == '\'' && (++index == text.Length || text[index] != '\'')) {
                    value = string.Empty;
                    return false;
                }
            }
            text = text.Replace("''", "'", StringComparison.Ordinal);
            value = FoldLines(text);
            return true;
        }
        // The reference metadata wrapper converts physical double-quoted line breaks before YAML decoding.
        text = JoinLines(text);
        if (!text.Contains('\\') && !text.Contains('"')) {
            value = text;
            return true;
        }
        var decoded = new System.Text.StringBuilder(text.Length);
        value = string.Empty;
        for (int index = 0; index < text.Length; index++) {
            if (text[index] == '"')
                return false;
            if (text[index] != '\\') {
                decoded.Append(text[index]);
                continue;
            }
            if (!Parsing.Tokens.YamlQuoted.TryEscape(text.AsSpan(index + 1), out char first, out char second, out int read))
                return false;
            decoded.Append(first);
            if (second != '\0')
                decoded.Append(second);
            index += read;
        }
        value = decoded.ToString();
        return true;
    }

    internal static string FoldLines(string text) {
        text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        if (!text.Contains('\n'))
            return text;
        var folded = new System.Text.StringBuilder(text.Length);
        ReadOnlySpan<char> rest = text;
        while (rest.IndexOf('\n') is >= 0 and var at) {
            folded.Append(rest[..at].TrimEnd(" \t"));
            int breaks = 0;
            for (; at < rest.Length && rest[at] is '\n' or ' ' or '\t'; at++)
                breaks += rest[at] == '\n' ? 1 : 0;
            // One break is a blank, and of more the first is left out.
            folded.Append(breaks == 1 ? ' ' : '\n', Math.Max(1, breaks - 1));
            rest = rest[at..];
        }
        return folded.Append(rest).ToString();
    }

    /// <summary>Each line break, with all blanks and breaks after it, as <c>&lt;br/&gt;</c>.</summary>
    private static string JoinLines(string text) {
        if (!text.Contains('\n'))
            return text;
        var joined = new System.Text.StringBuilder(text.Length + 8);
        ReadOnlySpan<char> rest = text;
        while (rest.IndexOf('\n') is >= 0 and var at) {
            joined.Append(rest[..at]).Append("<br/>");
            rest = rest[at..].TrimStart();
        }
        return joined.Append(rest).ToString();
    }
}
