using Diagramma.Mermaid.Diagrams.Flowchart;

namespace Diagramma.Mermaid.Diagrams.Usecase;

/// <summary>
/// Statement parser for use case diagrams: one to a line, but for Markdown strings, metadata, JSON and boundaries. A malformed
/// statement reports one diagnostic and parsing resumes at the next line.
/// </summary>
internal ref struct UsecaseSyntaxParser {
    private static readonly System.Buffers.SearchValues<char> s_delimiters = System.Buffers.SearchValues.Create("()[]{}\"'");
    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private int _diagram, _boundary, _at;
    private int _directiveFrom = -1, _directiveClose = -1;
    private int _failAt = -1; // where a statement that failed went wrong, when it is not its start

    private UsecaseSyntaxParser(MermaidDocument document) {
        _document = document;
        _source = document.SourceText;
        _at = document.BodyStart;
        _diagram = _boundary = -1;
    }

    internal static bool IsKeyword(ReadOnlySpan<char> word) => word is "usecase" or "usecase-beta";

    internal static void Parse(MermaidDocument document) {
        var parser = new UsecaseSyntaxParser(document);
        parser.Run();
    }

    private readonly int Add<T>(SyntaxKind kind, int start, int parent, in T data) where T : struct => _document.AddRow(kind, SourceSpan.FromBounds(start, _at), parent, _document.Table<T>().Items.Add(data));

    private readonly ref T Data<T>(int row) where T : struct => ref _document.Table<T>().Items[_document.Row(row).Payload];

    private readonly void End(int row) => _document.Row(row).Span = SourceSpan.FromBounds(_document.Row(row).Span.Start, _at);

    private readonly bool Done => _at >= _source.Length;

    private readonly char Here => _at < _source.Length ? _source[_at] : '\n';

    private readonly bool LineEnd => Done || _source[_at] is '\n' or '\r';

    private void Space() {
        while (!Done && _source[_at] is ' ' or '\t')
            _at++;
    }

    private bool Eat(string token) {
        if (Done || !_source[_at..].StartsWith(token))
            return false;
        _at += token.Length;
        return true;
    }

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    private SourceSpan Word() {
        int start = _at;
        while (!Done && IsWord(_source[_at]))
            _at++;
        return SourceSpan.FromBounds(start, _at);
    }

    /// <summary>
    /// Where Mermaid reports a statement that failed at <paramref name="failAt"/>: at its start when the second token is
    /// neither a word nor an unclosed string (no statement starts that way, so the parser could not choose one), else there.
    /// </summary>
    private static int NoViableStart(ReadOnlySpan<char> source, int from, int failAt, int line) {
        int p = from;
        if (p < line && IsWord(source[p])) {
            while (p < line && IsWord(source[p]))
                p++;
        } else if (p < line) {
            int close = source[p] is '"' or '\'' ? source[(p + 1)..line].IndexOf(source[p]) : -1;
            p += close < 0 ? 1 : close + 2;
        }

        while (p < line && source[p] is ' ' or '\t')
            p++;
        int end = p;
        if (p < line && char.IsAsciiLetter(source[p]))
            return failAt;
        if (p < line && source[p] is '"' or '\'') {
            int close = source[(p + 1)..line].IndexOf(source[p]);
            if (close < 0)
                return failAt; // an unclosed string: Mermaid's lexer reports it there
            end = p + close + 2;
        } else {
            while (end < line && !char.IsAsciiLetter(source[end]) && source[end] is not (' ' or '\t'))
                end++;
        }

        return failAt <= end ? from : failAt;
    }

    private readonly int LineStop() {
        int end = Done ? -1 : _source[_at..].IndexOfAny('\r', '\n');
        return end < 0 ? _source.Length : _at + end;
    }

    private void Run() {
        int sorted = _document.Diagnostics.Length;
        int start = _at;
        while (!Done && !char.IsWhiteSpace(_source[_at]) && !_source[_at..].StartsWith("%%{"))
            _at++;
        if (!IsKeyword(_source[start.._at])) {
            _document.Error(SourceSpan.FromBounds(start, _at), DiagnosticCode.ExpectedHeader);
            return;
        }
        _diagram = _document.AddRow(SyntaxKind.UsecaseDiagram, SourceSpan.FromBounds(start, _source.Length), 0, -1);
        // Directives after the header are cut before lexing.
        while (true) {
            Space();
            if (Done || !_source[_at..].StartsWith("%%{") || Preamble.InlineDirective(_document, _at) is not (var next and > 0))
                break;
            _at = next;
        }
        if (!LineEnd)
            _document.Error(SourceLines.Trim(_source, _at, LineStop()), DiagnosticCode.UnexpectedToken);
        _at = LineStop();
        while (!Done) {
            while (!Done && char.IsWhiteSpace(_source[_at]))
                _at++;
            if (Done)
                break;
            if (Preamble.TryStatement(_document, _at, ref _at))
                continue;
            if (_source[_at..].StartsWith("%%")) {
                _at = LineStop();
                continue;
            }
            int from = _at, rows = _document.NodeCount;
            DiagnosticCode code = Statement(from);
            Space();
            if (code == DiagnosticCode.None && !LineEnd)
                code = DiagnosticCode.UnexpectedToken;
            if (code != DiagnosticCode.None) {
                // Mermaid reports at the token that did not fit: where the statement stopped reading, unless it said otherwise.
                int failAt = _failAt, stopped = _at;
                int stop = LineStop();
                _at = Math.Min(from, _source.Length);
                int line = LineStop();
                SourceSpan statement = SourceLines.Trim(_source, from, line);
                // A directive in the line is cut before lexing, an unclosed one to the word after its name and the blanks behind
                // it: Mermaid fails at what follows it.
                DirectiveCloses closes = default;
                for (int searchFrom = -1, close = -1; failAt < 0 && stopped < line
                    && (DirectiveEnd(_source, stopped, ref searchFrom, ref close) is var closed and > 0 ? closed : Preamble.InlineDirectiveEnd(_source, stopped, ref closes)) is var cutEnd and > 0;) {
                    stopped = cutEnd;
                    while (stopped < line && _source[stopped] is ' ' or '\t')
                        stopped++;
                    if (DirectiveEnd(_source, stopped, ref searchFrom, ref close) < 0)
                        failAt = stopped;
                }
                if (failAt < 0)
                    failAt = NoViableStart(_source, from, Math.Clamp(stopped, from, Math.Max(from, line)), line);
                var failed = SourceSpan.FromBounds(failAt, Math.Max(failAt, statement.End));
                if (code == DiagnosticCode.InvalidLink)
                    _document.Report(DiagnosticSeverity.Error, failed, code, LinkExpected, default);
                else
                    _document.Error(failed, code);
                _failAt = -1;
                // Mermaid's recovery drops what a failed statement declared, so the model checks do not see it; an opened
                // boundary stays open.
                for (int row = rows; row < _document.NodeCount; row++) {
                    if (row != _boundary && _document.Row(row).Parent is var parent and >= 0 && parent < rows)
                        _document.Detach(row);
                }
                _at = Math.Max(stop, line);
            }
        }
        // Mermaid 13 builds the model of what it read, syntax errors or not, and reports this type's diagnostics in source
        // order. It has no unclosed boundary of its own: the missing `end` fails at the end of the text (diagram-usecase
        // parser.ts unclosedBoundary reports the end-of-text token), so that error stays after the others.
        UsecaseBuilder.Check(_document, _diagram);
        _document.SortDiagnostics(sorted);
        if (_boundary >= 0)
            _document.Error(new SourceSpan(_source.TrimEnd("\r\n \t").Length, 0), DiagnosticCode.UnclosedBlock);
    }

    private DiagnosticCode Statement(int start) {
        int word = start;
        while (word < _source.Length && IsWord(_source[word]))
            word++;
        ReadOnlySpan<char> keyword = _source[start..word];
        // Mermaid's lexer takes `o--` and `x--` as a backward arrow wherever a token starts, so no statement starts with one.
        if (_source[start..] is ['o' or 'x', '-', '-', ..])
            return DiagnosticCode.UnexpectedToken;
        if (_boundary >= 0 && keyword is "end") {
            _at = word;
            End(_boundary);
            _boundary = -1;
            return DiagnosticCode.None;
        }
        if (keyword is "actor") {
            _at = word;
            Space();
            return Actors(start);
        }
        if (_boundary < 0) {
            switch (keyword) {
                case "systemBoundary":
                    _at = word;
                    Space();
                    return Boundary(start);
                case "direction": {
                    _at = word;
                    Space();
                    int value = _at;
                    DiagramDirection? direction = _document.Text(Word()) switch {
                        "TD" or "TB" => DiagramDirection.TopToBottom,
                        "BT" => DiagramDirection.BottomToTop,
                        "LR" => DiagramDirection.LeftToRight,
                        "RL" => DiagramDirection.RightToLeft,
                        _ => null,
                    };
                    if (direction is not { } way) {
                        _failAt = value;
                        return DiagnosticCode.InvalidDirection;
                    }
                    Add(SyntaxKind.UsecaseDirection, start, _diagram, new UsecaseDirectionData { Direction = way });
                    return DiagnosticCode.None;
                }
                case "note":
                    _at = word;
                    return Note(start);
                case "json":
                    _at = word;
                    return Json(start);
                case "classDef" or "class" or "style": {
                    int end = LineStop();
                    SourceSpan line = SourceLines.Trim(_source, start, end);
                    int bad = keyword is "class" ? ClassLists(word, line.End) : Semicolon(word, line.End);
                    if (bad >= 0) {
                        _failAt = bad;
                        return DiagnosticCode.UnexpectedToken;
                    }
                    _at = end;
                    // It reports what is wrong with it itself.
                    StyleStatements.Parse(_document, start, word, line.End, _diagram);
                    return DiagnosticCode.None;
                }
            }
        }
        else if (keyword is "systemBoundary" or "direction" or "note" or "json" or "classDef" or "class" or "style") {
            return DiagnosticCode.UnexpectedToken;
        }
        return Entity(start, keyword);
    }

    private int Parent => _boundary >= 0 ? _boundary : _diagram;

    /// <summary><c>class</c>'s targets and then its class names, two lists of words each separated by commas: where they go wrong, or -1.</summary>
    private readonly int ClassLists(int at, int end) {
        for (int list = 0; list < 2; list++) {
            while (true) {
                while (at < end && _source[at] is ' ' or '\t')
                    at++;
                int start = at;
                while (at < end && IsWord(_source[at]))
                    at++;
                if (at == start)
                    return at;
                while (at < end && _source[at] is ' ' or '\t')
                    at++;
                if (at >= end || _source[at] != ',')
                    break;
                at++;
            }
        }
        return at >= end ? -1 : at;
    }

    /// <summary>
    /// Where a <c>style</c> or <c>classDef</c> line holds a <c>;</c>, or -1: the one Mermaid drops after a colour is gone already
    /// (<see cref="StyleSemicolons"/>), and any other is no part of a CSS value (an entity code is not one either).
    /// </summary>
    private readonly int Semicolon(int at, int end) => _source[at..end].IndexOf(';') is var found and >= 0 ? at + found : -1;

    private DiagnosticCode Actors(int start) {
        int relation = -1;
        for (int count = 1; ; count++) {
            int from = _at;
            // A row of its own comes first when it is an end of a relation, but that is only known after it.
            DiagnosticCode code = Element(UsecaseElementKind.Actor, from, Parent, out int row);
            if (code != DiagnosticCode.None)
                return code;
            Space();
            if (Eat(",")) {
                Space();
                continue;
            }
            // A list of actors takes no relation.
            return LineEnd || _boundary >= 0 ? DiagnosticCode.None : count > 1 ? DiagnosticCode.UnexpectedToken : Relation(start, row, ref relation);
        }
    }

    private DiagnosticCode Entity(int start, ReadOnlySpan<char> keyword) {
        // A name and an @{ is about something else, unless it is a declaration too.
        int before = _at;
        if (_boundary < 0 && Name(out SourceSpan name, out _, out bool quoted)) {
            Space();
            if (_source[Math.Min(_at, _source.Length)..].StartsWith("@{")) {
                int row = Add(SyntaxKind.UsecaseAssignment, start, _diagram, new UsecaseAssignmentData { Target = name, Quoted = quoted });
                DiagnosticCode wrong = Metadata(row);
                End(row);
                return wrong;
            }
        }
        _at = before;
        if (keyword.Equals("allowmixing", StringComparison.OrdinalIgnoreCase) || keyword.Equals("newpage", StringComparison.OrdinalIgnoreCase) || keyword.Equals("package", StringComparison.OrdinalIgnoreCase)
            || keyword.Equals("rectangle", StringComparison.OrdinalIgnoreCase) || keyword.Equals("skinparam", StringComparison.OrdinalIgnoreCase))
            return DiagnosticCode.UnexpectedToken;
        DiagnosticCode code = Element(UsecaseElementKind.Reference, start, Parent, out int element);
        Space();
        int relation = -1;
        if (code == DiagnosticCode.None && !LineEnd && _boundary >= 0)
            _failAt = _at; // a boundary holds no relations: Mermaid fails at the arrow
        return code != DiagnosticCode.None || LineEnd || _boundary >= 0 ? code : Relation(start, element, ref relation);
    }

    /// <summary>An identifier or a quoted string.</summary>
    private bool Name(out SourceSpan name, out TextForm form, out bool quoted) {
        (form, quoted) = (TextForm.Plain, Here is '"' or '\'');
        if (quoted)
            return String(out name, out form);
        name = Word();
        // Keywords are not names.
        return !name.IsEmpty && _document.Text(name) is not ("actor" or "systemBoundary" or "end" or "direction" or "note" or "for" or "json" or "classDef" or "class" or "style" or "TD" or "TB" or "BT" or "LR" or "RL" or "true" or "false" or "include" or "extend");
    }

    private bool String(out SourceSpan inner, out TextForm form) {
        (inner, form) = (default, TextForm.Plain);
        char quote = Here;
        if (quote is not ('"' or '\''))
            return false;
        bool markdown = _source[_at..].StartsWith("\"`");
        int start = _at + (markdown ? 2 : 1), end = markdown ? _source[start..].IndexOf("`\"") : QuoteEnd(start, quote);
        if (end < 0 || (!markdown && _source[start + end] == '\n'))
            return false;
        inner = new(start, end);
        form = markdown ? TextForm.Markdown | TextForm.Quoted : quote == '"' ? TextForm.Quoted : TextForm.SingleQuoted;
        _at = start + end + (markdown ? 2 : 1);
        return true;
    }

    /// <summary>
    /// Where the string from <paramref name="start"/> closes, relative to it, or -1: at <paramref name="quote"/> or a line break.
    /// Mermaid reads the quotes of <c>="…"</c> inside a <c>&lt;tag …&gt;</c> as <c>'</c>, so they do not close a <c>"</c> string.
    /// </summary>
    private readonly int QuoteEnd(int start, char quote) {
        for (int i = start; i < _source.Length; i++) {
            char c = _source[i];
            if (c == quote || c == '\n')
                return i - start;
            if (quote != '"' || c != '<' || i + 1 >= _source.Length || !IsWord(_source[i + 1]) || _source[i..].IndexOf('>') is not (var gt and > 0))
                continue;
            gt += i;
            for (int j = i + 1; j < gt; j++) {
                if (_source[j] == '=' && _source[j + 1] == '"' && _source[(j + 2)..gt].IndexOf('"') is var close and >= 0) {
                    j += close + 2;
                    continue;
                }
                if (_source[j] is '"' or '\n')
                    return j - start;
            }
            i = gt;
        }
        return -1;
    }

    /// <summary>A label in brackets that were opened: quoted, or as it is up to the closing one.</summary>
    private DiagnosticCode Label(char close, out SourceSpan label, out TextForm form) {
        Space();
        (label, form) = (default, TextForm.Plain);
        if (Here is '"' or '\'') {
            if (!String(out label, out form)) {
                _failAt = _at; // Mermaid's lexer fails at the quote never closed
                return DiagnosticCode.UnterminatedString;
            }
            Space();
        }
        else {
            int end = LabelEnd(close, out bool cut);
            if (end < 0)
                return DiagnosticCode.UnterminatedShape;
            label = SourceLines.Trim(_source, _at, end);
            if (!(cut ? IsCutLabelText(_document.Text(label)) : IsLabelText(_document.Text(label)))) {
                // Mermaid fails at the first token that is no part of a label: a quote, a bracket, an arrow, metadata or classes.
                if (!cut && FirstNonLabel(_document.Text(label)) is var bad and >= 0)
                    _failAt = label.Start + bad;
                else if (_document.Text(label).IndexOfAny('"', '\'') is var quote and >= 0)
                    _failAt = label.Start + quote;
                return DiagnosticCode.InvalidShapeLabel;
            }
            _at = label.End;
            Space();
        }
        if (Here != close)
            return DiagnosticCode.UnterminatedShape;
        _at++;
        return DiagnosticCode.None;
    }

    /// <summary>
    /// Where an unquoted label ends: at <paramref name="close"/>, or -1 at a line end. A directive inside it is cut, as Mermaid's
    /// preprocessing cuts it before lexing: it is recorded and its text is no part of the label (<paramref name="cut"/>).
    /// </summary>
    private int LabelEnd(char close, out bool cut) {
        cut = false;
        int at = _at;
        while (true) {
            int found = _source[at..].IndexOfAny(close, '\n', '%');
            if (found < 0)
                return -1;
            at += found;
            if (_source[at] != '%')
                return _source[at] == close ? at : -1;
            if (DirectiveEnd(_source, at, ref _directiveFrom, ref _directiveClose) > 0 && Preamble.InlineDirective(_document, at) is var next and > 0) {
                (at, cut) = (next, true);
                continue;
            }
            at++;
        }
    }

    /// <summary>
    /// The end of the directive (<c>%%{name …}%%</c>) at <paramref name="at"/>, or -1 when none starts there. The search for its
    /// closing <c>}%%</c> is remembered in <paramref name="searchFrom"/> and <paramref name="close"/>, so repeated searches stay linear.
    /// </summary>
    internal static int DirectiveEnd(ReadOnlySpan<char> text, int at, ref int searchFrom, ref int close) {
        if (!text[at..].StartsWith("%%{"))
            return -1;
        int name = at + 3;
        while (name < text.Length && JavaScriptWhitespace.IsSpace(text[name]))
            name++;
        if (name >= text.Length || !(char.IsAsciiLetterOrDigit(text[name]) || text[name] == '_'))
            return -1;
        int from = at + 3;
        if (searchFrom < 0 || from < searchFrom || (close >= 0 && from > close)) {
            searchFrom = from;
            int relative = text[from..].IndexOf("}%%");
            close = relative < 0 ? -1 : from + relative;
        }
        return close < 0 ? -1 : close + 3;
    }

    /// <summary>Copies <paramref name="text"/> without its directives into <paramref name="into"/> (as long as the text); returns the length.</summary>
    internal static int WithoutDirectives(ReadOnlySpan<char> text, Span<char> into) {
        int written = 0, searchFrom = -1, close = -1;
        for (int at = 0; at < text.Length;) {
            int found = text[at..].IndexOf('%');
            if (found < 0) {
                text[at..].CopyTo(into[written..]);
                return written + text.Length - at;
            }
            text.Slice(at, found).CopyTo(into[written..]);
            written += found;
            at += found;
            int end = DirectiveEnd(text, at, ref searchFrom, ref close);
            if (end > 0)
                at = end;
            else
                into[written++] = text[at++];
        }
        return written;
    }

    /// <summary>Whether a label with directives in it is an unquoted label once they are cut.</summary>
    private static bool IsCutLabelText(ReadOnlySpan<char> text) {
        char[] rented = System.Buffers.ArrayPool<char>.Shared.Rent(text.Length);
        try {
            return IsLabelText(rented.AsSpan(0, WithoutDirectives(text, rented)).Trim());
        }
        finally {
            System.Buffers.ArrayPool<char>.Shared.Return(rented);
        }
    }

    /// <summary>Where the first part of <paramref name="text"/> that <see cref="IsLabelText"/> refuses starts, or -1.</summary>
    private static int FirstNonLabel(ReadOnlySpan<char> text) {
        int first = text.IndexOfAny(s_delimiters);
        first = Earlier(first, text.IndexOf("--", StringComparison.Ordinal));
        first = Earlier(first, text.IndexOf("..>", StringComparison.Ordinal));
        first = Earlier(first, text.IndexOf(":::", StringComparison.Ordinal));
        first = Earlier(first, text.IndexOf("@{", StringComparison.Ordinal));
        return Earlier(first, text.IndexOf("<<", StringComparison.Ordinal));
    }

    private static int Earlier(int a, int b) => a < 0 ? b : b < 0 ? a : Math.Min(a, b);

    /// <summary>Whether <paramref name="text"/> is an unquoted label: no quotes, brackets, arrows, metadata, stereotypes or classes.</summary>
    private static bool IsLabelText(ReadOnlySpan<char> text) =>
        !text.IsEmpty && text.IndexOfAny(s_delimiters) < 0 && !text.Contains("--", StringComparison.Ordinal) && !text.Contains("..>", StringComparison.Ordinal)
        && !text.Contains(":::", StringComparison.Ordinal) && !text.Contains("@{", StringComparison.Ordinal) && !text.Contains("<<", StringComparison.Ordinal);

    private DiagnosticCode Element(UsecaseElementKind kind, int start, int parent, out int row) {
        row = -1;
        var data = new UsecaseElementData { Kind = kind };
        int nameAt = _at;
        if (!Name(out data.Id, out data.Form, out data.Quoted)) {
            _failAt = nameAt; // Mermaid fails at what stands where the name should
            return data.Quoted ? DiagnosticCode.UnterminatedString : DiagnosticCode.InvalidIdentifier;
        }
        if (data.Quoted) {
            // A quoted name is its label; like a name it declares nothing.
            (data.Label, data.HasLabel) = (data.Id, true);
        }
        else if (Here == '(' || (Here == '[' && kind != UsecaseElementKind.Actor)) {
            char close = _source[_at++] == '(' ? ')' : ']';
            DiagnosticCode wrong = Label(close, out data.Label, out data.Form);
            if (wrong != DiagnosticCode.None)
                return wrong;
            data.HasLabel = true;
            data.Kind = kind == UsecaseElementKind.Actor ? kind : close == ')' ? UsecaseElementKind.Ellipse : UsecaseElementKind.Rectangle;
        }
        row = Add(SyntaxKind.UsecaseElement, start, parent, data);
        int after = _at;
        Space();
        // After a name alone it is the @ of a relation's id that could come, but that has no brace.
        if (_source[Math.Min(_at, _source.Length)..].StartsWith("@{")) {
            DiagnosticCode wrong = Metadata(row);
            if (wrong != DiagnosticCode.None)
                return wrong;
            after = _at;
            Space();
        }
        if (Eat("<<")) {
            int end = _source[_at..LineStop()].IndexOf(">>");
            if (end < 0 || _source.Slice(_at, end).IsWhiteSpace()) {
                _failAt = _at; // Mermaid: at the text after `<<` that no `>>` closes
                return DiagnosticCode.InvalidAttribute;
            }
            ref UsecaseElementData element = ref Data<UsecaseElementData>(row);
            (element.Stereotype, element.HasStereotype) = (SourceLines.Trim(_source, _at, _at + end), true);
            _at = after = _at + end + 2;
            Space();
        }
        DiagnosticCode code = Classes(row, ref after);
        _at = after;
        End(row);
        return code;
    }

    private DiagnosticCode Classes(int row, ref int after) {
        if (!Eat(":::"))
            return DiagnosticCode.None;
        do {
            Space();
            SourceSpan name = Word();
            if (name.IsEmpty)
                return DiagnosticCode.InvalidIdentifier;
            StyleStatements.ClassRef(_document, name, row);
            after = _at;
            Space();
        }
        while (Eat(","));
        return DiagnosticCode.None;
    }

    private DiagnosticCode Metadata(int row) {
        _at += 2;
        while (true) {
            while (!Done && (char.IsWhiteSpace(_source[_at]) || _source[_at] == ','))
                _at++;
            if (Eat("}"))
                return DiagnosticCode.None;
            int start = _at;
            var data = new UsecaseMetadataData();
            if (Done || !Token(out data.Key))
                return DiagnosticCode.InvalidAttributes;
            Space();
            if (!Eat(":"))
                return DiagnosticCode.InvalidAttributes;
            Space();
            if (!Token(out data.Value)) {
                // Mermaid fails at what stands where the value should.
                _failAt = Math.Min(_at, _source.Length);
                return DiagnosticCode.InvalidAttributes;
            }
            Add(SyntaxKind.UsecaseMetadata, start, row, data);
            Space();
            if (!LineEnd && Here is not (',' or '}'))
                return DiagnosticCode.InvalidAttributes;
        }
    }

    private bool Token(out SourceSpan token) {
        if (Here is '"' or '\'')
            return String(out token, out _);
        token = Word();
        return !token.IsEmpty;
    }

    private DiagnosticCode Boundary(int start) {
        var data = new UsecaseBoundaryData();
        int nameAt = _at;
        if (!Name(out data.Id, out data.Form, out data.Quoted)) {
            _failAt = nameAt;
            return DiagnosticCode.InvalidIdentifier;
        }
        if (data.Quoted) {
            (data.Label, data.HasLabel) = (data.Id, true);
        }
        else {
            int name = _at;
            Space();
            if (Here is '(' or '[') {
                char close = _source[_at++] == '(' ? ')' : ']';
                DiagnosticCode wrong = Label(close, out data.Label, out data.Form);
                if (wrong != DiagnosticCode.None)
                    return wrong;
                data.HasLabel = true;
            }
            else {
                _at = name;
            }
        }
        int row = Add(SyntaxKind.UsecaseBoundary, start, _diagram, data);
        Space();
        if (_source[Math.Min(_at, _source.Length)..].StartsWith("@{")) {
            DiagnosticCode wrong = Metadata(row);
            if (wrong != DiagnosticCode.None)
                return wrong;
            Space();
        }
        int after = _at;
        DiagnosticCode code = Classes(row, ref after);
        _boundary = row;
        return code;
    }

    private DiagnosticCode Note(int start) {
        Space();
        int wordAt = _at;
        if (_document.Text(Word()) is not "for") {
            _failAt = wordAt;
            return DiagnosticCode.InvalidNote;
        }
        Space();
        var data = new UsecaseNoteData { Target = Word() };
        if (data.Target.IsEmpty)
            return DiagnosticCode.InvalidNote;
        Space();
        if (Here is '"' or '\'') {
            if (!String(out data.Text, out data.Form))
                return DiagnosticCode.UnterminatedString;
        }
        else {
            data.Text = SourceLines.Trim(_source, _at, LineStop());
            if (data.Text.IsEmpty || !IsLabelText(_document.Text(data.Text))) {
                if (FirstNonLabel(_document.Text(data.Text)) is var bad and >= 0)
                    _failAt = data.Text.Start + bad;
                return DiagnosticCode.InvalidNote;
            }
            _at = data.Text.End;
        }
        Add(SyntaxKind.UsecaseNote, start, _diagram, data);
        return DiagnosticCode.None;
    }

    private DiagnosticCode Json(int start) {
        Space();
        var data = new UsecaseJsonData { Id = Word() };
        Space();
        if (data.Id.IsEmpty || !Eat("@"))
            return DiagnosticCode.InvalidIdentifier;
        Space();
        if (Here != '{')
            return DiagnosticCode.UnexpectedToken;
        int depth = 0, from = _at;
        for (bool quoted = false; _at < _source.Length; _at++) {
            char c = _source[_at];
            if (quoted && c == '\\')
                _at++;
            else if (c == '"')
                quoted = !quoted;
            else if (!quoted && c == '{')
                depth++;
            else if (!quoted && c == '}' && --depth == 0)
                break;
        }
        if (Done) {
            _failAt = from; // Mermaid: at the `{` never closed
            return DiagnosticCode.UnbalancedBracket;
        }
        _at++;
        data.Body = SourceSpan.FromBounds(from, _at);
        int row = Add(SyntaxKind.UsecaseJson, start, _diagram, data);
        Space();
        int after = _at;
        return Classes(row, ref after);
    }

    private DiagnosticCode Relation(int start, int first, ref int relation) {
        var data = new UsecaseRelationData { Length = 1 };
        int before = _at;
        SourceSpan id = Word();
        Space();
        if (!id.IsEmpty && Eat("@")) {
            data.Id = id;
            Space();
        }
        else {
            // An o or x may be the start of the line itself.
            _at = before;
        }
        DiagnosticCode code = Line(ref data);
        if (code != DiagnosticCode.None)
            return code;
        Space();
        relation = Add(SyntaxKind.UsecaseRelation, start, _diagram, data);
        // Its first end was read before it was known to be one: that row is what declares it, and this one its end.
        UsecaseElementData mention = Data<UsecaseElementData>(first);
        _document.AddRow(SyntaxKind.UsecaseElement, _document.Row(first).Span, relation, _document.Table<UsecaseElementData>().Items.Add(mention with { Kind = UsecaseElementKind.Reference, HasStereotype = false }));
        code = Element(UsecaseElementKind.Reference, _at, relation, out _);
        End(relation);
        return code;
    }

    /// <summary>What <see cref="DiagnosticCode.InvalidLink"/> says here: its own text describes a sankey row.</summary>
    private const string LinkExpected = "Expected a link after the name: 'A --> B', 'A -- B', 'A --|> B', or 'A ..> : include B' (or extend). A use case is written 'A(label)'.";

    private DiagnosticCode Line(ref UsecaseRelationData data) {
        if (Eat("..>")) {
            Space();
            if (!Eat(":"))
                return DiagnosticCode.InvalidLink;
            Space();
            ReadOnlySpan<char> word = _document.Text(Word());
            if (word.Equals("include", StringComparison.OrdinalIgnoreCase))
                data.Kind = UsecaseRelationKind.Include;
            else if (word.Equals("extend", StringComparison.OrdinalIgnoreCase))
                data.Kind = UsecaseRelationKind.Extend;
            else
                return DiagnosticCode.InvalidLink;
            data.End = FlowchartArrowHead.Arrow;
            return DiagnosticCode.None;
        }
        if (Eat("--|>")) {
            (data.Kind, data.End) = (UsecaseRelationKind.Generalization, FlowchartArrowHead.Arrow);
            return DiagnosticCode.None;
        }
        data.Start = Eat("<") ? FlowchartArrowHead.Arrow : _source[_at..].StartsWith("o--") ? FlowchartArrowHead.Circle : _source[_at..].StartsWith("x--") ? FlowchartArrowHead.Cross : FlowchartArrowHead.None;
        if (data.Start is FlowchartArrowHead.Circle or FlowchartArrowHead.Cross)
            _at++;
        int dashes = Dashes();
        if (dashes < 2)
            return DiagnosticCode.InvalidLink;
        if (data.Start is FlowchartArrowHead.Circle or FlowchartArrowHead.Cross && dashes > 2)
            _failAt = _at - dashes + 2; // `o--` and `x--` are tokens of their own: the next dash fails
        data.Length = dashes - 1;
        if (data.Start == FlowchartArrowHead.None && Ending(ref data))
            return dashes == 2 || data.End == FlowchartArrowHead.Arrow ? DiagnosticCode.None : DiagnosticCode.InvalidLink;
        // Text between two dashes and another line is its label.
        if (dashes != 2)
            return data.Start is FlowchartArrowHead.Circle or FlowchartArrowHead.Cross ? DiagnosticCode.InvalidLink : DiagnosticCode.None;
        int before = _at;
        Space();
        SourceSpan label;
        TextForm form = TextForm.Plain;
        if (Here is '"' or '\'') {
            if (!String(out label, out form)) {
                _at = before;
                return DiagnosticCode.None;
            }
        }
        else {
            int next = _source[_at..LineStop()].IndexOf("--");
            if (next < 0) {
                _at = before;
                return DiagnosticCode.None;
            }
            label = SourceLines.Trim(_source, _at, _at + next);
            _at += next;
        }
        Space();
        int more = Dashes();
        if (more < 2 || label.IsEmpty) {
            // It was the name of what it leads to.
            _at = before;
            return DiagnosticCode.None;
        }
        (data.Label, data.Form, data.HasLabel, data.Length) = (label, form, true, more - 1);
        return data.Start != FlowchartArrowHead.None || !Ending(ref data) || more == 2 || data.End == FlowchartArrowHead.Arrow ? DiagnosticCode.None : DiagnosticCode.InvalidLink;
    }

    private int Dashes() {
        int start = _at;
        while (Here == '-')
            _at++;
        return _at - start;
    }

    private bool Ending(ref UsecaseRelationData data) {
        data.End = Eat(">") ? FlowchartArrowHead.Arrow : Eat("o") ? FlowchartArrowHead.Circle : Eat("x") ? FlowchartArrowHead.Cross : FlowchartArrowHead.None;
        return data.End != FlowchartArrowHead.None;
    }
}
