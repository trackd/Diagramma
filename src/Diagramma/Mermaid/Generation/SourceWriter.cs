using System.Collections.Frozen;
using System.Linq;

namespace Diagramma.Mermaid.Generation;

/// <summary>Where a text stands, for the few rules that differ between the diagram types.</summary>
internal enum TextPlace : byte {
    Flowchart, Markdown, Sequence, Entity, Pie, Class, ClassMember, State, Gantt, XyChart, Link,
    Mindmap, MindmapMarkdown, ColonMarkdown, Timeline, TimelineEvent, Journey, JourneyPerson, Item, TreeView, Treemap, Ishikawa,
    Data, Railroad, Git, Quadrant, Radar, Packet, Venn, Cynefin, Wardley, WardleyLink, UseCase, UseCaseMarkdown,
}

/// <summary>
/// Writes literal text so that neither Mermaid 13's preprocessing, its lexers nor its label reader find syntax in it. Only
/// what one of them would read is written as an entity code, so ordinary text stays readable in the source.
/// </summary>
internal static class SourceWriter {
    /// <summary>What only a member of a class, a bare node of a mindmap or the list of a journey's people reads.</summary>
    private static readonly SearchValues<char> s_memberSyntax = SearchValues.Create("(){}~$*:,"), s_brackets = SearchValues.Create("()[]{}"), s_comma = SearchValues.Create(","), s_apostrophe = SearchValues.Create("'");
    private static readonly SearchValues<char> s_special = SearchValues.Create(Special());

    /// <summary>What is written as another character, or may be.</summary>
    private static readonly SearchValues<char> s_replaced = SearchValues.Create([.. Special().Where(value => value is < ' ' or > '~')]);

