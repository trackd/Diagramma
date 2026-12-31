namespace Diagramma.Mermaid.Diagrams.EventModeling;

internal sealed partial class EventModelingParser {
    private ref struct Reader(MermaidDocument document, ReadOnlySpan<char> original, IReadOnlyList<int>? positions) {
        private readonly MermaidDocument _document = document;
        private readonly ReadOnlySpan<char> _source = document.SourceText;
        private readonly ReadOnlySpan<char> _original = original;
        private readonly IReadOnlyList<int>? _positions = positions;
        private int _at = document.BodyStart;
        private int _line = 1, _lineThrough;
        private int _diagram;
        private int _pending = -1;
        private int _yamlSearchFrom = -1;
        private int _yamlSearchResult = -1;
        private int _blockSearchFrom = -1;
        private int _blockSearchResult = -1;
        private int _commentSearchFrom = -1, _commentSearchResult = -1;
        private int _directiveSearchFrom = -1, _directiveSearchResult = -1;
        private int _inlineLineStart = -1, _inlineLineEnd;
        private int _lastBrace, _lastDoubleQuote, _lastSingleQuote;
        private int _failedWordStart = -1;
        private bool _noDescriptionClose;
        private int _braceSearchFrom = -1, _braceSearchResult = -1;
        private readonly HashSet<string> _ids = new(StringComparer.Ordinal);
        private readonly HashSet<string> _failedIds = new(StringComparer.Ordinal);
        private SourceSpan? _pendingId;

        internal void Parse() {
            Space();
            int header = _at;
            // `eventmodeling` must be followed by a blank, a line break, a comment or the end; else Mermaid reports the header.
            bool validHeader = Word().SequenceEqual("eventmodeling")
                && (_at == _source.Length || JavaScriptWhitespace.IsSpace(_source[_at]) || _source[_at..].StartsWith("%%"));
            if (!validHeader)
                _document.Error(SourceSpan.FromBounds(header, _at), DiagnosticCode.ExpectedHeader);
            _diagram = _document.AddRow(SyntaxKind.EventModelingDiagram, SourceSpan.FromBounds(header, _source.Length), 0, -1);
            if (!validHeader)
                Recover(header);
            while (true) {
                Space();
                if (_at >= _source.Length)
                    break;
                int start = _at, next = _at;
                _failedWordStart = -1;
                if (UnclosedDescription(start)) {
                    Error(start);
                    Recover(start);
                    continue;
                }
                bool text = TextToken(start);
                if ((text || !_source[start..].StartsWith("acc")) &&
                    Preamble.TryStatement(_document, _at, ref next, allowTrailingStatements: true, eventModelingWhitespace: true)) {
                    _at = next;
                    continue;
                }
                if (text && _source[start..].StartsWith("title")) {
                    Title(start);
                    continue;
                }
                ReadOnlySpan<char> word = Word();
                bool valid = true;
                if (word is "tf" or "timeframe" or "rf" or "resetframe") {
                    valid = Frame(start, word is "rf" or "resetframe");
                }
                else if (word is "entity") {
                    if (!Name(out SourceSpan name, out bool afterDot)) {
                        ExpectedToken(start, _failedWordStart, (afterDot
                            ? DiagnosticMessages.EventModelingExpectedNameAfterDotAtEnd
                            : DiagnosticMessages.EventModelingExpectedNameAtEnd).AsSpan());
                        valid = false;
                    }
                    else {
                        int slot = _document.Table<EventModelingNameData>().Items.Add(new EventModelingNameData { Name = name });
                        _document.AddRow(SyntaxKind.EventModelingEntity, SourceSpan.FromBounds(start, name.End), _diagram, slot);
                    }
                }
                else if (word is "data" or "note") {
                    valid = Block(start, word is "note");
                }
                else if (word is "gwt") {
                    valid = Scenario(start);
                }
                else {
                    ExpectedToken(start, start, DiagnosticMessages.EventModelingExpectedStatementAtEnd.AsSpan());
                    valid = false;
                }
                if (!valid) {
                    if (_pending >= 0)
                        _document.Detach(_pending);
                    if (_pendingId is { } failedId)
                        _failedIds.GetAlternateLookup<ReadOnlySpan<char>>().Add(_document.Text(failedId));
                    Recover(start);
                }
                _pending = -1;
                _pendingId = null;
            }
            Validate();
        }

        /// <summary>
        /// Mermaid 13's EM_TITLE: <c>title</c>, then the rest of the line up to <c>%%</c> when a blank follows it, else nothing
        /// more (<c>titleBar</c> is <c>title</c> and the name <c>Bar</c>, <c>title:</c> leaves a <c>:</c> no rule takes).
        /// </summary>
        private void Title(int start) {
            int end = start + 5;
            if (end < _source.Length && _source[end] is ' ' or '\t') {
                while (end < _source.Length && _source[end] is not ('\n' or '\r') &&
                    !(_source[end] == '%' && end + 1 < _source.Length && _source[end + 1] == '%')) {
                    end++;
                }
            }
            SourceSpan value = Trim(_source, start + 5, end);
            int slot = _document.Table<PreambleData>().Items.Add(new PreambleData { Value = value });
            _document.AddRow(SyntaxKind.Title, SourceSpan.FromBounds(start, end), _diagram, slot);
            _at = end;
        }

        /// <summary>
        /// Whether Mermaid 13's EM_TITLE, EM_ACC_TITLE or EM_ACC_DESCR starts at <paramref name="at"/>. They start with
        /// <c>[\t ]*</c> and come after EM_ID, and EM_WS takes the blanks after a line break with it, so they match only after
        /// a blank run that follows a token on the same line: a <c>title</c> or <c>accTitle:</c> on its own line is a name.
        /// <c>title</c> matches as a prefix (<c>titleBar</c>); <c>accTitle</c> needs blanks and <c>:</c>; <c>accDescr</c> needs
        /// that or <c>{</c> with a <c>}</c> after it.
        /// </summary>
        private bool TextToken(int at) {
            int before = at;
            while (before > 0 && _source[before - 1] is ' ' or '\t')
                before--;
            if (before == at || before == 0 || JavaScriptWhitespace.IsSpace(_source[before - 1]))
                return false;
            ReadOnlySpan<char> rest = _source[at..];
            if (rest.StartsWith("title"))
                return true;
            bool description = rest.StartsWith("accDescr");
            if (!description && !rest.StartsWith("accTitle"))
                return false;
            int colon = at + 8;
            while (colon < _source.Length && _source[colon] is ' ' or '\t')
                colon++;
            if (colon < _source.Length && _source[colon] == ':')
                return true;
            if (!description)
                return false;
            int open = at + 8;
            while (open < _source.Length && JavaScriptWhitespace.IsSpace(_source[open]))
                open++;
            return open < _source.Length && _source[open] == '{' && NextBrace(open + 1) >= 0;
        }

        /// <summary>The first <c>}</c> at or after <paramref name="from"/>, or -1; one search serves every start before what it found.</summary>
        private int NextBrace(int from) {
            if (_braceSearchFrom < 0 || from < _braceSearchFrom || (_braceSearchResult >= 0 && from > _braceSearchResult)) {
                _braceSearchFrom = from;
                int relative = _source[from..].IndexOf('}');
                _braceSearchResult = relative < 0 ? -1 : from + relative;
            }
            return _braceSearchResult;
        }

        private bool UnclosedDescription(int start) {
            if (!_source[start..].StartsWith("accDescr", StringComparison.Ordinal))
                return false;
            int open = start + 8;
            while (open < _source.Length && JavaScriptWhitespace.IsSpace(_source[open]))
                open++;
            if (open == _source.Length || _source[open] != '{')
                return false;
            if (!_noDescriptionClose)
                _noDescriptionClose = _source[(open + 1)..].IndexOf('}') < 0;
            return _noDescriptionClose;
        }

        private bool Frame(int start, bool reset) {
            if (!FrameId(out SourceSpan id)) {
                ExpectedFrameId(start);
                return false;
            }
            _pendingId = id;
            if (_ids.GetAlternateLookup<ReadOnlySpan<char>>().Contains(_document.Text(id)))
                _document.Error(id, DiagnosticCode.DuplicateIdentifier);
            Space();
            int kindStart = _at;
            ReadOnlySpan<char> kind = Word();
            EventModelingKind? type = Kind(kind);
            if (type is null) {
                _failedWordStart = kindStart;
                ExpectedToken(start, kindStart, DiagnosticMessages.EventModelingExpectedKindAtEnd.AsSpan());
                return false;
            }
            if (!Name(out SourceSpan name, out bool afterDot)) {
                ExpectedToken(start, _failedWordStart, (afterDot
                    ? DiagnosticMessages.EventModelingExpectedNameAfterDotAtEnd
                    : DiagnosticMessages.EventModelingExpectedNameAtEnd).AsSpan());
                return false;
            }
            var data = new EventModelingFrameData { Id = id, Name = name, Kind = type.Value, KindKeyword = SourceSpan.FromBounds(kindStart, kindStart + kind.Length), Reset = reset };
            int slot = _document.Table<EventModelingFrameData>().Items.Add(data);
            int frame = _document.AddRow(SyntaxKind.EventModelingFrame, SourceSpan.FromBounds(start, name.End), _diagram, slot);
            _pending = frame;
            while (true) {
                Space();
                if (!_source[_at..].StartsWith("->>", StringComparison.Ordinal))
                    break;
                int arrow = _at;
                _at += 3;
                if (!FrameId(out SourceSpan source)) {
                    ExpectedFrameId(arrow);
                    return false;
                }
                int refSlot = _document.Table<EventModelingNameData>().Items.Add(new EventModelingNameData { Name = source });
                _document.AddRow(SyntaxKind.EventModelingSource, SourceSpan.FromBounds(arrow, source.End), frame, refSlot);
                _document.Row(frame).Span = SourceSpan.FromBounds(start, source.End);
            }
            if (_source[_at..].StartsWith("[[", StringComparison.Ordinal)) {
                _at += 2;
                Space();
                int refStart = _at;
                if (!Identifier()) {
                    ExpectedToken(refStart, _failedWordStart, DiagnosticMessages.EventModelingExpectedNameAtEnd.AsSpan());
                    return false;
                }
                var reference = SourceSpan.FromBounds(refStart, _at);
                Space();
                if (!_source[_at..].StartsWith("]]", StringComparison.Ordinal)) {
                    ExpectedToken(refStart, _at, DiagnosticMessages.EventModelingExpectedCloseReferenceAtEnd.AsSpan());
                    return false;
                }
                _at += 2;
                ref EventModelingFrameData frameData = ref _document.Table<EventModelingFrameData>().Items[slot];
                frameData.DataRef = reference;
                frameData.HasDataRef = true;
                _document.Row(frame).Span = SourceSpan.FromBounds(start, _at);
                Space();
            }
            if (_at < _source.Length && (_source[_at] == '`' ||
                (_source[_at] is '{' or '"' or '\'' &&
                    LastInlineClose(_at, _source[_at] == '{' ? '}' : _source[_at]) >= 0))) {
                if (!Data(frame, block: false))
                    return false;
                _document.Row(frame).Span = SourceSpan.FromBounds(start, _at);
            }
            _ids.GetAlternateLookup<ReadOnlySpan<char>>().Add(_document.Text(id));
            return true;
        }

        private bool Block(int start, bool note) {
            Space();
            SourceSpan name;
            if (note) {
                if (!FrameId(out name)) {
                    ExpectedFrameId(start);
                    return false;
                }
            }
            else {
                int begin = _at;
                if (!Identifier()) {
                    ExpectedToken(start, _failedWordStart, DiagnosticMessages.EventModelingExpectedNameAtEnd.AsSpan());
                    return false;
                }
                name = SourceSpan.FromBounds(begin, _at);
            }
            int slot = _document.Table<EventModelingNameData>().Items.Add(new EventModelingNameData { Name = name });
            int row = _document.AddRow(note ? SyntaxKind.EventModelingNote : SyntaxKind.EventModelingDataBlock,
                SourceSpan.FromBounds(start, name.End), _diagram, slot);
            _pending = row;
            if (!Data(row, block: true))
                return false;
            _document.Row(row).Span = SourceSpan.FromBounds(start, _at);
            return true;
        }

        private bool Data(int parent, bool block) {
            Space();
            int start = _at;
            var data = new EventModelingDataData();
            if (_at < _source.Length && _source[_at] == '`') {
                _at++;
                Space();
                int typeStart = _at;
                ReadOnlySpan<char> type = Word();
                if (type is not ("json" or "jsobj" or "figma" or "salt" or "html" or "text" or "uri" or "md")) {
                    _failedWordStart = typeStart;
                    ExpectedToken(typeStart, typeStart, DiagnosticMessages.EventModelingExpectedDataTypeAtEnd.AsSpan());
                    return false;
                }
                data.Type = SourceSpan.FromBounds(typeStart, _at);
                data.HasType = true;
                Space();
                int closeStart = _at;
                if (_at >= _source.Length || _source[_at++] != '`') {
                    ExpectedToken(start, closeStart, DiagnosticMessages.EventModelingExpectedBacktickAtEnd.AsSpan());
                    return false;
                }
                Space();
            }
            if (_at >= _source.Length || (block ? _source[_at] != '{' : _source[_at] is not ('{' or '"' or '\''))) {
                ExpectedToken(start, _at, (block
                    ? DiagnosticMessages.EventModelingExpectedBlockAtEnd
                    : DiagnosticMessages.EventModelingExpectedInlineDataAtEnd).AsSpan());
                return false;
            }
            int open = _at++;
            char close = _source[open] == '{' ? '}' : _source[open];
            int end;
            if (block) {
                while (_at < _source.Length && _source[_at] is ' ' or '\t')
                    _at++;
                if (_at >= _source.Length || _source[_at] is not ('\r' or '\n')) {
                    ExpectedToken(open, open, DiagnosticMessages.EventModelingExpectedBlockAtEnd.AsSpan());
                    return false;
                }
                end = TryDataBlock(_source, open, ref _blockSearchFrom, ref _blockSearchResult, out int blockEnd)
                    ? blockEnd - 1 : -1;
            }
            else {
                end = LastInlineClose(open, close);
            }
            if (end < 0) {
                ExpectedToken(open, open, DiagnosticMessages.EventModelingExpectedBlockAtEnd.AsSpan());
                return false;
            }
            data.Text = SourceSpan.FromBounds(open + 1, end);
            _at = end + 1;
            int slot = _document.Table<EventModelingDataData>().Items.Add(data);
            _document.AddRow(SyntaxKind.EventModelingData, SourceSpan.FromBounds(start, _at), parent, slot);
            return true;
        }

        private bool Scenario(int start) {
            if (!FrameId(out SourceSpan id)) {
                ExpectedFrameId(start);
                return false;
            }
            int slot = _document.Table<EventModelingNameData>().Items.Add(new EventModelingNameData { Name = id });
            int scenario = _document.AddRow(SyntaxKind.EventModelingScenario, SourceSpan.FromBounds(start, id.End), _diagram, slot);
            _pending = scenario;
            if (!Keyword("given")) {
                ExpectedToken(start, _at, DiagnosticMessages.EventModelingExpectedGivenAtEnd.AsSpan());
                return false;
            }
            if (!Steps(scenario, EventModelingPhase.Given, out bool expectsName)) {
                ExpectedStep(start, expectsName);
                return false;
            }
            bool hasWhen = Keyword("when");
            if (hasWhen) {
                if (!Steps(scenario, EventModelingPhase.When, out expectsName)) {
                    ExpectedStep(start, expectsName);
                    return false;
                }
            }
            if (!Keyword("then")) {
                ExpectedToken(start, _at, (hasWhen
                    ? DiagnosticMessages.EventModelingExpectedThenAtEnd
                    : DiagnosticMessages.EventModelingExpectedWhenOrThenAtEnd).AsSpan());
                return false;
            }
            if (!Steps(scenario, EventModelingPhase.Then, out expectsName)) {
                ExpectedStep(start, expectsName);
                return false;
            }
            return true;
        }

        private bool Steps(int parent, EventModelingPhase phase, out bool expectsName) {
            expectsName = false;
            bool any = false;
            while (true) {
                Space();
                int start = _at;
                ReadOnlySpan<char> keyword = Word();
                EventModelingKind? kind = Kind(keyword);
                if (kind is null) {
                    _at = start;
                    return any;
                }
                Space();
                int nameStart = _at;
                if (!Identifier()) {
                    expectsName = true;
                    return false;
                }
                var data = new EventModelingStepData { Name = SourceSpan.FromBounds(nameStart, _at), KindKeyword = SourceSpan.FromBounds(start, start + keyword.Length), Kind = kind.Value, Phase = phase };
                int slot = _document.Table<EventModelingStepData>().Items.Add(data);
                _document.AddRow(SyntaxKind.EventModelingStep, SourceSpan.FromBounds(start, _at), parent, slot);
                _document.Row(parent).Span = SourceSpan.FromBounds(_document.Row(parent).Span.Start, _at);
                any = true;
            }
        }

        private bool Keyword(ReadOnlySpan<char> keyword) {
            Space();
            int start = _at;
            if (Word().SequenceEqual(keyword))
                return true;
            _at = start;
            return false;
        }

        private static EventModelingKind? Kind(ReadOnlySpan<char> word) => word switch {
            "ui" => EventModelingKind.Ui,
            "pcr" or "processor" => EventModelingKind.Processor,
            "cmd" or "command" => EventModelingKind.Command,
            "rmo" or "readmodel" => EventModelingKind.ReadModel,
            "evt" or "event" => EventModelingKind.Event,
            _ => null,
        };

        private readonly void Validate() {
            var frames = new List<EventModelingFrame>();
            var ids = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> idLookup = ids.GetAlternateLookup<ReadOnlySpan<char>>();
            foreach (EventModelingFrame frame in _document.Descendants<EventModelingFrame>()) {
                idLookup.TryAdd(frame.Id, frames.Count);
                frames.Add(frame);
            }
            var data = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string>.AlternateLookup<ReadOnlySpan<char>> dataLookup = data.GetAlternateLookup<ReadOnlySpan<char>>();
            foreach (EventModelingDataBlock block in _document.Descendants<EventModelingDataBlock>())
                dataLookup.Add(block.Name);
            HashSet<string>.AlternateLookup<ReadOnlySpan<char>> failedLookup = _failedIds.GetAlternateLookup<ReadOnlySpan<char>>();
            var unknownSource = new WarningCases(DiagnosticCode.EventModelingUnknownSource);
            var invalidSource = new WarningCases(DiagnosticCode.EventModelingInvalidSource);
            var unknownData = new WarningCases(DiagnosticCode.EventModelingUnknownData);
            var unknownFrame = new WarningCases(DiagnosticCode.EventModelingUnknownFrame);
            for (int i = 0; i < frames.Count; i++) {
                EventModelingFrame frame = frames[i];
                foreach (EventModelingSource source in frame.Sources) {
                    if (!idLookup.TryGetValue(source.Id, out int index)) {
                        if (!failedLookup.Contains(source.Id))
                            unknownSource.Add(source.IdSpan, DiagnosticMessages.EventModelingUnknownSource(frame.Id, source.Id, comesLater: false));
                    }
                    else if (index > i) {
                        unknownSource.Add(source.IdSpan, DiagnosticMessages.EventModelingUnknownSource(frame.Id, source.Id, comesLater: true));
                    }
                    else if (!Allows(frame.Kind, frames[index].Kind)) {
                        invalidSource.Add(source.IdSpan, InvalidSourceMessage(frame.Kind, frames[index].KindKeyword));
                    }
                }
                if (frame.HasDataReference && !dataLookup.Contains(frame.DataReference))
                    unknownData.Add(frame.DataReferenceSpan, DiagnosticMessages.EventModelingUnknownData(frame.Id, frame.DataReference));
            }
            foreach (EventModelingNote note in _document.Descendants<EventModelingNote>()) {
                if (!idLookup.ContainsKey(note.Frame) && !failedLookup.Contains(note.Frame))
                    unknownFrame.Add(note.FrameSpan, DiagnosticMessages.EventModelingUnknownFrame(note.Frame, scenario: false));
            }
            foreach (EventModelingScenario scenario in _document.Descendants<EventModelingScenario>()) {
                if (!idLookup.ContainsKey(scenario.Frame) && !failedLookup.Contains(scenario.Frame))
                    unknownFrame.Add(scenario.FrameSpan, DiagnosticMessages.EventModelingUnknownFrame(scenario.Frame, scenario: true));
            }
            invalidSource.Report(_document);
            unknownSource.Report(_document);
            unknownData.Report(_document);
            unknownFrame.Report(_document, sort: true);
        }

        private static string InvalidSourceMessage(EventModelingKind target, ReadOnlySpan<char> source) {
            (string label, string expected) = target switch {
                EventModelingKind.Command => ("command", "ui or processor"),
                EventModelingKind.Event => ("event", "command"),
                EventModelingKind.ReadModel => ("read model", "event"),
                EventModelingKind.Processor => ("processor", "read model"),
                _ => ("ui", "read model"),
            };
            return DiagnosticMessages.EventModelingInvalidSource(label.AsSpan(), expected.AsSpan(), source);
        }

        private static bool Allows(EventModelingKind target, EventModelingKind source) => target switch {
            EventModelingKind.Command => source is EventModelingKind.Ui or EventModelingKind.Processor,
            EventModelingKind.Event => source == EventModelingKind.Command,
            EventModelingKind.ReadModel => source == EventModelingKind.Event,
            EventModelingKind.Processor or EventModelingKind.Ui => source == EventModelingKind.ReadModel,
            _ => false,
        };

        private bool FrameId(out SourceSpan span) {
            Space();
            int start = _at;
            while (_at < _source.Length && char.IsAsciiDigit(_source[_at]) && _at - start < 3)
                _at++;
            span = SourceSpan.FromBounds(start, _at);
            bool valid = _at > start;
            if (!valid)
                _failedWordStart = start;
            return valid;
        }

        private bool Name(out SourceSpan span, out bool afterDot) {
            afterDot = false;
            Space();
            int start = _at;
            if (!Identifier())
                goto fail;
            int end = _at;
            while (true) {
                Space();
                if (_at >= _source.Length || _source[_at] != '.')
                    break;
                _at++;
                afterDot = true;
                Space();
                if (!Identifier())
                    goto fail;
                afterDot = false;
                end = _at;
            }
            span = SourceSpan.FromBounds(start, end);
            return true;
        fail:
            span = default;
            return false;
        }

        private bool Identifier() {
            int start = _at;
            if (TextToken(start)) {
                // Mermaid 13 lexes a title or accessibility token there, which no name takes.
                _failedWordStart = start;
                return false;
            }
            ReadOnlySpan<char> word = Word();
            bool valid = IsIdentifier(word);
            if (!valid)
                _failedWordStart = start;
            return valid;
        }

        private static bool IsIdentifier(ReadOnlySpan<char> word) =>
            !word.IsEmpty && word is not ("eventmodeling" or "tf" or "timeframe" or "rf" or "resetframe" or "ui" or "pcr" or "processor"
                or "cmd" or "command" or "rmo" or "readmodel" or "evt" or "event" or "entity" or "data" or "note" or "gwt"
                or "given" or "when" or "then" or "json" or "jsobj" or "figma" or "salt" or "html" or "text" or "uri" or "md");

        private ReadOnlySpan<char> Word() {
            int start = _at;
            if (_at < _source.Length && (char.IsAsciiLetter(_source[_at]) || _source[_at] == '_')) {
                _at++;
                while (_at < _source.Length && (char.IsAsciiLetterOrDigit(_source[_at]) || _source[_at] == '_'))
                    _at++;
            }
            return _source[start.._at];
        }

        private void Recover(int start) {
            _at = start;
            _ = Word();
            while (_at < _source.Length) {
                if (TryYaml(_source, _at, ref _yamlSearchFrom, ref _yamlSearchResult, out int yamlEnd)) {
                    _at = yamlEnd;
                    continue;
                }
                if (char.IsAsciiLetter(_source[_at]) || _source[_at] == '_') {
                    int before = _at;
                    ReadOnlySpan<char> word = Word();
                    if (word is "tf" or "timeframe" or "rf" or "resetframe" or "entity" or "data" or "note" or "gwt" or "title" or "accTitle" or "accDescr") {
                        if (before == _failedWordStart && !PlausibleStatement(word, _at))
                            continue;
                        _at = before;
                        return;
                    }
                    continue;
                }
                if (_source[_at..].StartsWith("%%{", StringComparison.Ordinal) && HasDirectiveName(_at)) {
                    int end = _source[(_at + 3)..].IndexOf("}%%", StringComparison.Ordinal);
                    if (end >= 0) {
                        _at += end + 6;
                        continue;
                    }
                }
                if (_source[_at..].StartsWith("%%", StringComparison.Ordinal) || _source[_at..].StartsWith("//", StringComparison.Ordinal)) {
                    while (_at < _source.Length && _source[_at] is not ('\r' or '\n'))
                        _at++;
                    continue;
                }
                if (_source[_at..].StartsWith("/*", StringComparison.Ordinal)) {
                    int end = CommentEnd(_at);
                    _at = end < 0 ? _at + 2 : end + 2;
                    continue;
                }
                if (_source[_at] is '"' or '\'' or '{') {
                    char close = _source[_at] == '{' ? '}' : _source[_at];
                    int end = LastInlineClose(_at, close);
                    if (end >= 0) {
                        _at = end + 1;
                        continue;
                    }
                    if (_source[_at] == '{' &&
                        TryDataBlock(_source, _at, ref _blockSearchFrom, ref _blockSearchResult, out int blockEnd)) {
                        _at = blockEnd;
                        continue;
                    }
                }
                _at++;
            }
        }

        private bool PlausibleStatement(ReadOnlySpan<char> word, int position) {
            if (word is "title" or "accTitle" or "accDescr")
                return true;
            while (position < _source.Length) {
                if (JavaScriptWhitespace.IsSpace(_source[position])) {
                    position++;
                    continue;
                }
                if (TryYaml(_source, position, ref _yamlSearchFrom, ref _yamlSearchResult, out int end)) {
                    position = end;
                    continue;
                }
                if (_source[position..].StartsWith("%%{", StringComparison.Ordinal) && HasDirectiveName(position)) {
                    int close = _source[(position + 3)..].IndexOf("}%%", StringComparison.Ordinal);
                    if (close < 0)
                        return false;
                    position += close + 6;
                    continue;
                }
                if (_source[position..].StartsWith("%%", StringComparison.Ordinal) || _source[position..].StartsWith("//", StringComparison.Ordinal)) {
                    while (position < _source.Length && _source[position] is not ('\r' or '\n'))
                        position++;
                    continue;
                }
                if (_source[position..].StartsWith("/*", StringComparison.Ordinal)) {
                    int close = CommentEnd(position);
                    if (close < 0)
                        return false;
                    position = close + 2;
                    continue;
                }
                break;
            }
            if (position == _source.Length)
                return false;
            if (word is not ("data" or "entity"))
                return char.IsAsciiDigit(_source[position]);
            int start = position;
            if (char.IsAsciiLetter(_source[position]) || _source[position] == '_') {
                position++;
                while (position < _source.Length && (char.IsAsciiLetterOrDigit(_source[position]) || _source[position] == '_'))
                    position++;
            }
            return IsIdentifier(_source[start..position]);
        }

        private int LastInlineClose(int open, char close) {
            if (_inlineLineStart < 0 || open < _inlineLineStart || open >= _inlineLineEnd) {
                _inlineLineStart = open;
                _lastBrace = _lastDoubleQuote = _lastSingleQuote = -1;
                int position = open + 1;
                for (; position < _source.Length && _source[position] is not ('\r' or '\n' or '\u2028' or '\u2029'); position++) {
                    switch (_source[position]) {
                        case '}':
                            _lastBrace = position;
                            break;
                        case '"':
                            _lastDoubleQuote = position;
                            break;
                        case '\'':
                            _lastSingleQuote = position;
                            break;
                    }
                }
                _inlineLineEnd = position;
            }
            int last = close switch { '}' => _lastBrace, '"' => _lastDoubleQuote, _ => _lastSingleQuote };
            return last > open ? last : -1;
        }

        private int CommentEnd(int open) {
            int from = open + 2;
            if (_commentSearchFrom < 0 || from < _commentSearchFrom ||
                (_commentSearchResult >= 0 && from > _commentSearchResult)) {
                _commentSearchFrom = from;
                int relative = _source[from..].IndexOf("*/", StringComparison.Ordinal);
                _commentSearchResult = relative < 0 ? -1 : from + relative;
            }
            return _commentSearchResult;
        }

        private bool HasDirectiveName(int start) {
            int from = start + 3;
            if (_directiveSearchFrom < 0 || from < _directiveSearchFrom ||
                (_directiveSearchResult >= 0 && from > _directiveSearchResult)) {
                _directiveSearchFrom = from;
                int relative = _source[from..].IndexOf("}%%", StringComparison.Ordinal);
                _directiveSearchResult = relative < 0 ? -1 : from + relative;
            }
            int end = _directiveSearchResult;
            return end < 0 ? EventModelingPreprocessor.HasName(_source, start, lineOnly: true)
                : EventModelingPreprocessor.HasName(_source[..end], start);
        }

        private void Space() {
            while (_at < _source.Length) {
                if (JavaScriptWhitespace.IsSpace(_source[_at])) {
                    _at++;
                    continue;
                }
                if (_source[_at..].StartsWith("%%{", StringComparison.Ordinal) && HasDirectiveName(_at)) {
                    int close = _source[(_at + 3)..].IndexOf("}%%", StringComparison.Ordinal);
                    if (close < 0) {
                        // No DIRECTIVE matches, so `%%` starts a line comment (Mermaid 13 drops the rest of the text).
                        while (_at < _source.Length && _source[_at] is not ('\r' or '\n'))
                            _at++;
                        continue;
                    }
                    close += _at + 3;
                    int start = _at, key = _at + 3;
                    while (key < close && JavaScriptWhitespace.IsJsonSpace(_source[key]))
                        key++;
                    int endKey = key;
                    while (endKey < close && (char.IsAsciiLetterOrDigit(_source[endKey]) || _source[endKey] == '_'))
                        endKey++;
                    if (endKey == key) {
                        Error(start);
                        _at = close + 3;
                        return;
                    }
                    int arguments = endKey;
                    while (arguments < close && JavaScriptWhitespace.IsJsonSpace(_source[arguments]))
                        arguments++;
                    if (arguments < close && _source[arguments] == ':')
                        arguments++;
                    SourceSpan value = Trim(_source, arguments, close, json: true);
                    int slot = _document.Table<PreambleData>().Items.Add(new PreambleData {
                        Key = SourceSpan.FromBounds(key, endKey),
                        Value = value,
                        Raw = value,
                    });
                    _at = close + 3;
                    _document.AddRow(SyntaxKind.Directive, SourceSpan.FromBounds(start, _at), _diagram, slot);
                    continue;
                }
                if (TryYaml(_source, _at, ref _yamlSearchFrom, ref _yamlSearchResult, out int yamlEnd)) {
                    _at = yamlEnd;
                    continue;
                }
                if (_source[_at..].StartsWith("%%", StringComparison.Ordinal) ||
                    _source[_at..].StartsWith("//", StringComparison.Ordinal)) {
                    while (_at < _source.Length && _source[_at] is not ('\r' or '\n'))
                        _at++;
                    continue;
                }
                if (_source[_at..].StartsWith("/*", StringComparison.Ordinal)) {
                    int end = CommentEnd(_at);
                    if (end < 0)
                        break;
                    _at = end + 2;
                    continue;
                }
                break;
            }
        }

        private void ExpectedFrameId(int start) => ExpectedToken(start, _at, DiagnosticMessages.EventModelingExpectedFrameIdAtEnd.AsSpan());

        private void ExpectedStep(int start, bool expectsName) =>
            ExpectedToken(start, expectsName ? _failedWordStart : _at, (expectsName
                ? DiagnosticMessages.EventModelingExpectedNameAtEnd
                : DiagnosticMessages.EventModelingExpectedKindAtEnd).AsSpan());

        private void ExpectedToken(int start, int tokenStart, ReadOnlySpan<char> message) {
            if (tokenStart == _source.Length) {
                _document.Report(DiagnosticSeverity.Error, new SourceSpan(tokenStart, 0), DiagnosticCode.UnexpectedToken, message, default);
                return;
            }
            if (UnclosedData(tokenStart))
                return;
            int end = tokenStart;
            bool digit = char.IsAsciiDigit(_source[end]);
            bool word = false, inline = false, block = false;
            if (digit) {
                while (end < _source.Length && end - tokenStart < 3 && char.IsAsciiDigit(_source[end]))
                    end++;
            }
            else if (char.IsAsciiLetter(_source[end]) || _source[end] == '_') {
                word = true;
                do {
                    end++;
                } while (end < _source.Length && (char.IsAsciiLetterOrDigit(_source[end]) || _source[end] == '_'));
            }
            else if (_source[end] is '.' or '`') {
                end++;
            }
            else if (_source[end..].StartsWith("->>", StringComparison.Ordinal)) {
                end += 3;
            }
            else if (_source[end..].StartsWith("[[", StringComparison.Ordinal) || _source[end..].StartsWith("]]", StringComparison.Ordinal)) {
                end += 2;
            }
            else if (_source[end] is '{' or '"' or '\'') {
                int close = LastInlineClose(end, _source[end] == '{' ? '}' : _source[end]);
                if (close >= 0) {
                    inline = true;
                    end = close + 1;
                }
                else if (_source[end] == '{' && TryDataBlock(_source, end, ref _blockSearchFrom, ref _blockSearchResult, out int blockEnd)) {
                    block = true;
                    end = blockEnd;
                    if (end < _source.Length && _source[end] == '\r')
                        end++;
                    if (end < _source.Length && _source[end] == '\n')
                        end++;
                }
            }
            if (end == tokenStart) {
                if (!UnexpectedCharacters(tokenStart))
                    Error(start);
                return;
            }
            if (word)
                _failedWordStart = tokenStart;

            ReadOnlySpan<char> token = _source[tokenStart..end];
            int separator = message.IndexOf(", got the end of the text", StringComparison.Ordinal);
            ReadOnlySpan<char> prefix = message[..separator];
            bool afterDot = message.SequenceEqual(DiagnosticMessages.EventModelingExpectedNameAfterDotAtEnd);
            bool name = afterDot || message.SequenceEqual(DiagnosticMessages.EventModelingExpectedNameAtEnd);
            bool statement = message.SequenceEqual(DiagnosticMessages.EventModelingExpectedStatementAtEnd);
            ReadOnlySpan<char> displayed = JavaScriptWhitespace.TrimEnd(JavaScriptWhitespace.TrimStart(token));
            int newline = displayed.IndexOfAny('\r', '\n');
            ReadOnlySpan<char> firstLine = newline < 0 ? displayed : displayed[..newline];
            var writer = TextBufferWriter.Rent();
            try {
                writer.Write(prefix);
                writer.Write(", got `".AsSpan());
                writer.Write(firstLine[..Math.Min(firstLine.Length, 24)]);
                if (firstLine.Length > 24 || newline >= 0)
                    writer.Write('…');
                writer.Write('`');
                if (afterDot) {
                    writer.Write(DiagnosticMessages.EventModelingAfterDotHint.AsSpan());
                }
                else if (name && digit) {
                    writer.Write(DiagnosticMessages.EventModelingNameStartHint.AsSpan());
                }
                else if (name && word && !IsIdentifier(token)) {
                    writer.Write("; `".AsSpan());
                    writer.Write(token);
                    writer.Write(DiagnosticMessages.EventModelingKeywordNameEnd.AsSpan());
                }
                else if (digit && (message.SequenceEqual(DiagnosticMessages.EventModelingExpectedKindAtEnd) ||
                    message.SequenceEqual(DiagnosticMessages.EventModelingExpectedWhenOrThenAtEnd) ||
                    message.SequenceEqual(DiagnosticMessages.EventModelingExpectedThenAtEnd))) {
                    writer.Write(DiagnosticMessages.EventModelingFrameIdHint.AsSpan());
                }
                else if (inline && message.SequenceEqual(DiagnosticMessages.EventModelingExpectedBlockAtEnd)) {
                    writer.Write(DiagnosticMessages.EventModelingInlineBlockHint.AsSpan());
                }
                else if (block && message.SequenceEqual(DiagnosticMessages.EventModelingExpectedInlineDataAtEnd)) {
                    writer.Write(DiagnosticMessages.EventModelingBlockInlineHint.AsSpan());
                }
                else if (token.SequenceEqual(".") && (message.SequenceEqual(DiagnosticMessages.EventModelingExpectedWhenOrThenAtEnd) ||
                    message.SequenceEqual(DiagnosticMessages.EventModelingExpectedThenAtEnd))) {
                    writer.Write(DiagnosticMessages.EventModelingStepDotHint.AsSpan());
                }
                else if (statement && block) {
                    writer.Write(DiagnosticMessages.EventModelingStatementBlockHint.AsSpan());
                }
                else if (statement && (inline || token.SequenceEqual("->>") || token.SequenceEqual("[["))) {
                    writer.Write(DiagnosticMessages.EventModelingFramePartsHint.AsSpan());
                }
                else if (statement && token.SequenceEqual("`")) {
                    writer.Write(DiagnosticMessages.EventModelingDataTypeHint.AsSpan());
                }
                else if (statement && word && IsUppercaseKeyword(token)) {
                    writer.Write(DiagnosticMessages.EventModelingKeywordCaseHint.AsSpan());
                }

                writer.Write('.');
                // EM_TITLE, EM_ACC_TITLE and EM_ACC_DESCR start `[\t ]*`: such a token starts at the blanks before it.
                int from = tokenStart;
                if (word && TextToken(tokenStart)) {
                    while (from > 0 && _source[from - 1] is ' ' or '\t')
                        from--;
                }
                _document.Report(DiagnosticSeverity.Error, SourceSpan.FromBounds(from, end), DiagnosticCode.UnexpectedToken, writer.WrittenSpan, default);
            }
            finally {
                TextBufferWriter.Return(writer);
            }
        }

        private static bool IsUppercaseKeyword(ReadOnlySpan<char> token) {
            if (token.Length > 13)
                return false;
            Span<char> lower = stackalloc char[token.Length];
            token.ToLowerInvariant(lower);
            return !token.SequenceEqual(lower) && !IsIdentifier(lower);
        }

        private bool UnclosedData(int start) {
            char open = _source[start];
            if (open is not ('{' or '"' or '\''))
                return false;
            char close = open == '{' ? '}' : open;
            if (LastInlineClose(start, close) >= 0 ||
                (open == '{' && TryDataBlock(_source, start, ref _blockSearchFrom, ref _blockSearchResult, out _))) {
                return false;
            }

            int end = UnexpectedEnd(start);
            int position = _positions is null ? start : _positions[start];
            if (position < _lineThrough) {
                _line = 1;
                _lineThrough = 0;
            }
            while (_lineThrough < position) {
                char character = _original[_lineThrough++];
                if (character == '\r' || (character == '\n' && (_lineThrough < 2 || _original[_lineThrough - 2] != '\r')))
                    _line++;
            }
            var writer = TextBufferWriter.Rent();
            try {
                if (open == '{') {
                    writer.Write(DiagnosticMessages.EventModelingUnclosedDataStart.AsSpan());
                    writer.Write(_line);
                    writer.Write(DiagnosticMessages.EventModelingUnclosedDataEnd.AsSpan());
                }
                else {
                    writer.Write(DiagnosticMessages.EventModelingUnclosedQuoteStart.AsSpan());
                    writer.Write(open);
                    writer.Write(DiagnosticMessages.EventModelingUnclosedQuoteLine.AsSpan());
                    writer.Write(_line);
                    writer.Write(DiagnosticMessages.EventModelingUnclosedQuoteClose.AsSpan());
                    writer.Write(open);
                    writer.Write(DiagnosticMessages.EventModelingUnclosedQuoteEnd.AsSpan());
                }
                _document.Report(DiagnosticSeverity.Error, SourceSpan.FromBounds(start, end),
                    open == '{' ? DiagnosticCode.UnclosedBlock : DiagnosticCode.UnterminatedString, writer.WrittenSpan, default);
            }
            finally {
                TextBufferWriter.Return(writer);
            }
            return true;
        }

        private bool UnexpectedCharacters(int start) {
            if (StartsToken(start))
                return false;
            int end = UnexpectedEnd(start);
            ReadOnlySpan<char> token = _source[start..end];
            var writer = TextBufferWriter.Rent();
            try {
                writer.Write(DiagnosticMessages.EventModelingUnexpectedCharactersStart.AsSpan());
                writer.Write(token[..Math.Min(token.Length, 24)]);
                if (token.Length > 24)
                    writer.Write('…');
                writer.Write(DiagnosticMessages.EventModelingUnexpectedCharactersEnd.AsSpan());
                _document.Report(DiagnosticSeverity.Error, SourceSpan.FromBounds(start, end),
                    DiagnosticCode.UnexpectedToken, writer.WrittenSpan, default);
            }
            finally {
                TextBufferWriter.Return(writer);
            }
            return true;
        }

        private int UnexpectedEnd(int start) {
            int end = start + 1;
            while (end < _source.Length && !StartsToken(end))
                end++;
            return end;
        }

        private bool StartsToken(int at) {
            char character = _source[at];
            if (char.IsAsciiLetterOrDigit(character) || character == '_' || JavaScriptWhitespace.IsSpace(character) ||
                character is '.' or '`') {
                return true;
            }

            ReadOnlySpan<char> rest = _source[at..];
            if (rest.StartsWith("->>", StringComparison.Ordinal) || rest.StartsWith("[[", StringComparison.Ordinal) ||
                rest.StartsWith("]]", StringComparison.Ordinal) || rest.StartsWith("%%", StringComparison.Ordinal) ||
                rest.StartsWith("//", StringComparison.Ordinal) ||
                (rest.StartsWith("/*", StringComparison.Ordinal) && CommentEnd(at) >= 0)) {
                return true;
            }

            if (character == '-' && TryYaml(_source, at, ref _yamlSearchFrom, ref _yamlSearchResult, out _))
                return true;
            if (character is '{' or '"' or '\'') {
                char close = character == '{' ? '}' : character;
                return LastInlineClose(at, close) >= 0 ||
                    (character == '{' && TryDataBlock(_source, at, ref _blockSearchFrom, ref _blockSearchResult, out _));
            }
            return false;
        }

        private readonly void Error(int start) => _document.Error(SourceSpan.FromBounds(start, Math.Min(_source.Length, Math.Max(start + 1, _at))), DiagnosticCode.UnexpectedToken);
    }
}
