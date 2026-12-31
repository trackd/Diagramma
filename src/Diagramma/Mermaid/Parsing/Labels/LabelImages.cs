namespace Diagramma.Mermaid.Parsing.Labels;

/// <summary>
/// Mermaid 13's image labels (core/src/text/image-label.ts, gated by the integrator-only <c>imageLabels</c>): with
/// <see cref="PixelLayoutOptions.ImageLabels"/> on, an <c>&lt;img src width height alt title&gt;</c> in a label, and a markdown
/// <c>![alt](url "title")</c> where markdown is read, is an image box laid out inline with the text, whose URL is checked
/// as <c>checkImageUrl</c> checks it (http, https, relative and <c>data:image</c> png, jpeg, gif or webp). Text output shows
/// the alt text, or the image as written, with one <see cref="DiagnosticCode.AsciiDropped"/>. With the option off, an
/// <c>&lt;img&gt;</c> is shown as written but for the payload of a <c>data:</c> URI in its <c>src</c>, drawn as <c>…</c> (#9282).
/// </summary>
internal static class LabelImages {
    /// <summary>The largest width or height an image may be given; a larger one is not read (<c>MAX_DIM</c>).</summary>
    internal const float MaxSide = 4000;
    /// <summary>The host's image lookup while a document is arranged; label images are drawn in PNG only through it.</summary>
    [ThreadStatic] internal static IDiagramImageResolver? t_resolver;
    /// <summary>Set while a document is arranged for cells, which Mermaid 13 draws as its text output.</summary>
    [ThreadStatic] internal static bool t_cells;
    /// <summary>The images that the profile of the document being arranged allows (<see cref="SecurityProfile.References"/>).</summary>
    [ThreadStatic] internal static ReferencePolicy t_references;

    /// <summary>Whether labels read images now.</summary>
    internal static bool On => LabelWarnings.t_imageLabels;
    /// <summary>Whether images are read for text output, which shows them as their alt text.</summary>
    internal static bool Ascii => LabelWarnings.t_text || t_cells;

    internal const string AsciiMessage = "Text output has no images (<img>): shown as alt text or as written.";

    /// <summary>
    /// The index after the <c>&gt;</c> of an <c>&lt;img&gt;</c> tag at <paramref name="at"/>, before <paramref name="stop"/>; -1 when none is there.
    /// A caller that tries each <c>&lt;</c> of a line does linear work in all, even with quotes never closed: a scan ends at a
    /// <c>&lt;</c> outside quotes, so the scans still running at any index are each in a different quote state (none, <c>'</c> or
    /// <c>"</c>), and at most three cover it.
    /// </summary>
    internal static int TagEnd(ReadOnlySpan<char> source, int at, int stop) {
        if (at + 4 >= stop || source[at] != '<' || !source.Slice(at + 1, 3).Equals("img", StringComparison.OrdinalIgnoreCase)
            || !(char.IsWhiteSpace(source[at + 4]) || source[at + 4] is '/' or '>')) {
            return -1;
        }

        char quote = '\0';
        for (int index = at + 4; index < stop; index++) {
            char character = source[index];
            if (quote != '\0') {
                if (character == quote)
                    quote = '\0';
            }
            else if (character is '"' or '\'') {
                quote = character;
            }
            else if (character == '>') {
                return index + 1;
            }
            else if (character == '<') {
                return -1;
            }
        }
        return -1;
    }

    /// <summary>The attributes of an <c>&lt;img&gt;</c> tag: for each name, the first value written (<c>parseTagAttrs</c>).</summary>
    internal ref struct Attributes {
        internal ReadOnlySpan<char> Src, Width, Height, Alt, Title, Href, Target;
        internal bool HasSrc, HasWidth, HasHeight, HasAlt, HasTitle, HasHref, HasTarget;
        /// <summary>Where the first <c>src</c> with a value starts in the tag, and its length.</summary>
        internal int SrcAt;
    }

