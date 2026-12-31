namespace Diagramma.Mermaid.Diagrams.Class;

/// <summary>
/// Single-pass class parser over <see cref="ReadOnlySpan{T}"/>. Lines separate statements; structural braces may share a line.
/// <c>%%</c> outside quoted/backtick text starts a
/// comment. Lines are tried in a fixed order: note text, <c>}</c>, body members, <c>note</c>, style statements,
/// <c>direction</c>, <c>class</c>, <c>&lt;&lt;annotation&gt;&gt;</c>, <c>namespace</c>, interactions, relations, then
/// <c>Class : member</c> and bare ids. A malformed line reports one diagnostic and parsing resumes at the next line.
/// Nothing here allocates once the document's pooled tables are warm.
/// </summary>
internal ref struct ClassSyntaxParser {
    /// <summary>What can start a relation's line, or open a quoted run that hides one.</summary>
    private static readonly SearchValues<char> LineStarts = SearchValues.Create("-.`\"");

    /// <summary>What ends a label, or starts an entity whose <c>;</c> does not.</summary>
    private static readonly SearchValues<char> LabelStops = SearchValues.Create(":;#");
    private static readonly SearchValues<char> StyleTargetChars = SearchValues.Create("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ_abcdefghijklmnopqrstuvwxyz");

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly SideTable<int> _namespaces;
    private int _diagram;
    private int _container; // the diagram or the innermost namespace
    private int _body; // open class body declaration, or -1
    private int _bodyOpen; // the `{` of the open class body
    private int _note; // open multi-line note, or -1
    private int _previousEnd;
    private bool _any; // a statement was read
    private int _resume = -1; // where a directive opened on the header line and closed on a later one ends

    private ClassSyntaxParser(MermaidDocument document) {
        _source = document.SourceText;
        _document = document;
        _namespaces = document.Table<int>();
        _diagram = -1;
        _container = -1;
        _body = -1;
        _note = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new ClassSyntaxParser(document);
        parser.Run();
    }

    private readonly ref PooledBuffer<int> Namespaces => ref _namespaces.Items;

    private readonly int Add<T>(SyntaxKind kind, int start, int end, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, SourceSpan.FromBounds(start, end), parent, payload);
    }

    private readonly void Error(int start, int end, DiagnosticCode code) {
        _document.Error(SourceSpan.FromBounds(start, end), code);
        if (_container >= 0 && _document.Row(_container).Kind == SyntaxKind.ClassNamespace)
            Data<ClassNamespaceData>(_container).InvalidBody = true;
    }

    private void Run() {
        ReadOnlySpan<char> source = _source;
        int start = _document.BodyStart, end = -1;
        while (start <= source.Length) {
            // A line may hold many directives, each of which resumes behind itself: its end is looked for once.
            if (start > end) {
                int newline = source[start..].IndexOfAny('\r', '\n');
                end = newline < 0 ? source.Length : start + newline;
            }
            int next = end + 1;
            if (next < source.Length && source[end] == '\r' && source[next] == '\n')
                next++;
            if (!Shared(start, end, ref next)) {
                // Mermaid's strings and backtick names run over line breaks: a statement ends after the closing mark.
                if (_diagram >= 0 && _body < 0 && _note < 0 && OpenQuote(start, end) is >= 0 and int close) {
                    int newline = source[close..].IndexOfAny('\r', '\n');
                    end = newline < 0 ? source.Length : close + newline;
                    next = end + 1;
                    if (next < source.Length && source[end] == '\r' && source[next] == '\n')
                        next++;
                }
                Line(start, end);
                if (_resume >= 0) {
                    // The rest of the line that closes the directive belongs to the header line (see Line).
                    int newline = source[_resume..].IndexOfAny('\r', '\n');
                    end = newline < 0 ? source.Length : _resume + newline;
                    next = end + 1;
                    if (next < source.Length && source[end] == '\r' && source[next] == '\n')
                        next++;
                    _resume = -1;
                }
            }
            start = next;
        }

        if (_diagram < 0) {
            _document.Error(default, DiagnosticCode.ExpectedHeader);
            return;
        }

        // Mermaid reports a string left open at its quote (UNCLOSED_STRING), a class body at its `{` (UNCLOSED_BODY) and a
        // namespace at its keyword (UNCLOSED_NAMESPACE): diagram-class parser/base.ts unclosedMode, parser.ts body and
        // unclosedNamespaces.
        if (_note >= 0)
            Unclosed(_note, Data<ClassNoteData>(_note).Text.Start - 1);
        if (_body >= 0)
            Unclosed(_body, _bodyOpen);
        for (int i = Namespaces.Count - 1; i >= 0; i--)
            Unclosed(Namespaces[i], _document.Row(Namespaces[i]).Span.Start);
        if (!_any && !_document.HasErrors)
            _document.Error(SourceSpan.FromBounds(_source.Length, _source.Length), DiagnosticCode.EmptyDiagram);
    }

    /// <summary>An unclosed block spans to the last statement, like one closed there; the error starts at its opener <paramref name="opener"/>.</summary>
    private readonly void Unclosed(int row, int opener) {
        ref SyntaxRow block = ref _document.Row(row);
        block.Span = SourceSpan.FromBounds(block.Span.Start, Math.Max(block.Span.End, _previousEnd));
        _document.Error(SourceSpan.FromBounds(opener, block.Span.End), DiagnosticCode.UnclosedBlock);
    }

    /// <summary>The shared statements (<see cref="Preamble.TryStatement"/>), outside class bodies and note blocks.</summary>
    private bool Shared(int start, int end, ref int next) {
        while (start < end && char.IsWhiteSpace(_source[start]))
            start++;
        if (_diagram < 0 || _body >= 0 || _note >= 0 || start == end)
            return false;
        // `%%{` with no name after it is no directive to Mermaid: its class lexer reads the line as a `%%` comment.
        if (NamelessDirective(start)) {
            _previousEnd = end;
            return true;
        }
        if (!Preamble.TryStatement(_document, start, ref next))
            return false;
        SourceSpan written = SourceLines.Trim(_source, start, Math.Min(next, _source.Length));
        _previousEnd = written.End;
        if (_source[start..].StartsWith("%%{"))
            return true;
        _any = true;
        if (_container != _diagram) {
            Error(written.Start, written.End, DiagnosticCode.UnexpectedToken);
        }
        return true;
    }

    /// <summary>
    /// Where the string or backtick name left open on the line <paramref name="start"/>..<paramref name="end"/> closes
    /// (the line holding that close may open another), or -1 when the line closes all it opens or one never closes.
    /// </summary>
    private readonly int OpenQuote(int start, int end) {
        int close = -1;
        while (true) {
            char open = '\0';
            for (int i = start; i < end; i++) {
                char character = _source[i];
                if (open != '\0') {
                    if (character == open)
                        open = '\0';
                }
                else if (character is '`' or '"') {
                    open = character;
                }
                else if (character == '%' && i + 1 < end && _source[i + 1] == '%') {
                    break;
                }
            }
            if (open == '\0')
                return close;
            int at = _source[end..].IndexOf(open);
            if (at < 0)
                return -1;
            close = end + at;
            start = close + 1;
            int newline = _source[start..].IndexOfAny('\r', '\n');
            end = newline < 0 ? _source.Length : start + newline;
        }
    }

    /// <summary>Whether <paramref name="at"/> starts <c>%%{</c> with no name (a word) after it: not a directive to Mermaid.</summary>
    private readonly bool NamelessDirective(int at) {
        if (!_source[at..].StartsWith("%%{"))
            return false;
        int name = SkipSpace(at + 3, _source.Length);
        return name == _source.Length || !(char.IsAsciiLetterOrDigit(_source[name]) || _source[name] == '_');
    }

    /// <summary>
    /// The first <c>%%</c> after the header word that is not a directive Mermaid takes out (<c>%%{name…}%%</c>, closed),
    /// or -1. Each directive taken out is recorded, so it applies. A directive that runs on over lines ends the check, and
    /// <see cref="_resume"/> is set to its end.
    /// </summary>
    private int HeaderComment(int at, int lineEnd) {
        while (true) {
            at = SkipSpace(at, lineEnd);
            if (at >= lineEnd)
                return -1;
            if (!_source[at..lineEnd].StartsWith("%%{"))
                return at;
            int close = _source[(at + 3)..].IndexOf("}%%");
            int name = SkipSpace(at + 3, at + 3 + Math.Max(close, 0));
            if (close < 0 || name == at + 3 + close || !(char.IsAsciiLetterOrDigit(_source[name]) || _source[name] == '_'))
                return at;
            // Mermaid 13 applies it, an `init` that runs on over lines included: record it as a directive of the diagram.
            at = Preamble.InlineDirective(_document, at);
            if (at > lineEnd) {
                // Mermaid cut the directive out, so what follows its `}%%` is still on the header line.
                _resume = at;
                int newline = _source[at..].IndexOfAny('\r', '\n');
                lineEnd = newline < 0 ? _source.Length : at + newline;
            }
        }
    }

    private void Line(int start, int end) {
        bool quoted = false, literal = false, label = false;
        int commentEnd = -1; // the line's end, when a comment was cut from it
        int first = SkipSpace(start, end);
        // Mermaid's class lexer (diagram-class rules.ts): v12 took whole-line comments out; a member line in a class body
        // (`[^{}\n]*`) and a `:` label (`:[^:\n;]+`) run on over `%%`; a style, classDef, cssClass or direction statement
        // runs to the line's end, so its comment takes no line break.
        bool member = _body >= 0 && first < end && _source[first] != '}';
        ReadOnlySpan<char> keyword = _diagram >= 0 && _body < 0 ? _source[first..WordEnd(first, end)] : default;
        bool toEnd = keyword is "style" or "classDef" or "cssClass" or "direction";
        if (member && NamelessDirective(first)) {
            // Not a directive, and the member rule stops at its `{`.
            Error(first, SourceLines.Trim(_source, first, end).End, DiagnosticCode.UnexpectedToken);
            return;
        }
        for (int i = start; i < end; i++) {
            char character = _source[i];
            if (character == '`' && !quoted) {
                literal = !literal;
            }
            else if (character == '"' && !literal) {
                quoted = !quoted;
            }
            else if (quoted || literal || (member && i > first)) {
                continue;
            }
            else if (character == ':' && _body < 0 && !toEnd) {
                if (i + 2 < end && _source[i + 1] == ':' && _source[i + 2] == ':')
                    i += 2; // `:::style`
                else
                    label = true;
            }
            else if (character == ';') {
                label = false;
            }
            else if (!label && character == '%' && i + 1 < end && _source[i + 1] == '%') {
                (commentEnd, end) = (end, i);
                break;
            }
        }

        if (commentEnd >= 0 && _diagram >= 0 && _body < 0 && _note < 0 && !toEnd && !_source[start..end].IsWhiteSpace())
            Comment(keyword, start, end, commentEnd);

        Trim(ref start, ref end);
        if (start == end)
            return;
        for (int i = start; i < end; i++) {
            // A line break here is inside a string or backtick name (see OpenQuote).
            if (char.IsControl(_source[i]) && _source[i] is not '\t' and not '\r' and not '\n') {
                Error(i, i + 1, DiagnosticCode.ControlCharacter);
                return;
            }
        }

        if (_diagram < 0) {
            Header(start, end);
            // Mermaid's `%%` comment takes the line break with it, so the header runs into the next statement: what
            // is left of `%%{…}%%` there (one with no name, or never closed) or a plain comment makes it invalid.
            if (commentEnd >= 0 && !_document.HasErrors && HeaderComment(end, commentEnd) is >= 0 and int comment)
                Error(comment, SourceLines.Trim(_source, comment, commentEnd).End, DiagnosticCode.UnexpectedToken);
        }
        else {
            _any = true;
            Statements(start, end);
        }
        _previousEnd = end;
    }

    /// <summary>
    /// A <c>%%</c> comment after a statement. Mermaid's comment token takes the line breaks after it, so the statement runs on
    /// into the next line that is not blank or a whole-line comment; and after <c>class Name</c> its lexer has no comment.
    /// Joined statements are reported rather than read as one (<c>A %% c</c> then <c>B --&gt; C</c> is <c>AB --&gt; C</c>
    /// there), unless both are bare names, which Mermaid ignores joined as it does apart.
    /// </summary>
    private readonly void Comment(ReadOnlySpan<char> keyword, int start, int comment, int lineEnd) {
        bool error;
        if (keyword is "class") {
            error = !_source[..comment].TrimEnd().EndsWith('{');
        }
        else {
            error = false;
            for (int at = lineEnd; at < _source.Length;) {
                at += at + 1 < _source.Length && _source[at] == '\r' && _source[at + 1] == '\n' ? 2 : 1;
                int newline = _source[at..].IndexOfAny('\r', '\n');
                int next = newline < 0 ? _source.Length : at + newline;
                int content = SkipSpace(at, next);
                if (content == next && next > at)
                    break; // blanks before a line break: Mermaid's newline token ends the statement
                if (content < next && !_source[content..next].StartsWith("%%")) {
                    int cut = _source[content..next].IndexOf("%%");
                    error = !DottedName(_source[start..comment]) || !DottedName(_source[content..(cut < 0 ? next : content + cut)]);
                    break;
                }
                at = next;
            }
        }
        if (error) {
            _document.Report(DiagnosticSeverity.Error, SourceLines.Trim(_source, comment, lineEnd), DiagnosticCode.UnexpectedToken, keyword is "class"
                ? "Mermaid reads no `%%` comment after `class Name`; put the comment on its own line."
                : "Mermaid's `%%` comment takes the line break with it, so this statement runs into the next one; put the comment on its own line.", default);
        }
    }

    /// <summary>Structural delimiters may share a line; members remain whole text, including semicolons.</summary>
    private void Statements(int start, int end) {
        bool closed = false;
        while (start < end) {
            Trim(ref start, ref end);
            if (start == end)
                return;
            if (_note >= 0) {
                int quote = _source[start..end].IndexOf('"');
                if (quote < 0) {
                    Statement(start, end);
                    return;
                }
                NoteLine(start, start + quote + 1);
                start += quote + 1;
                closed = true;
                continue;
            }
            if (closed && _source[start] != '}') {
                Error(start, end, DiagnosticCode.UnexpectedToken);
                return;
            }
            if (_source[start] == '}') {
                Close(start, start + 1);
                start++;
                closed = true;
                continue;
            }
            if (_body >= 0) {
                int close = _source[start..end].IndexOf('}');
                int open = _source[start..end].IndexOf('{');
                if (open >= 0 && (close < 0 || open < close)) {
                    Error(start + open, end, DiagnosticCode.UnexpectedToken);
                    return;
                }
                if (close < 0) {
                    Statement(start, end);
                    return;
                }
                int memberEnd = start + close, member = start;
                Trim(ref member, ref memberEnd);
                if (member < memberEnd)
                    Statement(member, memberEnd);
                start += close;
                continue;
            }
            int word = WordEnd(start, end);
            ReadOnlySpan<char> keyword = _source[start..word];
            // A glued opening brace is valid after the name, so read the leading keyword separately.
            if (keyword is "class" or "namespace") {
                int open = Structural(start, end, '{');
                if (open >= 0) {
                    int oldBody = _body, oldContainer = _container;
                    Statement(start, open + 1);
                    if (_body == oldBody && _container == oldContainer)
                        return;
                    start = open + 1;
                    continue;
                }
            }
            int closing = _container == _diagram ? -1 : Structural(start, end, '}');
            if (closing < 0) {
                Statement(start, end);
                return;
            }
            int statementEnd = closing;
            Trim(ref start, ref statementEnd);
            if (start < statementEnd)
                Statement(start, statementEnd);
            start = closing;
        }
    }

    private readonly int Structural(int start, int end, char token) {
        ReadOnlySpan<char> text = _source[start..end];
        int first = text.IndexOf(token);
        if (first < 0 || text[..first].IndexOfAny('"', '`') < 0)
            return first < 0 ? -1 : start + first;
        bool quoted = false, literal = false;
        for (int at = start; at < end; at++) {
            char value = _source[at];
            if (value == '`' && !quoted)
                literal = !literal;
            else if (value == '"' && !literal)
                quoted = !quoted;
            else if (!quoted && !literal && value == token)
                return at;
        }
        return -1;
    }

    /// <summary>
    /// The header keyword as Mermaid 13 lexes it (diagram-class parser/rules.ts <c>lit</c>): <c>classDiagram-v2</c>, else
    /// <c>classDiagram</c>, each not followed by a word character; what follows on its line is unexpected, so
    /// <c>classDiagram-beta</c> fails at its <c>-</c>.
    /// </summary>
    private void Header(int start, int end) {
        int word = Keyword(start, end, "classDiagram-v2") is var v2 and > 0 ? v2 : Keyword(start, end, "classDiagram");
        _diagram = _container = Add(SyntaxKind.ClassDiagram, start, _source.Length, 0,
            new ClassDiagramData { Keyword = SourceSpan.FromBounds(start, word > 0 ? word : WordEnd(start, end)) });
        if (word < 0)
            Error(start, end, DiagnosticCode.ExpectedHeader);
        else if (word != end)
            Error(SkipSpace(word, end), end, DiagnosticCode.UnexpectedToken);
    }

    /// <summary>The end of <paramref name="keyword"/> at <paramref name="start"/> when no word character follows it, else -1.</summary>
    private readonly int Keyword(int start, int end, string keyword) {
        int after = start + keyword.Length;
        return after <= end && _source[start..].StartsWith(keyword, StringComparison.Ordinal)
            && (after == end || !(char.IsAsciiLetterOrDigit(_source[after]) || _source[after] == '_')) ? after : -1;
    }

    private void Statement(int start, int end) {
        ReadOnlySpan<char> line = _source[start..end];
        if (_note >= 0) {
            NoteLine(start, end);
            return;
        }

        if (line is "}") {
            Close(start, end);
            return;
        }

        if (_body >= 0) {
            ref ClassDeclarationData body = ref Data<ClassDeclarationData>(_body);
            Member(start, end, body.Owner with { Generics = default }, _body, statement: false);
            return;
        }

        // Mermaid's `note for\b` and `note\b`: the words start a note whatever follows.
        if (Keyword(line, "note")) {
            bool targeted = Keyword(line, "note for");
            Note(start, start + (targeted ? 8 : 4), end, targeted);
            return;
        }

        int word = WordEnd(start, end);
        ReadOnlySpan<char> keyword = _source[start..word];
        if (_container != _diagram && keyword is not ("class" or "namespace")) {
            Error(start, end, DiagnosticCode.UnexpectedToken);
            return;
        }
        if (keyword is "classDef" or "style" or "cssClass" && word < end) {
            // Mermaid's class `style` takes one word token (`[A-Za-z0-9_]+`): not `N.bar`, `A-b` or `A,B`.
            int target = SkipSpace(word, end), targetEnd = WordEnd(target, end);
            if (keyword is "style" && _source[target..targetEnd].ContainsAnyExcept(StyleTargetChars)) {
                Error(target, targetEnd, DiagnosticCode.InvalidIdentifier);
                return;
            }
            // A `;` ends the statement and is no part of its last value.
            if (_source[end - 1] == ';')
                end = SourceLines.Trim(_source, start, end - 1).End;
            StyleStatements.Parse(_document, start, word, end, _container);
            return;
        }

        if (keyword is "direction" && word < end) {
            Direction(start, word, end);
            return;
        }

        if (keyword is "class") {
            Declaration(start, word, end);
            return;
        }

        if (line.StartsWith("<<")) {
            AnnotationLine(start, end);
            return;
        }

        switch (_source[start..word]) {
            case "namespace" when word < end:
                Namespace(start, word, end);
                return;
            case "click" or "callback" or "link" when word < end:
                int reported = _document.Diagnostics.Length;
                int interaction = StyleStatements.Click(_document, start, word, end, _container, literalTarget: true);
                if (interaction < 0 && _document.Diagnostics.Length > reported && UnclosedCallback(start, word, end) is >= 0 and int opener) {
                    _document.RewindDiagnostics(reported);
                    Error(opener, Math.Max(opener, end), DiagnosticCode.InvalidClick);
                }
                if (interaction >= 0) {
                    ref ClickData data = ref Data<ClickData>(interaction);
                    ReadOnlySpan<char> target = _source[data.Target.Start..data.Target.End];
                    bool literal = target.Length >= 2 && target[0] == '`' && target[^1] == '`';
                    data.Node = ClassNames.Find(_document, literal ? target[1..^1] : target, literal);
                }
                return;
        }

        if (RelationOperator(start, end, out int op, out int opEnd)) {
            Relation(start, op, opEnd, end);
            return;
        }

        MemberLine(start, end);
    }

    /// <summary>
    /// The opener of a callback Mermaid finds unclosed in the failed `click` statement <paramref name="start"/>..<paramref name="end"/>,
    /// or -1. Its lexer reads `call` then the name up to `(` and the arguments up to `)`, over line breaks; a mode that runs
    /// to the end of the text is reported at its opener (UNCLOSED_CALLBACK at `call`, UNCLOSED_CALLBACK_ARGS at `(`; diagram-class
    /// parser/base.ts unclosedMode).
    /// </summary>
    private readonly int UnclosedCallback(int start, int word, int end) {
        if (_source[start..word] is not "click")
            return -1;
        int target = SkipSpace(word, end), verb = SkipSpace(WordEnd(target, end), end);
        if (!Keyword(_source[verb..end], "call"))
            return -1;
        int open = _source[(verb + 4)..].IndexOf('(');
        if (open < 0)
            return verb;
        open += verb + 4;
        return _source[open..].Contains(')') ? -1 : open;
    }

    /// <summary>
    /// Mermaid's relation: a <c>--</c> or <c>..</c> line outside backticks and double quotes, with an optional start
    /// marker and end marker in any combination, as <c>o..</c> or <c>&lt;|..*</c>. Each marker is one of diagram-class's lexer
    /// tokens (parser/rules.ts), which it takes after blanks: <c>&lt;|</c> or <c>|&gt;</c> (extension), <c>()</c> (lollipop), <c>*</c>
    /// (composition), <c>&lt;</c> or <c>&gt;</c> (dependency) and <c>o\b</c> (aggregation), where an <c>o</c> after a word's letter is
    /// part of that word. So blanks may part a marker from its line: <c>A () -- B</c>, <c>A -- o B</c>.
    /// </summary>
    /// <summary>A letter, digit or <c>_</c>: what diagram-class's word token takes.</summary>
    private static bool Word(char character) => char.IsAsciiLetterOrDigit(character) || character == '_';

    private readonly bool RelationOperator(int start, int end, out int op, out int opEnd) {
        ReadOnlySpan<char> text = _source[start..end];
        char quote = '\0';
        for (int at = text.IndexOfAny(LineStarts); at >= 0 && at + 1 < text.Length;) {
            char character = text[at];
            if (quote != '\0') {
                if (character == quote)
                    quote = '\0';
            }
            else if (character is '`' or '"') {
                quote = character;
            }
            else if (text[at + 1] == character) {
                int left = at, right = at + 2;
                int before = left, after = right;
                while (before > 0 && text[before - 1] is ' ' or '\t')
                    before--;
                while (after < text.Length && text[after] is ' ' or '\t')
                    after++;
                if (before >= 2 && text[(before - 2)..before] is "<|" or "|>" or "()")
                    left = before - 2;
                else if (before >= 1 && (text[before - 1] is '*' or '<' or '>' || (text[before - 1] == 'o' && (before == 1 || !Word(text[before - 2])))))
                    left = before - 1;
                if (after + 2 <= text.Length && text[after..(after + 2)] is "|>" or "<|" or "()")
                    right = after + 2;
                else if (after < text.Length && (text[after] is '*' or '<' or '>' || (text[after] == 'o' && (after + 1 == text.Length || !Word(text[after + 1])))))
                    right = after + 1;
                (op, opEnd) = (start + left, start + right);
                return true;
            }
            int next = text[(at + 1)..].IndexOfAny(LineStarts);
            at = next < 0 ? -1 : at + 1 + next;
        }
        (op, opEnd) = (-1, -1);
        return false;
    }

    /// <summary>Whether <paramref name="line"/> starts with <paramref name="word"/> and jison's <c>\b</c>.</summary>
    private static bool Keyword(ReadOnlySpan<char> line, string word) =>
        line.StartsWith(word) && (line.Length == word.Length || (!char.IsAsciiLetterOrDigit(line[word.Length]) && line[word.Length] != '_'));

    /// <summary>
    /// Mermaid's label after the colon at <paramref name="colon"/>: <c>:[^:\n;]+</c>, where an entity's <c>;</c> is part of the
    /// text. Reports an empty label, or the first <c>:</c> or <c>;</c> in it.
    /// </summary>
    private readonly bool Label(int colon, int end) {
        int next = colon + 1;
        if (next >= _source.Length || _source[next] is '\r' or '\n') {
            Error(colon, next, DiagnosticCode.InvalidLabelText);
            return false;
        }
        // Mermaid cuts named `%%{…}%%` directives out before lexing, so a stop inside one is no stop. A label that has an
        // error only there is still reported, at that stop, as before.
        int hidden = -1;
        for (int at = next; at < end; at++) {
            if (_source[at..end].IndexOfAny(LabelStops) is var stop and >= 0)
                at += stop;
            else
                break;
            if (Directive(next, at) is > 0 and int cut) {
                hidden = hidden < 0 && _source[at] != '#' ? at : hidden;
                at = cut - 1;
                continue;
            }
            if (_source[at] != '#') {
                // An empty label is no label token: Mermaid finds its `:` alone (`:[^:\n;]+` takes one character at least).
                Error(at == next ? colon : at, end, DiagnosticCode.UnexpectedToken);
                return false;
            }
            int word = at + 1;
            while (word < end && (char.IsAsciiLetterOrDigit(_source[word]) || _source[word] == '_'))
                word++;
            if (word > at + 1 && word < end && _source[word] == ';')
                at = word;
        }
        if (hidden < 0)
            return true;
        Error(hidden, end, DiagnosticCode.UnexpectedToken);
        return false;
    }

    /// <summary>The end of a named <c>%%{…}%%</c> directive that starts at or after <paramref name="from"/> and holds <paramref name="at"/>, or -1.</summary>
    private readonly int Directive(int from, int at) {
        var closes = new DirectiveCloses();
        for (int directive = _source[from..at].IndexOf("%%{"); directive >= 0;) {
            int cut = Preamble.InlineDirectiveEnd(_source, from + directive, ref closes);
            if (cut > at)
                return cut;
            from += directive + 3;
            directive = _source[from..at].IndexOf("%%{");
        }
        return -1;
    }

    private readonly ref T Data<T>(int row) where T : struct => ref _document.Table<T>().Items[_document.Row(row).Payload];

    // ----- classes -----

    /// <summary>
    /// The class row for an id, creating it in the open namespace on first mention. The <paramref name="lollipop"/> end of a
    /// relation names an interface, so it does not make the row a class.
    /// </summary>
    private readonly int Mention(SourceSpan id, bool lollipop) {
        int row = ClassNames.Find(_document, id);
        if (row >= 0) {
            if (lollipop)
                return row;
            ref ClassNodeData data = ref Data<ClassNodeData>(row);
            if (!data.IsClass)
                data.Class = id;
            if (_container != _diagram && _document.Row(row).Parent != _container)
                _document.Reparent(row, _container);
            return row;
        }

        row = Add(SyntaxKind.ClassNode, id.Start, id.End, _container, new ClassNodeData { Id = id, Class = lollipop ? default : id });
        _document.AddId(id, row);
        if (ClassNames.HasSpace(_document.Text(id)))
            _document.Table<ClassNames.SpacedName>().Items.Add(new() { Row = row });
        return row;
    }

    private const string UnclosedName = "Unclosed name: this backtick has no closing backtick, so the name runs to the end of the text. Add a backtick to close it.";

    /// <summary>Reads a source reference and optionally mentions its class; ignored bare references retain spans without defining one.</summary>
    private readonly bool Reference(int start, int end, int statementStart, int statementEnd, out ClassReference reference, bool mention = true, bool lollipop = false) {
        reference = default;
        Trim(ref start, ref end);
        int idEnd = end;
        SourceSpan generics = default;
        int tilde = Find(start, end, "~");
        if (tilde >= 0) {
            idEnd = start + tilde;
            if (_source[end - 1] != '~' || start + tilde == end - 1) {
                Error(start + tilde, end, DiagnosticCode.UnbalancedBracket);
                return false;
            }

            // As in Mermaid, a generic type is one `~T~` group that ends the name: `A~B~C~` stops at `C`.
            int nested = _source[(idEnd + 1)..(end - 1)].IndexOf('~');
            if (nested >= 0) {
                Error(idEnd + 2 + nested, end, DiagnosticCode.UnexpectedToken);
                return false;
            }

            generics = SourceSpan.FromBounds(idEnd + 1, end - 1);
        }

        // `Any text` in backticks is a name.
        if (idEnd - start > 2 && _source[start] == '`' && _source[idEnd - 1] == '`' && !_source[(start + 1)..(idEnd - 1)].Contains('`')) {
            var name = SourceSpan.FromBounds(start + 1, idEnd - 1);
            reference = new ClassReference { Row = mention ? Mention(name, lollipop) : -1, Id = name, Generics = generics };
            return true;
        }

        // Mermaid's class names join words with `.` (`N.bar` is one name, not a namespace member), and a backticked
        // part may end them: `N.`x y`` is the class `N.x y` (ClassNames reads the id).
        int open = idEnd - start > 3 && _source[idEnd - 1] == '`' ? _source[start..(idEnd - 1)].LastIndexOf('`') : -1;
        if (open > 0 && start + open + 1 < idEnd - 1 && _source[start..(start + open)].TrimEnd() is [.. var words, '.'] && DottedName(words)) {
            var mixed = SourceSpan.FromBounds(start, idEnd);
            reference = new ClassReference { Row = mention ? Mention(mixed, lollipop) : -1, Id = mixed, Generics = generics };
            return true;
        }

        // A backtick never closed runs the name to the end of the text in Mermaid 13, with a warning. Only a name that ends
        // the text is read so: one with lines after it would take them into the name.
        if (idEnd == end && end - start > 1 && _source[start] == '`' && _source[end..].IsWhiteSpace() && !_source[(start + 1)..end].Contains('`')) {
            _document.Report(DiagnosticSeverity.Warning, SourceSpan.FromBounds(start, start + 1), DiagnosticCode.UnterminatedString, UnclosedName, default);
            var name = SourceSpan.FromBounds(start + 1, end);
            reference = new ClassReference { Row = mention ? Mention(name, lollipop) : -1, Id = name, Generics = generics };
            return true;
        }

        if (!DottedName(_source[start..idEnd])) {
            if (start == idEnd)
                Error(statementStart, statementEnd, DiagnosticCode.InvalidIdentifier);
            else
                Error(NameError(start, idEnd), idEnd, DiagnosticCode.InvalidIdentifier);
            return false;
        }

        var id = SourceSpan.FromBounds(start, idEnd);
        reference = new ClassReference { Row = mention ? Mention(id, lollipop) : -1, Id = id, Generics = generics };
        return true;
    }

    /// <summary>Words, blanks inside them ignored, joined by single dots: <c>N.bar</c>, not <c>.bar</c>, <c>N.</c> or <c>N..bar</c>.</summary>
    private static bool DottedName(ReadOnlySpan<char> name) {
        bool any = false;
        foreach (char value in name) {
            if (char.IsWhiteSpace(value))
                continue;
            if (value == '.') {
                if (!any)
                    return false;
                any = false;
                continue;
            }
            if (!char.IsLetterOrDigit(value) && value is not ('_' or '-'))
                return false;
            any = true;
        }
        return any;
    }

    /// <summary>
    /// Where <see cref="DottedName"/> fails in <paramref name="start"/>..<paramref name="end"/>: Mermaid's class name ends at the
    /// first character no name token takes, or at a `.` that follows no word, and the parser reports the token there.
    /// </summary>
    private readonly int NameError(int start, int end) {
        bool any = false;
        for (int at = start; at < end; at++) {
            char value = _source[at];
            if (char.IsWhiteSpace(value))
                continue;
            if (value == '.' ? !any : !char.IsLetterOrDigit(value) && value is not ('_' or '-'))
                return at;
            any = value != '.';
        }
        return start;
    }

    /// <summary>
    /// Where Mermaid 13 fails a dotted namespace name in <paramref name="name"/>..<paramref name="nameEnd"/>: at a character
    /// no name starts with, at a <c>..</c>, or after a <c>.</c> that no word follows, at the next token (the <c>{</c> of
    /// <c>namespace A. {</c>).
    /// </summary>
    private readonly int NamespaceNameError(int name, int nameEnd, int end) {
        int at = name;
        for (bool word = false; at < nameEnd; at++) {
            char value = _source[at];
            if (char.IsAsciiLetterOrDigit(value) || value is '_' or '-') {
                word = true;
                continue;
            }
            if (value != '.' || !word)
                return at;
            if (at + 1 < nameEnd && _source[at + 1] == '.')
                return at;
            if (at + 1 >= nameEnd || !(char.IsAsciiLetterOrDigit(_source[at + 1]) || _source[at + 1] == '_'))
                return SkipSpace(at + 1, end);
        }
        return name;
    }

    /// <summary>Splits a trailing <c>:::name</c> off a trimmed range; returns the name's start or -1.</summary>
    private readonly int ClassSuffix(int start, ref int end) {
        int classes = _source[start..end].LastIndexOf(":::");
        if (classes < 0 || _source[(start + classes)..end].Contains(']'))
            return -1;
        int name = start + classes + 3;
        if (!SyntaxReader.DiagramIdentifier(_source[name..end])) {
            Error(name == end ? start + classes : name, end, DiagnosticCode.InvalidIdentifier);
            return -2;
        }

        end = start + classes;
        return name;
    }

    private readonly void ClassRef(int parent, int owner, int name, int end) {
        if (name >= 0)
            StyleStatements.ClassRef(_document, SourceSpan.FromBounds(name, end), parent, owner);
    }

    private void Declaration(int start, int word, int end) {
        int position = SkipSpace(word, end);
        int restEnd = end;
        bool body = _source[position..restEnd].EndsWith('{');
        if (body) {
            restEnd--;
            Trim(ref position, ref restEnd);
        }

        int annotation = -1;
        int annotationEnd = restEnd;
        SourceSpan annotationName = default;
        if (_source[position..restEnd].EndsWith(">>")) {
            int open = _source[position..restEnd].LastIndexOf("<<");
            if (open >= 0) {
                annotation = position + open;
                int name = annotation + 2, nameEnd = restEnd - 2;
                Trim(ref name, ref nameEnd);
                if (!SyntaxReader.DiagramIdentifier(_source[name..nameEnd])) {
                    Error(annotation, restEnd, DiagnosticCode.InvalidIdentifier);
                    return;
                }
                annotationName = SourceSpan.FromBounds(name, nameEnd);
                restEnd = annotation;
                Trim(ref position, ref restEnd);
            }
        }

        int classEnd = restEnd;
        int className = ClassSuffix(position, ref restEnd);
        if (className == -2)
            return;
        if (annotation >= 0 && className >= 0) {
            Error(annotation, annotationEnd, DiagnosticCode.UnexpectedToken);
            return;
        }
        Trim(ref position, ref restEnd);
        SourceSpan label = default;
        int bracket = Find(position, restEnd, "[");
        if (bracket >= 0) {
            if (_source[restEnd - 1] != ']') {
                Error(LabelError(position + bracket, restEnd), restEnd, DiagnosticCode.UnbalancedBracket);
                return;
            }

            label = SourceSpan.FromBounds(position + bracket + 1, restEnd - 1);
            restEnd = position + bracket;
        }

        if (!Reference(position, restEnd, start, end, out ClassReference owner))
            return;
        int row = Add(SyntaxKind.ClassDeclaration, start, end, _container, new ClassDeclarationData {
            Owner = owner,
            Label = label,
            HasLabel = bracket >= 0,
            Body = body,
        });
        ClassRef(row, owner.Row, className, classEnd);
        if (annotation >= 0)
            Add(SyntaxKind.ClassAnnotation, annotation, annotationEnd, row, new ClassAnnotationData { Owner = owner, Name = annotationName });
        if (body)
            (_body, _bodyOpen) = (row, end - 1);
    }

    private readonly void AnnotationLine(int start, int end) {
        if (_container != _diagram) {
            Error(start, end, DiagnosticCode.UnexpectedToken);
            return;
        }
        int close = _source[start..end].IndexOf(">>");
        int name = start + 2, nameEnd = start + Math.Max(close, 2);
        Trim(ref name, ref nameEnd);
        if (close < 2 || !SyntaxReader.DiagramIdentifier(_source[name..nameEnd])) {
            Error(start, close < 2 ? end : start + close + 2, DiagnosticCode.InvalidIdentifier);
            return;
        }

        if (!Reference(start + close + 2, end, start, end, out ClassReference owner, mention: false))
            return;
        int ownerRow = ClassNames.Find(_document, owner.Id);
        if (ownerRow < 0 || !Data<ClassNodeData>(ownerRow).IsClass) {
            Error(owner.Id.Start, owner.Id.End, DiagnosticCode.UnexpectedToken);
            return;
        }
        owner.Row = ownerRow;
        Add(SyntaxKind.ClassAnnotation, start, end, _container, new ClassAnnotationData { Owner = owner, Name = SourceSpan.FromBounds(name, nameEnd) });
    }

    private readonly void MemberLine(int start, int end) {
        int colon = Colon(start, end);
        int idEnd = colon < 0 ? end : colon;
        Trim(ref start, ref idEnd);
        // A bare name declares nothing; Mermaid takes `:::name` only after `class Name`.
        bool bare = colon < 0;
        if (TrailingKeyword(start, idEnd) is >= 0 and int keyword) {
            Error(keyword, end, DiagnosticCode.UnexpectedToken);
            return;
        }
        if (!Reference(start, idEnd, start, end, out ClassReference owner, mention: !bare))
            return;
        if (bare) {
            Add(SyntaxKind.ClassReferenceStatement, start, end, _container,
                new ClassReferenceStatementData { Name = owner.Id, Generics = owner.Generics });
            if (_container != _diagram)
                Error(start, end, DiagnosticCode.UnexpectedToken);
            return;
        }

        if (!Label(colon, end))
            return;
        int text = colon + 1;
        int textEnd = end;
        Trim(ref text, ref textEnd);
        Member(start, end, owner, _container, statement: true, text, textEnd);
    }

    /// <summary>
    /// Where a keyword token of Mermaid's class lexer (rules.ts) starts after the first word of the name
    /// <paramref name="start"/>..<paramref name="end"/>, or -1. The lexer takes <c>class</c>, <c>style</c>, <c>note</c> and the like
    /// wherever a word starts, so the name statement ends before it and a line break must follow. Its <c>.*direction\s+XX</c>
    /// rule takes a whole line, but a regex <c>.</c> stops at U+2028 and U+2029: past one of them the direction is a token of its own.
    /// </summary>
    private readonly int TrailingKeyword(int start, int end) {
        bool literal = false;
        for (int at = start; at < end; at++) {
            char character = _source[at];
            if (character == '`')
                literal = !literal;
            if (literal || at == start || !char.IsAsciiLetter(character) || Word(_source[at - 1]) || _source[at - 1] == '`')
                continue;
            int wordEnd = at;
            while (wordEnd < end && Word(_source[wordEnd]))
                wordEnd++;
            if (_source[at..wordEnd] is "class" or "style" or "classDef" or "cssClass" or "namespace" or "note" or "click" or "link"
                or "callback" or "href" or "classDiagram") {
                return at;
            }

            at = wordEnd - 1;
        }
        int separator = _source[start..end].IndexOfAny('\u2028', '\u2029');
        if (separator < 0)
            return -1;
        int segment = SkipSpace(start + separator + 1, end);
        ReadOnlySpan<char> rest = _source[segment..end];
        for (int found = rest.IndexOf("direction", StringComparison.Ordinal); found >= 0;) {
            int value = found + 9;
            if (value < rest.Length && char.IsWhiteSpace(rest[value])) {
                while (value < rest.Length && char.IsWhiteSpace(rest[value]))
                    value++;
                if (rest[value..] is ['T', 'B', ..] or ['B', 'T', ..] or ['R', 'L', ..] or ['L', 'R', ..])
                    return segment;
            }
            int next = rest[value..].IndexOf("direction", StringComparison.Ordinal);
            found = next < 0 ? -1 : value + next;
        }
        return -1;
    }

    /// <summary>A member or annotation written in a body (the whole line) or after <c>Class :</c>.</summary>
    private readonly void Member(int start, int end, ClassReference owner, int parent, bool statement, int text = -1, int textEnd = -1) {
        if (text < 0) {
            text = start;
            textEnd = end;
        }

        ReadOnlySpan<char> value = _source[text..textEnd];
        if (value.StartsWith("<<") && value.EndsWith(">>")) {
            Add(SyntaxKind.ClassAnnotation, start, end, parent, new ClassAnnotationData { Owner = owner, Name = SourceSpan.FromBounds(text + 2, textEnd - 2) });
            return;
        }

        var data = new ClassMemberData { Owner = owner, Text = SourceSpan.FromBounds(text, textEnd), Statement = statement };
        int name = text;
        int nameEnd = textEnd;
        if (name < nameEnd) {
            data.Visibility = _source[name] switch {
                '+' => ClassMemberVisibility.Public,
                '-' => ClassMemberVisibility.Private,
                '#' => ClassMemberVisibility.Protected,
                '~' => ClassMemberVisibility.Package,
                _ => ClassMemberVisibility.None,
            };
            if (data.Visibility != ClassMemberVisibility.None)
                name++;
        }

        if (nameEnd > name && _source[nameEnd - 1] is '$' or '*') {
            data.Classifier = _source[nameEnd - 1] == '$' ? ClassMemberClassifier.Static : ClassMemberClassifier.Abstract;
            nameEnd--;
        }

        int open = _source[name..nameEnd].IndexOf('(');
        int close = open < 0 ? -1 : _source[name..nameEnd].LastIndexOf(')');
        if (open >= 0 && close > open) {
            data.Kind = ClassMemberKind.Method;
            int parameters = name + open + 1;
            int returnType = name + close + 1;
            if (data.Classifier == ClassMemberClassifier.None && returnType < nameEnd && _source[returnType] is '$' or '*') {
                data.Classifier = _source[returnType] == '$' ? ClassMemberClassifier.Static : ClassMemberClassifier.Abstract;
                returnType++;
            }

            int returnEnd = nameEnd;
            Trim(ref returnType, ref returnEnd);
            data.Parameters = SourceSpan.FromBounds(parameters, name + close);
            data.ReturnType = SourceSpan.FromBounds(returnType, returnEnd);
            nameEnd = name + open;
        }

        Trim(ref name, ref nameEnd);
        data.Name = SourceSpan.FromBounds(name, nameEnd);
        Add(SyntaxKind.ClassMember, start, end, parent, data);
    }

    // ----- relations -----

    private readonly void Relation(int start, int op, int opEnd, int end) {
        // The label's `:` comes after the target's quoted multiplicity, which may hold one (`"fa:fa-bell 1"`).
        int labelFrom = SkipSpace(opEnd, end);
        if (labelFrom < end && _source[labelFrom] == '"' && _source[(labelFrom + 1)..end].IndexOf('"') is >= 0 and int quoteEnd)
            labelFrom += quoteEnd + 2;
        else
            labelFrom = opEnd;
        int colon = Find(labelFrom, end, ":");
        if (colon >= 0)
            colon += labelFrom - opEnd;
        if (colon >= 0 && !Label(opEnd + colon, end))
            return;
        int right = opEnd;
        int rightEnd = colon < 0 ? end : opEnd + colon;
        Trim(ref right, ref rightEnd);
        int left = start;
        int leftEnd = op;
        Trim(ref left, ref leftEnd);
        SourceSpan fromCardinality = default;
        SourceSpan toCardinality = default;
        int fromQuote = _source[left..leftEnd].IndexOf('"');
        if (fromQuote >= 0) {
            if (leftEnd - left < 2 || _source[leftEnd - 1] != '"' || left + fromQuote == leftEnd - 1) {
                Error(left + fromQuote, leftEnd, DiagnosticCode.UnterminatedString);
                return;
            }

            fromCardinality = SourceSpan.FromBounds(left + fromQuote + 1, leftEnd - 1);
            leftEnd = left + fromQuote;
        }

        if (right < rightEnd && _source[right] == '"') {
            int close = _source[(right + 1)..rightEnd].IndexOf('"');
            if (close < 0) {
                Error(right, rightEnd, DiagnosticCode.UnterminatedString);
                return;
            }

            toCardinality = SourceSpan.FromBounds(right + 1, right + 1 + close);
            right += close + 2;
        }

        ReadOnlySpan<char> text = _source[op..opEnd];
        ClassRelationEnd fromEnd = text.StartsWith("<|") || text.StartsWith("|>") ? ClassRelationEnd.Inheritance
            : text.StartsWith("()") ? ClassRelationEnd.Lollipop
            : text[0] switch { '*' => ClassRelationEnd.Composition, 'o' => ClassRelationEnd.Aggregation, '<' or '>' => ClassRelationEnd.Arrow, _ => ClassRelationEnd.None };
        ClassRelationEnd toEnd = text.EndsWith("|>") || text.EndsWith("<|") ? ClassRelationEnd.Inheritance
            : text.EndsWith("()") ? ClassRelationEnd.Lollipop
            : text[^1] switch { '*' => ClassRelationEnd.Composition, 'o' => ClassRelationEnd.Aggregation, '<' or '>' => ClassRelationEnd.Arrow, _ => ClassRelationEnd.None };
        if (!Reference(left, leftEnd, start, end, out ClassReference from, lollipop: fromEnd == ClassRelationEnd.Lollipop && toEnd == ClassRelationEnd.None)
            || !Reference(right, rightEnd, start, end, out ClassReference to, lollipop: toEnd == ClassRelationEnd.Lollipop && fromEnd == ClassRelationEnd.None)) {
            return;
        }

        int label = colon < 0 ? end : opEnd + colon + 1;
        int labelEnd = end;
        Trim(ref label, ref labelEnd);
        Add(SyntaxKind.ClassRelation, start, end, _container, new ClassRelationData {
            From = from,
            To = to,
            Operator = SourceSpan.FromBounds(op, opEnd),
            FromCardinality = fromCardinality,
            ToCardinality = toCardinality,
            Label = SourceSpan.FromBounds(label, labelEnd),
            FromEnd = fromEnd,
            ToEnd = toEnd,
            Line = text.Contains("..", StringComparison.Ordinal) ? ClassLineStyle.Dashed : ClassLineStyle.Solid,
        });
    }

    // ----- blocks -----

    private void Close(int start, int end) {
        if (_body >= 0) {
            ref SyntaxRow body = ref _document.Row(_body);
            body.Span = SourceSpan.FromBounds(body.Span.Start, end);
            _body = -1;
            return;
        }

        ref PooledBuffer<int> namespaces = ref Namespaces;
        if (namespaces.Count == 0) {
            Error(start, end, DiagnosticCode.UnmatchedEnd);
            return;
        }

        ref SyntaxRow row = ref _document.Row(namespaces[namespaces.Count - 1]);
        row.Span = SourceSpan.FromBounds(row.Span.Start, end);
        bool populated = false;
        for (int child = row.FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
            if (_document.Row(child).Kind is SyntaxKind.ClassDeclaration or SyntaxKind.ClassNote or SyntaxKind.ClassNamespace) {
                populated = true;
                break;
            }
        }
        if (!populated && !Data<ClassNamespaceData>(_container).InvalidBody)
            Error(start, end, DiagnosticCode.UnexpectedToken);
        namespaces.RemoveLast();
        _container = namespaces.Count == 0 ? _diagram : namespaces[namespaces.Count - 1];
    }

    /// <summary>
    /// Where Mermaid 13 fails a <c>["label"]</c> opened at <paramref name="bracket"/> with no <c>]</c> before
    /// <paramref name="end"/>: at what stands in place of the quoted text, at a quote left open, else after the text, where
    /// the <c>]</c> should be.
    /// </summary>
    private readonly int LabelError(int bracket, int end) {
        int at = SkipSpace(bracket + 1, end);
        if (at >= end || _source[at] != '"')
            return at;
        int close = _source[(at + 1)..end].IndexOf('"');
        return close < 0 ? at : SkipSpace(at + close + 2, end);
    }

    private void Namespace(int start, int word, int end) {
        int name = SkipSpace(word, end);
        int nameEnd = end;
        if (_source[nameEnd - 1] != '{') {
            Error(start, end, DiagnosticCode.InvalidSubgraph);
            return;
        }

        nameEnd--;
        Trim(ref name, ref nameEnd);
        SourceSpan label = default;
        int bracket = Find(name, nameEnd, "[");
        if (bracket >= 0) {
            int value = name + bracket + 1, valueEnd = nameEnd - 1;
            if (_source[nameEnd - 1] != ']') {
                Error(LabelError(name + bracket, end), end, DiagnosticCode.UnbalancedBracket);
                return;
            }
            Trim(ref value, ref valueEnd);
            if (valueEnd - value < 3 || _source[value] != '"' || _source[valueEnd - 1] != '"' || _source[(value + 1)..(valueEnd - 1)].Contains('"')) {
                Error(name + bracket, nameEnd, DiagnosticCode.InvalidLabelText);
                return;
            }
            label = SourceSpan.FromBounds(value, valueEnd);
            nameEnd = name + bracket;
            Trim(ref name, ref nameEnd);
        }
        bool literal = nameEnd - name > 2 && _source[name] == '`' && _source[nameEnd - 1] == '`'
            && !_source[(name + 1)..(nameEnd - 1)].Contains('`');
        if (literal) {
            (name, nameEnd) = (name + 1, nameEnd - 1);
        }
        else if (!DottedName(_source[name..nameEnd])) {
            int at = name == nameEnd ? start : NamespaceNameError(name, nameEnd, end);
            Error(at, name == nameEnd ? end : Math.Max(nameEnd, Math.Min(at + 1, end)), DiagnosticCode.InvalidIdentifier);
            return;
        }

        int row = Add(SyntaxKind.ClassNamespace, start, end, _container, new ClassNamespaceData { Name = SourceSpan.FromBounds(name, nameEnd), Label = label });
        Namespaces.Add(row);
        _container = row;
    }

    // ----- notes, direction, styles and interactions -----

    private void Note(int start, int position, int end, bool targeted) {
        int keywordEnd = position;
        position = SkipSpace(position, end);
        int quote = _source[position..end].IndexOf('"');
        if (!targeted && quote != 0) {
            // Mermaid expects the string token after `note` and reports the token found there (parser.ts str).
            int found = NextToken(keywordEnd, end);
            Error(found, Math.Max(found, end), DiagnosticCode.InvalidNote);
            return;
        }
        int target = position;
        int targetEnd = position + Math.Max(quote, 0);
        Trim(ref target, ref targetEnd);
        SourceSpan named = default;
        if (targeted) {
            if (quote < 1) {
                Error(start, end, DiagnosticCode.InvalidNote);
                return;
            }
            if (!Reference(target, targetEnd, start, end, out ClassReference reference, mention: false))
                return;
            // Mermaid looks a note's class up by the name as written, so `note for A~T~` finds none.
            named = reference.Generics.IsEmpty ? reference.Id : SourceSpan.FromBounds(target, targetEnd);
        }

        int text = position + quote + 1;
        bool single = end > text && _source[end - 1] == '"';
        int row = Add(SyntaxKind.ClassNote, start, end, _container, new ClassNoteData {
            Target = named,
            Text = SourceSpan.FromBounds(text, single ? end - 1 : end),
            Block = !single || _source[text..end].ContainsAny('\r', '\n'),
        });
        if (!single)
            _note = row;
    }

    private void NoteLine(int start, int end) {
        ref SyntaxRow row = ref _document.Row(_note);
        row.Span = SourceSpan.FromBounds(row.Span.Start, end);
        ref ClassNoteData data = ref Data<ClassNoteData>(_note);
        bool last = _source[end - 1] == '"';
        data.Text = SourceSpan.FromBounds(data.Text.Start, last ? end - 1 : end);
        if (last)
            _note = -1;
    }

    private readonly void Direction(int start, int word, int end) {
        int value = SkipSpace(word, end);
        DiagramDirection? direction = _source[value..end] switch {
            "TD" => DiagramDirection.TopToBottom,
            "TB" => DiagramDirection.TopToBottom,
            "BT" => DiagramDirection.BottomToTop,
            "LR" => DiagramDirection.LeftToRight,
            "RL" => DiagramDirection.RightToLeft,
            _ => null,
        };
        if (direction is not { } known) {
            Error(value, end, DiagnosticCode.InvalidDirection);
            return;
        }

        Add(SyntaxKind.ClassDirection, start, end, _container, new ClassDirectionData { Value = SourceSpan.FromBounds(value, end), Direction = known });
    }

    // ----- scanning -----

    /// <summary>The first <c>:</c> that is not part of a <c>:::</c> class reference, or -1.</summary>
    /// <summary>The first <paramref name="token"/> that is not inside a backtick name, from <paramref name="start"/>; or -1.</summary>
    private readonly int Find(int start, int end, ReadOnlySpan<char> token) {
        ReadOnlySpan<char> text = _source[start..end];
        int at = text.IndexOf(token);
        if (at < 0 || !text[..at].Contains('`'))
            return at;
        bool quoted = false;
        for (int i = 0; i + token.Length <= text.Length; i++) {
            if (text[i] == '`')
                quoted = !quoted;
            else if (!quoted && text[i..].StartsWith(token))
                return i;
        }

        return -1;
    }

    private readonly int Colon(int start, int end) {
        for (int i = start; i < end; i++) {
            if (_source[i] == '`' && _source[(i + 1)..end].IndexOf('`') is >= 0 and int close) {
                i += close + 1;
                continue;
            }

            if (_source[i] != ':')
                continue;
            if (i + 2 < end && _source[i + 1] == ':' && _source[i + 2] == ':') {
                i += 2;
                continue;
            }

            return i;
        }

        return -1;
    }

    /// <summary>
    /// Where Mermaid's class lexer starts the token after <paramref name="at"/> on the statement that ends at
    /// <paramref name="end"/>: past the blanks, except that its newline token (`\s*\n`, rules.ts) takes the blanks before a
    /// line break, and the end of the text is the end-of-file token.
    /// </summary>
    private readonly int NextToken(int at, int end) {
        int next = SkipSpace(at, end);
        if (next < end)
            return next;
        int lineBreak = end;
        while (lineBreak < _source.Length && _source[lineBreak] is not '\n' && JavaScriptWhitespace.IsSpace(_source[lineBreak]))
            lineBreak++;
        return lineBreak < _source.Length && _source[lineBreak] == '\n' ? at : _source.Length;
    }

    private readonly int WordEnd(int start, int end) {
        while (start < end && !char.IsWhiteSpace(_source[start]))
            start++;
        return start;
    }

    private readonly int SkipSpace(int start, int end) {
        while (start < end && char.IsWhiteSpace(_source[start]))
            start++;
        return start;
    }

    private readonly void Trim(ref int start, ref int end) {
        while (start < end && char.IsWhiteSpace(_source[start]))
            start++;
        while (end > start && char.IsWhiteSpace(_source[end - 1]))
            end--;
    }
}
