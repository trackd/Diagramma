using System.Buffers;
using static Diagramma.Rendering.Scenes.SceneComposer;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Rendering.Palette;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using Canvas = Diagramma.Rendering.Cells.CellCanvas;

namespace Diagramma.Mermaid.Parsing.Tokens;

internal static partial class SyntaxReader {
    /// <summary>
    /// Layout's label text: trimmed, optionally unquoted, HTML tags and (unless <paramref name="markdown"/> is false, for types
    /// that read no markdown strings) the marks of a markdown string (<see cref="MermaidLabelText.TakeMarkdownString"/>) removed, then
    /// <see cref="MermaidText.Decode(ReadOnlySpan{char})"/>, with one space for each run of blanks unless <paramref name="fold"/> is false.
    /// </summary>
    internal static string Decode(ReadOnlySpan<char> text, bool unquote = true, bool markdown = true, bool fold = true, bool quoted = false) {
        if (markdown)
            markdown = MermaidLabelText.TakeMarkdownString(ref text, unquote, quoted);
        else {
            text = text.Trim();
            if (unquote)
                text = Unquote(text);
        }
        if (markdown || text.IndexOf('<') >= 0)
            text = WithoutMarkup(text, markdown);
        return fold ? Folded(MermaidText.Decode(text)) : MermaidText.Decode(text);
    }

    /// <summary>
    /// <paramref name="text"/> with one space for each run of spaces and tabs, as Mermaid 13's label layout draws every label (core
    /// text/label.ts <c>collapsed</c>, <c>tidy</c>); the text itself when it has none, and a label with math as it is.
    /// </summary>
    internal static string Folded(string text) {
        if (!text.Contains('\t') && !text.Contains("  ", StringComparison.Ordinal))
            return text;
        if (MermaidLabelText.HasMath(text))
            return text.Replace('\t', ' ');
        TextBufferWriter writer = TextBufferWriter.Rent();
        try {
            bool blank = false;
            foreach (char character in text) {
                bool space = character is ' ' or '\t';
                if (!space)
                    writer.Write(character);
                else if (!blank)
                    writer.Write(' ');
                blank = space;
            }
            return writer.ToString();
        }
        finally {
            TextBufferWriter.Return(writer);
        }
    }

    // The tags Mermaid 13 draws in a label (core text/label.ts). Any other tag, such as `<span>` or `List<int>`, is shown as written.
    private static bool IsTag(ReadOnlySpan<char> name) => name switch {
        "b" or "strong" or "i" or "em" or "u" or "ins" or "s" or "strike" or "del" or "sub" or "sup" or "a" => true,
        _ => false,
    };

