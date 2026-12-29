namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>Decodes the YAML quoted scalars accepted in Agentflow metadata.</summary>
internal static partial class AgentflowQuotedScalar {
    [System.Text.RegularExpressions.GeneratedRegex("[ \\t]*\\n[ \\t]*")]
    private static partial System.Text.RegularExpressions.Regex SingleBreak();
    [System.Text.RegularExpressions.GeneratedRegex("\\n+")]
    private static partial System.Text.RegularExpressions.Regex BreakRun();
    [System.Text.RegularExpressions.GeneratedRegex("\\n\\s*")]
    private static partial System.Text.RegularExpressions.Regex DoubleBreak();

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
        text = DoubleBreak().Replace(text, "<br/>");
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
            if (!Parsing.YamlQuoted.TryEscape(text.AsSpan(index + 1), out char first, out char second, out int read))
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
        text = SingleBreak().Replace(text, "\n");
        return BreakRun().Replace(text, match => match.Length == 1 ? " " : new string('\n', match.Length - 1));
    }
}
