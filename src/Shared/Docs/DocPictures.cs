using System.Text.RegularExpressions;

namespace Diagramma.Shared.Docs;

/// <summary>An image of a Markdown file.</summary>
/// <param name="Line">Its line, from 0.</param>
/// <param name="Column">The column it starts at, from 1.</param>
/// <param name="Target">The file it names, as it is written, without the signs of a web address.</param>
internal sealed record DocImage(int Line, int Column, string Target);

/// <summary>A diagram of a Markdown file with the image that shows it, or the one above it that no longer does.</summary>
internal sealed record DocDiagram(MarkdownBlock Block, DocImage? Image, DocImage? Lost);

/// <summary>Finds which image of a Markdown text belongs to which diagram.</summary>
internal static partial class DocPictures {
    // An image that is alone on its line, or alone in a link.
    [GeneratedRegex(@"^\[?!\[(?:[^\]\\]|\\.)*\]\(\s*(?:<(?<url>[^<>]*)>|(?<url>[^\s()<>]+))(?:\s+(?:""[^""]*""|'[^']*'))?\s*\)(?:\]\([^()]*\))?\s*$", RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]
    private static partial Regex Image { get; }

    // The marks of quotes and lists.
    [GeneratedRegex(@"^(?:[ \t]|>|[-*+][ \t]|[0-9]{1,9}[.)][ \t])*", RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]
    private static partial Regex Marks { get; }

    [GeneratedRegex(@"^(?:<details(?:\s[^<>]*)?>)?\s*(?:<summary(?:\s[^<>]*)?>.*</summary>)?\s*$", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]
    private static partial Regex Opening { get; }

    internal static List<DocDiagram> Find(string text) {
        string[] lines = Markdown.Lines(text);
        var found = new List<DocDiagram>();
        DocImage? last = null;
        bool isRight = false;
        int next = 0;
        foreach (MarkdownBlock block in Markdown.Blocks(lines)) {
            for (; next < block.Line; next++)
                Read(next);
            next = block.EndLine + 1;
            if (!block.IsMermaid) {
                isRight = false;
                continue;
            }
            found.Add(new(block, isRight ? last : null, isRight ? null : last));
            (last, isRight) = (null, false);
        }
        return found;

        void Read(int line) {
            int marks = Marks.Match(lines[line]).Length;
            string rest = lines[line][marks..];
            if (Image.Match(rest) is { Success: true } image) {
                last = Local(image.Groups["url"].Value) is { } target ? new(line, marks + 1, target) : null;
                isRight = last is not null;
            }
            else if (!Opening.IsMatch(rest)) {
                isRight = false;
            }
        }
    }

    /// <summary>The file of an address, or null for what is no SVG or PNG beside the Markdown.</summary>
    private static string? Local(string url) {
        int end = url.AsSpan().IndexOfAny('?', '#');
        if (end >= 0)
            url = url[..end];
        // A colon ends the scheme of an address, and of a Windows path the drive.
        return !url.Contains(':', StringComparison.Ordinal) && !url.StartsWith("//", StringComparison.Ordinal)
            && Path.GetExtension(url).ToUpperInvariant() is ".SVG" or ".PNG" ? Uri.UnescapeDataString(url) : null;
    }
}