    /// <summary>
    /// Removes HTML tags and, in a markdown string, emphasis marks, indentation and each <c>[text](url)</c> link's syntax:
    /// labels are not drawn in styled runs. Line breaks are left for decoding, which comes after, so an entity never becomes a tag.
    /// </summary>
    internal static string WithoutMarkup(ReadOnlySpan<char> text, bool markdown, bool preserveWhitespace = false) {
        if (!markdown && text.IndexOf('<') < 0)
            return text.ToString();
        TextBufferWriter builder = TextBufferWriter.Rent();
        int[]? brackets = null; // what Link found for each `[`
        try {
            int linkClose = -1, linkEnd = -1, lineEnd = -1, imageLine = -1;
            int close = -1; // the next `>`, or the length when there is none
            for (int i = 0; i < text.Length; i++) {
                char value = text[i];
                if (i == linkClose) {
                    i = linkEnd - 1;
                    linkClose = -1;
                    continue;
                }
                // A markdown image: its alt text with ImageLabels on (in text output, or as written when it has none), else
                // its `![` as written, whose `[` starts no link.
                if (markdown && value == '!' && i + 1 < text.Length && text[i + 1] == '[') {
                    if (LabelImages.On) {
                        if (brackets is null) {
                            brackets = ArrayPool<int>.Shared.Rent(text.Length);
                            brackets.AsSpan(0, text.Length).Clear();
                        }
                        if (lineEnd < i)
                            lineEnd = text[i..].IndexOfAny('\r', '\n') is var next and >= 0 ? i + next : text.Length;
                        if (RichLabel.Link(text, i + 1, lineEnd, brackets, out int altClose, out int imageEnd, allowEmpty: true)) {
                            builder.Write(altClose > i + 2 ? text[(i + 2)..altClose] : LabelImages.Ascii ? text[i..imageEnd] : default);
                            i = imageEnd - 1;
                            continue;
                        }
                    }
                    builder.Write("![");
                    i++;
                    continue;
                }
                // An `<img>`: its alt text with ImageLabels on (in text output, or as written when it has none), else itself as
                // written but for the payload of a `data:` URI, drawn as `…` (#9282).
                if (value == '<' && i + 4 < text.Length && text.Slice(i + 1, 3).Equals("img", StringComparison.OrdinalIgnoreCase)
                    && LabelImages.TagEnd(text, i, imageLine < i ? imageLine = LineEnd(text, i) : imageLine) is var tagEnd and > 0) {
                    ReadOnlySpan<char> tag = text[i..tagEnd];
                    if (LabelImages.On) {
                        LabelImages.Attributes written = LabelImages.Read(tag);
                        bool payload = LabelImages.Payload(tag, out int from, out int to);
                        if (written.HasAlt && !written.Alt.IsEmpty)
                            builder.Write(written.Alt);
                        else if (LabelImages.Ascii)
                            WriteLiteralTag(builder, payload ? string.Concat(tag[..from], "…", tag[to..]) : tag);
                        i = tagEnd - 1;
                        continue;
                    }
                    if (LabelImages.Payload(tag, out int cut, out int resume)) {
                        WriteLiteralTag(builder, string.Concat(tag[..cut], "…", tag[resume..]));
                        i = tagEnd - 1;
                        continue;
                    }
                }
                // A markdown link draws its text, as Mermaid 13's label reader does; link text reads no further link.
                if (markdown && value == '[' && linkClose < 0) {
                    if (brackets is null) {
                        brackets = ArrayPool<int>.Shared.Rent(text.Length);
                        brackets.AsSpan(0, text.Length).Clear();
                    }
                    if (lineEnd < i)
                        lineEnd = text[i..].IndexOfAny('\r', '\n') is var next and >= 0 ? i + next : text.Length;
                    if (RichLabel.Link(text, i, lineEnd, brackets, out linkClose, out linkEnd))
                        continue;
                }
                if (value == '<') {
                    int name = i + 1 < text.Length && text[i + 1] == '/' ? i + 2 : i + 1, end = name;
                    while (end < text.Length && char.IsAsciiLetterOrDigit(text[end]))
                        end++;
                    if (close < i)
                        close = text[i..].IndexOf('>') is var found and >= 0 ? i + found : text.Length;
                    if (close < text.Length && close >= end && (close == end || text[end] is ' ' or '/')) {
                        if (IsTag(text.Slice(name, end - name))) {
                            i = close;
                            continue;
                        }
                        if (end > name) {
                            // A tag shown as written: Mermaid reads its `="…"` attribute quotes as `='…'`.
                            WriteLiteralTag(builder, text[i..(close + 1)]);
                            i = close;
                            continue;
                        }
                    }
                }

                // `*` and `_` mark emphasis only next to a word, so `2 * 3` and `snake_case` stay.
                if (markdown && value is '*' or '_') {
                    int run = i;
                    while (run < text.Length && text[run] == value)
                        run++;
                    bool before = i > 0 && !char.IsWhiteSpace(text[i - 1]), after = run < text.Length && !char.IsWhiteSpace(text[run]);
                    if (!(value == '*' ? before || after : before != after))
                        builder.Write(text[i..run]);
                    i = run - 1;
                    continue;
                }

                builder.Write(value);
            }

            if (!markdown || preserveWhitespace)
                return builder.ToString();

            ReadOnlySpan<char> content = builder.WrittenSpan.Trim('\n');
            int length = MarkdownLength(content);
            return string.Create(length, builder, static (destination, source) => {
                ReadOnlySpan<char> lines = source.WrittenSpan.Trim('\n');
                int written = 0;
                bool first = true;
                while (!lines.IsEmpty) {
                    int newline = lines.IndexOf('\n');
                    ReadOnlySpan<char> line = (newline < 0 ? lines : lines[..newline]).Trim();
                    if (!first)
                        destination[written++] = '\n';
                    line.CopyTo(destination[written..]);
                    written += line.Length;
                    first = false;
                    lines = newline < 0 ? [] : lines[(newline + 1)..];
                }
            });
        }
        finally {
            if (brackets is not null)
                ArrayPool<int>.Shared.Return(brackets);
            TextBufferWriter.Return(builder);
        }
    }

