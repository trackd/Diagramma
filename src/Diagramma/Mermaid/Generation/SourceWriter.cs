using System.Buffers;
using Diagramma.Text;

namespace Diagramma.Mermaid;

/// <summary>Where a text stands, for the few rules that differ between the diagram types.</summary>
internal enum TextPlace : byte { Flowchart, Markdown, Sequence, Entity, Pie, Class, ClassMember, State, Gantt, XyChart, Link }

/// <summary>
/// Writes literal text so that neither Mermaid 13's preprocessing, its lexers nor its label reader find syntax in it. Only
/// what one of them would read is written as an entity code, so ordinary text stays readable in the source.
/// </summary>
internal static class SourceWriter {
    /// <summary>What a member of a class would read besides.</summary>
    private static readonly SearchValues<char> s_memberSyntax = SearchValues.Create("(){}~$*:,");
    private static readonly SearchValues<char> s_special = SearchValues.Create(Special());

    /// <summary>What is never syntax in any place. Most texts hold nothing else, and this set is much faster to search for.</summary>
    private static readonly SearchValues<char> s_plain = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 ,.()/?!='{}");
    private static readonly string[] s_ganttWords = [
        "gantt", "section", "title", "call", "href", "dateFormat", "axisFormat", "excludes", "includes", "todayMarker", "tickInterval", "weekday", "weekend", "click", "inclusiveEndDates",
        "topAxis", "accTitle", "accDescr",
    ];
    private static readonly SearchValues<char> s_blanks = SearchValues.Create(" \t\r\n");

    private static string Special() {
        var set = new StringBuilder("\"<>&#%`*_];\\:@$~\u00B6\uFB02\u2028\u2029\uFFFE\uFFFF");
        for (char value = '\0'; value < ' '; value++)
            set.Append(value);
        for (char value = '\u007F'; value < '\u00A0'; value++)
            set.Append(value);
        for (char value = '\uD800'; value < '\uE000'; value++)
            set.Append(value);
        return set.ToString();
    }

    internal static void Raw(SourceText output, string source) {
        output.Write(source);
        if (source.Length > 0 && source[^1] != '\n')
            output.Write('\n');
    }

    /// <summary>The label between quotes, as a markdown string when it is one. Mermaid has no empty label, so one is written as a blank.</summary>
    internal static void Quoted(SourceText output, string text, bool isMarkdown, TextPlace place) {
        output.Write(isMarkdown ? "\"`" : "\"");
        if (text.Length == 0)
            output.Write(' ');
        else
            Text(output, text, isMarkdown ? TextPlace.Markdown : place);
        output.Write(isMarkdown ? "`\"" : "\"");
    }

