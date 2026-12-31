using System.Text.RegularExpressions;

namespace Diagramma.Shared;

/// <summary>A block between fences in a Markdown text.</summary>
/// <param name="Source">What is in it, without the marks of a quote or a list, and with <c>\n</c> at the end of a line.</param>
/// <param name="IsMermaid">Whether its fence asks for a diagram.</param>
/// <param name="Line">The line of the opening fence, from 0.</param>
/// <param name="EndLine">The last line that belongs to it.</param>
/// <param name="Prefix">What stands before the opening fence.</param>
/// <param name="Before">For each line of the source, how much of the text's line stands before it.</param>
internal sealed record MarkdownBlock(string Source, bool IsMermaid, int Line, int EndLine, string Prefix, IReadOnlyList<int> Before);

/// <summary>Finds the blocks of a Markdown text, by the rules of the VS Code extension (src/Diagramma.VSCode/diagrams.cjs).</summary>
internal static partial class Markdown {
    // What may stand before a fence: spaces, quote marks and the marks of a list.
    [GeneratedRegex(@"^((?:[ \t]|>|[-*+][ \t]|[0-9]{1,9}[.)][ \t])*)(`{3,}|~{3,}|:{3,})[ \t]*(.*)$", RegexOptions.Singleline | RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]
    private static partial Regex Opening { get; }

    [GeneratedRegex(@"^\s*(?:mermaid(?:[^\w-]|$)|\{\s*\.?mermaid\b)", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]
    private static partial Regex Mermaid { get; }

    /// <summary>Whether a file of this name is read as Markdown.</summary>
    internal static bool IsMarkdown(string path) => Path.GetExtension(path).ToUpperInvariant() is ".MD" or ".MARKDOWN" or ".MDOWN" or ".MKD";

    internal static string[] Lines(string text) => text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);

    /// <summary>The mermaid blocks in order. One without a closing fence goes on to the end of its quote or of the text.</summary>
    internal static IEnumerable<MarkdownBlock> Diagrams(string text) => Blocks(Lines(text)).Where(static block => block.IsMermaid);

    internal static IEnumerable<MarkdownBlock> Blocks(string[] lines) {
        for (int i = 0; i < lines.Length; i++) {
            Match match = Opening.Match(lines[i]);
            if (!match.Success)
                continue;
            string prefix = match.Groups[1].Value, fence = match.Groups[2].Value, info = match.Groups[3].Value;
            bool isMermaid = Mermaid.IsMatch(info);
            // What stands in another ::: container is Markdown again.
            if ((fence[0] == '`' && info.Contains('`', StringComparison.Ordinal)) || (fence[0] == ':' && !isMermaid))
                continue;
            int quotes = prefix.AsSpan().Count('>'), indent = prefix.Length - (prefix.LastIndexOf('>') + 1), opened = i;
            var own = new List<string>();
            var before = new List<int>();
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
                if (isMermaid) {
                    own.Add(line[spaces..].ToString());
                    before.Add(lines[end].Length - line.Length + spaces);
                }
            }
            i = isClosed ? end : end - 1;
            yield return new(string.Join('\n', own), isMermaid, opened, i, prefix, before);
        }
    }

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