    /// <summary>Writes a tag shown as text, with each <c>="…"</c> attribute quote as <c>'</c>, as Mermaid's source cleanup does.</summary>
    private static int LineEnd(ReadOnlySpan<char> text, int at) => text[at..].IndexOfAny('\r', '\n') is var next and >= 0 ? at + next : text.Length;

    private static void WriteLiteralTag(TextBufferWriter builder, ReadOnlySpan<char> tag) {
        for (int at = 0; at < tag.Length; at++) {
            if (tag[at] == '=' && at + 1 < tag.Length && tag[at + 1] == '"' && tag[(at + 2)..].IndexOf('"') is var close and >= 0) {
                builder.Write('=');
                builder.Write('\'');
                builder.Write(tag.Slice(at + 2, close));
                builder.Write('\'');
                at += close + 2;
                continue;
            }
            builder.Write(tag[at]);
        }
    }

    private static int MarkdownLength(ReadOnlySpan<char> content) {
        int length = 0;
        bool first = true;
        while (!content.IsEmpty) {
            int newline = content.IndexOf('\n');
            ReadOnlySpan<char> line = (newline < 0 ? content : content[..newline]).Trim();
            if (!first)
                length++;
            length += line.Length;
            first = false;
            content = newline < 0 ? [] : content[(newline + 1)..];
        }

        return length;
    }

    internal static int ShapePadding(ShapeKind shape) => shape switch {
        ShapeKind.DoubleCircle => 6,
        ShapeKind.Hexagon or ShapeKind.Parallelogram or ShapeKind.ParallelogramAlternate or ShapeKind.Trapezoid or ShapeKind.TrapezoidAlternate => 6,
        ShapeKind.Subroutine or ShapeKind.Circle or ShapeKind.Stadium or ShapeKind.Class => 4,
        _ => 2
    };
    internal static ReadOnlySpan<char> Unquote(ReadOnlySpan<char> text) => text.Length >= 2 && text[0] == '"' && text[^1] == '"' ? text[1..^1] : text;
    internal static int FindUnquoted(ReadOnlySpan<char> text, ReadOnlySpan<char> token) {
        bool quoted = false;
        for (int i = 0; i <= text.Length - token.Length; i++) {
            if (text[i] == '"')
                quoted = !quoted;
            if (!quoted && text[i..].StartsWith(token))
                return i;
        }

        return -1;
    }

    /// <summary>
    /// Wraps each line of <paramref name="text"/> to <paramref name="width"/> columns between words, splitting a word only when it
    /// alone is wider (<see cref="TerminalCells.WrapLength"/>). False only when not one grapheme fits.
    /// </summary>
    internal static bool Wrap(ReadOnlySpan<char> text, int width, List<string> lines) {
        foreach (Range range in text.Split('\n')) {
            ReadOnlySpan<char> remaining = text[range];
            do {
                int length = TerminalCells.WrapLength(remaining, width, out int consumed);
                if (consumed == 0 && !remaining.IsEmpty)
                    return false;
                lines.Add(remaining[..length].ToString());
                remaining = remaining[consumed..];
            }
            while (!remaining.IsEmpty);
        }

        return true;
    }

    internal static ReadOnlySpan<char> WithoutComment(ReadOnlySpan<char> line) {
        bool quoted = false;
        for (int i = 0; i < line.Length - 1; i++) {
            if (line[i] == '"')
                quoted = !quoted;
            if (!quoted && line[i] == '%' && line[i + 1] == '%')
                return line[..i];
        }

        return line;
    }

    internal static bool DiagramIdentifier(ReadOnlySpan<char> id) {
        if (id.IsEmpty || id.Length > 512)
            return false;
        foreach (char value in id) {
            if (!char.IsLetterOrDigit(value) && value is not ('_' or '-'))
                return false;
        }

        return true;
    }

    /// <summary>
    /// At most the supplied character budget, with no control character other than a line break. The default is the shared
    /// label limit (<see cref="Diagrams.MermaidLimits.MaxLabelLength"/>), the same as the pixel layouts' default budget.
    /// </summary>
    internal static bool ValidDiagramLabel(ReadOnlySpan<char> label, bool literal = false, int maxLength = Diagrams.MermaidLimits.MaxLabelLength) {
        _ = literal;
        if (label.Length > maxLength)
            return false;
        foreach (char value in label) {
            if (char.IsControl(value) && value != '\n')
                return false;
        }

        return true;
    }
}
