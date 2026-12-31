namespace Diagramma.Mermaid.Parsing;

/// <summary>
/// The statements every diagram type shares, parsed in place over <see cref="MermaidDocument.Source"/>: front matter,
/// <c>%%{…}%%</c> directives, <c>accTitle</c> and <c>accDescr</c>. <see cref="Parse"/> reads the preamble before the
/// header into rows under the root; type parsers call <see cref="TryStatement"/>
/// for the same statements in the body, which become children of the diagram.
/// </summary>
internal static class Preamble {
    /// <summary>Parses the preamble of a freshly reset document and sets <see cref="MermaidDocument.BodyStart"/>.</summary>
    internal static void Parse(MermaidDocument document) {
        document.BodyStart = Scan(document, document.SourceText);
        if (document.HeaderWordEnd > 0)
            HeaderSplice.Record(document);
    }

    /// <summary>Offset of the header line, skipping the preamble, without building rows.</summary>
    internal static int HeaderStart(ReadOnlySpan<char> source) => Scan(null, source);

    /// <summary>Recognizes a named directive prefix for language tokenizers; malformed leading preambles still receive diagnostics.</summary>
    internal static bool IsNamedDirectiveStart(ReadOnlySpan<char> source, int start) {
        if (!source[start..].StartsWith("%%{", StringComparison.Ordinal))
            return false;
        int at = start + 3;
        while (at < source.Length && JavaScriptWhitespace.IsSpace(source[at]))
            at++;
        return at < source.Length && (char.IsAsciiLetterOrDigit(source[at]) || source[at] == '_');
    }

    /// <summary>
    /// When the statement at <paramref name="start"/> (its first non-blank character) is <c>accTitle</c>, <c>accDescr</c> or a
    /// directive, adds it under the diagram and returns true with <paramref name="next"/> set after the statement.
    /// Block descriptions may be followed by another statement on the same line when <paramref name="allowTrailingStatements"/> is set.
    /// </summary>
    internal static bool TryStatement(MermaidDocument document, int start, ref int next, bool allowTrailingStatements = false, bool eventModelingWhitespace = false,
        bool jison = false) =>
        Statement(document, document.SourceText, start, Owner(document), ref next, ref document.ViewCloses, allowTrailingStatements, eventModelingWhitespace, jison);

    private static int Owner(MermaidDocument document) {
        int last = document.Row(0).LastChild;
        return last > 0 && document.Row(last).Kind is not (SyntaxKind.FrontMatter or SyntaxKind.Directive or SyntaxKind.AccessibleTitle or SyntaxKind.AccessibleDescription) ? last : 0;
    }

    /// <summary>Offset of the header line; <paramref name="blocks"/> says whether front matter may come before it.</summary>
    private static int Scan(MermaidDocument? document, ReadOnlySpan<char> source, bool blocks = true) {
        // A byte order mark is how the file was saved, not the fence's indent.
        int position = source is ['\ufeff', ..] ? 1 : 0;
        // The line read, and its end without white space: a line may hold many directives.
        int lineEnd = -1, contentEnd = -1;
        var closes = new DirectiveCloses();
        bool fence = blocks; // only blank lines, comments and whole directives so far: front matter may still open
        bool second = false; // a first block was read and no further one
        while (position < source.Length) {
            if (position > lineEnd) {
                lineEnd = contentEnd = LineEnd(source, position);
                while (contentEnd > position && JavaScriptWhitespace.IsSpace(source[contentEnd - 1]))
                    contentEnd--;
            }
            int start = position, end = Math.Max(position, contentEnd);
            while (start < end && JavaScriptWhitespace.IsSpace(source[start]))
                start++;
            var line = SourceSpan.FromBounds(start, end);
            if (line.IsEmpty) {
                position = AfterLine(source, lineEnd);
                continue;
            }

            if (fence && line.Of(source) is "---") {
                fence = false;
                second = true;
                position = FrontMatter(document, source, position, line);
                continue;
            }

            if (second && line.Of(source) is "---" && AfterSecondBlock(source, lineEnd, out bool third) is var after and >= 0) {
                if (third)
                    return after;
                second = false;
                document?.Report(DiagnosticSeverity.Warning, line, DiagnosticCode.InvalidFrontMatter, SecondFrontMatter, default);
                position = after;
                continue;
            }

            int next = 0;
            if (Statement(document, source, line.Start, 0, ref next, ref closes, header: true)) {
                fence &= next == AfterLine(source, lineEnd) && line.Of(source) is ['%', '%', '{', ..] directive && directive.EndsWith("}%%");
                position = next;
                continue;
            }

            if (line.Of(source).StartsWith("%%")) {
                position = AfterLine(source, lineEnd);
                continue;
            }

            return line.Start;
        }

        return source.Length;
    }

