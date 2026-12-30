using System.Globalization;
using System.Text;

namespace Diagramma.Imaging.Svg;

/// <summary>Mermaid 13's bounded raw/deep link checks, independent of the retained host URL.</summary>
// Rules from @mermaid-js/core/src/svg/url.ts (MIT), which reimplements Braintree sanitize-url (MIT).
internal static class SvgLinks {
    /// <summary>What the code at the start of <paramref name="text"/> stands for, and how long it is; null when there is none, or none that is known.</summary>
    internal delegate string? CodeReader(ReadOnlySpan<char> text, out int length);

    // By hand and not with Regex, which would be the only one of the library and as large as a diagram type in the editor's WebAssembly module.
    // &#(?:[xX]([0-9a-fA-F]{1,8})|([0-9]{1,10}));?
    internal static string? Numeric(ReadOnlySpan<char> text, out int length) {
        length = 0;
        if (!text.StartsWith("&#"))
            return null;
        bool hex = text.Length > 2 && text[2] is 'x' or 'X';
        int start = hex ? 3 : 2;
        int digits = Count(text[start..], hex ? 8 : 10, hex ? char.IsAsciiHexDigit : char.IsAsciiDigit);
        if (digits == 0)
            return null;
        length = start + digits;
        if (length < text.Length && text[length] == ';')
            length++;
        return Point(text.Slice(start, digits), hex);
    }

    // &([a-zA-Z]{2,8});
    internal static string? Named(ReadOnlySpan<char> text, out int length) => Word(text, out length);

    // #(?:([a-zA-Z]{2,8})|([0-9]{1,10}));
    internal static string? Mermaid(ReadOnlySpan<char> text, out int length) {
        int digits = Count(text[1..], 10, char.IsAsciiDigit);
        length = digits + 2;
        return digits == 0 ? Word(text, out length) : length <= text.Length && text[digits + 1] == ';' ? Point(text.Slice(1, digits), false) : null;
    }

    private static string? Word(ReadOnlySpan<char> text, out int length) {
        int letters = Count(text[1..], 8, char.IsAsciiLetter);
        length = letters + 2;
        return letters >= 2 && length <= text.Length && text[letters + 1] == ';' ? Name(text.Slice(1, letters)) : null;
    }

    // (?:\\|%5[cC])(?:%(?:6[eE]|72|74)|[nrt])
    internal static string? EscapedSpace(ReadOnlySpan<char> text, out int length) {
        length = text[0] == '\\' ? 1 : 3;
        if (text[0] == '%' && !text.StartsWith("%5c", StringComparison.OrdinalIgnoreCase))
            return null;
        text = text[length..];
        bool written = text.StartsWith("%6e", StringComparison.OrdinalIgnoreCase) || text.StartsWith("%72") || text.StartsWith("%74");
        if (!written && text is not ['n' or 'r' or 't', ..])
            return null;
        length += written ? 3 : 1;
        return "";
    }

    private static int Count(ReadOnlySpan<char> text, int most, Func<char, bool> isOne) {
        int count = 0;
        while (count < most && count < text.Length && isOne(text[count]))
            count++;
        return count;
    }

    /// <summary>The text with each code that <paramref name="read"/> knows, which begins with <paramref name="mark"/> or <paramref name="other"/>, replaced once.</summary>
    internal static string Replace(string text, char mark, char other, CodeReader read) {
        StringBuilder? result = null;
        int kept = 0, at = 0;
        while (text.AsSpan(at).IndexOfAny(mark, other) is >= 0 and var next) {
            at += next;
            if (read(text.AsSpan(at), out int length) is not { } meant) {
                at++;
                continue;
            }
            (result ??= new StringBuilder(text.Length)).Append(text, kept, at - kept).Append(meant);
            kept = at += length;
        }
        return result?.Append(text, kept, text.Length - kept).ToString() ?? text;
    }

    internal static string? Check(string url, bool relativeOnly, Layout.HostList? hosts = null) {
        string? kept = Unwrap(url, false), decoded = Unwrap(url, true);
        return !string.IsNullOrEmpty(kept) && decoded is not null && Allowed(kept, relativeOnly) && Allowed(decoded, relativeOnly) && On(hosts, url, kept, decoded) ? EncodeFormats(kept) : null;
    }

    /// <summary>
    /// Mermaid 13's <c>checkImageUrl</c>: an image may come from http, https or a relative URL (only relative ones when
    /// <paramref name="relativeOnly"/>, as at <c>stricter</c>), or be a <c>data:image</c> png, jpeg, gif or webp; never SVG, which
    /// can script. Returns the URL to write, with what could hide a scheme taken off, or null when it is refused.
    /// </summary>
    internal static string? CheckImage(string url, bool relativeOnly, Layout.HostList? hosts = null) {
        string? kept = Unwrap(url, false), decoded = Unwrap(url, true);
        if (string.IsNullOrEmpty(kept) || decoded is null)
            return null;
        if (IsImageData(kept) && IsImageData(decoded))
            return kept;
        return Allowed(kept, relativeOnly, mailto: false) && Allowed(decoded, relativeOnly, mailto: false) && On(hosts, url, kept, decoded) ? kept : null;
    }

    /// <summary>Whether the list, if there is one, has the host of the URL however it is read: as written, which a host may use, as kept and as decoded.</summary>
    private static bool On(Layout.HostList? hosts, string url, string kept, string decoded) =>
        hosts is null || hosts.Allows(url) && hosts.Allows(kept) && hosts.Allows(decoded);

