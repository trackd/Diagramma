namespace Diagramma.Mermaid.Diagrams.TreeView;

/// <summary>
/// Token parser for tree views, following Mermaid 13's grammar (v12's <c>treeView.langium</c>):
/// <c>treeView-beta (title | accTitle | accDescr)* (INDENTATION? name annotation*)*</c>. It reads the text Mermaid's lexer reads:
/// comment lines and directives are removed, then pasted <c>tree(1)</c> output (<c>├──</c>, <c>└──</c>, <c>│</c>) is rewritten as
/// indented lines by Mermaid's box-drawing rules. Line breaks end nothing: a node may start on the line of the node before it, an
/// annotation may sit on the next line, and every blank run is an indent, so a blank at the end of a line indents the next node. A
/// node's parent is the nearest earlier node with a smaller indent. A malformed statement reports one diagnostic and parsing
/// resumes at the next token that starts a line. The view is built in pooled buffers only when comments, directives or box glyphs
/// are present, so nothing allocates once they are warm.
/// </summary>
internal ref struct TreeViewSyntaxParser {
    private enum Kind : byte {
        End,
        Header,
        Title,
        AccTitle,
        AccDescr,
        Class,
        Icon,
        Description,
        Indentation,
        Quoted,
        Bare,
        Unknown,
    }

    /// <summary>A token over the view; <c>StartsLine</c> is whether a line break comes between the token before and this one.</summary>
    private readonly record struct Token(Kind Kind, int Start, int End, bool StartsLine);

    private readonly MermaidDocument _document;
    /// <summary>The text Mermaid's lexer reads: the source, or the view built from it.</summary>
    private readonly ReadOnlySpan<char> _text;
    /// <summary>Per view character, the first and last source offset it stands for; empty when the view is the source.</summary>
    private readonly ReadOnlySpan<(int First, int Last)> _offsets;
    private int _diagram;
    private int _lastNode;
    private int _at;
    private int _unclosed; // the first `accDescr {` without a `}`
    private bool _seenToken;
    private bool _resumeAtLineStart;
    private bool _started;

    private TreeViewSyntaxParser(MermaidDocument document, ReadOnlySpan<char> text, ReadOnlySpan<(int First, int Last)> offsets, int at) {
        _document = document;
        _text = text;
        _offsets = offsets;
        _at = at;
        _diagram = -1;
        _lastNode = -1;
    }

    /// <summary>Mermaid 13's detector: <c>treeView-beta</c>, or <c>treeView</c> not followed by a word character or <c>-</c>.</summary>
    internal static bool IsHeader(ReadOnlySpan<char> header) =>
        header.StartsWith("treeView-beta") || (header.StartsWith("treeView") && (header.Length == 8 || !(LangiumTokens.IsWord(header[8]) || header[8] == '-')));

    internal static void Parse(MermaidDocument document) {
        ReadOnlySpan<char> source = document.SourceText;
        int from = document.BodyStart;
        // Mermaid trims the leading white space before its parser runs.
        while (from < source.Length && JavaScriptWhitespace.IsSpace(source[from]))
            from++;
        if (from >= source.Length) {
            document.Error(default, DiagnosticCode.ExpectedHeader);
            return;
        }

        ReadOnlySpan<char> body = source[from..];
        if (body.IndexOf("%%") < 0 && body.IndexOfAny(Glyphs) < 0) {
            new TreeViewSyntaxParser(document, source, default, from).Run();
            return;
        }

        var view = new ViewBuffer(source.Length - from + 16);
        var boxed = new ViewBuffer(0);
        try {
            Holes(document, from, ref view);
            ReadOnlySpan<char> text = view.Chars;
            ReadOnlySpan<(int First, int Last)> offsets = view.Offsets;
            // Twice as large as the view's arrays, so never of their size: see ViewBuffer.
            if (Box(document, view.Chars, view.Offsets, 2 * view.Capacity, ref boxed)) {
                text = boxed.Chars;
                offsets = boxed.Offsets;
            }
            new TreeViewSyntaxParser(document, text, offsets, 0).Run();
        }
        finally {
            view.Dispose();
            boxed.Dispose();
        }
    }

    // ----- the view: comment lines and directives out, then the box-drawing pass -----

    private static readonly SearchValues<char> Glyphs = SearchValues.Create("─━│┃└┗├┣");

    private static bool IsDash(char c) => c is '─' or '━';

    private static bool IsVertical(char c) => c is '│' or '┃';

    private static bool IsBranch(char c) => c is '└' or '┗' or '├' or '┣';

    /// <summary>Copies the source from <paramref name="from"/>, less the comment lines and directives Mermaid removes before lexing.</summary>
    private static void Holes(MermaidDocument document, int from, ref ViewBuffer view) {
        ReadOnlySpan<char> source = document.SourceText;
        int i = from;
        bool lineStart = true;
        while (i < source.Length) {
            if (lineStart && LangiumTokens.CommentLine(source, i) is var removed and >= 0) {
                i = removed;
                continue;
            }

            char c = source[i];
            if (c == '%' && i + 2 < source.Length && source[i + 1] == '%' && source[i + 2] == '{' && Preamble.InlineDirective(document, i) is var end and > 0) {
                i = end;
                lineStart = false;
                continue;
            }

            view.Append(c, i, i);
            lineStart = c is '\n' or '\r';
            i++;
        }
    }

    /// <summary>
    /// Mermaid's box-drawing pass over the view: runs when a line trims to the header and a later content line holds a box glyph.
    /// A line with a branch glyph becomes <c>4 × (round(column / width) + 1)</c> spaces and what follows the glyph and its dashes;
    /// continuation-only lines are dropped; an empty branch or an indented line without glyphs is an error, and is dropped.
    /// </summary>
    private static bool Box(MermaidDocument document, ReadOnlySpan<char> text, ReadOnlySpan<(int First, int Last)> offsets, int capacity, ref ViewBuffer output) {
        if (text.IndexOfAny(Glyphs) < 0)
            return false;
        int header = -1;
        int width = 0;
        bool boxed = false;
        for (int s = 0; s < text.Length;) {
            int e = LangiumTokens.LineEnd(text, s);
            ReadOnlySpan<char> line = text[s..e];
            if (header < 0) {
                if (JavaScriptWhitespace.TrimEnd(JavaScriptWhitespace.TrimStart(line)) is "treeView-beta" or "treeView")
                    header = s;
            }
            else if (!Passes(line) && !Decoration(line)) {
                boxed |= line.IndexOfAny(Glyphs) >= 0;
                if (width == 0 && BranchColumn(line, out _) is var column and > 0)
                    width = column;
                if (boxed && width > 0)
                    break;
            }
            if (e >= text.Length)
                break;
            s = e + LangiumTokens.Newline(text, e);
        }

        if (header < 0 || !boxed)
            return false;
        if (width == 0)
            width = 4;
        output = new ViewBuffer(capacity);
        bool afterHeader = false;
        int pendingBreak = -1, pendingBreakEnd = -1;
        for (int s = 0; s <= text.Length;) {
            int e = LangiumTokens.LineEnd(text, s);
            int next = e + LangiumTokens.Newline(text, e);
            ReadOnlySpan<char> line = text[s..e];
            bool keep = true;
            int contentStart = -1, contentEnd = -1, depth = 0;
            if (afterHeader && !Passes(line)) {
                if (Decoration(line)) {
                    keep = false;
                }
                else if (BranchColumn(line, out int index) is var column and >= 0) {
                    contentStart = index + 1;
                    while (contentStart < line.Length && IsDash(line[contentStart]))
                        contentStart++;
                    while (contentStart < line.Length && line[contentStart] is ' ' or '\t')
                        contentStart++;
                    contentEnd = line.Length;
                    while (contentEnd > contentStart && JavaScriptWhitespace.IsSpace(line[contentEnd - 1]))
                        contentEnd--;
                    if (contentEnd <= contentStart) {
                        document.Error(Source(offsets, s + index, s + index + 1), DiagnosticCode.InvalidIdentifier);
                        keep = false;
                    }
                    depth = (int)Math.Round(column / (double)width, MidpointRounding.AwayFromZero) + 1;
                }
                else if (Only(line)) {
                    keep = false;
                }
                else if (line.IndexOfAny(Glyphs) < 0 && line.Length > 0 && JavaScriptWhitespace.IsSpace(line[0])) {
                    document.Error(Source(offsets, s, e), DiagnosticCode.UnexpectedToken);
                    keep = false;
                }
            }

            if (keep) {
                if (pendingBreak >= 0)
                    output.Append('\n', offsets[pendingBreak].First, offsets[pendingBreakEnd - 1].Last);
                if (contentStart >= 0) {
                    int prefixFirst = offsets[s].First, prefixLast = offsets[s + contentStart - 1].Last;
                    for (int k = 0; k < 4 * depth; k++)
                        output.Append(' ', prefixFirst, prefixLast);
                    for (int k = s + contentStart; k < s + contentEnd; k++) {
                        if (text[k] == '\t') {
                            for (int t = 0; t < 4; t++)
                                output.Append(' ', offsets[k].First, offsets[k].Last);
                        }
                        else {
                            output.Append(text[k], offsets[k].First, offsets[k].Last);
                        }
                    }
                }
                else {
                    for (int k = s; k < e; k++)
                        output.Append(text[k], offsets[k].First, offsets[k].Last);
                }
                (pendingBreak, pendingBreakEnd) = next > e ? (e, next) : (-1, -1);
                if (header == s)
                    afterHeader = true;
            }
            else if (header == s) {
                afterHeader = true;
            }

            if (next == e)
                break;
            s = next;
        }
        return true;

        static bool Passes(ReadOnlySpan<char> line) {
            ReadOnlySpan<char> text = JavaScriptWhitespace.TrimStart(line);
            if (text.IsEmpty || text.StartsWith("%%"))
                return true;
            if (text.StartsWith("title"))
                return text.Length > 5 && text[5] is ' ' or '\t';
            foreach (string keyword in (ReadOnlySpan<string>)["accTitle", "accDescr"]) {
                if (!text.StartsWith(keyword))
                    continue;
                int at = LangiumTokens.Blanks(text, keyword.Length);
                return at < text.Length && (text[at] == ':' || (keyword[3] == 'D' && text[at] == '{'));
            }
            return false;
        }

        static bool Decoration(ReadOnlySpan<char> line) {
            foreach (char c in line) {
                if (!JavaScriptWhitespace.IsSpace(c) && !IsVertical(c))
                    return false;
            }
            return !line.IsEmpty;
        }

        static bool Only(ReadOnlySpan<char> line) {
            foreach (char c in line) {
                if (!JavaScriptWhitespace.IsSpace(c) && !Glyphs.Contains(c))
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// The column of the line's first branch glyph as Mermaid counts it (a tab is four, an entity <c>#name;</c> counts as long as
    /// Mermaid's placeholder for it), with its index; -1 when there is none.
    /// </summary>
    private static int BranchColumn(ReadOnlySpan<char> line, out int index) {
        int column = 0;
        for (int j = 0; j < line.Length; j++) {
            char c = line[j];
            if (IsBranch(c)) {
                index = j;
                return column;
            }
            if (c == '\t') {
                column += 4;
                continue;
            }
            if (c == '#') {
                int end = j + 1;
                while (end < line.Length && LangiumTokens.IsWord(line[end]))
                    end++;
                if (end > j + 1 && end < line.Length && line[end] == ';') {
                    bool numeric = !line[(j + 1)..end].ContainsAnyExcept(MermaidText.Digits);
                    column += end + 1 - j + (numeric ? 3 : 2);
                    j = end;
                    continue;
                }
            }
            column++;
        }
        index = -1;
        return -1;
    }

    private static SourceSpan Source(ReadOnlySpan<(int First, int Last)> offsets, int start, int end) =>
        offsets.IsEmpty ? SourceSpan.FromBounds(start, end) : end > start ? SourceSpan.FromBounds(offsets[start].First, offsets[end - 1].Last + 1) : new SourceSpan(start < offsets.Length ? offsets[start].First : offsets[^1].Last + 1, 0);

    private readonly SourceSpan Source(int start, int end) => Source(_offsets, start, end);

    private readonly SourceSpan Source(Token token) => Source(token.Start, token.End);

    /// <summary>Whether an <c>icon(</c> at <paramref name="at"/> (after blanks) has no <c>)</c> on its line.</summary>
    private readonly bool Unclosed(int at) {
        ReadOnlySpan<char> rest = _text[LangiumTokens.Blanks(_text, at)..];
        if (!rest.StartsWith("icon("))
            return false;
        int end = rest.IndexOfAny('\n', '\r');
        return !(end < 0 ? rest : rest[..end]).Contains(')');
    }

    // ----- the grammar -----

    private void Run() {
        Token header = Lex();
        int start = Source(header).Start;
        _diagram = _document.AddRow(SyntaxKind.TreeViewDiagram, SourceSpan.FromBounds(start, _document.SourceText.Length), 0, -1);
        if (header.Kind != Kind.Header)
            Fail(header, header, DiagnosticCode.ExpectedHeader);
        while (Lex() is var token && token.Kind != Kind.End) {
            if (token.Kind is Kind.Title or Kind.AccTitle or Kind.AccDescr) {
                if (_started)
                    Fail(token, token, DiagnosticCode.UnexpectedToken);
                else
                    Text(token);
            }
            else {
                Node(token);
            }
        }
    }

    /// <summary>A <c>title</c>, <c>accTitle</c> or <c>accDescr</c>, before the first node; the last of each wins.</summary>
    private readonly void Text(Token token) {
        int start = LangiumTokens.Blanks(_text, token.Start);
        if (token.Kind == Kind.Title) {
            SourceSpan line = Source(start, token.End);
            int textStart = Math.Min(start + 6, token.End);
            // A directive inside the title (`title%%{x}%%t`) is not in the lexed text: its text starts no later than the line ends.
            SourceSpan value = SourceLines.Trim(_document.SourceText, Math.Min(Source(textStart, token.End).Start, line.End), line.End);
            int payload = _document.Table<PreambleData>().Items.Add(new PreambleData { Value = value });
            _document.AddRow(SyntaxKind.Title, line, _diagram, payload);
            return;
        }

        SourceSpan span = Source(start, token.End);
        LangiumTokens.AddAccessible(_document, token.Kind == Kind.AccTitle ? LangiumText.AccTitle : LangiumText.AccDescr, span.Start, span.End);
    }

    /// <summary><c>INDENTATION? (QUOTED_NAME | BARE_NAME) (CLASS | ICON | DESC)*</c>.</summary>
    private void Node(Token first) {
        _started = true;
        int level = 0;
        Token head = first;
        if (first.Kind == Kind.Indentation) {
            level = first.End - first.Start;
            head = Lex();
        }

        // A blank with no node after it on its line (the next token is the next line's indent, or the end): Mermaid's
        // STRAY_BLANK, at the blank rather than at the next line.
        if (first.Kind == Kind.Indentation && head.Kind is Kind.Indentation or Kind.End) {
            _document.Error(Source(first), DiagnosticCode.InvalidIdentifier);
            Resume(first, head);
            return;
        }

        if (head.Kind is not (Kind.Quoted or Kind.Bare)) {
            Fail(first, head, head.Kind switch {
                Kind.Header => DiagnosticCode.UnexpectedToken,
                Kind.Unknown when _text[head.Start] is '"' or '\'' => DiagnosticCode.UnterminatedString,
                Kind.Unknown when Unclosed(head.Start) => DiagnosticCode.UnbalancedBracket,
                _ => DiagnosticCode.InvalidIdentifier,
            });
            return;
        }

        // Line breaks end nothing, so a second name on a line is a node of its own (Mermaid warns of it).
        if (_lastNode >= 0 && !first.StartsLine)
            _document.Report(DiagnosticSeverity.Warning, Source(head), DiagnosticCode.StatementsOnOneLine);

        var data = new TreeViewNodeData { Indent = level };
        int nameEnd;
        if (head.Kind == Kind.Quoted) {
            data.Form = _text[head.Start] == '"' ? TextForm.Quoted : TextForm.SingleQuoted;
            data.Name = Source(head.Start + 1, head.End - 1);
            nameEnd = head.End;
            if (head.End - head.Start > 2 && _text[head.End - 2] == '/') {
                data.Folder = true;
                data.Name = Source(head.Start + 1, head.End - 2);
            }
        }
        else {
            nameEnd = head.End;
            while (nameEnd > head.Start && _text[nameEnd - 1] is ' ' or '\t')
                nameEnd--;
            data.Name = Source(head.Start, nameEnd);
            if (_text[nameEnd - 1] == '/') {
                data.Folder = true;
                data.Name = Source(head.Start, nameEnd - 1);
            }
        }

        SourceSpan className = default;
        int end = Source(head.Start, nameEnd).End;
        while (true) {
            int saved = _at;
            bool resume = _resumeAtLineStart;
            Token annotation = Lex();
            if (annotation.Kind is not (Kind.Class or Kind.Icon or Kind.Description)) {
                (_at, _resumeAtLineStart) = (saved, resume);
                break;
            }

            int at = LangiumTokens.Blanks(_text, annotation.Start);
            end = Source(annotation).End;
            switch (annotation.Kind) {
                case Kind.Class:
                    className = Source(LangiumTokens.Blanks(_text, at + 3), annotation.End);
                    break;
                case Kind.Icon:
                    data.HasIcon = true;
                    data.Icon = Source(at + 5, annotation.End - 1);
                    break;
                default: {
                    // An empty description in a boxed tree starts at the line break, past the blanks the box drawing trimmed
                    // before it, so it is held to the annotation's end.
                    SourceSpan text = SourceLines.Trim(_document.SourceText, Math.Min(Source(at + 2, annotation.End).Start, end), end);
                    data.HasDescription = !text.IsEmpty;
                    data.Description = text;
                    break;
                }
            }
        }

        int parent = _lastNode;
        while (parent >= 0 && _document.Row(parent).Kind == SyntaxKind.TreeViewNode && _document.Table<TreeViewNodeData>().Items[_document.Row(parent).Payload].Indent >= level)
            parent = _document.Row(parent).Parent;
        int slot = _document.Table<TreeViewNodeData>().Items.Add(data);
        int start = head.Kind == Kind.Quoted ? data.Name.Start - 1 : data.Name.Start;
        _lastNode = _document.AddRow(SyntaxKind.TreeViewNode, SourceSpan.FromBounds(start, Math.Max(start, end)), parent < 0 ? _diagram : parent, slot);
        if (!className.IsEmpty)
            StyleStatements.ClassRef(_document, className, _lastNode);
    }

    /// <summary>
    /// Reports a malformed statement and resumes at the next token that starts a line: the one that did not fit when it starts a
    /// line after the statement's first token, else the first after it.
    /// </summary>
    private void Fail(Token first, Token bad, DiagnosticCode code) {
        // Mermaid reports an unclosed string at its quote.
        Token from = bad.Kind == Kind.End || code == DiagnosticCode.UnterminatedString || (first.Kind == Kind.Indentation && bad.StartsLine) ? bad : first;
        int lineEnd = LangiumTokens.LineEnd(_text, from.Start);
        SourceSpan span = Source(from.Start, Math.Max(Math.Min(bad.End, _text.Length), lineEnd));
        SourceSpan trimmed = SourceLines.Trim(_document.SourceText, span.Start, span.End);
        // TITLE, ACC_TITLE, ACC_DESCR, CLASS, ICON and DESC start `[\t ]*`: such a token keeps the blanks before it.
        if (!trimmed.IsEmpty && from.Kind is Kind.Title or Kind.AccTitle or Kind.AccDescr or Kind.Class or Kind.Icon or Kind.Description)
            trimmed = SourceSpan.FromBounds(span.Start, trimmed.End);
        _document.Error(trimmed.IsEmpty ? span : trimmed, code);
        Resume(first, bad);
    }

    /// <summary>Recovers after an error at <paramref name="bad"/>: at its line when it starts one, else after its line.</summary>
    private void Resume(Token first, Token bad) {
        if (bad.StartsLine && bad.Start > first.Start && bad.Kind != Kind.End) {
            _at = bad.Start;
            _resumeAtLineStart = true;
            return;
        }

        _at = LangiumTokens.LineEnd(_text, Math.Max(bad.Start, bad.End - 1));
    }

    // ----- lexer: header, ACC_DESCR, ACC_TITLE, TITLE, CLASS, ICON, DESC, INDENTATION, QUOTED_NAME, BARE_NAME, in Mermaid's order -----

    private Token Lex() {
        bool startsLine = Trivia();
        int p = _at;
        if (p >= _text.Length)
            return Take(Kind.End, p, p, startsLine);
        if (HeaderEnd(p) is var header and >= 0)
            return Take(Kind.Header, p, header, startsLine);
        char c = _text[p];
        bool blank = c is ' ' or '\t';
        int q = blank ? LangiumTokens.Blanks(_text, p) : p;
        if (q < _text.Length && LangiumTokens.Accessibility(_text, q, out LangiumText text, ref _unclosed) is var accessible and >= 0)
            return Take(text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr }, p, accessible, startsLine);
        if (blank) {
            if (Annotation(q, out Kind kind) is var annotation and >= 0)
                return Take(kind, p, annotation, startsLine);
            return Take(Kind.Indentation, p, q, startsLine);
        }

        if (c is '"' or '\'')
            return LangiumTokens.StringEnd(_text, p, escapes: false) is var close and >= 0 ? Take(Kind.Quoted, p, close, startsLine) : Take(Kind.Unknown, p, p + 1, startsLine);
        int bare = BareEnd(p);
        return bare > p ? Take(Kind.Bare, p, bare, startsLine) : Take(Kind.Unknown, p, p + 1, startsLine);
    }

    /// <summary>
    /// <c>treeView-beta</c> anywhere, or <c>treeView</c> as the first token, before a blank, <c>%%</c> or the end, unless a bare
    /// name runs on past it (<c>treeView-beta   </c> and <c>treeView-beta %% c</c> are names). The end, or -1.
    /// </summary>
    private readonly int HeaderEnd(int p) {
        ReadOnlySpan<char> rest = _text[p..];
        int length = rest.StartsWith("treeView-beta") ? 13 : !_seenToken && rest.StartsWith("treeView") ? 8 : 0;
        if (length == 0)
            return -1;
        int e = p + length;
        if (e < _text.Length && !JavaScriptWhitespace.IsSpace(_text[e]) && !_text[e..].StartsWith("%%"))
            return -1;
        return BareEnd(p) > e ? -1 : e;
    }

    /// <summary>
    /// CLASS (<c>:::[ \t]*[A-Za-z_][\w-]*</c>), ICON (<c>icon\([\w-]*(?::[\w-]+)?\)</c>) or DESC (<c>##[^\n\r]*</c>) at
    /// <paramref name="q"/>, after a blank run. The end, or -1.
    /// </summary>
    private readonly int Annotation(int q, out Kind kind) {
        ReadOnlySpan<char> rest = _text[q..];
        if (rest.StartsWith(":::")) {
            kind = Kind.Class;
            int name = LangiumTokens.Blanks(_text, q + 3);
            return name < _text.Length && IsNameStart(_text[name]) ? NameChars(name + 1) : -1;
        }

        if (rest.StartsWith("icon(")) {
            kind = Kind.Icon;
            int r = NameChars(q + 5);
            if (r < _text.Length && _text[r] == ':' && NameChars(r + 1) is var s && s > r + 1)
                r = s;
            return r < _text.Length && _text[r] == ')' ? r + 1 : -1;
        }

        kind = Kind.Description;
        return rest.StartsWith("##") ? LangiumTokens.LineEnd(_text, q + 2) : -1;
    }

    /// <summary>
    /// BARE_NAME: <c>(?!:::|icon\(|##)[^ \t\n\r"'](?:(?![ \t]+:::[ \t]*[A-Za-z_]|[ \t]+icon\(|[ \t]+##)[^\n\r])*</c>; its end, or
    /// <paramref name="p"/> when none starts there. The lookahead is checked once per blank run.
    /// </summary>
    private readonly int BareEnd(int p) {
        char c = _text[p];
        if (c is ' ' or '\t' or '\n' or '\r' or '"' or '\'' || AnnotationAt(p, run: false))
            return p;
        int j = p + 1;
        while (j < _text.Length) {
            char d = _text[j];
            if (d is '\n' or '\r')
                break;
            if (d is ' ' or '\t') {
                int k = LangiumTokens.Blanks(_text, j);
                if (AnnotationAt(k, run: true))
                    break;
                j = k;
                continue;
            }
            j++;
        }
        return j;
    }

    /// <summary>Whether <c>:::</c>, <c>icon(</c> or <c>##</c> starts at <paramref name="k"/>; after a blank run the <c>:::</c> needs a name start.</summary>
    private readonly bool AnnotationAt(int k, bool run) {
        ReadOnlySpan<char> rest = _text[k..];
        if (rest.StartsWith(":::"))
            return !run || (LangiumTokens.Blanks(_text, k + 3) is var name && name < _text.Length && IsNameStart(_text[name]));
        return rest.StartsWith("##") || rest.StartsWith("icon(");
    }

    private static bool IsNameStart(char c) => char.IsAsciiLetter(c) || c == '_';

    private readonly int NameChars(int at) {
        while (at < _text.Length && (LangiumTokens.IsWord(_text[at]) || _text[at] == '-'))
            at++;
        return at;
    }

    /// <summary>Skips line breaks and <c>%%</c> comments; blanks are tokens. Returns whether a line break was crossed.</summary>
    private bool Trivia() {
        bool crossed = _resumeAtLineStart;
        _resumeAtLineStart = false;
        while (_at < _text.Length) {
            char c = _text[_at];
            if (c is '\n' or '\r') {
                _at++;
                crossed = true;
                continue;
            }
            if (c == '%' && _at + 1 < _text.Length && _text[_at + 1] == '%') {
                _at = LangiumTokens.LineEnd(_text, _at);
                continue;
            }
            break;
        }
        return crossed;
    }

    private Token Take(Kind kind, int start, int end, bool startsLine) {
        _at = end;
        _seenToken = true;
        return new(kind, start, end, startsLine);
    }

    /// <summary>
    /// A pooled text with, per character, the first and last source offset it stands for. The pool keeps one array of a size for
    /// each thread, so no two arrays of one type and size are held at once.
    /// </summary>
    private struct ViewBuffer(int capacity) : IDisposable {
        private char[]? _chars = capacity > 0 ? ArrayPool<char>.Shared.Rent(capacity) : null;
        private (int First, int Last)[]? _offsets = capacity > 0 ? ArrayPool<(int, int)>.Shared.Rent(capacity) : null;
        private int _length;

        public readonly ReadOnlySpan<char> Chars => _chars.AsSpan(0, _length);
        public readonly ReadOnlySpan<(int First, int Last)> Offsets => _offsets.AsSpan(0, _length);
        public readonly int Capacity => _chars?.Length ?? 0;

        public void Append(char c, int first, int last) {
            if (_length == _chars!.Length) {
                Grow(ref _chars, _length);
                Grow(ref _offsets!, _length);
            }
            _chars[_length] = c;
            _offsets![_length++] = (first, last);
        }

        private static void Grow<T>(ref T[] array, int length) {
            T[] larger = ArrayPool<T>.Shared.Rent(array.Length * 2);
            array.AsSpan(0, length).CopyTo(larger);
            ArrayPool<T>.Shared.Return(array);
            array = larger;
        }

        public void Dispose() {
            if (_chars is not null)
                ArrayPool<char>.Shared.Return(_chars);
            if (_offsets is not null)
                ArrayPool<(int, int)>.Shared.Return(_offsets);
            (_chars, _offsets, _length) = (null, null, 0);
        }
    }
}
