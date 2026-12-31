using System.Numerics;

namespace Diagramma.Layout.Pixels.Drawing;

/// <summary>A measured block of centered lines.</summary>
internal sealed partial class PixelText {
    private readonly LabelFont _font;
    private readonly float _lineHeight;
    private readonly TextLines _lines;
    // The lines, of the first 64, that a break inside a word parts from the line before: no blank stood between them.
    private readonly ulong _inWord;

    /// <summary>The lines of a text with break hints in it, with the text on one line: they no longer say which hyphens were written.</summary>
    private sealed class HintedLines(string whole) : List<(string Text, float Width)> {
        internal string Whole { get; } = whole;
    }

    /// <summary>The measured block: the widest line by all lines.</summary>
    internal Vector2 Size { get; }
    internal LabelFont Font => _font;
    internal TextLines Lines => _lines;

    /// <param name="text">The text; <c>\n</c> breaks lines.</param>
    /// <param name="font">The font it is measured with.</param>
    /// <param name="wrap">Lines break at spaces beyond this width. A single longer word stays whole.</param>
    /// <param name="bold">Bold advances are wider; Arial Bold's are within a tenth of the regular ones.</param>
    /// <param name="lineHeight">Optional distance between lines, otherwise the font's default.</param>
    /// <param name="breakLongWords">Split words wider than the available width at grapheme boundaries.</param>
    /// <param name="javascriptWhitespace">Use JavaScript's whitespace rules for trimming.</param>
    /// <param name="mermaidData">Use Mermaid data-label wrapping rules.</param>
    /// <param name="preserveWhitespace">Retain authored whitespace on explicit lines, as used by YAML block strings.</param>
    /// <param name="breakAtCommas">Prefer comma boundaries when splitting long class signatures and generic headers.</param>
    /// <param name="breakInWords">Also break a word where Mermaid 13 does, as after a hyphen, before a bracket or between two characters of Chinese.</param>
    /// <param name="literal">Keep a soft hyphen as a character of the text, as Mermaid 13 does in what is not a label: JSON, YAML, a grammar and a commit's id.</param>
    internal PixelText(ReadOnlyMemory<char> text, in LabelFont font, float wrap, bool bold, float? lineHeight = null, bool breakLongWords = false, bool javascriptWhitespace = false, bool mermaidData = false, bool preserveWhitespace = false, bool breakAtCommas = false, bool breakInWords = true, bool literal = false) {
        WorkWatch.Check();
        _font = font;
        _lineHeight = lineHeight ?? font.LineHeight;
        // A label on one line that does not wrap, as most are, needs a list of one rather than four; one that breaks or wraps
        // grows as before.
        bool single = !text.Span.Contains('\n');
        List<(string Text, float Width)>? lines = null;
        float widest = 0;
        // A soft hyphen or a zero-width space in a word is a place to break it, in every label.
        bool hints = !literal && text.Span.IndexOfAny('\u00ad', '\u200b') >= 0;
        if (hints)
            lines = new HintedLines(text.ToString().Replace("\u00ad", "", StringComparison.Ordinal).Replace('\n', ' ').Trim());
        foreach (Range range in text.Span.Split('\n')) {
            ReadOnlyMemory<char> rest = text[range];
            ReadOnlySpan<char> left = preserveWhitespace ? rest.Span : javascriptWhitespace ? JavaScriptWhitespace.TrimStart(rest.Span) : rest.Span.TrimStart();
            ReadOnlySpan<char> trimmed = preserveWhitespace ? left : javascriptWhitespace ? JavaScriptWhitespace.TrimEnd(left) : left.TrimEnd();
            rest = rest.Slice(rest.Length - left.Length, trimmed.Length);
            if (mermaidData || hints) {
                AppendMermaidData(lines ??= [], rest, wrap, bold, splitWords: mermaidData || breakLongWords, ref widest);
                continue;
            }
            do {
                int length = Fit(rest.Span, wrap, bold, breakLongWords, javascriptWhitespace, breakAtCommas, breakInWords, out float width);
                widest = MathF.Max(widest, width);
                if (single && lines is null && length == rest.Length) {
                    _lines = new(Line(rest), width);
                    break;
                }
                (lines ??= []).Add((Line(rest[..length]), width));
                rest = rest[length..];
                left = javascriptWhitespace ? JavaScriptWhitespace.TrimStart(rest.Span) : rest.Span.TrimStart();
                if (left.Length == rest.Length && !rest.IsEmpty && lines.Count < 64)
                    _inWord |= 1UL << lines.Count;
                rest = rest[(rest.Length - left.Length)..];
            }
            while (!rest.IsEmpty);
        }
        if (lines is not null)
            _lines = new(lines);
        Size = new(widest, _lines.Count * _lineHeight);
    }