    internal static void Text(SourceText output, ReadOnlySpan<char> text, TextPlace place) {
        const int ShortestDirection = 12;
        bool blankEnds = text.Length > 0 && (text[0] == ' ' || text[^1] == ' ');
        if (!blankEnds && place is not (TextPlace.ClassMember or TextPlace.Gantt) && text.Length < ShortestDirection && text.IndexOfAnyExcept(s_plain) < 0) {
            output.Write(text);
            return;
        }
        // `direction LR` anywhere on a flowchart or entity line makes Mermaid read the whole line as a direction.
        bool direction = place is not (TextPlace.Sequence or TextPlace.Pie or TextPlace.Gantt or TextPlace.XyChart) && text.Contains("direction", StringComparison.OrdinalIgnoreCase);
        // An entity or state diagram draws `- item` as a list, and a member that starts so would have a visibility.
        bool member = place == TextPlace.ClassMember;
        bool list = (member || place is TextPlace.Entity or TextPlace.State) && text.ContainsAny('-', '+');
        // A line of a Gantt chart that starts with the name of a setting is that setting.
        if (place == TextPlace.Gantt && !blankEnds && IsGanttWord(text)) {
            output.Write('#');
            output.Write((int)text[0]);
            output.Write(';');
            text = text[1..];
        }
        if (!direction && !blankEnds && !list && !text.ContainsAny(s_special) && !(member && text.ContainsAny(s_memberSyntax))) {
            output.Write(text);
            return;
        }
        int start = 0;
        for (int at = 0; at < text.Length; at++) {
            char value = text[at];
            if (direction && char.IsWhiteSpace(value) && IsDirection(text, at)) {
                output.Write(text[start..at]);
                output.Write('#');
                output.Write((int)value);
                output.Write(';');
                start = at + 1;
                continue;
            }
            if (list && value is ('-' or '+') && IsLineStart(text, at)) {
                output.Write(text[start..at]);
                output.Write(value == '-' ? "#45;" : "#43;");
                start = at + 1;
                continue;
            }
            if (member && s_memberSyntax.Contains(value)) {
                output.Write(text[start..at]);
                output.Write('#');
                output.Write((int)value);
                output.Write(';');
                start = at + 1;
                continue;
            }
            if (value == ' ' ? at != 0 && at != text.Length - 1 : !s_special.Contains(value))
                continue;
            char next = at + 1 < text.Length ? text[at + 1] : '\0';
            char previous = at > 0 ? text[at - 1] : '\0';
            string? written = value switch {
                ' ' => "#32;",
                '"' => "#quot;",
                '<' => "#lt;",
                '>' => "#gt;",
                '&' => "#amp;",
                '#' => "#35;",
                ';' => "#59;",
                '`' => "#96;",
                '\\' => "#92;",
                '%' => place == TextPlace.Entity || next == '%' || previous == '%' ? "#37;" : null,
                '$' => next == '$' || previous == '$' ? "#36;" : null,
                // Markdown's marks, which some Mermaid versions read in every label; `snake_case` is no emphasis.
                '*' => place == TextPlace.Markdown || (place == TextPlace.Class && at > 0 && text.IndexOf('*') == text.Length - 1) ? null : "#42;",
                // Neither does `_field` start one as long as nothing ends it.
                '_' => place == TextPlace.Markdown || (char.IsLetterOrDigit(next) && (previous is '\0' or ' ' || char.IsLetterOrDigit(previous))) ? null : "#95;",
                ']' => place != TextPlace.Markdown && next == '(' ? "#93;" : null,
                '@' => next == '{' || place == TextPlace.Link ? "#64;" : null, // a link's label ends at the first @
                '~' => place == TextPlace.Entity ? "#126;" : null, // an entity diagram draws `List~T~` as a generic
                ':' => IsColonSyntax(text, at, place) ? "#58;" : null,
                // The marker pairs that stand for entity codes while Mermaid lexes.
                '\uFB02' => next == '\u00B0' ? "#64258;" : null,
                '\u00B6' => next == '\u00DF' ? "#182;" : null,
                '\r' when next == '\n' => "",
                '\n' or '\r' or '\u0085' or '\u2028' or '\u2029' => "<br/>",
                '\t' => " ",
                _ when char.IsHighSurrogate(value) && char.IsLowSurrogate(next) => null,
                _ when char.IsLowSurrogate(value) && char.IsHighSurrogate(previous) => null,
                // A control character or half a surrogate pair, which no output format can hold.
                _ => "\uFFFD",
            };
            if (written is null)
                continue;
            output.Write(text[start..at]);
            output.Write(written);
            start = at + 1;
        }
        output.Write(text[start..]);
    }

