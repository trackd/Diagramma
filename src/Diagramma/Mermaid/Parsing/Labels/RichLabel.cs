using System.Linq;
using System.Collections.Frozen;
using System.Text;
using System.Net;
using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Parsing.Labels;

/// <summary>
/// Portable labels and finite Sequence/ZenUML markup, as Mermaid 13's core label reader draws them: the formatting tags style
/// their text, an <c>&lt;a&gt;</c> or (in markdown) <c>[text](url)</c> link draws its text as a link (<see cref="LabelLinks"/>), and any other tag, <c>&lt;script&gt;</c>
/// and <c>&lt;style&gt;</c> included, is shown as written. Entities are decoded after markup so encoded tags stay literal.
/// </summary>
internal static class RichLabel {
    private enum InlineProfile : byte { Portable, Sequence, ZenUml }
    private enum TagKind : byte { Other, Bold, Italic, Break, Anchor, Underline, Strike, Subscript, Superscript }
    private static readonly FrozenSet<string> Tags = ("a abbr address article aside audio b bdi bdo big blockquote body br button caption center cite code col " +
        "colgroup data dd del details dfn dialog div dl dt em embed fieldset figcaption figure font footer form h1 h2 h3 h4 h5 h6 head header hr html " +
        "i iframe img input ins kbd label legend li link main map mark meta meter nav noscript object ol optgroup option output p picture pre progress " +
        "q rp rt ruby s samp script section select small source span strike strong style sub summary sup table tbody td template textarea tfoot th thead " +
        "time title tr track tt u ul var video wbr").Split(' ').ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    internal static bool TryRead(string source, bool markdown, out List<PixelTextLine> lines, out string plain) =>
        TryRead(source.AsMemory(), markdown, InlineProfile.Portable, out lines, out plain);

    internal static bool TryReadSequence(ReadOnlyMemory<char> source, out List<PixelTextLine> lines, out string plain) =>
        TryRead(source, false, InlineProfile.Sequence, out lines, out plain);

