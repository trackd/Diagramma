namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Bounded, source-backed YAML block and flow collections. Unsupported constructs fail explicitly.</summary>
internal ref struct YamlSyntaxParser {
    private readonly MermaidDocument _document;
    private readonly ReadOnlySpan<char> _source;
    private readonly SideTable<JsonMemberData> _members;
    private readonly SideTable<JsonKeyBucket> _buckets;
    private int _at, _diagram;
    private bool _failed;
    private SourceSpan _anchor;
    private int _inlineIndent;
    private readonly record struct Line(int Start, int End, int Next, int Indent);

    private YamlSyntaxParser(MermaidDocument document) {
        _document = document;
        _source = document.SourceText;
        _members = document.Table<JsonMemberData>();
        _buckets = document.Table<JsonKeyBucket>();
        _at = document.BodyStart;
        _diagram = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new YamlSyntaxParser(document);
        parser.Run();
    }

    private bool Error(int at, DiagnosticCode code = DiagnosticCode.InvalidYaml) {
        if (!_failed)
            _document.Error(new(at, at < _source.Length ? 1 : 0), code);
        _failed = true;
        return false;
    }

    private Line Peek() {
        while (_at < _source.Length) {
            int begin = _at, end = begin;
            while (end < _source.Length && _source[end] is not ('\r' or '\n'))
                end++;
            int next = end;
            if (next < _source.Length && _source[next++] == '\r' && next < _source.Length && _source[next] == '\n')
                next++;
            int start = begin;
            while (start < end && _source[start] == ' ')
                start++;
            if (start < end && _source[start] == '\t')
                Error(start);
            int contentEnd = Comment(start, end);
            while (contentEnd > start && _source[contentEnd - 1] is ' ' or '\t')
                contentEnd--;
            if (start == contentEnd) {
                _at = next;
                continue;
            }
            return new(start, contentEnd, next, start - begin);
        }
        return new(_at, _at, _at, 0);
    }

    private readonly int Comment(int start, int end) {
        char quote = '\0';
        bool tokenStart = true;
        int flow = 0;
        for (int i = start; i < end; i++) {
            char unit = _source[i];
            if (quote == '"' && unit == '\\') {
                i++;
            }
            else if (quote != '\0' && unit == quote) {
                if (quote == '\'' && i + 1 < end && _source[i + 1] == '\'')
                    i++;
                else
                    quote = '\0';
            }
            else if (quote == '\0' && unit == '#' && (i == start || White(_source[i - 1]))) {
                return i;
            }
            else if (quote == '\0') {
                if (tokenStart && unit == '&') {
                    while (i + 1 < end && !White(_source[i + 1]))
                        i++;
                }
                else if (tokenStart && unit is '\'' or '"') {
                    quote = unit;
                    tokenStart = false;
                }
                else if (tokenStart && unit is '[' or '{') {
                    flow++;
                    tokenStart = true;
                }
                else if (flow > 0 && unit is ']' or '}') {
                    flow--;
                    tokenStart = false;
                }
                else if ((flow > 0 && unit is ',' or ':') || (unit == ':' && i + 1 < end && White(_source[i + 1])) ||
                    (unit == '-' && i == start && i + 1 < end && White(_source[i + 1]))) {
                    tokenStart = true;
                }
                else if (!White(unit)) {
                    tokenStart = false;
                }
            }
        }
        return end;
    }

    private void Run() {
        Line header = Peek();
        // Mermaid 13 (diagram-json parser/yaml.ts headerError) wants `yaml` or `yaml-beta` as the whole first word, then
        // fails at whatever else is on its line.
        ReadOnlySpan<char> first = SyntaxReader.WithoutComment(_source[header.Start..header.End]);
        int keyword = JsonParser.Keyword(first, "yaml");
        if (keyword == 0 || (keyword < first.Length && first[keyword] is not (' ' or '\t'))) {
            Error(header.Start);
            return;
        }
        if (JsonParser.Trailing(first, keyword) is var trailing and >= 0) {
            Error(header.Start + trailing);
            return;
        }
        _diagram = _document.AddRow(SyntaxKind.JsonDiagram, new(header.Start, _source.Length - header.Start), 0,
            _document.Table<JsonDiagramData>().Items.Add(new() { Root = -1, Direction = DiagramDirection.LeftToRight }));
        _at = header.Next;
        bool root = false, marker = false, ended = false;
        while (!_failed) {
            Line line = Peek();
            if (line.Start == _source.Length) {
                if (!root)
                    Error(line.Start);
                return;
            }
            ReadOnlySpan<char> text = _source[line.Start..line.End];
            int next = line.Next;
            if (text.StartsWith("%%")) {
                if (text.StartsWith("%%{"))
                    _ = Preamble.TryStatement(_document, line.Start, ref next);
                _at = Math.Min(next, _source.Length);
                _failed |= _document.HasErrors;
                continue;
            }
            if (!root && !marker && !ended && (Preamble.TryStatement(_document, line.Start, ref next) ||
                JsonSyntaxParser.Statement(_document, _diagram, line.Start, line.End))) {
                _at = Math.Min(next, _source.Length);
                if (_document.HasErrors)
                    _failed = true;
                continue;
            }
            if (text is "---" or "...") {
                if (text is "---" ? root || marker || ended : !root || ended) {
                    Error(line.Start);
                    return;
                }
                marker = true;
                ended = text is "...";
                _at = line.Next;
                continue;
            }
            if (text.Length > 3 && text[..3] is "---" or "..." && text[3] is ' ' or '\t') {
                Error(line.Start);
                return;
            }
            if (root || ended) {
                Error(line.Start);
                return;
            }
            int value = Block(_diagram, line.Indent, 0);
            if (_failed)
                return;
            _document.Table<JsonDiagramData>().Items[_document.Row(_diagram).Payload].Root = value;
            root = true;
        }
    }

    private int Add(int parent, int start, int end, JsonDatumKind kind, DataEncoding encoding = DataEncoding.Json, bool boolean = false) {
        int extension = 0;
        SourceSpan anchor = _anchor;
        if (_anchor.Length > 0) {
            extension = _document.Table<YamlValueData>().Items.Add(new() { Name = _anchor, Target = -1 }) + 1;
            _anchor = default;
        }
        int row = _document.AddRow(SyntaxKind.JsonDatum, new(start, end - start), parent,
            _document.Table<JsonDatumData>().Items.Add(new() { Kind = kind, Encoding = encoding, Boolean = boolean, Extension = extension }));
        if (anchor.Length > 0)
            Bind(anchor, row);
        return row;
    }

    private void Bind(SourceSpan name, int row) {
        SideTable<YamlAnchorData> anchors = _document.Table<YamlAnchorData>();
        SideTable<YamlAnchorBucket> buckets = _document.Table<YamlAnchorBucket>();
        if (buckets.Items.Count == 0 || anchors.Items.Count >= buckets.Items.Count * 2) {
            int count = buckets.Items.Count == 0 ? 32 : buckets.Items.Count * 2;
            buckets.Items.Clear();
            for (int i = 0; i < count; i++)
                buckets.Items.Add(new() { Head = -1 });
            for (int i = 0; i < anchors.Items.Count; i++) {
                int slot = (int)(anchors.Items[i].Hash % (uint)count);
                anchors.Items[i].Next = buckets.Items[slot].Head;
                buckets.Items[slot].Head = i;
            }
        }
        uint hash = DataText.Hash(_document.Text(name), DataEncoding.Plain);
        int bucket = (int)(hash % (uint)buckets.Items.Count);
        int entry = anchors.Items.Add(new() { Name = name, Hash = hash, Target = row, Next = buckets.Items[bucket].Head });
        buckets.Items[bucket].Head = entry;
    }

    private readonly int Lookup(SourceSpan name) {
        SideTable<YamlAnchorData> anchors = _document.Table<YamlAnchorData>();
        SideTable<YamlAnchorBucket> buckets = _document.Table<YamlAnchorBucket>();
        if (buckets.Items.Count == 0)
            return -1;
        uint hash = DataText.Hash(_document.Text(name), DataEncoding.Plain);
        for (int i = buckets.Items[(int)(hash % (uint)buckets.Items.Count)].Head; i >= 0; i = anchors.Items[i].Next) {
            ref YamlAnchorData anchor = ref anchors.Items[i];
            if (anchor.Hash == hash && _document.Text(anchor.Name).SequenceEqual(_document.Text(name)))
                return anchor.Target;
        }
        return -1;
    }

    private readonly ref YamlValueData Extra(int row) {
        ref JsonDatumData data = ref _document.Table<JsonDatumData>().Items[_document.Row(row).Payload];
        if (data.Extension == 0)
            data.Extension = _document.Table<YamlValueData>().Items.Add(default) + 1;
        return ref _document.Table<YamlValueData>().Items[data.Extension - 1];
    }

    private int Block(int parent, int indent, int depth, Line? initial = null) {
        Line line = initial ?? Peek();
        if (depth >= JsonSyntaxParser.MaxDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            Error(line.Start);
            return -1;
        }
        if (Dash(line)) {
            int array = Add(parent, line.Start, line.Start, JsonDatumKind.Array);
            int end = line.Start;
            while (!_failed && line.Indent == indent && Dash(line)) {
                _at = line.Next;
                int start = Space(line.Start + 1, line.End);
                int child;
                if (start == line.End)
                    child = Nested(array, line, indent, depth + 1);
                else if (Dash(line with { Start = start }))
                    child = Block(array, indent + start - line.Start, depth + 1, line with { Start = start, Indent = indent + start - line.Start });
                else if (Colon(start, line.End) >= 0)
                    child = Map(array, depth + 1, line with { Start = start, Indent = indent + start - line.Start });
                else
                    child = InlineLine(array, start, line.End, depth + 1, indent);
                if (child >= 0)
                    end = _document.Row(child).Span.End;
                line = Peek();
            }
            _document.Row(array).Span = new(_document.Row(array).Span.Start, end - _document.Row(array).Span.Start);
            return array;
        }
        if (Colon(line.Start, line.End) >= 0)
            return Map(parent, depth, line);
        _at = line.Next;
        return InlineLine(parent, line.Start, line.End, depth, indent);
    }

    private int Map(int parent, int depth, Line first) {
        if (depth >= JsonSyntaxParser.MaxDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            Error(first.Start);
            return -1;
        }
        int map = Add(parent, first.Start, first.Start, JsonDatumKind.Object), end = first.Start;
        Line line = first;
        while (!_failed && line.Indent == first.Indent) {
            int colon = Colon(line.Start, line.End);
            if (colon < 0)
                break;
            _at = line.Next;
            int keyAt = line.Start;
            // A block key is a written scalar: nothing, collections, aliases and anchored values are keys in `{ }` only.
            if (_source[keyAt] is ':' or '[' or '{' or '*' or '&') {
                Error(keyAt);
                break;
            }
            if (!Token(ref keyAt, colon, true, out SourceSpan key, out DataEncoding encoding))
                break;
            if (Space(keyAt, colon) != colon) {
                Error(keyAt);
                break;
            }
            int member = Member(map, key, encoding);
            int start = Space(colon + 1, line.End);
            int child = start == line.End ? Nested(member, line, first.Indent, depth + 1) : InlineLine(member, start, line.End, depth + 1, first.Indent);
            if (child >= 0) {
                end = _document.Row(child).Span.End;
                _document.Row(member).Span = new(line.Start, end - line.Start);
            }
            line = Peek();
        }
        _document.Row(map).Span = new(first.Start, end - first.Start);
        return map;
    }

    private int Nested(int parent, Line line, int indent, int depth) {
        Line next = Peek();
        bool indentless = _document.Row(parent).Kind == SyntaxKind.JsonMember && next.Indent == indent && Dash(next);
        return next.Start < _source.Length && (next.Indent > indent || indentless) ? Block(parent, next.Indent, depth)
            : Add(parent, line.End, line.End, JsonDatumKind.Null);
    }

    private int InlineLine(int parent, int start, int end, int depth, int indent) {
        int at = start;
        if (at < end && _source[at] == '&') {
            if (!Anchor(ref at, end))
                return -1;
            if (at == end) {
                Line next = Peek();
                return next.Start < _source.Length && (next.Indent > indent || ((parent == _diagram || (_document.Row(parent).Kind == SyntaxKind.JsonMember && Dash(next))) && next.Indent == indent))
                    ? Block(parent, next.Indent, depth) : Add(parent, end, end, JsonDatumKind.Null);
            }
        }
        if (at < end && _source[at] is '|' or '>')
            return BlockString(parent, at, end, indent);
        _inlineIndent = parent == _diagram ? -1 : indent;
        bool extended = at < end && _source[at] is '[' or '{' or '\'' or '"';
        int value = Inline(parent, ref at, extended ? _source.Length : end, depth, false);
        if (extended && at > end) {
            if (at < _source.Length && _source[at] == '#' && _source[at - 1] is not (' ' or '\t' or '\r' or '\n'))
                Error(at);
            int rawEnd = at;
            while (rawEnd < _source.Length && _source[rawEnd] is not ('\r' or '\n'))
                rawEnd++;
            end = Comment(at, rawEnd);
            _at = NextLine(rawEnd);
        }
        if (!_failed && Space(at, end) != end)
            Error(at);
        if (!_failed && value >= 0 && !extended)
            ContinuePlain(value, indent, parent == _diagram);
        return value;
    }

    private readonly int NextLine(int end) {
        if (end < _source.Length && _source[end++] == '\r' && end < _source.Length && _source[end] == '\n')
            end++;
        return end;
    }

    private void ContinuePlain(int row, int indent, bool root) {
        ref JsonDatumData data = ref _document.Table<JsonDatumData>().Items[_document.Row(row).Payload];
        if (data.Encoding != DataEncoding.Plain)
            return;
        int cursor = _at, end = _document.Row(row).Span.End;
        if (_source[end..cursor].IndexOf('#') >= 0)
            return;
        while (cursor < _source.Length) {
            int stop = cursor;
            while (stop < _source.Length && _source[stop] is not ('\r' or '\n'))
                stop++;
            int first = cursor;
            while (first < stop && _source[first] == ' ')
                first++;
            if (first < stop && (_source[first] == '#' || first - cursor < indent || (!root && first - cursor == indent)))
                break;
            if (first < stop) {
                int contentEnd = Comment(first, stop);
                while (contentEnd > first && _source[contentEnd - 1] is ' ' or '\t')
                    contentEnd--;
                if (Dash(new(first, contentEnd, 0, first - cursor)) || Colon(first, contentEnd) >= 0 || _source[first..contentEnd] is "---" or "...")
                    break;
                for (int i = first; i < contentEnd; i++) {
                    if (!Printable(i)) {
                        Error(i);
                        return;
                    }
                }

                end = contentEnd;
                data.Encoding = DataEncoding.YamlPlain;
                data.Kind = JsonDatumKind.String;
                _at = NextLine(stop);
                if (contentEnd < stop && _source[contentEnd..stop].IndexOf('#') >= 0)
                    break;
            }
            cursor = NextLine(stop);
        }
        _document.Row(row).Span = new(_document.Row(row).Span.Start, end - _document.Row(row).Span.Start);
    }

    private int FlowSpace(int at, int end) {
        while (at < end) {
            at = Space(at, end);
            if (at < end && _source[at] == '#') {
                if (at > 0 && _source[at - 1] is not (' ' or '\t' or '\r' or '\n'))
                    Error(at);
                while (at < end && _source[at] is not ('\r' or '\n'))
                    at++;
            }
            if (at == end || _source[at] is not ('\r' or '\n'))
                return at;
            int begin = NextLine(at);
            at = Space(begin, end);
            if (at < end && _source[at] is not ('\r' or '\n' or '#' or ']' or '}') && LeadingSpaces(begin, end) <= _inlineIndent)
                Error(at);
        }
        return at;
    }

    private int Inline(int parent, ref int at, int end, int depth, bool flow, bool pairAllowed = false) {
        at = Space(at, end);
        int pairColon = pairAllowed ? Colon(at, end, stopAtComma: true) : -1;
        if (pairColon >= 0) {
            if (depth >= JsonSyntaxParser.MaxDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
                Error(at);
                return -1;
            }
            // The key of a pair in `[ ]` is a plain scalar or nothing; it may have an anchor.
            int keyAt = at;
            if (_source[at] == '&') {
                while (keyAt < pairColon && !White(_source[keyAt]))
                    keyAt++;
                keyAt = Space(keyAt, pairColon);
            }
            if (_source[keyAt] is '[' or '{' or '*' or '"' or '\'') {
                Error(keyAt);
                return -1;
            }
            int start = at;
            int pair = Add(parent, start, start, JsonDatumKind.Object);
            if (!Key(pair, ref at, pairColon, depth + 1, out SourceSpan key, out DataEncoding encoding, out int keyRoot))
                return -1;
            int member = Member(pair, key, encoding, keyRoot);
            AttachKey(member, key, keyRoot);
            at = FlowSpace(pairColon + 1, end);
            _ = Inline(member, ref at, end, depth + 1, true);
            _document.Row(member).Span = new(start, at - start);
            _document.Row(pair).Span = new(start, at - start);
            return pair;
        }
        if (at < end && _source[at] == '&') {
            if (!Anchor(ref at, end))
                return -1;
        }
        if (at < end && _source[at] == '*') {
            if (_anchor.Length > 0) {
                Error(at);
                return -1;
            }
            int start = at;
            SourceSpan name = Reference(ref at, end);
            int target = Lookup(name);
            if (_failed || target < 0) {
                Error(start);
                return -1;
            }
            int alias = Add(parent, start, at, JsonDatumKind.Alias);
            Extra(alias) = new() { Name = name, Target = target };
            return alias;
        }
        if (at == end || (flow && _source[at] is ',' or ']' or '}'))
            return Add(parent, at, at, JsonDatumKind.Null);
        if (_source[at] is '{' or '[') {
            if (depth >= JsonSyntaxParser.MaxDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
                Error(at);
                return -1;
            }
            int start = at++;
            bool map = _source[start] == '{';
            char close = map ? '}' : ']';
            int row = Add(parent, start, at, map ? JsonDatumKind.Object : JsonDatumKind.Array);
            at = FlowSpace(at, end);
            while (!_failed && at < end && _source[at] != close) {
                if (!map && _source[at] == ',') {
                    Error(at);
                    break;
                }
                int owner = row;
                bool absent = false;
                if (map) {
                    if (!Key(row, ref at, end, depth + 1, out SourceSpan key, out DataEncoding encoding, out int keyRoot))
                        break;
                    at = Space(at, end);
                    if (encoding == DataEncoding.Plain && at + 1 < end && _source[at] == ':' &&
                        !White(_source[at + 1]) && _source[at + 1] is not ('{' or '[' or '}' or ',')) {
                        Error(at, DiagnosticCode.UnsupportedYaml);
                        break;
                    }
                    absent = at < end && _source[at] is ',' or '}';
                    if (!absent && (at == end || _source[at++] != ':')) {
                        Error(at);
                        break;
                    }
                    owner = Member(row, key, encoding, keyRoot);
                    AttachKey(owner, key, keyRoot);
                }
                at = FlowSpace(at, end);
                if (absent)
                    _ = Add(owner, at, at, JsonDatumKind.Null);
                else
                    _ = Inline(owner, ref at, end, depth + 1, true, pairAllowed: !map);
                if (map)
                    _document.Row(owner).Span = new(_document.Row(owner).Span.Start, at - _document.Row(owner).Span.Start);
                at = FlowSpace(at, end);
                if (at < end && _source[at] == ',')
                    at = FlowSpace(at + 1, end);
                else if (at < end && _source[at] != close)
                    Error(at);
            }
            if (!_failed && (at == end || _source[at] != close))
                Error(at, DiagnosticCode.UnsupportedYaml);
            if (!_failed)
                at++;
            _document.Row(row).Span = new(start, at - start);
            return row;
        }
        if (!Token(ref at, end, false, out SourceSpan token, out DataEncoding kind, flow))
            return -1;
        ReadOnlySpan<char> raw = _document.Text(token);
        JsonDatumKind type = kind == DataEncoding.Plain ? Scalar(raw, out _) : JsonDatumKind.String;
        bool boolean = raw is "true" or "True" or "TRUE";
        return Add(parent, token.Start, token.End, type, kind, boolean);
    }

    private SourceSpan Reference(ref int at, int end) {
        int start = ++at;
        while (at < end && !White(_source[at]) && _source[at] is not (',' or '[' or ']' or '{' or '}'))
            at++;
        if (at == start)
            Error(start);
        return new(start, at - start);
    }

    private bool Key(int owner, ref int at, int end, int depth, out SourceSpan key, out DataEncoding encoding, out int root) {
        root = 0;
        encoding = DataEncoding.Plain;
        key = default;
        if (at < end && _source[at] == ':')
            return EmptyKey(at, out key, out encoding);
        if (at < end && _source[at] is '[' or '{' or '*' or '&') {
            int start = at;
            // An anchored scalar ends at its colon; a collection or an alias ends by itself.
            int colon = _source[at] == '&' ? Colon(at, end, stopAtComma: true) : -1;
            int value = Inline(owner, ref at, colon < 0 ? end : colon, depth, true);
            if (_failed || value < 0)
                return false;
            key = new(start, at - start);
            root = value + 1;
            return true;
        }
        return Token(ref at, end, true, out key, out encoding);
    }

    private readonly void AttachKey(int member, SourceSpan key, int root) {
        if (root == 0)
            return;
        int wrapper = _document.AddRow(SyntaxKind.JsonKey, key, member);
        _document.Reparent(root - 1, wrapper);
    }

    private bool Anchor(ref int at, int end) {
        if (_anchor.Length > 0)
            return Error(at);
        _anchor = Reference(ref at, end);
        if (at < end && !White(_source[at]))
            return Error(at);
        at = Space(at, end);
        return !_failed;
    }

    private int BlockString(int parent, int start, int end, int indent) {
        bool folded = _source[start] == '>';
        int digit = 0;
        YamlChomp chomp = YamlChomp.Clip;
        for (int i = start + 1; i < end; i++) {
            char unit = _source[i];
            if (unit is >= '1' and <= '9' && digit == 0) {
                digit = unit - '0';
            }
            else if (unit is '+' or '-' && chomp == YamlChomp.Clip) {
                chomp = unit == '+' ? YamlChomp.Keep : YamlChomp.Strip;
            }
            else {
                Error(i);
                return -1;
            }
        }
        int content = _at, cursor = _at, required = digit == 0 ? -1 : indent + digit, leading = 0;
        bool empty = true;
        while (cursor < _source.Length) {
            int begin = cursor, stop = cursor;
            while (stop < _source.Length && _source[stop] is not ('\r' or '\n'))
                stop++;
            int first = begin;
            while (first < stop && _source[first] == ' ')
                first++;
            int spaces = first - begin;
            bool blank = first == stop;
            if (!blank && spaces <= indent)
                break;
            if (!blank && required >= 0 && spaces < required && _source[first] == '#')
                break;
            if (required < 0) {
                if (blank) {
                    leading = Math.Max(leading, spaces);
                }
                else {
                    required = spaces;
                    if (leading > required) {
                        Error(begin);
                        return -1;
                    }
                }
            }
            if (!blank && spaces < required) {
                Error(first);
                return -1;
            }
            empty &= blank;
            for (int i = first; i < stop; i++) {
                if (!Printable(i)) {
                    Error(i);
                    return -1;
                }
            }

            cursor = stop;
            if (cursor < _source.Length && _source[cursor++] == '\r' && cursor < _source.Length && _source[cursor] == '\n')
                cursor++;
        }
        _at = cursor;
        int row = Add(parent, start, cursor, JsonDatumKind.String, folded ? DataEncoding.Folded : DataEncoding.Literal);
        ref YamlValueData data = ref Extra(row);
        data.Content = new(content, cursor - content);
        data.Indent = required < 0 ? leading : required;
        data.Chomp = chomp;
        data.EmptyBlock = empty;
        return row;
    }

    private bool Token(ref int at, int end, bool key, out SourceSpan token, out DataEncoding encoding, bool flow = true) {
        at = Space(at, end);
        int start = at;
        token = default;
        encoding = DataEncoding.Plain;
        if (at == end)
            return key ? EmptyKey(at, out token, out encoding) : Error(at, DiagnosticCode.UnsupportedYaml);
        char first = _source[at];
        if (key && first is '[' or '{')
            return Error(at, DiagnosticCode.UnsupportedYaml);
        if (first is ']' or '}' or ',')
            return Error(at);
        if (first is '&' or '*' or '!' or '|' or '>' or '%' or '@' or '`' || (first is '-' or '?' && (at + 1 == end || _source[at + 1] is ' ' or '\t' or '\r' or '\n')))
            return Error(at, DiagnosticCode.UnsupportedYaml);
        if (first is '\'' or '"') {
            encoding = first == '"' ? DataEncoding.YamlDouble : DataEncoding.YamlSingle;
            if (!key)
                end = _source.Length;
            at++;
            bool closed = false;
            while (at < end) {
                char unit = _source[at++];
                if (unit == first) {
                    if (first == '\'' && at < end && _source[at] == '\'') {
                        at++;
                        continue;
                    }
                    closed = true;
                    break;
                }
                if (unit is '\r' or '\n') {
                    if (key)
                        return Error(at - 1);
                    int begin = unit == '\r' && at < end && _source[at] == '\n' ? at + 1 : at;
                    at = Space(begin, end);
                    if (at < end && _source[at] is not ('\r' or '\n') && LeadingSpaces(begin, end) <= _inlineIndent)
                        return Error(at);
                    continue;
                }
                if (!Printable(at - 1))
                    return Error(at - 1);
                if (first != '"' || unit != '\\')
                    continue;
                if (at == end)
                    return Error(at);
                char escape = _source[at++];
                if (escape is '\r' or '\n') {
                    if (key)
                        return Error(at - 1);
                    at--;
                    continue;
                }
                if (escape is 'x' or 'u' or 'U') {
                    int digits = escape == 'x' ? 2 : escape == 'u' ? 4 : 8;
                    uint scalar = 0;
                    for (int i = 0; i < digits; i++) {
                        if (at == end || JsonText.Hex(_source[at++]) < 0)
                            return Error(Math.Min(at, end));
                        scalar = (scalar << 4) | (uint)JsonText.Hex(_source[at - 1]);
                    }
                    if (scalar > 0x10ffff)
                        return Error(at - digits);
                }
                else if (escape is not ('"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't' or '0' or 'a' or 'v' or 'e' or ' ' or '\t' or 'N' or '_' or 'L' or 'P')) {
                    return Error(at - 1);
                }
            }
            if (!closed)
                return Error(start, DiagnosticCode.UnsupportedYaml);
        }
        else {
            while (at < end && !(flow && _source[at] is ',' or ']' or '}') &&
                !(flow && _source[at] == '#' && (at == start || _source[at - 1] is ' ' or '\t')) &&
                !(key && _source[at] == ':' && (at + 1 == end || White(_source[at + 1]) || _source[at + 1] is '[' or '{' or ']' or '}' or ','))) {
                if (flow && !key && _source[at] is '\r' or '\n') {
                    int next = at;
                    do {
                        int begin = NextLine(next);
                        next = Space(begin, end);
                        if (next < end && _source[next] is not ('\r' or '\n' or '#' or ',' or ']' or '}') && LeadingSpaces(begin, end) <= _inlineIndent)
                            return Error(next);
                    }
                    while (next < end && _source[next] is '\r' or '\n');
                    if (next == end || _source[next] is '#' or ',' or ']' or '}')
                        break;
                    encoding = DataEncoding.YamlPlain;
                    at = next;
                    continue;
                }
                if (!Printable(at))
                    return Error(at);
                if (flow && _source[at] is '[' or '{')
                    return Error(at);
                at++;
            }
            int trimmed = at;
            while (trimmed > start && _source[trimmed - 1] is ' ' or '\t')
                trimmed--;
            if (trimmed == start)
                return Error(start);
            token = new(start, trimmed - start);
            if (key) {
                encoding = Scalar(_document.Text(token), out bool boolean) switch {
                    JsonDatumKind.Null => DataEncoding.KeyNull,
                    JsonDatumKind.Boolean => boolean ? DataEncoding.KeyTrue : DataEncoding.KeyFalse,
                    JsonDatumKind.Number => DataEncoding.KeyNumber,
                    _ => encoding,
                };
            }

            if (!key && Colon(start, trimmed) >= 0)
                return Error(start);
            return true;
        }
        token = new(start, at - start);
        return true;
    }

    private static bool EmptyKey(int at, out SourceSpan token, out DataEncoding encoding) {
        token = new(at, 0);
        encoding = DataEncoding.KeyNull;
        return true;
    }

    private int Member(int owner, SourceSpan key, DataEncoding encoding, int keyRoot = 0) {
        EnsureBuckets();
        JsonMemberData candidate = new() { Key = key, Encoding = encoding, Owner = owner, KeyRoot = keyRoot };
        uint hash = (keyRoot > 0 ? YamlKeyReader.Hash(_document, candidate) : DataText.Hash(_document.Text(key), encoding)) ^ unchecked((uint)owner * 2654435761);
        int bucket = (int)(hash % (uint)_buckets.Items.Count);
        for (int slot = _buckets.Items[bucket].Head; slot >= 0; slot = _members.Items[slot].NextKey) {
            ref JsonMemberData previous = ref _members.Items[slot];
            if (previous.Owner == owner && previous.Hash == hash && (previous.KeyRoot > 0 || keyRoot > 0
                ? YamlKeyReader.Equal(_document, previous, candidate) : DataText.Equal(_document.Text(previous.Key), previous.Encoding, _document.Text(key), encoding))) {
                _document.Report(DiagnosticSeverity.Warning, key, DiagnosticCode.DuplicateDataKey);
                break;
            }
        }
        candidate.Hash = hash;
        candidate.NextKey = _buckets.Items[bucket].Head;
        int member = _members.Items.Add(candidate);
        _buckets.Items[bucket].Head = member;
        return _document.AddRow(SyntaxKind.JsonMember, key, owner, member);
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
            int bucket = (int)(_members.Items[i].Hash % (uint)count);
            _members.Items[i].NextKey = _buckets.Items[bucket].Head;
            _buckets.Items[bucket].Head = i;
        }
    }

    private readonly int Space(int at, int end) {
        while (at < end && _source[at] is ' ' or '\t')
            at++;
        return at;
    }

    private readonly int LeadingSpaces(int at, int end) {
        int begin = at;
        while (at < end && _source[at] == ' ')
            at++;
        return at - begin;
    }

    private static bool White(char unit) => unit is ' ' or '\t' or '\r' or '\n';

    private readonly bool Printable(int at) {
        char unit = _source[at];
        if (char.IsHighSurrogate(unit))
            return at + 1 < _source.Length && char.IsLowSurrogate(_source[at + 1]);
        if (char.IsLowSurrogate(unit))
            return at > 0 && char.IsHighSurrogate(_source[at - 1]);
        return unit is '\t' or (>= ' ' and <= '~') or '\u0085' or (>= '\u00a0' and <= '\ufffd');
    }

    private readonly bool Dash(Line line) => line.Start < line.End && _source[line.Start] == '-' && (line.Start + 1 == line.End || _source[line.Start + 1] is ' ' or '\t');

    private readonly int Colon(int start, int end, bool stopAtComma = false) {
        char quote = '\0';
        int nesting = 0;
        bool tokenStart = true;
        for (int i = start; i < end; i++) {
            char unit = _source[i];
            if (quote == '"' && unit == '\\') {
                i++;
            }
            else if (quote != '\0' && unit == quote) {
                if (quote == '\'' && i + 1 < end && _source[i + 1] == '\'')
                    i++;
                else
                    quote = '\0';
            }
            else if (quote == '\0' && tokenStart && unit == '&') {
                while (i + 1 < end && _source[i + 1] is not (' ' or '\t' or '\r' or '\n' or '[' or ']' or '{' or '}' or ','))
                    i++;
            }
            else if (tokenStart && unit is '"' or '\'') {
                quote = unit;
                tokenStart = false;
            }
            else if (quote == '\0' && unit is '[' or '{') {
                nesting++;
                tokenStart = true;
            }
            else if (quote == '\0' && unit is ']' or '}') {
                nesting--;
                if (nesting < 0 && stopAtComma)
                    return -1;
                tokenStart = false;
            }
            else if (quote == '\0' && nesting == 0 && unit == ':' && !(_source[start] == '*' && i > start && _source[i - 1] is not (' ' or '\t')) &&
                (i + 1 == end || White(_source[i + 1]) || _source[start] is '"' or '\'')) {
                return i;
            }
            else if (quote == '\0' && unit == ',') {
                if (nesting == 0 && stopAtComma)
                    return -1;
                tokenStart = true;
            }
            else if (quote == '\0' && unit == ':' && i + 1 < end && White(_source[i + 1])) {
                tokenStart = true;
            }
            else if (quote == '\0' && !White(unit)) {
                tokenStart = false;
            }
        }
        return -1;
    }

    internal static JsonDatumKind Scalar(ReadOnlySpan<char> raw, out bool boolean) {
        boolean = raw is "true" or "True" or "TRUE";
        if (boolean || raw is "false" or "False" or "FALSE")
            return JsonDatumKind.Boolean;
        if (raw is "null" or "Null" or "NULL" or "~")
            return JsonDatumKind.Null;
        ReadOnlySpan<char> number = raw;
        if (!number.IsEmpty && number[0] is '+' or '-')
            number = number[1..];
        if (number is ".inf" or ".Inf" or ".INF" || raw is ".nan" or ".NaN" or ".NAN")
            return JsonDatumKind.Number;
        if (number.Length > 2 && number[0] == '0' && number[1] is 'x' or 'o' or 'b') {
            int radix = number[1] == 'x' ? 16 : number[1] == 'o' ? 8 : 2;
            foreach (char unit in number[2..]) {
                int digit = JsonText.Hex(unit);
                if (digit < 0 || digit >= radix)
                    return JsonDatumKind.String;
            }
            return JsonDatumKind.Number;
        }
        return double.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
            CultureInfo.InvariantCulture, out _) && number.Length > 0 && (char.IsAsciiDigit(number[0]) || number[0] == '.')
            ? JsonDatumKind.Number : JsonDatumKind.String;
    }
}