    /// <summary>What is never syntax in any place. Most texts hold nothing else, and this set is much faster to search for.</summary>
    private static readonly SearchValues<char> s_plain = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 ,.()/?!='{}");
    private static readonly SearchValues<char> s_jsonPlain = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 ,.()/!?='_-:");
    private static readonly string[] s_ganttWords = [
        "gantt", "section", "title", "call", "href", "dateFormat", "axisFormat", "excludes", "includes", "todayMarker", "tickInterval", "weekday", "weekend", "click", "inclusiveEndDates",
        "topAxis", "accTitle", "accDescr",
    ];
    private static readonly string[] s_timelineWords = ["timeline", "section", "title", "accTitle", "accDescr"], s_journeyWords = ["journey", "section", "title", "accTitle", "accDescr"];
    private static readonly string[] s_mindmapWords = ["mindmap", "accTitle", "accDescr"], s_ishikawaWords = ["ishikawa"];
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
            Text(output, text, !isMarkdown ? place : place == TextPlace.UseCase ? TextPlace.UseCaseMarkdown : TextPlace.Markdown);
        output.Write(isMarkdown ? "`\"" : "\"");
    }

    /// <summary>Text where Mermaid wants more than blanks: without any, one that it does not trim is written.</summary>
    internal static void Required(SourceText output, string text, TextPlace place) {
        if (string.IsNullOrWhiteSpace(text))
            output.Write("#160;");
        else
            Text(output, text, place);
    }

    /// <summary>
    /// What two texts have in common that a diagram cannot tell apart, where a text itself is the name: characters that cannot be
    /// drawn are replaced. Any other text is its own key.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="lineBreak">What a line break is drawn as.</param>
    internal static string Key(string text, char lineBreak = ' ') {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
            return " ";
        if (text.AsSpan().IndexOfAny(s_replaced) < 0)
            return text;
        var written = new StringBuilder(text.Length);
        for (int at = 0; at < text.Length;) {
            at += Drawn(text, at, out Rune value);
            written.Append(value.Value == '\n' ? lineBreak.ToString() : value.ToString());
        }
        return written.ToString();
    }

    /// <summary>The character that is drawn for the one at <paramref name="at"/>: any line break is <c>\n</c>, and what no output can hold is U+FFFD.</summary>
    /// <returns>How many characters of the text it takes.</returns>
    private static int Drawn(ReadOnlySpan<char> text, int at, out Rune value) {
        if (Rune.DecodeFromUtf16(text[at..], out value, out int length) != OperationStatus.Done)
            return length;
        value = value.Value switch {
            '\r' or '\n' or '\u0085' or '\u2028' or '\u2029' => new('\n'),
            '\t' => new(' '),
            '\uFFFE' or '\uFFFF' => Rune.ReplacementChar,
            _ => Rune.IsControl(value) ? Rune.ReplacementChar : value,
        };
        return text[at] == '\r' && at + 1 < text.Length && text[at + 1] == '\n' ? 2 : length;
    }

    /// <summary>
    /// A name in a Sankey diagram's list, in quotes where it needs them. Mermaid allows only ASCII there and no entity codes, but it
    /// reads HTML's character references, also without their <c>;</c>, which would make a code of them.
    /// </summary>
    internal static void Field(SourceText output, string text) {
        if (IsBareField(text)) {
            output.Write(text);
            return;
        }
        output.Write('"');
        if (string.IsNullOrWhiteSpace(text))
            output.Write("&#160");
        bool afterReference = false;
        for (int at = string.IsNullOrWhiteSpace(text) ? text.Length : 0; at < text.Length;) {
            int length = Drawn(text, at, out Rune value);
            bool isEnd = at == 0 || at + length == text.Length;
            at += length;
            afterReference = !value.IsAscii || value.Value is '\n' or '"' or '&' or ';' or '<' or '\\' || (value.Value == ' ' && isEnd) || (value.Value == '%' && (Has(text, at - length - 1, '%') || Has(text, at, '%'))) || (afterReference && Rune.IsDigit(value));
            if (afterReference) {
                output.Write("&#");
                output.Write(value.Value);
            }
            else {
                output.Write((char)value.Value);
            }
        }
        output.Write('"');

        static bool Has(string text, int at, char value) {
            return (uint)at < (uint)text.Length && text[at] == value;
        }
    }

    private static bool IsBareField(string text) {
        if (text.Length == 0 || !char.IsAsciiLetterOrDigit(text[0]) || text[^1] == ' ' || text.StartsWith("sankey", StringComparison.OrdinalIgnoreCase))
            return false;
        foreach (char value in text) {
            if (!char.IsAsciiLetterOrDigit(value) && value is not (' ' or '_' or '-'))
                return false;
        }
        return true;
    }

    /// <summary>Throws unless a place of something is a share of the way, 0 to 1.</summary>
    internal static void CheckShare(double value, string name, [CallerArgumentExpression(nameof(value))] string? parameter = null) {
        if (value is not (>= 0 and <= 1))
            throw new ArgumentOutOfRangeException(parameter, value, $"The place of '{ControlText.Visible(name)}' must be from 0 to 1.");
    }

    /// <summary>A label without quotes, or a markdown string.</summary>
    internal static void Label(SourceText output, MermaidLabel label, TextPlace place) {
        if (!label.IsMarkdown) {
            Required(output, label.Text!, place);
            return;
        }
        output.Write("\"`");
        Text(output, label.Text, TextPlace.ColonMarkdown);
        output.Write("`\"");
    }

    /// <summary>JSON that was checked. What Mermaid's preprocessing would read can only stand in its strings, which have codes of their own.</summary>
    internal static void Json(SourceText output, ReadOnlySpan<char> json) {
        int start = 0;
        for (int at = 0; at < json.Length; at++) {
            string? written = json[at] switch {
                '%' => "\\u0025",
                '#' => "\\u0023",
                '<' => "\\u003c",
                '\uFB02' => "\\ufb02",
                '\u00B6' => "\\u00b6",
                '\u2028' => "\\u2028",
                '\u2029' => "\\u2029",
                _ => null,
            };
            // An escape such as \% is no JSON, so a backslash before one of these is itself escaped.
            if (written is null)
                continue;
            output.Write(json[start..at]);
            output.Write(written);
            start = at + 1;
        }
        output.Write(json[start..]);
    }

    /// <summary>Checks a name that Mermaid writes as an identifier and draws as it is, so that no other can stand for it.</summary>
    /// <param name="name">The whole name, for the message.</param>
    /// <param name="part">The part to check.</param>
    /// <param name="hyphens">Whether it can have a <c>-</c>.</param>
    /// <param name="words">The words that the type reads as syntax.</param>
    internal static void CheckIdentifier(string name, ReadOnlySpan<char> part, bool hyphens, FrozenSet<string> words) {
        bool isGood = !part.IsEmpty && (char.IsAsciiLetter(part[0]) || part[0] == '_');
        foreach (char value in part)
            isGood &= char.IsAsciiLetterOrDigit(value) || value == '_' || (hyphens && value == '-');
        if (!isGood)
            throw new ArgumentException($"Mermaid cannot draw the name '{ControlText.Visible(name)}'. It needs ASCII letters, digits{(hyphens ? ", _ and -" : " and _")}, and a letter first.", nameof(name));
        if (words.GetAlternateLookup<ReadOnlySpan<char>>().Contains(part))
            throw new ArgumentException($"'{ControlText.Visible(name)}' cannot be a name: '{part}' is a word of Mermaid's syntax here. Write it with a capital letter, for example.", nameof(name));
    }

    internal static void Text(SourceText output, ReadOnlySpan<char> text, TextPlace place) {
        const int ShortestDirection = 12;
        bool blankEnds = text.Length > 0 && (text[0] == ' ' || text[^1] == ' ');
        SearchValues<char>? syntax = place switch {
            TextPlace.ClassMember => s_memberSyntax,
            TextPlace.Mindmap or TextPlace.MindmapMarkdown => s_brackets,
            TextPlace.JourneyPerson => s_comma,
            TextPlace.WardleyLink => s_apostrophe,
            _ => null,
        };
        string[]? words = place switch {
            TextPlace.Gantt => s_ganttWords,
            TextPlace.Timeline => s_timelineWords,
            TextPlace.Journey => s_journeyWords,
            TextPlace.Mindmap or TextPlace.MindmapMarkdown => s_mindmapWords,
            TextPlace.Ishikawa => s_ishikawaWords,
            _ => null,
        };
        bool markdown = IsMarkdown(place), twice = place is TextPlace.UseCase or TextPlace.UseCaseMarkdown;
        if (!blankEnds && syntax is null && words is null && place != TextPlace.TreeView && text.Length < ShortestDirection && text.IndexOfAnyExcept(s_plain) < 0) {
            output.Write(text);
            return;
        }
        // `direction LR` anywhere on a flowchart or entity line makes Mermaid read the whole line as a direction.
        bool direction = place is TextPlace.Flowchart or TextPlace.Markdown or TextPlace.Entity or TextPlace.Class or TextPlace.ClassMember or TextPlace.State or TextPlace.Link && text.Contains("direction", StringComparison.OrdinalIgnoreCase);
        // Many types draw `- item` as a list, and a member that starts so would have a visibility.
        bool list = !IsMarkdown(place) && place is not (TextPlace.Flowchart or TextPlace.Sequence or TextPlace.Pie or TextPlace.Class or TextPlace.Gantt or TextPlace.XyChart or TextPlace.Link or TextPlace.Data or TextPlace.Railroad or TextPlace.Git) && text.ContainsAny('-', '+');
        // A line that starts with a word or a mark of the type is that statement.
        if (words is not null && !blankEnds && text.Length > 0 && (StartsWithWord(text, words) || (place != TextPlace.Gantt && text[0] is '%' or ':' or '-'))) {
            output.Write('#');
            output.Write((int)text[0]);
            output.Write(';');
            text = text[1..];
        }
        if (!direction && !blankEnds && !list && !text.ContainsAny(s_special) && !(syntax is not null && text.ContainsAny(syntax)) && !(place == TextPlace.TreeView && text.EndsWith('/'))) {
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
            if (list && value is '-' or '+' && IsLineStart(text, at)) {
                output.Write(text[start..at]);
                Code(output, value == '-' ? "#45;" : "#43;", twice);
                start = at + 1;
                continue;
            }
            // The slash at the end of a name makes a folder of a file.
            if (syntax?.Contains(value) == true || (value == '/' && place == TextPlace.TreeView && at == text.Length - 1)) {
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
                '*' => markdown || (place == TextPlace.Class && at > 0 && text.IndexOf('*') == text.Length - 1) ? null : "#42;",
                // Neither does `_field` start one as long as nothing ends it.
                '_' => markdown || (char.IsLetterOrDigit(next) && (previous is '\0' or ' ' || char.IsLetterOrDigit(previous))) ? null : "#95;",
                ']' => !markdown && next == '(' ? "#93;" : null,
                '@' => next == '{' || place == TextPlace.Link ? "#64;" : null, // a link's label ends at the first @
                '~' => place == TextPlace.Entity ? "#126;" : null, // an entity diagram draws `List~T~` as a generic
                ':' => IsColonSyntax(text, at, place) ? "#58;" : null,
                // The marker pairs that stand for entity codes while Mermaid lexes.
                '\uFB02' => next == '\u00B0' ? "#64258;" : null,
                '\u00B6' => next == '\u00DF' ? "#182;" : null,
                // A grammar's text has no lines of its own: a line break in it is a character that the rule reads.
                '\n' when place == TextPlace.Railroad => "#92;n",
                '\r' when place == TextPlace.Railroad => "#92;r",
                '\t' when place == TextPlace.Railroad => "#92;t",
                '\r' when next == '\n' => "",
                '\n' or '\r' or '\u0085' or '\u2028' or '\u2029' => place == TextPlace.Git ? " " : "<br/>", // a git graph draws the tag
                '\t' => " ",
                _ when char.IsHighSurrogate(value) && char.IsLowSurrogate(next) => null,
                _ when char.IsLowSurrogate(value) && char.IsHighSurrogate(previous) => null,
                // A control character or half a surrogate pair, which no output format can hold.
                _ => "\uFFFD",
            };
            if (written is null)
                continue;
            output.Write(text[start..at]);
            Code(output, written, twice && value is not ('"' or '#' or ';' or '%'));
            start = at + 1;
        }
        output.Write(text[start..]);
    }

    /// <summary>
    /// An entity code. A use case diagram reads the codes before it reads tags and breaks in a label, so there one of these is
    /// written as the code of a character reference: <c>&lt;</c> as <c>#amp;lt#59;</c>.
    /// </summary>
    private static void Code(SourceText output, string code, bool twice) {
        if (!twice || code[0] != '#') {
            output.Write(code);
            return;
        }
        output.Write(char.IsAsciiDigit(code[1]) ? "#amp;#35;" : "#amp;");
        output.Write(code.AsSpan(1, code.Length - 2));
        output.Write("#59;");
    }

    private static bool IsMarkdown(TextPlace place) => place is TextPlace.Markdown or TextPlace.MindmapMarkdown or TextPlace.ColonMarkdown or TextPlace.UseCaseMarkdown;

    private static bool StartsWithWord(ReadOnlySpan<char> text, string[] words) {
        foreach (string word in words) {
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
        if (place is TextPlace.Gantt or TextPlace.Class or TextPlace.State or TextPlace.Timeline or TextPlace.Journey or TextPlace.JourneyPerson or TextPlace.ColonMarkdown
            || (place == TextPlace.TimelineEvent && (rest.IsEmpty || char.IsWhiteSpace(rest[0]))) || rest.StartsWith("fa") || (place is TextPlace.Sequence or TextPlace.Link && text[..at].EndsWith("wrap", StringComparison.OrdinalIgnoreCase))) {
            return true;
        }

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
            else if (value == '\t') {
                output.Write(' ');
            }
            else if (value is < ' ' or '\uFFFE' or '\uFFFF' || char.IsControl(value) || char.IsSurrogate(value)) {
                output.Write('\uFFFD');
            }
            else if (value is '-' or '+' ? IsLineStart(title, at) : value is ':' ? next == 'f' : s_special.Contains(value)) {
                output.Write("&#");
                output.Write((int)value);
                output.Write(';');
            }
            else {
                output.Write(value);
            }
        }
        output.Write("\"\n");
    }

    /// <summary>A text inside <c>@{…}</c>, in quotes as JSON and YAML have them. What Mermaid's lexer or preprocessing could read is written as <c>\uXXXX</c>.</summary>
    internal static void JsonString(SourceText output, ReadOnlySpan<char> text) {
        output.Write('"');
        Span<char> digits = stackalloc char[4];
        while (text.IndexOfAnyExcept(s_jsonPlain) is >= 0 and int at) {
            output.Write(text[..at]);
            output.Write("\\u");
            _ = ((int)text[at]).TryFormat(digits, out _, "x4", CultureInfo.InvariantCulture);
            output.Write(digits);
            text = text[(at + 1)..];
        }
        output.Write(text);
        output.Write('"');
    }

    /// <summary>A number without an exponent, which Mermaid does not read. The shortest form has one only for very large and small numbers.</summary>
    internal static void Number(SourceText output, double value) {
        Span<char> number = stackalloc char[400];
        value += 0.0; // no sign on a zero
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
