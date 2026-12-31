namespace Diagramma.Mermaid.Diagrams.Agentflow;

/// <summary>
/// <c>@{ … }</c>: Mermaid joins blocks that stand back to back, writes a line break inside a string as <c>&lt;br/&gt;</c>, and reads one
/// line as <c>{ … }</c> and several as block YAML, once more without the commas that end its lines when that fails.
/// </summary>
internal ref partial struct AgentflowSyntaxParser {
    /// <summary>
    /// Reads the metadata at the current token onto <paramref name="row"/> or, where the id is an edge's, <paramref name="edge"/> (either -1).
    /// Bad YAML is reported, but is no end of the statement.
    /// </summary>
    private bool Data(int row, int edge, bool declaration) {
        ReadOnlySpan<char> text = _text.Chars;
        int open = _lex.Start, content = _lex.End, opener = open, close;
        bool inString = false, lines = false, built = false;
        _data.Clear();
        _dataFrom.Clear();
        Advance();
        while (true) {
            for (; _lex.Kind == AgentflowToken.Data; Advance()) {
                ReadOnlySpan<char> piece = text[_lex.Start.._lex.End];
                bool breaks = piece.IndexOfAny(s_breaks) >= 0;
                if (piece is "\"") {
                    inString = !inString;
                }
                else if (inString && breaks) {
                    if (!built)
                        Build(open, content, _lex.Start);
                    built = true;
                    AppendJoined(_lex.Start, _lex.End);
                    continue;
                }
                lines |= breaks;
                if (built)
                    Append(_lex.Start, _lex.End);
            }
            if (_lex.Kind != AgentflowToken.DataEnd) {
                _open = new() { Start = opener, End = opener + 2, Code = DiagnosticCode.UnbalancedBracket };
                return Fail(DiagnosticCode.InvalidAttributes);
            }
            close = _lex.Start;
            Advance();
            if (_lex.Kind != AgentflowToken.Data)
                break;
            if (!built)
                Build(open, content, close);
            built = true;
            opener = _lex.Start;
            Advance();
        }
        if (!built && !lines && text[content..close].Contains('#')) {
            // A comment on the only line would take the closing brace.
            Build(open, content, close);
            built = true;
        }
        SourceSpan whole = _text.Span(open, close + 1);
        if (built) {
            Append('\n', close);
            if (!lines)
                Append('}', close);
        }
        SideTable<AgentflowYamlPair> pairs = _document.Table<AgentflowYamlPair>();
        AgentflowYaml reader = built ? new(_data.Span, lines ? 2 : 0, _data.Count, pairs)
            : lines ? new(text, content, close, pairs) : new(text, open + 1, close + 1, pairs);
        try {
            bool read = reader.Read();
            // Mermaid 13 places a YAML error only on data it reads in place, which a `#` rules out (shared flow-parser-base.ts
            // `inPlace`); elsewhere it reports the whole `@{ … }`.
            SourceSpan error = built || text[content..close].Contains('#') ? whole : _text.Span(reader.ErrorAt, Math.Min(reader.ErrorAt + 1, close + 1));
            if (!read && lines) {
                if (!built) {
                    Build(open, content, close);
                    Append('\n', close);
                }
                if (DropCommas()) {
                    reader.Dispose();
                    reader = new(_data.Span, 2, _data.Count, pairs);
                    read = built = reader.Read();
                }
            }
            if (read)
                Properties(ref reader, built, whole, row, edge, declaration);
            else
                _document.Error(error, DiagnosticCode.InvalidAttributes);
        }
        finally {
            reader.Dispose();
        }
        return true;
    }

    // ----- the text that is read -----

    private void Append(char c, int from) {
        _data.Add(c);
        _dataFrom.Add(from);
    }

    private void Append(int start, int end) {
        for (int at = start; at < end; at++)
            Append(_text.Chars[at], at);
    }

    private void Build(int open, int start, int end) {
        Append('{', open);
        Append('\n', open);
        Append(start, end);
    }

    /// <summary>Text inside a string: a line break and the white space behind it are a <c>&lt;br/&gt;</c>.</summary>
    private void AppendJoined(int start, int end) {
        for (int at = start; at < end;) {
            if (_text.Chars[at] is not ('\r' or '\n')) {
                Append(_text.Chars[at], at);
                at++;
                continue;
            }
            foreach (char c in "<br/")
                Append(c, at);
            while (at < end && IsBlank(at))
                at++;
            Append('>', at - 1);
        }
    }

    /// <summary>
    /// Drops the comma that ends a line (or stands before its comment) outside quotes, flow collections and block scalars; false when
    /// there is none. Mermaid's <c>stripLineTrailingCommas</c>.
    /// </summary>
    private bool DropCommas() {
        bool twice = false, once = false;
        int depth = 0, scalar = -1, kept = 2;
        for (int line = 2; line < _data.Count;) {
            ReadOnlySpan<char> data = _data.Span;
            int end = data[line..].IndexOfAny(s_breaks) is var next and >= 0 ? line + next : data.Length;
            int first = line, comma = -1;
            while (first < end && JavaScriptWhitespace.IsSpace(data[first]))
                first++;
            if (scalar >= 0 && first < end && first - line <= scalar)
                scalar = -1;
            if (scalar < 0) {
                int code = end;
                for (int at = line; at < end; at++) {
                    char c = data[at];
                    if (twice) {
                        if (c == '\\')
                            at++;
                        else
                            twice = c != '"';
                    }
                    else if (once) {
                        once = c != '\'';
                    }
                    else if (c == '#' && (at == line || data[at - 1] is ' ' or '\t') && !AgentflowYaml.IsReference(data, at)) {
                        code = at;
                        break;
                    }
                    else {
                        twice = c == '"';
                        once = c == '\'';
                        depth = c is '[' or '{' ? depth + 1 : c is ']' or '}' ? Math.Max(0, depth - 1) : depth;
                    }
                }
                if (!twice && !once && depth == 0) {
                    if (OpensScalar(data[line..code])) {
                        scalar = first - line;
                    }
                    else {
                        int at = code;
                        while (at > line && data[at - 1] is ' ' or '\t')
                            at--;
                        comma = at > line && data[at - 1] == ',' ? at - 1 : -1;
                    }
                }
            }
            int stop = Math.Min(end + 1, data.Length);
            for (int at = line; at < stop; at++) {
                if (at == comma)
                    continue;
                (_data[kept], _dataFrom[kept]) = (_data[at], _dataFrom[at]);
                kept++;
            }
            line = stop;
        }
        if (kept == _data.Count)
            return false;
        while (_data.Count > kept) {
            _data.RemoveLast();
            _dataFrom.RemoveLast();
        }
        return true;

        // `key: |` or `key: >` with its indicators.
        static bool OpensScalar(ReadOnlySpan<char> code) {
            code = JavaScriptWhitespace.TrimEnd(code);
            while (code is [.., (>= '0' and <= '9') or '+' or '-'])
                code = code[..^1];
            return code is [.., '>' or '|'] && JavaScriptWhitespace.TrimEnd(code[..^1]) is [.., ':'];
        }
    }

    // ----- what it says -----

    private readonly SourceSpan DataSpan(int start, int end, bool built) =>
        !built ? _text.Span(start, end) : end <= start ? new(_text.Source(_dataFrom[Math.Min(start, _dataFrom.Count - 1)]), 0) : _text.Span(_dataFrom[start], _dataFrom[end - 1] + 1);

    private readonly void Properties(ref AgentflowYaml reader, bool built, SourceSpan whole, int row, int edge, bool declaration) {
        // A flow or connector takes the metadata even where an edge has the same id; a node does not.
        int owner = row >= 0 && (edge < 0 || KindOf(row) == SyntaxKind.FlowchartSubgraph || NodeData(row).AgentflowConnector) ? row : edge;
        if (owner < 0)
            return;
        if (!declaration && KindOf(owner) == SyntaxKind.FlowchartSubgraph && NodeData(owner).CloseOrder == 0) {
            // A flow is there only from its `end` on.
            AgentflowSemantics.Warn(_document, DiagnosticCode.AgentflowMetadataDropped, whole);
            // Until then the metadata is that of a node with its id, or of the connector before it, which has no shape to check.
            if (NodeData(owner).AgentflowConnector)
                return;
            foreach (ref readonly AgentflowYamlPair pair in _document.Table<AgentflowYamlPair>().Items.Span) {
                if (pair.Value.Truthy && reader.Text(pair.Key) is "shape" && DataShape(reader.Text(pair.Value), pair.Value.Kind) is null)
                    _document.Error(whole, DiagnosticCode.UnknownShape);
            }
            return;
        }
        ReadOnlySpan<char> data = built ? _data.Span : _text.Chars;
        ref PooledBuffer<AgentflowYamlPair> pairs = ref _document.Table<AgentflowYamlPair>().Items;
        int label = -1, type = -1;
        for (int index = 0; index < pairs.Count; index++) {
            ref readonly AgentflowYamlPair pair = ref pairs[index];
            SourceSpan key = DataSpan(pair.Key.Start, pair.Key.End, built), value = DataSpan(pair.Value.Start, pair.Value.End, built);
            if (pair.Unsafe) {
                _document.Report(DiagnosticSeverity.Warning, key, DiagnosticCode.InvalidAttributes);
                continue;
            }
            ReadOnlySpan<char> name = reader.Text(pair.Key), written = data[pair.Value.Start..pair.Value.End];
            int payload = _document.Table<FlowchartPairData>().Items.Add(new FlowchartPairData {
                Key = key,
                Value = value,
                QuotedValue = pair.Value.Quoted,
                DecodedKey = name.SequenceEqual(Written(key)) ? null : name.ToString(),
                ProjectedValue = written.SequenceEqual(Written(value)) ? null : written.ToString(),
            });
            _document.AddRow(SyntaxKind.FlowchartNodeProperty, SourceSpan.FromBounds(key.Start, Math.Max(key.End, DataSpan(pair.Key.Start, pair.End, built).End)), owner, payload);
            if (owner != row)
                continue;
            ref FlowchartNodeData node = ref NodeData(row);
            if (name is "view") {
                if (KindOf(row) != SyntaxKind.None)
                    node.AgentflowCollapsed = pair.Value.Kind == AgentflowYamlKind.Text && reader.Text(pair.Value) is "collapsed";
            }
            else if (KindOf(row) != SyntaxKind.FlowchartNode || node.AgentflowConnector) {
                continue;
            }
            else if (name is "shape") {
                if (!pair.Value.Truthy)
                    continue;
                ReadOnlySpan<char> shape = reader.Text(pair.Value);
                if (DataShape(shape, pair.Value.Kind) is not { } drawn) {
                    // Mermaid marks the whole `@{ … }`, not the value.
                    _document.Error(whole, DiagnosticCode.UnknownShape);
                    continue;
                }
                (node.Shape, node.AgentflowShapeName, node.AgentflowShapeSpan) = (drawn, shape.ToString(), whole);
                node.AgentflowRefdoc = shape is "refdoc" or "lin-doc" or "lined-document";
            }
            else if (name is "label") {
                label = pair.Value.Truthy ? index : -1;
            }
            else if (name is "labelType") {
                type = index;
            }
            else if (name is "x" or "y") {
                // Mermaid puts the node there; the layout here places every node itself.
                _document.Report(DiagnosticSeverity.Warning, key, DiagnosticCode.NotRendered);
            }
        }
        if (label < 0)
            return;
        DataLabel(ref NodeData(row), ref reader, pairs[label].Value, DataSpan(pairs[label].Value.Start, pairs[label].Value.End, built), whole);
        if (type < 0)
            return;
        ReadOnlySpan<char> typed = pairs[type].Value.Kind == AgentflowYamlKind.Text ? reader.Text(pairs[type].Value) : [];
        NodeData(row).AgentflowLabelType = typed switch {
            "text" => FlowchartLabelType.Text,
            "string" => FlowchartLabelType.String,
            _ => FlowchartLabelType.Markdown,
        };
        if (typed is not ("text" or "string" or "markdown")) {
            AgentflowSemantics.Warn(_document, DiagnosticCode.AgentflowNodeDataCoerced, whole,
                "Unsupported Agentflow labelType is read as markdown; use text, string or markdown.");
        }
        // Backticks mark markdown only where no type is written.
        if (NodeData(row).AgentflowBlockLabel is not null)
            NodeData(row).AgentflowBlockLabel = reader.Text(pairs[label].Value).ToString();
    }

    /// <summary>The shape a value names, in lower case and without <c>_</c>, or null.</summary>
    private static FlowchartNodeShape? DataShape(ReadOnlySpan<char> name, AgentflowYamlKind kind) =>
        kind != AgentflowYamlKind.Text || name.ContainsAny(s_upperOrUnderscore) ? null
            : AgentflowParser.Shape(name) ?? FlowchartSyntaxParser.Shape(name) ?? (AgentflowShapes.IsUndrawn(name) ? FlowchartNodeShape.Rounded : null);

    /// <summary>A label from metadata is plain text, or markdown when all of it stands between backticks.</summary>
    private readonly void DataLabel(ref FlowchartNodeData node, ref AgentflowYaml reader, in AgentflowYamlValue value, SourceSpan span, SourceSpan whole) {
        bool text = value.Kind == AgentflowYamlKind.Text;
        ReadOnlySpan<char> label = value.Kind is AgentflowYamlKind.Text or AgentflowYamlKind.List ? reader.Text(value) : [];
        ReadOnlySpan<char> trimmed = JavaScriptWhitespace.TrimEnd(JavaScriptWhitespace.TrimStart(label));
        node.Label = span;
        node.AgentflowBlockLabel = node.AgentflowScalarLabel = null;
        node.AgentflowLabelType = FlowchartLabelType.Text;
        node.LabelForm = FlowchartLabelFlags.Present;
        if (value.Quoted)
            node.LabelForm |= FlowchartLabelFlags.Quoted | (At(span, '\'') ? FlowchartLabelFlags.SingleQuoted : FlowchartLabelFlags.AgentflowDoubleQuoted);
        if (!text) {
            if (value.Kind == AgentflowYamlKind.Number) {
                Span<char> number = stackalloc char[64];
                node.AgentflowScalarLabel = number[..AgentflowYaml.WriteNumber(value.Number, number, script: false)].ToString();
            }
            else {
                node.AgentflowScalarLabel = value.Kind switch {
                    AgentflowYamlKind.True => "true",
                    AgentflowYamlKind.List => label.ToString(),
                    _ => "[object Object]",
                };
            }
            AgentflowSemantics.Warn(_document, DiagnosticCode.AgentflowNodeDataCoerced, whole);
        }
        else if (trimmed is ['`', .. var inner, '`'] && !inner.Contains('`')) {
            (node.AgentflowBlockLabel, node.AgentflowLabelType) = (inner.ToString(), FlowchartLabelType.Markdown);
        }
        else if (value.Decoded || !label.SequenceEqual(Written(span))) {
            node.AgentflowBlockLabel = label.ToString();
        }
    }

    /// <summary>Whether <paramref name="quote"/> stands before a value.</summary>
    private readonly bool At(SourceSpan value, char quote) => value.Start > 0 && _document.SourceText[value.Start - 1] == quote;
}
