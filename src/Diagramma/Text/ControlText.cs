using System.Buffers;
using System.Diagnostics.CodeAnalysis;

namespace Diagramma.Text;

/// <summary>
/// Text from a diagram's source, or a name a host was given, in a sentence for people: a diagnostic, a code frame, an exception. A
/// terminal obeys control characters (ESC, U+009B and the others), a line break can fake a line of a log, and a BiDi control can show
/// the quoted source in another order; so each is written as one visible character, which keeps the columns where they are.
/// </summary>
internal static class ControlText {
    /// <summary>
    /// The UTF-16 units shown: C0, DEL, C1, the line and paragraph separators, the BiDi controls (<see cref="Layout.BidiText.Controls"/>)
    /// and the blanks of no width that no script or emoji sequence is built with (U+200B, U+2060-2064, U+FEFF). The joiners U+200C and
    /// U+200D, the variation selectors and the tag characters stay: Persian, Indic scripts, emoji and flags are written with them.
    /// </summary>
    private static readonly SearchValues<char> s_hidden = SearchValues.Create(Hidden());

    private static char[] Hidden() {
        const string named = "\u007F\u061C\u200B\u200E\u200F\u2028\u2029\u202A\u202B\u202C\u202D\u202E\u2060\u2061\u2062\u2063\u2064\u2066\u2067\u2068\u2069\uFEFF";
        char[] hidden = new char[64 + named.Length];
        for (int i = 0; i < 32; i++)
            (hidden[i], hidden[32 + i]) = ((char)i, (char)(0x80 + i));
        named.CopyTo(hidden.AsSpan(64));
        return hidden;
    }

    /// <summary><paramref name="text"/> itself when it holds nothing hidden, else a copy with each one visible.</summary>
    [return: NotNullIfNotNull(nameof(text))]
    internal static string? Visible(string? text) =>
        text is null || text.AsSpan().IndexOfAny(s_hidden) < 0 ? text : string.Create(text.Length, text, static (target, source) => {
            source.CopyTo(target);
            Show(target);
        });

    /// <summary>C0, C1 and DEL, the first of <see cref="Hidden"/>.</summary>
    private static readonly SearchValues<char> s_controls = SearchValues.Create(Hidden().AsSpan(0, 65));

    /// <summary>
    /// An accessible title or description without its control characters: a line break of any kind is a line feed, a tab a space, and
    /// the others go, since a screen reader has no use for them and a host may print the text.
    /// </summary>
    [return: NotNullIfNotNull(nameof(text))]
    internal static string? Accessible(string? text) {
        if (text is null || text.AsSpan().IndexOfAny(s_controls) is not (>= 0 and int first))
            return text;
        char[] kept = ArrayPool<char>.Shared.Rent(text.Length);
        text.AsSpan(0, first).CopyTo(kept);
        int length = first;
        for (int i = first; i < text.Length; i++) {
            char c = text[i];
            if (c == '\t')
                kept[length++] = ' ';
            else if (c == '\r' ? i + 1 == text.Length || text[i + 1] != '\n' : c == '\n')
                kept[length++] = '\n';
            else if (!s_controls.Contains(c))
                kept[length++] = c;
        }
        string result = new(kept, 0, length);
        ArrayPool<char>.Shared.Return(kept);
        return length == text.Length && result == text ? text : result;
    }

    /// <summary>Writes a tab as a space, each other C0 character and DEL as its picture (␛, ␊, ␡), and the rest, which have none, as U+FFFD.</summary>
    internal static void Show(Span<char> text) {
        for (int at; (at = text.IndexOfAny(s_hidden)) >= 0; text = text[(at + 1)..])
            text[at] = text[at] switch { '\t' => ' ', < ' ' => (char)('\u2400' + text[at]), '\u007F' => '\u2421', _ => '\uFFFD' };
    }
}
