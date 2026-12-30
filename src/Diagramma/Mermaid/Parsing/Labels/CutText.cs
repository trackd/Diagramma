using Diagramma.Mermaid.Syntax;
using Diagramma.Text;

namespace Diagramma.Mermaid.Parsing.Labels;

/// <summary>
/// The text of a token that ran over what Mermaid's preprocessing cut (as <see cref="JisonText"/> cuts it): its source range
/// still holds the <c>%%{…}%%</c> directives and the whole-line <c>%%</c> comments, which the label never had.
/// </summary>
internal static class CutText {
    /// <summary>What may mark a directive's characters until the comment lines around it are found: noncharacters.</summary>
    private const string Marks = "\uFFFF\uFFFE\uFDD0\uFDD1\uFDD2\uFDD3\uFDD4\uFDD5\uFDD6\uFDD7\uFDD8\uFDD9\uFDDA\uFDDB\uFDDC\uFDDD\uFDDE\uFDDF";

    /// <summary>The first of <see cref="Marks"/> that <paramref name="text"/> does not have.</summary>
    private static char Unused(ReadOnlySpan<char> text) {
        foreach (char mark in Marks) {
            if (!text.Contains(mark))
                return mark;
        }
        return Marks[^1];
    }

    /// <summary>
    /// Blanks what Mermaid 13's source view cuts from <paramref name="document"/>'s body (core <c>parser-kit/source-view.ts</c>) in the
    /// document's own view, for a type whose lexer reads that view; false when the body has no <c>%%</c>. The directives are no longer
    /// in the view: record them with <see cref="Record"/>.
    /// </summary>
    internal static bool Cut(MermaidDocument document) {
        if (!document.SourceText[document.BodyStart..].Contains("%%", StringComparison.Ordinal))
            return false;
        CutText.Blank(document.OwnView(), document.BodyStart);
        return true;
    }

    /// <summary>Records the directives <see cref="Cut"/> took from the view, read from the authored text, as rows under the diagram.</summary>
    internal static void Record(MermaidDocument document) {
        ReadOnlySpan<char> written = document.AuthoredText;
        for (int at = Math.Max(document.BodyStart, document.HeaderWordEnd); written[at..].IndexOf("%%{", StringComparison.Ordinal) is var open and >= 0;) {
            at += open;
            int next = Preamble.AuthoredDirective(document, at);
            at = next < 0 ? at + 3 : next;
        }
    }

    /// <summary>
    /// Blanks what Mermaid's preprocessing cuts from <paramref name="view"/>, from <paramref name="from"/> on: the directives, then the
    /// comment lines with their line break. A word with a directive inside it is moved together, as <see cref="HeaderSplice"/> does.
    /// </summary>
    internal static void Blank(Span<char> view, int from) {
        char mark = Unused(view);
        bool marked = false;
        var closes = new DirectiveCloses();
        for (int at = from; view[at..].IndexOf("%%{", StringComparison.Ordinal) is var open and >= 0;) {
            at += open;
            int end = Preamble.InlineDirectiveEnd(view, at, ref closes);
            if (end < 0) {
                at += 3;
                continue;
            }
            view[at..end].Fill(mark);
            (at, marked) = (end, true);
        }
        // Behind a comment that was cut a line starts, though its line break is a blank by now.
        int cut = from;
        for (int at = from; view[at..].IndexOf("%%", StringComparison.Ordinal) is var open and >= 0;) {
            at += open;
            int start = at, text = at + 2;
            while (start > cut && (view[start - 1] == mark || JavaScriptWhitespace.IsSpace(view[start - 1]) && view[start - 1] is not ('\n' or '\r' or '\u2028' or '\u2029')))
                start--;
            while (text < view.Length && view[text] == mark)
                text++;
            if (start == from || (start > cut && view[start - 1] is not ('\n' or '\r' or '\u2028' or '\u2029')) || text == view.Length || view[text] is '{' or '\n' or '\r') {
                at += 2;
                continue;
            }
            int end = view[text..].IndexOfAny('\n', '\r') is var line and >= 0 ? text + line + 1 : view.Length;
            if (end < view.Length && view[end - 1] == '\r' && view[end] == '\n')
                end++;
            view[start..end].Fill(' ');
            at = cut = end;
        }
        if (!marked)
            return;
        for (int at = from; view[at..].IndexOf(mark) is var offset and >= 0;) {
            at += offset;
            int kept = at, next = at;
            if (at > from && !JavaScriptWhitespace.IsSpace(view[at - 1])) {
                for (; next < view.Length && !JavaScriptWhitespace.IsSpace(view[next]); next++) {
                    if (view[next] != mark)
                        view[kept++] = view[next];
                }
            }
            else {
                while (next < view.Length && view[next] == mark)
                    next++;
            }
            view[kept..next].Fill(' ');
            at = next;
        }
    }

    /// <summary>
    /// <paramref name="raw"/> without the directives, and then without the comment lines that start after a line break in it. Only a
    /// directive with a name is one: <c>%%{}%%</c> is text. One that is never closed takes the text after it as the parser's cut
    /// does (<see cref="Preamble.InlineDirectiveEnd"/>): <c>hi %%{wrap: foo bar</c> is <c>hi bar</c>.
    /// </summary>
    internal static string Cooked(ReadOnlySpan<char> raw) {
        if (raw.IndexOf("%%", StringComparison.Ordinal) < 0)
            return raw.ToString();
        TextBufferWriter builder = TextBufferWriter.Rent();
        try {
            // Directives first, as a comment may only start its line, or only end, once they are gone.
            int copied = 0;
            var closes = new DirectiveCloses();
            for (int at = 0; raw[at..].IndexOf("%%{", StringComparison.Ordinal) is var offset and >= 0;) {
                int open = at + offset;
                if (Preamble.InlineDirectiveEnd(raw, open, ref closes) is not (var end and >= 0)) {
                    at = open + 3;
                    continue;
                }
                builder.Write(raw[copied..open]);
                copied = at = end;
            }
            string? cut = null;
            if (copied > 0) {
                builder.Write(raw[copied..]);
                raw = cut = builder.ToString();
                builder.Clear();
            }
            copied = 0;
            int mark = -1;
            for (int i = 1; i < raw.Length; i++) {
                if (raw[i - 1] is not ('\n' or '\r' or '\u2028' or '\u2029') || LangiumTokens.CommentLine(raw, i, ref mark) is not (var end and >= 0))
                    continue;
                // CR LF is one line break: the line starts behind the LF.
                if (raw[i - 1] == '\r' && raw[i] == '\n')
                    continue;
                builder.Write(raw[copied..i]);
                copied = end;
                i = end - 1;
            }
            if (copied == 0)
                return cut ?? raw.ToString();
            builder.Write(raw[copied..]);
            return builder.ToString();
        }
        finally {
            TextBufferWriter.Return(builder);
        }
    }
}
