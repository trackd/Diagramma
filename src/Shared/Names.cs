namespace Diagramma.Shared;

/// <summary>Names from people and from data: what a mistyped one was meant to be, and how one can be printed.</summary>
internal static class Names {
    internal static string? Nearest(string name, IEnumerable<string> known) {
        string? best = null;
        // Fewer than its letters: any one letter is not a mistyped other one.
        int least = Math.Min(Math.Max(2, name.Length / 3) + 1, name.Length);
        foreach (string candidate in known) {
            int distance = Distance(name, candidate);
            if (distance < least)
                (best, least) = (candidate, distance);
        }
        return best;
    }

    /// <summary>"Unknown thing 'x'. Did you mean 'y'? Known: …".</summary>
    internal static string Unknown(string what, string name, IReadOnlyCollection<string> known) =>
        $"{what} has no '{Clean(name)}'. {(Nearest(name, known) is { } near ? $"Did you mean '{near}'? " : "")}It has: {string.Join(", ", known)}.";

    /// <summary>A text from data as it can stand in a message: on one line, without control characters, and not endless.</summary>
    internal static string Clean(string? text) {
        text ??= "";
        if (text.Length > 200)
            text = string.Concat(text.AsSpan(0, 200), "…");
        return string.Create(text.Length, text, static (span, source) => {
            for (int i = 0; i < span.Length; i++)
                span[i] = char.IsControl(source[i]) || source[i] is '\u2028' or '\u2029' or (>= '\u202a' and <= '\u202e') or (>= '\u2066' and <= '\u2069') ? '?' : source[i];
        });
    }

    private static int Distance(string a, string b) {
        if (a.Length > 100)
            return int.MaxValue;
        int[] row = [.. Enumerable.Range(0, b.Length + 1)];
        for (int i = 1; i <= a.Length; i++) {
            int corner = row[0]++;
            for (int j = 1; j <= b.Length; j++) {
                int cost = corner + (char.ToUpperInvariant(a[i - 1]) == char.ToUpperInvariant(b[j - 1]) ? 0 : 1);
                corner = row[j];
                row[j] = Math.Min(cost, Math.Min(row[j], row[j - 1]) + 1);
            }
        }
        return row[^1];
    }
}