    /// <summary>Reads the attributes of <paramref name="tag"/>, an <c>&lt;img&gt;</c> tag as written, with <c>RE_ATTR</c>'s rules.</summary>
    internal static Attributes Read(ReadOnlySpan<char> tag) {
        var found = new Attributes();
        ReadOnlySpan<char> body = tag[..^(tag.EndsWith("/>") ? 2 : 1)];
        int at = 0;
        while (at < body.Length) {
            if (!NameStart(body[at])) {
                at++;
                continue;
            }
            int name = at;
            while (++at < body.Length && NameChar(body[at])) {
            }
            ReadOnlySpan<char> key = body[name..at];
            int next = at;
            while (next < body.Length && char.IsWhiteSpace(body[next]))
                next++;
            if (next >= body.Length || body[next] != '=')
                continue;
            next++;
            while (next < body.Length && char.IsWhiteSpace(body[next]))
                next++;
            int start, end;
            if (next < body.Length && body[next] is '"' or '\'') {
                int close = body[(next + 1)..].IndexOf(body[next]);
                if (close < 0)
                    continue;
                (start, end, at) = (next + 1, next + 1 + close, next + close + 2);
            }
            else {
                end = next;
                while (end < body.Length && !char.IsWhiteSpace(body[end]) && body[end] is not ('"' or '\'' or '<' or '>' or '`'))
                    end++;
                if (end == next)
                    continue;
                (start, at) = (next, end);
            }
            ReadOnlySpan<char> value = body[start..end];
            if (key.Equals("src", StringComparison.OrdinalIgnoreCase) && !found.HasSrc) {
                found.Src = value;
                found.HasSrc = true;
                found.SrcAt = start;
            }
            else if (key.Equals("width", StringComparison.OrdinalIgnoreCase) && !found.HasWidth) {
                found.Width = value;
                found.HasWidth = true;
            }
            else if (key.Equals("height", StringComparison.OrdinalIgnoreCase) && !found.HasHeight) {
                found.Height = value;
                found.HasHeight = true;
            }
            else if (key.Equals("alt", StringComparison.OrdinalIgnoreCase) && !found.HasAlt) {
                found.Alt = value;
                found.HasAlt = true;
            }
            else if (key.Equals("title", StringComparison.OrdinalIgnoreCase) && !found.HasTitle) {
                found.Title = value;
                found.HasTitle = true;
            }
            else if (key.Equals("href", StringComparison.OrdinalIgnoreCase) && !found.HasHref) {
                found.Href = value;
                found.HasHref = true;
            }
            else if (key.Equals("target", StringComparison.OrdinalIgnoreCase) && !found.HasTarget) {
                found.Target = value;
                found.HasTarget = true;
            }
        }
        return found;

        static bool NameStart(char character) {
            return char.IsAsciiLetter(character) || character is '_' or ':';
        }

        static bool NameChar(char character) {
            return char.IsAsciiLetterOrDigit(character) || character is '_' or ':' or '.' or '-';
        }
    }

    /// <summary>
    /// The part of <paramref name="tag"/>, an <c>&lt;img&gt;</c> tag, that holds the payload of a <c>data:</c> URI in its first
    /// <c>src</c>, after the URI's header (<c>data:</c> and up to 64 characters before a comma); false when there is none or it is
    /// empty (<c>payloadOf</c>). The payload has no break opportunity, so a label that drew it was as wide as the URI (#9282).
    /// </summary>
    internal static bool Payload(ReadOnlySpan<char> tag, out int from, out int to) {
        from = to = 0;
        Attributes attributes = Read(tag);
        if (!attributes.HasSrc)
            return false;
        ReadOnlySpan<char> value = attributes.Src;
        // The header is read with references decoded: each one written is one character drawn.
        int at = 0, drawn = 0;
        while (at < value.Length && char.IsWhiteSpace(value[at])) {
            at++;
            drawn++;
        }
        if (!StartsWithData(value, ref at))
            return false;
        int header = at;
        for (int count = 0; at < value.Length && count <= 64; count++) {
            int length = Reference(value, at);
            if (value[at] == ',' && length == 1) {
                header = at + 1;
                break;
            }
            at += length;
        }
        if (header >= value.Length)
            return false;
        (from, to) = (attributes.SrcAt + header, attributes.SrcAt + value.Length);
        return true;

        static bool StartsWithData(ReadOnlySpan<char> value, ref int at) {
            ReadOnlySpan<char> word = "data:";
            foreach (char expected in word) {
                if (at >= value.Length)
                    return false;
                int length = Reference(value, at);
                char character = length == 1 ? value[at] : Decoded(value.Slice(at, length));
                if (char.ToLowerInvariant(character) != expected)
                    return false;
                at += length;
            }
            return true;
        }

        static char Decoded(ReadOnlySpan<char> reference) {
            string text = MermaidText.DecodeReferences(reference, htmlBreaks: false);
            return text.Length == 1 ? text[0] : '\0';
        }
    }

