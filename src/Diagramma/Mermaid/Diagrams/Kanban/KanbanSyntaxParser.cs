namespace Diagramma.Mermaid.Diagrams.Kanban;

/// <summary>
/// Kanban parser: Mermaid 13's indentation-tree lexer (<see cref="TreeLexer"/>, v12's <c>kanban.jison</c> rules) over the
/// <see cref="JisonText"/> view, and its grammar:
/// <code>
/// start     = [ SPACELINE ( SPACELINE | NL )* ] KANBAN [ NL ] ( statement stop )+
/// stop      = ( NL | EOF | SPACELINE ) ( NL | EOF )*
/// statement = SPACELIST [ item | ICON | CLASS ] | SPACELINE | item | ICON | CLASS | ACC_TITLE | ACC_DESCR
/// item      = ( NODE_ID [ shape ] | shape ) SHAPE_DATA*
/// </code>
/// then v12's model checks: an item indented less than the first, once another item follows; a decoration before any item;
/// shape data that is not YAML, is empty, or names a <c>shape</c> that is not a lower-case string. A malformed statement
/// reports one diagnostic; parsing resumes at the next line.
/// </summary>
internal ref struct KanbanSyntaxParser {
    private const uint Skipped = (1u << (int)TreeKind.IconStart) | (1u << (int)TreeKind.IconEnd) | (1u << (int)TreeKind.ClassStart)
        | (1u << (int)TreeKind.ClassEnd) | (1u << (int)TreeKind.StringStart) | (1u << (int)TreeKind.StringEnd)
        | (1u << (int)TreeKind.MdStringStart) | (1u << (int)TreeKind.MdStringEnd) | (1u << (int)TreeKind.ShapeDataEnd);

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    private TreeLexer _lexer;
    private TreeToken _token;
    /// <summary>The skipped kinds between the previous token and <see cref="_token"/>, as bits.</summary>
    private uint _gap;
    private int _gapStart, _gapEnd;
    /// <summary>The last token that opened a shape, string, icon or shape data: what an unclosed text names.</summary>
    private TreeToken _opener;
    private int _diagram;
    private int _column;
    private int _base;
    private int _count;
    private int _last;
    private bool _afterBlank;
    private bool _lineEnded;
    private PooledBuffer<SourceSpan> _shallow;
    private PooledBuffer<char> _data;
    private PooledBuffer<int> _dataAt;
    private PooledBuffer<ShapeDataPair> _pairs;

    private KanbanSyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _lexer = new TreeLexer(_text, "kanban", shapeData: true, accessibility: true);
        _diagram = -1;
        _column = -1;
        _last = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var jison = JisonText.Build(document, v12Directives: false);
        var parser = new KanbanSyntaxParser(document, jison);
        try {
            parser.Run();
        }
        finally {
            parser._shallow.Release();
            parser._data.Release();
            parser._dataAt.Release();
            parser._pairs.Release();
            jison.Release();
        }
    }

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, span, parent, payload);
    }

    private readonly SourceSpan Span(int start, int end) => _jison.Span(start, end, _source.Length);

    private readonly SourceSpan Trimmed(int start, int end) {
        SourceSpan span = Span(start, end);
        return SourceLines.Trim(_source, span.Start, span.End);
    }

    private readonly void Error(SourceSpan span, DiagnosticCode code) => _document.Error(span, code);

    private readonly void Fail(DiagnosticCode code) => Error(Named(), code);

    /// <summary>
    /// The token an error names (Mermaid 13's <c>namedToken</c> and kanban's <c>namedRange</c>): the current one, or for an
    /// indent the one after it unless a line break or the end follows; a decoration from its <c>:::</c> or <c>::icon(</c>.
    /// </summary>
    private readonly SourceSpan Named() {
        TreeToken token = _token;
        if (token.Kind == TreeKind.SpaceList) {
            TreeLexer peek = _lexer;
            TreeToken next;
            do
                next = peek.Next();
            while ((Skipped & (1u << (int)next.Kind)) != 0);
            if (!IsStop(next.Kind) && next.Kind != TreeKind.EndOfInput)
                token = next;
        }
        // `:::` and `::icon(` come right before the decoration's text.
        int start = token.Kind switch {
            TreeKind.Class => token.Start - 3,
            TreeKind.Icon => token.Start - 7,
            _ => token.Start,
        };
        return Span(start, Math.Max(token.End, start));
    }

    private readonly bool Has(TreeKind kind) => (_gap & (1u << (int)kind)) != 0;

    private void Advance() {
        (_gap, _gapStart) = (0, -1);
        while (true) {
            TreeToken token = _lexer.Next();
            if (token.Kind is TreeKind.NodeDStart or TreeKind.StringStart or TreeKind.MdStringStart or TreeKind.IconStart or TreeKind.ShapeDataStart)
                _opener = token;
            if ((Skipped & (1u << (int)token.Kind)) == 0) {
                _token = token;
                return;
            }
            _gap |= 1u << (int)token.Kind;
            if (_gapStart < 0)
                _gapStart = token.Start;
            _gapEnd = token.End;
        }
    }

    private static bool IsStop(TreeKind kind) => kind is TreeKind.Newline or TreeKind.Eof or TreeKind.SpaceLine;

    private void Run() {
        Advance();
        if (_token.Kind == TreeKind.SpaceLine) {
            Advance();
            while (_token.Kind is TreeKind.SpaceLine or TreeKind.Newline)
                Advance();
        }
        if (_token.Kind != TreeKind.Keyword) {
            Error(Span(_token.Start, Math.Max(_token.End, _token.Start)), DiagnosticCode.ExpectedHeader);
            return;
        }
        SourceSpan keyword = Span(_token.Start, _token.End);
        _diagram = Add(SyntaxKind.KanbanDiagram, SourceSpan.FromBounds(keyword.Start, _source.Length), 0, new KanbanDiagramData { Keyword = keyword });
        int keywordEnd = _token.End;
        Advance();
        // Mermaid 13 reads text glued to the keyword (`kanban-beta`, `kanban:`) as a column; that hurts meaning, so it stays an error.
        if (_token.Start == keywordEnd && _token.Kind is not (TreeKind.Newline or TreeKind.Eof or TreeKind.EndOfInput or TreeKind.SpaceLine or TreeKind.SpaceList)) {
            Error(Span(_token.Start, Math.Max(_token.End, _token.Start + 1)), DiagnosticCode.ExpectedHeader);
            Recover();
        }
        else if (_token.Kind == TreeKind.Newline) {
            Advance();
        }

        while (_token.Kind != TreeKind.EndOfInput) {
            if (!Statement() || !Stop())
                Recover();
        }
    }

    /// <summary>Skips to the next line break, then past it.</summary>
    private void Recover() {
        while (_token.Kind != TreeKind.EndOfInput && !IsStop(_token.Kind))
            Advance();
        Separator();
    }

    private void Separator() {
        if (_token.Kind == TreeKind.EndOfInput)
            return;
        Advance();
        while (_token.Kind is TreeKind.Newline or TreeKind.Eof)
            Advance();
    }

    private bool Stop() {
        if (_lineEnded) {
            _lineEnded = false;
            return true;
        }
        if (IsStop(_token.Kind)) {
            Separator();
            return true;
        }
        if (_token.Kind == TreeKind.EndOfInput) {
            EndsOpen();
            return false;
        }
        // After a blank or comment line, or a bare `:::` that took the line break: one report, and the statement here is read.
        if (_afterBlank || Has(TreeKind.ClassEnd)) {
            Fail(DiagnosticCode.UnexpectedToken);
            return true;
        }
        Fail(DiagnosticCode.UnexpectedToken);
        return false;
    }

    /// <summary>The text ended inside a shape, string, icon or shape data, or where a line break was due.</summary>
    private readonly void EndsOpen() {
        if (_lexer.InInitial) {
            Error(Span(_text.Length, _text.Length), DiagnosticCode.UnexpectedToken);
            return;
        }
        SourceSpan at = Span(_opener.Start, _opener.End);
        Error(at, _opener.Kind switch {
            TreeKind.StringStart or TreeKind.MdStringStart => DiagnosticCode.UnterminatedString,
            TreeKind.ShapeDataStart => DiagnosticCode.InvalidAttributes,
            TreeKind.IconStart => DiagnosticCode.UnexpectedToken,
            _ => DiagnosticCode.UnterminatedShape,
        });
    }

    private bool Statement() {
        _afterBlank = false;
        switch (_token.Kind) {
            case TreeKind.SpaceList: {
                int indent = _token.End - _token.Start;
                Advance();
                if (Content(indent, out bool read))
                    return read;
                if (_token.Kind == TreeKind.SpaceList && Has(TreeKind.ClassEnd)) {
                    Fail(DiagnosticCode.UnexpectedToken);
                    _lineEnded = true;
                    return true;
                }
                if (!IsStop(_token.Kind) && _token.Kind != TreeKind.EndOfInput) {
                    Fail(DiagnosticCode.InvalidItem);
                    return false;
                }
                return true;
            }
            case TreeKind.SpaceLine:
                Advance();
                _afterBlank = true;
                return true;
            default:
                if (Content(0, out bool ok))
                    return ok;
                Fail(_token.Kind == TreeKind.Eof && _count == 0 ? DiagnosticCode.EmptyDiagram : DiagnosticCode.InvalidItem);
                return false;
        }
    }

    /// <summary>An item, a decoration or an accessibility statement at the cursor: whether one was there, and whether it read.</summary>
    private bool Content(int indent, out bool read) {
        switch (_token.Kind) {
            case TreeKind.NodeId or TreeKind.NodeDStart:
                read = Item(indent);
                return true;
            case TreeKind.Icon or TreeKind.Class:
                Decoration();
                read = true;
                return true;
            case TreeKind.AccTitle or TreeKind.AccDescr:
                read = Accessibility();
                return true;
            default:
                read = false;
                return false;
        }
    }

    private bool Accessibility() {
        TreeToken token = _token;
        bool title = token.Kind == TreeKind.AccTitle;
        Advance();
        SourceSpan span = Span(token.Start, token.End);
        ReadOnlySpan<char> text = _text[token.Start..token.End];
        int brace = text.IndexOf('{');
        int colon = text.IndexOf(':');
        if (!title && brace >= 0 && (colon < 0 || brace < colon) && text[^1] != '}') {
            Error(span, DiagnosticCode.UnclosedDescription);
            return false;
        }
        LangiumTokens.AddAccessible(_document, title ? LangiumText.AccTitle : LangiumText.AccDescr, span.Start, span.End);
        return true;
    }

    /// <summary><c>node [ SHAPE_DATA+ ]</c>, then v12's <c>addNode</c>.</summary>
    private bool Item(int indent) {
        int start = _token.Start;
        int end = start;
        var data = new KanbanItemData { Indent = indent };
        if (_token.Kind == TreeKind.NodeId) {
            data.Id = data.Label = Trimmed(_token.Start, _token.End);
            end = _token.End;
            Advance();
        }
        if (_token.Kind == TreeKind.NodeDStart) {
            TreeToken open = _token;
            Advance();
            if (_token.Kind != TreeKind.NodeDescr) {
                if (_token.Kind == TreeKind.EndOfInput)
                    EndsOpen();
                else
                    Fail(DiagnosticCode.InvalidShapeLabel);
                return false;
            }
            Advance();
            if (_token.Kind != TreeKind.NodeDEnd) {
                if (_token.Kind == TreeKind.EndOfInput)
                    EndsOpen();
                else
                    Fail(DiagnosticCode.UnterminatedShape);
                return false;
            }
            data.HasBrackets = true;
            data.Label = Span(open.End, _token.Start);
            end = _token.End;
            Advance();
        }
        int row = AddItem(ref data, Span(start, end));
        if (_token.Kind != TreeKind.ShapeDataStart)
            return true;
        return ShapeData(row);
    }

    private int AddItem(ref KanbanItemData data, SourceSpan span) {
        // v12's `getSection` threw at any item after one indented less than the first.
        foreach (SourceSpan shallow in _shallow.Span)
            Error(shallow, DiagnosticCode.InvalidItem);
        _shallow.Clear();
        bool first = _count == 0;
        if (first)
            _base = data.Indent;
        bool column = first || data.Indent == _base;
        data.Ordinal = ++_count;
        int row = Add(column ? SyntaxKind.KanbanColumn : SyntaxKind.KanbanCard, span, column ? _diagram : _column, data);
        if (column) {
            _column = row;
        }
        else {
            ref SyntaxRow owner = ref _document.Row(_column);
            owner.Span = SourceSpan.FromBounds(owner.Span.Start, span.End);
        }
        if (data.Indent < _base)
            _shallow.Add(span);
        _last = row;
        if (!data.Id.IsEmpty && _document.FindId(_document.Text(data.Id)) < 0)
            _document.AddId(data.Id, row);
        return row;
    }

    /// <summary>Whether the joined data is one stretch of the source with no <c>#</c>, which Mermaid reads as YAML in place.</summary>
    private readonly bool InPlace(ReadOnlySpan<char> text) {
        ReadOnlySpan<int> at = _dataAt.Span;
        return at.IsEmpty || (at[^1] - at[0] == at.Length - 1 && !text.Contains('#'));
    }

    /// <summary>The <c>SHAPE_DATA</c> tokens joined, as v12's rule joined them, then read as YAML the way <c>addNode</c> did.</summary>
    private bool ShapeData(int row) {
        int start = _token.Start, end = _token.End;
        bool closed = false, block = false;
        _data.Clear();
        _dataAt.Clear();
        while (_token.Kind is TreeKind.ShapeDataStart or TreeKind.ShapeData or TreeKind.ShapeDataQuote or TreeKind.ShapeDataStr) {
            if (_token.Kind != TreeKind.ShapeDataStart) {
                for (int i = _token.Start; i < _token.End; i++) {
                    _data.Add(_text[i]);
                    _dataAt.Add(i);
                }
                block |= _token.Kind == TreeKind.ShapeData && _text[_token.Start.._token.End].Contains('\n');
            }
            end = _token.End;
            Advance();
            closed = Has(TreeKind.ShapeDataEnd);
            if (closed)
                end = _gapEnd;
        }
        SourceSpan span = Span(start, end);
        ref SyntaxRow item = ref _document.Row(row);
        item.Span = SourceSpan.FromBounds(item.Span.Start, span.End);
        if (_document.Row(row).Kind == SyntaxKind.KanbanCard) {
            ref SyntaxRow owner = ref _document.Row(_column);
            owner.Span = SourceSpan.FromBounds(owner.Span.Start, Math.Max(owner.Span.End, span.End));
        }
        if (!closed) {
            if (_token.Kind == TreeKind.EndOfInput)
                EndsOpen();
            else
                Fail(DiagnosticCode.InvalidAttributes);
            return false;
        }
        ReadOnlySpan<char> text = _data.Span;
        switch (KanbanShapeData.Read(text, block, ref _pairs, out int errorAt)) {
            case ShapeDataResult.Map:
                break;
            case ShapeDataResult.Ignored:
                return true;
            case ShapeDataResult.Invalid:
                // Mermaid reads data that is the source's text in place, and so places the YAML error.
                Error(errorAt >= 0 && InPlace(text) ? DataAt(errorAt) : span, DiagnosticCode.InvalidYaml);
                return true;
            case ShapeDataResult.TooDeep:
                _document.Report(DiagnosticSeverity.Error, InPlace(text) ? DataAt(errorAt) : span, DiagnosticCode.InvalidYaml,
                    "The data nests too deeply to be read.", default);
                return true;
            case ShapeDataResult.DuplicateKey:
                Error(errorAt >= 0 && InPlace(text) ? DataAt(errorAt) : span, DiagnosticCode.DuplicateDataKey);
                return true;
            case ShapeDataResult.BadShape:
                Error(span, DiagnosticCode.UnknownShape);
                return true;
            default:
                Error(span, DiagnosticCode.InvalidAttributes);
                return true;
        }
        ReadOnlySpan<int> at = _dataAt.Span;
        foreach (ShapeDataPair pair in _pairs.Span) {
            SourceSpan key = pair.KeyEnd > pair.KeyStart ? Span(at[pair.KeyStart], at[pair.KeyEnd - 1] + 1)
                : new SourceSpan(pair.KeyStart < at.Length ? Span(at[pair.KeyStart], at[pair.KeyStart]).Start : span.End - 1, 0);
            int valueStart = pair.ValueStart, valueEnd = pair.ValueEnd;
            if (valueEnd - valueStart >= 2 && text[valueStart] == '\'' && text[valueEnd - 1] == '\'')
                (valueStart, valueEnd) = (valueStart + 1, valueEnd - 1);
            SourceSpan value = valueEnd > valueStart ? Span(at[valueStart], at[valueEnd - 1] + 1)
                : new SourceSpan(valueStart < at.Length ? Span(at[valueStart], at[valueStart]).Start : span.End - 1, 0);
            KanbanMetadataKind kind = Unquoted(text[pair.KeyStart..pair.KeyEnd]) switch {
                "assigned" => KanbanMetadataKind.Assigned,
                "ticket" => KanbanMetadataKind.Ticket,
                "priority" => KanbanMetadataKind.Priority,
                "label" => KanbanMetadataKind.Label,
                _ => KanbanMetadataKind.Unknown,
            };
            Add(SyntaxKind.KanbanMetadata, SourceSpan.FromBounds(key.Start, Math.Max(key.End, value.End)), row,
                new KanbanMetadataData { Key = key, Value = value, Kind = kind });
        }
        return true;
    }

    /// <summary>The source character at index <paramref name="index"/> of the joined data, or the one past its end.</summary>
    private readonly SourceSpan DataAt(int index) {
        ReadOnlySpan<int> at = _dataAt.Span;
        int from = index < at.Length ? at[index] : at.IsEmpty ? _gapEnd - 1 : at[^1] + 1;
        return Span(from, from + 1);
    }

    private static ReadOnlySpan<char> Unquoted(ReadOnlySpan<char> text) =>
        text.Length >= 2 && text[0] is '"' or '\'' && text[^1] == text[0] ? text[1..^1] : text;

    /// <summary><c>ICON</c> or <c>CLASS</c>: v12's <c>decorateNode</c>, on the last item in source order.</summary>
    private void Decoration() {
        TreeToken token = _token;
        bool icon = token.Kind == TreeKind.Icon;
        int opener = _gapStart >= 0 ? _gapStart : token.Start;
        Advance();
        int close = icon && Has(TreeKind.IconEnd) ? _gapEnd : token.End;
        SourceSpan span = Span(opener, close);
        if (_last < 0) {
            Error(span, DiagnosticCode.InvalidItem);
            return;
        }
        if (icon) {
            SourceSpan name = Span(opener + 2, opener + 6);
            Setting.Add(_document, span.Start, span.End, name, Trimmed(token.Start, token.End), _last, notRendered: false);
            return;
        }
        // v12's `cssClasses` split: HTML class-attribute blanks.
        for (int at = token.Start; at < token.End;) {
            int stop = at;
            while (stop < token.End && _text[stop] is not (' ' or '\t' or '\n' or '\f' or '\r'))
                stop++;
            if (stop > at)
                StyleStatements.ClassRef(_document, Span(at, stop), _last);
            at = stop + 1;
        }
    }
}