    private static bool IsGanttWord(ReadOnlySpan<char> text) {
        foreach (string word in s_ganttWords) {
            if (text.StartsWith(word, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool IsLineStart(ReadOnlySpan<char> text, int at) {
        ReadOnlySpan<char> before = text[..at].TrimEnd(" \t");
        return before.IsEmpty || before[^1] is '\n' or '\r' or '\u0085' or '\u2028' or '\u2029';
    }

    /// <summary>Whether the white space at <paramref name="at"/> separates <c>direction</c> from a direction.</summary>
    private static bool IsDirection(ReadOnlySpan<char> text, int at) {
        if (!text[..at].EndsWith("direction", StringComparison.OrdinalIgnoreCase))
            return false;
        ReadOnlySpan<char> rest = text[at..].TrimStart();
        return rest.StartsWith("LR", StringComparison.OrdinalIgnoreCase) || rest.StartsWith("RL", StringComparison.OrdinalIgnoreCase)
            || rest.StartsWith("TB", StringComparison.OrdinalIgnoreCase) || rest.StartsWith("BT", StringComparison.OrdinalIgnoreCase)
            || rest.StartsWith("TD", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A colon is syntax in <c>fa:fa-user</c> and in a sequence text's <c>wrap:</c>. Where an entity code follows it without a
    /// blank, Mermaid drops the code's <c>;</c> if the line also has the word <c>style</c> or <c>classDef</c>.
    /// </summary>
    private static bool IsColonSyntax(ReadOnlySpan<char> text, int at, TextPlace place) {
        ReadOnlySpan<char> rest = text[(at + 1)..];
        if (place is TextPlace.Gantt or TextPlace.Class or TextPlace.State || rest.StartsWith("fa") || (place is TextPlace.Sequence or TextPlace.Link && text[..at].EndsWith("wrap", StringComparison.OrdinalIgnoreCase)))
            return true;
        const int Scanned = 64; // a longer word counts as holding a code, which keeps this linear
        int blank = rest[..Math.Min(rest.Length, Scanned)].IndexOfAny(s_blanks);
        if (blank < 0)
            return rest.Length > Scanned || rest.ContainsAny(s_special);
        // A blank at the end of the text is written as a code too.
        return blank == rest.Length - 1 || rest[..blank].ContainsAny(s_special);
    }

    /// <summary>
    /// The title as front matter, which every diagram type reads. Mermaid decodes no entity codes there, but it does read HTML, so
    /// what YAML, HTML or markdown would read is written as a character reference.
    /// </summary>
    /// <summary>Writes the title line of the front matter.</summary>
    internal static void FrontMatterTitle(TextBufferWriter output, string title) {
        output.Write("title: \"");
        for (int at = 0; at < title.Length; at++) {
            char value = title[at];
            char next = at + 1 < title.Length ? title[at + 1] : '\0';
            if (value is '\n' or '\r' or '\u0085' or '\u2028' or '\u2029') {
                if (value != '\r' || next != '\n')
                    output.Write("<br/>");
            }
            else if (char.IsHighSurrogate(value) && char.IsLowSurrogate(next)) {
                output.Write(value);
                output.Write(next);
                at++;
            }
            else if (value == '\t')
                output.Write(' ');
            else if (value is < ' ' or '\uFFFE' or '\uFFFF' || char.IsControl(value) || char.IsSurrogate(value))
                output.Write('\uFFFD');
            else if (value is '-' or '+' ? IsLineStart(title, at) : value is ':' ? next == 'f' : s_special.Contains(value)) {
                output.Write("&#");
                output.Write((int)value);
                output.Write(';');
            }
            else
                output.Write(value);
        }
        output.Write("\"\n");
    }

    /// <summary>A number without an exponent, which Mermaid does not read. The shortest form has one only for very large and small numbers.</summary>
    internal static void Number(SourceText output, double value) {
        Span<char> number = stackalloc char[400];
        _ = value.TryFormat(number, out int written, "R", CultureInfo.InvariantCulture);
        if (number[..written].Contains('E'))
            _ = value.TryFormat(number, out written, "0.####################", CultureInfo.InvariantCulture);
        output.Write(number[..written]);
    }

    internal static string DirectionName(DiagramDirection direction) => direction switch {
        DiagramDirection.TopToBottom => "TB",
        DiagramDirection.LeftToRight => "LR",
        DiagramDirection.RightToLeft => "RL",
        DiagramDirection.BottomToTop => "BT",
        _ => throw new ArgumentOutOfRangeException(nameof(direction)),
    };
}
