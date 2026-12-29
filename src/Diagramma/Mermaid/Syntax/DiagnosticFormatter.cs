namespace Diagramma.Mermaid.Syntax;

/// <summary>
/// Formats a diagnostic as Mermaid 13 shows it in an error message: a header with the 1-based line and column, the source
/// line, and a caret under the span, then each related location the same way (Mermaid's <c>formatDiagnostic</c>,
/// core/src/parser-kit/format.ts). Lines are joined with <c>\n</c> and there is no trailing line break.
/// </summary>
/// <remarks>
/// <code>
/// Error at line 3, column 3: Unclosed node label.
/// 3 |   A[one
///   |    ^
/// Note at line 5, column 1: The text ends here.
/// 5 | end
///   | ^
/// </code>
/// Positions count UTF-16 code units; <c>\r\n</c>, <c>\n</c> and a lone <c>\r</c> each end a line. Only the line the span
/// starts on is shown, every tab in it as one space, and the caret run stops at the line's end; it is at least one caret
/// wide. A zero-width span at the end of a text that ends in a line break moves to the end of the last line with text.
/// </remarks>
public static class DiagnosticFormatter {
    /// <summary>Writes the code frame of <paramref name="diagnostic"/>, whose spans point into <paramref name="source"/>.</summary>
    public static void Format(ReadOnlySpan<char> source, in Diagnostic diagnostic, IBufferWriter<char> writer) {
        ArgumentNullException.ThrowIfNull(writer);
        int length = Measure(source, diagnostic, []);
        Span<char> destination = writer.GetSpan(length);
        Write(source, diagnostic, [], destination);
        writer.Advance(length);
    }

    /// <summary>Writes the code frame into <paramref name="destination"/>; false, with nothing counted, when it does not fit.</summary>
    public static bool TryFormat(ReadOnlySpan<char> source, in Diagnostic diagnostic, Span<char> destination, out int charsWritten) {
        int length = Measure(source, diagnostic, []);
        if (length > destination.Length) {
            charsWritten = 0;
            return false;
        }
        charsWritten = Write(source, diagnostic, [], destination);
        return true;
    }

    /// <summary>The code frame of <paramref name="diagnostic"/> as a string.</summary>
    public static string Format(ReadOnlySpan<char> source, in Diagnostic diagnostic) => Format(source, diagnostic, ReadOnlySpan<string>.Empty);

    /// <summary>
    /// The 1-based line and column Mermaid gives for <paramref name="diagnostic"/>: where its span starts, after a zero-width
    /// span at the end of the text moves back to the last line with text.
    /// </summary>
    public static (int Line, int Column) GetPosition(ReadOnlySpan<char> source, in Diagnostic diagnostic) {
        Position at = Locate(source, ClampEnd(source, diagnostic.Span).Start);
        return (at.Line + 1, at.Column + 1);
    }

    /// <summary>The frame with an <c>Expected:</c> line naming <paramref name="expected"/>, as Mermaid writes it for its parsers.</summary>
    internal static string Format(ReadOnlySpan<char> source, in Diagnostic diagnostic, ReadOnlySpan<string> expected) {
        int length = Measure(source, diagnostic, expected);
        char[]? rented = null;
        Span<char> buffer = length <= 512 ? stackalloc char[length] : (rented = ArrayPool<char>.Shared.Rent(length));
        Write(source, diagnostic, expected, buffer);
        string text = new(buffer[..length]);
        if (rented is not null)
            ArrayPool<char>.Shared.Return(rented);
        return text;
    }

    internal static int Measure(ReadOnlySpan<char> source, in Diagnostic diagnostic, ReadOnlySpan<string> expected) {
        var writer = new Writer(default, counting: true);
        Frame(ref writer, source, diagnostic, expected);
        return writer.Position;
    }

    internal static int Write(ReadOnlySpan<char> source, in Diagnostic diagnostic, ReadOnlySpan<string> expected, Span<char> destination) {
        var writer = new Writer(destination, counting: false);
        Frame(ref writer, source, diagnostic, expected);
        return writer.Position;
    }

    private static void Frame(ref Writer writer, ReadOnlySpan<char> source, in Diagnostic diagnostic, ReadOnlySpan<string> expected) {
        SourceSpan span = ClampEnd(source, diagnostic.Span);
        Position at = Locate(source, span.Start);
        ReadOnlySpan<DiagnosticRelatedInformation> related = diagnostic.Related.Span;
        int last = at.Line;
        foreach (ref readonly DiagnosticRelatedInformation item in related)
            last = Math.Max(last, Locate(source, ClampEnd(source, item.Span).Start).Line);
        int gutter = Digits(last + 1);

        writer.Append(diagnostic.Severity switch {
            DiagnosticSeverity.Error => "Error",
            DiagnosticSeverity.Warning => "Warning",
            _ => "Note",
        });
        Header(ref writer, at, diagnostic.Message);
        Snippet(ref writer, source, span, at, gutter);
        if (!expected.IsEmpty) {
            writer.Append("\nExpected: ");
            for (int i = 0; i < expected.Length; i++) {
                if (i > 0)
                    writer.Append(", ");
                writer.Append(ControlText.Visible(expected[i]));
            }
        }
        foreach (ref readonly DiagnosticRelatedInformation item in related) {
            SourceSpan other = ClampEnd(source, item.Span);
            Position where = Locate(source, other.Start);
            writer.Append("\nNote");
            Header(ref writer, where, item.Message);
            Snippet(ref writer, source, other, where, gutter);
        }
    }

