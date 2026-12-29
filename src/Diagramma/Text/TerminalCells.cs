namespace Diagramma.Text;

/// <summary>Cell measurement shared by presentation backends; clusters are never split.</summary>
internal static class TerminalCells {
    private static readonly SearchValues<char> PrintableAscii = CreatePrintableAscii();

    private static SearchValues<char> CreatePrintableAscii() {
        Span<char> values = stackalloc char[95];
        for (int index = 0; index < values.Length; index++)
            values[index] = (char)(' ' + index);
        return SearchValues.Create(values);
    }

    internal static int Measure(ReadOnlySpan<char> text) {
        if (Ascii.IsValid(text))
            return text.Length;
        int width = 0;
        while (!text.IsEmpty) {
            if (text.Length > 1 && text[0] is >= ' ' and < '\u007f' && text[1] is >= ' ' and < '\u007f') {
                int ascii = text.IndexOfAnyExcept(PrintableAscii);
                if (ascii < 0)
                    return width + text.Length;
                width += ascii - 1;
                text = text[(ascii - 1)..];
            }
            var cluster = new UnicodeGraphemes.GraphemeState(0);
            ReadCluster(ref cluster, text);
            width += cluster.Width;
            text = text[cluster.Len..];
        }
        return width;
    }

    internal static int Fit(ReadOnlySpan<char> text, int columns) {
        if (Ascii.IsValid(text))
            return Math.Min(text.Length, Math.Max(0, columns));
        int offset = 0;
        while (offset < text.Length) {
            var cluster = new UnicodeGraphemes.GraphemeState(offset);
            ReadCluster(ref cluster, text);
            int width = cluster.Width;
            if (width > columns)
                break;
            columns -= width;
            offset += cluster.Len;
        }
        return offset;
    }

    /// <summary>
    /// The next line of <paramref name="text"/> wrapped to <paramref name="columns"/>: it breaks after the last word that fits, and
    /// inside a word only when that word alone is wider than the line, as Mermaid 13 wraps labels. Returns the line's length
    /// without the spaces at the break, and in <paramref name="consumed"/> how far the next line starts; 0 when not even one
    /// grapheme fits.
    /// </summary>
    internal static int WrapLength(ReadOnlySpan<char> text, int columns, out int consumed) {
        int fit = Fit(text, columns);
        consumed = fit;
        if (fit == text.Length || fit == 0)
            return fit;
        int end = fit;
        if (text[fit] != ' ') {
            int space = text[..fit].LastIndexOf(' ');
            // A word longer than the whole line is split where the line is full.
            if (space <= 0 || text[..space].TrimEnd(' ').IsEmpty)
                return fit;
            end = space;
        }
        consumed = end;
        while (consumed < text.Length && text[consumed] == ' ')
            consumed++;
        return text[..end].TrimEnd(' ').Length;
    }

    /// <summary>
    /// <see cref="NextClusterLength"/> for a drawing that is written already: a BiDi control stands alone, so one that opens a label is not
    /// taken for a part of the border before it.
    /// </summary>
    internal static int NextCellLength(ReadOnlySpan<char> text) {
        int length = NextClusterLength(text);
        if (length <= 1)
            return length;
        int control = text[..length].IndexOfAny(Layout.BidiText.Controls);
        return control < 0 ? length : Math.Max(1, control);
    }

    internal static int NextClusterLength(ReadOnlySpan<char> text) {
        if (text.IsEmpty)
            return 0;
        if (text[0] is >= ' ' and < '\u007f' && (text.Length == 1 || text[1] is >= ' ' and < '\u007f'))
            return 1;
        var cluster = new UnicodeGraphemes.GraphemeState(0);
        ReadCluster(ref cluster, text);
        return cluster.Len;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void ReadCluster(ref UnicodeGraphemes.GraphemeState cluster, ReadOnlySpan<char> text) {
        int offset = cluster.Beg;
        UnicodeGraphemes.Next(ref cluster, text);
        // The compact terminal tables omit Indic conjunct rule GB9c.
        // Preserve the runtime's segmentation policy for these script blocks.
        char first = text[offset];
        if (first is (>= '\u0900' and <= '\u1cff') or (>= '\ua800' and <= '\uabff')
            or (>= '\ud804' and <= '\ud807')) {
            ReadRuntimeCluster(ref cluster, text, offset);
        }
    }

    private static void ReadRuntimeCluster(ref UnicodeGraphemes.GraphemeState cluster, ReadOnlySpan<char> text, int offset) {
        int length = StringInfo.GetNextTextElementLength(text[offset..]);
        int end = offset + length;
        while (cluster.Beg + cluster.Len < end) {
            int width = cluster.Width;
            UnicodeGraphemes.Next(ref cluster, text[..end]);
            cluster.Width = Math.Min(2, width + cluster.Width);
        }
        cluster.Beg = offset;
        cluster.Len = length;
    }
}