    // `jison`: a jison lexer's reading (`accTitle\s*:\s*`, case-insensitive): the keywords in any case, blanks and line breaks before
    // the `:` or `{`, and a value left blank on its line taken from the next line that is not blank or a `%%` comment.
    private static bool Statement(MermaidDocument? document, ReadOnlySpan<char> source, int start, int parent, ref int next, ref DirectiveCloses closes,
        bool allowTrailingStatements = false, bool eventModelingWhitespace = false, bool jison = false, bool header = false) {
        ReadOnlySpan<char> rest = source[start..];
        if (rest.StartsWith("%%{")) {
            next = Directive(document, source, start, parent, ref closes, header: header);
            return true;
        }

        // Before the header Mermaid 13 skips only front matter, directives, comments and blank space to find the diagram
        // keyword (`diagramStart`): `accTitle` and `accDescr` there are text in which it finds no diagram.
        if (header)
            return false;

        StringComparison comparison = jison ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        bool title = rest.StartsWith("accTitle", comparison);
        if (!title && !rest.StartsWith("accDescr", comparison))
            return false;
        int at = SkipBlank(source, start + 8);
        if (jison && at < source.Length && source[at] is '\r' or '\n') {
            int beyond = at;
            while (beyond < source.Length && char.IsWhiteSpace(source[beyond]))
                beyond++;
            if (beyond < source.Length && (source[beyond] == ':' || (!title && source[beyond] == '{')))
                at = beyond;
        }
        if (at < source.Length && source[at] == ':') {
            int lineEnd = LineEnd(source, at);
            if (jison && SourceLines.Trim(source, at + 1, lineEnd).IsEmpty && NextValueLine(source, lineEnd) is var valueStart and >= 0) {
                lineEnd = LineEnd(source, valueStart);
                SourceSpan value = SourceLines.Trim(source, valueStart, lineEnd);
                Add(document, title ? SyntaxKind.AccessibleTitle : SyntaxKind.AccessibleDescription, start, value.End, parent, new PreambleData { Value = value, Raw = value });
                next = AfterLine(source, lineEnd);
                return true;
            }
            int textEnd = lineEnd;
            if (eventModelingWhitespace) {
                int comment = source.Slice(at + 1, lineEnd - at - 1).IndexOf("%%", StringComparison.Ordinal);
                if (comment >= 0)
                    textEnd = at + 1 + comment;
            }
            SourceSpan text = eventModelingWhitespace ? EventModelingParser.Trim(source, at + 1, textEnd) : SourceLines.Trim(source, at + 1, textEnd);
            Add(document, title ? SyntaxKind.AccessibleTitle : SyntaxKind.AccessibleDescription, start, Math.Max(at + 1, text.End), parent, new PreambleData { Value = text, Raw = text });
            next = AfterLine(source, lineEnd);
            return true;
        }

        if (!title && eventModelingWhitespace) {
            while (at < source.Length && JavaScriptWhitespace.IsSpace(source[at]))
                at++;
        }
        if (title || at >= source.Length || source[at] != '{')
            return false;
        int close = source[(at + 1)..].IndexOf('}');
        if (close < 0) {
            Error(document, start, LineEnd(source, start), DiagnosticCode.UnclosedDescription);
            next = source.Length + 1;
            return true;
        }

        close += at + 1;
        SourceSpan inside = eventModelingWhitespace ? EventModelingParser.Trim(source, at + 1, close) : SourceLines.Trim(source, at + 1, close);
        Add(document, SyntaxKind.AccessibleDescription, start, close + 1, parent, new PreambleData { Value = inside, Raw = inside, Flags = PreambleFlags.Multiline });
        next = allowTrailingStatements ? close + 1 : AfterStatement(document, source, close + 1);
        return true;
    }

