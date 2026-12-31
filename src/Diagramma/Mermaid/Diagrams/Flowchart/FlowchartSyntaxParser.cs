namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>
/// Single-pass flowchart parser over <see cref="ReadOnlySpan{T}"/>. Statements are split on <c>;</c> and newlines outside
/// quotes and brackets, then dispatched on their first word. Each malformed statement reports one diagnostic and parsing
/// resumes at the next statement.
/// </summary>
internal ref partial struct FlowchartSyntaxParser {
    private static readonly SearchValues<char> ShapeCharacters = SearchValues.Create("[]{}()");
    private static readonly SearchValues<char> s_upperOrUnderscore = SearchValues.Create("_ABCDEFGHIJKLMNOPQRSTUVWXYZ");

    /// <summary>A node of a <c>&amp;</c> group, kept as a side table so it is pooled with the document.</summary>
    private struct Member {
        public int Row;
        public SourceSpan Id;
    }

    private readonly SideTable<Member> _members;
    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly SideTable<FlowchartNodeData> _nodes;
    private readonly SideTable<FlowchartScope> _scopes;
    private bool _header;
    private int _diagram;
    private int _scope; // row of the innermost container: the diagram or a subgraph
    private int _closed; // how many subgraphs have closed
    private int _directives; // where the next cut directive is looked for in the authored text; -1 when there is none left
    private bool _noPipe; // no `|` closes an edge label in the rest of the text
    private int _noCloser; // the strokes, as bits, with no closing link in the rest of the text
    private int _blanksFrom, _blanksEnd = -1; // the run of blanks LinkAhead read last, and whether a link follows it
    private bool _linkAhead;

    private FlowchartSyntaxParser(MermaidDocument document) {
        _source = document.SourceText;
        _document = document;
        _nodes = document.Table<FlowchartNodeData>();
        _scopes = document.Table<FlowchartScope>();
        _members = document.Table<Member>();
        _members.Items.Clear();
        _diagram = -1;
        _scope = -1;
        _directives = -1;
    }

    /// <summary>Parses <see cref="MermaidDocument.Source"/> into a freshly reset document.</summary>
    internal static void Parse(MermaidDocument document) {
        bool cut = document.SourceText[document.BodyStart..].Contains("%%", StringComparison.Ordinal);
        if (cut)
            CutText.Blank(document.OwnView(), document.BodyStart);
        var parser = new FlowchartSyntaxParser(document);
        if (cut)
            parser._directives = Math.Max(document.BodyStart, document.HeaderWordEnd);
        parser.Run();
        parser.Directives(document.SourceText.Length);
        parser.Fold();
    }

    private readonly ref FlowchartNodeData NodeData(int row) => ref _nodes.Items[_document.Row(row).Payload];

    private readonly int AddPair(SyntaxKind kind, SourceSpan span, int parent, SourceSpan key, SourceSpan value, bool quoted = false) {
        int payload = _document.Table<FlowchartPairData>().Items.Add(new FlowchartPairData { Key = key, Value = value, QuotedValue = quoted });
        return _document.AddRow(kind, span, parent, payload);
    }

    /// <summary>Records the directives cut before <paramref name="end"/>.</summary>
    private void Directives(int end) {
        ReadOnlySpan<char> written = _document.AuthoredText;
        while (_directives >= 0 && _directives < end) {
            int open = written[_directives..].IndexOf("%%{", StringComparison.Ordinal);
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

    /// <summary>
    /// The end of the edge text at <paramref name="index"/>, which may hold brackets, <c>;</c> and line breaks: a whole link, a link
    /// with inline text, or a <c>|label|</c>. -1 when none starts there or it is never closed.
    /// </summary>
    private int EdgeText(int index) {
        if (_source[index] == '|') {
            int pipe = _noPipe ? -1 : Pipe(index + 1, _source.Length);
            _noPipe |= pipe < 0;
            return pipe < 0 ? -1 : pipe + 1;
        }
        var link = new FlowchartEdgeData();
        if (Operator(_source[index..], true, ref link, out int length))
            return index + length;
        if (_source[index..] is not (['-', '-' or '.', ..] or ['=', '=', ..]) || !Opening(_source[index..], ref link, out length) || (_noCloser & (1 << (int)link.Stroke)) != 0)
            return -1;
        int stroke = 1 << (int)link.Stroke;
        if (Closing(index + length, _source.Length, ref link, out int close, out length))
            return close + length;
        _noCloser |= close < _source.Length ? 0 : stroke;
        return -1;
    }

    private void Run() {
        ReadOnlySpan<char> source = _source;
        int start = _document.BodyStart;
        int depth = 0;
        int quoteStart = -1;
        bool quoted = false;
        bool statementStart = true;
        bool piped = false;
        int ellipseDepth = -1;
        char closer = '\0'; // what closes the outermost open bracket
        int opened = -1; // where the last bracket opened
        int mismatch = -1; // where an outermost bracket was closed by another kind: Mermaid's lexer fails there
        int reported = _document.Diagnostics.Length; // the diagnostics before the statement being read
        for (int index = start; index <= source.Length; index++) {
            char character = index < source.Length ? source[index] : '\n';
            if (statementStart && !char.IsWhiteSpace(character)) {
                statementStart = false;
                int next = 0;
                if (_header && ((character == 'm' && Embedded(index, ref next)) || Preamble.TryStatement(_document, index, ref next))) {
                    start = next;
                    index = next - 1;
                    statementStart = true;
                    continue;
                }
            }

            // Most characters are part of a name or a label and change nothing here.
            if (char.IsAsciiLetterOrDigit(character) || character == ' ')
                continue;
            if (!quoted && depth == 0 && index < source.Length) {
                if (character is '-' or '=' or '|' && !Titled(source[start..index]) && EdgeText(index) is var after and > 0) {
                    index = after - 1;
                    continue;
                }
                // Mermaid reads `#name;` as one character, which only a label may hold; in a style it is a colour and the statement's end.
                if (character == '#' && MermaidText.HashEntityLength(source[index..]) is var entity and > 0 && !StyleSemicolons.InStyle(source[start..index]))
                    _document.Error(new(index, entity), DiagnosticCode.UnexpectedToken);
            }
            if (character == '"') {
                quoted = !quoted;
                quoteStart = index;
            }

            if (!quoted && depth == 0 && character == '|')
                piped = !piped;
            if (character is '\r' or '\n')
                piped = false;
            if (!quoted && (character is '[' or '(' or '{' || (character == '>' && depth == 0 && !piped && index > start && (IsIdentifier(source[index - 1]) || (source[index - 1] == '-' && index - 1 > start && IsIdentifier(source[index - 2]))) && IsTag(source[(index + 1)..])))) {
                if (depth == 0)
                    closer = character switch { '(' => ')', '{' => '}', _ => ']' };
                opened = index;
                depth++;
            }
            if (!quoted && character == '(' && index + 1 < source.Length && source[index + 1] == '-')
                ellipseDepth = depth;
            if (!quoted && character is ']' or ')' or '}') {
                bool ellipseEndPart = character == ')' && depth == ellipseDepth && index + 1 < source.Length && source[index + 1] == ')' && source[index - 1] is not ('-' or '/');
                if (!ellipseEndPart) {
                    if (depth == ellipseDepth)
                        ellipseDepth = -1;
                    if (depth == 1 && character != closer && mismatch < 0)
                        mismatch = index;
                    depth--;
                }
            }
            if (depth < 0) {
                _document.Error(mismatch >= start ? new(mismatch, index + 1 - mismatch) : new(index, 1), DiagnosticCode.UnbalancedBracket);
                return;
            }

            if (char.IsControl(character) && character is not '\r' and not '\n' and not '\t') {
                _document.Error(new(index, 1), DiagnosticCode.ControlCharacter);
                return;
            }

            if (!quoted && depth == 0 && character is ';' or '\r' or '\n') {
                // `A --> B` then a line starting `--> C`: Mermaid's links open with `\s*`, so the line break is the link's.
                if (character != ';' && LinkAhead(index) && Continues(start, index)) {
                    piped = false;
                    index = _blanksEnd - 1;
                    continue;
                }
                if (index >= start)
                    Statement(start, index);
                // An entity outside a label is found while the statement is scanned; Mermaid reports in source order.
                _document.SortDiagnostics(reported);
                reported = _document.Diagnostics.Length;
                start = index + 1;
                statementStart = true;
                mismatch = -1;
            }
        }

        if (quoted)
            _document.Error(SourceSpan.FromBounds(quoteStart, source.Length), DiagnosticCode.UnterminatedString);
        else if (depth != 0)
            // Mermaid reports it at the innermost bracket still open (`A[x\nB[y]` at the first `[`, `{{x` at the second `{`).
            _document.Error(SourceSpan.FromBounds(InnermostOpen(opened >= start ? opened : start, source.Length), source.Length), DiagnosticCode.UnbalancedBracket);
        if (!_header)
            _document.Error(default, DiagnosticCode.ExpectedHeader);
        for (int i = _scopes.Items.Count - 1; i >= 0; i--)
            _document.Error(_document.Row(_scopes.Items[i].Row).Span, DiagnosticCode.UnclosedSubgraph);
    }

    /// <summary>What follows the <c>&gt;</c> of <c>id&gt;text]</c>: text, quoted or without brackets, up to a <c>]</c> on the line. A <c>;</c> in it is text, as in any label (<c>&amp;amp;</c>).</summary>
    internal static bool IsTag(ReadOnlySpan<char> text) {
        bool quoted = false;
        foreach (char value in text) {
            if (value == '"')
                quoted = !quoted;
            else if (!quoted && value is ']')
                return true;
            else if (!quoted && value is '[' or '(' or '{' or '|' or '\r' or '\n')
                return false;
        }

        return false;
    }

    internal static bool IsIdentifier(char value) => char.IsLetterOrDigit(value) || value is '_';

    /// <summary>
    /// The innermost bracket still open at <paramref name="end"/>, searched back from there; <paramref name="fallback"/> when
    /// none is found. Read only on the error path.
    /// </summary>
    private readonly int InnermostOpen(int fallback, int end) {
        int closed = 0;
        for (int index = end - 1; index >= 0; index--) {
            char character = _source[index];
            if (character is ']' or ')' or '}')
                closed++;
            else if (character is '[' or '(' or '{' && closed-- == 0)
                return index;
        }
        return fallback;
    }

    /// <summary>
    /// Where Mermaid 13's link token starts for a link at <paramref name="at"/>: it opens with <c>\s*</c>, so the blanks and
    /// line breaks before it are its own, and an error at the link is reported where they begin.
    /// </summary>
    private readonly int LinkTokenStart(int at) {
        int start = at;
        while (start > 0 && JavaScriptWhitespace.IsSpace(_source[start - 1]))
            start--;
        // `end` takes the blanks and line breaks after it (diagram-flowchart lexer.ts KEYWORDS), so they are not the link's.
        bool end = start >= 3 && _source[(start - 3)..start] is "end" && (start == 3 || !IsIdentifier(_source[start - 4]));
        return end ? at : start;
    }

    /// <summary>
    /// Whether a link starts after the blanks and line breaks at <paramref name="index"/>, as Mermaid 13's flowchart lexer reads one
    /// there (<c>packages/diagram-flowchart/src/parser/lexer.ts</c>, <c>blankRule</c> then <c>link</c>): an optional <c>x</c>,
    /// <c>o</c> or <c>&lt;</c>, then <c>--</c>, <c>-.</c>, <c>==</c> or dots and a dash; or <c>~~~</c>.
    /// The run of blanks is read once (<see cref="_blanksEnd"/> is where it ends), as Mermaid's <c>skipWs</c> memoises it: the answer
    /// is the same from every blank of the run, and a long run of blank lines stays linear.
    /// </summary>
    private bool LinkAhead(int index) {
        if (index >= _blanksFrom && index < _blanksEnd)
            return _linkAhead;
        ReadOnlySpan<char> text = _source;
        _blanksFrom = index;
        while (index < text.Length && char.IsWhiteSpace(text[index]))
            index++;
        _blanksEnd = index;
        if (text[index..].StartsWith("~~~"))
            return _linkAhead = true;
        if (index < text.Length && text[index] is 'x' or 'o' or '<')
            index++;
        ReadOnlySpan<char> rest = text[index..];
        if (rest is ['-', '-' or '.', ..] or ['=', '=', ..])
            return _linkAhead = true;
        int dots = 0;
        while (dots < rest.Length && rest[dots] == '.')
            dots++;
        return _linkAhead = dots > 0 && dots < rest.Length && rest[dots] == '-';
    }

    /// <summary>How many blank-separated words stand from <paramref name="start"/> to <paramref name="end"/>.</summary>
    private readonly int Operands(int start, int end) {
        int count = 0;
        for (int at = start; at < end; at++) {
            if (!char.IsWhiteSpace(_source[at]) && (at == start || char.IsWhiteSpace(_source[at - 1])))
                count++;
        }

        return count;
    }

    /// <summary>Whether the statement from <paramref name="start"/> to <paramref name="end"/> is a chain a link on the next line continues.</summary>
    private readonly bool Continues(int start, int end) {
        if (!_header)
            return false;
        Trim(ref start, ref end);
        if (start == end)
            return false;
        int word = start;
        while (word < end && !char.IsWhiteSpace(_source[word]))
            word++;
        return _source[start..word] is not ("classDef" or "class" or "cssClass" or "style" or "subgraph" or "end" or "direction" or "linkStyle" or "click");
    }

    /// <summary>Whether the statement starts with <c>subgraph</c>, whose title may hold what looks like a link.</summary>
    private static bool Titled(ReadOnlySpan<char> statement) => statement.TrimStart() is ['s', 'u', 'b', 'g', 'r', 'a', 'p', 'h', var after, ..] && char.IsWhiteSpace(after);

    private void Statement(int start, int end) {
        int line = end;
        Trim(ref start, ref end);
        if (start == end)
            return;
        if (!_header) {
            Header(start, end);
            return;
        }
        Directives(start);

        int word = start;
        while (word < end && !char.IsWhiteSpace(_source[word]))
            word++;
        char separator = word < end ? _source[word] : '\0';
        bool spaced = separator is ' ' or '\t';
        switch (_source[start..word]) {
            case "class" when Operands(word, end) < 2:
                // `class <ids> <name>` without a name: Mermaid 13 wants more where the line ends (`class C*` at its end).
                _document.Error(new SourceSpan(line, 0), DiagnosticCode.InvalidStyle);
                return;
            case "classDef" or "class" or "cssClass" or "style" when separator == ' ': {
                int statement = StyleStatements.Parse(_document, start, word, end, _diagram);
                if (statement >= 0 && _document.Row(statement).Kind == SyntaxKind.StyleStatement)
                    StyledNodes(statement);
                return;
            }
            case "subgraph" when spaced || word == end:
                Subgraph(start, word, end);
                return;
            case "end" when word == end:
                End(start, end);
                return;
            case "direction" when spaced:
                SubgraphDirection(word, end);
                return;
            case "linkStyle" when spaced:
                int linkStyle = StyleStatements.LinkStyle(_document, start, word, end, _diagram);
                if (linkStyle >= 0)
                    StyledLinks(linkStyle);
                return;
            case "click" when spaced: {
                int interaction = StyleStatements.Click(_document, start, word, end, _diagram);
                return;
            }
            default:
                Chain(start, end);
                return;
        }
    }

    private void Header(int start, int end) {
        _header = true;
        SideTable<FlowchartDiagramData> diagrams = _document.Table<FlowchartDiagramData>();
        int payload = diagrams.Items.Add(default);
        _diagram = _scope = _document.AddRow(SyntaxKind.FlowchartDiagram, SourceSpan.FromBounds(start, _source.Length), 0, payload);
        int space = 0;
        while (start + space < end && !JavaScriptWhitespace.IsSpace(_source[start + space]))
            space++;
        if (start + space == end)
            space = -1;
        ReadOnlySpan<char> keyword = space < 0 ? _source[start..end] : _source.Slice(start, space);
        if (!FlowchartParser.IsKeyword(keyword)) {
            // Mermaid reads `flowchart` or `graph` and fails at what follows it, where a direction should be.
            int at = start + (keyword.StartsWith("flowchart") ? 9 : keyword.StartsWith("graph") ? 5 : 0);
            _document.Error(SourceSpan.FromBounds(at, end), DiagnosticCode.ExpectedHeader);
            return;
        }

        if (space < 0) {
            // Without a direction it runs top to bottom.
            diagrams.Items[payload] = new FlowchartDiagramData { Keyword = new(start, end - start), DirectionSpan = new(end, 0) };
            return;
        }

        int value = start + space + 1;
        Trim(ref value, ref end);
        var directionSpan = SourceSpan.FromBounds(value, end);
        if (!TryDirection(_source[value..end], out DiagramDirection direction))
            _document.Error(directionSpan, DiagnosticCode.InvalidDirection);
        diagrams.Items[payload] = new FlowchartDiagramData { Keyword = new(start, space), DirectionSpan = directionSpan, Direction = direction };
    }

    private void Subgraph(int start, int word, int end) {
        int position = Math.Min(word + 1, end);
        int title = position, titleEnd = end;
        Trim(ref title, ref titleEnd);
        ReadOnlySpan<char> text = _source[title..titleEnd];
        if (text.IsEmpty || text[0] == '"' || (text.IndexOfAny(' ', '\t') > 0 && text.IndexOfAny("[({@") < 0)) {
            // A title instead of an id: the subgraph has no id anything could refer to.
            Label(title, titleEnd, out SourceSpan label, out FlowchartLabelFlags flags);
            int anonymous = _document.AddRow(SyntaxKind.FlowchartSubgraph, SourceSpan.FromBounds(start, end), _scope, _nodes.Items.Add(new FlowchartNodeData { Id = label, Label = label, LabelForm = flags }));
            _scopes.Items.Add(new FlowchartScope { Row = anonymous });
            _scope = anonymous;
            return;
        }

        FlowchartNodeData declared = default;
        bool reopening = false;
        if (_document.FindId(_source.Slice(title, IdentifierLength(title, titleEnd))) is var known and >= 0
            && _document.Row(known).Kind is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph) {
            reopening = _document.Row(known).Kind == SyntaxKind.FlowchartSubgraph;
            // A node of this name becomes the subgraph, and its own label and shape are not the subgraph's.
            ref FlowchartNodeData data = ref NodeData(known);
            if (data.Embedded > 0) {
                EmbeddedBlocks.Duplicate(_document, SourceSpan.FromBounds(start, end), _document.Text(data.Id), "no subgraph can have it");
                return;
            }
            declared = data;
            (data.Label, data.LabelForm, data.AgentflowBlockLabel, data.Shape) = (default, default, null, FlowchartNodeShape.Rectangle);
        }
        if (!ReadNode(ref position, end, out int node, out _, flowDeclaration: true))
            return;
        ref SyntaxRow header = ref _document.Row(node);
        if (position != end || NodeData(node).Shape != FlowchartNodeShape.Rectangle) {
            if (declared.Id.Length > 0)
                NodeData(node) = declared;
            _document.Error(SourceSpan.FromBounds(start, end), DiagnosticCode.InvalidSubgraph);
            return;
        }
        if (reopening) {
            // Declared again: its nodes join the first declaration, whose title stays.
            NodeData(node) = declared;
            header.Span = SourceSpan.FromBounds(header.Span.Start, end);
            _scopes.Items.Add(new FlowchartScope { Row = node, Reopened = true });
            _scope = node;
            return;
        }

        header.Kind = SyntaxKind.FlowchartSubgraph;
        header.Span = SourceSpan.FromBounds(reopening ? header.Span.Start : start, end);
        _scopes.Items.Add(new FlowchartScope { Row = node });
        _scope = node;
    }

    private void End(int start, int end) {
        ref PooledBuffer<FlowchartScope> scopes = ref _scopes.Items;
        if (scopes.Count == 0) {
            _document.Error(SourceSpan.FromBounds(start, end), DiagnosticCode.UnmatchedEnd);
            return;
        }

        ref SyntaxRow subgraph = ref _document.Row(scopes[scopes.Count - 1].Row);
        subgraph.Span = SourceSpan.FromBounds(subgraph.Span.Start, end);
        ref int closed = ref NodeData(scopes[scopes.Count - 1].Row).CloseOrder;
        if (closed == 0)
            closed = ++_closed;
        for (int child = subgraph.FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
            if (_document.Row(child).Kind is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph)
                NodeData(child).Claimed = true;
        }
        scopes.RemoveLast();
        _scope = scopes.Count == 0 ? _diagram : scopes[scopes.Count - 1].Row;
    }

    private readonly void SubgraphDirection(int word, int end) {
        int value = word + 1;
        Trim(ref value, ref end);
        var span = SourceSpan.FromBounds(value, end);
        if (_scope == _diagram) {
            // Mermaid 13 accepts a `direction` outside every subgraph and ignores it (the header's direction stands).
            _document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.DirectionOutsideSubgraph);
            return;
        }

        if (!TryDirection(_source[value..end], out DiagramDirection direction)) {
            _document.Error(span, DiagnosticCode.InvalidDirection);
            return;
        }

        if (!_scopes.Items[_scopes.Items.Count - 1].Reopened)
            NodeData(_scope).Direction = direction;
    }

    private void Chain(int start, int end) {
        int position = start;
        _members.Items.Clear();
        int referenceLength = IdentifierLength(start, end);
        // An edge id on its own: `e1@{ animate: true }`.
        int name = IdentifierLength(start, end);
        int known = name > 0 ? _document.FindId(_source.Slice(start, name)) : -1;
        if (known < 0 && name > 2 && _source.Slice(start, name).StartsWith("L_") && _source[(start + name)..end].StartsWith("@{"))
            known = GeneratedEdge(_source.Slice(start, name));
        if (name > 0 && _source[(start + name)..end].StartsWith("@{") && known >= 0 && _document.Row(known).Kind == SyntaxKind.FlowchartEdge) {
            position = start + name;
            if (Attributes(ref position, end, known) && position != end)
                _document.Error(SourceSpan.FromBounds(position, end), DiagnosticCode.UnexpectedToken);
            return;
        }

        if (!Group(ref position, end))
            return;
        int chain = -1, from = 0;
        SideTable<FlowchartEdgeData> edges = _document.Table<FlowchartEdgeData>();
        while (true) {
            SkipSpace(ref position, end);
            if (position == end)
                return;
            SourceSpan id = default;
            int idLength = IdentifierLength(position, end);
            if (idLength > 0 && position + idLength < end && _source[position + idLength] == '@') {
                id = new(position, idLength);
                position += idLength + 1;
            }

            int operatorStart = position;
            SourceSpan label = default;
            FlowchartLabelFlags flags = FlowchartLabelFlags.None;
            var link = new FlowchartEdgeData();
            if (Operator(_source[position..end], true, ref link, out int length)) {
                position += length;
            }
            else if (Opening(_source[position..end], ref link, out length)) {
                if (!InlineEdge(ref position, end, length, ref link, out label, out flags))
                    return;
            }
            else {
                _document.Error(SourceSpan.FromBounds(position, end), DiagnosticCode.InvalidEdge);
                return;
            }

            var operatorSpan = SourceSpan.FromBounds(operatorStart, position);
            SkipSpace(ref position, end);
            if (position < end && _source[position] == '|') {
                int close = Pipe(position + 1, end);
                if (flags != FlowchartLabelFlags.None || close < 0) {
                    _document.Error(SourceSpan.FromBounds(position, end), DiagnosticCode.InvalidEdgeLabel);
                    return;
                }

                Label(position + 1, close, out label, out flags);
                if (!ValidLabel(position + 1, close, flags, brackets: false)) {
                    _document.Error(SourceSpan.FromBounds(position, close + 1), DiagnosticCode.InvalidEdgeLabel);
                    return;
                }
                position = close + 1;
            }

            int to = _members.Items.Count;
            if (!Group(ref position, end))
                return;
            for (int a = from; a < to; a++) {
                for (int b = to; b < _members.Items.Count; b++) {
                    (link.From, link.FromId) = (_members.Items[a].Row, _members.Items[a].Id);
                    (link.To, link.ToId) = (_members.Items[b].Row, _members.Items[b].Id);
                    link.Operator = operatorSpan;
                    link.Label = label;
                    link.LabelForm = flags;
                    link.Id = id;
                    int payload = edges.Items.Add(link);
                    int edge = _document.AddRow(SyntaxKind.FlowchartEdge, SourceSpan.FromBounds(operatorStart, position), _scope, payload);
                    edges.Items[payload].Chain = chain < 0 ? chain = edge : chain;
                    // Register only the edge that owns the written id, never a fanout sibling.
                    bool ownsId = a == from && b == to;
                    if (!id.IsEmpty && ownsId && _document.FindId(_document.Text(id)) < 0)
                        _document.AddId(id, edge);
                }
            }

            from = to;
        }
    }

    /// <summary>
    /// The edge row so far whose generated id is <paramref name="name"/>, or -1. An edge without its user's id is named
    /// <c>L_&lt;start&gt;_&lt;end&gt;_&lt;n&gt;</c>, <c>n</c> being 0 for the first edge between the two and the count before it plus
    /// one after that, and that name takes metadata as a written id does (packages/shared/src/parser/flow-model.ts
    /// `addSingleLink`, `edgeNamed`).
    /// </summary>
    private readonly int GeneratedEdge(ReadOnlySpan<char> name) {
        SideTable<FlowchartEdgeData> edges = _document.Table<FlowchartEdgeData>();
        var pairs = new Dictionary<(int From, int To), int>();
        for (int row = 0; row < _document.NodeCount; row++) {
            if (_document.Row(row).Kind != SyntaxKind.FlowchartEdge)
                continue;
            ref readonly FlowchartEdgeData edge = ref edges.Items[_document.Row(row).Payload];
            ref int count = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(pairs, (edge.From, edge.To), out _);
            int index = count++;
            if (!edge.Id.IsEmpty && _document.FindId(_document.Text(edge.Id)) == row)
                continue;
            string generated = string.Concat("L_", EndId(edge.From), "_", EndId(edge.To)) + "_" + (index == 0 ? 0 : index + 1).ToString(CultureInfo.InvariantCulture);
            if (name.SequenceEqual(generated))
                return row;
        }
        return -1;
    }

    private readonly string EndId(int row) {
        ref FlowchartNodeData node = ref NodeData(row);
        return node.GeneratedId ?? _document.Text(node.Id).ToString();
    }

    /// <summary>One node, or several joined by <c>&amp;</c>.</summary>
    private bool Group(ref int position, int end) {
        while (true) {
            if (!ReadNode(ref position, end, out int row, out SourceSpan id))
                return false;
            _members.Items.Add(new Member { Row = row, Id = id });
            SkipSpace(ref position, end);
            if (position >= end || _source[position] != '&')
                return true;
            position++;
        }
    }

    /// <summary>The closing <c>|</c> of an edge label, or -1; one inside quotes does not count.</summary>
    private readonly int Pipe(int position, int end) {
        bool quoted = false;
        for (; position < end; position++) {
            if (_source[position] == '"')
                quoted = !quoted;
            else if (!quoted && _source[position] == '|')
                return position;
        }

        return -1;
    }

    private static FlowchartArrowHead HeadOf(char value) => value switch { '>' or '<' => FlowchartArrowHead.Arrow, 'o' => FlowchartArrowHead.Circle, 'x' => FlowchartArrowHead.Cross, _ => FlowchartArrowHead.None };

    /// <summary>
    /// A whole link token: <c>--&gt;</c>, <c>---</c>, <c>-.-&gt;</c>, <c>==&gt;</c> or <c>~~~</c>, any of them longer, with an
    /// optional <c>&lt;</c>, <c>o</c> or <c>x</c> in front and <c>&gt;</c>, <c>o</c>, <c>x</c> or nothing at the end.
    /// </summary>
    internal static bool Operator(ReadOnlySpan<char> text, bool whole, ref FlowchartEdgeData link, out int length) {
        length = 0;
        int at = 0;
        FlowchartArrowHead start = FlowchartArrowHead.None;
        if (whole && text.Length > 2 && text[0] is '<' or 'o' or 'x' && text[1] is '-' or '=' or '.') {
            start = HeadOf(text[0]);
            at = 1;
        }

        int run = at;
        FlowchartEdgeStroke stroke;
        int count;
        if (text[at..].StartsWith("~~~")) {
            while (run < text.Length && text[run] == '~')
                run++;
            (stroke, count) = (FlowchartEdgeStroke.Invisible, run - at - 2);
        }
        else if (text[at..].StartsWith("-.") || text[at..].StartsWith(".")) {
            run += text[at] == '-' ? 1 : 0;
            int dots = run;
            while (run < text.Length && text[run] == '.')
                run++;
            (stroke, count) = (FlowchartEdgeStroke.Dotted, run - dots);
            if (run >= text.Length || text[run] != '-')
                return false;
            run++;
        }
        else {
            if (at >= text.Length)
                return false;
            char line = text[at];
            if (line is not ('-' or '='))
                return false;
            while (run < text.Length && text[run] == line)
                run++;
            bool head = run < text.Length && HeadOf(text[run]) != FlowchartArrowHead.None && text[run] != '<';
            (stroke, count) = (line == '-' ? FlowchartEdgeStroke.Normal : FlowchartEdgeStroke.Thick, run - at - (head ? 1 : 2));
            if (count < 1)
                return false;
        }

        FlowchartArrowHead tip = FlowchartArrowHead.None;
        if (stroke != FlowchartEdgeStroke.Invisible && run < text.Length && text[run] is '>' or 'o' or 'x') {
            tip = HeadOf(text[run]);
            run++;
        }

        if (whole)
            link.StartHead = start;
        (link.Stroke, link.Head, link.Length) = (stroke, tip, count);
        length = run;
        return true;
    }

    /// <summary>The start of a link with inline text: <c>--</c>, <c>-.</c> or <c>==</c>, with an optional head in front.</summary>
    internal static bool Opening(ReadOnlySpan<char> text, ref FlowchartEdgeData link, out int length) {
        length = 0;
        int at = text.Length > 2 && text[0] is '<' or 'o' or 'x' ? 1 : 0;
        ReadOnlySpan<char> line = text[at..];
        if (!line.StartsWith("--") && !line.StartsWith("-.") && !line.StartsWith("=="))
            return false;
        link.StartHead = at == 1 ? HeadOf(text[0]) : FlowchartArrowHead.None;
        link.Stroke = line.StartsWith("-.") ? FlowchartEdgeStroke.Dotted : line[0] == '=' ? FlowchartEdgeStroke.Thick : FlowchartEdgeStroke.Normal;
        length = at + 2;
        return true;
    }

    /// <summary><c>-- text --></c>, <c>-. text .-></c> and <c>== text ==></c>; the closing token must match the opening stroke.</summary>
    private readonly bool InlineEdge(ref int position, int end, int opening, ref FlowchartEdgeData link, out SourceSpan label, out FlowchartLabelFlags flags) {
        int labelStart = position + opening;
        FlowchartEdgeData close = link;
        int at = position;
        if (Closing(labelStart, end, ref close, out int labelEnd, out int length)) {
            int next = labelEnd + length;
            Trim(ref labelStart, ref labelEnd);
            if (labelStart < labelEnd) {
                Label(labelStart, labelEnd, out label, out flags);
                if (ValidLabel(labelStart, labelEnd, flags, brackets: true)) {
                    link = close;
                    position = next;
                    return true;
                }
            }
        }
        else if (link.Stroke != FlowchartEdgeStroke.Dotted
            && _source[labelStart..end].IndexOf(link.Stroke == FlowchartEdgeStroke.Thick ? "==" : "--", StringComparison.Ordinal) is var run and >= 0) {
            at = labelStart + run; // a closer with no head after it: Mermaid's lexer fails at its first character
        }

        _document.Error(SourceSpan.FromBounds(at == position ? LinkTokenStart(at) : at, end), DiagnosticCode.InvalidEdgeLabel);
        label = default;
        flags = FlowchartLabelFlags.None;
        return false;
    }

    /// <summary>
    /// The link that closes the text at <paramref name="text"/> with <paramref name="link"/>'s stroke: where it starts
    /// (<paramref name="end"/> when there is none up to there) and its length.
    /// </summary>
    private readonly bool Closing(int text, int end, ref FlowchartEdgeData link, out int at, out int length) {
        FlowchartEdgeStroke stroke = link.Stroke;
        bool quoted = false;
        length = 0;
        for (at = text; at < end; at++) {
            char value = _source[at];
            if (value == '"')
                quoted = !quoted;
            if (quoted || (stroke == FlowchartEdgeStroke.Dotted ? value is not ('.' or '-') : value != (stroke == FlowchartEdgeStroke.Thick ? '=' : '-')))
                continue;
            FlowchartEdgeData close = link;
            if (Operator(_source[at..end], false, ref close, out length) && close.Stroke == stroke) {
                link = close;
                return true;
            }
            // Text never holds the start of another link.
            if (stroke == FlowchartEdgeStroke.Normal && at + 1 < end && _source[at + 1] == '-')
                return false;
        }

        return false;
    }

    /// <summary>
    /// Whether the label written at <paramref name="start"/>..<paramref name="end"/> is one Mermaid reads: a quoted string must come
    /// first, with no other quote behind it, and brackets belong in quotes unless <paramref name="brackets"/> is set.
    /// </summary>
    private readonly bool ValidLabel(int start, int end, FlowchartLabelFlags flags, bool brackets) {
        ReadOnlySpan<char> text = _source[start..end];
        int quote = Quote(text, 0);
        if (quote < 0)
            return brackets || text.IndexOfAny(ShapeCharacters) < 0;
        if (quote > 0 || Quote(text, 1) is not (var close and > 0))
            return false;
        return Quote(text, close + 1) < 0 && (brackets || (flags & FlowchartLabelFlags.Quoted) != 0 || text[(close + 1)..].IndexOfAny(ShapeCharacters) < 0);
    }

    /// <summary>
    /// Where Mermaid's lexer fails in a shape's label that <see cref="ValidLabel"/> refuses: at what follows a leading string,
    /// else at the first bracket or quote; 0 when neither is found.
    /// </summary>
    private static int LabelFailure(ReadOnlySpan<char> text) {
        int quote = Quote(text, 0);
        if (quote >= 0 && text[..quote].IsWhiteSpace() && Quote(text, quote + 1) is var close and > 0) {
            int after = close + 1;
            while (after < text.Length && char.IsWhiteSpace(text[after]))
                after++;
            return after < text.Length ? after : 0;
        }
        int shape = text.IndexOfAny(ShapeCharacters);
        int first = quote < 0 ? shape : shape < 0 ? quote : Math.Min(quote, shape);
        return Math.Max(first, 0);
    }

    /// <summary>The next <c>"</c> from <paramref name="from"/> on that is not around a tag's attribute (<c>&lt;a href="x"&gt;</c>), or -1.</summary>
    private static int Quote(ReadOnlySpan<char> text, int from) {
        int tagEnd = -1;
        for (int i = from; i < text.Length; i++) {
            if (text[i] == '<' && i > tagEnd && i + 1 < text.Length && (char.IsAsciiLetterOrDigit(text[i + 1]) || text[i + 1] == '_'))
                tagEnd = text[i..].IndexOf('>') is var close and >= 0 ? i + close : text.Length;
            if (text[i] != '"')
                continue;
            if (i >= tagEnd || tagEnd == text.Length || text[i - 1] != '=' || text[(i + 1)..tagEnd].IndexOf('"') is not (var end and >= 0))
                return i;
            i += end + 1;
        }

        return -1;
    }

    /// <summary>A <c>linkStyle</c> number must name a link written above it.</summary>
    private readonly void StyledLinks(int statement) {
        int links = _document.Table<FlowchartEdgeData>().Items.Count;
        for (int child = _document.Row(statement).FirstChild; child >= 0; child = _document.Row(child).NextSibling) {
            ref SyntaxRow target = ref _document.Row(child);
            if (target.Kind != SyntaxKind.LinkStyleTarget)
                continue;
            ref LinkStyleTargetData data = ref _document.Table<LinkStyleTargetData>().Items[target.Payload];
            if ((data.Flags & StyleFlags.Default) == 0 && data.Index >= links)
                _document.Error(SourceSpan.FromBounds(_document.Row(statement).Span.Start, target.Span.End), DiagnosticCode.InvalidLinkStyle); // Mermaid: at the statement
        }
    }

    /// <summary>Whether <paramref name="scope"/> is <paramref name="row"/> or inside it: a subgraph listed inside itself stays put.</summary>
    private readonly bool Encloses(int row, int scope) {
        for (int at = scope; at > 0; at = _document.Row(at).Parent) {
            if (at == row)
                return true;
        }

        return false;
    }

    /// <summary>Mermaid 13 draws a node that so far only a <c>style</c> statement names. It belongs to no subgraph.</summary>
    private void StyledNodes(int statement) {
        ref StyleStatementData data = ref _document.Table<StyleStatementData>().Items[_document.Row(statement).Payload];
        foreach (SourceSpan target in new NameList(_document, data.Targets)) {
            if (target.Length == 0 || IdentifierLength(target.Start, target.End) != target.Length || _document.FindId(target.Of(_source)) >= 0)
                continue;
            int payload = _nodes.Items.Add(new FlowchartNodeData { Id = target });
            int index = _document.AddRow(SyntaxKind.FlowchartNode, target, _diagram, payload);
            _document.AddId(target, index);
        }
    }

    /// <summary>A node reference: id, optional <c>@{ }</c>, optional bracket shape, then <c>:::class</c> suffixes.</summary>
    private bool ReadNode(ref int position, int end, out int index, out SourceSpan id, bool flowDeclaration = false) {
        SkipSpace(ref position, end);
        (index, id) = (-1, default);
        int idStart = position;
        int length = IdentifierLength(position, end);
        if (length == 0) {
            // A link where a node should be fails where Mermaid's link token starts, back at the blanks before it.
            int at = LinkAhead(idStart) ? LinkTokenStart(idStart) : idStart;
            _document.Error(SourceSpan.FromBounds(at, Math.Max(idStart + Math.Min(1, end - idStart), at)), DiagnosticCode.InvalidIdentifier);
            return false;
        }

        id = new SourceSpan(idStart, length);
        if (_source.Slice(idStart, length) is "subgraph" or "end" or "style" or "classDef" or "class" or "click" or "direction" or "linkStyle") {
            // A `click` with nothing after it fails at the line's end, where its node should be.
            int lineEnd = _source[(idStart + length)..].IndexOfAny('\r', '\n') is var stop and >= 0 ? idStart + length + stop : _source.Length;
            bool bare = _source.Slice(idStart, length) is "click" && _source[(idStart + length)..lineEnd].IsWhiteSpace();
            _document.Error(bare ? SourceSpan.FromBounds(lineEnd, lineEnd) : id, DiagnosticCode.ReservedIdentifier);
            return false;
        }

        position += length;
        SkipSpace(ref position, end);
        index = _document.FindId(_source.Slice(idStart, length));
        if (index >= 0 && _document.Row(index).Kind == SyntaxKind.FlowchartEdge) {
            // The id of an edge is not a node's.
            _document.Error(id, DiagnosticCode.DuplicateIdentifier);
            return false;
        }

        if (index < 0) {
            int payload = _nodes.Items.Add(new FlowchartNodeData { Id = id });
            index = _document.AddRow(SyntaxKind.FlowchartNode, id, _scope, payload);
            _document.AddId(id, index);
        }
        else {
            // Root-level forward references can be declared inside a later subgraph.
            ref SyntaxRow existing = ref _document.Row(index);
            if (existing.Parent != _scope && !NodeData(index).Claimed && Encloses(existing.Parent, _scope) &&
                (existing.Kind != SyntaxKind.FlowchartSubgraph || !Encloses(index, _scope))) {
                _document.Reparent(index, _scope);
            }
        }
        // A mention of a subgraph links to it; a label or shape in the mention is not the subgraph's.
        bool ignoreShape = !flowDeclaration && _document.Row(index).Kind is SyntaxKind.FlowchartSubgraph or SyntaxKind.None;
        FlowchartNodeData original = ignoreShape ? NodeData(index) : default;

        if (_source[position..end].StartsWith("@{") && !Attributes(ref position, end, index))
            return false;
        if (position < end && (_source[position] is '[' or '(' or '{' || (_source[position] == '>' && IsTag(_source[(position + 1)..end]))) && !Shape(ref position, end, index))
            return false;
        if (ignoreShape) {
            ref FlowchartNodeData data = ref NodeData(index);
            data.Label = original.Label;
            data.LabelForm = original.LabelForm;
            data.AgentflowBlockLabel = original.AgentflowBlockLabel;
            data.Shape = original.Shape;
        }
        SkipSpace(ref position, end);
        if (_source[position..end].StartsWith("@{") && !Attributes(ref position, end, index))
            return false;
        while (_source[position..end].StartsWith(":::")) {
            position += 3;
            int name = IdentifierLength(position, end);
            if (name == 0) {
                _document.Error(new(position, Math.Max(name, Math.Min(1, end - position))), DiagnosticCode.InvalidIdentifier);
                return false;
            }

            StyleStatements.ClassRef(_document, new(position, name), index);
            position += name;
            SkipSpace(ref position, end);
        }
        return true;
    }

    private readonly bool Shape(ref int position, int end, int index) {
        char open = _source[position];
        bool ellipse = open == '(' && position + 1 < end && _source[position + 1] == '-';
        char close = open switch {
            '[' or '>' => ']',
            '(' => ')',
            _ => '}'
        };
        int nesting = 1;
        bool quoted = false;
        int closing = position + 1;
        for (; closing < end; closing++) {
            char value = _source[closing];
            if (value == '"')
                quoted = !quoted;
            if (!quoted && value == open && !ellipse)
                nesting++;
            if (!quoted && value == close) {
                if (ellipse && (closing <= position + 1 || _source[closing - 1] is not ('-' or '/' or ')'))) {
                    if (closing + 1 < end && _source[closing + 1] == ')')
                        continue;
                    _document.Error(SourceSpan.FromBounds(position, closing + 1), DiagnosticCode.UnterminatedShape);
                    return false;
                }
                if (--nesting == 0)
                    break;
            }
        }

        if (closing >= end) {
            _document.Error(SourceSpan.FromBounds(position, end), DiagnosticCode.UnterminatedShape);
            return false;
        }

        int start = position + 1;
        int stop = closing;
        ReadOnlySpan<char> label = _source[start..stop];
        FlowchartNodeShape shape = open switch {
            '(' => FlowchartNodeShape.Rounded,
            '{' => FlowchartNodeShape.Rhombus,
            '>' => FlowchartNodeShape.Asymmetric,
            _ => FlowchartNodeShape.Rectangle
        };
        int strip = 0;
        if (ellipse) {
            if (label.Length < 2) {
                _document.Error(SourceSpan.FromBounds(position, closing + 1), DiagnosticCode.UnterminatedShape);
                return false;
            }
            shape = FlowchartNodeShape.Ellipse;
            strip = 1;
        }
        else if (open == '{' && label.Length >= 2 && label[0] == '{' && label[^1] == '}') {
            shape = FlowchartNodeShape.Hexagon;
            strip = 1;
        }
        else if (open == '[' && label.Length >= 2 && label[0] is '/' or '\\' && label[^1] is '/' or '\\') {
            shape = (label[0], label[^1]) switch {
                ('/', '/') => FlowchartNodeShape.LeanRight,
                ('\\', '\\') => FlowchartNodeShape.LeanLeft,
                ('/', '\\') => FlowchartNodeShape.Trapezoid,
                _ => FlowchartNodeShape.TrapezoidAlternate
            };
            strip = 1;
        }
        else if (open == '[' && label.Length >= 2 && label[0] == '[' && label[^1] == ']') {
            shape = FlowchartNodeShape.Subroutine;
            strip = 1;
        }
        else if (open == '[' && label.Length >= 2 && label[0] == '(' && label[^1] == ')') {
            shape = FlowchartNodeShape.Cylinder;
            strip = 1;
        }
        else if (open == '(' && label.Length >= 4 && label[..2] is "((" && label[^2..] is "))") {
            shape = FlowchartNodeShape.DoubleCircle;
            strip = 2;
        }
        else if (open == '(' && label.Length >= 2 && label[0] == '(' && label[^1] == ')') {
            shape = FlowchartNodeShape.Circle;
            strip = 1;
        }
        else if (open == '(' && label.Length >= 2 && label[0] == '[' && label[^1] == ']') {
            shape = FlowchartNodeShape.Stadium;
            strip = 1;
        }

        start += strip;
        stop -= strip;
        Label(start, stop, out SourceSpan text, out FlowchartLabelFlags flags);
        if (((flags & FlowchartLabelFlags.Quoted) == 0 && _source[start..stop].IndexOfAny(ShapeCharacters) >= 0) || !ValidLabel(start, stop, flags, brackets: false)) {
            _document.Error(SourceSpan.FromBounds(start + LabelFailure(_source[start..stop]), stop), DiagnosticCode.InvalidShapeLabel);
            return false;
        }

        ref FlowchartNodeData node = ref NodeData(index);
        if (node.Embedded > 0) {
            EmbeddedBlocks.Duplicate(_document, SourceSpan.FromBounds(position, closing + 1), _document.Text(node.Id), "no node can have it with a shape or label of its own");
            return false;
        }
        node.Bracketed = true;
        node.Label = text;
        node.AgentflowBlockLabel = null;
        node.LabelForm = flags;
        node.Shape = shape;
        position = closing + 1;
        return true;
    }

    private readonly bool Attributes(ref int position, int end, int index) {
        int at = position;
        bool quoted = false;
        int close = position + 2;
        for (; close < end; close++) {
            char value = _source[close];
            if (value == '"')
                quoted = !quoted;
            if (!quoted && value == '}')
                break;
            if (!quoted && value == '{') {
                _document.Error(new(close, 1), DiagnosticCode.InvalidAttributes);
                return false;
            }
        }

        if (close == end || quoted) {
            _document.Error(SourceSpan.FromBounds(position, end), DiagnosticCode.InvalidAttributes);
            return false;
        }

        int cursor = position + 2;
        int stop = close;
        int body = cursor, mappingIndent = -1;
        // On one line the body is a YAML flow mapping, where a comma separates pairs; on several it is a block mapping, where a
        // comma is text and every key has the same indentation. A line break inside a string does not count.
        bool multiline = false;
        for (int i = cursor; i < stop && !multiline; i++) {
            if (_source[i] == '"')
                quoted = !quoted;
            multiline = !quoted && _source[i] is '\r' or '\n';
        }
        bool labelApplied = false, metadataMarkdown = false, typed = false;
        // Mermaid checks the shape once the YAML has read: a later YAML error comes first.
        SourceSpan? unknownShape = null;
        Trim(ref cursor, ref stop);
        while (cursor < stop) {
            int colon = _source[cursor..stop].IndexOf(':');
            if (colon < 1) {
                _document.Error(SourceSpan.FromBounds(cursor, stop), DiagnosticCode.InvalidAttributes);
                return false;
            }

            int keyStart = cursor;
            int keyEnd = cursor + colon;
            Trim(ref keyStart, ref keyEnd);
            if (multiline) {
                int indent = keyStart - Math.Max(body, AgentflowBlockScalar.LineStart(_source, keyStart));
                if (mappingIndent >= 0 && indent != mappingIndent) {
                    _document.Error(SourceSpan.FromBounds(keyStart, keyEnd), DiagnosticCode.InvalidAttributes);
                    return false;
                }
                mappingIndent = indent;
            }
            bool keyQuoted = UnquoteMetadata(ref keyStart, ref keyEnd);
            if (!Unescape(at, close, keyStart, keyEnd, keyQuoted, out string? decodedKey))
                return false;
            cursor += colon + 1;
            SkipSpace(ref cursor, stop);
            // The body is YAML: a newline separates pairs as a comma does, and `|` or `>` starts an indented block.
            string? blockLabel = null;
            int comma = cursor;
            if (cursor < stop && _source[cursor] is '|' or '>') {
                int lineStart = keyStart, indent = 0;
                while (lineStart > 0 && _source[lineStart - 1] is not ('\r' or '\n'))
                    lineStart--;
                while (lineStart + indent < keyStart && _source[lineStart + indent] == ' ')
                    indent++;
                if (!AgentflowBlockScalar.TryRead(_source, ref comma, stop, indent, out blockLabel) || blockLabel is null) {
                    _document.Error(SourceSpan.FromBounds(cursor, stop), DiagnosticCode.InvalidAttributes);
                    return false;
                }
            }
            quoted = false;
            // A single-quoted scalar, in which `''` is a quote.
            bool single = blockLabel is null && comma < stop && _source[comma] == '\'';
            if (single) {
                for (comma++; comma < stop && (_source[comma] != '\'' || (comma + 1 < stop && _source[comma + 1] == '\'')); comma++)
                    comma += _source[comma] == '\'' ? 1 : 0;
                if (comma >= stop) {
                    _document.Error(SourceSpan.FromBounds(cursor, stop), DiagnosticCode.InvalidAttributes);
                    return false;
                }
                comma++;
            }
            for (; blockLabel is null && comma < stop; comma++) {
                if (_source[comma] == '"')
                    quoted = !quoted;
                if (!quoted && (_source[comma] is '\r' or '\n' || (!multiline && _source[comma] == ',')))
                    break;
            }

            if (quoted) {
                _document.Error(SourceSpan.FromBounds(cursor, stop), DiagnosticCode.InvalidAttributes);
                return false;
            }

            int valueStart = cursor;
            int valueEnd = comma;
            Trim(ref valueStart, ref valueEnd);
            bool valueQuoted = UnquoteMetadata(ref valueStart, ref valueEnd);
            // Nothing may follow a quoted scalar, and a plain one holds no second pair.
            ReadOnlySpan<char> scalar = _source[valueStart..valueEnd];
            if (blockLabel is null && !valueQuoted && (scalar is ['"' or '\'', ..] || (multiline && scalar.Contains(": ", StringComparison.Ordinal)))) {
                _document.Error(SourceSpan.FromBounds(valueStart, valueEnd), DiagnosticCode.InvalidAttributes);
                return false;
            }
            if (!Unescape(at, close, valueStart, valueEnd, valueQuoted, out string? decodedValue))
                return false;
            var key = SourceSpan.FromBounds(keyStart, keyEnd);
            var value = SourceSpan.FromBounds(valueStart, valueEnd);
            int property = AddPair(SyntaxKind.FlowchartNodeProperty, SourceSpan.FromBounds(keyStart, valueEnd + (valueQuoted ? 1 : 0)), index, key, value, valueQuoted);
            if (decodedKey is not null || decodedValue is not null) {
                ref FlowchartPairData pair = ref _document.Data<FlowchartPairData>(property);
                (pair.DecodedKey, pair.ProjectedValue) = (decodedKey, decodedValue);
            }
            ReadOnlySpan<char> name = decodedKey ?? key.Of(_source), read = decodedValue ?? value.Of(_source);
            if (_document.Row(index).Kind == SyntaxKind.FlowchartEdge) {
                cursor = comma < stop ? comma + 1 : stop;
                SkipSpace(ref cursor, stop);
                continue;
            }

            ref FlowchartNodeData node = ref NodeData(index);
            if (name is "shape") {
                // Mermaid 12's own names (`lean_right`, `roundedRect`) are not for authors.
                if (!ShapeTable.Names.TryGetValue(read, out FlowchartNodeShape shape) || read.IndexOfAny(s_upperOrUnderscore) >= 0)
                    unknownShape ??= value;
                else
                    node.Shape = shape;
            }
            // An empty one is none, and the node keeps its text (diagram-flowchart parser/model.ts applyDocLabel).
            else if (name is "label" && (blockLabel is not null || !read.IsEmpty)) {
                node.Label = value;
                node.LabelForm = FlowchartLabelFlags.Present | FlowchartLabelFlags.Metadata | (single ? FlowchartLabelFlags.SingleQuoted : valueQuoted ? FlowchartLabelFlags.Quoted : 0)
                    | (decodedValue is null ? 0 : FlowchartLabelFlags.AgentflowDoubleQuoted);
                node.AgentflowBlockLabel = blockLabel?.TrimEnd('\n');
                labelApplied = true;
            }
            else if (name is "labelType") {
                (typed, metadataMarkdown) = (true, read is not ("text" or "string"));
            }
            else if (name is "view") {
                node.AgentflowCollapsed = read is "collapsed";
            }

            cursor = comma < stop ? comma + 1 : stop;
            SkipSpace(ref cursor, stop);
        }

        if (unknownShape is { } unknown) {
            // Mermaid reports it at the `@` of the metadata.
            _document.Error(SourceSpan.FromBounds(at, Math.Max(at, unknown.End)), DiagnosticCode.UnknownShape);
            return false;
        }

        // A metadata-only type does not rewrite a previously declared label. A new
        // label without an explicit type keeps the plain-text default of v13.
        if (labelApplied) {
            ref FlowchartNodeData node = ref NodeData(index);
            if (metadataMarkdown)
                node.LabelForm |= FlowchartLabelFlags.MetadataMarkdown;
            if (typed || !ReadMarkdownString(ref node))
                node.LabelForm |= FlowchartLabelFlags.Literal;
        }
        position = close + 1;
        return true;
    }

    /// <summary>
    /// Whether a metadata label is a markdown string, all of it between two backticks with none inside (13.0.0's <c>labelSource</c>), as it is
    /// between brackets. Its span is then what stands between the quotes; where YAML makes the text another than the source's, the text is kept.
    /// </summary>
    private readonly bool ReadMarkdownString(ref FlowchartNodeData node) {
        string? block = node.AgentflowBlockLabel;
        if (block is null && (node.LabelForm & (FlowchartLabelFlags.Quoted | FlowchartLabelFlags.SingleQuoted)) == 0)
            return false;
        ReadOnlySpan<char> written = node.Label.Of(_source);
        string? read = block ?? ((node.LabelForm & FlowchartLabelFlags.AgentflowDoubleQuoted) != 0 ? FlowchartLabels.Scalar(written, node.LabelForm) : null);
        ReadOnlySpan<char> text = (read ?? written).Trim();
        if (text.Length < 2 || text[0] != '`' || text[1..].IndexOf('`') != text.Length - 2)
            return false;
        // A block's own line, which may hold a comment, comes before its text.
        int lines = block is null ? 0 : written.IndexOf('\n') + 1, start = lines + written[lines..].IndexOf('`'), end = written.LastIndexOf('`') + 1;
        if (block is not null ? written[start..end].Contains('\n') : read is not null && written.Trim() is not ['`', .., '`']) {
            node.AgentflowBlockLabel = text[1..^1].ToString();
            node.LabelForm |= FlowchartLabelFlags.MetadataMarkdown;
            return false;
        }
        node.Label = new(node.Label.Start + start, end - start);
        node.AgentflowBlockLabel = null;
        return true;
    }

    /// <summary>
    /// The text of a double-quoted key or value of the metadata from <paramref name="at"/> to <paramref name="close"/> with its YAML escapes
    /// decoded, or null for one without any. An escape YAML does not have is an error where Mermaid 13 reports it: at the opening quote, or
    /// for the whole `@{ … }` when it doesn't read the data in place (shared flow-parser-base.ts `inPlace`), which a `#` and a line break in
    /// a string rule out.
    /// </summary>
    private readonly bool Unescape(int at, int close, int start, int end, bool quoted, out string? decoded) {
        decoded = null;
        if (!quoted || _source[start - 1] != '"' || !_source[start..end].Contains('\\'))
            return true;
        if (AgentflowQuotedScalar.TryDecode(_source[start..end], single: false, out string text)) {
            decoded = text;
            return true;
        }
        bool inPlace = !_source[(at + 2)..close].Contains('#'), inString = false;
        for (int i = at + 2; i < close && inPlace; i++) {
            inString ^= _source[i] == '"';
            inPlace = !inString || _source[i] is not ('\r' or '\n');
        }
        _document.Error(inPlace ? new SourceSpan(start - 1, 1) : SourceSpan.FromBounds(at, close + 1), DiagnosticCode.InvalidAttributes);
        return false;
    }

    private readonly bool UnquoteMetadata(ref int start, ref int end) {
        if (end - start < 2 || _source[start] != _source[end - 1] || _source[start] is not ('"' or '\''))
            return false;
        start++;
        end--;
        return true;
    }

    /// <summary>Trims whitespace and one pair of surrounding quotes; the span excludes the quotes.</summary>
    private readonly void Label(int start, int end, out SourceSpan label, out FlowchartLabelFlags flags) {
        Trim(ref start, ref end);
        flags = FlowchartLabelFlags.Present;
        if (Unquote(ref start, ref end))
            flags |= FlowchartLabelFlags.Quoted;
        else if (start < end && _source[start] == '"')
            flags |= FlowchartLabelFlags.StringFirst;
        label = SourceSpan.FromBounds(start, end);
    }

    private readonly bool Unquote(ref int start, ref int end) {
        if (end - start < 2 || _source[start] != '"' || _source[end - 1] != '"')
            return false;
        start++;
        end--;
        return true;
    }

    /// <summary>Letters, digits, <c>_</c>, <c>.</c>, <c>/</c>, <c>$</c>, <c>#</c>, <c>&amp;</c> between two of them, colons outside <c>:::</c> class syntax, and <c>-</c> unless a link could start there.</summary>
    private readonly int IdentifierLength(int position, int end) {
        int length = 0;
        while (position + length < end) {
            char value = _source[position + length];
            if (value == ':' && _source[(position + length)..end].StartsWith(":::"))
                break;
            // `id->text]`: a dash before a tag's `>` is the id's.
            if (value == '-' && length > 0 && position + length + 1 < end && _source[position + length + 1] == '>' && IsTag(_source[(position + length + 2)..end]))
                return length + 1;
            if (value is '%' or '!' or '\'' or '*' or '+' or '?' or '\\' or '#' or '`') {
                length++;
                continue;
            }
            // `R&D` is one name; `a & b`, `a& b` and `a[x]&b` are two.
            if (value == '&' && length > 0 && position + length + 1 < end && (IsIdentifier(_source[position + length + 1]) || _source[position + length + 1] == '&')) {
                length++;
                continue;
            }
            if (!char.IsLetterOrDigit(value) && value is not ('_' or '$' or '/' or '.' or ':') && (value != '-' || position + length + 1 >= end || _source[position + length + 1] is '-' or '>' or '.'))
                break;
            length++;
        }

        return length;
    }

    private readonly void SkipSpace(ref int position, int end) {
        while (position < end && char.IsWhiteSpace(_source[position]))
            position++;
    }

    private readonly void Trim(ref int start, ref int end) {
        while (start < end && char.IsWhiteSpace(_source[start]))
            start++;
        while (end > start && char.IsWhiteSpace(_source[end - 1]))
            end--;
    }

    internal static bool TryDirection(ReadOnlySpan<char> text, out DiagramDirection direction) {
        (bool valid, direction) = text switch {
            "TD" or "TB" or "v" => (true, DiagramDirection.TopToBottom),
            "BT" or "^" => (true, DiagramDirection.BottomToTop),
            "LR" or ">" => (true, DiagramDirection.LeftToRight),
            "RL" or "<" => (true, DiagramDirection.RightToLeft),
            _ => (false, DiagramDirection.TopToBottom)
        };
        return valid;
    }
}
