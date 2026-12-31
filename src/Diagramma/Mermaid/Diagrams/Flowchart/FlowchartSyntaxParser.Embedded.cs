namespace Diagramma.Mermaid.Diagrams.Flowchart;

internal ref partial struct FlowchartSyntaxParser {
    /// <summary>
    /// The block <c>mermaid id["Title"] {</c> … <c>}</c> whose opener starts at <paramref name="start"/>, where a statement does.
    /// False when the line is no opener; else <paramref name="next"/> is where the next statement starts, also after an error.
    /// </summary>
    private bool Embedded(int start, ref int next) {
        int lineEnd = EmbeddedBlocks.LineEnd(_source, start);
        int brace = EmbeddedBlocks.Opener(_source[start..lineEnd]);
        if (brace < 0)
            return false;
        brace += start;
        Directives(start);
        int id = start + 7;
        while (_source[id] is ' ' or '\t')
            id++;
        int idLength = IdentifierLength(id, brace);
        SourceSpan opener = SourceSpan.FromBounds(start, brace + 1), name = new(id, idLength);
        int body = EmbeddedBlocks.NextLine(_source, start), close = EmbeddedBlocks.ClosingLine(_source, body, anySpace: false);
        if (close < 0) {
            EmbeddedBlocks.Unclosed(_document, opener, _document.Text(name));
            next = _source.Length + 1;
            _directives = -1;
            return true;
        }
        int end = close;
        while (_source[end] != '}')
            end++;
        end++;
        // The directives in the body are the inner diagram's.
        if (_directives >= 0)
            _directives = Math.Max(_directives, close);
        Block(opener, name, brace, SourceSpan.FromBounds(body, close), end);

        // Mermaid ends the statement here: a class or a link cannot follow the brace.
        int rest = end;
        while (rest < _source.Length && _source[rest] is ' ' or '\t')
            rest++;
        next = rest;
        while (next < _source.Length && _source[next] is not (';' or '\r' or '\n'))
            next++;
        if (next > rest) {
            _document.Report(DiagnosticSeverity.Error, SourceSpan.FromBounds(rest, next), DiagnosticCode.UnexpectedToken,
                "Unexpected text after the '}' that closes an embedded diagram; write it on a line of its own.", default);
        }

        next++;
        return true;
    }

    private void Block(SourceSpan opener, SourceSpan id, int brace, SourceSpan body, int end) {
        int title = id.End, titleEnd = brace;
        while (titleEnd > title && _source[titleEnd - 1] is ' ' or '\t')
            titleEnd--;
        bool titled = title < titleEnd;
        SourceSpan label = default;
        FlowchartLabelFlags flags = FlowchartLabelFlags.None;
        if (titled) {
            bool bracketed = _source[title] == '[' && _source[titleEnd - 1] == ']' && titleEnd - title > 2;
            if (bracketed)
                Label(title + 1, titleEnd - 1, out label, out flags);
            if (!bracketed || id.IsEmpty || (label.IsEmpty && (flags & FlowchartLabelFlags.Quoted) == 0) || (titleEnd - title == 4 && label.IsEmpty)
                || ((flags & FlowchartLabelFlags.Quoted) == 0 && _source[(title + 1)..(titleEnd - 1)].IndexOfAny(ShapeCharacters) >= 0)
                || !ValidLabel(title + 1, titleEnd - 1, flags, brackets: false)) {
                Malformed(opener);
                return;
            }
        }
        else if (id.IsEmpty) {
            Malformed(opener);
            return;
        }

        int position = id.Start;
        if (!ReadNode(ref position, id.End, out int node, out _))
            return;
        ref FlowchartNodeData data = ref NodeData(node);
        if (_document.Row(node).Kind == SyntaxKind.FlowchartSubgraph || data.Embedded > 0 || data.Bracketed) {
            EmbeddedBlocks.Duplicate(_document, id, _document.Text(id), data.Embedded > 0 ? "no other block can have it"
                : data.Bracketed ? "no node can have it with a shape or label of its own" : "no subgraph can have it");
            return;
        }
        bool blank = _document.Text(label).IsWhiteSpace();
        data.Embedded = EmbeddedBlocks.Add(_document, SourceSpan.FromBounds(opener.Start, end), new EmbeddedDiagramData {
            Owner = node,
            Id = id,
            Title = blank ? default : FlowchartLabels.Inner(_document, label, flags, out _),
            Opener = opener,
            Body = body,
        });
        if (titled && !blank)
            (data.Label, data.LabelForm, data.AgentflowBlockLabel) = (label, flags, null);
    }

    private readonly void Malformed(SourceSpan opener) => _document.Error(opener, DiagnosticCode.InvalidEmbeddedDiagram);

    /// <summary><c>id@{ view: collapsed }</c> may come before or after its block.</summary>
    private readonly void Fold() {
        ref PooledBuffer<EmbeddedDiagramData> blocks = ref _document.Table<EmbeddedDiagramData>().Items;
        for (int i = 0; i < blocks.Count; i++)
            blocks[i].Folded = NodeData(blocks[i].Owner).AgentflowCollapsed;
    }
}
