using System.Buffers;
using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace Diagramma.Mermaid;

/// <summary>
/// Mermaid's text rules for labels, shared by every diagram type: delimiters, entity codes (<c>#35;</c>, <c>#quot;</c>,
/// <c>&amp;amp;</c>) and <c>&lt;br&gt;</c> line breaks. Syntax-tree spans hold the raw text; hosts call this to display it.
/// Icon references (<c>fa:fa-car</c>) are found but never mapped to glyphs; that is up to the renderer.
/// </summary>
public static class MermaidText {
    /// <summary>
    /// Every control character but the line feed. Mermaid's SVG text shows a tab, vertical tab, form feed, carriage return
    /// or NEL as white space and the rest as nothing.
    /// </summary>
    private static readonly SearchValues<char> s_blanks = SearchValues.Create("\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u0009\u000B\u000C\u000D\u000E\u000F\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F\u007F\u0080\u0081\u0082\u0083\u0084\u0085\u0086\u0087\u0088\u0089\u008A\u008B\u008C\u008D\u008E\u008F\u0090\u0091\u0092\u0093\u0094\u0095\u0096\u0097\u0098\u0099\u009A\u009B\u009C\u009D\u009E\u009F");
    /// <summary>What <see cref="Decode(ReadOnlySpan{char})"/> has to look at: entity and tag starts, a written break's backslash, and <see cref="s_blanks"/>.</summary>
    private static readonly SearchValues<char> s_decoded = SearchValues.Create("&#<\\\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u0009\u000B\u000C\u000D\u000E\u000F\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F\u007F\u0080\u0081\u0082\u0083\u0084\u0085\u0086\u0087\u0088\u0089\u008A\u008B\u008C\u008D\u008E\u008F\u0090\u0091\u0092\u0093\u0094\u0095\u0096\u0097\u0098\u0099\u009A\u009B\u009C\u009D\u009E\u009F");
    /// <summary>0 to 9. The span searches over a char range allocate before tier-up in .NET's precompiled Windows code; this does not.</summary>
    /// <summary>What ends the word that a statement starts with.</summary>
    internal static readonly SearchValues<char> WordEnds = SearchValues.Create(" \t\r\n:{([\"");
    internal static readonly SearchValues<char> Digits = SearchValues.Create("0123456789");
    private static readonly SearchValues<char> s_asciiLetters = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");
    /// <summary>
    /// Mermaid 13's named character references (<c>core/text/entities.ts</c>): a small set that labels use, HTML's legacy
    /// names first. A name that is not here stays as written.
    /// </summary>
    private static readonly (string Name, char Value)[] s_namedReferences = [
        ("amp", '&'), ("lt", '<'), ("gt", '>'), ("quot", '"'), ("nbsp", '\u00A0'), ("shy", '\u00AD'), ("copy", '\u00A9'), ("reg", '\u00AE'),
        ("deg", '\u00B0'), ("plusmn", '\u00B1'), ("times", '\u00D7'), ("divide", '\u00F7'), ("middot", '\u00B7'), ("sect", '\u00A7'),
        ("para", '\u00B6'), ("pound", '\u00A3'), ("yen", '\u00A5'), ("cent", '\u00A2'), ("laquo", '\u00AB'), ("raquo", '\u00BB'),
        ("apos", '\''), ("trade", '\u2122'), ("bull", '\u2022'), ("hellip", '\u2026'), ("ndash", '\u2013'), ("mdash", '\u2014'),
        ("lsquo", '\u2018'), ("rsquo", '\u2019'), ("ldquo", '\u201C'), ("rdquo", '\u201D'), ("euro", '\u20AC'), ("larr", '\u2190'),
        ("rarr", '\u2192'), ("uarr", '\u2191'), ("darr", '\u2193'), ("harr", '\u2194'), ("rArr", '\u21D2'), ("lArr", '\u21D0'),
        ("hArr", '\u21D4'), ("ne", '\u2260'), ("le", '\u2264'), ("ge", '\u2265'), ("infin", '\u221E'), ("check", '\u2713'),
        ("hearts", '\u2665'), ("colon", ':'), ("semi", ';'), ("vert", '|'), ("verbar", '|'), ("lpar", '('), ("rpar", ')'), ("lsqb", '['),
        ("rsqb", ']'), ("lcub", '{'), ("rcub", '}'), ("num", '#'), ("excl", '!'), ("quest", '?'), ("commat", '@'), ("equals", '='),
        ("plus", '+'), ("comma", ','), ("period", '.'), ("sol", '/'), ("bsol", '\\'), ("grave", '`'), ("lowbar", '_'), ("percnt", '%'),
        ("dollar", '$'), ("ast", '*'),
    ];
    /// <summary>The lookups over <see cref="s_namedReferences"/>, built on the first named reference: frozen tables cost JIT time at a cold start.</summary>
    private static class NamedReferences {
        /// <summary>The names of <see cref="s_namedReferences"/>, as in Mermaid 13.</summary>
        internal static readonly FrozenDictionary<string, char>.AlternateLookup<ReadOnlySpan<char>> All =
            s_namedReferences.ToFrozenDictionary(static entry => entry.Name, static entry => entry.Value, StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();
        /// <summary>The first 20 names, which HTML also reads without a <c>;</c>, even at the start of a longer word.</summary>
        internal static readonly FrozenDictionary<string, char>.AlternateLookup<ReadOnlySpan<char>> Legacy =
            s_namedReferences[..20].ToFrozenDictionary(static entry => entry.Name, static entry => entry.Value, StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();
    }

    /// <summary>Whether <see cref="Decode(ReadOnlySpan{char})"/> would change <paramref name="text"/>: it holds an entity or tag start, a backslash, or a control character other than the line feed.</summary>
    internal static bool NeedsDecoding(ReadOnlySpan<char> text) => text.ContainsAny(s_decoded);

    /// <summary>A protected lexical entity token; unknown word names remain text rather than comments.</summary>
    internal static int HashEntityLength(ReadOnlySpan<char> text) => !text.IsEmpty && text[0] == '#' ? EntityLength(text) : 0;

    /// <summary>
    /// The body of a Langium string (radar, packet, …) with its escapes applied. Mermaid draws such a string as plain
    /// SVG text, where the white space of <c>\n</c>, <c>\r</c>, <c>\t</c>, <c>\v</c> and <c>\f</c> collapses to a space;
    /// <c>\b</c> and <c>\0</c> have no glyph and are dropped; any other escaped character
    /// stands for itself. A backslash drawn before an <c>n</c> (written <c>\\n</c>) is given as a reference, so that
    /// <see cref="Decode(ReadOnlySpan{char})"/> reads no line break there: a git label has none. Returns <paramref name="text"/>
    /// itself when it has no backslash, else the result in <paramref name="scratch"/> or, when that is too short, a new array.
    /// Mermaid 13 breaks a line there instead in the labels it reads by its label rule (radar, packet, wardley): with
    /// <paramref name="lineFeeds"/>, a <c>\n</c> escape is a line feed, and with <paramref name="writtenBreaks"/> a <c>\\n</c> is
    /// given as a written <c>\n</c>, which <see cref="Decode(ReadOnlySpan{char})"/> breaks; a git branch name breaks only at the former.
    /// </summary>
    internal static ReadOnlySpan<char> UnescapeLangium(ReadOnlySpan<char> text, Span<char> scratch, bool lineFeeds = false, bool writtenBreaks = false) {
        int slash = text.IndexOf('\\');
        if (slash < 0)
            return text;
        int capacity = text[slash..].Contains(@"\\n", StringComparison.OrdinalIgnoreCase) ? text.Length * 2 : text.Length;
        Span<char> buffer = capacity <= scratch.Length ? scratch : new char[capacity];
        text[..slash].CopyTo(buffer);
        int length = slash;
        for (int at = slash; at < text.Length; at++) {
            char character = text[at];
            if (character == '\\' && at + 1 < text.Length) {
                switch (text[++at]) {
                    case 'b' or '0':
                        continue;
                    case 'n' when lineFeeds:
                        character = '\n';
                        break;
                    case 'n' or 'r' or 't' or 'v' or 'f':
                        character = ' ';
                        break;
                    case '\\' when writtenBreaks:
                        character = '\\';
                        break;
                    case '\\' when at + 1 < text.Length && text[at + 1] is 'n' or 'N':
                        "&#92;".CopyTo(buffer[length..]);
                        length += 5;
                        continue;
                    case var escaped:
                        character = escaped;
                        break;
                }
            }
            buffer[length++] = character;
        }
        return buffer[..length];
    }

    /// <summary>A hash or HTML entity token whose semicolon belongs to the text.</summary>
    internal static int EntityLength(ReadOnlySpan<char> text) {
        if (text.Length < 3 || text[0] is not ('#' or '&'))
            return 0;
        int start = text[0] == '&' && text[1] == '#' ? 2 : 1;
        int end = start;
        while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] == '_'))
            end++;
        return end > start && end < text.Length && text[end] == ';' ? end + 1 : 0;
    }

    /// <summary>The text with each code <c>#\w+;</c>, letters of any script, as <paramref name="replace"/> gives it.</summary>
    internal static string ReplaceCodes(string text, Func<string, string> replace) {
        StringBuilder? result = null;
        int kept = 0, at = 0;
        while (text.AsSpan(at).IndexOf('#') is >= 0 and var next) {
            int start = at + next, end = start + 1;
            while (end < text.Length && IsWord(text[end]))
                end++;
            at = end;
            if (end == start + 1 || end == text.Length || text[end] != ';')
                continue;
            at++;
            (result ??= new(text.Length)).Append(text, kept, start - kept).Append(replace(text[start..at]));
            kept = at;
        }
        return result?.Append(text, kept, text.Length - kept).ToString() ?? text;

        // \w of .NET.
        static bool IsWord(char character) => char.IsLetterOrDigit(character)
            || char.GetUnicodeCategory(character) is UnicodeCategory.NonSpacingMark or UnicodeCategory.ConnectorPunctuation;
    }

    /// <summary>The text inside one pair of double quotes, single quotes or backticks, and which pair it was.</summary>
    public static ReadOnlySpan<char> Unquote(ReadOnlySpan<char> text, out TextForm form) {
        form = TextForm.Plain;
        if (text.Length < 2 || text[0] != text[^1])
            return text;
        form = text[0] switch { '"' => TextForm.Quoted, '\'' => TextForm.SingleQuoted, '`' => TextForm.Backtick, _ => TextForm.Plain };
        if (form == TextForm.Plain)
            return text;
        text = text[1..^1];
        if (form == TextForm.Quoted && text.Length >= 2 && text[0] == '`' && text[^1] == '`') {
            form |= TextForm.Markdown;
            text = text[1..^1];
        }

        return text;
    }

    /// <summary>
    /// Turns authored <c>&lt;br&gt;</c>, <c>&lt;br/&gt;</c> and <c>&lt;br /&gt;</c>, and a written <c>\n</c> (a backslash and an
    /// <c>n</c> or <c>N</c>) outside <c>$$…$$</c> math, into line feeds, except written ones at the end, then decodes character references
    /// once, as Mermaid 13 does: <c>#name;</c> and <c>#123;</c> codes, and <c>&amp;name;</c>, <c>&amp;#123;</c> and <c>&amp;#x7B;</c>
    /// references, where a numeric reference or one of HTML's legacy names needs no <c>;</c>. A name Mermaid does not know stays
    /// as written, and NUL or an invalid code point is U+FFFD. Entity-encoded tags remain literal text. As in Mermaid's SVG
    /// text, a tab, vertical tab, form feed, carriage return or NEL is a space (a carriage return before a line feed is dropped),
    /// and other control characters (BEL, ESC …) are drawn as nothing, so they are dropped.
    /// </summary>
    public static string Decode(ReadOnlySpan<char> text) {
        if (!text.ContainsAny(s_decoded))
            return text.ToString();
        const int StackLimit = 256;
        char[]? rented = null;
        Span<char> buffer = text.Length <= StackLimit ? stackalloc char[StackLimit] : (rented = ArrayPool<char>.Shared.Rent(text.Length));
        try {
            return new string(buffer[..Decode(text, buffer, breaks: true)]);
        }
        finally {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented);
        }
    }

    /// <summary>
    /// <see cref="Decode(ReadOnlySpan{char})"/> for text that is no label as written: an id, or text whose written breaks were
    /// already read. A <c>\n</c> in it stays. Without <paramref name="htmlBreaks"/> a <c>&lt;br&gt;</c> stays as written too, as in a git
    /// id, tag or branch name (diagram-gitgraph parser/convert.ts, D263).
    /// </summary>
    internal static string DecodeReferences(ReadOnlySpan<char> text, bool htmlBreaks = true) {
        if (!text.ContainsAny(s_decoded))
            return text.ToString();
        TextBufferWriter writer = TextBufferWriter.Rent();
        try {
            writer.Advance(Decode(text, writer.GetSpan(text.Length), breaks: false, htmlBreaks));
            return writer.ToString();
        }
        finally {
            TextBufferWriter.Return(writer);
        }
    }

    /// <summary>
    /// <paramref name="text"/> with each written <c>\n</c> as a line feed, and the rest as written, for a reader that splits lines
    /// before it decodes; <paramref name="text"/> itself when it has none.
    /// </summary>
    internal static string ReadBreaks(string text) {
        if (!text.Contains("\\n", StringComparison.OrdinalIgnoreCase))
            return text;
        TextBufferWriter writer = TextBufferWriter.Rent();
        try {
            ReadOnlySpan<char> source = WithoutEndBreaks(text);
            int mathEnd = 0;
            for (int i = 0; i < source.Length; i++) {
                if (IsBreak(source, i, ref mathEnd)) {
                    writer.Write('\n');
                    i++;
                }
                else
                    writer.Write(source[i]);
            }
            return writer.ToString();
        }
        finally {
            TextBufferWriter.Return(writer);
        }
    }

    /// <summary>
    /// Whether a written <c>\n</c> stands at <paramref name="at"/>. Math is passed over, as its TeX holds such pairs (<c>\neq</c>):
    /// <paramref name="mathEnd"/> is where the last math found ends.
    /// </summary>
    private static bool IsBreak(ReadOnlySpan<char> text, int at, ref int mathEnd) {
        if (at < mathEnd || at + 1 >= text.Length)
            return false;
        // With no "$$" after this one, no later one closes either.
        if (text[at] == '$' && text[at + 1] == '$')
            mathEnd = text[(at + 2)..].IndexOf("$$") is var close and >= 0 ? at + close + 4 : mathEnd;
        return text[at] == '\\' && text[at + 1] is 'n' or 'N';
    }

    /// <summary>Drops the written <c>\n</c>s at the end of <paramref name="text"/>, with the white space around them, as Mermaid 13 does.</summary>
    private static ReadOnlySpan<char> WithoutEndBreaks(ReadOnlySpan<char> text) {
        while (text.TrimEnd() is [.., '\\', 'n' or 'N'] end)
            text = end[..^2].TrimEnd();
        return text;
    }

    /// <summary>Writes the decoded form of <paramref name="text"/> (see <see cref="Decode(ReadOnlySpan{char})"/>) to <paramref name="destination"/>, without allocating.</summary>
    public static void Decode(ReadOnlySpan<char> text, IBufferWriter<char> destination) {
        ArgumentNullException.ThrowIfNull(destination);
        if (!text.ContainsAny(s_decoded))
            destination.Write(text);
        else
            destination.Advance(Decode(text, destination.GetSpan(text.Length), breaks: true));
    }

    /// <summary>Decodes <paramref name="text"/> into <paramref name="destination"/>, which is at least as long: decoding never lengthens text. Returns the length written.</summary>
    private static int Decode(ReadOnlySpan<char> text, Span<char> destination, bool breaks, bool htmlBreaks = true) {
        if (breaks)
            text = WithoutEndBreaks(text);
        int length = 0, mathEnd = 0;
        for (int i = 0; i < text.Length; i++) {
            if (breaks && IsBreak(text, i, ref mathEnd)) {
                destination[length++] = '\n';
                i++;
                continue;
            }
            char character = text[i];
            int used;
            Rune decoded;
            switch (character) {
                case '<' when htmlBreaks && BreakLength(text[i..]) is > 0 and var lineBreak:
                    destination[length++] = '\n';
                    i += lineBreak - 1;
                    continue;
                case '#' when (i == 0 || text[i - 1] != '&') && HashReference(text[(i + 1)..], out decoded, out used):
                case '&' when Reference(text[(i + 1)..], out decoded, out used):
                    length += Put(decoded, destination[length..]);
                    i += used;
                    continue;
                case '\r' when i + 1 < text.Length && text[i + 1] == '\n':
                    continue;
            }
            if (char.IsSurrogate(character))
                destination[length++] = character;
            else
                length += Put(new Rune(character), destination[length..]);
        }
        return length;
    }

    /// <summary>Writes one decoded character as Mermaid's SVG text shows it: white-space controls as a space, other controls as nothing.</summary>
    private static int Put(Rune rune, Span<char> destination) {
        switch (rune.Value) {
            case '\t' or '\v' or '\f' or '\r' or 0x85:
                destination[0] = ' ';
                return 1;
            case '\n':
                destination[0] = '\n';
                return 1;
            case < 0x20 or (>= 0x7F and < 0xA0):
                return 0;
            default:
                return rune.EncodeToUtf16(destination);
        }
    }

    /// <summary>
    /// A <c>#123;</c> or <c>#name;</c> code after its <c>#</c>, as Mermaid reads it: as the reference <c>&amp;123;</c> or
    /// <c>&amp;name;</c>. <paramref name="used"/> counts what it replaces after the <c>#</c>.
    /// </summary>
    private static bool HashReference(ReadOnlySpan<char> text, out Rune decoded, out int used) {
        decoded = default;
        used = 0;
        int end = text[..Math.Min(text.Length, 33)].IndexOf(';');
        if (end < 1)
            return false;
        ReadOnlySpan<char> body = text[..end];
        if (!body.ContainsAnyExcept(MermaidText.Digits)) {
            decoded = CodePoint(body, 10);
            used = end + 1;
            return true;
        }
        if (body.ContainsAnyExcept(s_asciiLetters) || !Named(body, semicolon: true, out char value, out int letters))
            return false;
        decoded = new Rune(value);
        used = letters == body.Length ? end + 1 : letters;
        return true;
    }

    /// <summary>
    /// A character reference after its <c>&amp;</c>, as HTML reads one in text and Mermaid 13 decodes it: <c>#123</c>,
    /// <c>#x7B</c> or a name, each with an optional <c>;</c>. <paramref name="used"/> counts what it replaces after the <c>&amp;</c>.
    /// </summary>
    private static bool Reference(ReadOnlySpan<char> text, out Rune decoded, out int used) {
        decoded = default;
        used = 0;
        if (text.IsEmpty)
            return false;
        if (text[0] == '#') {
            bool hex = text.Length > 1 && text[1] is 'x' or 'X';
            int start = hex ? 2 : 1;
            int end = start;
            while (end < text.Length && (hex ? char.IsAsciiHexDigit(text[end]) : char.IsAsciiDigit(text[end])))
                end++;
            if (end == start)
                return false;
            decoded = CodePoint(text[start..end], hex ? 16 : 10);
            used = end < text.Length && text[end] == ';' ? end + 1 : end;
            return true;
        }
        if (!char.IsAsciiLetter(text[0]))
            return false;
        int nameEnd = 1;
        while (nameEnd < text.Length && char.IsAsciiLetterOrDigit(text[nameEnd]))
            nameEnd++;
        bool semicolon = nameEnd < text.Length && text[nameEnd] == ';';
        if (!Named(text[..nameEnd], semicolon, out char value, out int letters))
            return false;
        decoded = new Rune(value);
        used = letters == nameEnd && semicolon ? nameEnd + 1 : letters;
        return true;
    }

    /// <summary>The whole <paramref name="name"/> when it ends at a <c>;</c> and is known, else the longest legacy name it starts with.</summary>
    private static bool Named(ReadOnlySpan<char> name, bool semicolon, out char value, out int letters) {
        letters = name.Length;
        if (semicolon && NamedReferences.All.TryGetValue(name, out value))
            return true;
        for (letters = name.Length; letters > 1; letters--) {
            if (NamedReferences.Legacy.TryGetValue(name[..letters], out value))
                return true;
        }
        value = default;
        return false;
    }

    /// <summary>The code point of a numeric reference; NUL, surrogates and values past U+10FFFF are U+FFFD, as in HTML.</summary>
    private static Rune CodePoint(ReadOnlySpan<char> digits, int radix) {
        int value = 0;
        foreach (char digit in digits) {
            value = (value * radix) + (radix == 16 ? HexConverter(digit) : digit - '0');
            if (value > 0x10FFFF)
                return Rune.ReplacementChar;
        }
        return value > 0 && Rune.IsValid(value) ? new Rune(value) : Rune.ReplacementChar;

        static int HexConverter(char digit) => digit <= '9' ? digit - '0' : (digit | 0x20) - 'a' + 10;
    }

    /// <summary>
    /// A Font Awesome reference at the start of <paramref name="text"/>: <c>fa:fa-car</c>, or <c>fab:</c>, <c>fak:</c>,
    /// <c>fal:</c>, <c>far:</c> or <c>fas:</c>. <paramref name="prefix"/> is the part before the colon,
    /// <paramref name="name"/> the icon class (<c>fa-car</c>) and <paramref name="rest"/> the text after it.
    /// </summary>
    public static bool TryGetIcon(ReadOnlySpan<char> text, out ReadOnlySpan<char> prefix, out ReadOnlySpan<char> name, out ReadOnlySpan<char> rest) {
        prefix = name = rest = default;
        int colon = text.IndexOf(':');
        if (colon is not (2 or 3) || !text.StartsWith("fa") || (colon == 3 && text[2] is not ('b' or 'k' or 'l' or 'r' or 's')) || !text[(colon + 1)..].StartsWith("fa-"))
            return false;
        int end = colon + 4;
        while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] is '-' or '_'))
            end++;
        if (end == colon + 4)
            return false;
        prefix = text[..colon];
        name = text[(colon + 1)..end];
        rest = text[end..];
        return true;
    }

    /// <summary>Whether <paramref name="text"/> holds an icon reference anywhere: Mermaid's <c>(fa[bdklrs]?):fa-([\w-]+)</c>, with no left boundary.</summary>
    internal static bool HasIcon(ReadOnlySpan<char> text) {
        while (text.IndexOf(":fa-") is var colon and >= 0) {
            ReadOnlySpan<char> prefix = text[..colon];
            text = text[(colon + 4)..];
            if (!text.IsEmpty && (char.IsAsciiLetterOrDigit(text[0]) || text[0] is '_' or '-')
                && (prefix.EndsWith("fa") || prefix is [.., 'f', 'a', 'b' or 'd' or 'k' or 'l' or 'r' or 's']))
                return true;
        }
        return false;
    }

    /// <summary>
    /// <paramref name="text"/> without the directives and comment lines in it, which Mermaid removes before it reads a diagram; the
    /// text itself when it has none.
    /// </summary>
    internal static ReadOnlySpan<char> WithoutComments(ReadOnlySpan<char> text) =>
        text.IndexOf("%%", StringComparison.Ordinal) < 0 ? text : CutText.Cooked(text);

    /// <summary>The length of the break tag <paramref name="text"/> starts with, as Mermaid 13 reads one (<c>&lt;br\s*/?&gt;</c>), or 0.</summary>
    private static int BreakLength(ReadOnlySpan<char> text) {
        if (!text.StartsWith("<br", StringComparison.OrdinalIgnoreCase))
            return 0;
        int at = 3;
        while (at < text.Length && char.IsWhiteSpace(text[at]))
            at++;
        if (at < text.Length && text[at] == '/')
            at++;
        return at < text.Length && text[at] == '>' ? at + 1 : 0;
    }

    /// <summary>A label with its runs of spaces and tabs as one space each, as Mermaid 13 measures and draws it (core/src/text/label.ts collapsed).</summary>
    internal static string OneSpace(string value) {
        if (!value.Contains("  ", StringComparison.Ordinal) && !value.Contains('\t'))
            return value;
        char[] rented = ArrayPool<char>.Shared.Rent(value.Length);
        int length = 0;
        foreach (char c in value) {
            char kept = c == '\t' ? ' ' : c;
            if (kept != ' ' || length == 0 || rented[length - 1] != ' ')
                rented[length++] = kept;
        }
        string result = new(rented, 0, length);
        ArrayPool<char>.Shared.Return(rented);
        return result;
    }
}
