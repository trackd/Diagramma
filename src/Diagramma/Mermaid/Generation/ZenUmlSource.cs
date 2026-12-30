using System.Collections.Frozen;

namespace Diagramma.Mermaid.Generation;

/// <summary>
/// Writes text for a ZenUML diagram, which reads no entity codes. Names and labels stand in quotes, where a backslash takes the meaning
/// from what follows it. What the drawing would still read, such as a tag, is parted by a character without width.
/// </summary>
internal static class ZenUmlSource {
    private const char Joint = '\u200B';
    private static readonly FrozenSet<string> s_words = FrozenSet.ToFrozenSet([
        "true", "false", "null", "nil", "const", "readonly", "static", "await", "as", "if", "else", "while", "for", "forEach", "foreach", "loop", "opt", "par", "try", "catch", "finally",
        "critical", "section", "frame", "ref", "group", "new", "return", "zenuml", "title", "accTitle", "accDescr", "in",
    ], StringComparer.Ordinal);

    /// <summary>A name or a label, in quotes unless it is a plain word.</summary>
    internal static void Name(SourceText output, string text) {
        if (IsWord(text) && !s_words.Contains(text)) {
            output.Write(text);
            return;
        }
        Quoted(output, text);
    }

    /// <summary>What is called: a word, with words in parentheses if there are any, or else anything in quotes. Both look the same in the drawing.</summary>
    internal static void Call(SourceText output, string text) {
        int open = text.IndexOf('(');
        ReadOnlySpan<char> name = open < 0 ? text : text.AsSpan(0, open);
        bool isPlain = IsWord(name) && !s_words.GetAlternateLookup<ReadOnlySpan<char>>().Contains(name)
            && (open < 0 || (text[^1] == ')' && (open == text.Length - 2 || IsWord(text.AsSpan(open + 1, text.Length - open - 2)))));
        if (isPlain)
            output.Write(text);
        else
            Quoted(output, text);
    }

    /// <summary>
    /// A condition or arguments, in parentheses. Text with a quote or parenthesis that has no other half is drawn with quotes around it,
    /// and those in it as single ones.
    /// </summary>
    internal static void Expression(SourceText output, string text) {
        bool isWhole = IsExpression(text);
        output.Write(isWhole ? "(" : "(\"");
        for (int at = 0; at < text.Length; at++) {
            if (NeedsJoint(text, at) || (at > 0 && text[at] is '/' or '*' && text[at - 1] == '/') || (at > 0 && text[at] == '%' && text[at - 1] == '%'))
                output.Write(Joint);
            char value = Visible(text, at);
            output.Write(!isWhole && value == '"' ? '\'' : value);
        }
        if (!isWhole && text[^1] == '\\')
            output.Write(Joint);
        output.Write(isWhole ? ")" : "\")");
    }

    /// <summary>Text to the end of the line.</summary>
    internal static void Line(SourceText output, ReadOnlySpan<char> text) {
        for (int at = 0; at < text.Length; at++) {
            if (NeedsJoint(text, at))
                output.Write(Joint);
            output.Write(Visible(text, at));
        }
    }

    internal static void Quoted(SourceText output, string text) {
        output.Write('"');
        for (int at = 0; at < text.Length; at++) {
            char value = text[at];
            if (NeedsJoint(text, at))
                output.Write(Joint);
            if (value is '"' or '\\')
                output.Write('\\');
            if (value == '\n' || (value == '\r' && (at + 1 == text.Length || text[at + 1] != '\n')))
                output.Write("\\n");
            else if (value != '\r')
                output.Write(Visible(text, at));
        }
        output.Write('"');
    }

    /// <summary>Whether this character and the one before it would begin a tag, an entity, a line break or a directive in the drawing.</summary>
    private static bool NeedsJoint(ReadOnlySpan<char> text, int at) {
        if (at == 0)
            return false;
        char value = text[at];
        return text[at - 1] switch {
            '<' => char.IsAsciiLetter(value) || value is '/' or '!' or '?',
            '&' => char.IsAsciiLetter(value) || value == '#',
            '#' => char.IsAsciiLetterOrDigit(value),
            '\\' => value is 'n' or 'r' or 't',
            '%' => value == '{',
            '[' => char.IsAsciiLetterOrDigit(value) || value is ':' or ' ', // [x] is a sign, and so are some hundred words
            // Mermaid takes the last ; from a line that looks like a style with a colour.
            's' or 'c' => (text[(at - 1)..].StartsWith("style", StringComparison.Ordinal) || text[(at - 1)..].StartsWith("classDef", StringComparison.Ordinal)) && text[at..].Contains('#'),
            _ => false,
        };
    }

    private static char Visible(ReadOnlySpan<char> text, int at) {
        char value = text[at];
        if (char.IsControl(value) || value is '\u2028' or '\u2029')
            return ' ';
        bool isWhole = !char.IsSurrogate(value) || (char.IsHighSurrogate(value) ? at + 1 < text.Length && char.IsLowSurrogate(text[at + 1]) : at > 0 && char.IsHighSurrogate(text[at - 1]));
        return isWhole && value is not ('\uFFFE' or '\uFFFF') ? value : '\uFFFD';
    }

    private static bool IsWord(ReadOnlySpan<char> text) {
        if (text.IsEmpty || char.IsAsciiDigit(text[0]))
            return false;
        foreach (char value in text) {
            if (!char.IsAsciiLetterOrDigit(value) && value != '_')
                return false;
        }
        return true;
    }

    private static bool IsExpression(string text) {
        int depth = 0;
        bool isQuoted = false;
        foreach (char value in text) {
            if (value == '"')
                isQuoted = !isQuoted;
            else if (value == '\\')
                return false;
            else if (!isQuoted)
                depth += value switch { '(' => 1, ')' => -1, _ => 0 };
            if (depth < 0)
                return false;
        }
        return depth == 0 && !isQuoted;
    }

    /// <summary>In a block, a <c>}</c> without its <c>{</c> would end the text and the block it stands in.</summary>
    internal static void CheckBraces(ReadOnlySpan<char> text) {
        int depth = 0;
        foreach (char value in text) {
            depth += value switch { '{' => 1, '}' => -1, _ => 0 };
            if (depth < 0)
                throw new ArgumentException("In a block, Mermaid ends a message at a } without its {. Leave it out, or add the message outside the block.", nameof(text));
        }
    }
}
