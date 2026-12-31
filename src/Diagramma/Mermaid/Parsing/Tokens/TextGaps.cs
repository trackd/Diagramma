namespace Diagramma.Mermaid.Parsing.Tokens;

/// <summary>A range inside the text of <see cref="Text"/> that the label leaves out.</summary>
internal readonly record struct TextGap(SourceSpan Text, SourceSpan Gap);

/// <summary>
/// Labels whose text runs over what a jison lexer matched without returning a token (<c>accDescr {}</c>, a dead rule): the
/// grammar joins the tokens on either side, so the label is its source range less those ranges. A label stays one
/// <see cref="SourceSpan"/>; only one that has a gap adds rows to a side table, which the common path never makes.
/// </summary>
internal static class TextGaps {
    /// <summary>Records that the label at <paramref name="text"/> leaves out <paramref name="gap"/>.</summary>
    internal static void Add(MermaidDocument document, SourceSpan text, SourceSpan gap) {
        if (!gap.IsEmpty)
            document.Table<TextGap>().Items.Add(new(text, gap));
    }

    /// <summary>
    /// The text of the label at <paramref name="span"/> less its gaps: the source itself when it has none, else written into
    /// <paramref name="scratch"/> when it fits. The directives in it are cut too, as Mermaid 13's v12 source view cuts them from the
    /// whole text before the lexer reads it (core parser-kit/source-view.ts), so <c>"a%%{init: {}}%%b"</c> is <c>"ab"</c>.
    /// </summary>
    internal static ReadOnlySpan<char> Text(MermaidDocument document, SourceSpan span, Span<char> scratch) =>
        MermaidText.WithoutComments(Gapless(document, span, scratch));

    private static ReadOnlySpan<char> Gapless(MermaidDocument document, SourceSpan span, Span<char> scratch) {
        ReadOnlySpan<char> text = document.Text(span);
        ReadOnlySpan<TextGap> gaps = document.TableItems<TextGap>();
        if (!Has(gaps, span))
            return text;
        Span<char> buffer = text.Length <= scratch.Length ? scratch : new char[text.Length];
        int length = 0;
        for (int index = 0; index < text.Length; index++) {
            if (!Inside(gaps, span, span.Start + index))
                buffer[length++] = text[index];
        }
        return buffer[..length];
    }

    private static bool Has(ReadOnlySpan<TextGap> gaps, SourceSpan span) {
        foreach (TextGap gap in gaps) {
            if (gap.Text == span)
                return true;
        }

        return false;
    }

    // A gap may be recorded twice, when a statement's texts are read again; a character inside either is left out once.
    private static bool Inside(ReadOnlySpan<TextGap> gaps, SourceSpan span, int at) {
        foreach (TextGap gap in gaps) {
            if (gap.Text == span && at >= gap.Gap.Start && at < gap.Gap.End)
                return true;
        }

        return false;
    }
}