    private const string InvalidInit = "The `init` directive is not valid JSON (single quotes count as double quotes); it is ignored.";
    private const string InvalidInitialize = "The `initialize` directive is not valid JSON (single quotes count as double quotes); it is ignored.";

    private const string UnclosedDirective = "This directive is never closed, so it takes the text after it. Add `}%%`.";

    /// <summary>
    /// A named directive with no <c>}%%</c>, as Mermaid 13 reads one: a warning, and it takes the text after it, to the end of the
    /// word its argument starts with, or else to a line or paragraph separator (U+2028, U+2029) or the end, and the white space
    /// behind that. Returns where the text resumes, or -1 when no name follows <c>%%{</c>.
    /// </summary>
    private static int Unclosed(MermaidDocument? document, ReadOnlySpan<char> source, int start, int parent) {
        int name = Spaces(source, start + 3);
        int nameEnd = WordEnd(source, name);
        if (nameEnd == name)
            return -1;
        int arguments = Spaces(source, nameEnd);
        if (arguments < source.Length && source[arguments] == ':')
            arguments = Spaces(source, arguments + 1);
        int end = WordEnd(source, arguments);
        bool word = end > arguments;
        if (!word) {
            int separator = source[arguments..].IndexOfAny('\u2028', '\u2029');
            end = separator < 0 ? source.Length : arguments + separator;
        }

        document?.Report(DiagnosticSeverity.Warning, SourceSpan.FromBounds(start, start + 3), DiagnosticCode.InvalidDirective, UnclosedDirective, default);
        SourceSpan value = SourceLines.Trim(source, arguments, end);
        bool isRead = word || (source[name..nameEnd] is "init" or "initialize" && !value.IsEmpty && DirectiveJson.IsAccepted(value.Of(source)));
        // A bare word is read as its argument, and so are settings that are whole: only the directive's own end is missing.
        Add(document, SyntaxKind.Directive, start, end, parent, new PreambleData {
            Key = SourceSpan.FromBounds(name, nameEnd),
            Value = value,
            Raw = value,
            Flags = isRead ? PreambleFlags.None : PreambleFlags.InvalidJson,
        });
        return Spaces(source, end);

        static int Spaces(ReadOnlySpan<char> source, int at) {
            while (at < source.Length && JavaScriptWhitespace.IsSpace(source[at]))
                at++;
            return at;
        }

        static int WordEnd(ReadOnlySpan<char> source, int at) {
            while (at < source.Length && (char.IsAsciiLetterOrDigit(source[at]) || source[at] == '_'))
                at++;
            return at;
        }
    }

    /// <summary>
    /// A directive where a token lexer hides it (Mermaid's preprocessing cuts it before lexing): records it and returns where
    /// the text resumes, or -1 when no name follows <c>%%{</c>, which is no directive.
    /// </summary>
    internal static int InlineDirective(MermaidDocument document, int start) => InlineDirective(document, document.SourceText, start, ref document.ViewCloses);

    /// <summary>Where the text resumes after the directive at <paramref name="start"/>, or -1 when no name follows <c>%%{</c>; nothing is recorded.</summary>
    internal static int InlineDirectiveEnd(ReadOnlySpan<char> source, int start, ref DirectiveCloses closes) =>
        IsNamedDirectiveStart(source, start) ? Directive(null, source, start, 0, ref closes, inline: true) : -1;

    /// <summary><see cref="InlineDirective(MermaidDocument, int)"/> read from <see cref="MermaidDocument.AuthoredText"/>, where the document's view has the directive cut.</summary>
    internal static int AuthoredDirective(MermaidDocument document, int start) => InlineDirective(document, document.AuthoredText, start, ref document.AuthoredCloses);