    /// <summary>A line's text: the string it was cut from when it is all of that string, as a one-line label is.</summary>
    private static string Line(ReadOnlyMemory<char> line) =>
        System.Runtime.InteropServices.MemoryMarshal.TryGetString(line, out string? whole, out int start, out int length) && start == 0 && length == whole.Length
            ? whole : line.ToString();

    /// <summary>All of it on one line.</summary>
    internal string Whole {
        get {
            if (_lines.Several is HintedLines hinted)
                return hinted.Whole;
            if (_lines.Count == 0)
                return string.Empty;
            if (_lines.Count == 1)
                return _lines[0].Text;
            int length = _lines.Count - 1 - BitOperations.PopCount(_inWord);
            foreach ((string Text, float Width) line in _lines)
                length = checked(length + line.Text.Length);
            return string.Create(length, (_lines, _inWord), static (destination, state) => {
                (TextLines lines, ulong inWord) = state;
                int at = 0;
                for (int i = 0; i < lines.Count; i++) {
                    if (i > 0 && (i >= 64 || ((inWord >> i) & 1) == 0))
                        destination[at++] = ' ';
                    string text = lines[i].Text;
                    text.AsSpan().CopyTo(destination[at..]);
                    at += text.Length;
                }
            });
        }
    }

    private void AppendMermaidData(List<(string Text, float Width)> lines, ReadOnlyMemory<char> text, float wrap, bool bold, bool splitWords, ref float widest) {
        ReadOnlySpan<char> line = text.Span;
        int at = 0, bodyStart = 0, bodyEnd = 0, prefixLength = 0;
        float width = 0;
        char[]? prefix = null;
        try {
            while (at < line.Length) {
                int end = MermaidPieceEnd(line, at);
                ReadOnlySpan<char> part = line[at..end];
                ReadOnlySpan<char> leadingTrimmed = JavaScriptWhitespace.TrimStart(part);
                ReadOnlySpan<char> core = JavaScriptWhitespace.TrimEnd(leadingTrimmed);
                int leadLength = part.Length - leadingTrimmed.Length;
                float lead = _font.Measure(part[..leadLength], bold);
                float coreWidth = MeasureMermaidData(core, bold);
                float trail = _font.Measure(leadingTrimmed[core.Length..], bold);
                bool fits = width + lead + coreWidth <= wrap;
                if (part.EndsWith("\u00ad", StringComparison.Ordinal)) {
                    fits = width + MeasureMermaidData(part[..^1], bold, appendHyphen: true) <= wrap;
                    if (!fits) {
                        int last = end;
                        // It is too wide already: a long chain of soft hyphens is not gone through for each line.
                        for (float reach = width; last < line.Length && line[last - 1] == '\u00ad' && (_font.Face is not null || reach - (_font.Size * 3) <= wrap);) {
                            int from = last;
                            last = MermaidPieceEnd(line, last);
                            reach += MeasureMermaidData(line[from..last], bold);
                        }
                        ReadOnlySpan<char> remaining = JavaScriptWhitespace.TrimEnd(line[at..last]);
                        fits = width + MeasureMermaidData(remaining, bold) <= wrap;
                    }
                }
                if (!fits && width > 0) {
                    EmitMermaidData(lines, text[bodyStart..bodyEnd], prefix, prefixLength, true, bold, ref widest);
                    prefixLength = 0;
                    at += leadLength;
                    bodyStart = bodyEnd = at;
                    width = lead = 0;
                }
                if (splitWords && width == 0 && lead + coreWidth > wrap) {
                    if (bodyEnd > bodyStart) {
                        prefix ??= ArrayPool<char>.Shared.Rent(line.Length);
                        line[bodyStart..bodyEnd].CopyTo(prefix.AsSpan(prefixLength));
                        prefixLength += bodyEnd - bodyStart;
                    }
                    int chunk = at, cursor = at;
                    float chunkWidth = 0;
                    while (cursor < end) {
                        int length = TerminalCells.NextClusterLength(line[cursor..end]);
                        ReadOnlySpan<char> cluster = line.Slice(cursor, length);
                        float advance = MeasureMermaidData(cluster, bold);
                        if (cursor > chunk && advance > 0 && !JavaScriptWhitespace.IsSpace(cluster[0]) && chunkWidth + advance > wrap) {
                            EmitMermaidData(lines, text[chunk..cursor], null, 0, true, bold, ref widest);
                            chunk = cursor;
                            chunkWidth = 0;
                        }
                        chunkWidth += advance;
                        cursor += length;
                    }
                    bodyStart = chunk;
                    bodyEnd = end;
                    width = MeasureMermaidData(line[chunk..end], bold);
                }
                else {
                    bodyEnd = end;
                    width += lead + coreWidth + trail;
                }
                at = end;
            }
            EmitMermaidData(lines, text[bodyStart..bodyEnd], prefix, prefixLength, false, bold, ref widest);
        }
        finally {
            if (prefix is not null)
                ArrayPool<char>.Shared.Return(prefix);
        }
    }

