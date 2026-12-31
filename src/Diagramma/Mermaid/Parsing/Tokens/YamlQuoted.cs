namespace Diagramma.Mermaid.Parsing.Tokens;

/// <summary>
/// The quoted scalars of a front-matter line as Mermaid 13's YAML reader takes them (core/preprocess/yaml-text.ts
/// <c>quotedEnd</c>, yaml-scalar.ts <c>unescapeDouble</c>): a double-quoted value runs past <c>\</c> escapes, a
/// single-quoted one past <c>''</c>, and the body is decoded.
/// </summary>
internal static class YamlQuoted {
    /// <summary>The index of the quote that closes the one at <paramref name="text"/>[0], or -1 when the line does not close it.</summary>
    internal static int CloseOf(ReadOnlySpan<char> text) {
        char quote = text[0];
        for (int i = 1; i < text.Length; i++) {
            char character = text[i];
            if (quote == '"' && character == '\\')
                i++;
            else if (character == quote && quote == '\'' && i + 1 < text.Length && text[i + 1] == '\'')
                i++;
            else if (character == quote)
                return i;
        }
        return -1;
    }

    /// <summary>
    /// Decodes the <paramref name="body"/> of a one-line scalar quoted with <paramref name="quote"/>. <paramref name="value"/> is
    /// null when the body reads as written. False on an escape YAML does not have (Mermaid reports a YAML syntax error).
    /// </summary>
    internal static bool TryRead(ReadOnlySpan<char> body, char quote, out string? value) {
        value = null;
        int first = body.IndexOf(quote == '"' ? "\\" : "''");
        if (first < 0)
            return true;
        // Every escape is at least as long as what it stands for, so the decoded text fits in the body's length.
        Span<char> buffer = body.Length <= 256 ? stackalloc char[256] : new char[body.Length];
        body[..first].CopyTo(buffer);
        int length = first;
        for (int i = first; i < body.Length; i++) {
            char character = body[i];
            if (quote == '\'') {
                buffer[length++] = character;
                if (character == '\'')
                    i++;
                continue;
            }
            if (character != '\\') {
                buffer[length++] = character;
                continue;
            }
            if (!TryEscape(body[(i + 1)..], out char decoded, out char low, out int read))
                return false;
            buffer[length++] = decoded;
            if (low != '\0')
                buffer[length++] = low;
            i += read;
        }
        value = new string(buffer[..length]);
        return true;
    }

    /// <summary>
    /// The character the YAML escape at the start of <paramref name="text"/>, behind its backslash, stands for: Mermaid 13's core yaml-text.ts
    /// `ESCAPES`. <paramref name="second"/> is the low surrogate of a character past U+FFFF, else 0; <paramref name="read"/> is how much of
    /// the text the escape is. False for one YAML does not have.
    /// </summary>
    internal static bool TryEscape(ReadOnlySpan<char> text, out char first, out char second, out int read) {
        (first, second, read) = ('\0', '\0', 1);
        if (text.IsEmpty)
            return false;
        char escape = text[0];
        int digits = escape switch { 'x' => 2, 'u' => 4, 'U' => 8, _ => 0 };
        if (digits > 0) {
            if (text.Length <= digits || text.Slice(1, digits).ContainsAnyExcept(HexDigits) || !uint.TryParse(text.Slice(1, digits), NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out uint code) || code > 0x10ffff) {
                return false;
            }

            read += digits;
            if (code > char.MaxValue) {
                first = (char)(0xd800 + ((code - 0x10000) >> 10));
                second = (char)(0xdc00 + ((code - 0x10000) & 0x3ff));
            }
            else {
                first = (char)code;
            }

            return true;
        }
        switch (escape) {
            case '0':
                first = '\0';
                break;
            case 'a':
                first = '\a';
                break;
            case 'b':
                first = '\b';
                break;
            case 't':
                first = '\t';
                break;
            case 'n':
                first = '\n';
                break;
            case 'v':
                first = '\v';
                break;
            case 'f':
                first = '\f';
                break;
            case 'r':
                first = '\r';
                break;
            case 'e':
                first = '\u001b';
                break;
            case 'N':
                first = '\u0085';
                break;
            case '_':
                first = '\u00a0';
                break;
            case 'L':
                first = '\u2028';
                break;
            case 'P':
                first = '\u2029';
                break;
            case ' ' or '"' or '/' or '\\':
                first = escape;
                break;
            default:
                return false;
        }
        return true;
    }

    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdefABCDEF");
}
