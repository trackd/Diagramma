using Diagramma.Text;

namespace Diagramma.Mermaid.Parsing.Tokens;

/// <summary>
/// Mermaid 13 cuts directives before it detects and lexes, so <c>archi%%{init: {}}%%tecture-beta</c> is the header word
/// <c>architecture-beta</c>. In the source view the word's pieces are moved together, behind blanks, so each type's own header
/// token reads the word and the text right after it; the view keeps the source's length. A directive that is never closed takes the
/// text after it as anywhere else (<see cref="Preamble.InlineDirectiveEnd"/>), line breaks included: what follows joins the word.
/// <see cref="Record"/> adds the directives that were cut.
/// </summary>
internal static class HeaderSplice {
    /// <summary>
    /// Rewrites the header word of <paramref name="source"/> (or of <paramref name="view"/>, when there is one) when a directive
    /// stands inside it or right after it, creating the view if needed; without allocating when there is none.
    /// <paramref name="wordEnd"/> is where the written word ends, its directives included, or 0 when nothing was cut.
    /// </summary>
    internal static char[]? View(ReadOnlySpan<char> source, char[]? view, out int wordEnd) {
        wordEnd = 0;
        ReadOnlySpan<char> text = view ?? source;
        if (!text.Contains("%%{", StringComparison.Ordinal))
            return view;
        int start = Preamble.HeaderStart(text);
        while (start < text.Length && text[start] is ' ' or '\t')
            start++;
        // The word, directives included: up to the first blank or line break outside a directive.
        int end = start;
        bool seen = false, cut = false;
        var closes = new DirectiveCloses();
        while (end < text.Length) {
            if (Preamble.InlineDirectiveEnd(text, end, ref closes) is var close and > 0) {
                end = close;
                cut |= seen;
                continue;
            }
            if (JavaScriptWhitespace.IsSpace(text[end]))
                break;
            (end, seen) = (end + 1, true);
        }
        if (!cut)
            return view;
        view ??= source.ToArray();
        int n = start;
        closes = default;
        for (int i = start; i < end;) {
            if (Preamble.InlineDirectiveEnd(view, i, ref closes) is var close and > 0)
                i = close;
            else
                view[n++] = view[i++];
        }
        view.AsSpan(start, n - start).CopyTo(view.AsSpan(end - (n - start)));
        view.AsSpan(start, end - n).Fill(' ');
        wordEnd = end;
        return view;
    }

    /// <summary>Records the directives that <see cref="View"/> cut from the header word, where the source has them.</summary>
    internal static void Record(MermaidDocument document) {
        for (int i = Preamble.HeaderStart(document.AuthoredText); i < document.HeaderWordEnd;)
            i = Preamble.AuthoredDirective(document, i) is var end and > 0 ? end : i + 1;
    }
}