    private static int InlineDirective(MermaidDocument document, ReadOnlySpan<char> source, int start, ref DirectiveCloses closes) {
        if (!IsNamedDirectiveStart(source, start))
            return -1;
        // A token parser's lookahead may lex the same directive again: record it once. It reads them in order again, so the row
        // after the last one found is tried first.
        if (document.DirectiveRow + 1 < document.NodeCount && document.Row(document.DirectiveRow + 1) is { Kind: SyntaxKind.Directive } following && following.Span.Start == start) {
            document.DirectiveRow++;
            return Directive(null, source, start, 0, ref closes, inline: true);
        }
        for (int row = document.NodeCount - 1; row > 0; row--) {
            ref SyntaxRow recorded = ref document.Row(row);
            if (recorded.Span.Start < start)
                break;
            if (recorded.Kind == SyntaxKind.Directive && recorded.Span.Start == start) {
                document.DirectiveRow = row;
                return Directive(null, source, start, 0, ref closes, inline: true);
            }
        }
        return Directive(document, source, start, Owner(document), ref closes, inline: true);
    }

    /// <summary>An <c>accTitle</c> or <c>accDescr</c> a token lexer read, as the line statements add it.</summary>
    internal static void AddAccessible(MermaidDocument document, bool title, int start, int end, SourceSpan value, bool multiline) =>
        Add(document, title ? SyntaxKind.AccessibleTitle : SyntaxKind.AccessibleDescription, start, end, Owner(document),
            new PreambleData { Value = value, Raw = value, Flags = multiline ? PreambleFlags.Multiline : PreambleFlags.None });

    private static int Directive(MermaidDocument? document, ReadOnlySpan<char> source, int start, int parent, ref DirectiveCloses closes, bool inline = false, bool header = false) {
        int close = closes.Next(source, start + 3);
        if (close < 0 && Unclosed(document, source, start, parent) is var taken and >= 0)
            return taken;
        if (close < 0) {
            int lineEnd = LineEnd(source, start);
            Error(document, start, SourceLines.Trim(source, start, lineEnd).End, DiagnosticCode.InvalidDirective);
            return AfterLine(source, lineEnd);
        }

        int end = close + 3;
        int name = start + 3;
        while (name < close && char.IsWhiteSpace(source[name]))
            name++;
        int nameEnd = name;
        while (nameEnd < close && (char.IsAsciiLetterOrDigit(source[nameEnd]) || source[nameEnd] == '_'))
            nameEnd++;
        if (nameEnd == name) {
            Error(document, start, end, DiagnosticCode.InvalidDirective);
        }
        else {
            int arguments = nameEnd;
            while (arguments < close && char.IsWhiteSpace(source[arguments]))
                arguments++;
            if (arguments < close && source[arguments] == ':')
                arguments++;
            SourceSpan value = SourceLines.Trim(source, arguments, close);
            ReadOnlySpan<char> directive = source[name..nameEnd];
            PreambleFlags flags = PreambleFlags.None;
            if (!value.IsEmpty && directive is "init" or "initialize" && !DirectiveJson.IsAccepted(value.Of(source))) {
                flags = PreambleFlags.InvalidJson;
                document?.Report(DiagnosticSeverity.Warning, value, DiagnosticCode.InvalidDirective,
                    directive is "init" ? InvalidInit : InvalidInitialize, default);
            }
            Add(document, SyntaxKind.Directive, start, end, parent, new PreambleData { Key = SourceSpan.FromBounds(name, nameEnd), Value = value, Raw = value, Flags = flags });
        }

        if (inline)
            return end;
        // Before the header, the rest of the line is what stands there once the directive is cut: the header itself, as a rule.
        int rest = end;
        while (rest < source.Length && source[rest] is not ('\r' or '\n') && char.IsWhiteSpace(source[rest]))
            rest++;
        if (rest < source.Length && source[rest] is not ('\r' or '\n') &&
            (header || EventModelingParser.Instance.CanParse(source[end..].TrimStart()))) {
            return end;
        }

        return AfterStatement(document, source, end);
    }

    /// <summary>Reports text after a statement that ends mid-line (other than a comment) and returns the start of the next line.</summary>
    private static int AfterStatement(MermaidDocument? document, ReadOnlySpan<char> source, int end) {
        int lineEnd = LineEnd(source, end);
        SourceSpan rest = SourceLines.Trim(source, end, lineEnd);
        if (!rest.IsEmpty && !rest.Of(source).StartsWith("%%"))
            Error(document, rest.Start, rest.End, DiagnosticCode.UnexpectedToken);
        return AfterLine(source, lineEnd);
    }

