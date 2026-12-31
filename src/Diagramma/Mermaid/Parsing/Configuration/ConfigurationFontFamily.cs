namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>Literal CSS family lists; names stay spans until the host resolver boundary.</summary>
internal static class ConfigurationFontFamily {
    internal static bool Valid(ReadOnlySpan<char> family) {
        if (family.Length > 512)
            return false;
        char quote = '\0';
        bool item = false;
        foreach (char character in family) {
            if (char.IsControl(character) || character is ';' or '{' or '}' or '(' or ')' or '<' or '>' or '\\' or '`')
                return false;
            if (quote != '\0') {
                if (character == quote)
                    quote = '\0';
            }
            else if (character is '\'' or '"') {
                quote = character;
                item = true;
            }
            else if (character == ',') {
                if (!item)
                    return false;
                item = false;
            }
            else if (!char.IsWhiteSpace(character)) {
                item = true;
            }
        }
        return quote == '\0' && item;
    }

    /// <summary>
    /// The built-in face a CSS family list measures with, as Mermaid 13's table measurer picks one (core/src/text/table.ts):
    /// the first family that has a table, through its aliases. Arimo, Arial, Liberation Sans and Helvetica share the sans
    /// table; Trebuchet MS, Verdana and Recursive have the tables of <c>mermaid/fonts/*.json</c>; Courier New and the
    /// monospace fonts within 1% of its advance measure as monospace. The generic <c>sans-serif</c>, <c>monospace</c> and
    /// <c>ui-monospace</c> count only unquoted. False when no family has a table.
    /// </summary>
    internal static bool TryBuiltin(ReadOnlySpan<char> family, out LabelFontKind kind) {
        int start = 0;
        char quote = '\0';
        for (int at = 0; at <= family.Length; at++) {
            if (at < family.Length) {
                char character = family[at];
                if (quote != '\0') {
                    if (character == quote)
                        quote = '\0';
                    continue;
                }
                if (character is '\'' or '"') {
                    quote = character;
                    continue;
                }
                if (character != ',')
                    continue;
            }
            ReadOnlySpan<char> name = family[start..at].Trim();
            bool quoted = name.Length >= 2 && name[0] is '\'' or '"' && name[^1] == name[0];
            if (quoted)
                name = name[1..^1].Trim();
            if (TryName(name, quoted, out kind))
                return true;
            start = at + 1;
        }
        kind = default;
        return false;
    }

    /// <summary>The built-in face of one family name, unquoted and trimmed; <paramref name="quoted"/> rules out the generic names.</summary>
    internal static bool TryName(ReadOnlySpan<char> name, bool quoted, out LabelFontKind kind) {
        kind = LabelFontKind.Sans;
        if (Is(name, "Arimo") || Is(name, "Arial") || Is(name, "Liberation Sans") || Is(name, "Helvetica") || (!quoted && Is(name, "sans-serif")))
            return true;
        kind = LabelFontKind.Trebuchet;
        if (Is(name, "Trebuchet MS"))
            return true;
        kind = LabelFontKind.Verdana;
        if (Is(name, "Verdana"))
            return true;
        kind = LabelFontKind.Recursive;
        if (Is(name, "Recursive") || Is(name, "Recursive Variable"))
            return true;
        kind = LabelFontKind.Monospace;
        if ((!quoted && (Is(name, "monospace") || Is(name, "ui-monospace"))) || Is(name, "Courier New") || Is(name, "Courier") ||
            Is(name, "Andale Mono") || Is(name, "DejaVu Sans Mono") || Is(name, "Liberation Mono") || Is(name, "Menlo") ||
            Is(name, "Monaco") || Is(name, "PT Mono")) {
            return true;
        }

        kind = default;
        return false;

        static bool Is(ReadOnlySpan<char> name, string family) {
            return name.Equals(family, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// The font a document's family list draws with, or false when the list is not one CSS would read. Mermaid 13 writes
    /// the family it is given (the root's <c>--_ff</c> in every type; core/src/svg/style.ts) and measures it with the first
    /// family in the list that has a table, else its default one (core/src/text/table.ts). A host face that resolves the
    /// list draws it as is; a single built-in name or one of <see cref="LabelFont"/>'s stacks takes that face's stack;
    /// anything else is <see cref="Authored"/>.
    /// </summary>
    internal static bool TryResolve(string family, LabelFont font, ILabelFontResolver? resolver, out LabelFont resolved) {
        resolved = font;
        if (!Valid(family))
            return false;
        if (resolver?.Resolve(family, font.Kind) is { } face) {
            resolved = font with { Face = face, AuthoredFamily = null };
        }
        else if (TrySingle(family, out LabelFontKind kind)) {
            resolved = font with { Face = null, Kind = kind, AuthoredFamily = null };
        }
        else {
            // Only a list with no table is measured by the host's face.
            if (font.Face is null && resolver is not null && !TryBuiltin(family, out _))
                font = font with { Face = resolver.Resolve(LabelFont.KindFamily(font.Kind), font.Kind) };
            resolved = Authored(family, font);
        }
        resolved.Validate();
        return true;
    }

    /// <summary>
    /// A valid family list that neither a host face nor a single built-in name answers: named in the SVG ahead of the stack
    /// that measures it. That is the first built-in table in the list, as Mermaid 13 measures; with none, the host's face or
    /// kind, which Mermaid 13 would measure with Arimo's table.
    /// </summary>
    internal static LabelFont Authored(string family, LabelFont font) {
        string named = family.Trim();
        // A family of the author's takes the place of a redux theme's Recursive, which then measures nothing.
        if (font is { Kind: LabelFontKind.Recursive, Face: null })
            font = font with { Kind = LabelFontKind.Sans };
        if (TryBuiltin(family, out LabelFontKind kind))
            return font with { Face = null, Kind = kind, AuthoredFamily = named + ", " + LabelFont.KindFamily(kind) };
        return font with { AuthoredFamily = named + ", " + (font.Face?.Family ?? LabelFont.KindFamily(font.Kind)) };
    }

    /// <summary>
    /// The built-in face of a family list that is one family name, quoted or not, or one of <see cref="LabelFont"/>'s own
    /// stacks: the stricter rule of the readers that take a single family (sequence, JSON, agentflow).
    /// </summary>
    internal static bool TrySingle(ReadOnlySpan<char> family, out LabelFontKind kind) {
        family = family.Trim();
        // A list this library wrote names its own face.
        if (family.SequenceEqual(LabelFont.SansFamily) || family.SequenceEqual(LabelFont.MonospaceFamily) || family.SequenceEqual(LabelFont.TrebuchetFamily) ||
            family.SequenceEqual(LabelFont.VerdanaFamily) || family.SequenceEqual(LabelFont.RecursiveFamily)) {
            return TryBuiltin(family, out kind);
        }

        bool quoted = family.Length >= 2 && family[0] is '\'' or '"' && family[^1] == family[0];
        if (quoted)
            family = family[1..^1].Trim();
        if (family.Contains(',') || family.ContainsAny('\'', '"')) {
            kind = default;
            return false;
        }
        return TryName(family, quoted, out kind);
    }
}
