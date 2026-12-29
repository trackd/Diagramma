namespace Diagramma.Mermaid.Syntax;

/// <summary>
/// How a text value was delimited in the source. The value's span always excludes the delimiters; this records which
/// ones were there. <see cref="Markdown"/> marks backticks inside quotes, such as <c>"`text`"</c>; each grammar controls which quote forms permit it.
/// </summary>
[Flags]
public enum TextForm : byte {
    /// <summary>Written without delimiters.</summary>
    Plain = 0,
    /// <summary>Written in double quotes.</summary>
    Quoted = 1,
    /// <summary>Written in single quotes.</summary>
    SingleQuoted = 2,
    /// <summary>Written in backticks.</summary>
    Backtick = 4,
    /// <summary>A markdown string: backticks inside a quote form supported by the grammar.</summary>
    Markdown = 8,
}

/// <summary>Splits a written value into its delimiters and the span inside them.</summary>
internal static class TextForms {
    /// <summary>
    /// The span inside the delimiters of <paramref name="written"/>, considering only the forms in <paramref name="allowed"/>
    /// (<see cref="TextForm.Markdown"/> is recognised inside double quotes when allowed).
    /// </summary>
    internal static SourceSpan Inner(MermaidDocument document, SourceSpan written, TextForm allowed, out TextForm form) {
        ReadOnlySpan<char> text = document.Text(written);
        form = TextForm.Plain;
        if (text.Length < 2)
            return written;
        char open = text[0];
        if (open != text[^1])
            return written;
        TextForm found = open switch {
            '"' => TextForm.Quoted,
            '\'' => TextForm.SingleQuoted,
            '`' => TextForm.Backtick,
            _ => TextForm.Plain,
        };
        if (found == TextForm.Plain || (allowed & found) == 0)
            return written;
        form = found;
        SourceSpan inner = new(written.Start + 1, written.Length - 2);
        return found == TextForm.Quoted ? Markdown(document, inner, allowed, ref form) : inner;
    }

    internal static SourceSpan Inner(MermaidDocument document, SourceSpan written, TextForm allowed) => Inner(document, written, allowed, out _);

    internal static TextForm Of(MermaidDocument document, SourceSpan written, TextForm allowed) {
        Inner(document, written, allowed, out TextForm form);
        return form;
    }

    /// <summary>Strips the backticks of a markdown string from a span that is already inside double quotes.</summary>
    internal static SourceSpan Markdown(MermaidDocument document, SourceSpan quoted, TextForm allowed, ref TextForm form) {
        if ((allowed & TextForm.Markdown) == 0)
            return quoted;
        ReadOnlySpan<char> text = document.Text(quoted);
        if (text.Length < 2 || text[0] != '`' || text[^1] != '`')
            return quoted;
        form |= TextForm.Markdown;
        return new(quoted.Start + 1, quoted.Length - 2);
    }
}
