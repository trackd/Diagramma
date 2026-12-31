namespace Diagramma.Mermaid.Diagrams.Class;

/// <summary>Unquoted class names concatenate identifier words and a backticked last part; syntax keeps the original span.</summary>
internal static class ClassNames {
    internal struct SpacedName {
        internal int Row;
    }

    internal static bool Literal(MermaidDocument document, SourceSpan name) =>
        name.Start > 0 && document.SourceText[name.Start - 1] == '`';

    /// <summary>
    /// Whether an unquoted name is spelled differently from its id: blanks between its words, which Mermaid drops, or a
    /// <c>`literal`</c> last part (<c>N.`x y`</c> is <c>N.x y</c>), whose backticks are not part of the id.
    /// </summary>
    internal static bool HasSpace(ReadOnlySpan<char> text) {
        foreach (char value in text) {
            if (char.IsWhiteSpace(value) || value == '`')
                return true;
        }

        return false;
    }

    /// <summary>Writes the id of an unquoted name (see <see cref="HasSpace"/>) to <paramref name="destination"/>; returns its length.</summary>
    private static int Join(ReadOnlySpan<char> name, Span<char> destination) {
        int count = 0;
        bool quoted = false;
        foreach (char value in name) {
            if (value == '`')
                quoted = !quoted;
            else if (quoted || !char.IsWhiteSpace(value))
                destination[count++] = value;
        }
        return count;
    }

    internal static bool WithinCellLimit(MermaidDocument document, SourceSpan name) {
        if (Literal(document, name))
            return true;
        int count = 0;
        foreach (char value in document.Text(name)) {
            if (!char.IsWhiteSpace(value) && ++count > MermaidLimits.MaxLabelLength)
                return false;
        }

        return true;
    }

    /// <summary>The row of the class that a name written in the source stands for, in backticks or not; or -1.</summary>
    internal static int Find(MermaidDocument document, SourceSpan name) => Find(document, document.Text(name), Literal(document, name));

    internal static int Find(MermaidDocument document, ReadOnlySpan<char> name, bool literal = false) {
        int direct = document.FindId(name);
        if (direct >= 0) {
            SourceSpan id = document.Table<ClassNodeData>().Items[document.Row(direct).Payload].Id;
            if (Equal(document.Text(id), Literal(document, id), name, literal))
                return direct;
        }
        if (!literal && HasSpace(name) && FindJoined(document, name) is var joined and >= 0)
            return joined;
        foreach (SpacedName entry in document.Table<SpacedName>().Items.Span) {
            SourceSpan id = document.Table<ClassNodeData>().Items[document.Row(entry.Row).Payload].Id;
            if (Equal(document.Text(id), Literal(document, id), name, literal))
                return entry.Row;
        }
        return -1;
    }

    /// <summary>
    /// The row of <paramref name="name"/> with its spaces joined, or -1. Apart from <see cref="Find(MermaidDocument, ReadOnlySpan{char}, bool)"/> so that the scratch on the
    /// stack keeps a stackalloc out of that method's loop, which then stays quick-jitted on a cold start.
    /// </summary>
    private static int FindJoined(MermaidDocument document, ReadOnlySpan<char> name) {
        char[]? rented = null;
        Span<char> compact = name.Length <= 256 ? stackalloc char[name.Length] : (rented = ArrayPool<char>.Shared.Rent(name.Length));
        try {
            return document.FindId(compact[..Join(name, compact)]);
        }
        finally {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented);
        }
    }

    internal static bool Equal(ReadOnlySpan<char> left, bool leftLiteral, ReadOnlySpan<char> right, bool rightLiteral) {
        int a = 0, b = 0;
        bool leftQuoted = leftLiteral, rightQuoted = rightLiteral;
        while (true) {
            Skip(left, leftLiteral, ref a, ref leftQuoted);
            Skip(right, rightLiteral, ref b, ref rightQuoted);
            if (a == left.Length || b == right.Length)
                return a == left.Length && b == right.Length;
            if (left[a++] != right[b++])
                return false;
        }
    }

    /// <summary>Moves past what the id of an unquoted name leaves out: blanks outside its backticks, and the backticks.</summary>
    private static void Skip(ReadOnlySpan<char> name, bool literal, ref int at, ref bool quoted) {
        if (literal)
            return;
        while (at < name.Length) {
            if (name[at] == '`')
                quoted = !quoted;
            else if (quoted || !char.IsWhiteSpace(name[at]))
                return;
            at++;
        }
    }

    internal static string Text(MermaidDocument document, SourceSpan id) => Text(document, id, Literal(document, id));

    internal static string Text(MermaidDocument document, SourceSpan id, bool literal) {
        ReadOnlySpan<char> name = document.Text(id);
        if (literal || !HasSpace(name))
            return name.ToString();
        char[]? rented = null;
        Span<char> joined = name.Length <= 256 ? stackalloc char[name.Length] : (rented = ArrayPool<char>.Shared.Rent(name.Length));
        try {
            return new string(joined[..Join(name, joined)]);
        }
        finally {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented);
        }
    }
}
