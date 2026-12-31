namespace Diagramma.Mermaid.Diagrams.State;

internal ref partial struct StateSyntaxParser {
    /// <summary>Whether only blanks are before <paramref name="p"/> on its line.</summary>
    private readonly bool FirstOnLine(int p) {
        while (p > 0 && _text[p - 1] is ' ' or '\t')
            p--;
        return p == 0 || _text[p - 1] == '\n';
    }

    /// <summary>
    /// <c>mermaid id["Title"] {</c> … <c>}</c>: a state with the block's id. The body is never read as state syntax. Statements may
    /// follow the closing <c>}</c> on its line.
    /// </summary>
    private void Embedded(Token opener) {
        int brace = opener.End - 1, line = LineEnd(opener.Start);
        int body = line + 1, close = EmbeddedBlocks.ClosingLine(_text[.._n], body, anySpace: true);
        SourceSpan openerSpan = Span(opener.Start, opener.End);
        var bodySpan = SourceSpan.FromBounds(Span(line, body).End, close < 0 ? _source.Length : Span(close, close + 1).Start);

        int i = opener.Start + 7;
        while (_text[i] is ' ' or '\t')
            i++;
        int idStart = i;
        while (i < brace && _text[i] != '[' && _text[i] is not (' ' or '\t'))
            i++;
        SourceSpan id = Span(idStart, i), title = default;
        if (_text[i] == '[') {
            int k = i + 1;
            if (_text[k] == '"') {
                k++;
                while (k < brace && _text[k] != '"')
                    k++;
                k++;
            }
            while (k < brace && _text[k] != ']')
                k++;
            if (k < brace) {
                title = Trimmed(i + 1, k);
                ReadOnlySpan<char> text = _document.Text(title);
                if (text.Length >= 2 && text[0] == '"' && text[^1] == '"')
                    title = new(title.Start + 1, title.Length - 2);
                i = k + 1;
            }
        }
        while (i < brace && _text[i] is ' ' or '\t')
            i++;
        bool valid = !id.IsEmpty && i == brace;

        if (close < 0) {
            EmbeddedBlocks.Unclosed(_document, openerSpan, _document.Text(id));
            (_stopped, _p) = (true, _n);
            _token = new(Kind.End, _n, _n, _n);
            return;
        }
        int end = close;
        while (_text[end] != '}')
            end++;
        _p = end + 1;
        if (!valid)
            _document.Error(openerSpan, DiagnosticCode.InvalidEmbeddedDiagram);
        else
            Block(id, title, openerSpan, bodySpan, Span(opener.Start, end + 1));
        _previousEnd = Span(end, end + 1).End;
        _token = Next();
    }

    private readonly void Block(SourceSpan id, SourceSpan title, SourceSpan opener, SourceSpan body, SourceSpan block) {
        int state = Mention(id, target: false);
        ref StateNodeData data = ref StateData(state);
        if (data.Embedded > 0 || data.FirstLabel > 0 || _document.Row(state).Kind == SyntaxKind.StateComposite) {
            EmbeddedBlocks.Duplicate(_document, id, _document.Text(id), data.Embedded > 0 ? "no other block can have it"
                : "no composite state or state with a description can have it");
            return;
        }
        if (_document.Text(title).IsWhiteSpace())
            title = default;
        (data.Kind, data.HasLabel, data.Label) = (StateNodeKind.State, false, default);
        data.Embedded = EmbeddedBlocks.Add(_document, block, new EmbeddedDiagramData { Owner = state, Id = id, Title = title, Opener = opener, Body = body });
    }

    /// <summary><c>id@{ … }</c>, which takes only <c>view: collapsed</c>, on a block's id.</summary>
    private void Fold(SourceSpan id, Token fold) {
        SourceSpan span = Span(fold.Start, fold.End);
        ReadOnlySpan<char> data = _text[fold.Start..fold.End];
        Advance();
        if (data[^1] != '}')
            _document.Report(DiagnosticSeverity.Error, span, DiagnosticCode.InvalidStateData, "Unclosed `@{`: add `}` at the end of the line to close it.", default);
        else if (!EmbeddedBlocks.IsCollapsedView(data))
            _document.Error(span, DiagnosticCode.InvalidStateData);
        else
            _document.Table<StateFoldData>().Items.Add(new StateFoldData { Id = id });
    }

    private readonly void Folds() {
        SideTable<StateFoldData> folds = _document.Table<StateFoldData>();
        ref PooledBuffer<EmbeddedDiagramData> blocks = ref _document.Table<EmbeddedDiagramData>().Items;
        foreach (StateFoldData fold in folds.Items.Span) {
            int state = _document.FindId(_document.Text(fold.Id));
            if (state >= 0 && StateData(state).Embedded is var block and > 0) {
                blocks[block - 1].Folded = true;
            }
            else {
                _document.Report(DiagnosticSeverity.Error, fold.Id, DiagnosticCode.InvalidStateData,
                    $"`@{{ view: collapsed }}` folds a `mermaid` block, and `{_document.Text(fold.Id)}` is not one. Folding other states is not supported.", default);
            }
        }
    }
}
