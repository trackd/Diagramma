namespace Diagramma.Mermaid.Parsing.Tokens;

/// <summary>Which of a few known words a mistyped one was meant to be: for messages and for the corrections of <see cref="FixFinder"/>.</summary>
internal static class NearWords {
    /// <summary>The longest word that is compared.</summary>
    internal const int MaxLength = 32;

    /// <summary>How many letters a word may differ from the one that was meant.</summary>
    internal static int Reach(ReadOnlySpan<char> written) => written.Length <= 4 ? 1 : 2;

    /// <summary>The nearest of the known words, the first of several, or else the one that the text is the start of; null when none is near, or when it is one of them.</summary>
    internal static string? Nearest(ReadOnlySpan<char> written, ReadOnlySpan<string> known) {
        if (written.Length is < 2 or > MaxLength)
            return null;
        string? best = null;
        int least = Reach(written) + 1;
        foreach (string word in known) {
            if (written.SequenceEqual(word))
                return null;
            int distance = Distance(written, word);
            if (distance < least)
                (best, least) = (word, distance);
        }
        for (int i = 0; i < known.Length && best is null; i++) {
            if (IsStart(written, known[i]))
                best = known[i];
        }

        return best;
    }

    /// <summary>Whether a text is the start of a much longer word: <c>sequence</c> for <c>sequenceDiagram</c>.</summary>
    internal static bool IsStart(ReadOnlySpan<char> written, string word) =>
        written.Length >= 4 && word.Length > written.Length + 2 && word.StartsWith(written, StringComparison.OrdinalIgnoreCase);

    /// <summary>How many letters to change, add, leave out or swap with the next, up to 9; a different case counts as nothing.</summary>
    internal static int Distance(ReadOnlySpan<char> written, ReadOnlySpan<char> word) {
        if (Math.Abs(written.Length - word.Length) > 2)
            return 9;
        Span<byte> rows = stackalloc byte[3 * (MaxLength + 3)];
        return Distance(written, word, rows);
    }

    private static int Distance(ReadOnlySpan<char> written, ReadOnlySpan<char> word, Span<byte> rows) {
        const int width = MaxLength + 3;
        Span<byte> older = rows[..width], last = rows.Slice(width, width), row = rows.Slice(2 * width, width);
        for (int j = 0; j <= word.Length; j++)
            last[j] = (byte)j;
        for (int i = 1; i <= written.Length; i++) {
            row[0] = (byte)i;
            for (int j = 1; j <= word.Length; j++) {
                int same = Same(written[i - 1], word[j - 1]) ? 0 : 1, least = Math.Min(Math.Min(last[j], row[j - 1]) + 1, last[j - 1] + same);
                if (i > 1 && j > 1 && Same(written[i - 1], word[j - 2]) && Same(written[i - 2], word[j - 1]))
                    least = Math.Min(least, older[j - 2] + 1);
                row[j] = (byte)least;
            }
            Span<byte> free = older;
            older = last;
            last = row;
            row = free;
        }
        return Math.Min((int)last[word.Length], 9);

        static bool Same(char a, char b) {
            return char.ToLowerInvariant(a) == char.ToLowerInvariant(b);
        }
    }
}