    /// <summary>
    /// Reads a label that is not markdown for the styles of its tags, which Mermaid 13 draws whether <c>markdownAlwaysOn</c> is set or
    /// not: false when it has none, so that its text alone is all there is to draw.
    /// </summary>
    internal static bool TryReadTags(ReadOnlySpan<char> source, bool sequence, out List<PixelTextLine> lines, out string plain) {
        lines = [];
        plain = string.Empty;
        if (!MayStyle(source) || !TryRead(source.ToString().AsMemory(), false, sequence ? InlineProfile.Sequence : InlineProfile.Portable, out lines, out plain) || !LabelMarkup.Styled(lines))
            return false;
        MermaidLabelText.SpaceTabs(lines);
        plain = plain.Replace('\t', ' ');
        return true;

        // A line break is the one tag most labels have, and it has no style.
        static bool MayStyle(ReadOnlySpan<char> text) {
            for (int at; (at = text.IndexOf('<')) >= 0;) {
                text = text[(at + 1)..];
                if (!text.IsEmpty && char.IsAsciiLetter(text[0]) && !text.StartsWith("br", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }

    internal static bool TryReadZenUml(ReadOnlyMemory<char> source, out List<PixelTextLine> lines, out string plain) =>
        TryRead(source, false, InlineProfile.ZenUml, out lines, out plain);

    /// <summary>A ZenUML comment, a markdown string, or any ZenUML text under <c>markdownAlwaysOn</c>.</summary>
    internal static bool TryReadZenUmlMarkdown(ReadOnlyMemory<char> source, out List<PixelTextLine> lines, out string plain) =>
        TryRead(source, true, InlineProfile.ZenUml, out lines, out plain);

    private static bool TryRead(ReadOnlyMemory<char> memory, bool markdown, InlineProfile profile, out List<PixelTextLine> lines, out string plain) {
        bool sequence = profile == InlineProfile.Sequence;
        bool extended = profile != InlineProfile.Portable;
        // Mermaid reads links in portable labels only; ZenUML and Sequence text shows them as written. Link text reads no
        // further link, and an `<a>` reads no markdown link.
        bool links = profile == InlineProfile.Portable;
        var result = new List<PixelTextLine>();
        lines = result;
        plain = string.Empty;
        if (memory.Span.Contains('\\'))
            memory = MermaidText.ReadBreaks(memory.ToString()).AsMemory();
        if (!memory.Span.Contains('\t') && memory.Span.IndexOfAny('<', '&', '#') < 0 && (!markdown || memory.Span.IndexOfAny("*_`\\") < 0 && !memory.Span.Contains("- ", StringComparison.Ordinal)
            && !memory.Span.Contains("](", StringComparison.Ordinal))) {
            plain = markdown ? Diagrams.Flowchart.AgentflowLabelLines.WithoutBlankLines(memory.ToString()) : memory.ToString();
            return false;
        }
        if (!sequence)
            memory = NormalizeBreaks(memory);
        // Mermaid reads each `="…"` inside a tag as `='…'` before anything else (D114), so a tag shown as written shows `'`; ZenUML keeps `"`.
        if (profile != InlineProfile.ZenUml)
            memory = MermaidLabelText.TagQuotes(memory);
        var current = new List<PixelTextRun>();
        var text = new StringBuilder();
        var run = new StringBuilder(); // decoded text of one style, not in current yet
        LabelDecoration runStyle = LabelDecoration.None;
        PixelTextScript runScript = PixelTextScript.None;
        LabelLink? link = null, runLink = null; // the one being read, and the one of the run
        int lineEnd = -1; // of the line being read
        int[]? brackets = null; // what Link found for each `[`
        LabelDecoration marked = LabelDecoration.None;
        int bold = 0, italic = 0, underline = 0, strike = 0, subscript = 0, superscript = 0;
        LabelDecoration style = LabelDecoration.None;
        PixelTextScript script = PixelTextScript.None;
        int bullet = -1, top = -1;
        bool beginning = true, anchor = false;
        // The `]` that closes the markdown link being read, and the index after its `)`.
        int linkClose = -1, linkEnd = -1;
        int common = int.MaxValue;
        if (markdown) {
            foreach (Range range in memory.Span.SplitAny('\r', '\n')) {
                ReadOnlySpan<char> line = memory.Span[range];
                if (!line.IsWhiteSpace())
                    common = Math.Min(common, line.Length - line.TrimStart().Length);
            }
        }
        for (int at = 0; at < memory.Length;) {
            ReadOnlySpan<char> source = memory.Span;
            if (at > lineEnd)
                lineEnd = InlineEnd(source, at);
            if (beginning && markdown) {
                beginning = false;
                int first = at;
                while (first < source.Length && source[first] is ' ' or '\t')
                    first++;
                int skipped = common == int.MaxValue ? 0 : Math.Min(common, first - at);
                int indent = first - at - skipped;
                at += skipped;
                if (first + 1 < source.Length && source[first] is '-' or '*' && source[first + 1] == ' ') {
                    int body = first + 2;
                    while (body < source.Length && source[body] == ' ')
                        body++;
                    if (body < source.Length && !char.IsWhiteSpace(source[body])) {
                        bullet = top >= 0 && indent > top ? 1 : 0;
                        if (bullet == 0)
                            top = indent;
                        at = body;
                    }
                }
                if (at == source.Length)
                    break;
            }
            char character = source[at];
            if (character is '\n' or '\r') {
                if (character == '\r' && at + 1 < source.Length && source[at + 1] == '\n')
                    at++;
                NewLine();
                at++;
                continue;
            }
            if (at == linkClose) {
                Flush();
                link = null;
                at = linkEnd;
                linkClose = -1;
                continue;
            }
            if (character == '<' && LabelImages.TagEnd(source, at, lineEnd) is var imageEnd and > 0) {
                ReadOnlySpan<char> tag = source[at..imageEnd];
                if (LabelImages.On) {
                    LabelImages.Attributes written = LabelImages.Read(tag);
                    Image(tag, LabelImages.Value(written.Src, written.HasSrc), LabelImages.Side(written.Width, written.HasWidth),
                        LabelImages.Side(written.Height, written.HasHeight), LabelImages.Value(written.Alt, written.HasAlt),
                        LabelImages.Value(written.Title, written.HasTitle));
                    at = imageEnd;
                    continue;
                }
                // Shown as written, but for the payload of a `data:` URI, which is drawn as `…` (#9282).
                if (LabelImages.Payload(tag, out int from, out int to)) {
                    text.Append(tag[..from]).Append('…').Append(tag[to..]);
                    at = imageEnd;
                    continue;
                }
            }
            if (character == '<' && Tag(source, at, out int end, out TagKind kind, out bool closing) && end <= lineEnd) {
                if (kind == TagKind.Anchor && links && linkClose < 0 && anchor == closing) {
                    Flush();
                    anchor = !closing;
                    link = closing ? null : LabelLinks.Html(source[at..end]);
                    at = end;
                    continue;
                }
                if (!Drawn(kind, extended)) {
                    text.Append(source[at..end]);
                    at = end;
                    continue;
                }
                if (kind == TagKind.Break) {
                    if (extended)
                        NewLine();
                }
                else if (kind == TagKind.Bold) {
                    Flush();
                    bold = Math.Max(0, bold + (closing ? -1 : 1));
                }
                else if (kind == TagKind.Italic) {
                    Flush();
                    italic = Math.Max(0, italic + (closing ? -1 : 1));
                }
                else if (kind == TagKind.Underline) {
                    Flush();
                    underline = Math.Max(0, underline + (closing ? -1 : 1));
                }
                else if (kind == TagKind.Strike) {
                    Flush();
                    strike = Math.Max(0, strike + (closing ? -1 : 1));
                }
                else if (kind == TagKind.Subscript) {
                    Flush();
                    subscript = Math.Max(0, subscript + (closing ? -1 : 1));
                }
                else if (kind == TagKind.Superscript) {
                    Flush();
                    superscript = Math.Max(0, superscript + (closing ? -1 : 1));
                }
                at = end;
                Restyle();
                continue;
            }
            if (markdown && character == '\\' && at + 1 < source.Length && Escapable(source[at + 1])) {
                text.Append(source[at + 1]);
                at += 2;
                continue;
            }
            // A markdown image is drawn with ImageLabels on; otherwise, or when it is none, its `![` is shown as written and
            // its `[` starts no link.
            if (markdown && character == '!' && at + 1 < source.Length && source[at + 1] == '[') {
                if (LabelImages.On) {
                    if (brackets is null) {
                        brackets = ArrayPool<int>.Shared.Rent(source.Length);
                        brackets.AsSpan(0, source.Length).Clear();
                    }
                    if (LabelImages.Markdown(source, at, lineEnd, brackets, out string? alt, out string destination, out string? title, out int markdownEnd)) {
                        Image(source[at..markdownEnd], destination, null, null, alt, title);
                        at = markdownEnd;
                        continue;
                    }
                }
                text.Append("![");
                at += 2;
                continue;
            }
            if (markdown && links && character == '[' && linkClose < 0 && !anchor) {
                if (brackets is null) {
                    brackets = ArrayPool<int>.Shared.Rent(source.Length);
                    brackets.AsSpan(0, source.Length).Clear();
                }
                if (Link(source, at, lineEnd, brackets, out linkClose, out linkEnd)) {
                    Flush();
                    link = LabelLinks.Markdown(source, linkClose, lineEnd, linkEnd);
                    at++;
                    continue;
                }
            }
            if (markdown && character == '`') {
                int next = source.Slice(at + 1, lineEnd - at - 1).IndexOf('`');
                int close = next < 0 ? -1 : at + 1 + next;
                if (close > at + 1) {
                    Flush();
                    EndRun();
                    current.Add(new(source[(at + 1)..close].ToString(), style, true, Link: link));
                    at = close + 1;
                    continue;
                }
            }
            if (markdown && character is '*' or '_') {
                bool twice = at + 1 < source.Length && source[at + 1] == character;
                int length = twice ? 2 : 1;
                char before = at == 0 ? ' ' : source[at - 1];
                char after = at + length == source.Length ? ' ' : source[at + length];
                LabelDecoration bit = twice ? LabelDecoration.Bold : LabelDecoration.Italic;
                bool opening = (marked & bit) == 0;
                int search = Math.Min(source.Length, at + length + 1);
                int stop = lineEnd;
                bool can = opening ? !JavaScriptWhitespace.IsSpace(after) && search < stop && source.Slice(search, stop - search).IndexOf(source.Slice(at, length)) >= 0 : !JavaScriptWhitespace.IsSpace(before);
                if (character == '_' && Word(before) && Word(after))
                    can = false;
                if (can) {
                    Flush();
                    marked ^= bit;
                    Restyle();
                    at += length;
                    continue;
                }
            }
            text.Append(extended && character == '\t' ? ' ' : character);
            at++;
        }
        if (brackets is not null)
            ArrayPool<int>.Shared.Return(brackets);
        Flush();
        EndRun();
        if (!markdown || current.Any(run => !string.IsNullOrWhiteSpace(run.Text)))
            lines.Add(new(current, bullet));
        SplitDecodedLines(lines);
        plain = string.Join('\n', lines.Select(line => (line.Bullet < 0 ? "" : line.Bullet == 0 ? "• " : "◦ ") + string.Concat(line.Runs.Select(run => run.Image is { } image ? image.Alt : run.Text)))).Replace('\t', ' ');
        return true;

        // An image (ImageLabels on): its box, or in text output its alt text or itself as written; its alt text when its
        // URL is refused (core text image-label.ts, imgFromAttrs).
        void Image(ReadOnlySpan<char> raw, string? src, float? width, float? height, string? alt, string? title) {
            // ZenUML measures and draws its runs as text, so its labels show an image as text output does.
            if (LabelImages.Ascii || profile == InlineProfile.ZenUml) {
                Literal(alt ?? Shortened(raw));
                return;
            }
            if (LabelImages.Href(src) is not { } href) {
                Literal(alt ?? string.Empty);
                return;
            }
            Flush();
            EndRun();
            current.Add(PixelTextRun.ForImage(LabelImages.Box(href, width, height, alt, title), style, script) with { Link = link });
        }
        // Text drawn as it is, without decoding.
        void Literal(string value) {
            Flush();
            if (value.Length == 0)
                return;
            if (runStyle != style || runScript != script || runLink != link)
                EndRun();
            (runStyle, runScript, runLink) = (style, script, link);
            run.Append(value);
        }
        static string Shortened(ReadOnlySpan<char> raw) => raw[0] == '<' && LabelImages.Payload(raw, out int from, out int to)
            ? string.Concat(raw[..from], "…", raw[to..]) : raw.ToString();

        void Flush() {
            if (text.Length == 0)
                return;
            if (runStyle != style || runScript != script || runLink != link)
                EndRun();
            (runStyle, runScript, runLink) = (style, script, link);
            run.Append(DecodeEntities(text.ToString()));
            text.Clear();
        }
        void EndRun() {
            if (run.Length > 0)
                current.Add(new(run.ToString(), runStyle, Script: runScript, Link: runLink));
            run.Clear();
        }
        void Restyle() {
            style = marked | (bold > 0 ? LabelDecoration.Bold : 0) | (italic > 0 ? LabelDecoration.Italic : 0)
                | (underline > 0 ? LabelDecoration.Underline : 0) | (strike > 0 ? LabelDecoration.Strikethrough : 0);
            script = superscript > 0 ? PixelTextScript.Superscript : subscript > 0 ? PixelTextScript.Subscript : PixelTextScript.None;
        }
        void NewLine() {
            Flush();
            EndRun();
            if (!markdown || current.Any(run => !string.IsNullOrWhiteSpace(run.Text)))
                result.Add(new(current, bullet));
            current = [];
            bullet = -1;
            beginning = true;
            marked = LabelDecoration.None;
            Restyle();
        }
    }

    // Every formatting tag is drawn; a portable `<br>` that is not a plain break is read as nothing, as Mermaid's tag reader does.
    private static bool Drawn(TagKind kind, bool extended) => kind is not (TagKind.Other or TagKind.Anchor);

    /// <summary>
    /// Finds the markdown link <c>[text](destination "title")</c> whose <c>[</c> is at <paramref name="open"/>: its closing
    /// <c>]</c> and the index after its <c>)</c>. Brackets nest; escapes, code spans and tags are skipped; the text is not empty.
    /// The line ends at <paramref name="stop"/>. <paramref name="brackets"/>, zeros at first, keeps for each <c>[</c> met on the way the
    /// index after its <c>]</c>, so that none is searched for twice.
    /// </summary>
    internal static bool Link(ReadOnlySpan<char> source, int open, int stop, Span<int> brackets, out int close, out int end, bool allowEmpty = false) {
        if (brackets[open] == 0)
            Bracket(source, open, stop, brackets);
        close = brackets[open] - 1;
        end = close > open + (allowEmpty ? 0 : 1) && close + 1 < stop && source[close + 1] == '(' ? LinkTail(source[..stop], close + 2) : -1;
        if (end <= 0)
            close = end = -1;
        return end > 0;
    }

    /// <summary>Finds the <c>]</c> of the <c>[</c> at <paramref name="open"/> and of those inside it.</summary>
    private static void Bracket(ReadOnlySpan<char> source, int open, int stop, Span<int> brackets) {
        // The open brackets are a chain through their own places: each holds the complement of the one around it.
        int depth = 0, last = open;
        for (int at = open; at < stop; at++) {
            switch (source[at]) {
                case '\\' when at + 1 < stop:
                    at++;
                    break;
                case '`' when source[(at + 1)..stop].IndexOf('`') is var tick and > 0:
                    at += tick + 1;
                    break;
                case '<' when Tag(source, at, out int tagEnd, out _, out _) && tagEnd <= stop:
                    at = tagEnd - 1;
                    break;
                case '[':
                    (brackets[at], last) = (~last, at);
                    depth++;
                    break;
                case ']':
                    Close(brackets, ref last, at + 1);
                    if (--depth == 0)
                        return;
                    break;
            }
        }
        for (; depth > 0; depth--)
            Close(brackets, ref last, -1);

        static void Close(Span<int> brackets, ref int last, int value) {
            int outer = ~brackets[last];
            brackets[last] = value;
            last = outer;
        }
    }

    /// <summary>The index after a link's <c>(destination "title")</c>, read from after its <c>(</c>; -1 when it is not one.</summary>
    private static int LinkTail(ReadOnlySpan<char> source, int at) {
        at = SkipSpaces(source, at);
        int start = at;
        if (at < source.Length && source[at] == '<') {
            int close = source[(at + 1)..].IndexOfAny('<', '>');
            if (close < 0 || source[at + 1 + close] != '>')
                return -1;
            at += close + 2;
            if (source.Slice(start + 1, close).IsWhiteSpace())
                return -1;
        }
        else {
            int depth = 0;
            for (; at < source.Length && !char.IsWhiteSpace(source[at]) && !(source[at] == ')' && depth == 0); at++) {
                if (source[at] == '\\' && at + 1 < source.Length && Escapable(source[at + 1]))
                    at++;
                else if ((depth += source[at] == '(' ? 1 : source[at] == ')' ? -1 : 0) > 32)
                    return -1;
            }
            if (depth != 0 || at == start)
                return -1;
        }
        int title = SkipSpaces(source, at);
        if (title > at && title < source.Length && source[title] is '"' or '\'') {
            int close = source[(title + 1)..].IndexOf(source[title]);
            if (close < 0)
                return -1;
            title = SkipSpaces(source, title + close + 2);
        }
        return title < source.Length && source[title] == ')' ? title + 1 : -1;
    }

    private static int SkipSpaces(ReadOnlySpan<char> source, int at) {
        while (at < source.Length && source[at] is ' ' or '\t')
            at++;
        return at;
    }

    /// <summary>Decoded breaks are display lines, never new markup. Keep unaffected rows and runs unchanged.</summary>
    internal static void SplitDecodedLines(List<PixelTextLine> lines) {
        List<PixelTextLine>? result = null; // once a line is split, the lines from there on
        int kept = 0;
        for (int row = 0; row < lines.Count; row++) {
            PixelTextLine original = lines[row];
            bool split = false;
            foreach (var run in original.Runs)
                split |= run.Text.Contains('\n');
            if (!split) {
                result?.Add(original);
                continue;
            }
            if (result is null)
                (result, kept) = ([], row);
            var current = new List<PixelTextRun>();
            result.Add(new(current, original.Bullet));
            foreach (var run in original.Runs) {
                if (!run.Text.Contains('\n')) {
                    current.Add(run);
                    continue;
                }
                foreach (Range range in run.Text.AsSpan().Split('\n')) {
                    if (range.Start.Value > 0) {
                        current = [];
                        result.Add(new(current));
                    }
                    int start = range.Start.Value, length = range.End.Value - start;
                    if (length > 0)
                        current.Add(run with { Text = run.Text.Substring(start, length) });
                }
            }
        }
        if (result is null)
            return;
        lines.RemoveRange(kept, lines.Count - kept);
        lines.AddRange(result);
    }

    private static int InlineEnd(ReadOnlySpan<char> source, int start) {
        int next = source[start..].IndexOfAny('\r', '\n');
        return next < 0 ? source.Length : start + next;
    }

    private static ReadOnlyMemory<char> NormalizeBreaks(ReadOnlyMemory<char> memory) {
        ReadOnlySpan<char> source = memory.Span;
        if (!source.Contains("<br", StringComparison.OrdinalIgnoreCase))
            return memory;
        StringBuilder? result = null;
        int copied = 0;
        for (int at = 0; at < source.Length; at++) {
            if (source[at] == '<' && Tag(source, at, out int end, out TagKind kind, out bool closing) && !closing && kind == TagKind.Break) {
                int tail = at + 3;
                while (tail < end - 1 && char.IsWhiteSpace(source[tail]))
                    tail++;
                if (tail < end - 1 && source[tail] == '/')
                    tail++;
                if (tail == end - 1) {
                    result ??= new StringBuilder(source.Length);
                    result.Append(source.Slice(copied, at - copied));
                    result.Append('\n');
                    at = end - 1;
                    copied = end;
                    continue;
                }
            }
        }
        if (result is null)
            return memory;
        result.Append(source[copied..]);
        return result.ToString().AsMemory();
    }

    /// <summary>Entities and control characters as <see cref="MermaidText.Decode(ReadOnlySpan{char})"/> reads them; <paramref name="source"/> itself when it has none.</summary>
    private static string DecodeEntities(string source) => MermaidText.NeedsDecoding(source) ? MermaidText.DecodeReferences(source) : source;

    private static bool Word(char value) => char.IsAsciiLetterOrDigit(value) || value == '_';
    internal static bool Escapable(char value) => value is >= '!' and <= '/' or >= ':' and <= '@' or >= '[' and <= '`' or >= '{' and <= '~';

    /// <summary>The <c>&lt;a&gt;</c> or <c>&lt;/a&gt;</c> at <paramref name="at"/>, and the index after it.</summary>
    internal static bool Anchor(ReadOnlySpan<char> source, int at, out int end, out bool closing) =>
        Tag(source, at, out end, out TagKind kind, out closing) && kind == TagKind.Anchor;

    private static bool Tag(ReadOnlySpan<char> source, int start, out int end, out TagKind kind, out bool closing) {
        end = start;
        kind = TagKind.Other;
        int at = start + 1;
        closing = at < source.Length && source[at] == '/';
        if (closing)
            at++;
        int first = at;
        if (at >= source.Length || !char.IsAsciiLetter(source[at]))
            return false;
        while (at < source.Length && (char.IsAsciiLetterOrDigit(source[at]) || source[at] is '_' or '-'))
            at++;
        if (!Tags.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(source.Slice(first, at - first), out string? canonical)
            || at == source.Length || source[at] is not ('>' or '/' or ' ' or '\t' or '\r' or '\n'))
            return false;
        if (source[at] == '/' && (at + 1 == source.Length || source[at + 1] != '>'))
            return false;
        int close = at;
        char quote = '\0';
        for (; close < source.Length; close++) {
            char current = source[close];
            if (quote != '\0') {
                if (current == quote)
                    quote = '\0';
                continue;
            }
            if (current == '>')
                break;
            if (current == '<')
                return false;
            if (current is '\'' or '"')
                quote = current;
        }
        if (close == source.Length)
            return false;
        kind = canonical switch {
            "b" or "strong" => TagKind.Bold,
            "i" or "em" => TagKind.Italic,
            "br" => TagKind.Break,
            "a" => TagKind.Anchor,
            "u" or "ins" => TagKind.Underline,
            "s" or "strike" or "del" => TagKind.Strike,
            "sub" => TagKind.Subscript,
            "sup" => TagKind.Superscript,
            _ => TagKind.Other,
        };
        end = close + 1;
        return true;
    }
}