    private void EmitMermaidData(List<(string Text, float Width)> lines, ReadOnlyMemory<char> text, char[]? prefix, int prefixLength, bool broken, bool bold, ref float widest) {
        if (prefixLength > 0) {
            ReadOnlySpan<char> prefixText = JavaScriptWhitespace.TrimStart(prefix.AsSpan(0, prefixLength));
            if (text.IsEmpty)
                prefixText = JavaScriptWhitespace.TrimEnd(prefixText);
            prefixLength = prefixText.Length;
            prefixText.CopyTo(prefix);
        }
        ReadOnlySpan<char> body = text.Span;
        ReadOnlySpan<char> left = prefixLength == 0 ? JavaScriptWhitespace.TrimStart(body) : body;
        ReadOnlySpan<char> trimmed = JavaScriptWhitespace.TrimEnd(left);
        text = text.Slice(body.Length - left.Length, trimmed.Length);
        if (text.IsEmpty && prefixLength > 0)
            prefixLength = JavaScriptWhitespace.TrimEnd(prefix.AsSpan(0, prefixLength)).Length;
        string line = FinishMermaidData(text, prefix, prefixLength, broken);
        float width = _font.Measure(line.AsSpan(), bold);
        lines.Add((line, width));
        widest = MathF.Max(widest, width);
    }

    private static int MermaidPieceEnd(ReadOnlySpan<char> line, int start) {
        int at = start;
        while (at < line.Length && JavaScriptWhitespace.IsSpace(line[at]))
            at++;
        int open = at;
        while (open < line.Length && IsMermaidOpen(line[open]))
            open++;
        if (open == line.Length || !IsMermaidCjk(line[open]))
            open = at;
        if (open < line.Length && IsMermaidCjk(line[open])) {
            at = open + 1;
            while (at < line.Length && IsMermaidClose(line[at]))
                at++;
        }
        else if (at < line.Length && !IsMermaidHint(line[at]) && !IsMermaidCjk(line[at])) {
            while (at < line.Length && !JavaScriptWhitespace.IsSpace(line[at]) && !IsMermaidCjk(line[at]) && !IsMermaidHint(line[at])) {
                if (line[at] == '-' && at > start && at + 1 < line.Length &&
                    (char.IsLetter(line[at - 1]) || char.IsNumber(line[at - 1])) &&
                    char.IsLetter(line[at + 1]) && (!IsMermaidCjk(line[at + 1]) || IsMermaidClose(line[at + 1]))) {
                    return at + 1;
                }

                at++;
            }
            while (at < line.Length && IsMermaidHint(line[at]))
                at++;
            while (at < line.Length && IsMermaidClose(line[at]))
                at++;
        }
        else {
            while (at < line.Length && IsMermaidHint(line[at]))
                at++;
        }
        while (at < line.Length && JavaScriptWhitespace.IsSpace(line[at]))
            at++;
        return at;
    }

    private static bool IsMermaidCjk(char c) =>
        c is (>= '\u2e80' and <= '\u9fff') or (>= '\uf900' and <= '\ufaff') or (>= '\uff00' and <= '\uff60');
    private static bool IsMermaidHint(char c) => c is '\u200b' or '\u00ad';
    private static bool IsMermaidOpen(char c) => "（［｛「『【〔〈《〘〖([{".AsSpan().Contains(c);
    private static bool IsMermaidClose(char c) => "、。，．：；！？）］｝」』】〕〉》〙〗ー…‥・ゝゞぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮ,.:;?!)]}".AsSpan().Contains(c);