    // The length of the character reference at `at` (`&name;`, `&#n;`, `&#xn;`), or 1 for any other character.
    private static int Reference(ReadOnlySpan<char> text, int at) {
        if (text[at] != '&')
            return 1;
        int end = at + 1;
        if (end < text.Length && text[end] == '#')
            end++;
        int name = end;
        while (end < text.Length && end - name < 32 && char.IsAsciiLetterOrDigit(text[end]))
            end++;
        return end > name && end < text.Length && text[end] == ';' ? end + 1 - at : 1;
    }

    /// <summary>A width or height as <c>RE_DIM</c> reads it (<c>40</c>, <c>40.5px</c>), when it is above 0 and at most 4000.</summary>
    internal static float? Side(ReadOnlySpan<char> written, bool present) {
        if (!present)
            return null;
        written = written.Trim();
        if (written.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            written = written[..^2].TrimEnd();
        if (written.IsEmpty || !char.IsAsciiDigit(written[0]) || !char.IsAsciiDigit(written[^1]))
            return null;
        int dot = written.IndexOf('.');
        foreach (char character in written) {
            if (!char.IsAsciiDigit(character) && character != '.')
                return null;
        }

        if (dot >= 0 && written[(dot + 1)..].Contains('.'))
            return null;
        return float.TryParse(written, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float side) && side > 0 && side <= MaxSide
            ? side : null;
    }

    /// <summary>An attribute value as drawn: its character references decoded; null when it is absent or empty.</summary>
    internal static string? Value(ReadOnlySpan<char> written, bool present) =>
        !present || written.IsEmpty ? null : MermaidText.DecodeReferences(written, htmlBreaks: false);

    /// <summary>
    /// The URL an image may be drawn from (<c>checkImageUrl</c> at <c>strict</c>): <paramref name="src"/> trimmed, with what could
    /// hide a scheme taken off; null when it is empty or refused, here or by the profile.
    /// </summary>
    internal static string? Href(string? src) {
        string? trimmed = src?.Trim();
        return !string.IsNullOrEmpty(trimmed) && SvgLinks.CheckImage(trimmed, relativeOnly: false) is { } href && SecurityInputs.Allows(t_references, href) ? href : null;
    }

    /// <summary>An image box for <paramref name="href"/>, with the host's pixels for it when it has them.</summary>
    internal static PixelLabelImage Box(string href, float? width, float? height, string? alt, string? title) {
        GeometryImage pixels = default;
        if (t_resolver is { } resolver && (!resolver.TryResolve(href, default, out pixels) || !pixels.Available))
            pixels = default;
        return new(href, width, height, alt, title) { Pixels = pixels };
    }

    /// <summary>
    /// Finds the markdown image <c>![alt](destination "title")</c> whose <c>!</c> is at <paramref name="bang"/> on a line that ends
    /// at <paramref name="stop"/>: its alt text and destination as drawn, its title, and the index after its <c>)</c>.
    /// </summary>
    internal static bool Markdown(ReadOnlySpan<char> source, int bang, int stop, Span<int> brackets, out string? alt, out string destination,
        out string? title, out int end) {
        (alt, destination, title) = (null, string.Empty, null);
        if (!RichLabel.Link(source, bang + 1, stop, brackets, out int close, out end, allowEmpty: true))
            return false;
        var builder = new StringBuilder();
        Tail(source, close + 2, stop, end, builder, out destination, out title);
        builder.Clear();
        for (int index = bang + 2; index < close; index++)
            index = Unescaped(source, index, close, builder);
        alt = builder.Length == 0 ? null : MermaidText.DecodeReferences(builder.ToString(), htmlBreaks: false);
        return true;
    }

    /// <summary>The destination and title of a markdown link or image, decoded, read from after its <c>(</c> to the index <paramref name="end"/> after its <c>)</c>.</summary>
    internal static void Tail(ReadOnlySpan<char> source, int at, int stop, int end, StringBuilder builder, out string destination, out string? title) {
        title = null;
        while (at < stop && source[at] is ' ' or '\t')
            at++;
        if (at < stop && source[at] == '<') {
            for (at++; at < stop && source[at] != '>'; at++)
                at = Unescaped(source, at, stop, builder);
            at++;
        }
        else {
            int depth = 0;
            for (; at < stop && !char.IsWhiteSpace(source[at]) && !(source[at] == ')' && depth == 0); at++) {
                depth += source[at] == '(' ? 1 : source[at] == ')' ? -1 : 0;
                at = Unescaped(source, at, stop, builder);
            }
        }
        destination = MermaidText.DecodeReferences(builder.ToString(), htmlBreaks: false);
        while (at < stop && source[at] is ' ' or '\t')
            at++;
        if (at < end - 1 && source[at] is '"' or '\'') {
            char quote = source[at];
            builder.Clear();
            for (at++; at < stop && source[at] != quote; at++)
                at = Unescaped(source, at, stop, builder);
            title = MermaidText.DecodeReferences(builder.ToString(), htmlBreaks: false);
        }
    }

    private static int Unescaped(ReadOnlySpan<char> source, int at, int stop, StringBuilder builder) {
        if (source[at] == '\\' && at + 1 < stop && RichLabel.Escapable(source[at + 1]))
            at++;
        builder.Append(source[at]);
        return at;
    }

    /// <summary>
    /// Mermaid 13's warnings for the images of one label, with <see cref="PixelLayoutOptions.ImageLabels"/> on: in text output one
    /// <see cref="DiagnosticCode.AsciiDropped"/>, else a <see cref="DiagnosticCode.UrlRefused"/> for each image whose URL is refused.
    /// </summary>
    internal static void Check(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> text, bool markdown) {
        if (!On || (!text.Contains('<') && !(markdown && text.Contains("![", StringComparison.Ordinal))))
            return;
        int[]? brackets = null;
        try {
            foreach (Range range in text.SplitAny('\r', '\n')) {
                ReadOnlySpan<char> line = text[range];
                for (int at = 0; at < line.Length; at++) {
                    if (line[at] == '<' && TagEnd(line, at, line.Length) is var end and > 0) {
                        ReadOnlySpan<char> tag = line[at..end];
                        Attributes attributes = Read(tag);
                        Found(document, span, attributes.HasSrc ? MermaidText.DecodeReferences(attributes.Src, htmlBreaks: false) : null);
                        at = end - 1;
                    }
                    else if (markdown && line[at] == '!' && at + 1 < line.Length && line[at + 1] == '[') {
                        brackets ??= ArrayPool<int>.Shared.Rent(text.Length);
                        brackets.AsSpan(0, line.Length).Clear();
                        if (Markdown(line, at, line.Length, brackets, out _, out string destination, out _, out int next)) {
                            Found(document, span, destination);
                            at = next - 1;
                        }
                        else {
                            at++;
                        }
                    }
                }
            }
        }
        finally {
            if (brackets is not null)
                ArrayPool<int>.Shared.Return(brackets);
        }

        static void Found(MermaidDocument document, SourceSpan span, string? src) {
            if (Ascii) {
                foreach (Diagnostic diagnostic in document.Diagnostics) {
                    if (diagnostic.Code == DiagnosticCode.AsciiDropped && diagnostic.Message == AsciiMessage)
                        return;
                }

                document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.AsciiDropped, AsciiMessage, default);
                return;
            }
            string? trimmed = src?.Trim();
            if (string.IsNullOrEmpty(trimmed) || SvgLinks.CheckImage(trimmed, relativeOnly: false) is not null)
                return;
            string message = RefusedMessage(src!);
            foreach (Diagnostic diagnostic in document.Diagnostics) {
                if (diagnostic.Code == DiagnosticCode.UrlRefused && diagnostic.Span == span && diagnostic.Message == message)
                    return;
            }

            document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.UrlRefused, message, default);
        }
    }

    /// <summary>Mermaid 13's <c>URL_REFUSED</c> message for an image at <c>strict</c>, with the URL as <c>JSON.stringify</c> writes it.</summary>
    internal static string RefusedMessage(string src) =>
        Refused("The image \"", src, "\" was removed: only http, https, relative and data:image (png, jpeg, gif, webp) sources are allowed.");

    /// <summary>core svg/url.ts <c>checkUrl</c>'s message for a refused link.</summary>
    internal static string RefusedLinkMessage(string url) =>
        Refused("The link \"", url, "\" was removed: only http, https, mailto and relative links are allowed.");

    private static string Refused(string start, string src, string end) {
        var builder = new StringBuilder(start);
        ReadOnlySpan<char> url = src.AsSpan(0, Math.Min(200, src.Length));
        foreach (char character in url) {
            switch (character) {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                case '\b':
                    builder.Append("\\b");
                    break;
                case '\f':
                    builder.Append("\\f");
                    break;
                default:
                    if (character < ' ')
                        builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    else
                        builder.Append(character);
                    break;
            }
        }
        return builder.Append(end).ToString();
    }
}