    /// <summary>
    /// A YAML subset: consistently indented root <c>key: value</c> lines, <c>#</c> comment lines, and deeper lines that continue the key
    /// above as a raw block. Anything else is <see cref="DiagnosticCode.InvalidFrontMatter"/>.
    /// The block closes on a <c>---</c> at the indent of the opening one, whose line starts at <paramref name="start"/>.
    /// </summary>
    private static int FrontMatter(MermaidDocument? document, ReadOnlySpan<char> source, int start, SourceSpan open) {
        int content = Math.Min(AfterLine(source, LineEnd(source, open.Start)), source.Length);
        ReadOnlySpan<char> fence = source[start..open.Start];
        int closing = ClosingFence(source, content, fence, out int unindented);
        if (closing < 0 && unindented >= 0) {
            document?.Report(DiagnosticSeverity.Warning, open, DiagnosticCode.InvalidFrontMatter, IgnoredFrontMatter, default);
            return Math.Min(AfterLine(source, LineEnd(source, unindented)), source.Length);
        }
        int row = document?.AddRow(SyntaxKind.FrontMatter, open, 0, document.Table<PreambleData>().Items.Add(default)) ?? -1;
        var entry = new Entry { Start = -1 };
        int rootIndent = -1;
        int position = content;
        // Mermaid reads no YAML of an unclosed block.
        while (closing >= 0 && position < source.Length) {
            int lineEnd = LineEnd(source, position);
            int margin = source[position..lineEnd].StartsWith(fence) ? position + fence.Length : position;
            SourceSpan line = SourceLines.Trim(source, margin, lineEnd);
            ReadOnlySpan<char> text = line.Of(source);
            if (position == closing) {
                entry.Finish(document, row);
                if (document is not null) {
                    document.ClearIds();
                    document.Row(row).Span = SourceSpan.FromBounds(open.Start, line.End);
                    document.Table<PreambleData>().Items[document.Row(row).Payload].Value = SourceSpan.FromBounds(content, position);
                }

                return AfterLine(source, lineEnd);
            }

            // A fence before the closing one is YAML's document start.
            if (!line.IsEmpty && text[0] != '#' && !(position < closing && IsFence(source, position, lineEnd, fence))) {
                int indent = line.Start - margin;
                if (rootIndent < 0 || indent == rootIndent) {
                    if (source[margin..line.Start].IndexOfAnyExcept(' ') >= 0) {
                        Error(document, position, line.Start, DiagnosticCode.InvalidFrontMatter);
                    }
                    else {
                        entry.Finish(document, row);
                        entry = Key(document, source, row, line);
                        if (entry.Start >= 0)
                            rootIndent = indent;
                    }
                }
                else if (indent > rootIndent) {
                    if (entry.Start < 0) {
                        Error(document, line.Start, line.End, DiagnosticCode.InvalidFrontMatter);
                    }
                    else {
                        if (entry.BlockStart < 0)
                            entry.BlockStart = position;
                        entry.End = line.End;
                    }
                }
                else {
                    Error(document, line.Start, line.End, DiagnosticCode.InvalidFrontMatter);
                }
            }

            position = AfterLine(source, lineEnd);
        }

        entry.Finish(document, row);
        int end = SourceLines.EndOfText(source);
        Error(document, end, end, DiagnosticCode.UnclosedFrontMatter);
        if (document is not null) {
            document.ClearIds();
            document.Table<PreambleData>().Items[document.Row(row).Payload].Value = SourceSpan.FromBounds(content, source.Length);
        }
        return source.Length;
    }

    private const string SecondFrontMatter = "Only the first front matter block is read: the title and settings of this one are left out.";

    // The types whose grammar hides a front matter block wherever it stands (Langium's YAML terminal).
    private static readonly string[] s_hidesFrontMatter = ["architecture", "cynefin", "eventmodeling", "gitGraph", "info", "packet", "pie", "radar", "railroad", "wardley"];