    private static void Header(ref Writer writer, Position at, string message) {
        writer.Append(" at line ");
        writer.Number(at.Line + 1);
        writer.Append(", column ");
        writer.Number(at.Column + 1);
        writer.Append(": ");
        writer.Append(message);
    }

    private static void Snippet(ref Writer writer, ReadOnlySpan<char> source, SourceSpan span, Position at, int gutter) {
        int start = at.LineStart;
        int end = LineEnd(source, start);
        writer.Append("\n");
        writer.Repeat(' ', gutter - Digits(at.Line + 1));
        writer.Number(at.Line + 1);
        writer.Append(" | ");
        writer.Text(source[start..end]);
        writer.Append("\n");
        writer.Repeat(' ', gutter);
        writer.Append(" | ");
        writer.Repeat(' ', at.Column);
        writer.Repeat('^', Math.Max(1, Math.Min(span.End, end) - span.Start));
    }

    /// <summary>
    /// Mermaid's <c>clampEofRange</c>: a zero-width span at the very end moves to the end of the last line with text when a
    /// line break follows that line, and to offset 0 when the text holds no text at all.
    /// </summary>
    internal static SourceSpan ClampEnd(ReadOnlySpan<char> source, SourceSpan span) {
        if (span.Start != source.Length || span.Length != 0)
            return span;
        int i = source.Length - 1;
        while (i >= 0 && IsSpace(source[i]))
            i--;
        if (i < 0)
            return span.Start == 0 ? span : default;
        int end = LineEnd(source, i + 1);
        return end == source.Length ? span : new SourceSpan(end, 0);
    }

    /// <summary>The 0-based line and column of <paramref name="offset"/>, clamped to the text, and where its line starts.</summary>
    private static Position Locate(ReadOnlySpan<char> source, int offset) {
        int at = Math.Clamp(offset, 0, source.Length);
        int line = 0, lineStart = 0, i = 0;
        while (i < at) {
            int next = source[i..at].IndexOfAny('\r', '\n');
            if (next < 0)
                break;
            int brk = i + next;
            int after = source[brk] == '\r' && brk + 1 < source.Length && source[brk + 1] == '\n' ? brk + 2 : brk + 1;
            if (after > at)
                break;
            line++;
            lineStart = i = after;
        }
        return new(line, at - lineStart, lineStart);
    }

    private static int LineEnd(ReadOnlySpan<char> source, int start) {
        int next = source[start..].IndexOfAny('\r', '\n');
        return next < 0 ? source.Length : start + next;
    }

    /// <summary>Mermaid's <c>isSpace</c> (core/src/parser-kit/word-space.ts).</summary>
    private static bool IsSpace(char c) => c < 128
        ? c == ' ' || c is >= '\t' and <= '\r'
        : c is '\u00a0' or '\u1680' or (>= '\u2000' and <= '\u200a') or '\u2028' or '\u2029' or '\u202f' or '\u205f' or '\u3000' or '\ufeff';

    private static int Digits(int value) {
        int digits = 1;
        while (value >= 10) {
            value /= 10;
            digits++;
        }
        return digits;
    }

    private readonly record struct Position(int Line, int Column, int LineStart);

    /// <summary>Counts what it is given, or writes it; one pass measures, the next writes into a span of that length.</summary>
    private ref struct Writer(Span<char> destination, bool counting) {
        private readonly Span<char> _destination = destination;
        private readonly bool _counting = counting;
        public int Position;

        public void Append(scoped ReadOnlySpan<char> text) {
            if (!_counting)
                text.CopyTo(_destination[Position..]);
            Position += text.Length;
        }

        /// <summary>
        /// Source text with each tab written as a space, so that the carets under it count one column for it, and every other control
        /// character as one visible character (<see cref="ControlText"/>).
        /// </summary>
        public void Text(scoped ReadOnlySpan<char> text) {
            if (!_counting) {
                Span<char> target = _destination.Slice(Position, text.Length);
                text.CopyTo(target);
                ControlText.Show(target);
            }
            Position += text.Length;
        }

        public void Repeat(char c, int count) {
            if (count <= 0)
                return;
            if (!_counting)
                _destination.Slice(Position, count).Fill(c);
            Position += count;
        }

        public void Number(int value) {
            int digits = Digits(value);
            if (!_counting)
                value.TryFormat(_destination.Slice(Position, digits), out _, default, CultureInfo.InvariantCulture);
            Position += digits;
        }
    }
}
