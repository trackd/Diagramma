namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Strict UTF-16 recursive descent. Ordered rows and decoded-key hashes live in pooled document tables.</summary>
internal ref struct JsonSyntaxParser {
    internal const int MaxDepth = ConfigurationNumbers.JsonMaxDepth;
    private readonly MermaidDocument _document;
    private readonly ReadOnlySpan<char> _source;
    private readonly SideTable<JsonMemberData> _members;
    private readonly SideTable<JsonKeyBucket> _buckets;
    private int _at, _diagram;
    private bool _failed;

    private JsonSyntaxParser(MermaidDocument document) {
        _document = document;
        _source = document.SourceText;
        _members = document.Table<JsonMemberData>();
        _buckets = document.Table<JsonKeyBucket>();
        _at = document.BodyStart;
        _diagram = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new JsonSyntaxParser(document);
        parser.Run();
    }

    internal static bool Statement(MermaidDocument document, int diagram, int start, int end) {
        var parser = new JsonSyntaxParser(document) { _diagram = diagram, _at = start };
        return parser.Statement(end);
    }

    private bool Error(int at, int length = 1) {
        if (!_failed)
            _document.Error(new(at, Math.Min(length, _source.Length - at)), DiagnosticCode.InvalidJson);
        _failed = true;
        return false;
    }

    private void Space() {
        while (_at < _source.Length && _source[_at] is ' ' or '\t' or '\r' or '\n')
            _at++;
    }

    private void Run() {
        int end = LineEnd(_at);
        // Mermaid 13 (diagram-json parser/parser.ts header) wants the keyword alone on its line and fails at what follows it.
        int keyword = JsonParser.Keyword(_source[_at..end], "json");
        if (keyword == 0) {
            Error(_at, end - _at);
            return;
        }
        if (JsonParser.Trailing(_source[_at..end], keyword) is var trailing and >= 0) {
            Error(_at + trailing, end - _at - trailing);
            return;
        }
        _diagram = _document.AddRow(SyntaxKind.JsonDiagram, new(_at, _source.Length - _at), 0,
            _document.Table<JsonDiagramData>().Items.Add(new() { Root = -1, Direction = DiagramDirection.LeftToRight }));
        _at = Math.Min(end + 1, _source.Length);
        bool root = false;
        while (!_failed) {
            Space();
            if (_at == _source.Length) {
                if (!root)
                    Error(_at, 0);
                return;
            }
            end = LineEnd(_at);
            int next = Math.Min(end + 1, _source.Length);
            if (Preamble.TryStatement(_document, _at, ref next) || _source[_at..end].StartsWith("%%")) {
                _at = Math.Min(next, _source.Length);
                continue;
            }
            if (Statement(end)) {
                _at = next;
                continue;
            }
            if (root) {
                Error(_at);
                return;
            }
            if (!Value(_diagram, 0, out int value))
                return;
            _document.Table<JsonDiagramData>().Items[_document.Row(_diagram).Payload].Root = value;
            root = true;
            while (_at < _source.Length && _source[_at] is ' ' or '\t')
                _at++;
            if (_at < _source.Length && _source[_at] is not ('\r' or '\n')) {
                if (_source[_at..].StartsWith("%%")) {
                    _at = LineEnd(_at);
                }
                else {
                    Error(_at);
                    return;
                }
            }
        }
    }

    private readonly int LineEnd(int at) {
        int newline = _source[at..].IndexOfAny('\r', '\n');
        return newline < 0 ? _source.Length : at + newline;
    }

    private bool Statement(int end) {
        ReadOnlySpan<char> line = SyntaxReader.WithoutComment(_source[_at..end]).TrimEnd();
        int space = line.IndexOfAny(' ', '\t');
        ReadOnlySpan<char> keyword = space < 0 ? line : line[..space];
        JsonStatementKind kind;
        switch (keyword) {
            case "direction":
                kind = JsonStatementKind.Direction;
                break;
            case "classDef":
                kind = JsonStatementKind.ClassDefinition;
                break;
            case "class":
                kind = JsonStatementKind.ClassAssignment;
                break;
            case "style":
                kind = JsonStatementKind.Style;
                break;
            default:
                if (line.IsEmpty || !(char.IsAsciiLetter(line[0]) || line[0] is '_' or '$' or '[') || JsonPath.ViewMarker(line) < 0)
                    return false;
                kind = JsonStatementKind.View;
                break;
        }
        int argument = kind == JsonStatementKind.View ? _at : _at + (space < 0 ? line.Length : space + 1);
        SourceSpan args = SourceLines.Trim(_source, argument, _at + line.Length);
        int payload = _document.Table<JsonStatementData>().Items.Add(new() { Kind = kind, Arguments = args });
        int row = _document.AddRow(SyntaxKind.JsonStatement, new(_at, line.Length), _diagram, payload);
        if (kind == JsonStatementKind.View) {
            ReadOnlySpan<char> text = _document.Text(args);
            int marker = JsonPath.ViewMarker(text);
            ReadOnlySpan<char> path = text[..marker].TrimEnd();
            ReadOnlySpan<char> view = text[(marker + 2)..].Trim();
            if (!JsonPath.Valid(path) || view.IsEmpty || view[^1] != '}') {
                Error(args.Start, args.Length);
            }
            else {
                view = view[..^1].Trim();
                int colon = view.IndexOf(':');
                if (colon < 0 || !view[..colon].Trim().SequenceEqual("view") || view[(colon + 1)..].Trim() is not ("collapsed" or "expanded")) {
                    Error(args.Start, args.Length);
                }
                else {
                    ref JsonStatementData data = ref _document.Table<JsonStatementData>().Items[payload];
                    data.Path = new(args.Start, path.Length);
                    data.Collapsed = view[(colon + 1)..].Trim().SequenceEqual("collapsed");
                }
            }
        }
        else if (kind == JsonStatementKind.Direction) {
            DiagramDirection? direction = _document.Text(args) switch {
                "TB" or "TD" => DiagramDirection.TopToBottom,
                "BT" => DiagramDirection.BottomToTop,
                "LR" => DiagramDirection.LeftToRight,
                "RL" => DiagramDirection.RightToLeft,
                _ => null,
            };
            if (direction is null)
                Error(args.Start, args.Length);
            else
                _document.Table<JsonDiagramData>().Items[_document.Row(_diagram).Payload].Direction = direction.Value;
        }
        else {
            if (!JsonStyleSyntax.Parse(_document.Text(args), kind, out int separator)) {
                Error(args.Start, args.Length);
            }
            else {
                ref JsonStatementData data = ref _document.Table<JsonStatementData>().Items[payload];
                data.Path = new(args.Start, separator);
                data.Body = SourceLines.Trim(_source, args.Start + separator, args.End);
                if (kind != JsonStatementKind.ClassAssignment)
                    StyleStatements.Declarations(_document, data.Body.Start, data.Body.End, row, css: false);
            }
        }
        return true;
    }

    private bool Value(int parent, int depth, out int row) {
        row = -1;
        Space();
        int start = _at;
        if (_at == _source.Length)
            return Error(_at, 0);
        char c = _source[_at];
        JsonDatumKind kind;
        bool boolean = false;
        if (c is '{' or '[') {
            // On a thread with little stack that ends before the limit does.
            if (depth >= MaxDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
                return Error(_at);
            kind = c == '{' ? JsonDatumKind.Object : JsonDatumKind.Array;
        }
        else if (c == '"') {
            kind = JsonDatumKind.String;
            if (!Quoted(out _))
                return false;
        }
        else if (c == '-' || char.IsAsciiDigit(c)) {
            kind = JsonDatumKind.Number;
            if (!Number())
                return false;
        }
        else if (_source[_at..].StartsWith("true")) {
            kind = JsonDatumKind.Boolean;
            boolean = true;
            _at += 4;
        }
        else if (_source[_at..].StartsWith("false")) {
            kind = JsonDatumKind.Boolean;
            _at += 5;
        }
        else if (_source[_at..].StartsWith("null")) {
            kind = JsonDatumKind.Null;
            _at += 4;
        }
        else {
            return Error(_at);
        }

        int payload = _document.Table<JsonDatumData>().Items.Add(new() { Kind = kind, Boolean = boolean });
        row = _document.AddRow(SyntaxKind.JsonDatum, new(start, _at - start), parent, payload);
        if (kind is not (JsonDatumKind.Object or JsonDatumKind.Array))
            return true;
        _at++;
        Space();
        char close = c == '{' ? '}' : ']';
        if (_at < _source.Length && _source[_at] == close) {
            _at++;
            _document.Row(row).Span = new(start, _at - start);
            return true;
        }
        while (!_failed) {
            if (kind == JsonDatumKind.Object) {
                int memberStart = _at;
                if (!Quoted(out SourceSpan key))
                    return false;
                Space();
                if (_at == _source.Length || _source[_at] != ':')
                    return Error(_at);
                _at++;
                EnsureBuckets();
                uint hash = JsonText.Hash(_document.Text(key)) ^ unchecked((uint)row * 2654435761);
                int bucket = (int)(hash % (uint)_buckets.Items.Count);
                for (int previous = _buckets.Items[bucket].Head; previous >= 0; previous = _members.Items[previous].NextKey) {
                    ref JsonMemberData found = ref _members.Items[previous];
                    if (found.Owner == row && found.Hash == hash && JsonText.Equal(_document.Text(found.Key), _document.Text(key))) {
                        _document.Report(DiagnosticSeverity.Warning, key, DiagnosticCode.DuplicateDataKey);
                        break;
                    }
                }
                int slot = _members.Items.Add(new() { Key = key, Owner = row, Hash = hash, NextKey = _buckets.Items[bucket].Head });
                _buckets.Items[bucket].Head = slot;
                int member = _document.AddRow(SyntaxKind.JsonMember, key, row, slot);
                if (!Value(member, depth + 1, out _))
                    return false;
                _document.Row(member).Span = new(memberStart, _at - memberStart);
            }
            else if (!Value(row, depth + 1, out _)) {
                return false;
            }

            Space();
            if (_at < _source.Length && _source[_at] == close) {
                _at++;
                _document.Row(row).Span = new(start, _at - start);
                return true;
            }
            if (_at == _source.Length || _source[_at] != ',')
                return Error(_at);
            _at++;
            Space();
        }
        return false;
    }

    private void EnsureBuckets() {
        int count = _buckets.Items.Count;
        if (count > 0 && _members.Items.Count < count * 2)
            return;
        count = count == 0 ? 64 : count * 2;
        _buckets.Items.Clear();
        for (int i = 0; i < count; i++)
            _buckets.Items.Add(new() { Head = -1 });
        for (int i = 0; i < _members.Items.Count; i++) {
            ref JsonMemberData member = ref _members.Items[i];
            int bucket = (int)(member.Hash % (uint)count);
            member.NextKey = _buckets.Items[bucket].Head;
            _buckets.Items[bucket].Head = i;
        }
    }

    private bool Quoted(out SourceSpan span) {
        int start = _at;
        span = default;
        if (_at == _source.Length || _source[_at++] != '"')
            return Error(Math.Min(start, _source.Length));
        while (_at < _source.Length) {
            char c = _source[_at++];
            if (c == '"') {
                span = new(start, _at - start);
                return true;
            }
            if (c < 0x20)
                return Error(_at - 1);
            if (c != '\\')
                continue;
            if (_at == _source.Length)
                return Error(_at, 0);
            char escape = _source[_at++];
            if (escape == 'u') {
                for (int i = 0; i < 4; i++) {
                    if (_at == _source.Length || JsonText.Hex(_source[_at]) < 0)
                        return Error(_at);
                    _at++;
                }
            }
            else if (escape is not ('"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't')) {
                return Error(_at - 1);
            }
        }
        return Error(start, _source.Length - start);
    }

    private bool Number() {
        if (_source[_at] == '-')
            _at++;
        if (_at == _source.Length)
            return Error(_at, 0);
        if (_source[_at] == '0') {
            _at++;
        }
        else {
            if (_source[_at] is not (>= '1' and <= '9'))
                return Error(_at);
            while (_at < _source.Length && char.IsAsciiDigit(_source[_at]))
                _at++;
        }
        if (_at < _source.Length && _source[_at] == '.') {
            _at++;
            if (_at == _source.Length || !char.IsAsciiDigit(_source[_at]))
                return Error(_at);
            while (_at < _source.Length && char.IsAsciiDigit(_source[_at]))
                _at++;
        }
        if (_at < _source.Length && _source[_at] is 'e' or 'E') {
            _at++;
            if (_at < _source.Length && _source[_at] is '+' or '-')
                _at++;
            if (_at == _source.Length || !char.IsAsciiDigit(_source[_at]))
                return Error(_at);
            while (_at < _source.Length && char.IsAsciiDigit(_source[_at]))
                _at++;
        }
        return true;
    }
}
