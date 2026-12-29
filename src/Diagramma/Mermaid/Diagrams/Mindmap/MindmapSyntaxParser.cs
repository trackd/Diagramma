using System.Text;
using Diagramma.Text;

namespace Diagramma.Mermaid.Diagrams.Mindmap;

/// <summary>
/// Mindmap parser: Mermaid 13's tree lexer (the start conditions and rule order of v12's <c>mindmap.jison</c>) over the
/// <see cref="JisonText"/> view, and its statement grammar. The first node is the root, and each later node's parent is the nearest
/// earlier node with less indentation. A malformed statement reports one diagnostic and parsing resumes at the next line. As in
/// Mermaid, a node may not follow two blank or comment runs in a row (see <see cref="Run"/>). Unlike Mermaid, <c>[[text]]</c> is a subroutine, and a line may be an <c>accTitle</c> or
/// <c>accDescr</c> statement, as in kanban. The indentation stack is a pooled side table.
/// </summary>
internal ref struct MindmapSyntaxParser {
    private enum Kind : byte {
        Mindmap, SpaceLine, SpaceList, NodeId, ShapeStart, ShapeText, ShapeEnd, IconStart, Icon, IconEnd, ClassStart, Class, ClassEnd, Newline,
        /// <summary>Diagramma's own: <c>accTitle: …</c>, <c>accDescr: …</c> and <c>accDescr { … }</c> at the start of a line.</summary>
        AccTitle, AccDescr, AccDescrBlock,
        /// <summary>A character no rule takes: jison throws.</summary>
        Invalid,
        /// <summary>jison's <c>EOF</c>: the text ended outside every start condition.</summary>
        Eof,
        /// <summary>The text ended inside a shape, an icon or a class: jison returned no <c>EOF</c>.</summary>
        End,
        /// <summary>What jison matched without a token: the quotes of a string.</summary>
        None,
    }

    private enum State : byte { Initial, Node, String, Markdown, Icon, Class }

    private readonly record struct Token(Kind Kind, int Start, int End);

    /// <summary>Not in <c>[^\(\[\n\)\{\}]</c>, an id.</summary>
    private static readonly SearchValues<char> s_idStops = SearchValues.Create("([\n){}");
    /// <summary>Not in <c>[^\)\]\(\}]</c>, a shape's text.</summary>
    private static readonly SearchValues<char> s_shapeStops = SearchValues.Create(")](}");
    /// <summary>What a regex <c>.</c> does not take.</summary>
    private static readonly SearchValues<char> s_lineEnds = SearchValues.Create("\n\r\u2028\u2029");

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    private readonly int _n;
    private int _p;
    private State _state;
    private Token _token;
    private int _statement;
    private int _diagram;
    private int _last;
    private int _nodes;
    private bool _noBrace; // no `}` follows: an `accDescr {` was never closed, and no later one is

    /// <summary>An open node on the indentation stack.</summary>
    private struct MindmapLevel {
        /// <summary>The indentation in columns, which decides nesting.</summary>
        public int Indent;
        public int Row;
    }

    private MindmapSyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _n = jison.Length;
        _diagram = -1;
        _last = -1;
    }

    internal static void Parse(MermaidDocument document) {
        JisonText jison = JisonText.Build(document, v12Directives: false);
        try {
            var parser = new MindmapSyntaxParser(document, jison);
            parser.Run();
        }
        finally {
            jison.Release();
            document.Table<MindmapLevel>().Items.Clear();
        }
    }

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        int row = _document.AddRow(kind, span, parent, payload);
        for (int ancestor = parent; ancestor != _diagram; ancestor = _document.Row(ancestor).Parent) {
            ref SyntaxRow item = ref _document.Row(ancestor);
            item.Span = SourceSpan.FromBounds(item.Span.Start, span.End);
        }

        return row;
    }

    private readonly SourceSpan Span(int start, int end) => _jison.Span(start, end, _source.Length);

    /// <summary>The source of characters <paramref name="start"/>..<paramref name="end"/>, without the blanks around it.</summary>
    private readonly SourceSpan Trimmed(int start, int end) {
        SourceSpan span = Span(start, end);
        return SourceLines.Trim(_source, span.Start, span.End);
    }

    // ----- lexer --------------------------------------------------------------------------------------------------------------

    private readonly char At(int i) => i < _n ? _text[i] : '\0';

    private readonly int Until(SearchValues<char> stops, int i) => i < _n && _text[i..].IndexOfAny(stops) is var at and >= 0 ? i + at : _n;

    private readonly int Until(char c, int i) => _text[i..].IndexOf(c) is var at and >= 0 ? i + at : _n;

    private readonly int Spaces(int i) {
        while (i < _n && JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    /// <summary>Whether <paramref name="word"/> (lower case) is at <paramref name="i"/>, in any ASCII case.</summary>
    private readonly bool Literal(ReadOnlySpan<char> word, int i) => i + word.Length <= _n && Ascii.EqualsIgnoreCase(_text.Slice(i, word.Length), word);

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    private Token Emit(Kind kind, int end) {
        var token = new Token(kind, _p, end);
        _p = end;
        return token;
    }

    private Token Enter(State state, Kind kind, int end) {
        _state = state;
        return Emit(kind, end);
    }

    private Token Next() {
        while (true) {
            if (_p >= _n)
                return new(_state == State.Initial ? Kind.Eof : Kind.End, _n, _n);
            char c = _text[_p];
            Token token = _state switch {
                State.Initial => Initial(c),
                State.Node => Shaped(c),
                State.String => c == '"' ? Enter(State.Node, Kind.None, _p + 1) : Emit(Kind.ShapeText, Until('"', _p)),
                State.Markdown => Markdown(c),
                State.Icon => c == ')' ? Enter(State.Initial, Kind.IconEnd, _p + 1) : Emit(Kind.Icon, Until(')', _p)),
                _ => c switch {
                    '\n' => Enter(State.Initial, Kind.ClassEnd, _p + 1),
                    '\r' or '\u2028' or '\u2029' => Enter(State.Initial, Kind.Invalid, _p + 1),
                    _ => Enter(State.Initial, Kind.Class, Until(s_lineEnds, _p)),
                },
            };
            if (token.Kind != Kind.None)
                return token;
        }
    }

    /// <summary>INITIAL: mindmap.jison's rules in order.</summary>
    private Token Initial(char c) {
        int p = _p;
        // `\s*\%\%.*`
        int text = Spaces(p);
        if (At(text) == '%' && At(text + 1) == '%')
            return Emit(Kind.SpaceLine, Until(s_lineEnds, text + 2));
        if (text > p) {
            // `[\s]+[\n]` back from the end of the blanks to their last line break, `[\n]+`, then `[\s]+`.
            int line = _text[(p + 1)..text].LastIndexOf('\n');
            return line >= 0 ? Emit(_text[p..(p + line + 2)].ContainsAnyExcept('\n') ? Kind.SpaceLine : Kind.Newline, p + line + 2)
                : c == '\n' ? Emit(Kind.Newline, p + 1) : Emit(Kind.SpaceList, text);
        }
        if (c is 'm' or 'M' && Literal("mindmap", p) && !IsWord(At(p + 7)))
            return Emit(Kind.Mindmap, p + 7);
        if (c == ':' && At(p + 1) == ':') {
            if (At(p + 2) == ':')
                return Enter(State.Class, Kind.ClassStart, p + 3);
            if (Literal("::icon(", p))
                return Enter(State.Icon, Kind.IconStart, p + 7);
        }
        if (c == 'a' && Accessibility() is { Kind: not Kind.None } accessibility)
            return accessibility;
        int open = (c, At(p + 1)) switch {
            ('-', ')') or ('(', '-' or '(') or (')', ')') or ('{', '{') => 2,
            ('(' or ')' or '[', _) => 1,
            _ => 0,
        };
        if (open > 0)
            return Enter(State.Node, Kind.ShapeStart, p + open);
        int end = Until(s_idStops, p);
        return end > p ? Emit(Kind.NodeId, end) : Emit(Kind.Invalid, p + 1);
    }

    /// <summary>An accessibility statement, where only blanks stand before it on its line.</summary>
    private Token Accessibility() {
        ReadOnlySpan<char> rest = _text[_p.._n];
        bool title = rest.StartsWith("accTitle");
        if (!title && !rest.StartsWith("accDescr") || !_text[(_text[.._p].LastIndexOf('\n') + 1).._p].IsWhiteSpace())
            return new(Kind.None, _p, _p);
        int at = _p + 8;
        while (At(at) is ' ' or '\t')
            at++;
        if (At(at) == ':')
            return Emit(title ? Kind.AccTitle : Kind.AccDescr, Until('\n', at));
        if (!title && At(at) == '{' && !_noBrace) {
            int close = Until('}', at);
            if (close < _n)
                return Emit(Kind.AccDescrBlock, close + 1);
            _noBrace = true;
        }
        return new(Kind.None, _p, _p);
    }

    /// <summary>NODE: a string's opening quote, a closer, which ends any shape, or the text.</summary>
    private Token Shaped(char c) {
        int p = _p;
        char next = At(p + 1);
        if (c == '"')
            return next == '`' ? Enter(State.Markdown, Kind.None, p + 2) : Enter(State.String, Kind.None, p + 1);
        int close = (c, next) switch {
            (')', ')') or ('}', '}') or ('(', '-' or '(') or ('-', ')') => 2,
            (')' or ']' or '(', _) => 1,
            _ => 0,
        };
        if (close > 0)
            return Enter(State.Initial, Kind.ShapeEnd, p + close);
        // A lone `}` takes the rest of its line.
        return Emit(Kind.ShapeText, c == '}' ? Until(s_lineEnds, p) : Until(s_shapeStops, p));
    }

    /// <summary>NSTR2: <c>[^`"]+</c>, then a backtick and a quote; either alone matches no rule.</summary>
    private Token Markdown(char c) {
        if (c is not ('`' or '"'))
            return Emit(Kind.ShapeText, _text[_p..].IndexOfAny('`', '"') is var at and >= 0 ? _p + at : _n);
        return c == '`' && At(_p + 1) == '"' ? Enter(State.Node, Kind.None, _p + 2) : Emit(Kind.Invalid, _p + 1);
    }

    // ----- grammar ------------------------------------------------------------------------------------------------------------

    private void Advance() => _token = Next();

    private void Run() {
        _document.Table<MindmapLevel>().Items.Clear();
        Advance();
        while (_token.Kind is Kind.SpaceLine or Kind.Newline)
            Advance();
        SourceSpan keyword = Span(_token.Start, _token.End);
        _diagram = _document.AddRow(SyntaxKind.MindmapDiagram, SourceSpan.FromBounds(keyword.Start, _source.Length), 0,
            _document.Table<MindmapDiagramData>().Items.Add(new MindmapDiagramData { Keyword = keyword }));
        // Mermaid 13's `statement stop`: a statement (a node, or a SPACELINE where a statement may start) wants a stop, a line
        // break or a SPACELINE, before the next one; so a node right after two SPACELINEs in a row is a syntax error.
        bool stop = false;
        if (_token.Kind == Kind.Mindmap) {
            Advance();
            stop = HeaderBlanks();
        }
        else {
            Fail(DiagnosticCode.ExpectedHeader);
        }
        while (_token.Kind is not (Kind.Eof or Kind.End)) {
            if (_token.Kind is Kind.Newline or Kind.SpaceLine) {
                // This lexer reads a run of bare line breaks as one NEWLINE; Mermaid's reads two or more as a SPACELINE.
                bool spaceLine = _token.Kind == Kind.SpaceLine || _token.End - _token.Start > 1;
                stop = !stop && spaceLine;
                Advance();
            }
            else if (stop) {
                _statement = _token.Start;
                Fail(DiagnosticCode.UnexpectedToken);
                stop = false;
            }
            else {
                // After a failed statement the parse already went on at the next line.
                int reported = _document.Diagnostics.Length;
                Statement();
                stop = _document.Diagnostics.Length == reported;
            }
        }

        // Mermaid 13 wants a line break, or anything, after the header: the header alone is a syntax error.
        if (keyword.End == _source.Length && !_document.HasErrors)
            _document.Error(SourceSpan.FromBounds(_source.Length, _source.Length), DiagnosticCode.EmptyDiagram);
    }

    /// <summary>
    /// Mermaid 13's <c>MINDMAP [NL] statement stop</c>: a blank run right after the header that is more than one line break
    /// (<c>[\s]+[\n]</c>, a SPACELINE: blanks behind the keyword, a cut directive on its line, or a blank or cut directive line
    /// below it) is a statement of its own, so a line break must follow it and a node cannot. The statement after it reports one
    /// diagnostic and is skipped. Returns whether that SPACELINE statement still wants its stop.
    /// </summary>
    private bool HeaderBlanks() {
        // This lexer reads a run of bare line breaks as one NEWLINE; Mermaid's reads two or more as a SPACELINE.
        if (!(_token.Kind == Kind.SpaceLine || _token.Kind == Kind.Newline && _token.End - _token.Start > 1))
            return false;
        Advance();
        if (_token.Kind is Kind.Newline or Kind.SpaceLine or Kind.Eof or Kind.End)
            return true;
        _statement = _token.Start;
        Fail(DiagnosticCode.UnexpectedToken); // at the indentation too: a statement must not start this line
        return false;
    }

    /// <summary>
    /// Reports an error at the current token and skips to the next line. Mermaid reports at the token's start, blanks
    /// included when the token is a run of them, or a character no rule takes.
    /// </summary>
    private void Fail(DiagnosticCode code) {
        SourceSpan span = Trimmed(_token.Start, _token.End);
        if (_token.Kind is Kind.SpaceList or Kind.SpaceLine or Kind.Invalid) {
            int start = Span(_token.Start, _token.End).Start;
            span = SourceSpan.FromBounds(start, Math.Max(start, span.End));
        }
        Fail(code, span);
    }

    private void Fail(DiagnosticCode code, SourceSpan span) {
        _document.Error(span, code);
        // A token on a later line than its statement's first starts the next statement itself.
        if (_token.Kind is Kind.End or Kind.Eof or Kind.Newline or Kind.SpaceLine || _text[_statement.._token.Start].Contains('\n'))
            return;
        Resume(_token.End);
    }

    /// <summary>Goes on at the end of the line that holds <paramref name="at"/>.</summary>
    private void Resume(int at) {
        _state = State.Initial;
        _p = Until('\n', at);
        Advance();
    }

    /// <summary>jison's <c>statement stop</c>.</summary>
    private void Statement() {
        _statement = _token.Start;
        int indent = 0;
        if (_token.Kind == Kind.SpaceList) {
            indent = _token.End - _token.Start; // every indentation character, a tab included, is one column
            Advance();
        }
        switch (_token.Kind) {
            case Kind.NodeId or Kind.ShapeStart:
                if (!Node(indent))
                    return;
                break;
            case Kind.IconStart:
                if (!Icon())
                    return;
                break;
            case Kind.ClassStart:
                if (!Class())
                    return;
                break;
            case Kind.AccTitle or Kind.AccDescr or Kind.AccDescrBlock: {
                bool block = _token.Kind == Kind.AccDescrBlock;
                int value = _text[_token.Start..].IndexOf(block ? '{' : ':') + _token.Start + 1;
                SourceSpan span = Trimmed(_token.Start, _token.End);
                Preamble.AddAccessible(_document, _token.Kind == Kind.AccTitle, span.Start, span.End, Trimmed(value, _token.End - (block ? 1 : 0)), block);
                Advance();
                break;
            }
            case Kind.Newline or Kind.SpaceLine or Kind.Eof:
                return;
            default:
                Fail(DiagnosticCode.UnexpectedToken);
                return;
        }
        if (_token.Kind is not (Kind.Newline or Kind.SpaceLine or Kind.Eof))
            Fail(DiagnosticCode.UnexpectedToken);
    }

    /// <summary><c>::icon(name)</c>, for the node before it; an empty one sets nothing.</summary>
    private bool Icon() {
        Token open = _token;
        Advance();
        Token icon = _token;
        if (icon.Kind == Kind.Icon)
            Advance();
        if (_token.Kind != Kind.IconEnd) {
            _document.Error(Trimmed(open.Start, icon.End), DiagnosticCode.UnexpectedToken);
            Resume(open.End);
            return false;
        }
        if (icon.Kind == Kind.Icon) {
            if (_last < 0) {
                Fail(DiagnosticCode.UnexpectedToken, Span(open.Start, _token.End));
                return false;
            }
            SourceSpan value = Trimmed(icon.Start, icon.End);
            int space = _document.Text(value).LastIndexOf(' ');
            Add(SyntaxKind.MindmapIcon, Span(open.Start, _token.End), _last,
                new MindmapIconData { Value = value, Name = space < 0 ? value : SourceSpan.FromBounds(value.Start + space + 1, value.End) });
        }
        Advance();
        return true;
    }

    /// <summary><c>:::names</c>, for the node before it; a bare one sets nothing.</summary>
    private bool Class() {
        Token open = _token;
        Advance();
        if (_token.Kind is not (Kind.Class or Kind.ClassEnd)) {
            Fail(DiagnosticCode.UnexpectedToken);
            return false;
        }
        if (_token.Kind == Kind.Class) {
            if (_last < 0) {
                Fail(DiagnosticCode.UnexpectedToken, Trimmed(open.Start, _token.End));
                return false;
            }
            SourceSpan names = Trimmed(_token.Start, _token.End);
            if (!names.IsEmpty)
                Add(SyntaxKind.MindmapClass, Trimmed(open.Start, _token.End), _last, new MindmapClassData { Names = names });
        }
        Advance();
        return true;
    }

    /// <summary><c>id</c>, <c>id</c> and a shape, or a shape alone. A node whose shape fails is kept, so that the lines after it nest as written.</summary>
    private bool Node(int indent) {
        Token first = _token;
        var data = new MindmapNodeData { Indent = indent };
        int end = first.End;
        if (first.Kind == Kind.NodeId) {
            data.Label = Trimmed(first.Start, first.End);
            Advance();
        }
        if (_token.Kind != Kind.ShapeStart)
            return Place(Trimmed(first.Start, end), data);

        data.Id = data.Label;
        Token open = _token;
        if (_text[open.Start] == '[' && Subroutine() is var close and >= 0) {
            data.Label = Span(open.End + 1, close);
            data.Shape = MindmapNodeShape.Subroutine;
            (_state, _p) = (State.Initial, close + 2);
            Advance();
            return Place(Span(first.Start, close + 2), data);
        }
        Advance();
        Token text = _token;
        if (text.Kind == Kind.ShapeText)
            Advance();
        if (text.Kind != Kind.ShapeText || _token.Kind != Kind.ShapeEnd) {
            // Without an id the label is also the node's name in Mermaid, so it cannot be empty.
            DiagnosticCode code = text.Kind == Kind.ShapeEnd && data.Id.IsEmpty ? DiagnosticCode.InvalidIdentifier : DiagnosticCode.UnterminatedShape;
            int line = Until('\n', open.End);
            // Mermaid fails at the token that does not fit: what follows the opening, or the text; at a string's quote
            // when the text ends inside it.
            Token failed = text.Kind != Kind.ShapeText ? text : _token;
            int at = failed.Kind != Kind.End ? failed.Start
                : text.Kind == Kind.ShapeText && text.Start > 0 && _text[text.Start - 1] == '"' ? text.Start - 1 : open.Start;
            SourceSpan shape = Trimmed(open.Start, line);
            int from = Span(at, at).Start;
            _document.Error(SourceSpan.FromBounds(from, Math.Max(from, shape.End)), code);
            Place(Trimmed(first.Start, line), data);
            Resume(open.End);
            return false;
        }
        data.Label = Span(open.End, _token.Start);
        data.Shape = _text[open.Start..open.End] switch {
            "[" => MindmapNodeShape.Square,
            "(" => _text[_token.Start.._token.End] is ")" ? MindmapNodeShape.Rounded : MindmapNodeShape.Cloud,
            "((" => MindmapNodeShape.Circle,
            ")" => MindmapNodeShape.Cloud,
            "))" => MindmapNodeShape.Bang,
            "{{" => MindmapNodeShape.Hexagon,
            _ => MindmapNodeShape.Default,
        };
        SourceSpan span = Span(first.Start, _token.End);
        Advance();
        return Place(span, data);
    }

    /// <summary>Where the <c>]]</c> of a <c>[[text]]</c> at the current token is, on its line; or -1.</summary>
    private readonly int Subroutine() {
        int start = _token.End + 1;
        if (At(_token.End) != '[')
            return -1;
        int close = _text[start..Until('\n', start)].IndexOf("]]");
        return close > 0 ? start + close : -1;
    }

    /// <summary>Adds a node under the nearest open node with less indentation; a second root is an error.</summary>
    private bool Place(SourceSpan span, MindmapNodeData data) {
        ref PooledBuffer<MindmapLevel> levels = ref _document.Table<MindmapLevel>().Items;
        int open = levels.Count;
        while (open > 0 && levels[open - 1].Indent >= data.Indent)
            open--;
        if (_last >= 0 && open == 0) {
            // A second root: the stack is left as it was, so the lines after it still nest under the first root.
            _document.Error(span, DiagnosticCode.InvalidItem);
            return true;
        }

        while (levels.Count > open)
            levels.RemoveLast();

        int parent = levels.Count == 0 ? _diagram : levels[levels.Count - 1].Row;
        data.Ordinal = _nodes++;
        data.ParentOrdinal = parent == _diagram ? -1 : _document.Table<MindmapNodeData>().Items[_document.Row(parent).Payload].Ordinal;
        int row = Add(SyntaxKind.MindmapNode, span, parent, data);
        if (!data.Id.IsEmpty && _document.FindId(_document.Text(data.Id)) < 0)
            _document.AddId(data.Id, row);
        levels.Add(new MindmapLevel { Indent = data.Indent, Row = row });
        _last = row;
        return true;
    }
}