    private float MeasureMermaidData(ReadOnlySpan<char> text, bool bold, bool appendHyphen = false) {
        if (!appendHyphen && !text.Contains('\u00ad'))
            return _font.Measure(text, bold);
        char[]? rented = null;
        Span<char> buffer = text.Length + 1 <= 512 ? stackalloc char[text.Length + 1] :
            (rented = ArrayPool<char>.Shared.Rent(text.Length + 1));
        try {
            int length = 0;
            foreach (char c in text) {
                if (c != '\u00ad')
                    buffer[length++] = c;
            }

            if (appendHyphen)
                buffer[length++] = '-';
            return _font.Measure(buffer[..length], bold);
        }
        finally {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented);
        }
    }

    private static string FinishMermaidData(ReadOnlyMemory<char> text, char[]? prefix, int prefixLength, bool broken) {
        int softHyphens = 0;
        if (prefix is not null) {
            foreach (char c in prefix.AsSpan(0, prefixLength)) {
                if (c == '\u00ad')
                    softHyphens++;
            }
        }

        foreach (char c in text.Span) {
            if (c == '\u00ad')
                softHyphens++;
        }

        if (softHyphens == 0 && prefixLength == 0)
            return text.ToString();
        bool appendHyphen = broken && (text.IsEmpty ? prefixLength > 0 && prefix![prefixLength - 1] == '\u00ad' : text.Span[^1] == '\u00ad');
        return string.Create(prefixLength + text.Length - softHyphens + (appendHyphen ? 1 : 0), (text, prefix, prefixLength, appendHyphen), static (destination, state) => {
            int at = 0;
            if (state.prefix is not null) {
                foreach (char c in state.prefix.AsSpan(0, state.prefixLength)) {
                    if (c != '\u00ad')
                        destination[at++] = c;
                }
            }

            foreach (char c in state.text.Span) {
                if (c != '\u00ad')
                    destination[at++] = c;
            }

            if (state.appendHyphen)
                destination[at] = '-';
        });
    }

    private int Fit(ReadOnlySpan<char> line, float wrap, bool bold, bool breakLongWords, bool javascriptWhitespace, bool breakAtCommas, bool breakInWords, out float width) {
        if (breakLongWords && float.IsFinite(wrap)) {
            // Bound this probe so wrapping a long suffix never repeatedly measures its full remainder.
            if (line.Length <= 64 && (width = _font.Measure(line, bold)) <= wrap)
                return line.Length;
            int offset = 0, lastSpace = -1;
            float measured = 0, spaceWidth = 0;
            bool inWhitespace = false;
            while (offset < line.Length) {
                int count = TerminalCells.NextClusterLength(line[offset..]);
                float nextWidth = _font.Face is null
                    ? measured + _font.Measure(line.Slice(offset, count), bold)
                    : _font.Measure(line[..(offset + count)], bold);
                bool whitespace = line[offset] == ' ' || (javascriptWhitespace && JavaScriptWhitespace.IsSpace(line[offset]));
                if (whitespace && offset > 0 && (!javascriptWhitespace || !inWhitespace)) {
                    lastSpace = offset;
                    spaceWidth = measured;
                }
                inWhitespace = whitespace;
                if (offset > 0 && nextWidth > wrap) {
                    width = lastSpace >= 0 ? spaceWidth : measured;
                    return lastSpace >= 0 ? lastSpace : offset;
                }
                if (breakAtCommas && line[offset] == ',') {
                    lastSpace = offset + count;
                    spaceWidth = nextWidth;
                }
                measured = nextWidth;
                offset += count;
            }
            width = measured;
            return offset;
        }
        width = _font.Measure(line, bold);
        if (width <= wrap)
            return line.Length;
        int best = line.Length;
        for (int space = NextBreak(line, 0, breakInWords); space > 0 && space < line.Length;) {
            float candidate = _font.Measure(line[..space], bold);
            if (candidate > wrap && best < line.Length)
                break;
            (best, width) = (space, candidate);
            if (candidate > wrap)
                break;
            space = NextBreak(line, space + 1, breakInWords);
        }
        return best;
    }

    /// <summary>Where a line may next end, from <paramref name="from"/> on; -1 when nowhere.</summary>
    private static int NextBreak(ReadOnlySpan<char> line, int from, bool inWords) {
        int space = from >= line.Length ? -1 : line[from..].IndexOf(' ');
        int end = space < 0 ? line.Length : from + space;
        if (inWords) {
            for (int at = Math.Max(1, from); at < end; at++) {
                if (BreaksBetween(at > 1 ? line[at - 2] : ' ', line[at - 1], line[at]))
                    return at;
            }
        }

        return space < 0 ? -1 : end;
    }

    /// <summary>Mermaid 13's break opportunities inside a word (core text label.ts <c>RE_BREAK</c>), between two characters.</summary>
    private static bool BreaksBetween(char before, char last, char next) {
        // What may not start a line, and what a dash may not follow.
        bool stays = char.IsWhiteSpace(next) || IsMermaidHint(next) || IsMermaidClose(next) || next is '"' or '\'' or '/' or (>= '\u2010' and <= '\u2013');
        // Between two characters of Chinese or Japanese, and beside one, but for what closes before the break and opens after it.
        if (IsMermaidCjk(last) || IsMermaidCjk(next))
            return !char.IsWhiteSpace(last) && !IsMermaidOpen(last) && !char.IsWhiteSpace(next) && !IsMermaidHint(next) && !IsMermaidClose(next);
        bool opened = char.IsWhiteSpace(before) || before == '<' || IsMermaidOpen(before);
        return last switch {
            '-' when !opened && before != '-' && !stays && next is not ('-' or '$') && !char.IsAsciiDigit(next) => true,
            '\u2010' or '\u2012' or '\u2013' when !opened && !stays && next != '-' => true,
            '\u2026' when !stays && next != '-' => true,
            '\u2014' when !stays && next is not ('-' or '\u2014') => true,
            '?' when !stays => true,
            '$' when next == '%' || IsCurrency(next) => true,
            _ when (last == '%' || IsCurrency(last)) && (next is '$' or '%' || IsCurrency(next)) => true,
            '!' or '.' or ',' or ':' or ';' or ')' or ']' or '}' or '/' when next is '¡' or '¿' || IsCurrency(next) => true,
            _ when next == '\u2014' => last != '\u2014' && last != '<' && !char.IsWhiteSpace(last) && !IsMermaidOpen(last),
            _ when next is '(' or '[' or '{' or '<' => "!\"#%&),-.:;=>\\]|}~".AsSpan().Contains(last),
            _ => false,
        };

        static bool IsCurrency(char c) {
            return c is '€' or '£' or '¥' or '¢' or '°' or '±' or '‰';
        }
    }

    /// <summary>A drawing's <paramref name="title"/>, or null for none, with its styles where it is the front matter's.</summary>
    internal static PixelText? Title(string? title, in LayoutSettings options, in LabelFont font, float width, bool bold) =>
        string.IsNullOrEmpty(title) ? null : options.CaptionRuns(title) is { } runs ? new PixelText(runs, font, width, bold)
            : new PixelText(title.AsMemory(), font, width, bold);

    /// <summary>
    /// How much higher a title of several lines stands than Mermaid 13's, whose first line has its baseline
    /// <paramref name="topMargin"/> above the drawing whatever follows it: nothing while the last line stays off the boxes, which
    /// start a margin of 8 px inside the drawing.
    /// </summary>
    internal float TitleLift(float topMargin) => _lines.Count < 2 ? 0 : MathF.Max(0, Size.Y - _font.Ascent - topMargin - 4);

    /// <summary>Draws the lines centered on a point, each centred in the block or, as asked, at its left or right side.</summary>
    internal void Draw(PixelSceneBuilder scene, Vector2 center, int color, LabelDecoration decoration, bool leftAligned = false, bool rightAligned = false) {
        if (_styledLines is not null) {
            DrawStyled(scene, center, color, decoration, leftAligned, rightAligned: rightAligned);
            return;
        }
        float y = center.Y - ((_lines.Count - 1) * _lineHeight / 2);
        GeometryAnchor anchor = rightAligned ? GeometryAnchor.End : leftAligned ? GeometryAnchor.Start : GeometryAnchor.Middle;
        float x = rightAligned ? center.X + (Size.X / 2) : leftAligned ? center.X - (Size.X / 2) : center.X;
        foreach ((string text, float width) in _lines) {
            if (text.Length > 0) {
                scene.Label(new GeometryLabel {
                    X = x,
                    Y = y,
                    Anchor = anchor,
                    Width = width,
                    FontSize = _font.Size,
                    LineHeight = _lineHeight,
                    FontFamily = _font.Family,
                    FontFace = _font.Face,
                    Weight = _font.Weight,
                    LetterSpacing = _font.LetterSpacing,
                    Value = text,
                    Color = color,
                    Decoration = decoration,
                });
            }
            y += _lineHeight;
        }
    }
}
