namespace Diagramma.Mermaid.Parsing.Labels;

/// <summary>Visible text and measured runs for the portable Markdown/HTML label subset.</summary>
internal readonly record struct MermaidLabelText(string Text, List<PixelTextLine>? Runs) {
    /// <summary>What ends the text before a configuration key.</summary>
    private static readonly SearchValues<char> s_beforeKey = SearchValues.Create(" \t\r\n{,\"'");
    /// <summary>What Mermaid's label reader reads otherwise than <c>SyntaxReader.Decode</c>.</summary>
    private static readonly SearchValues<char> s_readsOtherwise = SearchValues.Create("\"`<");

    internal static bool NeedsMarkup(ReadOnlySpan<char> text, bool markdown) {
        if (text.IndexOfAny('<', '&', '\t') >= 0
            || HasMath(text)
            || (markdown && (text.IndexOfAny("*_`\\") >= 0 || text.Contains("- ", StringComparison.Ordinal) || text.Contains("](", StringComparison.Ordinal)))) {
            return true;
        }

        int at = 0;
        while (at < text.Length) {
            int next = text[at..].IndexOf('#');
            if (next < 0)
                break;
            at += next;
            if (MermaidText.HashEntityLength(text[at..]) > 0)
                return true;
            at++;
        }
        return false;
    }

    /// <summary>What a name has that is written as a label, not as a file name: blanks, other marks, tags, references and escapes.</summary>
    private static readonly SearchValues<char> s_notInFileName = SearchValues.Create(" \t\r\n\u00a0*`<>&#\\\"[]$");

    /// <summary>
    /// Whether <paramref name="name"/> is one word whose only marks are underscores: `__init__` keeps them under
    /// <c>markdownAlwaysOn</c> where it is a name and no label, for without them it is another name.
    /// </summary>
    internal static bool IsUnderscoredName(ReadOnlySpan<char> name) => name.Contains('_') && !name.Trim().ContainsAny(s_notInFileName);

    /// <summary>
    /// Mermaid 13's one rule for what is markdown (core text/label-source.ts <c>labelSource</c>, D798): trims <paramref name="text"/>
    /// and takes the wrapper off a markdown string, <c>"`…`"</c> without a backtick inside, for which it returns true. Bare backticks
    /// are text, unless the label is <paramref name="quoted"/>: its quotes stand around <paramref name="text"/>, not in it. Quotes
    /// around other text go only when <paramref name="unquote"/> says that they belong to the syntax.
    /// </summary>
    internal static bool TakeMarkdownString(ref ReadOnlySpan<char> text, bool unquote, bool quoted = false) {
        text = text.Trim();
        ReadOnlySpan<char> inner = text;
        if (text is ['"', .. var within, '"']) {
            inner = within;
            quoted = true;
            if (unquote)
                text = within;
        }
        if (!quoted || inner is not ['`', .. var marked, '`'] || marked.Contains('`'))
            return false;
        text = marked;
        return true;
    }

    /// <summary>
    /// Whether a double quote stands right before <paramref name="span"/>, or with <paramref name="single"/> a single one: a string whose
    /// token is given without its quotes. A pie and a tree view read markdown strings in both (shared/src/parser/common-values.ts).
    /// </summary>
    internal static bool IsQuoted(MermaidDocument document, SourceSpan span, bool single = false) =>
        span.Start > 0 && document.Text(new SourceSpan(span.Start - 1, 1)) is ['"' or '\''] quote && (single || quote[0] == '"');

    /// <summary>
    /// The label at <paramref name="span"/>: quotes and a markdown string's backticks taken off, and the directives (and the comment lines
    /// after a line break) cut, as Mermaid 13's v12 source view cuts them from the whole text before any lexer reads it (core
    /// parser-kit/source-view.ts).
    /// </summary>
    internal static MermaidLabelText Read(MermaidDocument document, SourceSpan span, bool markdown, bool warn = true) {
        WorkWatch.Check();
        ReadOnlySpan<char> text = LineFeeds(MermaidText.WithoutComments(document.Text(span)).Trim(), dropBlankLines: true);
        if (TakeMarkdownString(ref text, unquote: true, IsQuoted(document, span)))
            markdown = true;
        if (warn)
            LabelWarnings.Check(document, span, text, markdown);
        return NeedsMarkup(text, markdown) ? ReadDecoded(document, span, text.ToString(), markdown)
            : new(SyntaxReader.Decode(text, unquote: false, markdown: false), null);
    }

    /// <summary>
    /// The <c>markdownAlwaysOn</c> setting of a type the settings' reader has no key for: the last one in the source's
    /// configuration under <paramref name="section"/>, else the last one at the top level, else <paramref name="byDefault"/>.
    /// </summary>
    internal static bool MarkdownAlwaysOn(MermaidDocument document, ReadOnlySpan<char> section, bool byDefault) {
        if (!ThemeReader.HasConfiguration(document))
            return byDefault;
        bool? own = null, root = null;
        ReadMarkdownSettings(document, section, ref own, ref root);
        return own ?? root ?? byDefault;
    }

    private static void ReadMarkdownSettings(MermaidDocument document, ReadOnlySpan<char> section, ref bool? own, ref bool? root) {
        if (document.Host is { } host)
            ReadMarkdownSettings(host, section, ref own, ref root);
        bool? inherited = root;
        if (document.TryGetFrontMatter(out FrontMatter matter))
            ReadMarkdownSetting(matter.Config, section, ref own, ref root);
        foreach (Directive directive in document.Descendants<Directive>()) {
            if (directive.Kind == DirectiveKind.Init && directive.IsApplied)
                ReadMarkdownSetting(directive.Arguments, section, ref own, ref root);
        }
        // An embedded diagram sets only diagram sections.
        if (document.Host is not null)
            root = inherited;
    }

    private static void ReadMarkdownSetting(ReadOnlySpan<char> configuration, ReadOnlySpan<char> section, ref bool? own, ref bool? root) {
        const string Key = "markdownAlwaysOn";
        for (int from = 0; configuration[from..].IndexOf(Key) is var next and >= 0;) {
            int at = from + next;
            from = at + Key.Length;
            if (configuration[from..].TrimStart("\"' \t") is not [':', .. var value])
                continue;
            value = value.TrimStart();
            bool on = value.StartsWith("true");
            if (!on && !value.StartsWith("false"))
                continue;
            ReadOnlySpan<char> before = configuration[..at].TrimEnd("\"'");
            int line = before.LastIndexOfAny('\r', '\n') + 1;
            ReadOnlySpan<char> parent;
            if (OpenBrace(before) is var brace and >= 0)
                parent = KeyBefore(before[..brace]);
            else if (before[line..].IsWhiteSpace())
                parent = BlockParent(configuration[..line], before.Length - line);
            else
                continue;
            if (parent.SequenceEqual(section))
                own = on;
            else if (parent.IsEmpty || parent.SequenceEqual("config"))
                root = on;
        }

        // The brace of the mapping the text ends in, or -1 in a YAML block mapping.
        static int OpenBrace(ReadOnlySpan<char> text) {
            int closed = 0;
            for (int at = text.Length - 1; at >= 0; at--) {
                if (text[at] == '}')
                    closed++;
                else if (text[at] == '{' && closed-- == 0)
                    return at;
            }
            return -1;
        }

        // The key whose value starts where the text ends.
        static ReadOnlySpan<char> KeyBefore(ReadOnlySpan<char> text) {
            text = text.TrimEnd();
            if (text is not [.. var key, ':'])
                return default;
            key = key.TrimEnd().TrimEnd("\"'");
            return key[(key.LastIndexOfAny(s_beforeKey) + 1)..];
        }

        // The key of the nearest line above that is indented less.
        static ReadOnlySpan<char> BlockParent(ReadOnlySpan<char> text, int indent) {
            while (!text.IsEmpty) {
                text = text.TrimEnd("\r\n");
                int line = text.LastIndexOfAny('\r', '\n') + 1;
                ReadOnlySpan<char> row = text[line..];
                ReadOnlySpan<char> key = row.TrimStart();
                if (!key.IsEmpty && key[0] != '#' && row.Length - key.Length < indent) {
                    int colon = key.IndexOf(':');
                    return colon < 0 ? default : key[..colon].TrimEnd().Trim("\"'");
                }
                text = text[..line];
            }
            return default;
        }
    }

    /// <summary>
    /// A label of a type whose labels are markdown without backticks (<see cref="MarkdownAlwaysOn"/>), after the
    /// <paramref name="prefix"/> drawn on its line. One with math is read as it is written: markdown would take TeX's marks
    /// and escapes (<c>\,</c>) for its own.
    /// </summary>
    internal static MermaidLabelText ReadMarkdown(MermaidDocument document, SourceSpan span, string prefix = "") {
        ReadOnlySpan<char> written = MermaidText.WithoutComments(document.Text(span)).Trim(), text = SyntaxReader.Unquote(written);
        if (!TakeMarkdownString(ref text, unquote: false, quoted: text.Length != written.Length || IsQuoted(document, span)) && HasMath(text)) {
            MermaidLabelText plain = Read(document, span, false);
            return prefix.Length == 0 ? plain : new(prefix + plain.Text, null);
        }
        LabelWarnings.Check(document, span, text, true);
        string source = string.Concat(prefix, text);
        return NeedsMarkup(source, true) ? ReadDecoded(document, span, source, true)
            : new(prefix + SyntaxReader.Decode(text, unquote: false), null);
    }

    /// <summary>
    /// A label's written lines: CRLF and a lone CR as LF and, with <paramref name="dropBlankLines"/>, no blank line between two
    /// others, as Mermaid 13's label reader reads them (core text/label-source.ts <c>RE_BLANK_LINES</c>). A label without either
    /// is given back as it is.
    /// </summary>
    internal static ReadOnlySpan<char> LineFeeds(ReadOnlySpan<char> text, bool dropBlankLines) {
        int first = text.IndexOfAny('\r', '\n');
        if (first < 0 || (text[first..].IndexOf('\r') < 0 && !(dropBlankLines && text[(first + 1)..].Contains('\n'))))
            return text;
        var builder = TextBufferWriter.Rent();
        try {
            builder.Write(text[..first]);
            for (int at = first; at < text.Length;) {
                // `at` is on a line break; the blank lines after it end with the last break before the next text.
                int next = Break(text, at);
                for (int end = next; dropBlankLines && end < text.Length; end++) {
                    if (text[end] is '\r' or '\n')
                        end = (next = Break(text, end)) - 1;
                    else if (!JavaScriptWhitespace.IsSpace(text[end]))
                        break;
                }
                builder.Write("\n");
                int line = text[next..].IndexOfAny('\r', '\n') is var offset and >= 0 ? next + offset : text.Length;
                builder.Write(text[next..line]);
                at = line;
            }
            return builder.ToString();
        }
        finally {
            TextBufferWriter.Return(builder);
        }

        static int Break(ReadOnlySpan<char> text, int at) {
            return text[at] == '\r' && at + 1 < text.Length && text[at + 1] == '\n' ? at + 2 : at + 1;
        }
    }

    /// <summary>
    /// The label <paramref name="text"/> (the text of <paramref name="span"/> without what is cut from it) of a type that draws
    /// its labels as Mermaid's label reader does: <c>"`…`"</c>, or text the grammar marked as a <paramref name="markdownString"/>,
    /// is markdown, and other text is when <paramref name="markdown"/> is set and it has no math. Backticks alone are a code span,
    /// and quotes are drawn unless <paramref name="unquote"/> says that they belong to the syntax.
    /// </summary>
    internal static MermaidLabelText ReadText(MermaidDocument document, SourceSpan span, ReadOnlySpan<char> text, bool markdown, bool unquote = false, bool markdownString = false, bool icons = true) {
        WorkWatch.Check();
        markdownString |= TakeMarkdownString(ref text, unquote);
        markdown = markdownString || (markdown && !HasMath(text));
        LabelWarnings.Check(document, span, text, markdown, icons);
        if (!NeedsMarkup(text, markdown))
            return new(SyntaxReader.Decode(text, unquote: false, markdown: false), null);
        MermaidLabelText label = ReadDecoded(document, span, text.ToString(), markdown);
        // Runs without a style draw the same as the text alone.
        return label.Runs is { } runs && LabelMarkup.Styled(runs) ? label : label with { Runs = null };
    }

    /// <summary>
    /// The label at <paramref name="span"/>, comments cut, as Mermaid 13's label reader reads it for a journey or a timeline, in
    /// cells and in pixels alike: <c>"`…`"</c> is a markdown string, other text is markdown only when <paramref name="markdown"/>
    /// (<c>markdownAlwaysOn</c>) is set, so a label in bare backticks, or in quotes, is drawn as written unless it is.
    /// </summary>
    internal static MermaidLabelText ReadWritten(MermaidDocument document, SourceSpan span, bool markdown) =>
        ReadText(document, span, MermaidText.WithoutComments(document.Text(span)), markdown);

    /// <summary>
    /// The text of <see cref="ReadWritten"/>, or <paramref name="decoded"/> (the label as <c>SyntaxReader.Decode</c> reads it) when
    /// the text has no quote, backtick or tag that would read otherwise.
    /// </summary>
    internal static string ReadPlain(MermaidDocument document, SourceSpan span, bool markdown, string decoded) =>
        ReadDrawn(document, span, markdown, decoded).Text;

    /// <summary>
    /// <see cref="ReadWritten"/>, styles included, or <paramref name="decoded"/> without runs when the text has no quote,
    /// backtick or tag that would read otherwise (<see cref="ReadPlain"/>).
    /// </summary>
    internal static MermaidLabelText ReadDrawn(MermaidDocument document, SourceSpan span, bool markdown, string decoded) {
        if (markdown || document.Text(span).ContainsAny(s_readsOtherwise))
            return ReadWritten(document, span, markdown);
        LabelWarnings.Check(document, span, MermaidText.WithoutComments(document.Text(span)), false);
        return new(decoded, null);
    }

    /// <summary>
    /// The label as Mermaid 13 reads it after v12's source cleanup (<c>cleanupText</c>, D114): inside each <c>&lt;tag …&gt;</c>,
    /// <c>="x"</c> is <c>='x'</c>, so a tag drawn as written shows its attribute quotes as <c>'</c>. The text itself when it has none.
    /// </summary>
    internal static ReadOnlyMemory<char> TagQuotes(ReadOnlyMemory<char> text) => TagQuoted(text.Span) is { } copy ? copy : text;

    /// <inheritdoc cref="TagQuotes(ReadOnlyMemory{char})"/>
    internal static ReadOnlySpan<char> TagQuotes(ReadOnlySpan<char> text) => TagQuoted(text) is { } copy ? copy : text;

    /// <summary>The copy of <paramref name="text"/> that <see cref="TagQuotes(ReadOnlyMemory{char})"/> reads, or null when it reads the text as it is.</summary>
    private static char[]? TagQuoted(ReadOnlySpan<char> text) {
        int open = text.IndexOf('<');
        if (open < 0 || text[open..].IndexOf("=\"", StringComparison.Ordinal) < 0)
            return null;
        char[]? copy = null;
        while (open >= 0 && open + 1 < text.Length) {
            if (!(char.IsAsciiLetterOrDigit(text[open + 1]) || text[open + 1] == '_')) {
                open = Next(text, '<', open + 1);
                continue;
            }
            int close = Next(text, '>', open);
            if (close < 0)
                break;
            for (int at = open + 1; at + 1 < close;) {
                if (text[at] != '=' || text[at + 1] != '"') {
                    at++;
                    continue;
                }
                int end = at + 2 + text[(at + 2)..close].IndexOf('"');
                if (end < at + 2)
                    break;
                copy ??= text.ToArray();
                copy[at + 1] = copy[end] = '\'';
                at = end + 1;
            }
            open = Next(text, '<', close + 1);
        }
        return copy;

        static int Next(ReadOnlySpan<char> text, char value, int from) {
            return from < text.Length && text[from..].IndexOf(value) is var at and >= 0 ? from + at : -1;
        }
    }

    /// <summary>Whether text without delimiters is one name, such as <c>__init__</c> or <c>src/_a_.cs</c>, whose marks are not markdown.</summary>
    internal static bool IsName(ReadOnlySpan<char> text) {
        foreach (char character in text) {
            if (!char.IsLetterOrDigit(character) && character is not ('_' or '-' or '.' or '/'))
                return false;
        }

        return !text.IsEmpty;
    }

    internal static MermaidLabelText ReadDecoded(MermaidDocument document, SourceSpan span, string text, bool markdown) {
        WorkWatch.Check();
        text = SyntaxReader.Folded(MermaidText.ReadBreaks(text));
        if (!NeedsMarkup(text, markdown))
            return new(markdown ? AgentflowLabelLines.WithoutBlankLines(text) : text, null);
        if (HasMath(text)) {
            bool reported = false;
            foreach (Diagnostic diagnostic in document.Diagnostics)
                reported |= diagnostic.Code == DiagnosticCode.MathNotRendered && diagnostic.Span == span;
            if (!reported)
                document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.MathNotRendered);
        }
        bool styled = RichLabel.TryRead(text, markdown, out List<PixelTextLine>? runs, out string plain);
        if (styled)
            SpaceTabs(runs);
        return new(plain, styled ? runs : null);
    }

    internal static void SpaceTabs(List<PixelTextLine> lines) {
        foreach (PixelTextLine line in lines) {
            // A blank after a run that ends in one, or at the line's start, is part of the same run of blanks.
            bool blank = true;
            for (int i = 0; i < line.Runs.Count; i++) {
                PixelTextRun run = line.Runs[i];
                if (run.Image is not null) {
                    blank = false;
                    continue;
                }
                string text = SyntaxReader.Folded(run.Text);
                if (blank && text.StartsWith(' '))
                    text = text[1..];
                if (!ReferenceEquals(text, run.Text))
                    line.Runs[i] = run with { Text = text };
                blank = text.Length == 0 ? blank : text[^1] == ' ';
            }
        }
    }

    internal static string SpaceTabs(ReadOnlySpan<char> text) {
        var writer = TextBufferWriter.Rent();
        try {
            foreach (char character in text)
                writer.Write(character == '\t' ? ' ' : character);
            return writer.ToString();
        }
        finally {
            TextBufferWriter.Return(writer);
        }
    }

    internal static bool HasMath(ReadOnlySpan<char> text) {
        int first = text.IndexOf("$$", StringComparison.Ordinal);
        return first >= 0 && text[(first + 2)..].Contains("$$", StringComparison.Ordinal);
    }
}