    // `^data:image/(?:png|jpeg|gif|webp)(?:;base64)?,` without `<` or `>` (url-policy.ts, isImageDataUrl).
    private static bool IsImageData(string url) {
        ReadOnlySpan<char> text = url;
        if (!text.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) || text.IndexOfAny('<', '>') >= 0)
            return false;
        text = text["data:image/".Length..];
        foreach (string type in (ReadOnlySpan<string>)["png", "jpeg", "gif", "webp"]) {
            if (!text.StartsWith(type, StringComparison.OrdinalIgnoreCase))
                continue;
            ReadOnlySpan<char> rest = text[type.Length..];
            if (rest.StartsWith(";base64", StringComparison.OrdinalIgnoreCase))
                rest = rest[";base64".Length..];
            return rest.StartsWith(',');
        }
        return false;
    }

    /// <summary>
    /// Percent-encodes the format characters (Unicode Cf: the BiDi embeddings, overrides and isolates, LRM and RLM, word joiners) of a
    /// kept link. A browser reads <c>%E2%80%AE</c> as the same URL, but a host showing the link no longer reorders its text, so
    /// <c>https://ok.example/&#x202E;gpj.exe</c> cannot show as <c>exe.jpg</c>. A link with none is returned as it is.
    /// </summary>
    private static string EncodeFormats(string url) {
        int first = 0;
        while (first < url.Length && !IsFormat(url, first))
            first++;
        if (first == url.Length)
            return url;
        var result = new StringBuilder(url.Length + 16).Append(url, 0, first);
        Span<byte> bytes = stackalloc byte[4];
        for (int index = first; index < url.Length; index++) {
            if (!IsFormat(url, index)) {
                result.Append(url[index]);
                continue;
            }
            Rune rune = Rune.GetRuneAt(url, index);
            int count = rune.EncodeToUtf8(bytes);
            for (int b = 0; b < count; b++)
                result.Append('%').Append(bytes[b].ToString("X2", CultureInfo.InvariantCulture));
            index += rune.Utf16SequenceLength - 1;
        }
        return result.ToString();
    }

    private static bool IsFormat(string text, int index) =>
        Rune.TryGetRuneAt(text, index, out Rune rune) && Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format;

    /// <summary>A kept URL with its percent, entity and Mermaid codes decoded, as a URL reader may see it.</summary>
    internal static string Decoded(string url) => Unwrap(url, true) ?? "";

    private static string? Unwrap(string text, bool deep) {
        text = Controls(deep ? Percent(text) : text).Trim();
        for (int round = 0; round < 32; round++) {
            string next = Replace(text, '&', '&', Numeric);
            next = Replace(next, '&', '&', Named);
            if (deep)
                next = Replace(next, '#', '#', Mermaid);
            next = Replace(Controls(next), '\\', '%', EscapedSpace).Trim();
            if (deep)
                next = Percent(next);
            if (next == text)
                return text;
            text = next;
        }
        return null;
    }

    private static string Percent(string text) {
        try {
            return Uri.UnescapeDataString(text);
        }
        catch (UriFormatException) {
            return text;
        }
    }

    private static string Controls(string text) {
        var result = new StringBuilder(text.Length);
        for (int index = 0; index < text.Length; index++) {
            char character = text[index];
            if (char.IsHighSurrogate(character) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1])) {
                result.Append(character).Append(text[++index]);
                continue;
            }
            if (character <= '\u001f' || character is >= '\u007f' and <= '\u009f' or >= '\u2000' and <= '\u200d' or '\ufeff' or '\ufffe' or '\uffff' || char.IsSurrogate(character))
                continue;
            result.Append(character);
        }
        return result.ToString();
    }

    internal static string Point(ReadOnlySpan<char> text, bool hex) => uint.TryParse(text, hex ? NumberStyles.HexNumber : NumberStyles.None,
        CultureInfo.InvariantCulture, out uint value) && value is > 0 and <= 0x10ffff && !(value is >= 0xd800 and <= 0xdfff)
        ? char.ConvertFromUtf32((int)value) : string.Empty;

    internal static string? Name(ReadOnlySpan<char> name) => name switch {
        "colon" => ":",
        "Tab" => "\t",
        "NewLine" => "\n",
        "sol" => "/",
        "bsol" => "\\",
        "period" => ".",
        "num" => "#",
        "quest" => "?",
        "percnt" => "%",
        "amp" => "&",
        "lt" => "<",
        "gt" => ">",
        "quot" => "\"",
        "apos" => "'",
        "nbsp" => "\u00a0",
        _ => null,
    };

    private static bool Allowed(string text, bool relativeOnly, bool mailto = true) {
        if (text.Length >= 2 && text[0] is '/' or '\\' && text[1] is '/' or '\\' || text.AsSpan().IndexOfAny('<', '>') >= 0)
            return false;
        int colon = text.IndexOf(':');
        if (colon < 1 || !char.IsAsciiLetter(text[0]))
            return true;
        for (int index = 1; index < colon; index++) {
            if (!char.IsAsciiLetterOrDigit(text[index]) && text[index] is not ('+' or '-' or '.'))
                return true;
        }
        ReadOnlySpan<char> scheme = text.AsSpan(0, colon);
        return !relativeOnly && (scheme.Equals("http", StringComparison.OrdinalIgnoreCase) ||
            scheme.Equals("https", StringComparison.OrdinalIgnoreCase) || mailto && scheme.Equals("mailto", StringComparison.OrdinalIgnoreCase));
    }
}
