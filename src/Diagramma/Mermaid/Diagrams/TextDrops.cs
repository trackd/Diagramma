using Diagramma.Layout.Pixels;

namespace Diagramma.Mermaid.Diagrams;

/// <summary>
/// What Mermaid 13's text output drops and says so (<c>ASCII_DROPPED</c>, shared/ascii's <c>asciiDropped</c>), and its plain text
/// of a label, for the cell drawings ported from a type's <c>ascii.ts</c>.
/// </summary>
internal static class TextDrops {
    /// <summary>
    /// One <see cref="DiagnosticCode.AsciiDropped"/> warning with Mermaid 13's message, <c>Text output has no …; dropped.</c>, at
    /// <paramref name="span"/>; a second with the same message is not added.
    /// </summary>
    internal static void Warn(MermaidDocument document, SourceSpan span, string what) => Rendering.Cells.CellText.Dropped(document, span, what);

    /// <summary>An <c>ASCII_DROPPED</c> warning of <paramref name="message"/>, once a document.</summary>
    internal static void Report(MermaidDocument document, SourceSpan span, string message) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.AsciiDropped && diagnostic.Message == message)
                return;
        }
        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.AsciiDropped, message, default);
    }

    /// <summary>
    /// A <c>style</c>, <c>classDef</c> or <c>class</c> line on the text path, as Mermaid 13's text reads it: a style never costs the
    /// drawing. What the registry reads is kept; a declaration it cannot read (a property or colour text has no form for, or a
    /// statement it cannot read at all) is dropped with one <see cref="DiagnosticCode.AsciiDropped"/> warning naming
    /// <paramref name="what"/>. False only when a style limit is exceeded.
    /// </summary>
    internal static bool Style(MermaidDocument document, StyleDirectives.StyleRegistry styles, SourceSpan span, ReadOnlySpan<char> line, string what) {
        if (styles.Parse(line))
            return true;
        if (styles.LimitExceeded)
            return false;
        int word = line.IndexOf(' ');
        if (word > 0 && line[..word] is "style" or "classDef") {
            ReadOnlySpan<char> rest = line[(word + 1)..].Trim();
            int separator = StyleDirectives.StyleRegistry.Separator(rest, list: false);
            if (separator > 0 && Readable(rest[(separator + 1)..].Trim()) is { } kept
                && !styles.Parse(string.Concat(line[..(word + 1)], rest[..(separator + 1)], kept)) && styles.LimitExceeded)
                return false;
        }
        Warn(document, span, what);
        return true;
    }

    /// <summary><c>classDef name value</c> from a token parser's spans on the text path, as <see cref="Style"/> reads a line.</summary>
    internal static bool Define(MermaidDocument document, StyleDirectives.StyleRegistry styles, SourceSpan span, ReadOnlySpan<char> name, ReadOnlySpan<char> value, string what) {
        if (styles.Define(name, value))
            return true;
        if (styles.LimitExceeded || (Readable(value) is { } kept && !styles.Define(name, kept) && styles.LimitExceeded))
            return false;
        Warn(document, span, what);
        return true;
    }

    /// <summary>The declarations of a style value the registry can read on their own, joined by commas; null when there are none.</summary>
    private static string? Readable(ReadOnlySpan<char> value) {
        StringBuilder? kept = null;
        int depth = 0, start = 0;
        for (int i = 0; i <= value.Length; i++) {
            if (i < value.Length) {
                if (value[i] == '(')
                    depth++;
                else if (value[i] == ')')
                    depth--;
                if (value[i] != ',' || depth != 0 || (i > 0 && value[i - 1] == '\\'))
                    continue;
            }
            ReadOnlySpan<char> declaration = value[start..i].Trim();
            start = i + 1;
            if (declaration.IsEmpty || !StyleDirectives.StyleRegistry.Css(declaration, out _, lenient: false))
                continue;
            kept ??= new StringBuilder(value.Length);
            if (kept.Length > 0)
                kept.Append(',');
            kept.Append(declaration);
        }
        return kept?.ToString();
    }

    /// <summary>
    /// Mermaid 13's <c>warnTextAccessibility</c>: text output has no accessible title or description, so one written warns
    /// <c>ASCII_DROPPED</c>, at the first.
    /// </summary>
    internal static void Accessibility(MermaidDocument document) {
        // The model keeps the last of each, so one written and then emptied is none.
        SourceSpan? first = null;
        bool title = false, description = false;
        foreach (AccessibleTitle statement in document.Descendants<AccessibleTitle>()) {
            first ??= statement.Node.Span;
            title = !statement.NormalizedText.IsWhiteSpace();
        }
        foreach (AccessibleDescription statement in document.Descendants<AccessibleDescription>()) {
            if (first is null || statement.Node.Span.Start < first.Value.Start)
                first = statement.Node.Span;
            description = !statement.NormalizedText.IsWhiteSpace();
        }
        if ((title || description) && first is { } span)
            Warn(document, span, "accTitle and accDescr");
    }

    /// <summary>
    /// Mermaid 13's link warning (core text/link-label.ts): a label's <c>&lt;a&gt;</c> with an <c>href</c> is written as its plain
    /// text, so it warns <c>ASCII_DROPPED</c> once.
    /// </summary>
    internal static void Link(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> written) {
        for (int at = written.IndexOf("<a", StringComparison.OrdinalIgnoreCase); at >= 0;) {
            ReadOnlySpan<char> rest = written[(at + 2)..];
            int close = rest.IndexOf('>');
            if (rest.Length > 0 && (char.IsWhiteSpace(rest[0]) || rest[0] == '>') && close >= 0 && Href(rest[..close])) {
                Report(document, span, "Text output has no links (<a>): shown as plain text.");
                return;
            }
            int next = rest.IndexOf("<a", StringComparison.OrdinalIgnoreCase);
            at = next < 0 ? -1 : at + 2 + next;
        }

        // Whether the tag's attributes hold an href with text.
        static bool Href(ReadOnlySpan<char> attributes) {
            int href = attributes.IndexOf("href", StringComparison.OrdinalIgnoreCase);
            if (href < 0 || (href > 0 && !char.IsWhiteSpace(attributes[href - 1])))
                return false;
            ReadOnlySpan<char> value = attributes[(href + 4)..].TrimStart();
            if (value.IsEmpty || value[0] != '=')
                return false;
            value = value[1..].TrimStart();
            if (value.Length > 0 && value[0] is '"' or '\'') {
                int end = value[1..].IndexOf(value[0]);
                value = end < 0 ? default : value.Slice(1, end);
            }
            else {
                int end = value.IndexOfAny(' ', '\t', '\n');
                value = end < 0 ? value : value[..end];
            }
            return !value.IsWhiteSpace();
        }
    }

    /// <summary>
    /// Mermaid 13's <c>ChartEmphasis</c>: the labels of a drawing checked as they are read, a styled one warning
    /// <c>ASCII_DROPPED</c> once at <see cref="Finish"/>, and a link at once.
    /// </summary>
    internal sealed class Labels(MermaidDocument document, bool markdownAlwaysOn) {
        private SourceSpan? _first;

        /// <summary>Checks the label written at <paramref name="span"/>; <paramref name="quoted"/> when its quotes are not in <paramref name="written"/>.</summary>
        internal void Check(SourceSpan span, ReadOnlySpan<char> written, bool quoted = false) {
            LabelWarnings.CheckIcon(document, span, written);
            Link(document, span, written);
            bool markdown = MermaidLabelText.TakeMarkdownString(ref written, unquote: false, quoted) || markdownAlwaysOn;
            if (_first is null && Emphasis(document, span, written, markdown))
                _first = span;
        }

        internal void Finish(string what = "label formatting") {
            if (_first is { } span)
                Warn(document, span, what);
        }
    }

    /// <summary>
    /// Whether a label written at <paramref name="span"/> draws bold or italic (<paramref name="markdown"/> when it is read as
    /// markdown), which text output writes as plain text.
    /// </summary>
    internal static bool Emphasis(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> written, bool markdown) {
        markdown |= MermaidLabelText.TakeMarkdownString(ref written, unquote: false, MermaidLabelText.IsQuoted(document, span));
        // A tag (<b>, <i>, <u>, <s>, …) styles a label too.
        if (written.IndexOf('<') < 0 && (!markdown || written.IndexOfAny('*', '_') < 0))
            return false;
        return Emphasised(MermaidLabelText.ReadDecoded(document, span, written.ToString(), markdown).Runs);
    }

    /// <summary>Whether a label's runs are styled (bold, italic, underlined or struck), which text output cannot show (shared/ascii's <c>ChartEmphasis</c>).</summary>
    internal static bool Emphasised(List<PixelTextLine>? lines) {
        if (lines is null)
            return false;
        foreach (PixelTextLine line in lines) {
            foreach (PixelTextRun run in line.Runs) {
                if ((run.Decoration & (LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline | LabelDecoration.Strikethrough)) != 0)
                    return true;
            }
        }
        return false;
    }

    /// <summary>A label as one line of plain text: its lines joined by a space, every run of blanks one space, trimmed.</summary>
    internal static string OneLine(string text) {
        ReadOnlySpan<char> trimmed = text.AsSpan().Trim();
        bool clean = true;
        for (int i = 0; clean && i < trimmed.Length; i++)
            clean = !char.IsWhiteSpace(trimmed[i]) || (trimmed[i] == ' ' && !char.IsWhiteSpace(trimmed[i + 1]));
        if (clean)
            return trimmed.Length == text.Length ? text : trimmed.ToString();
        var builder = new StringBuilder(trimmed.Length);
        bool space = false;
        foreach (char c in trimmed) {
            if (char.IsWhiteSpace(c)) {
                space = true;
                continue;
            }
            if (space)
                builder.Append(' ');
            space = false;
            builder.Append(c);
        }
        return builder.ToString();
    }

    /// <summary>
    /// A label's lines as Mermaid 13 lays them out in cells: each line's spaces and tabs one space and trimmed, an empty line kept (a
    /// <c>&lt;br&gt;</c> first is a blank first line); none for a label of no text.
    /// </summary>
    internal static List<string> Lines(string text) {
        if (text.Contains('\r'))
            text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = new List<string>();
        bool any = false;
        var builder = new StringBuilder(text.Length);
        foreach (Range range in text.AsSpan().Split('\n')) {
            ReadOnlySpan<char> line = text.AsSpan()[range];
            builder.Clear();
            // Mermaid's label layout joins a run of spaces and tabs into one space and trims each line as JavaScript does; any other white
            // space (a line separator, a no-break space) inside it stays as written.
            line = line.Trim();
            bool space = false;
            foreach (char c in line) {
                if (c is ' ' or '\t') {
                    space = true;
                    continue;
                }
                if (space)
                    builder.Append(' ');
                space = false;
                builder.Append(c);
            }
            any |= builder.Length > 0;
            lines.Add(builder.ToString());
        }
        if (!any)
            lines.Clear();
        return lines;
    }

    /// <summary>
    /// A quoted label's line breaks as written as Mermaid 13 reads them: each run of breaks one break, none at either end, so a blank
    /// line between two is no line.
    /// </summary>
    internal static string WrittenBreaks(ReadOnlySpan<char> written) {
        if (written.IndexOfAny('\n', '\r') < 0)
            return written.ToString();
        var builder = new StringBuilder(written.Length);
        foreach (Range range in written.Split('\n')) {
            ReadOnlySpan<char> line = written[range].TrimEnd('\r');
            if (line.IsWhiteSpace())
                continue;
            if (builder.Length > 0)
                builder.Append('\n');
            builder.Append(line);
        }
        return builder.ToString();
    }
}