    /// <summary>
    /// Mermaid 13 looks for the diagram past one further front matter block, comments and directives before it or not, and reads none
    /// of its keys (core preprocess/diagram-start.ts <c>diagramStart</c>). Its parsers start before that block, so only the types
    /// whose grammar hides it draw. Returns where the text resumes after such a block, whose first line ends at <paramref name="open"/>,
    /// closed by a <c>---</c> at the start of a line; or -1. One further block only: past it a <paramref name="third"/> <c>---</c>
    /// is where the diagram of any type is missed, and that is returned.
    /// </summary>
    private static int AfterSecondBlock(ReadOnlySpan<char> source, int open, out bool third) {
        third = false;
        for (int at = AfterLine(source, open); at < source.Length;) {
            int end = LineEnd(source, at), next = AfterLine(source, end);
            if (IsFence(source, at, end, default)) {
                if (end == source.Length)
                    return -1;
                ReadOnlySpan<char> rest = source[next..];
                // No third block: looking for one after each would go as deep as there are blocks.
                int header = Scan(null, rest, blocks: false);
                third = rest[header..].StartsWith("---");
                if (third)
                    return next + header;
                foreach (string word in s_hidesFrontMatter) {
                    if (header < rest.Length && rest[header..].StartsWith(word, StringComparison.Ordinal))
                        return next;
                }

                return -1;
            }
            at = next;
        }
        return -1;
    }

    /// <summary>Whether <paramref name="start"/> is at the opening line of a further front matter block, which <see cref="Scan"/> stopped at.</summary>
    internal static bool AtFurtherBlock(MermaidDocument document, int start) =>
        document.TryGetFrontMatter(out _) && start < document.SourceText.Length && IsFence(document.SourceText, start, LineEnd(document.SourceText, start), default);

    private const string IgnoredFrontMatter = "The front matter was not read: its closing `---` needs the indent of the opening one.";

    /// <summary>
    /// Where the line of the closing fence starts, or -1: the first one with the opening fence's <paramref name="indent"/>, or the
    /// second when only blank lines stand before the first. Without one, <paramref name="unindented"/> is the first <c>---</c> at
    /// column 0 after an indented opening fence, else -1.
    /// </summary>
    private static int ClosingFence(ReadOnlySpan<char> source, int content, ReadOnlySpan<char> indent, out int unindented) {
        int first = content, closing = -1;
        unindented = -1;
        for (int at = content; at < source.Length && closing <= first;) {
            int end = LineEnd(source, at), next = AfterLine(source, end);
            if (IsFence(source, at, end, indent))
                closing = at;
            else if (at == first && JavaScriptWhitespace.TrimStart(source[at..end]).IsEmpty)
                first = next;
            else if (unindented < 0 && !indent.IsEmpty && IsFence(source, at, end, default))
                unindented = at;
            at = next;
        }
        return closing;
    }

    /// <summary>Whether the line is <paramref name="indent"/>, <c>---</c> and blanks.</summary>
    private static bool IsFence(ReadOnlySpan<char> source, int start, int end, ReadOnlySpan<char> indent) =>
        source[start..end].StartsWith(indent) && source[(start + indent.Length)..end] is ['-', '-', '-', .. var rest] && JavaScriptWhitespace.TrimStart(rest).IsEmpty;

