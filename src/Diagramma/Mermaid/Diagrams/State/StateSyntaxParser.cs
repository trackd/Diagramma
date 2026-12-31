using System.Linq;

namespace Diagramma.Mermaid.Diagrams.State;

/// <summary>
/// State parser: Mermaid 13's state lexer (the start conditions and rule order of v12's <c>stateDiagram.jison</c>) over the
/// <see cref="JisonText"/> view, and its statement grammar, in which statements need no separator (<c>A B</c> is two states). A
/// malformed statement reports one diagnostic and parsing resumes at the next line. Nothing here allocates once the document's
/// pooled tables are warm.
/// </summary>
internal ref partial struct StateSyntaxParser {
    private enum Kind : byte {
        Header, Newline, Id, Marker, Descr, Arrow, Divider, ClassSeparator, Open, Close, Direction, Style, Click, Accessible, Setting,
        /// <summary><c>state X</c>, or a later word of that line.</summary>
        Name,
        /// <summary><c>state "text"</c>.</summary>
        Quoted,
        /// <summary><c>as X</c> after it: everything up to <c>{</c> or the end of the line.</summary>
        Alias,
        /// <summary><c>state X &lt;&lt;fork&gt;&gt;</c>: the target is the id, the text the stereotype.</summary>
        Stereotype,
        /// <summary><c>state a b {</c>.</summary>
        MultiWord,
        Unterminated, Note, NoteBlock, NoteOpen, FloatingNote, InvalidNote, InvalidScale, Invalid, End,
        /// <summary><c>mermaid id["Title"] {</c>, first on its line: up to the <c>{</c>.</summary>
        Embedded,
        /// <summary><c>@{ … }</c> after an id: up to the first <c>}</c> on the line, or to its end.</summary>
        Fold,
        /// <summary>Trivia: a comment or blanks.</summary>
        None,
    }

    /// <summary>A token in view offsets. <c>Lead</c> is where its statement's keyword starts, or its own start.</summary>
    private readonly record struct Token(Kind Kind, int Start, int End, int Lead) {
        internal int Target { get; init; }
        internal int TargetEnd { get; init; }
        internal int Text { get; init; }
        internal int TextEnd { get; init; }
        /// <summary>A note's side, or <c>accTitle</c> against <c>accDescr</c>.</summary>
        internal bool First { get; init; }
    }

    private static readonly Token s_none = new(Kind.None, 0, 0, 0);
    /// <summary>Not in <c>[^:\n;]</c>. The <c>;</c> of an entity is not in the view.</summary>
    private static readonly SearchValues<char> s_textStops = SearchValues.Create(":\n;");
    /// <summary>The control characters that are no JavaScript white space.</summary>
    private static readonly SearchValues<char> s_controls = SearchValues.Create([.. Enumerable.Range(0, 160).Select(c => (char)c).Where(c => char.IsControl(c) && c is < '\t' or > '\r')]);
    /// <summary>In the order of Mermaid's rules: the first one a line has is taken, at its last place.</summary>
    private static readonly string[] s_stereotypes = ["<<fork>>", "<<join>>", "<<choice>>", "[[fork]]", "[[join]]", "[[choice]]"];

    private const string EmptyRegion = "'--' needs states after it: a composite state whose last region is empty is drawn without regions.";

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    private readonly int _n;
    private readonly SideTable<StateNodeData> _states;
    private readonly SideTable<StateScope> _scopes;
    private int _p;
    private int _depth; // open braces: 0 is the lexer's INITIAL, more its struct
    private bool _stateLine; // after "state", the lexer's STATE
    private int _stateLead; // that "state" until its first token, then -1
    private bool _afterText;
    private bool _noEndNote;
    private int _noStereotype; // the line up to here has none
    private Token _token;
    private int _diagram;
    private int _container; // the diagram, a composite or a region
    private int _previousEnd;
    /// <summary>An unclosed embedded diagram took the rest of the text, and Mermaid reads no further.</summary>
    private bool _stopped;

    private StateSyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _n = jison.Length;
        _states = document.Table<StateNodeData>();
        _scopes = document.Table<StateScope>();
        _token = s_none;
        _diagram = -1;
        _container = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var jison = JisonText.Build(document, v12Directives: false);
        try {
            var parser = new StateSyntaxParser(document, jison);
            parser.Run();
        }
        finally {
            jison.Release();
        }
    }

    private readonly ref PooledBuffer<StateScope> Scopes => ref _scopes.Items;

    private readonly ref StateScope Top => ref Scopes[Scopes.Count - 1];

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, span, parent, payload);
    }

    private readonly ref StateNodeData StateData(int row) => ref _states.Items[_document.Row(row).Payload];

    private readonly SourceSpan Span(int start, int end) => _jison.Span(start, end, _source.Length);

    /// <summary>The source of view characters <paramref name="start"/>..<paramref name="end"/>, without the blanks around them.</summary>
    private readonly SourceSpan Trimmed(int start, int end) {
        while (start < end && JavaScriptWhitespace.IsSpace(_text[start]))
            start++;
        while (end > start && JavaScriptWhitespace.IsSpace(_text[end - 1]))
            end--;
        return Span(start, end);
    }

    // ----- lexer --------------------------------------------------------------------------------------------------------------

    private readonly char At(int i) => i < _n ? _text[i] : '\0';

    private readonly int LineEnd(int i) => i < _n && _text[i..].IndexOf('\n') is var at and >= 0 ? i + at : _n;

    private readonly int Spaces(int i) {
        while (i < _n && JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    /// <summary>The end of the text before the line breaks that end it: where Mermaid reports the end.</summary>
    private readonly int TextEnd() => _text.TrimEnd('\n').Length;

    private readonly int Blanks(int i) {
        while (i < _n && _text[i] != '\n' && JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    private readonly int Words(int i) {
        while (IsWord(At(i)))
            i++;
        return i;
    }

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    /// <summary>Whether <paramref name="word"/> is at <paramref name="i"/>, in any ASCII case.</summary>
    private readonly bool Literal(ReadOnlySpan<char> word, int i) => i + word.Length <= _n && Ascii.EqualsIgnoreCase(_text.Slice(i, word.Length), word);

    /// <summary><c>word\b</c> at <paramref name="i"/>.</summary>
    private readonly bool Word(ReadOnlySpan<char> word, int i) => Literal(word, i) && !IsWord(At(i + word.Length));

    /// <summary><c>word\s+</c> at the current offset: where the text after it starts, or -1.</summary>
    private readonly int Keyword(ReadOnlySpan<char> word) =>
        Literal(word, _p) && JavaScriptWhitespace.IsSpace(At(_p + word.Length)) ? Spaces(_p + word.Length) : -1;

    private Token Emit(Kind kind, int start, int end, int next = -1) {
        _p = next < 0 ? end : next;
        return new(kind, start, end, start);
    }

    /// <summary>The next significant token; comments and blanks are skipped.</summary>
    private Token Next() {
        while (_p < _n) {
            Token token = _stateLine ? State() : Main();
            if (token.Kind == Kind.None)
                continue;
            _afterText = token.Kind is Kind.Descr or Kind.Note;
            if (_text[token.Start..token.End].IndexOfAny(s_controls) is var control and >= 0)
                _document.Error(Span(token.Start + control, token.Start + control + 1), DiagnosticCode.ControlCharacter);
            return token;
        }
        return new(Kind.End, _n, _n, _n);
    }

    /// <summary><c>#…</c> and <c>%%…</c>. The <c>#</c> of an entity is not in the view.</summary>
    private readonly bool Comment(int i) => _text[i] == '#' || (_text[i] == '%' && At(i + 1) == '%' && At(i + 2) != '{');

    /// <summary>
    /// The rules of INITIAL and of a composite's <c>struct</c>, which differ in the words only INITIAL keeps for itself, in what a
    /// line break is, and in <c>}</c> and <c>--</c>. Mermaid has no <c>click</c>, <c>accTitle</c>, <c>scale</c> or <c>hide</c> in a
    /// composite, where it draws their words as states; they are read in both here.
    /// </summary>
    private Token Main() {
        int p = _p, next;
        char c = _text[p];
        bool inside = _depth > 0;
        if (c == '\n') {
            int end = p + 1;
            while (At(end) == '\n')
                end++;
            return Emit(inside ? Kind.None : Kind.Newline, p, end);
        }
        if (JavaScriptWhitespace.IsSpace(c))
            return Emit(Kind.None, p, Blanks(p));
        if (Comment(p))
            return Emit(Kind.None, p, LineEnd(p));
        // Every keyword below starts with its own letter, in either case: one comparison skips those it cannot be.
        char lower = (char)(c | 0x20);
        if (c == 'm' && FirstOnLine(p) && EmbeddedBlocks.Opener(_text[p..LineEnd(p)]) is var brace and >= 0)
            return Emit(Kind.Embedded, p, p + brace + 1);
        if (lower == 'c' && Word("click", p) && (!inside || _text[p..LineEnd(p)].Contains('"')))
            return Emit(Kind.Click, p, LineEnd(p));
        if (!inside) {
            if ((lower == 'h' && Word("href", p)) || (lower == 'd' && Word("default", p)))
                return Emit(Kind.Invalid, p, Words(p));
            if (c == '"' && _text[(p + 1)..].IndexOf('"') is var close and >= 0)
                return Emit(Kind.Invalid, p, p + close + 2);
        }
        // Mermaid's rule is `.*direction…`: it also drops the statement before a direction on its line, which is kept here.
        // `TD` is no direction there, but two states.
        if (lower == 'd' && Keyword("direction") is var value and >= 0
            && (Literal("tb", value) || Literal("bt", value) || Literal("rl", value) || Literal("lr", value) || Word("td", value))) {
            return Emit(Kind.Direction, p, value + 2, LineEnd(value)) with { Target = value, TargetEnd = value + 2 };
        }

        if (lower == 'a' && Accessible() is { Kind: not Kind.None } accessible)
            return accessible;
        if ((lower == 'c' && (Keyword("classDef") >= 0 || Keyword("class") >= 0)) || (lower == 's' && Keyword("style") >= 0))
            return Style();
        if (lower == 's' && (next = Keyword("state")) >= 0) {
            (_stateLine, _stateLead, _p) = (true, p, next);
            return s_none;
        }
        if (lower == 'n' && (next = Keyword("note")) >= 0)
            return Note(next);
        if (c == '{' || (inside && c == '}')) {
            _depth += c == '{' ? 1 : -1;
            return Emit(c == '{' ? Kind.Open : Kind.Close, p, p + 1);
        }
        if (!inside && lower == 's' && (Keyword("stateDiagram") >= 0 || Keyword("stateDiagram-v2") >= 0))
            return Emit(Kind.Header, p, At(p + 12) == '-' ? p + 15 : p + 12);
        if (lower == 'h' && Word("hide empty description", p))
            return Emit(Kind.Setting, p, p + 22);
        return lower == 's' && (next = Keyword("scale")) >= 0 ? Scale(next) : Edges(inside);
    }

    /// <summary><c>scale\s+\d+\s+width\b</c>.</summary>
    private Token Scale(int number) {
        int end = number;
        while (char.IsAsciiDigit(At(end)))
            end++;
        int width = Spaces(end);
        if (end > number && width > end && Word("width", width))
            return Emit(Kind.Setting, _p, width + 5);
        // Mermaid fails at the character after the number, or where the number should start.
        int at = end > number ? end : Blanks(_p + 5);
        return Emit(Kind.InvalidScale, _p, LineEnd(_p)) with { Text = at };
    }

    /// <summary><c>[*]</c>, an id, a description, <c>--&gt;</c>, <c>--</c> in a composite and <c>:::</c>, in that order.</summary>
    private Token Edges(bool inside) {
        int p = _p, i = p;
        ReadOnlySpan<char> rest = _text[p..];
        if (rest.StartsWith("[*]"))
            return Emit(Kind.Marker, p, p + 3);
        while (i < _n && _text[i] is not (':' or '-' or '{') && !JavaScriptWhitespace.IsSpace(_text[i]) && (_text[i] != '@' || At(i + 1) != '{'))
            i++;
        if (i > p) {
            // An id that holds `%%` ends before it, and the rest is read again.
            if (_text[p..i].IndexOf("%%") is var comment and > 0)
                i = p + comment;
            // Mermaid draws the `;` that ends a description or a note as a state of its own.
            return Emit(_afterText && rest[..(i - p)] is ";" ? Kind.None : Kind.Id, p, i);
        }
        if (rest[0] == ':') {
            i++;
            while (i < _n) {
                i = TextStop(i);
                if (At(i) != ':' || i + 1 >= _n || s_textStops.Contains(_text[i + 1]))
                    break;
                i += 2;
            }
            if (i > p + 1)
                return Emit(Kind.Descr, p, i) with { Text = p + 1, TextEnd = i };
        }
        if (rest.StartsWith("-->"))
            return Emit(Kind.Arrow, p, p + 3);
        if (inside && rest.StartsWith("--"))
            return Emit(Kind.Divider, p, p + 2);
        if (rest.StartsWith("@{")) {
            int line = LineEnd(p), close = _text[p..line].IndexOf('}');
            return Emit(Kind.Fold, p, close < 0 ? line : p + close + 1);
        }
        return rest.StartsWith(":::") ? Emit(Kind.ClassSeparator, p, p + 3) : Emit(Kind.Invalid, p, p + 1);
    }

    /// <summary>
    /// The next <c>:</c>, line break or <c>;</c>. The one that closes <c>&amp;amp;</c> is text: Mermaid ends there, and draws the rest
    /// of the sentence as states.
    /// </summary>
    private readonly int TextStop(int i) {
        for (int from = i; i < _n && _text[i..].IndexOfAny(s_textStops) is var at and >= 0; i++) {
            i += at;
            int name = i;
            while (name > from && char.IsAsciiLetterOrDigit(_text[name - 1]))
                name--;
            if (_text[i] != ';' || name == i || name == from || _text[name - 1] != '&')
                return i;
        }
        return _n;
    }

    /// <summary><c>accTitle\s*:\s*</c> and <c>accDescr\s*:\s*</c> with the rest of the line, and <c>accDescr\s*\{</c> with the text to <c>}</c>.</summary>
    private Token Accessible() {
        int p = _p;
        bool title = Literal("accTitle", p);
        if (!title && !Literal("accDescr", p))
            return s_none;
        int at = Spaces(p + 8), value = Spaces(at + 1), end = LineEnd(value);
        if (At(at) == ':')
            return Emit(Kind.Accessible, p, end) with { First = title, Text = value, TextEnd = end };
        if (title || At(at) != '{')
            return s_none;
        int close = value < _n && _text[value..].IndexOf('}') is var found and >= 0 ? value + found : -1;
        return close < 0 ? Emit(Kind.Unterminated, p, LineEnd(p), _n) with { Target = 1 }
            : Emit(Kind.Accessible, p, close + 1) with { Target = 1, Text = value, TextEnd = close };
    }

    /// <summary>
    /// <c>classDef \w+</c>, <c>class \w+(,\s*\w+)*</c> or <c>style [\w,]+</c> and the rest of the line. Mermaid lets the blanks around
    /// the names run over the line break, so a statement with no value takes the next one; here it ends with its line.
    /// </summary>
    private Token Style() {
        int p = _p, end = LineEnd(p), word = Words(p), target = Blanks(word), i = target;
        bool definition = word - p == 8;
        if (!definition && At(p) is 'c' or 'C') {
            i = Words(i);
            // The blanks before a comma are not Mermaid's, whose class name would start with that comma.
            while (i > target && At(Blanks(i)) == ',' && Blanks(Blanks(i) + 1) is var name && IsWord(At(name)))
                i = Words(name);
        }
        else {
            while (IsWord(At(i)) || (!definition && At(i) == ','))
                i++;
            if (!JavaScriptWhitespace.IsSpace(At(i)))
                i = target;
        }
        return Emit(Kind.Style, p, end) with { Target = target, TargetEnd = i, Text = i, TextEnd = end };
    }

    /// <summary><c>note left of X : text</c>, <c>note right of X</c> … <c>end note</c> and <c>note "text" as id</c>, from the side or the quote.</summary>
    private Token Note(int side) {
        int p = _p;
        if (At(side) == '"')
            return FloatingNote(side + 1);
        bool left = Word("left of", side);
        // Mermaid's lexer fails at the side when it is neither, as in the half-typed `note l`.
        if (!left && !Word("right of", side))
            return Emit(Kind.InvalidNote, p, LineEnd(p)) with { Text = side };
        int target = Spaces(side + (left ? 7 : 8)), end = target;
        while (end < _n && _text[end] is not (':' or '-') && !JavaScriptWhitespace.IsSpace(_text[end]))
            end++;
        if (_text[target..end].IndexOf("%%") is var comment and >= 0)
            end = target + comment;
        if (end == target)
            return Emit(Kind.InvalidNote, p, LineEnd(p));
        // Mermaid's text starts two characters after the id whatever they are, so `A:text` lost its first letter.
        int text = Spaces(end);
        if (At(text) == ':') {
            int stop = TextStop(text + 1);
            if (stop > text + 1)
                return Emit(Kind.Note, p, stop) with { Target = target, TargetEnd = end, Text = text + 1, TextEnd = stop, First = left };
        }
        int close = EndNote(end);
        return (close < 0 ? Emit(Kind.NoteOpen, p, _n) : Emit(Kind.NoteBlock, p, close + 8)) with {
            Target = target,
            TargetEnd = end,
            Text = end,
            TextEnd = close < 0 ? _n : close,
            First = left,
        };
    }

    /// <summary>The first <c>end note\b</c> that starts a line after <paramref name="from"/>, or -1.</summary>
    private int EndNote(int from) {
        for (int i = LineEnd(from); !_noEndNote && i < _n; i = LineEnd(i)) {
            i = Spaces(i);
            if (Word("end note", i))
                return i;
        }
        _noEndNote = true;
        return -1;
    }

    /// <summary>Mermaid looks for <c>as</c> before it looks for text, so a text that starts with those letters is an error.</summary>
    private Token FloatingNote(int i) {
        int p = _p, text = -1, textEnd = -1, failed = -1;
        while (i < _n) {
            int alias = Spaces(i);
            if (Literal("as", alias)) {
                int id = Spaces(alias + 2), end = LineEnd(id);
                if (text < 0 || id >= end) {
                    failed = text < 0 ? alias : TextEnd();
                    break;
                }
                return Emit(Kind.FloatingNote, p, end) with { Target = id, TargetEnd = end, Text = text, TextEnd = textEnd };
            }
            if (_text[i] == '"') {
                i++;
                continue;
            }
            if (text >= 0) {
                failed = alias < _n ? alias : TextEnd();
                break;
            }
            text = i;
            i = textEnd = _text[i..].IndexOf('"') is var close and >= 0 ? i + close : _n;
        }
        // Mermaid reports where `as` was due, or the end of the text.
        return Emit(Kind.InvalidNote, p, LineEnd(p)) with { Text = failed < 0 ? TextEnd() : failed };
    }

    /// <summary>STATE: after <c>state</c>, to the end of the line, a stereotype or <c>{</c>.</summary>
    private Token State() {
        int p = _p, line = LineEnd(p);
        char c = _text[p];
        if (c == '\n') {
            _stateLine = false;
            return Emit(Kind.None, p, p + 1);
        }
        if (JavaScriptWhitespace.IsSpace(c))
            return Emit(Kind.None, p, Blanks(p));
        if (Comment(p))
            return Emit(Kind.None, p, line);
        int lead = _stateLead < 0 ? p : _stateLead;
        _stateLead = -1;
        if (c == '{') {
            _stateLine = false;
            _depth++;
            return Emit(Kind.Open, p, p + 1);
        }
        if (c == '"') {
            if (_text[(p + 1)..].IndexOf('"') is var close and >= 0)
                return Emit(Kind.Quoted, p, p + close + 2) with { Lead = lead, Text = p + 1, TextEnd = p + 1 + close };
            _stateLine = false;
            // The quote runs to the end of the text, where Mermaid reports that `as` is missing.
            return Emit(Kind.Unterminated, p, line) with { Text = TextEnd() };
        }
        if (Keyword("as") is var id and >= 0) {
            int end = id;
            while (end < _n && _text[end] is not ('\n' or '{'))
                end++;
            if (_text[id..end].IndexOf("%%") is var comment and >= 0)
                end = id + comment;
            // Mermaid reads `"text" as X <<fork>>` as a fork whose id is all of that.
            int stereotype = Stereotype(id, end, out int length);
            return Emit(Kind.Alias, p, end) with { Target = id, TargetEnd = stereotype < 0 ? end : stereotype, Text = stereotype, TextEnd = stereotype + length };
        }
        if (Stereotype(p, line, out int marker) is var at and >= 0) {
            _stateLine = false;
            return Emit(Kind.Stereotype, p, at + marker) with { Lead = lead, Target = p, TargetEnd = at, Text = at, TextEnd = at + marker };
        }
        int word = Words(p), second = Blanks(word);
        if (word > p && second > word && IsWord(At(second)) && _text[second..line].IndexOf('{') is var brace and >= 0)
            return Emit(Kind.MultiWord, p, second + brace) with { Lead = lead };
        int nameEnd = p;
        while (nameEnd < _n && _text[nameEnd] != '{' && !JavaScriptWhitespace.IsSpace(_text[nameEnd]))
            nameEnd++;
        return Emit(Kind.Name, p, nameEnd) with { Lead = lead, Target = p, TargetEnd = nameEnd };
    }

    /// <summary>Where the stereotype in <paramref name="start"/>..<paramref name="end"/> starts, or -1.</summary>
    private int Stereotype(int start, int end, out int length) {
        length = 0;
        if (start < _noStereotype)
            return -1;
        ReadOnlySpan<char> rest = _text[start..end];
        if (rest.IndexOf("<<") >= 0 || rest.IndexOf("[[") >= 0) {
            foreach (string stereotype in s_stereotypes) {
                if (rest.LastIndexOf(stereotype, StringComparison.OrdinalIgnoreCase) is var at and >= 0) {
                    length = stereotype.Length;
                    return start + at;
                }
            }
        }
        _noStereotype = end;
        return -1;
    }

    // ----- grammar ------------------------------------------------------------------------------------------------------------

    private void Advance() {
        if (_token.Kind is not (Kind.Newline or Kind.None))
            _previousEnd = Trimmed(_token.Start, _token.End).End;
        _token = Next();
    }

    private void Run() {
        Advance();
        // Only the line break the view ends in.
        if (_token.Kind is Kind.End or Kind.Newline) {
            _document.Error(default, DiagnosticCode.ExpectedHeader);
            return;
        }
        SourceSpan keyword = Span(_token.Start, _token.End);
        _diagram = _container = Add(SyntaxKind.StateDiagram, SourceSpan.FromBounds(keyword.Start, _source.Length), 0, new StateDiagramData { Keyword = keyword });
        Scopes.Add(new StateScope { Row = _diagram, Container = _diagram, Start = -1, End = -1 });
        if (_token.Kind == Kind.Header)
            Advance();
        else
            Fail(DiagnosticCode.ExpectedHeader, _token.Start);

        while (_token.Kind != Kind.End) {
            if (_token.Kind == Kind.Newline) {
                Advance();
            }
            else if (_token.Kind == Kind.Close) {
                Close();
            }
            else {
                (int start, int end, Kind kind) = (_token.Start, _token.End, _token.Kind);
                Statement();
                Top.Statements++;
                // A statement always consumes its token; one that did not would loop forever, so it is passed over.
                if (_token.Start == start && _token.End == end && _token.Kind == kind)
                    Advance();
            }
        }

        // An unclosed composite spans to the last statement, like one closed there.
        for (int i = Scopes.Count - 1; i >= 1; i--) {
            if (Scopes[i].Row < 0)
                continue;
            CloseRegion(Scopes[i]);
            ref SyntaxRow row = ref _document.Row(Scopes[i].Row);
            row.Span = SourceSpan.FromBounds(row.Span.Start, Math.Max(row.Span.End, _previousEnd));
            // Mermaid 13 reports the composite's `{` (diagram-state parser.ts UNCLOSED_COMPOSITE).
            if (!_stopped)
                _document.Error(SourceSpan.FromBounds(Scopes[i].Brace, row.Span.End), DiagnosticCode.UnclosedBlock);
        }
        Finish();
    }

    /// <summary>
    /// <c>state X</c> on its own declares nothing in Mermaid: X is drawn only where another statement mentions it. A state that
    /// nothing mentions gets a row marked as not drawn.
    /// </summary>
    private readonly void Finish() {
        Folds();
        int count = _document.NodeCount;
        for (int row = 1; row < count; row++) {
            if (_document.Row(row).Kind == SyntaxKind.StateComposite) {
                ref StateNodeData state = ref StateData(row);
                if (state.FirstLabel != state.LastLabel)
                    _document.Error(_document.Table<StateLabelData>().Items[state.LastLabel - 1].Text, DiagnosticCode.CompositeStateDescriptions);
            }
            if (_document.Row(row).Kind != SyntaxKind.StateDeclaration)
                continue;
            ref StateDeclarationData declaration = ref _document.Table<StateDeclarationData>().Items[_document.Row(row).Payload];
            if (declaration.State >= 0)
                continue;
            SourceSpan span = _document.Row(row).Span;
            declaration.State = _document.FindId(_document.Text(declaration.Id));
            if (declaration.State < 0) {
                int parent = _document.Row(row).Parent;
                declaration.State = Add(SyntaxKind.StateNode, declaration.Id, parent, new StateNodeData { Id = declaration.Id, Marker = declaration.Id, Scope = parent, Undrawn = true });
                _document.AddId(declaration.Id, declaration.State);
            }
            if (StateData(declaration.State).Undrawn)
                _document.Report(DiagnosticSeverity.Info, span, DiagnosticCode.NotRendered);
            if (span.End > declaration.Id.End + 3)
                StyleStatements.ClassRef(_document, SourceSpan.FromBounds(declaration.Id.End + 3, span.End), row, declaration.State);
        }
    }

    /// <summary>Reports <paramref name="code"/> once for the line that starts at <paramref name="start"/>, and goes to the next one, or to a <c>}</c> before it.</summary>
    /// <param name="code">What is wrong.</param>
    /// <param name="start">Where the statement starts.</param>
    /// <param name="at">Where Mermaid reports it, when not at <paramref name="start"/>.</param>
    private void Fail(DiagnosticCode code, int start, int at = -1) {
        int line = LineEnd(start);
        SourceSpan span = Trimmed(start, line);
        if (at >= 0) {
            int from = Span(at, at).Start;
            span = SourceSpan.FromBounds(from, Math.Max(from, span.End));
        }
        _document.Error(span, code);
        // A statement whose lead is on an earlier line (`state` alone on a line, then `e t{`) skips to the end of the line the
        // failing token is on; skipping to the lead's line end consumed nothing, and the parse never ended.
        if (_token.Start > line && _token.Kind is not (Kind.End or Kind.Close or Kind.Newline))
            line = LineEnd(_token.Start);
        while (_token.Kind is not (Kind.End or Kind.Close) && _token.Start < line) {
            // The block of a header that was rejected: its `}` must not report a second error.
            if (_token.Kind == Kind.Open)
                Scopes.Add(new StateScope { Row = -1, Container = _container, Start = -1, End = -1 });
            Advance();
        }
    }

    private void Statement() {
        Token token = _token;
        SourceSpan span = Trimmed(token.Lead, token.End);
        switch (token.Kind) {
            case Kind.Id when _text[token.Start..token.End] is "}":
                // Mermaid draws a `}` that closes nothing as a state.
                _document.Error(span, DiagnosticCode.UnmatchedEnd);
                break;
            case Kind.Id or Kind.Marker:
                Reference();
                return;
            case Kind.Embedded:
                Embedded(token);
                return;
            case Kind.Name:
                Advance();
                if (_token.Kind == Kind.Open)
                    Composite(token, default);
                else
                    Add(SyntaxKind.StateDeclaration, span, _container, new StateDeclarationData { State = -1, Id = Name(token, out _) });
                return;
            case Kind.Quoted:
                Described();
                return;
            case Kind.Stereotype:
                Stereotyped(token, span);
                break;
            case Kind.Divider:
                Region(span);
                // The statements counted from here on are those of the new region.
                Top.Statements = -1;
                break;
            case Kind.Note or Kind.NoteBlock or Kind.NoteOpen:
                NoteStatement(token, span);
                break;
            case Kind.FloatingNote:
                // Mermaid parses it and draws nothing, so neither does this.
                _document.Report(DiagnosticSeverity.Info, span, DiagnosticCode.NotRendered);
                Add(SyntaxKind.StateNote, span, _container, new StateNoteData { Id = Trimmed(token.Target, token.TargetEnd), Text = Trimmed(token.Text, token.TextEnd) });
                break;
            case Kind.Direction:
                Add(SyntaxKind.StateDirection, span, _container, new StateDirectionData {
                    Value = Span(token.Target, token.TargetEnd),
                    Direction = (char)(_text[token.Target] | 0x20) switch {
                        't' => DiagramDirection.TopToBottom,
                        'b' => DiagramDirection.BottomToTop,
                        'l' => DiagramDirection.LeftToRight,
                        _ => DiagramDirection.RightToLeft,
                    },
                    Scope = _container,
                });
                break;
            case Kind.Style:
                StyleStatement(token, span);
                break;
            case Kind.Click:
                StyleStatements.Click(_document, span.Start, span.Start + 5, span.End, _container);
                break;
            case Kind.Setting:
                Setting.Add(_document, span.Start, span.End, _container);
                break;
            case Kind.Accessible:
                Preamble.AddAccessible(_document, token.First, span.Start, span.End, Trimmed(token.Text, token.TextEnd), token.Target != 0);
                break;
            default:
                Fail(token.Kind switch {
                    Kind.Header => DiagnosticCode.UnexpectedToken,
                    Kind.Unterminated => token.Target != 0 ? DiagnosticCode.UnclosedDescription : DiagnosticCode.UnterminatedString,
                    Kind.InvalidNote => DiagnosticCode.InvalidNote,
                    Kind.Alias or Kind.Open => DiagnosticCode.InvalidState,
                    Kind.Invalid when At(token.Start) == '-' && At(token.Start + 1) == '-' => DiagnosticCode.InvalidRegion,
                    _ => DiagnosticCode.InvalidIdentifier,
                }, token.Lead, token.Kind switch {
                    Kind.MultiWord => token.Start, // MULTI_WORD_STATE names the words
                    Kind.InvalidScale or Kind.InvalidNote or Kind.Unterminated when token.Text > 0 => token.Text,
                    _ => -1,
                });
                return;
        }
        Advance();
    }

    // ----- states -----

    /// <summary>The state row for an id or <c>[*]</c>, creating it in the open scope on first mention.</summary>
    private readonly int Mention(SourceSpan id, bool target) {
        ref StateScope scope = ref Top;
        ReadOnlySpan<char> name = _document.Text(id);
        if (name is "[*]") {
            ref int marker = ref target ? ref scope.End : ref scope.Start;
            if (marker < 0) {
                marker = Add(SyntaxKind.StateNode, id, _container, new StateNodeData {
                    Marker = id,
                    Id = new(id.Start, 0),
                    Kind = target ? StateNodeKind.Final : StateNodeKind.Initial,
                    Scope = _container,
                });
            }

            return marker;
        }

        int row = _document.FindId(name);
        if (row >= 0) {
            // Mermaid files a state under the last composite that mentions it, but never inside itself.
            if (_container != _diagram && _document.Row(row).Parent != _container && !Holds(row))
                _document.Reparent(row, _container);
            return row;
        }

        row = Add(SyntaxKind.StateNode, id, _container, new StateNodeData { Id = id, Marker = id, Scope = _container });
        _document.AddId(id, row);
        return row;
    }

    /// <summary>Whether the open scope is <paramref name="state"/> or inside it.</summary>
    private readonly bool Holds(int state) {
        for (int row = _container; row > 0; row = _document.Row(row).Parent) {
            if (row == state)
                return true;
        }

        return false;
    }

    private readonly void ClassRef(int parent, int state, SourceSpan name) {
        if (!name.IsEmpty)
            StyleStatements.ClassRef(_document, name, parent, state);
    }

    /// <summary>Reads <c>:::class</c> after an id; false after reporting a separator with no name.</summary>
    private bool Class(int start, out SourceSpan name) {
        name = default;
        if (_token.Kind != Kind.ClassSeparator)
            return true;
        Advance();
        if (_token.Kind != Kind.Id) {
            Fail(DiagnosticCode.InvalidIdentifier, start);
            return false;
        }
        name = Span(_token.Start, _token.End);
        Advance();
        return true;
    }

    /// <summary><c>A</c>, <c>A : text</c> and <c>A --&gt; B</c>.</summary>
    private void Reference() {
        Token from = _token;
        Advance();
        if (!Class(from.Start, out SourceSpan className))
            return;
        SourceSpan id = Span(from.Start, from.End);
        Token next = _token;
        if (next.Kind == Kind.Fold) {
            Fold(id, next);
            return;
        }
        if (next.Kind == Kind.Arrow) {
            Transition(from, id, className);
            return;
        }
        if (next.Kind == Kind.Invalid && At(next.Start) == ':') {
            Fail(DiagnosticCode.EmptyStateLabel, from.Start);
            return;
        }
        int state = Mention(id, target: false);
        SourceSpan text = default;
        if (next.Kind == Kind.Descr) {
            text = Trimmed(next.Text, next.TextEnd);
            Advance();
            AttachLabel(state, text);
        }
        else if (Word("direction", from.Start) && from.End == from.Start + 9) {
            _document.Report(DiagnosticSeverity.Warning, id, DiagnosticCode.InvalidDirection);
        }

        int row = Add(next.Kind == Kind.Descr ? SyntaxKind.StateDescription : SyntaxKind.StateDeclaration, SourceSpan.FromBounds(id.Start, _previousEnd), _container,
            new StateDeclarationData { State = state, Id = id, Label = text });
        ClassRef(row, state, className);
    }

    private void Transition(Token from, SourceSpan id, SourceSpan fromClass) {
        SourceSpan arrow = Span(_token.Start, _token.End);
        Advance();
        Token to = _token;
        if (to.Kind is not (Kind.Id or Kind.Marker)) {
            Fail(DiagnosticCode.InvalidIdentifier, from.Start, to.Start);
            return;
        }
        Advance();
        if (!Class(from.Start, out SourceSpan toClass))
            return;
        SourceSpan target = Span(to.Start, to.End);
        SourceSpan label = new(_previousEnd, 0);
        if (_token.Kind == Kind.Descr) {
            label = Trimmed(_token.Text, _token.TextEnd);
            Advance();
        }
        int fromRow = Mention(id, target: false);
        int toRow = Mention(target, target: true);
        int row = Add(SyntaxKind.StateTransition, SourceSpan.FromBounds(id.Start, _previousEnd), _container, new StateTransitionData {
            From = fromRow,
            To = toRow,
            FromSpan = id,
            ToSpan = target,
            Operator = arrow,
            Label = label,
        });
        ClassRef(row, fromRow, fromClass);
        ClassRef(row, toRow, toClass);
    }

    /// <summary>The id of a token's target. <c>X:::class</c> is split, although Mermaid keeps it whole after <c>state</c>.</summary>
    private readonly SourceSpan Name(Token token, out SourceSpan className) {
        int classes = _text[token.Target..token.TargetEnd].IndexOf(":::");
        className = classes < 0 ? default : Trimmed(token.Target + classes + 3, token.TargetEnd);
        return Trimmed(token.Target, className.IsEmpty ? token.TargetEnd : token.Target + classes);
    }

    private readonly StateNodeKind Stereotype(Token token) => token.TextEnd <= token.Text ? StateNodeKind.State : (char)(_text[token.Text + 2] | 0x20) switch {
        'f' => StateNodeKind.Fork,
        'j' => StateNodeKind.Join,
        _ => StateNodeKind.Choice,
    };

    private readonly void Stereotyped(Token token, SourceSpan span) {
        SourceSpan id = Trimmed(token.Target, token.TargetEnd);
        if (id.IsEmpty) {
            // Mermaid draws no state without an id.
            _document.Report(DiagnosticSeverity.Info, span, DiagnosticCode.NotRendered);
            return;
        }
        // The first mention of a state gives it its shape: a stereotype on a state already named stays unread, as in Mermaid 13
        // (diagram-state parser/model.ts `node`, which sets `shape` only when it creates the record).
        bool mentioned = _document.FindId(_document.Text(id)) >= 0;
        int state = Mention(id, target: false);
        SourceSpan stereotype = Span(token.Text, token.TextEnd);
        ref StateNodeData data = ref StateData(state);
        // A block keeps its frame.
        if (!mentioned && data.FirstLabel == 0 && data.Embedded == 0) {
            data.Kind = Stereotype(token);
            data.Label = new(stereotype.Start, 0);
            data.HasLabel = true;
        }
        Add(SyntaxKind.StateDeclaration, span, _container, new StateDeclarationData { State = state, Id = id, Stereotype = stereotype, Kind = Stereotype(token) });
    }

    /// <summary><c>state "text" as X</c>, with a block, a <c>:::class</c> or a second description after <c>:</c>.</summary>
    private void Described() {
        Token quoted = _token;
        if (quoted.Text == quoted.TextEnd) {
            Fail(DiagnosticCode.EmptyStateLabel, quoted.Lead);
            return;
        }
        Advance();
        Token alias = _token;
        if (alias.Kind != Kind.Alias) {
            Fail(DiagnosticCode.InvalidState, quoted.Lead);
            return;
        }
        SourceSpan id = Name(alias, out SourceSpan className), second = default;
        Advance();
        if (id.IsEmpty) {
            Fail(DiagnosticCode.InvalidIdentifier, quoted.Lead);
            return;
        }
        SourceSpan text = Trimmed(quoted.Text, quoted.TextEnd);
        if (_token.Kind == Kind.Open) {
            Composite(alias with { Lead = quoted.Lead }, text, blank: text.IsEmpty);
            return;
        }
        if (className.IsEmpty && _text[alias.Target..alias.TargetEnd].IndexOf(':') is var colon and >= 0) {
            colon += alias.Target;
            int end = _text[(colon + 1)..alias.TargetEnd].IndexOf(':') is var next and >= 0 ? colon + 1 + next : alias.TargetEnd;
            id = Trimmed(alias.Target, colon);
            second = Trimmed(colon + 1, end);
        }
        int state = Mention(id, target: false);
        AttachLabel(state, text, quoted: true);
        AttachLabel(state, second);
        StateNodeKind stereotype = Stereotype(alias);
        int declaration = Add(SyntaxKind.StateDeclaration, Trimmed(quoted.Lead, alias.End), _container, new StateDeclarationData {
            State = state,
            Id = id,
            Label = text,
            Quoted = true,
            Stereotype = stereotype == StateNodeKind.State ? default : Span(alias.Text, alias.TextEnd),
            Kind = stereotype,
        });
        ClassRef(declaration, state, className);
    }

    /// <summary>The <c>{</c> after a name opens the composite, or opens one that had a block before once more.</summary>
    private void Composite(Token name, SourceSpan label, bool blank = false) {
        SourceSpan id = Name(name, out SourceSpan className);
        int state = Mention(id, target: false);
        if (StateData(state).Embedded > 0)
            EmbeddedBlocks.Duplicate(_document, id, _document.Text(id), "no composite state can have it");
        AttachLabel(state, label, quoted: true);
        if (blank)
            StateData(state).BlankTitle = true;
        bool reopened = _document.Row(state).Kind == SyntaxKind.StateComposite;
        if (!reopened) {
            ref SyntaxRow row = ref _document.Row(state);
            row.Kind = SyntaxKind.StateComposite;
            row.Span = Trimmed(name.Lead, _token.End);
            if (row.Parent == _container)
                _document.Reparent(state, _container);
        }
        ClassRef(state, state, className);
        // A block counts as one statement of its parent, when it closes.
        int view = _token.Start + Math.Max(0, _text[_token.Start.._token.End].IndexOf('{'));
        int brace = Span(view, view + 1).Start;
        Scopes.Add(new StateScope { Row = state, Container = state, Start = -1, End = -1, Reopened = reopened, Last = reopened ? _document.Row(state).LastChild : -1, Statements = -1, Brace = brace });
        _container = state;
        Advance();
    }

    private readonly void AttachLabel(int row, SourceSpan text, bool quoted = false) {
        if (text.IsEmpty)
            return;
        ref StateNodeData state = ref StateData(row);
        if (state.Embedded > 0)
            EmbeddedBlocks.Duplicate(_document, text, _document.Text(state.Id), "no state with a description can have it");
        SideTable<StateLabelData> labels = _document.Table<StateLabelData>();
        ReadOnlySpan<char> value = _document.Text(text);
        bool markdown = quoted && value.Length >= 2 && value[0] == '`' && value[^1] == '`' && !value[1..^1].Contains('`');
        int label = labels.Items.Add(new StateLabelData { Text = text, Markdown = markdown }) + 1;
        if (state.LastLabel == 0)
            state.FirstLabel = label;
        else
            labels.Items[state.LastLabel - 1].Next = label;
        state.LastLabel = label;
        state.Label = text;
        state.HasLabel = true;
        state.Kind = StateNodeKind.State;
    }

    // ----- composites and regions -----

    private void Close() {
        ref PooledBuffer<StateScope> scopes = ref Scopes;
        StateScope scope = scopes[scopes.Count - 1];
        if (scope.Row >= 0) {
            CloseRegion(scope);
            if (scope.Container != scope.Row && scope.Statements == 0)
                JoinRegions(scope);
            if (!scope.Reopened) {
                ref SyntaxRow row = ref _document.Row(scope.Row);
                row.Span = SourceSpan.FromBounds(row.Span.Start, Span(_token.Start, _token.End).End);
            }
        }
        scopes.RemoveLast();
        _container = Top.Container;
        Top.Statements++;
        Advance();
    }

    /// <summary>The first child of the block being read, or -1.</summary>
    private readonly int FirstChild(in StateScope scope) => scope.Last < 0 ? _document.Row(scope.Row).FirstChild : _document.Row(scope.Last).NextSibling;

    private void Region(SourceSpan divider) {
        ref StateScope scope = ref Top;
        if (scope.Row < 0)
            return;
        if (scope.Container == scope.Row) {
            // The statements read so far become the first region.
            int first = FirstChild(scope);
            int start = first < 0 ? divider.Start : _document.Row(first).Span.Start;
            int region = Add(SyntaxKind.StateRegion, SourceSpan.FromBounds(start, first < 0 ? start : Math.Max(start, _previousEnd)), scope.Row, default(StateRegionData));
            for (int child = FirstChild(scope); child != region;) {
                int next = _document.Row(child).NextSibling;
                Move(child, region);
                child = next;
            }
        }
        else {
            CloseRegion(scope);
        }

        scope.Container = Add(SyntaxKind.StateRegion, divider, scope.Row, default(StateRegionData));
        scope.Start = scope.End = -1;
        _container = scope.Container;
    }

    /// <summary>Moves a statement between a composite and its region; a direction then sets that one's.</summary>
    private readonly void Move(int statement, int parent) {
        _document.Reparent(statement, parent);
        if (_document.Row(statement).Kind == SyntaxKind.StateDirection)
            _document.Table<StateDirectionData>().Items[_document.Row(statement).Payload].Scope = parent;
    }

    /// <summary>Extends the open region, if any, over the statements read since its divider.</summary>
    private readonly void CloseRegion(in StateScope scope) {
        if (scope.Container == scope.Row)
            return;
        ref SyntaxRow region = ref _document.Row(scope.Container);
        region.Span = SourceSpan.FromBounds(region.Span.Start, Math.Max(region.Span.End, _previousEnd));
    }

    /// <summary>
    /// A composite whose last region has no statement is drawn without regions (Mermaid's D115): its statements go back to the
    /// composite, where they share one start and one end marker.
    /// </summary>
    private readonly void JoinRegions(in StateScope scope) {
        _document.Report(DiagnosticSeverity.Warning, _document.Row(scope.Container).Span, DiagnosticCode.InvalidRegion, EmptyRegion, default);
        int start = -1, end = -1;
        for (int region = FirstChild(scope); region >= 0 && _document.Row(region).Kind == SyntaxKind.StateRegion; region = _document.Row(region).NextSibling) {
            _document.Table<StateRegionData>().Items[_document.Row(region).Payload].Joined = true;
            for (int child = _document.Row(region).FirstChild; child >= 0;) {
                int next = _document.Row(child).NextSibling;
                Move(child, scope.Row);
                if (_document.Row(child).Kind == SyntaxKind.StateNode && StateData(child).Id.IsEmpty) {
                    ref int kept = ref StateData(child).Kind == StateNodeKind.Final ? ref end : ref start;
                    if (kept >= 0) {
                        Replace(child, kept);
                    }
                    else {
                        kept = child;
                        StateData(child).Scope = scope.Row;
                    }
                }
                child = next;
            }
        }
    }

    /// <summary>Gives the transitions of a marker to another one.</summary>
    private readonly void Replace(int marker, int kept) {
        StateData(marker).Undrawn = true;
        for (int row = marker + 1; row < _document.NodeCount; row++) {
            if (_document.Row(row).Kind != SyntaxKind.StateTransition)
                continue;
            ref StateTransitionData data = ref _document.Table<StateTransitionData>().Items[_document.Row(row).Payload];
            if (data.From == marker)
                data.From = kept;
            if (data.To == marker)
                data.To = kept;
        }
    }

    // ----- notes and styles -----

    private readonly void NoteStatement(Token token, SourceSpan span) {
        // Mermaid's note is a state statement too: a target nothing else names is drawn as a state.
        SourceSpan target = Span(token.Target, token.TargetEnd);
        Mention(target, target: false);
        Add(SyntaxKind.StateNote, span, _container, new StateNoteData {
            Target = target,
            Text = Trimmed(token.Text, token.TextEnd),
            Left = token.First,
            Block = token.Kind != Kind.Note,
        });
        if (token.Kind == Kind.NoteOpen)
            _document.Error(span, DiagnosticCode.UnclosedBlock);
    }

    private readonly void StyleStatement(Token token, SourceSpan span) {
        SourceSpan targets = Trimmed(token.Target, token.TargetEnd);
        SourceSpan value = Trimmed(token.Text, token.TextEnd);
        if (targets.IsEmpty) {
            _document.Error(span, DiagnosticCode.InvalidStyle);
            return;
        }
        if (value.IsEmpty || value.Of(_source) is ",") {
            // Mermaid accepts a statement that sets nothing.
            _document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.InvalidStyle);
            return;
        }
        SyntaxKind kind = (_text[token.Start] | 0x20) == 's' ? SyntaxKind.StyleStatement
            : Words(token.Start) - token.Start == 8 ? SyntaxKind.StyleClassDefinition : SyntaxKind.StyleClassAssignment;
        // Mermaid 13 refuses `classDef default` in a state diagram, at the id (diagram-state parser/cursor.ts CLASSDEF_DEFAULT).
        // After `class a,` at a line end Mermaid's class ids run on over the line break, so there the line is no classDef.
        if (kind == SyntaxKind.StyleClassDefinition && targets.Of(_source).Equals("default", StringComparison.OrdinalIgnoreCase) && !AfterOpenClassList(token.Start)) {
            _document.Error(targets, DiagnosticCode.InvalidStyle);
            return;
        }
        StyleStatements.Statement(_document, kind, span.Start, span.End, targets, value, _container);
    }

    /// <summary>Whether only blanks lie between <paramref name="start"/> and a preceding <c>class …,</c> line that ends in a comma.</summary>
    private readonly bool AfterOpenClassList(int start) {
        int p = start - 1;
        while (p >= 0 && char.IsWhiteSpace(_text[p]))
            p--;
        if (p < 0 || _text[p] != ',')
            return false;
        int line = _text[..p].LastIndexOf('\n') + 1;
        ReadOnlySpan<char> statement = _text[line..p].TrimStart();
        return statement.Length > 6 && statement.StartsWith("class", StringComparison.OrdinalIgnoreCase) && char.IsWhiteSpace(statement[5]);
    }
}
