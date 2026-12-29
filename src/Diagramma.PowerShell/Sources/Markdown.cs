using System.Text.RegularExpressions;

namespace Diagramma.PowerShell;

/// <summary>Finds the mermaid blocks of a Markdown text, by the rules of the VS Code extension (src/Diagramma.VSCode/diagrams.cjs).</summary>
internal static partial class Markdown {
    // What may stand before a fence: spaces, quote marks and the marks of a list.
    [GeneratedRegex(@"^((?:[ \t]|>|[-*+][ \t]|[0-9]{1,9}[.)][ \t])*)(`{3,}|~{3,}|:{3,})[ \t]*(.*)$", RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]
    private static partial Regex Opening { get; }

    [GeneratedRegex(@"^\s*(?:mermaid(?:[^\w-]|$)|\{\s*\.?mermaid\b)", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]
    private static partial Regex Mermaid { get; }

    /// <summary>The blocks in order, each with the line it starts on, from 1. One without a closing fence goes on to the end of its quote or of the text.</summary>
    internal static IEnumerable<(string Source, int Line)> Diagrams(string text) {
        string[] lines = text.ReplaceLineEndings("\n").Split('\n');
        for (int i = 0; i < lines.Length; i++) {
            Match match = Opening.Match(lines[i]);
            if (!match.Success)
                continue;
            string prefix = match.Groups[1].Value, fence = match.Groups[2].Value, info = match.Groups[3].Value;
            bool isMermaid = Mermaid.IsMatch(info);
            // What stands in another ::: container is Markdown again.
            if (fence[0] == '`' && info.Contains('`', StringComparison.Ordinal) || fence[0] == ':' && !isMermaid)
                continue;
            int quotes = prefix.Count('>'), indent = prefix.Length - (prefix.LastIndexOf('>') + 1);
            var own = new List<string>();
            int end = i + 1;
            bool isClosed = false;
            for (; end < lines.Length; end++) {
                ReadOnlySpan<char> line = lines[end];
                if (!Unquote(ref line, quotes))
                    break;
                if (IsClosing(line, fence)) {
                    isClosed = true;
                    break;
                }
                int spaces = 0;
                while (spaces < indent && spaces < line.Length && line[spaces] is ' ' or '\t')
                    spaces++;
                if (isMermaid)
                    own.Add(line[spaces..].ToString());
            }
            if (isMermaid)
                yield return (string.Join('\n', own), i + 2);
            i = isClosed ? end : end - 1;
        }
    }

    private static int Count(this string text, char mark) => text.AsSpan().Count(mark);

    private static bool Unquote(ref ReadOnlySpan<char> line, int quotes) {
        for (; quotes > 0; quotes--) {
            ReadOnlySpan<char> rest = line.TrimStart(" \t");
            if (rest.IsEmpty || rest[0] != '>')
                return false;
            line = rest[1..];
        }
        return true;
    }

    private static bool IsClosing(ReadOnlySpan<char> line, string fence) {
        line = line.Trim(" \t");
        return line.Length >= fence.Length && !line.ContainsAnyExcept(fence[0]);
    }
}