    private static Entry Key(MermaidDocument? document, ReadOnlySpan<char> source, int row, SourceSpan line) {
        int colon = line.Of(source).IndexOf(':');
        SourceSpan key = colon < 0 ? default : SourceLines.Trim(source, line.Start, line.Start + colon);
        if (key.IsEmpty || (document is not null && document.FindId(key.Of(source)) >= 0)) {
            Error(document, line.Start, line.End, DiagnosticCode.InvalidFrontMatter);
            return new Entry { Start = -1 };
        }
        // The identifiers are free until the body is read: they hold the root keys until the front matter ends.
        document?.AddId(key, row);

        SourceSpan raw = SourceLines.Trim(source, key.End + 1, line.End);
        SourceSpan value = raw;
        PreambleFlags flags = PreambleFlags.None;
        ReadOnlySpan<char> text = raw.Of(source);
        string? decoded = null;
        int close = text.Length >= 2 && text[0] is '"' or '\'' ? YamlQuoted.CloseOf(text) : 0;
        if (close > 0 && (close == text.Length - 1 || text[(close + 1)..].TrimStart().StartsWith("#"))) {
            raw = new(raw.Start, close + 1);
            value = new(raw.Start + 1, close - 1);
            flags = PreambleFlags.Quoted;
            // Mermaid's YAML reader decodes the escapes; one it does not know is a syntax error.
            if (!YamlQuoted.TryRead(text[1..close], text[0], out decoded))
                Error(document, value.Start, value.End, DiagnosticCode.InvalidFrontMatter);
        }
        else {
            // A comment starts at a # behind a blank, but not inside a quoted text of a flow map or list.
            bool flow = text.Length > 0 && text[0] is '{' or '[';
            for (int i = 1; i < text.Length; i++) {
                if (flow && text[i] is '"' or '\'') {
                    int length = YamlQuoted.CloseOf(text[i..]);
                    flow = length > 0; // One that is never closed is no text, and is looked for once.
                    i += Math.Max(0, length);
                    continue;
                }
                if (text[i] == '#' && char.IsWhiteSpace(text[i - 1])) {
                    raw = value = SourceLines.Trim(source, raw.Start, raw.Start + i);
                    break;
                }
            }

            if (text.Length > 0 && text[0] == '#')
                raw = value = new(raw.Start, 0);
        }

        return new Entry { Start = line.Start, End = line.End, Key = key, Raw = raw, Value = value, Decoded = decoded, Flags = flags, BlockStart = -1 };
    }

    private struct Entry {
        public int Start;
        public int End;
        public int BlockStart;
        public SourceSpan Key;
        public SourceSpan Raw;
        public SourceSpan Value;
        public string? Decoded;
        public PreambleFlags Flags;

        public readonly void Finish(MermaidDocument? document, int row) {
            if (Start < 0 || document is null)
                return;
            PreambleData data = new() { Key = Key, Raw = Raw, Value = Value, NormalizedValue = Decoded, Flags = Flags };
            if (BlockStart >= 0) {
                data.Value = data.Raw = SourceSpan.FromBounds(Raw.IsEmpty ? BlockStart : Raw.Start, End);
                data.NormalizedValue = null;
                data.Flags = PreambleFlags.Block;
            }

            Add(document, SyntaxKind.FrontMatterEntry, Start, End, row, data);
        }
    }

    private static void Add(MermaidDocument? document, SyntaxKind kind, int start, int end, int parent, in PreambleData data) {
        if (document is null)
            return;
        int payload = document.Table<PreambleData>().Items.Add(data);
        document.AddRow(kind, SourceSpan.FromBounds(start, end), parent, payload);
    }

    private static void Error(MermaidDocument? document, int start, int end, DiagnosticCode code) =>
        document?.Error(SourceSpan.FromBounds(start, end), code);

    private static int LineEnd(ReadOnlySpan<char> source, int start) {
        int newline = source[start..].IndexOfAny('\r', '\n');
        return newline < 0 ? source.Length : start + newline;
    }

    private static int AfterLine(ReadOnlySpan<char> source, int end) =>
        end + 1 < source.Length && source[end] == '\r' && source[end + 1] == '\n' ? end + 2 : end + 1;

    /// <summary>The start of the first line after <paramref name="lineEnd"/> that is neither blank nor a <c>%%</c> comment, or -1.</summary>
    private static int NextValueLine(ReadOnlySpan<char> source, int lineEnd) {
        for (int at = lineEnd; at < source.Length;) {
            while (at < source.Length && char.IsWhiteSpace(source[at]))
                at++;
            if (at == source.Length)
                return -1;
            if (!source[at..].StartsWith("%%") || source[at..].StartsWith("%%{"))
                return at;
            at = LineEnd(source, at);
        }

        return -1;
    }

    private static int SkipBlank(ReadOnlySpan<char> source, int index) {
        while (index < source.Length && source[index] is ' ' or '\t')
            index++;
        return index;
    }
}
