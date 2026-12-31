using System.Runtime.InteropServices;

namespace Diagramma.Mermaid.Diagrams.Agentflow;

/// <summary>
/// Mermaid 13's agentflow grammar (<c>shared/parser/flow-parser.ts</c> with <c>diagram-agentflow/parser/parser.ts</c>) by recursive
/// descent over the tokens of <see cref="AgentflowLexer"/>. Each rule returns false after it has reported one diagnostic; the
/// statement loop then reads on from the next statement, or from the line behind a label that was never closed. Nodes, edges,
/// properties and styles are the flowchart's rows.
/// </summary>
internal ref partial struct AgentflowSyntaxParser : IDisposable {
    /// <summary>Mermaid's limits on reading again after an error, and on the edges one <c>a &amp; b --&gt; c &amp; d</c> may bring the diagram to.</summary>
    private const int MaxRestarts = 64, MaxMultipliedEdges = 5000;

    private static readonly SearchValues<char> s_controls = SearchValues.Create(
        "\0\u0001\u0002\u0003\u0004\u0005\u0006\u0007\b\v\f\u000e\u000f\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f");
    private static readonly SearchValues<char> s_breaks = SearchValues.Create("\r\n");
    private static readonly SearchValues<char> s_boundaries = SearchValues.Create("\r\n;");
    private static readonly SearchValues<char> s_upperOrUnderscore = SearchValues.Create("_ABCDEFGHIJKLMNOPQRSTUVWXYZ");

    /// <summary>A node of a <c>&amp;</c> group, kept as a side table so it is pooled with the document.</summary>
    private struct Member {
        /// <summary>The node, or -1 where the id names an edge.</summary>
        internal int Row;
        internal SourceSpan Id;
    }

    /// <summary>An open <c>flow</c> or <c>global</c>.</summary>
    private struct Scope {
        internal int Row;
        /// <summary>Where its members start among the pending ones; those of a flow in it are gone when it ends.</summary>
        internal int Members;
        /// <summary>What this opening writes for the flow, which takes it at its <c>end</c>: of a flow opened twice, the one that ends last wins.</summary>
        internal LabelText Title;
        internal DiagramDirection? Direction;
        /// <summary>Its first line was wrong, which is reported already.</summary>
        internal bool Failed;
    }

    /// <summary>What an open flow mentions, until its <c>end</c> claims it.</summary>
    private struct PendingMember {
        internal int Row;
    }

    /// <summary>A piece of a label, between its quotes and comments.</summary>
    private struct Piece {
        internal int Start, End;
    }

    /// <summary>A label as written: its range in the document's view, and how Mermaid types it.</summary>
    private struct LabelText {
        internal SourceSpan Span;
        internal FlowchartLabelFlags Flags;
        internal AgentflowLabelType Type;
    }

    /// <summary>The bracketed shape behind an id.</summary>
    private struct ShapeText {
        internal string? Name;
        internal FlowchartNodeShape Shape;
        internal SourceSpan Span;
        internal LabelText Label;
    }

    /// <summary>A bracket or label that is open, for the error when it is never closed.</summary>
    private struct Opener {
        internal int Start, End;
        internal DiagnosticCode Code;
    }

    private readonly MermaidDocument _document;
    private readonly SideTable<FlowchartNodeData> _nodes;
    private readonly SideTable<FlowchartEdgeData> _edges;
    private readonly SideTable<Member> _members;
    private readonly SideTable<Scope> _scopes;
    private readonly SideTable<Piece> _pieces;
    private readonly SideTable<PendingMember> _pending;
    private AgentflowText _text;
    private AgentflowLexer _lex;

    private AgentflowToken _lastKind;
    private int _lastStart, _lastEnd; // the last token consumed, without the quotes around it
    private int _control; // the next control character, or the end
    private Opener _open, _outer;
    private int _restart, _lastRestart, _restarts;
    private int _directives; // the source is searched for cut directives up to here; -1 behind the last one

    private int _closeOrder, _closures;
    private Dictionary<string, int>? _edgeIds; // the first edge with each id, written or generated
    private Dictionary<string, int>? _ends; // the row that stands for an edge's id where a link names it as a node
    private Dictionary<string, int>? _flowIds; // the flow each generated id was given to
    private Dictionary<(int From, int To), int>? _links; // how many edges each pair of nodes has; null until it is needed
    private Dictionary<int, int>? _firsts; // the node that had the id of a flow before it, for which the pairs are counted
    private bool _redirected;
    private int _diagram;
    private int _scope; // the innermost open flow or global, or the diagram

    // The text of a metadata block where it is not what stands in the source, and where each character of it stands in the text.
    private PooledBuffer<char> _data;
    private PooledBuffer<int> _dataFrom;

    private AgentflowSyntaxParser(MermaidDocument document) {
        _document = document;
        _nodes = document.Table<FlowchartNodeData>();
        _edges = document.Table<FlowchartEdgeData>();
        _scopes = document.Table<Scope>();
        _members = document.Table<Member>();
        _pieces = document.Table<Piece>();
        _pending = document.Table<PendingMember>();
        _text = new AgentflowText(document);
        _lex = new AgentflowLexer(_text.Chars, _text.Start);
        _diagram = _scope = -1;
        _restart = _lastRestart = -1;
        _control = NextControl(_text.Start);
        _directives = Math.Max(document.BodyStart, document.HeaderWordEnd);
    }

    /// <summary>Parses <see cref="MermaidDocument.Source"/> into a freshly reset document.</summary>
    internal static void Parse(MermaidDocument document) {
        var parser = new AgentflowSyntaxParser(document);
        try {
            parser.Run();
        }
        finally {
            parser.Dispose();
        }
    }

    public void Dispose() {
        _lex.Dispose();
        _text.Dispose();
        _data.Release();
        _dataFrom.Release();
    }

    private readonly ref FlowchartNodeData NodeData(int row) => ref _nodes.Items[_document.Row(row).Payload];
    private readonly SyntaxKind KindOf(int row) => _document.Row(row).Kind;
    private readonly ReadOnlySpan<char> Written(SourceSpan span) => span.Of(_document.SourceText);

    private void Run() {
        Header();
        while (_lex.Kind != AgentflowToken.End) {
            if (!Item())
                Recover();
        }
        Directives(int.MaxValue);
        if (_redirected)
            Resolve();
        // Outermost first: Mermaid 13's first error is the earliest unclosed block.
        for (int i = 0; i < _scopes.Items.Count; i++) {
            if (!_scopes.Items[i].Failed)
                _document.Error(_document.Row(_scopes.Items[i].Row).Span, DiagnosticCode.UnclosedSubgraph);
        }
    }

    // ----- tokens -----

    private void Advance() {
        (_lastKind, _lastStart, _lastEnd) = (_lex.Kind, _lex.Start, _lex.End);
        _lex.Next();
        if (_lex.End > _control && _lex.Kind.In(AgentflowTokens.Free)) {
            if (_control < _lex.Start)
                _control = NextControl(_lex.Start);
            if (_control < _lex.End) {
                _document.Error(_text.Span(_control, _control + 1), DiagnosticCode.ControlCharacter);
                _control = NextControl(_lex.End);
            }
        }
    }

    private readonly int NextControl(int at) => _text.Chars[at..].IndexOfAny(s_controls) is var next and >= 0 ? at + next : int.MaxValue;

    private readonly char At(int at) => at >= 0 && at < _text.Chars.Length ? _text.Chars[at] : '\0';

    private readonly bool IsBlank(int at) => JavaScriptWhitespace.IsSpace(_text.Chars[at]);

    private readonly void Trim(ref int start, ref int end) {
        while (start < end && IsBlank(start))
            start++;
        while (end > start && IsBlank(end - 1))
            end--;
    }

    /// <summary>Where the current token starts, with the quote or keyword before it that is no token.</summary>
    private readonly int TokenStart() {
        int start = _lex.Start;
        switch (_lex.Kind) {
            case AgentflowToken.String:
                return start - 1;
            case AgentflowToken.Markdown:
                return At(start - 1) == '`' ? start - 2 : start - 1;
            case AgentflowToken.ClickTarget or AgentflowToken.MultilineDescription:
                return _lex.KeywordStart;
            default:
                while (start < _lex.End - 1 && IsBlank(start))
                    start++;
                return start;
        }
    }

    /// <summary>Where the last token ends, with the quote or brace behind it that is no token and without the blanks it took.</summary>
    private readonly int LastEnd() {
        int end = _lastEnd;
        switch (_lastKind) {
            case AgentflowToken.String when At(end) == '"':
                return end + 1;
            case AgentflowToken.Markdown when At(end) == '`':
                return At(end + 1) == '"' ? end + 2 : end + 1;
            case AgentflowToken.MultilineDescription when At(end) == '}':
                return end + 1;
            case AgentflowToken.Arguments when At(end) == ')':
                return end + 1;
            case AgentflowToken.Callback when At(end) == '(':
                return _lex.Kind == AgentflowToken.Arguments || _text.Chars[end..].IndexOf(')') is not (var close and >= 0) ? end : end + close + 1;
            default:
                int start = _lastStart;
                Trim(ref start, ref end);
                return end;
        }
    }

    /// <summary>The source range of the statement that starts at <paramref name="start"/>, up to the last token.</summary>
    private readonly SourceSpan Statement(int start) => _text.Span(start, Math.Max(start, LastEnd()));

    // ----- errors -----

    private bool Fail(DiagnosticCode code) {
        // LINK and START_LINK start `\s*`: Mermaid reports them with the blanks before them.
        int start = _lex.Kind is AgentflowToken.Link or AgentflowToken.StartLink ? _lex.Start : TokenStart();
        return Fail(code, start, Math.Max(start, _lex.End));
    }

    /// <summary>Reports what stands at the current token, and where to read on.</summary>
    private bool Fail(DiagnosticCode code, int start, int end) {
        AgentflowToken kind = _lex.Kind;
        int length = _text.Chars.Length;
        if (kind == AgentflowToken.End && _lastKind is AgentflowToken.String or AgentflowToken.Markdown && _lastEnd >= length) {
            int quote = _lastKind == AgentflowToken.Markdown && At(_lastStart - 1) == '`' ? _lastStart - 2 : _lastStart - 1;
            _document.Error(_text.Span(quote, length), DiagnosticCode.UnterminatedString);
            Restart(LineBreak(quote));
            return false;
        }
        if (_open.Code != default && (kind == AgentflowToken.End || _text.Chars[_open.Start..Math.Max(start, _open.Start)].IndexOfAny(s_breaks) >= 0)) {
            _document.Error(_text.Span(_open.Start, Math.Max(_open.End, LineBreak(_open.End))), _open.Code);
            Restart(LineBreak(_open.End));
            return false;
        }
        // The tokens behind the error may come from a label that the bad text opened: read again from the next statement.
        bool line = _open.Code != default || kind.In(AgentflowTokens.Inside) || (kind == AgentflowToken.Error && At(_lex.Start) == '#');
        Restart(line ? LineBreak(start) : Find(s_boundaries, start));
        // Mermaid 13 reports a statement the text ends in before the newlines at the text's end.
        SourceSpan at = _text.Span(start, end);
        if (start >= length) {
            ReadOnlySpan<char> source = _document.AuthoredText;
            int stop = Math.Min(at.Start, source.Length);
            if (source[stop..].IsWhiteSpace())
                at = new(source[..stop].TrimEnd("\r\n").Length, 0);
        }
        _document.Error(at, code);
        return false;
    }

    private readonly int Find(SearchValues<char> stops, int at) => _text.Chars[at..].IndexOfAny(stops) is var stop and >= 0 ? at + stop : _text.Chars.Length;

    private readonly int LineBreak(int at) => Find(s_breaks, Math.Min(at, _text.Chars.Length));

    private void Restart(int at) {
        if (at > _lastRestart && _restarts < MaxRestarts)
            _restart = at;
    }

    /// <summary>Goes to the next statement after an error.</summary>
    private void Recover() {
        (_open, _outer) = (default, default);
        if (_restart < 0) {
            while (!_lex.Kind.In(AgentflowTokens.Boundary))
                Advance();
            return;
        }
        _lex.Restart(_lastRestart = _restart);
        _restart = -1;
        _restarts++;
        Advance();
    }

    private void Open(DiagnosticCode code) {
        _outer = _open;
        _open = new() { Start = _lex.Start, End = _lex.End, Code = code };
        Advance();
    }

    private bool Close(AgentflowToken kind, DiagnosticCode code) {
        if (_lex.Kind != kind)
            return Fail(code);
        (_open, _outer) = (_outer, default);
        Advance();
        return true;
    }

    private bool Expect(AgentflowToken kind, DiagnosticCode code) {
        if (_lex.Kind != kind)
            return Fail(code);
        Advance();
        return true;
    }

    /// <summary>The end of a statement.</summary>
    private bool Separator(DiagnosticCode code) {
        if (!_lex.Kind.In(AgentflowTokens.LineEnd))
            return Fail(code);
        Advance();
        return true;
    }

    /// <summary>One or more tokens of <paramref name="set"/>, which stand side by side.</summary>
    private bool Run(ulong set, DiagnosticCode code, out int start, out int end) {
        start = end = _lex.Start;
        if (!_lex.Kind.In(set))
            return Fail(_lex.Kind.In(AgentflowTokens.Keywords) && set == AgentflowTokens.Id ? DiagnosticCode.ReservedIdentifier : code);
        do {
            end = _lex.End;
            Advance();
        } while (_lex.Kind.In(set));
        return true;
    }

    private bool Id(DiagnosticCode code, out SourceSpan id) {
        bool read = Run(AgentflowTokens.Id, code, out int start, out int end);
        id = read ? _text.Read(start, end) : default;
        return read;
    }

    /// <summary>Records the directives cut before the source offset <paramref name="end"/>.</summary>
    private void Directives(int end) {
        ReadOnlySpan<char> source = _document.AuthoredText;
        while (_directives >= 0 && _directives < end) {
            int open = source[Math.Min(_directives, source.Length)..].IndexOf("%%{", StringComparison.Ordinal);
            if (open < 0) {
                _directives = -1;
                return;
            }
            _directives += open;
            if (_directives >= end)
                return;
            int next = Preamble.AuthoredDirective(_document, _directives);
            _directives = next < 0 ? _directives + 3 : next;
        }
    }

    // ----- labels -----

    /// <summary>
    /// A string, or text of <paramref name="set"/>; more text may follow either. <see cref="Compose(ref LabelText)"/> gives its range, once the
    /// bracket around it is closed: an error in it reads its lines again, so the view must not change before.
    /// </summary>
    private bool Label(ulong set, DiagnosticCode code, out LabelText label) {
        label = default;
        AgentflowToken first = _lex.Kind;
        if (first is not (AgentflowToken.String or AgentflowToken.Markdown) && !first.In(set))
            return Fail(code);
        ref PooledBuffer<Piece> pieces = ref _pieces.Items;
        pieces.Clear();
        do {
            if (pieces.Count > 0 && pieces[pieces.Count - 1].End == _lex.Start)
                pieces[pieces.Count - 1].End = _lex.End;
            else
                pieces.Add(new() { Start = _lex.Start, End = _lex.End });
            Advance();
        } while (_lex.Kind.In(set));

        bool markdown = first == AgentflowToken.Markdown;
        label.Type = markdown ? AgentflowLabelType.Markdown : first == AgentflowToken.String ? AgentflowLabelType.String : AgentflowLabelType.Text;
        label.Flags = FlowchartLabelFlags.Present | (first == AgentflowToken.String || markdown ? FlowchartLabelFlags.Quoted : 0);
        return true;
    }

    /// <summary>Whether the last token is a string without its closing quote, which takes the rest of the text.</summary>
    private readonly bool Unclosed => _lastKind is AgentflowToken.String or AgentflowToken.Markdown && _lastEnd >= _text.Chars.Length;

    /// <summary>The range of the label read last. Its blanks and quotes are no part of it.</summary>
    private void Compose(ref LabelText label) {
        ref PooledBuffer<Piece> pieces = ref _pieces.Items;
        label.Span = Compose(ref pieces, label.Type == AgentflowLabelType.Markdown);
        // A string may have backticks that do not make it markdown.
        if (label.Type == AgentflowLabelType.String && Written(label.Span) is ['`', .., '`'])
            label.Flags |= FlowchartLabelFlags.Literal;
    }

    private SourceSpan Compose(ref PooledBuffer<Piece> pieces, bool markdown) {
        int start = pieces[0].Start, end = pieces[0].End;
        if (pieces.Count == 1) {
            // The span of markdown keeps its backticks, by which it is told.
            if (markdown && At(start - 1) == '`' && At(end) == '`')
                (start, end) = (start - 1, end + 1);
            else
                Trim(ref start, ref end);
            return _text.Read(start, end);
        }

        // Comments or quotes stand between the pieces: the view has them moved together.
        int at = _text.Source(start) - (markdown ? 1 : 0), from = at;
        if (markdown)
            _text.Write(at++, '`');
        foreach (Piece piece in pieces.Span)
            _text.Write(ref at, piece.Start, piece.End);
        ReadOnlySpan<char> view = _document.SourceText;
        while (from < at && JavaScriptWhitespace.IsSpace(view[from]))
            from++;
        while (at > from && JavaScriptWhitespace.IsSpace(view[at - 1]))
            at--;
        if (markdown)
            _text.Write(at++, '`');
        int stop = _text.Source(pieces[pieces.Count - 1].End - 1) + 1;
        if (at < stop)
            _text.Blank(at, stop);
        return SourceSpan.FromBounds(from, at);
    }

    /// <summary>Takes the quotes off text that has one at both ends, as <c>[/ "a" /]</c> does.</summary>
    private readonly void Unquote(ref LabelText label) {
        ReadOnlySpan<char> text = _document.SourceText.Slice(label.Span.Start, label.Span.Length);
        if (label.Type == AgentflowLabelType.Text && text.Length > 1 && text[0] == '"' && text[^1] == '"')
            label.Span = SourceSpan.FromBounds(label.Span.Start + 1, label.Span.End - 1);
    }

    /// <summary>The bracketed shape at the current token, if there is one.</summary>
    private bool Shape(out ShapeText shape) {
        shape = default;
        AgentflowToken open = _lex.Kind;
        (string? name, FlowchartNodeShape kind, AgentflowToken close) = open switch {
            AgentflowToken.SquareStart => ("square", FlowchartNodeShape.Rectangle, AgentflowToken.SquareEnd),
            AgentflowToken.RoundStart => ("round", FlowchartNodeShape.Rounded, AgentflowToken.RoundEnd),
            AgentflowToken.DiamondStart => ("diamond", FlowchartNodeShape.Rhombus, AgentflowToken.DiamondEnd),
            AgentflowToken.StadiumStart => ("stadium", FlowchartNodeShape.Stadium, AgentflowToken.StadiumEnd),
            AgentflowToken.SubroutineStart => ("subroutine", FlowchartNodeShape.Subroutine, AgentflowToken.SubroutineEnd),
            AgentflowToken.CylinderStart => ("cylinder", FlowchartNodeShape.Cylinder, AgentflowToken.CylinderEnd),
            AgentflowToken.DoubleCircleStart => ("doublecircle", FlowchartNodeShape.DoubleCircle, AgentflowToken.DoubleCircleEnd),
            AgentflowToken.EllipseStart => ("ellipse", FlowchartNodeShape.Ellipse, AgentflowToken.EllipseEnd),
            AgentflowToken.TrapezoidStart => ("trapezoid", FlowchartNodeShape.Trapezoid, AgentflowToken.TrapezoidEnd),
            AgentflowToken.InvertedStart => ("inv_trapezoid", FlowchartNodeShape.TrapezoidAlternate, AgentflowToken.InvertedEnd),
            AgentflowToken.TagEnd => ("odd", FlowchartNodeShape.Asymmetric, AgentflowToken.SquareEnd),
            AgentflowToken.Properties => ("rect", FlowchartNodeShape.Rectangle, AgentflowToken.SquareEnd),
            _ => (null, default, default),
        };
        if (name is null)
            return true;
        int start = _lex.Start;
        Open(DiagnosticCode.UnterminatedShape);
        bool twice = false;
        if (open is AgentflowToken.RoundStart or AgentflowToken.DiamondStart && _lex.Kind == open) {
            twice = true;
            (name, kind) = open == AgentflowToken.RoundStart ? ("circle", FlowchartNodeShape.Circle) : ("hexagon", FlowchartNodeShape.Hexagon);
            Open(DiagnosticCode.UnterminatedShape);
        }
        if (open == AgentflowToken.Properties &&
            (!Expect(AgentflowToken.Word, DiagnosticCode.InvalidShapeLabel) || !Expect(AgentflowToken.Colon, DiagnosticCode.InvalidShapeLabel) ||
             !Expect(AgentflowToken.Word, DiagnosticCode.InvalidShapeLabel) || !Expect(AgentflowToken.Pipe, DiagnosticCode.InvalidShapeLabel))) {
            return false;
        }

        if (!Label(AgentflowTokens.Text, DiagnosticCode.InvalidShapeLabel, out shape.Label))
            return false;
        if (open == AgentflowToken.TrapezoidStart && _lex.Kind == AgentflowToken.InvertedEnd)
            (name, kind, close) = ("lean_right", FlowchartNodeShape.LeanRight, AgentflowToken.InvertedEnd);
        else if (open == AgentflowToken.InvertedStart && _lex.Kind == AgentflowToken.TrapezoidEnd)
            (name, kind, close) = ("lean_left", FlowchartNodeShape.LeanLeft, AgentflowToken.TrapezoidEnd);
        if (!Close(close, DiagnosticCode.InvalidShapeLabel) || (twice && !Close(close, DiagnosticCode.InvalidShapeLabel)))
            return false;
        Compose(ref shape.Label);
        Unquote(ref shape.Label);
        (shape.Name, shape.Shape, shape.Span) = (name, kind, _text.Span(start, _lastEnd));
        return true;
    }

    private static void SetShape(ref FlowchartNodeData node, in ShapeText shape) {
        SetLabel(ref node, shape.Label);
        (node.Shape, node.AgentflowShapeName, node.AgentflowShapeSpan) = (shape.Shape, shape.Name, shape.Span);
    }

    private static void SetLabel(ref FlowchartNodeData node, in LabelText label) {
        (node.Label, node.LabelForm, node.AgentflowLabelType) = (label.Span, label.Flags, (FlowchartLabelType)label.Type);
        (node.AgentflowBlockLabel, node.AgentflowScalarLabel) = (null, null);
    }

    // ----- the document -----

    private void Header() {
        Advance();
        while (_lex.Kind is AgentflowToken.Space or AgentflowToken.Newline or AgentflowToken.Comment)
            Advance();
        int start = _lex.Start;
        int payload = _document.Table<FlowchartDiagramData>().Items.Add(default);
        _diagram = _scope = _document.AddRow(SyntaxKind.AgentflowDiagram, SourceSpan.FromBounds(_text.Source(start), _document.SourceText.Length), 0, payload);
        // Mermaid takes no accessibility statement before the header.
        for (int row = _document.Row(0).FirstChild; row > 0 && row != _diagram; row = _document.Row(row).NextSibling) {
            if (KindOf(row) is SyntaxKind.AccessibleTitle or SyntaxKind.AccessibleDescription)
                _document.Error(_document.Row(row).Span, DiagnosticCode.ExpectedHeader);
        }
        if (_lex.Kind != AgentflowToken.Header) {
            Fail(DiagnosticCode.ExpectedHeader, start, LineBreak(start));
            Recover();
            return;
        }
        SourceSpan keyword = _text.Read(start, _lex.End);
        var data = new FlowchartDiagramData { Keyword = keyword, DirectionSpan = new(keyword.End, 0) };
        Advance();
        bool read = true;
        if (_lex.Kind == AgentflowToken.NoDirection) {
            Advance();
        }
        else if (_lex.Kind == AgentflowToken.Direction) {
            int from = _lex.Start, end = _lex.End;
            Trim(ref from, ref end);
            data.DirectionSpan = _text.Read(from, end);
            // Mermaid reads `BR` too, and draws it from top to bottom.
            FlowchartSyntaxParser.TryDirection(_text.Chars[from..end], out data.Direction);
            Advance();
            read = AfterDirection();
        }
        else {
            int from = _lex.Start;
            while (from < _text.Chars.Length && IsBlank(from))
                from++;
            int end = from;
            while (end < _text.Chars.Length && !IsBlank(end))
                end++;
            read = Fail(DiagnosticCode.InvalidDirection, from, end);
        }
        _document.Table<FlowchartDiagramData>().Items[payload] = data;
        if (!read)
            Recover();
    }

    /// <summary>Behind the direction a statement end, or blanks and a line break.</summary>
    private bool AfterDirection() {
        bool spaced = _lex.Kind == AgentflowToken.Space;
        while (_lex.Kind == AgentflowToken.Space)
            Advance();
        return _lex.Kind == AgentflowToken.Newline || (!spaced && _lex.Kind is AgentflowToken.Semicolon or AgentflowToken.Comment)
            ? Separator(DiagnosticCode.InvalidDirection) : Fail(DiagnosticCode.InvalidDirection);
    }

    /// <summary>One statement, block line or separator.</summary>
    private bool Item() {
        switch (_lex.Kind) {
            case AgentflowToken.Semicolon or AgentflowToken.Newline or AgentflowToken.Space or AgentflowToken.Eof or AgentflowToken.Comment:
                Advance();
                return true;
            case AgentflowToken.EndKeyword:
                return End();
        }
        Directives(_text.Source(_lex.Start));
        return _lex.Kind switch {
            AgentflowToken.Flow => Flow(),
            AgentflowToken.Global => Global(),
            AgentflowToken.Connector => Connector(),
            AgentflowToken.Style => Style(),
            AgentflowToken.ClassDef => ClassDefinition(),
            AgentflowToken.Class => ClassAssignment(),
            AgentflowToken.LinkStyle => LinkStyle(),
            AgentflowToken.ClickTarget => Click(),
            AgentflowToken.DirectionStatement => Direction(),
            AgentflowToken.Title or AgentflowToken.Description or AgentflowToken.MultilineDescription => Accessible(),
            _ => Chain(),
        };
    }

    private bool Accessible() {
        int start = TokenStart();
        bool title = _lex.Kind == AgentflowToken.Title, multiline = _lex.Kind == AgentflowToken.MultilineDescription;
        if (!multiline)
            Advance();
        int from = _lex.Start, end = _lex.End;
        bool closed = !multiline || At(end) == '}';
        Advance();
        Trim(ref from, ref end);
        SourceSpan statement = Statement(start);
        Preamble.AddAccessible(_document, title, statement.Start, statement.End, _text.Read(from, end), multiline);
        if (!closed) // Mermaid takes the rest of the text as the description.
            _document.Report(DiagnosticSeverity.Warning, _text.Span(start, LineBreak(start)), DiagnosticCode.UnclosedDescription);
        return true;
    }

    /// <summary><c>direction LR</c>, to the end of its line and with what stands before it, which Mermaid ignores.</summary>
    private bool Direction() {
        (int start, int keyword, int end) = (_lex.Start, _lex.DirectionStart, _lex.End);
        int value = keyword + 9;
        while (IsBlank(value))
            value++;
        if (KindOf(_scope) == SyntaxKind.FlowchartSubgraph) {
            NodeData(_scope).Direction ??= _lex.Direction;
            _scopes.Items[_scopes.Items.Count - 1].Direction = _lex.Direction;
        }
        else if (_text.Chars[start..keyword].IndexOf("%%", StringComparison.Ordinal) < 0) { // Mermaid reads one in a comment too
            _document.Report(DiagnosticSeverity.Warning, _text.Span(value, value + 2), DiagnosticCode.DirectionOutsideSubgraph);
        }

        Ignored(start, keyword);
        Ignored(value + 2, end);
        Advance();
        return true;
    }

    /// <summary>Warns of text that Mermaid takes and ignores.</summary>
    private readonly void Ignored(int start, int end) {
        Trim(ref start, ref end);
        if (start < end && _text.Chars[start..end] is not (";" or ['%', '%', ..]))
            _document.Report(DiagnosticSeverity.Warning, _text.Span(start, end), DiagnosticCode.NotRendered);
    }

    // ----- flows -----

    /// <summary><c>flow</c>, <c>flow id</c> or <c>flow id[title]</c>, the named ones with metadata. Also after an error in it, its <c>end</c> closes it.</summary>
    private bool Flow() {
        int start = _lex.Start;
        Advance();
        if (_lex.Kind.In(AgentflowTokens.LineEnd)) {
            OpenAnonymous(start, failed: false);
            Advance();
            return true;
        }
        if (!Expect(AgentflowToken.Space, DiagnosticCode.InvalidSubgraph) || !Name(out LabelText name)) {
            OpenAnonymous(start, failed: true);
            return false;
        }
        bool titled = Title(out LabelText title);
        int row = OpenFlow(name.Span, _text.Source(start), titled ? title : default);
        if (!titled) {
            _document.Row(row).Span = SourceSpan.FromBounds(Math.Min(_document.Row(row).Span.Start, _text.Source(start)), Math.Max(_document.Row(row).Span.End, name.Span.End));
            _scopes.Items[_scopes.Items.Count - 1].Failed = true;
            return false;
        }
        bool read = _lex.Kind != AgentflowToken.Data || Data(row, -1, declaration: true);
        SourceSpan header = Statement(start);
        ref SyntaxRow flow = ref _document.Row(row);
        flow.Span = SourceSpan.FromBounds(Math.Min(flow.Span.Start, header.Start), header.End);
        if (NodeData(row).AgentflowOpener.IsEmpty)
            NodeData(row).AgentflowOpener = header;
        if (read && Separator(DiagnosticCode.InvalidSubgraph))
            return true;
        _scopes.Items[_scopes.Items.Count - 1].Failed = true;
        return false;
    }

    /// <summary>The id of a flow or connector: text with blanks, or a string.</summary>
    private bool Name(out LabelText name) {
        if (!Label(AgentflowTokens.Name, DiagnosticCode.InvalidSubgraph, out name))
            return false;
        if (Unclosed) // read again behind its first line
            name.Span = _text.Span(_pieces.Items[0].Start, _lastEnd);
        else
            Compose(ref name);
        // The backticks of markdown are no part of an id.
        ReadOnlySpan<char> text = Written(name.Span);
        (int start, int end) = (0, text.Length);
        if (name.Type == AgentflowLabelType.Markdown) {
            if (text is ['`', ..])
                start++;
            if (end > start && text[end - 1] == '`')
                end--;
        }
        while (start < end && JavaScriptWhitespace.IsSpace(text[start]))
            start++;
        while (end > start && JavaScriptWhitespace.IsSpace(text[end - 1]))
            end--;
        name.Span = new(name.Span.Start + start, end - start);
        return true;
    }

    private bool Title(out LabelText title) {
        title = default;
        if (_lex.Kind != AgentflowToken.SquareStart)
            return true;
        Open(DiagnosticCode.UnterminatedShape);
        if (!Label(AgentflowTokens.Text, DiagnosticCode.InvalidShapeLabel, out title) || !Close(AgentflowToken.SquareEnd, DiagnosticCode.InvalidShapeLabel))
            return false;
        Compose(ref title);
        return true;
    }

    private void OpenAnonymous(int start, bool failed) {
        SourceSpan statement = Statement(start);
        int row = _document.AddRow(SyntaxKind.FlowchartSubgraph, statement, _scope, _nodes.Items.Add(new FlowchartNodeData {
            Id = new(statement.End, 0),
            Label = new(statement.End, 0),
            LabelForm = FlowchartLabelFlags.Present,
            AgentflowLabelType = FlowchartLabelType.Markdown,
            AgentflowOpener = statement,
        }));
        Belongs(row);
        Enter(row, failed);
    }

    private void Enter(int row, bool failed) {
        _scopes.Items.Add(new() { Row = row, Failed = failed, Members = _pending.Items.Count });
        _scope = row;
    }

    /// <summary>Makes <paramref name="row"/> a member of the flow it is written in, once that ends.</summary>
    private readonly void Belongs(int row) {
        if (KindOf(_scope) == SyntaxKind.FlowchartSubgraph && row != _scope)
            _pending.Items.Add(new() { Row = row });
    }

    private int OpenFlow(SourceSpan id, int start, in LabelText title) {
        int row = Declare(id);
        bool reopening = KindOf(row) == SyntaxKind.FlowchartSubgraph;
        ref FlowchartNodeData flow = ref NodeData(row);
        if (!reopening) {
            (flow.AgentflowCollapsed, flow.AgentflowRefdoc, flow.Shape, flow.AgentflowOpener) = (false, false, FlowchartNodeShape.Rectangle, default);
            SetLabel(ref flow, new() { Span = new(id.End, 0), Flags = FlowchartLabelFlags.Present });
            for (int child = _document.Row(row).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
                ref SyntaxRow property = ref _document.Row(child);
                if (property.Kind == SyntaxKind.FlowchartNodeProperty && property.Span.Start >= flow.AgentflowReservedUntil) {
                    AgentflowSemantics.Warn(_document, DiagnosticCode.AgentflowMetadataDropped, property.Span);
                    break;
                }
            }
            (_document.Row(row).Kind, _document.Row(row).Span) = (SyntaxKind.FlowchartSubgraph, new(start, 0));
        }
        if (!reopening && title.Flags != FlowchartLabelFlags.None)
            SetLabel(ref flow, title);
        Belongs(row);
        Enter(row, failed: false);
        if (title.Flags != FlowchartLabelFlags.None && !Written(title.Span).IsWhiteSpace())
            _scopes.Items[_scopes.Items.Count - 1].Title = title;
        return row;
    }

    /// <summary>The node or flow a <c>flow</c> or <c>connector</c> line declares with this id, moved to where it is declared.</summary>
    private int Declare(SourceSpan id) {
        int row = FindNode(Written(id));
        if (row < 0) {
            row = _document.AddRow(SyntaxKind.FlowchartNode, id, _scope, _nodes.Items.Add(new FlowchartNodeData { Id = id }));
            _document.AddOrUpdateId(id, row); // an edge may have it already
        }
        else if (KindOf(row) == SyntaxKind.None && NodeData(row).AgentflowAlias == 0) {
            // Declaring the reserved id takes it: what was written on it before was on the node that is left out.
            NodeData(row).AgentflowReservedUntil = id.Start;
            _document.Row(row).Kind = SyntaxKind.FlowchartNode;
        }
        MoveToScope(row);
        return row;
    }

    /// <summary>A node first mentioned outside any flow stands in the flow that mentions it next; in <c>global</c> it belongs to none.</summary>
    private readonly void MoveToScope(int row) {
        SyntaxKind scope = KindOf(_scope);
        ref SyntaxRow node = ref _document.Row(row);
        if (scope == SyntaxKind.AgentflowGlobal)
            NodeData(row).AgentflowGlobal = true;
        else if (scope == SyntaxKind.FlowchartSubgraph && node.Parent != _scope && node.Kind == SyntaxKind.FlowchartNode && !NodeData(row).AgentflowClaimed && !NodeData(row).AgentflowGlobal)
            _document.Reparent(row, _scope);
    }

    private bool Global() {
        int start = _lex.Start;
        Advance();
        Enter(_document.AddRow(SyntaxKind.AgentflowGlobal, Statement(start), _scope), failed: false);
        if (Separator(DiagnosticCode.InvalidSubgraph))
            return true;
        _scopes.Items[_scopes.Items.Count - 1].Failed = true;
        return false;
    }

    private bool End() {
        int start = _lex.Start;
        ref PooledBuffer<Scope> scopes = ref _scopes.Items;
        Advance();
        if (scopes.Count == 0) {
            // The rest of the statement (`end --> a`) is part of the same mistake.
            _document.Error(Statement(start), DiagnosticCode.UnmatchedEnd);
            return false;
        }
        int row = scopes[scopes.Count - 1].Row, end = Statement(start).End;
        ref SyntaxRow block = ref _document.Row(row);
        block.Span = SourceSpan.FromBounds(block.Span.Start, end);
        if (block.Kind == SyntaxKind.FlowchartSubgraph) {
            int flow = NodeData(row).Id.IsEmpty && NodeData(row).GeneratedId is null && _document.FindId([]) != row ? Generated(row, end) : row;
            _closures++;
            if (NodeData(flow).CloseOrder == 0)
                NodeData(flow).CloseOrder = ++_closeOrder;
            ref Scope opening = ref scopes[scopes.Count - 1];
            if (opening.Title.Flags != FlowchartLabelFlags.None)
                SetLabel(ref NodeData(flow), opening.Title);
            NodeData(flow).Direction = opening.Direction ?? NodeData(flow).Direction;
            ref PooledBuffer<AgentflowMember> members = ref _document.Table<AgentflowMember>().Items;
            for (int index = opening.Members; index < _pending.Items.Count; index++)
                members.Add(new() { Flow = row, Member = _pending.Items[index].Row });
            ref int claimed = ref NodeData(row).AgentflowClaimedTo;
            for (int child = claimed > 0 ? _document.Row(claimed).NextSibling : block.FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
                if (KindOf(child) is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph && !NodeData(child).AgentflowGlobal)
                    NodeData(child).AgentflowClaimed = true;
                claimed = child;
            }
        }
        while (_pending.Items.Count > scopes[scopes.Count - 1].Members)
            _pending.Items.RemoveLast();
        scopes.RemoveLast();
        _scope = scopes.Count == 0 ? _diagram : scopes[scopes.Count - 1].Row;
        return true;
    }

    /// <summary>Gives an anonymous flow its id at its <c>end</c>, as Mermaid does; what had that id before becomes the flow.</summary>
    private int Generated(int row, int end) {
        string id = $"subGraph{_closures}";
        NodeData(row).GeneratedId = id;
        if (_scopes.Items.Count > 1 && KindOf(_scopes.Items[_scopes.Items.Count - 2].Row) == SyntaxKind.AgentflowGlobal)
            NodeData(row).AgentflowGlobal = true;
        int previous = FindNode(id);
        (_flowIds ??= []).Add(id, row);
        if (previous < 0)
            return row;
        if (KindOf(previous) == SyntaxKind.FlowchartSubgraph) {
            Redirect(row, previous);
            _document.Row(previous).Span = SourceSpan.FromBounds(_document.Row(previous).Span.Start, end);
            return previous;
        }
        if (KindOf(previous) == SyntaxKind.FlowchartNode) {
            Redirect(previous, row);
            (_firsts ??= []).Add(row, previous);
        }
        return row;
    }

    /// <summary>What is written on <paramref name="from"/> belongs to <paramref name="to"/>: <see cref="Resolve"/> moves the edges and members.</summary>
    private void Redirect(int from, int to) {
        NodeData(from).AgentflowAlias = to;
        NodeData(to).AgentflowGlobal |= NodeData(from).AgentflowGlobal;
        _document.Row(from).Kind = SyntaxKind.None;
        _redirected = true;
    }

    private readonly int Resolved(int row) => NodeData(row).AgentflowAlias > 0 ? NodeData(row).AgentflowAlias : row;

    private readonly void Resolve() {
        for (int index = 0; index < _edges.Items.Count; index++) {
            ref FlowchartEdgeData edge = ref _edges.Items[index];
            (edge.From, edge.To) = (Resolved(edge.From), Resolved(edge.To));
        }
        ref PooledBuffer<AgentflowMember> members = ref _document.Table<AgentflowMember>().Items;
        int kept = 0;
        for (int index = 0; index < members.Count; index++) {
            AgentflowMember member = members[index];
            (int flow, int row) = (Resolved(member.Flow), Resolved(member.Member));
            if (flow == row && (flow != member.Flow || row != member.Member))
                continue;
            (member.Flow, member.Member) = (flow, row);
            members[kept++] = member;
        }
        while (members.Count > kept)
            members.RemoveLast();
    }

    /// <summary>The node or flow with this id, or -1; the reserved <c>connectors</c> is a row of no kind.</summary>
    private readonly int FindNode(ReadOnlySpan<char> id) {
        int found = _document.FindId(id);
        if (found >= 0 && KindOf(found) != SyntaxKind.FlowchartEdge)
            return NodeData(found).AgentflowAlias > 0 ? NodeData(found).AgentflowAlias : found;
        return _flowIds is not null && _flowIds.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(id, out int flow) && KindOf(flow) == SyntaxKind.FlowchartSubgraph ? flow : -1;
    }

    private readonly int FindEdge(ReadOnlySpan<char> id) =>
        _edgeIds is not null && _edgeIds.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(id, out int row) ? row : -1;

    // ----- connectors -----

    private bool Connector() {
        int start = _lex.Start;
        Advance();
        if (!Expect(AgentflowToken.Space, DiagnosticCode.InvalidIdentifier) || !Name(out LabelText name) || !Title(out LabelText title))
            return false;
        if (Written(name.Span).IsWhiteSpace()) {
            // Mermaid makes nothing of a connector without a name.
            _document.Report(DiagnosticSeverity.Warning, Statement(start), DiagnosticCode.NotRendered);
            return (_lex.Kind != AgentflowToken.Data || Data(-1, -1, declaration: true)) && Separator(DiagnosticCode.UnexpectedToken);
        }
        int existing = FindNode(Written(name.Span));
        bool flow = existing >= 0 && KindOf(existing) == SyntaxKind.FlowchartSubgraph;
        bool replaced = existing >= 0 && KindOf(existing) == SyntaxKind.FlowchartNode && !NodeData(existing).AgentflowConnector;
        int row = Declare(name.Span);
        bool titled = title.Flags != FlowchartLabelFlags.None && !Written(title.Span).IsWhiteSpace();
        if (!flow) {
            ref FlowchartNodeData node = ref NodeData(row);
            bool first = !node.AgentflowConnector;
            if (replaced) {
                node.AgentflowShapeName = null;
                node.AgentflowShapeSpan = default;
                node.AgentflowClasses = null;
            }
            if (titled)
                SetLabel(ref node, title);
            else if (first)
                SetLabel(ref node, default);
            node.AgentflowConnector = true;
            node.AgentflowConnectorReplaced |= replaced;
            node.AgentflowRefdoc = false;
            node.Shape = FlowchartNodeShape.Rounded;
            if (first) // what was written on the node before is dropped with it
                node.AgentflowConnectorDeclaration = Statement(start);
        }
        else {
            if (titled)
                _document.Report(DiagnosticSeverity.Warning, title.Span, DiagnosticCode.NotRendered);
            if (NodeData(row).CloseOrder == 0) // until the flow ends, the connector takes the metadata
                NodeData(row).AgentflowConnector = true;
        }
        Belongs(row);
        if (_lex.Kind == AgentflowToken.Data && !Data(row, -1, declaration: true))
            return false;
        if (!flow) {
            ref FlowchartNodeData node = ref NodeData(row);
            SourceSpan statement = Statement(start);
            if (node.AgentflowConnectorDeclaration.Start == statement.Start)
                node.AgentflowConnectorDeclaration = statement;
            _document.Row(row).Span = node.AgentflowConnectorDeclaration;
            if (replaced)
                AgentflowSemantics.Warn(_document, DiagnosticCode.AgentflowConnectorReplaced, statement);
        }
        return Separator(DiagnosticCode.UnexpectedToken);
    }

    // ----- nodes and links -----

    private bool Chain() {
        // `direction` with no direction behind it starts like a node.
        bool direction = _lex.Kind == AgentflowToken.Word && _text.Chars[_lex.Start.._lex.End] is "direction";
        _members.Items.Clear();
        if (!Nodes(out int end))
            return false;
        if (direction && _lex.Kind.In(AgentflowTokens.Id))
            return Fail(DiagnosticCode.InvalidDirection);
        int chain = -1, from = 0;
        while (_lex.Kind.In(AgentflowTokens.Links)) {
            if (!Link(ref from, ref chain, ref end))
                return false;
        }
        return Separator(_lex.Kind is AgentflowToken.End or AgentflowToken.Data ? DiagnosticCode.UnexpectedToken : DiagnosticCode.InvalidEdge);
    }

    /// <summary>One node, or several joined by <c> &amp; </c>; <paramref name="end"/> is where the last one ends.</summary>
    private bool Nodes(out int end) {
        while (true) {
            end = 0;
            if (!Node())
                return false;
            bool data = _lex.Kind == AgentflowToken.Data;
            if (data) {
                ref Member node = ref _members.Items[_members.Items.Count - 1];
                if (!Data(node.Row, FindEdge(Written(node.Id)), declaration: false))
                    return false;
            }
            end = LastEnd();
            if (_lex.Kind != AgentflowToken.Space)
                return true;
            while (_lex.Kind == AgentflowToken.Space)
                Advance();
            if (_lex.Kind != AgentflowToken.Ampersand) // behind metadata and a blank Mermaid takes only another node
                return !data || Fail(DiagnosticCode.UnexpectedToken);
            Advance();
            if (!Expect(AgentflowToken.Space, DiagnosticCode.UnexpectedToken))
                return false;
            while (_lex.Kind == AgentflowToken.Space)
                Advance();
        }
    }

    /// <summary>An id with a shape and a class. One that names an edge is no node, as in Mermaid.</summary>
    private bool Node() {
        if (!Id(DiagnosticCode.InvalidIdentifier, out SourceSpan id) || !Shape(out ShapeText shape))
            return false;
        int edge = FindEdge(Written(id)), row = FindNode(Written(id));
        if (row >= 0)
            MoveToScope(row);
        else if (edge < 0)
            row = AddNode(id, _scope);
        if (shape.Name is not null) {
            // Neither an edge nor the reserved id, declared as a connector, takes a label in its mention.
            if (edge >= 0 || (NodeData(row).AgentflowConnector && Written(id) is "connectors"))
                _document.Report(DiagnosticSeverity.Warning, shape.Span, DiagnosticCode.NotRendered);
            else if (KindOf(row) == SyntaxKind.FlowchartNode) // a mention of a flow links to it; a label in the mention is not the flow's
                SetShape(ref NodeData(row), shape);
        }
        if (_lex.Kind == AgentflowToken.ClassMark) {
            Advance();
            if (!Id(DiagnosticCode.InvalidIdentifier, out SourceSpan name))
                return false;
            if (row >= 0)
                StyleStatements.ClassRef(_document, name, row);
            if (edge >= 0)
                StyleStatements.ClassRef(_document, name, edge);
            AddClass(row, edge, Written(name).ToString());
        }
        if (row >= 0)
            Belongs(row);
        _members.Items.Add(new() { Row = row, Id = id });
        return true;
    }

    private readonly int AddNode(SourceSpan id, int parent) {
        int row = _document.AddRow(SyntaxKind.FlowchartNode, id, parent, _nodes.Items.Add(new FlowchartNodeData { Id = id }));
        _document.AddId(id, row);
        if (Written(id) is "connectors") // reserved: Mermaid leaves the node out unless the id is declared
            _document.Row(row).Kind = SyntaxKind.None;
        if (parent == _scope && KindOf(_scope) == SyntaxKind.AgentflowGlobal)
            NodeData(row).AgentflowGlobal = true;
        return row;
    }

    private readonly void AddClass(int row, int edge, string name) {
        if (row >= 0 && KindOf(row) is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph)
            (NodeData(row).AgentflowClasses ??= []).Add(name);
        if (edge >= 0)
            (_edges.Items[_document.Row(edge).Payload].AgentflowClasses ??= []).Add(name);
    }

    /// <summary>A link with its id and label, and the nodes it leads to.</summary>
    private bool Link(ref int from, ref int chain, ref int end) {
        SourceSpan id = default;
        if (_lex.Kind == AgentflowToken.LinkId) {
            id = _text.Read(_lex.Start, _lex.End - 1);
            Advance();
        }
        int start = TokenStart();
        var link = new FlowchartEdgeData();
        LabelText label = default;
        if (_lex.Kind == AgentflowToken.Link) {
            link.Operator = _text.Read(start, Arrow(ref link));
            Advance();
            if (_lex.Kind == AgentflowToken.Pipe) {
                Open(DiagnosticCode.InvalidEdgeLabel);
                if (!Label(AgentflowTokens.Text, DiagnosticCode.InvalidEdgeLabel, out label) || !Close(AgentflowToken.Pipe, DiagnosticCode.InvalidEdgeLabel))
                    return false;
                Compose(ref label);
                if (_lex.Kind == AgentflowToken.Space)
                    Advance();
            }
        }
        else if (_lex.Kind == AgentflowToken.StartLink) {
            Open(DiagnosticCode.InvalidEdgeLabel);
            if (!Label(AgentflowTokens.EdgeText, DiagnosticCode.InvalidEdgeLabel, out label))
                return false;
            if (_lex.Kind == AgentflowToken.Link) // the label between its two parts is read in the view, which so stays as it is
                link.Operator = _text.Span(start, Arrow(ref link));
            if (!Close(AgentflowToken.Link, DiagnosticCode.InvalidEdgeLabel))
                return false;
            Compose(ref label);
        }
        else {
            return Fail(DiagnosticCode.InvalidEdge);
        }
        Unquote(ref label);
        (link.Label, link.LabelForm) = (label.Span, label.Flags);
        int to = _members.Items.Count;
        if (!Nodes(out end))
            return false;
        long added = (long)(to - from) * (_members.Items.Count - to);
        if (added > 1 && _edges.Items.Count + added > MaxMultipliedEdges) {
            _document.Error(link.Operator, DiagnosticCode.TooManyEdges, Cap.Edges(MaxMultipliedEdges, "links", host: false));
            from = to;
            return true;
        }
        SourceSpan span = _text.Span(start, end);
        for (int a = from; a < to; a++) {
            for (int b = to; b < _members.Items.Count; b++) {
                (link.From, link.To, link.Id) = (EndPoint(a), EndPoint(b), default);
                (link.FromId, link.ToId) = (_members.Items[a].Id, _members.Items[b].Id);
                // Only the edge from the last start to the first end takes the id.
                if (!id.IsEmpty && link.From == EndPoint(to - 1) && link.To == EndPoint(to))
                    link.Id = id;
                AddEdge(ref link, span, ref chain);
            }
        }
        from = to;
        return true;
    }

    /// <summary>Reads the arrow of the current token: <c>--&gt;</c>, <c>--x</c> or <c>-.-</c>, which a longer one makes span more ranks. Where it ends.</summary>
    private readonly int Arrow(ref FlowchartEdgeData link) {
        int start = _lex.Start, end = _lex.End;
        Trim(ref start, ref end);
        ReadOnlySpan<char> arrow = _text.Chars[start..end];
        (link.Stroke, link.Head, int length) = arrow[^1] switch {
            '>' => (FlowchartEdgeStroke.Normal, FlowchartArrowHead.Arrow, arrow.Length - 2),
            'x' => (FlowchartEdgeStroke.Normal, FlowchartArrowHead.Cross, arrow.Length - 2),
            _ => (FlowchartEdgeStroke.Dotted, FlowchartArrowHead.None, arrow.Length - 2),
        };
        link.Length = Math.Min(length, 10);
        return end;
    }

    /// <summary>The node at an end of a link. An edge's id is no node: Mermaid draws no edge there.</summary>
    private int EndPoint(int member) {
        ref Member end = ref _members.Items[member];
        if (end.Row < 0) {
            string id = Written(end.Id).ToString();
            if (!(_ends ??= []).TryGetValue(id, out end.Row))
                _ends.Add(id, end.Row = _document.AddRow(SyntaxKind.None, end.Id, _scope, _nodes.Items.Add(new FlowchartNodeData { Id = end.Id })));
            _document.Report(DiagnosticSeverity.Warning, end.Id, DiagnosticCode.NotRendered, "This is the id of an edge and not a node's, so the link to it is not drawn.", default);
        }
        return end.Row;
    }

    private void AddEdge(ref FlowchartEdgeData link, SourceSpan span, ref int chain) {
        if (link.Id.IsEmpty || FindEdge(Written(link.Id)) >= 0) {
            int previous = Links().GetValueOrDefault(Pair(link));
            link.AgentflowGeneratedId = $"L_{Name(link.From)}_{Name(link.To)}_{(previous == 0 ? 0 : previous + 1)}";
        }
        else {
            link.AgentflowGeneratedId = null;
        }

        int payload = _edges.Items.Add(link);
        if (_links is not null)
            CollectionsMarshal.GetValueRefOrAddDefault(_links, Pair(link), out _)++;
        int row = _document.AddRow(SyntaxKind.FlowchartEdge, span, _scope, payload);
        _edges.Items[payload].Chain = chain < 0 ? chain = row : chain;
        (_edgeIds ??= []).TryAdd(link.AgentflowGeneratedId ?? Written(link.Id).ToString(), row);
        if (link.AgentflowGeneratedId is null && _document.FindId(Written(link.Id)) < 0)
            _document.AddId(link.Id, row);
    }

    private readonly string Name(int row) => NodeData(row).GeneratedId ?? Written(NodeData(row).Id).ToString();

    private readonly (int From, int To) Pair(in FlowchartEdgeData edge) =>
        _firsts is null ? (edge.From, edge.To) : (_firsts.GetValueOrDefault(edge.From, edge.From), _firsts.GetValueOrDefault(edge.To, edge.To));

    private Dictionary<(int From, int To), int> Links() {
        if (_links is null) {
            _links = [];
            foreach (ref readonly FlowchartEdgeData edge in _edges.Items.Span)
                CollectionsMarshal.GetValueRefOrAddDefault(_links, Pair(edge), out _)++;
        }
        return _links;
    }

    // ----- styles and interactions -----

    /// <summary>Declarations joined by commas.</summary>
    private bool Styles(DiagnosticCode code, out SourceSpan value) {
        value = default;
        int start = _lex.Start, end;
        do {
            if (start != _lex.Start)
                Advance();
            if (!Run(AgentflowTokens.Style, code, out _, out end))
                return false;
        } while (_lex.Kind == AgentflowToken.Comma);
        Trim(ref start, ref end);
        value = _text.Read(start, end);
        return true;
    }

    /// <summary><c>style id declarations</c>, which makes the node it names.</summary>
    private bool Style() {
        int start = _lex.Start;
        Advance();
        if (!Expect(AgentflowToken.Space, DiagnosticCode.InvalidStyle) || !Id(DiagnosticCode.InvalidStyle, out SourceSpan id) ||
            !Expect(AgentflowToken.Space, DiagnosticCode.InvalidStyle) || !Styles(DiagnosticCode.InvalidStyle, out SourceSpan value)) {
            return false;
        }

        if (FindNode(Written(id)) < 0 && FindEdge(Written(id)) < 0)
            AddNode(id, _diagram);
        SourceSpan statement = Statement(start);
        StyleStatements.Statement(_document, SyntaxKind.StyleStatement, statement.Start, statement.End, id, value, _diagram);
        return Separator(DiagnosticCode.InvalidStyle);
    }

    private bool ClassDefinition() {
        int start = _lex.Start;
        Advance();
        if (!Expect(AgentflowToken.Space, DiagnosticCode.InvalidStyle) || !Id(DiagnosticCode.InvalidStyle, out SourceSpan names) ||
            !Expect(AgentflowToken.Space, DiagnosticCode.InvalidStyle) || !Styles(DiagnosticCode.InvalidStyle, out SourceSpan value)) {
            return false;
        }

        SourceSpan statement = Statement(start);
        StyleStatements.ClassDef(_document, statement.Start, statement.End, names, value, _diagram);
        return Separator(DiagnosticCode.InvalidStyle);
    }

    private bool ClassAssignment() {
        int start = _lex.Start;
        Advance();
        if (!Expect(AgentflowToken.Space, DiagnosticCode.InvalidStyle) || !Id(DiagnosticCode.InvalidStyle, out SourceSpan targets) ||
            !Expect(AgentflowToken.Space, DiagnosticCode.InvalidStyle) || !Id(DiagnosticCode.InvalidStyle, out SourceSpan name)) {
            return false;
        }

        SourceSpan statement = Statement(start);
        StyleStatements.Statement(_document, SyntaxKind.StyleClassAssignment, statement.Start, statement.End, targets, name, _diagram);
        string text = Written(name).ToString();
        foreach (SourceSpan target in new NameList(_document, targets))
            AddClass(FindNode(Written(target)), FindEdge(Written(target)), text);
        return Separator(DiagnosticCode.InvalidStyle);
    }

    /// <summary><c>linkStyle default|0,1 [interpolate curve] [declarations]</c>; a number must be that of an edge written before it.</summary>
    private bool LinkStyle() {
        const DiagnosticCode code = DiagnosticCode.InvalidLinkStyle;
        int start = _lex.Start;
        Advance();
        if (!Expect(AgentflowToken.Space, code))
            return false;
        int targets = _lex.Start;
        bool all = _lex.Kind == AgentflowToken.Default, exist = true;
        if (all) {
            Advance();
        }
        else {
            do {
                if (_lex.Start != targets)
                    Advance();
                exist &= _lex.Kind != AgentflowToken.Number || LinkIndex(_text.Chars[_lex.Start.._lex.End]) < _edges.Items.Count;
                if (!Expect(AgentflowToken.Number, code))
                    return false;
            } while (_lex.Kind == AgentflowToken.Comma);
        }
        SourceSpan list = _text.Read(targets, _lastEnd);
        if (!Expect(AgentflowToken.Space, code))
            return false;
        SourceSpan value = default, interpolate = default;
        if (_lex.Kind == AgentflowToken.Interpolate) {
            Advance();
            if (!Expect(AgentflowToken.Space, code) || !Run(AgentflowTokens.Alphanumeric, code, out int curve, out int curveEnd))
                return false;
            interpolate = _text.Read(curve, curveEnd);
            if (_lex.Kind == AgentflowToken.Space) {
                Advance();
                if (!Styles(code, out value))
                    return false;
            }
        }
        else if (!Styles(code, out value)) {
            return false;
        }
        SourceSpan statement = Statement(start);
        if (!exist)
            _document.Error(statement, code);
        int payload = _document.Table<StyleStatementData>().Items.Add(new StyleStatementData {
            Targets = list,
            Value = value.IsEmpty ? interpolate : interpolate.IsEmpty ? value : SourceSpan.FromBounds(interpolate.Start, value.End),
            Interpolate = interpolate,
        });
        int row = _document.AddRow(SyntaxKind.LinkStyle, statement, _diagram, payload);
        SideTable<LinkStyleTargetData> table = _document.Table<LinkStyleTargetData>();
        if (all) {
            _document.AddRow(SyntaxKind.LinkStyleTarget, list, row, table.Items.Add(new LinkStyleTargetData { Flags = StyleFlags.Default }));
        }
        else {
            foreach (SourceSpan index in new NameList(_document, list))
                _document.AddRow(SyntaxKind.LinkStyleTarget, index, row, table.Items.Add(new LinkStyleTargetData { Index = LinkIndex(Written(index)) }));
        }
        StyleStatements.Declarations(_document, value.Start, value.End, row);
        return Separator(code);
    }

    /// <summary>The number of an edge; Mermaid finds none for one written with a leading zero.</summary>
    private static int LinkIndex(ReadOnlySpan<char> text) =>
        text is ['0', _, ..] || !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int index) ? int.MaxValue : index;

    /// <summary><c>click ids (href "url" | "url" | call fn(args) | fn) ["tooltip"] [window]</c>.</summary>
    private bool Click() {
        const DiagnosticCode code = DiagnosticCode.InvalidClick;
        int start = TokenStart();
        var click = new ClickData { Target = _text.Read(_lex.Start, _lex.End) };
        Advance();
        if (_lex.Kind == AgentflowToken.Callback) {
            (click.Action, click.Value) = (ClickAction.Callback, Trimmed());
            Advance();
            if (_lex.Kind == AgentflowToken.Arguments) {
                (click.Arguments, click.HasArguments) = (_text.Read(_lex.Start, _lex.End), true);
                Advance();
            }
            else {
                click.HasArguments = At(_lastEnd) == '(';
            }
        }
        else if (_lex.Kind is AgentflowToken.Href or AgentflowToken.String or AgentflowToken.Markdown) {
            if (_lex.Kind == AgentflowToken.Href)
                Advance();
            click.Action = ClickAction.Link;
            if (!Quoted(out click.Value, trim: true))
                return false;
        }
        else {
            click.Action = ClickAction.Callback;
            if (!Run(AgentflowTokens.Alphanumeric, code, out int name, out int nameEnd))
                return false;
            click.Value = _text.Read(name, nameEnd);
        }
        if (_lex.Kind == AgentflowToken.Space) {
            Advance();
            bool window = click.Action == ClickAction.Link && _lex.Kind == AgentflowToken.Window;
            if (!window) {
                if (!Quoted(out click.Tooltip))
                    return false;
                click.HasTooltip = true;
                if (click.Action == ClickAction.Link && _lex.Kind == AgentflowToken.Space) {
                    Advance();
                    if (_lex.Kind != AgentflowToken.Window)
                        return Fail(code);
                    window = true;
                }
            }
            if (window) {
                click.Window = _text.Read(_lex.Start, _lex.End);
                Advance();
            }
        }
        click.Node = FindNode(Written(click.Target));
        click.AgentflowTargets = [];
        foreach (SourceSpan target in new NameList(_document, click.Target)) {
            int owner = FindNode(Written(target));
            click.AgentflowTargets.Add((target, owner));
            AddClass(owner, FindEdge(Written(target)), "clickable");
        }
        _document.AddRow(SyntaxKind.Click, Statement(start), _diagram, _document.Table<ClickData>().Items.Add(click));
        return Separator(code);
    }

    private SourceSpan Trimmed() {
        int start = _lex.Start, end = _lex.End;
        Trim(ref start, ref end);
        return _text.Read(start, end);
    }

    /// <summary>One quoted string, without its quotes.</summary>
    private bool Quoted(out SourceSpan value, bool trim = false) {
        value = default;
        if (_lex.Kind != AgentflowToken.String)
            return Fail(DiagnosticCode.InvalidClick);
        (int start, int end) = (_lex.Start, _lex.End);
        Advance();
        if (Unclosed) // read again behind its first line, so the view stays as it is
            return Fail(DiagnosticCode.InvalidClick);
        if (trim)
            Trim(ref start, ref end);
        value = _text.Read(start, end);
        return true;
    }
}
