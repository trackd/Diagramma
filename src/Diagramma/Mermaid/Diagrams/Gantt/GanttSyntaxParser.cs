namespace Diagramma.Mermaid.Diagrams.Gantt;

/// <summary>
/// Gantt parser: Mermaid 13's gantt lexer (the start conditions and rule order of v12's <c>gantt.jison</c>) over the
/// <see cref="JisonText"/> view, and its statement grammar. As in Mermaid nothing is scheduled while parsing: dates and
/// durations are read once the whole chart is, with the last <c>dateFormat</c>, and a start Mermaid's schedule rejects marks
/// its task <see cref="GanttStartKind.Invalid"/> instead of failing the parse. Allocation-free once the document's tables are warm.
/// </summary>
internal ref struct GanttSyntaxParser {
    internal const long MaxDurationTicks = TimeSpan.TicksPerDay * 3660;

    private enum Kind : byte {
        Gantt, DateFormat, InclusiveEndDates, TopAxis, AxisFormat, TickInterval, Includes, Excludes, TodayMarker, Weekday, Weekend,
        Date, Title, AccTitle, AccDescr, AccValue, AccDescrMultiline, AccDescrMultilineValue, AccDescrMultilineEnd, AccDescription,
        Section, TaskText, TaskData, Colon, ClickKeyword, ClickId, ClickEnd, HrefKeyword, Href, HrefEnd, CallKeyword, CallbackName,
        CallbackEmptyArgs, CallbackArgsOpen, CallbackArgs, CallbackArgsClose, OpenDirective, Newline,
        /// <summary>jison's <c>EOF</c>: the text ended outside every start condition.</summary>
        Eof,
        /// <summary>The text ended inside a value (an open start condition): jison returned no <c>EOF</c>.</summary>
        End,
        /// <summary>Trivia: a comment or blanks.</summary>
        None,
    }

    private enum State : byte { Initial, AccTitle, AccDescr, AccDescrMultiline, Click, Href, CallbackName, CallbackArgs }

    private readonly record struct Token(Kind Kind, int Start, int End);

    /// <summary>The statement keywords with a value (<c>\s[^#\n;]+</c>) or a <c>\b</c>, in rule order.</summary>
    private static readonly (string Word, Kind Kind)[] s_valueKeywords = [
        ("dateformat", Kind.DateFormat), ("inclusiveenddates", Kind.InclusiveEndDates), ("topaxis", Kind.TopAxis),
        ("axisformat", Kind.AxisFormat), ("tickinterval", Kind.TickInterval), ("includes", Kind.Includes),
        ("excludes", Kind.Excludes), ("todaymarker", Kind.TodayMarker),
    ];

    private static readonly string[] s_weekdays = ["monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday"];
    private static readonly string[] s_tags = ["vert", "milestone", "crit", "done", "active"];
    private static readonly GanttTags[] s_tagFlags = [GanttTags.Vertical, GanttTags.Milestone, GanttTags.Critical, GanttTags.Done, GanttTags.Active];

    /// <summary>
    /// The ISO forms the JavaScript <c>Date</c> constructor reads, Mermaid's fallback for a start the format does not read, and V8's
    /// three-digit year (`202-12-01`, Mermaid #5496).
    /// </summary>
    private static readonly string[] s_scriptDates = [
        "yyyy-MM-dd", "yyyy-M-d", "yyy-M-d", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.fff", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss",
    ];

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
    private int _section;
    private int _tasks;
    private string? _dateFormat;
    private GanttDateEncoding _dateEncoding;

    private GanttSyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _n = jison.Length;
        _diagram = -1;
        _section = -1;
        _dateFormat = "yyyy-MM-dd";
    }

    internal static void Parse(MermaidDocument document) {
        var jison = JisonText.Build(document, v12Directives: false);
        try {
            var parser = new GanttSyntaxParser(document, jison);
            parser.Run();
        }
        finally {
            jison.Release();
        }
    }

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, span, parent, payload);
    }

    private readonly SourceSpan Span(int start, int end) => _jison.Span(start, end, _source.Length);

    /// <summary>The source of characters <paramref name="start"/>..<paramref name="end"/>, without the blanks around it.</summary>
    private readonly SourceSpan Trimmed(int start, int end) {
        SourceSpan span = Span(start, end);
        return SourceLines.Trim(_source, span.Start, span.End);
    }

    // ----- lexer --------------------------------------------------------------------------------------------------------------

    private readonly char At(int i) => i < _n ? _text[i] : '\0';

    private readonly int LineEnd(int i) => _text[i..].IndexOf('\n') is var at and >= 0 ? i + at : _n;

    private readonly int Until(char c, int i) => _text[i..].IndexOf(c) is var at and >= 0 ? i + at : _n;

    private readonly int Spaces(int i) {
        while (i < _n && JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    /// <summary>The end of the run of <c>[^#\n;]</c> (<c>[^\n;]</c> with <paramref name="hash"/>) from <paramref name="i"/>.</summary>
    private readonly int Values(int i, bool hash) {
        int at = hash ? _text[i.._n].IndexOfAny('\n', ';') : _text[i.._n].IndexOfAny('\n', ';', '#');
        return at < 0 ? _n : i + at;
    }

    /// <summary>Whether <paramref name="word"/> (lower case) is at <paramref name="i"/>, in any ASCII case.</summary>
    private readonly bool Literal(string word, int i) => i + word.Length <= _n && Ascii.EqualsIgnoreCase(_text.Slice(i, word.Length), word);

    /// <summary><see cref="Literal"/> followed by jison's <c>\b</c>.</summary>
    private readonly bool Keyword(string word, int i) => Literal(word, i) && !IsWord(At(i + word.Length));

    private static bool IsWord(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    private Token Emit(Kind kind, int start, int end, int next = -1) {
        _p = next < 0 ? end : next;
        return new(kind, start, end);
    }

    /// <summary>The next significant token; comments and blanks are skipped.</summary>
    private Token Next() {
        while (true) {
            if (_p >= _n)
                return new(_state == State.Initial ? Kind.Eof : Kind.End, _n, _n);
            char c = _text[_p];
            Token token = _state switch {
                State.Initial => Initial(c),
                State.AccTitle or State.AccDescr => AccValue(),
                State.AccDescrMultiline => c == '}' ? Pop(Kind.AccDescrMultilineEnd, _p, _p + 1) : Emit(Kind.AccDescrMultilineValue, _p, Until('}', _p)),
                State.Click => JavaScriptWhitespace.IsSpace(c) ? Pop(Kind.ClickEnd, _p, _p + 1) : Emit(Kind.ClickId, _p, ClickIdEnd(_p)),
                State.Href => c == '"' ? Pop(Kind.HrefEnd, _p, _p + 1) : Emit(Kind.Href, _p, Until('"', _p)),
                State.CallbackName => c == '(' ? CallbackOpen() : Emit(Kind.CallbackName, _p, Until('(', _p)),
                _ => c == ')' ? Pop(Kind.CallbackArgsClose, _p, _p + 1) : Emit(Kind.CallbackArgs, _p, Until(')', _p)),
            };
            if (token.Kind != Kind.None)
                return token;
        }
    }

    private Token Pop(Kind kind, int start, int end) {
        _state = State.Initial;
        return Emit(kind, start, end);
    }

    private Token Push(State state, Kind kind, int start, int end, int next = -1) {
        _state = state;
        return Emit(kind, start, end, next);
    }

    private readonly int ClickIdEnd(int i) {
        while (i < _n && !JavaScriptWhitespace.IsSpace(_text[i]))
            i++;
        return i;
    }

    private Token AccValue() {
        _state = State.Initial;
        return Emit(Kind.AccValue, _p, LineEnd(_p));
    }

    /// <summary><c>\([\s]*\)</c> and <c>\(</c>.</summary>
    private Token CallbackOpen() {
        int p = _p, j = Spaces(p + 1);
        return At(j) == ')' ? Pop(Kind.CallbackEmptyArgs, p, j + 1) : Push(State.CallbackArgs, Kind.CallbackArgsOpen, p, p + 1);
    }

    /// <summary>INITIAL: gantt.jison's rules in order.</summary>
    private Token Initial(char c) {
        int p = _p;
        // `%%{` begins a start condition the grammar never declares: jison throws on the next token.
        if (c == '%' && At(p + 1) == '%' && At(p + 2) == '{')
            return Emit(Kind.OpenDirective, p, LineEnd(p + 3));
        char lower = char.ToLowerInvariant(c);
        if (lower == 'a' && Acc() is { Kind: not Kind.None } acc)
            return acc;
        // `%%*[^\n]*[\n]*` takes the line breaks after a single `%` line; `[^\}]%%*[^\n]*` needs one `%` after any character.
        if (c == '%') {
            int end = LineEnd(p);
            if (At(p + 1) != '%') {
                while (At(end) == '\n')
                    end++;
            }
            return Emit(Kind.None, p, end);
        }
        if (c != '}' && At(p + 1) == '%')
            return Emit(Kind.None, p, LineEnd(p + 1));
        if (c == '\n') {
            int end = p + 1;
            while (At(end) == '\n')
                end++;
            return Emit(Kind.Newline, p, end);
        }
        if (JavaScriptWhitespace.IsSpace(c))
            return Emit(Kind.None, p, Spaces(p));
        if (Keywords(c, lower) is { Kind: not Kind.None } keyword)
            return keyword;
        if (c == ':') {
            int end = Values(p + 1, hash: false);
            return end > p + 1 ? Emit(Kind.TaskData, p, end) : Emit(Kind.Colon, p, p + 1);
        }
        int text = _text[(p + 1).._n].IndexOfAny(':', '\n');
        return Emit(Kind.TaskText, p, text < 0 ? _n : p + 1 + text);
    }

    private static readonly Token s_none = new(Kind.None, 0, 0);

    /// <summary>The keyword rules, <c>href[\s]+["]</c> to <c>section\s[^\n]+</c>.</summary>
    private Token Keywords(char c, char lower) {
        int p = _p;
        switch (lower) {
            case 'h': {
                int j = Literal("href", p) ? Spaces(p + 4) : -1;
                return j > p + 4 && At(j) == '"' ? Push(State.Href, Kind.HrefKeyword, p, j + 1) : s_none;
            }
            case 'c':
                return Opener("call", Kind.CallKeyword, State.CallbackName) is { Kind: not Kind.None } call ? call : Opener("click", Kind.ClickKeyword, State.Click);
            case 'g' when Keyword("gantt", p):
                return Emit(Kind.Gantt, p, p + 5);
        }
        foreach ((string word, Kind kind) in s_valueKeywords) {
            if (word[0] != lower)
                continue;
            if (kind is Kind.InclusiveEndDates or Kind.TopAxis) {
                if (Keyword(word, p))
                    return Emit(kind, p, p + word.Length);
                continue;
            }
            int after = p + word.Length;
            if (!Literal(word, p) || !JavaScriptWhitespace.IsSpace(At(after)))
                continue;
            int end = Values(after + 1, hash: kind == Kind.TodayMarker);
            if (end > after + 1)
                return Emit(kind, p, end);
        }
        return lower switch {
            'w' => Week(),
            >= '0' and <= '9' => IsoDate(),
            't' => Line("title", Kind.Title),
            'a' => AccDescription(),
            's' => Line("section", Kind.Section),
            _ => s_none,
        };
    }

    /// <summary><c>call[\s]+</c> and <c>click[\s]+</c>: the keyword and its blanks.</summary>
    private Token Opener(string word, Kind kind, State state) {
        int p = _p;
        if (!Literal(word, p))
            return s_none;
        int j = Spaces(p + word.Length);
        return j > p + word.Length ? Push(state, kind, p, j) : s_none;
    }

    /// <summary><c>weekday\s+&lt;day&gt;\b</c> and <c>weekend\s+(friday|saturday)\b</c>.</summary>
    private Token Week() {
        int p = _p;
        bool weekday = Literal("weekday", p);
        if (!weekday && !Literal("weekend", p))
            return s_none;
        int j = Spaces(p + 7);
        if (j == p + 7)
            return s_none;
        ReadOnlySpan<string> days = weekday ? s_weekdays : s_weekdays.AsSpan(4, 2);
        foreach (string day in days) {
            if (Keyword(day, j))
                return Emit(weekday ? Kind.Weekday : Kind.Weekend, p, j + day.Length);
        }
        return s_none;
    }

    /// <summary><c>\d\d\d\d-\d\d-\d\d\b</c>.</summary>
    private Token IsoDate() {
        int p = _p;
        for (int k = 0; k < 10; k++) {
            char c = At(p + k);
            if (k is 4 or 7 ? c != '-' : !char.IsAsciiDigit(c))
                return s_none;
        }
        return IsWord(At(p + 10)) ? s_none : Emit(Kind.Date, p, p + 10);
    }

    /// <summary><c>title\s[^\n]+</c> and <c>section\s[^\n]+</c>: one blank, which may be a line break.</summary>
    private Token Line(string word, Kind kind) {
        int p = _p, after = p + word.Length + 1;
        if (!Literal(word, p) || !JavaScriptWhitespace.IsSpace(At(after - 1)))
            return s_none;
        int end = LineEnd(Math.Min(after, _n));
        return end > after ? Emit(kind, p, end) : s_none;
    }

    /// <summary><c>accDescription\s[^#\n;]+</c>: lexed, but no rule takes it.</summary>
    private Token AccDescription() {
        int p = _p, after = p + 15;
        if (!Literal("accdescription", p) || !JavaScriptWhitespace.IsSpace(At(after - 1)))
            return s_none;
        int end = Values(Math.Min(after, _n), hash: false);
        return end > after ? Emit(Kind.AccDescription, p, end) : s_none;
    }

    /// <summary><c>accTitle\s*:\s*</c>, <c>accDescr\s*:\s*</c> and <c>accDescr\s*\{\s*</c>.</summary>
    private Token Acc() {
        int p = _p;
        bool title = Literal("acctitle", p);
        if (!title && !Literal("accdescr", p))
            return s_none;
        int j = Spaces(p + 8);
        if (At(j) == ':')
            return Push(title ? State.AccTitle : State.AccDescr, title ? Kind.AccTitle : Kind.AccDescr, p, j + 1, Spaces(j + 1));
        return title || At(j) != '{' ? s_none : Push(State.AccDescrMultiline, Kind.AccDescrMultiline, p, j + 1, Spaces(j + 1));
    }

    // ----- grammar ------------------------------------------------------------------------------------------------------------

    private void Advance() => _token = Next();

    private void Run() {
        Advance();
        _diagram = Add(SyntaxKind.GanttDiagram, SourceSpan.FromBounds(Span(_token.Start, _token.End).Start, _source.Length), 0,
            new GanttDiagramData { Keyword = Span(_token.Start, _token.End) });
        SourceSpan glued = default;
        if (_token.Kind == Kind.Gantt) {
            int keyword = _token.End;
            Advance();
            if (_token.Start == keyword && _token.Kind is not (Kind.Newline or Kind.Eof or Kind.End))
                glued = Span(_token.Start, Math.Max(_token.End, _token.Start + 1));
        }
        else {
            Fail(DiagnosticCode.ExpectedHeader);
        }

        while (_token.Kind is not (Kind.Eof or Kind.End)) {
            if (_token.Kind == Kind.Newline)
                Advance();
            else
                Statement();
        }
        if (_token.Kind == Kind.End && !_document.HasErrors)
            _document.Error(Span(_n, _n), DiagnosticCode.UnexpectedToken);
        // Deliberate (deliberate-differences.json, "header with a glued suffix"): Mermaid 13 reads text glued to the keyword as
        // content. Where that content is valid, the header is refused instead, at the glued text; where it is not, the
        // content's own error stands, at Mermaid's position.
        if (glued.Length > 0 && !_document.HasErrors)
            _document.Error(glued, DiagnosticCode.ExpectedHeader);
        Resolve();
    }

    /// <summary>Reports an error at the current token and skips to the next line.</summary>
    private void Fail(DiagnosticCode code) => Fail(code, Span(_token.Start, Math.Max(_token.End, _token.Start)));

    /// <summary>
    /// Reports an error at <paramref name="construct"/> when the current token is the end or on a later line (Mermaid's
    /// unclosed string, callback or description, and a click with no action), else at the current token.
    /// </summary>
    private void FailAt(DiagnosticCode code, Token construct) {
        if (_token.Kind is Kind.End or Kind.Eof or Kind.Newline || _text[construct.Start.._token.Start].IndexOfAny('\n', '\r') >= 0)
            Fail(code, Span(construct.Start, construct.End));
        else
            Fail(code);
    }

    private void Fail(DiagnosticCode code, SourceSpan span) {
        _document.Error(span, code);
        // A token on a later line than its statement's first starts the next statement itself.
        if (_token.Kind is Kind.End or Kind.Eof or Kind.Newline || _text[_statement.._token.Start].Contains('\n'))
            return;
        _state = State.Initial;
        _p = LineEnd(Math.Max(_p, _token.End));
        Advance();
    }

    /// <summary>jison's <c>statement</c>.</summary>
    private void Statement() {
        Token token = _token;
        _statement = token.Start;
        switch (token.Kind) {
            case Kind.TaskText:
                Task();
                return;
            case Kind.Section:
                _section = Add(SyntaxKind.GanttSection, Span(token.Start, token.End), _diagram, new GanttTextData { Text = Trimmed(token.Start + 8, token.End) });
                break;
            case Kind.Title:
                Add(SyntaxKind.Title, Span(token.Start, token.End), _diagram, new PreambleData { Value = Trimmed(token.Start + 6, token.End) });
                break;
            case Kind.DateFormat:
                DateFormat(token);
                break;
            case Kind.AxisFormat: {
                SourceSpan value = Trimmed(token.Start + 11, token.End);
                if (GanttFormats.IsAxis(_document.Text(value)))
                    Setting(token, GanttSettingKind.AxisFormat, value);
                else
                    _document.Report(DiagnosticSeverity.Warning, value, DiagnosticCode.InvalidSetting);
                break;
            }
            case Kind.Excludes:
                Excludes(token);
                break;
            case Kind.Includes:
                Setting(token, GanttSettingKind.Includes, Trimmed(token.Start + 9, token.End));
                break;
            case Kind.TickInterval:
                Setting(token, GanttSettingKind.TickInterval, Trimmed(token.Start + 13, token.End));
                break;
            case Kind.TodayMarker:
                Setting(token, GanttSettingKind.TodayMarker, Trimmed(token.Start + 12, token.End));
                break;
            case Kind.InclusiveEndDates:
                Setting(token, GanttSettingKind.InclusiveEndDates, Span(token.End, token.End));
                break;
            case Kind.TopAxis:
                Setting(token, GanttSettingKind.TopAxis, Span(token.End, token.End));
                break;
            case Kind.Weekday or Kind.Weekend:
                Setting(token, token.Kind == Kind.Weekday ? GanttSettingKind.Weekday : GanttSettingKind.Weekend, Trimmed(token.Start + 7, token.End));
                break;
            case Kind.ClickKeyword:
                Click();
                return;
            case Kind.AccTitle or Kind.AccDescr: {
                Advance();
                if (_token.Kind != Kind.AccValue) {
                    Fail(DiagnosticCode.UnexpectedToken);
                    return;
                }
                SourceSpan value = Trimmed(_token.Start, _token.End);
                Preamble.AddAccessible(_document, token.Kind == Kind.AccTitle, Span(token.Start, token.End).Start, Span(_token.Start, _token.End).End, value, false);
                break;
            }
            case Kind.AccDescrMultiline: {
                Advance();
                Token value = _token;
                if (value.Kind == Kind.AccDescrMultilineValue)
                    Advance();
                if (_token.Kind != Kind.AccDescrMultilineEnd) {
                    // Never closed: Mermaid's UNCLOSED_DESCRIPTION, at the `accDescr {`.
                    FailAt(DiagnosticCode.UnexpectedToken, token);
                    return;
                }
                if (value.Kind == Kind.AccDescrMultilineValue)
                    Preamble.AddAccessible(_document, false, Span(token.Start, token.End).Start, Span(_token.Start, _token.End).End, Trimmed(value.Start, value.End), true);
                break;
            }
            case Kind.OpenDirective:
                Fail(DiagnosticCode.InvalidDirective);
                return;
            default:
                Fail(token.Kind == Kind.Gantt ? DiagnosticCode.UnexpectedToken : DiagnosticCode.InvalidTask);
                return;
        }
        Advance();
    }

    private readonly int Setting(Token token, GanttSettingKind kind, SourceSpan value, string? format = null, GanttDateEncoding encoding = GanttDateEncoding.Calendar)
        => Add(SyntaxKind.GanttSetting, Span(token.Start, token.End), _diagram, new GanttSettingData { Kind = kind, Value = value, Format = format, DateEncoding = encoding });

    /// <summary><c>dateFormat</c>: the last one reads every date of the chart, as in Mermaid.</summary>
    private void DateFormat(Token token) {
        SourceSpan value = Trimmed(token.Start + 11, token.End);
        ReadOnlySpan<char> text = _document.Text(value);
        GanttDateEncoding encoding = text switch {
            "X" => GanttDateEncoding.UnixSeconds,
            "x" => GanttDateEncoding.UnixMilliseconds,
            _ => GanttDateEncoding.Calendar,
        };
        string? format = encoding == GanttDateEncoding.Calendar ? DateFormat(text) : string.Empty;
        if (format is null)
            _document.Report(DiagnosticSeverity.Warning, value, DiagnosticCode.InvalidSetting);
        (_dateFormat, _dateEncoding) = (format, encoding);
        Setting(token, GanttSettingKind.DateFormat, value, format, encoding);
    }

    internal static string? DateFormat(ReadOnlySpan<char> value) => value switch {
        "YYYY-MM-DD" => "yyyy-MM-dd",
        "YYYY-MM-DD HH:mm" => "yyyy-MM-dd HH:mm",
        "YYYY-MM-DD HH:mm:ss" => "yyyy-MM-dd HH:mm:ss",
        "YYYY-MM-DDTHH:mm:ss" => "yyyy-MM-dd'T'HH:mm:ss",
        "DD/MM/YYYY" => "dd/MM/yyyy",
        "DD-MM-YYYY" => "dd-MM-yyyy",
        "MM/DD/YYYY" => "MM/dd/yyyy",
        _ => GanttFormats.Date(value),
    };

    /// <summary><c>excludes</c>: its items, split on blanks and commas as Mermaid's <c>mergeTokens</c> splits them; an item Mermaid never matches is left out.</summary>
    private void Excludes(Token token) {
        SourceSpan list = Trimmed(token.Start + 9, token.End);
        int row = Setting(token, GanttSettingKind.Excludes, list);
        ReadOnlySpan<char> text = _document.Text(list);
        int at = 0;
        while (at < text.Length) {
            int end = text[at..].IndexOfAny(", \t") is var stop and >= 0 ? at + stop : text.Length;
            if (end > at) {
                ReadOnlySpan<char> item = text[at..end];
                var span = new SourceSpan(list.Start + at, end - at);
                GanttExclusionData? data = Ascii.EqualsIgnoreCase(item, "weekends") ? new() { Kind = GanttExclusionKind.Weekends }
                    : Day(item) is { } day ? new() { Kind = GanttExclusionKind.Day, Day = day }
                    : char.IsAsciiDigit(item[0]) ? new() { Kind = GanttExclusionKind.Date } // read once the last dateFormat is known
                    : null;
                if (data is { } exclusion)
                    Add(SyntaxKind.GanttExclusion, span, row, exclusion);
                else
                    _document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.InvalidValue);
            }
            at = end + 1;
        }
    }

    /// <summary>A weekday by its English name, in any case.</summary>
    private static DayOfWeek? Day(ReadOnlySpan<char> value) {
        for (int day = 0; day < s_weekdays.Length; day++) {
            if (Ascii.EqualsIgnoreCase(value, s_weekdays[day]))
                return (DayOfWeek)((day + 1) % 7);
        }
        return null;
    }

    /// <summary><c>taskTxt taskData</c>: the data split on <c>,</c>, the leading tags taken off, then an id, a start and an end.</summary>
    private void Task() {
        Token text = _token;
        Advance();
        if (_token.Kind != Kind.TaskData) {
            // Mermaid reports a colon with no data at the colon, a keyword that lost its value (`title` alone) after it, and
            // other text at its start.
            SourceSpan taskText = Trimmed(text.Start, text.End);
            int failAt = _token.Kind == Kind.Colon ? Math.Max(Span(_token.Start, _token.End).Start, taskText.Start)
                : _document.Text(taskText) is "title" or "section" or "dateFormat" or "axisFormat" or "tickInterval" or "includes"
                    or "excludes" or "todayMarker" or "weekday" ? taskText.End : taskText.Start;
            Fail(DiagnosticCode.InvalidTask, SourceSpan.FromBounds(failAt, Math.Max(failAt, taskText.End)));
            return;
        }
        Token data = _token;
        var span = SourceSpan.FromBounds(Span(text.Start, text.End).Start, Span(data.Start, data.End).End);
        SourceSpan fields = Span(data.Start + 1, data.End);
        var task = new GanttTaskData { Label = Trimmed(text.Start, text.End) };
        SourceSpan first = default, second = default, third = default;
        int count = 0;
        bool tags = true;
        ReadOnlySpan<char> written = _document.Text(fields);
        for (int at = 0; at <= written.Length;) {
            int end = written[at..].IndexOf(',') is var comma and >= 0 ? at + comma : written.Length;
            SourceSpan field = SourceLines.Trim(_source, fields.Start + at, fields.Start + end);
            at = end + 1;
            // Tags lead the fields, in any order; a tag word after a field is the field itself.
            if (tags && Tag(_document.Text(field)) is var tag and >= 0) {
                task.Tags |= s_tagFlags[tag];
                continue;
            }
            tags = false;
            (first, second, third) = (second, third, field);
            count++;
        }
        if (count == 0) {
            // Mermaid's addTask throws when only tags are written.
            Fail(DiagnosticCode.InvalidTask, Span(data.Start, data.End));
            return;
        }
        task.End = third;
        task.EndKind = GanttEndKind.Duration;
        if (count >= 2) {
            task.Start = second;
            task.StartKind = _document.Text(second).StartsWith("after ") ? GanttStartKind.After : GanttStartKind.Date;
        }
        if (count > 3)
            task.StartKind = GanttStartKind.Invalid;
        else if (count == 3)
            task.Id = first;
        if (_document.Text(third).StartsWith("until "))
            task.EndKind = GanttEndKind.Until;
        task.Ordinal = _tasks++;
        int row = Add(SyntaxKind.GanttTask, span, _section >= 0 ? _section : _diagram, task);
        if (count == 3)
            _document.AddOrUpdateId(first, row);
        if (task.StartKind == GanttStartKind.After)
            References(second.Start + 6, second.End, row);
        if (task.EndKind == GanttEndKind.Until)
            References(third.Start + 6, third.End, row, flags: 1);
        if (_section >= 0) {
            ref SyntaxRow section = ref _document.Row(_section);
            section.Span = SourceSpan.FromBounds(section.Span.Start, span.End);
        }
        Advance();
    }

    private static int Tag(ReadOnlySpan<char> word) {
        for (int tag = 0; tag < s_tags.Length; tag++) {
            if (word.SequenceEqual(s_tags[tag]))
                return tag;
        }
        return -1;
    }

    /// <summary>The space-separated ids after <c>after</c> or <c>until</c>.</summary>
    private readonly void References(int start, int end, int parent, byte flags = 0) {
        int at = start;
        while (at < end) {
            int space = _source[at..end].IndexOf(' ');
            int stop = space < 0 ? end : at + space;
            if (stop > at)
                _document.Row(_document.AddRow(SyntaxKind.GanttReference, SourceSpan.FromBounds(at, stop), parent)).Flags = flags;
            at = stop + 1;
        }
    }

    /// <summary><c>click &lt;ids&gt;</c>, then <c>call &lt;fn&gt;(&lt;args&gt;)</c> and/or <c>href "&lt;url&gt;"</c>, either first.</summary>
    private void Click() {
        Token click = _token;
        int start = _token.Start;
        Advance();
        if (_token.Kind != Kind.ClickId || _token.End == _token.Start) {
            Fail(DiagnosticCode.InvalidClick);
            return;
        }
        var data = new ClickData { Target = Span(_token.Start, _token.End), Node = -1 };
        Advance();
        if (_token.Kind == Kind.ClickEnd)
            Advance();
        bool link = false, call = false;
        int end = _token.Start, linkEnd = 0, callEnd = 0;
        ClickData callData = data;
        while (_token.Kind is Kind.HrefKeyword or Kind.CallKeyword && !(_token.Kind == Kind.HrefKeyword ? link : call)) {
            Token keyword = _token;
            if (_token.Kind == Kind.HrefKeyword) {
                Advance();
                if (_token.Kind != Kind.Href) {
                    // An unclosed link is reported at its `href`; one with no quote is no action, reported at `click`.
                    if (_text[keyword.End..].TrimStart(' ').StartsWith('"'))
                        FailAt(DiagnosticCode.InvalidClick, keyword);
                    else
                        Fail(DiagnosticCode.InvalidClick, Span(click.Start, click.End));
                    return;
                }
                SourceSpan url = Span(_token.Start, _token.End);
                Advance();
                if (_token.Kind != Kind.HrefEnd) {
                    FailAt(DiagnosticCode.InvalidClick, keyword);
                    return;
                }
                (data.Action, data.Value, data.Arguments, data.HasArguments, link, linkEnd) = (ClickAction.Link, url, default, false, true, _token.End);
            }
            else {
                Advance();
                if (_token.Kind != Kind.CallbackName) {
                    FailAt(DiagnosticCode.InvalidClick, keyword);
                    return;
                }
                SourceSpan name = Trimmed(_token.Start, _token.End);
                Advance();
                SourceSpan arguments = default;
                if (_token.Kind == Kind.CallbackArgsOpen) {
                    Token open = _token;
                    Advance();
                    arguments = Span(_token.Start, _token.End);
                    Advance();
                    if (_token.Kind != Kind.CallbackArgsClose) {
                        FailAt(DiagnosticCode.InvalidClick, open);
                        return;
                    }
                }
                else if (_token.Kind != Kind.CallbackEmptyArgs) {
                    FailAt(DiagnosticCode.InvalidClick, keyword);
                    return;
                }
                (call, callEnd) = (true, _token.End);
                (callData.Action, callData.Value, callData.Arguments, callData.HasArguments) = (ClickAction.Callback, name, arguments, !arguments.IsEmpty);
            }
            end = _token.End;
            Advance();
        }
        if (!link && !call) {
            // Mermaid expects an action and reports the `click` that has none.
            Fail(DiagnosticCode.InvalidClick, Span(click.Start, click.End));
            return;
        }
        // A click with both a link and a callback does both (Mermaid 13 keeps its href and its call): one Click each, from
        // the `click` to the end of its action.
        data.Node = callData.Node = _document.FindId(_document.Text(data.Target));
        if (call)
            Add(SyntaxKind.Click, Span(start, link ? callEnd : end), _diagram, callData);
        if (link)
            Add(SyntaxKind.Click, Span(start, call ? linkEnd : end), _diagram, data);
    }

    // ----- values -------------------------------------------------------------------------------------------------------------

    /// <summary>Reads every task's dates and duration, and the excluded dates, with the last <c>dateFormat</c>.</summary>
    private readonly void Resolve() {
        for (int row = 1; row < _document.NodeCount; row++) {
            ref SyntaxRow current = ref _document.Row(row);
            if (current.Kind == SyntaxKind.GanttExclusion) {
                ref GanttExclusionData exclusion = ref _document.Table<GanttExclusionData>().Items[current.Payload];
                // A day written in the format or as YYYY-MM-DD.
                if (exclusion.Kind == GanttExclusionKind.Date && !TryDate(_document.Text(current.Span), out exclusion.Date, out exclusion.Missing)
                    && !DateTime.TryParseExact(_document.Text(current.Span), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out exclusion.Date)) {
                    _document.Report(DiagnosticSeverity.Warning, current.Span, DiagnosticCode.InvalidValue);
                }

                continue;
            }
            if (current.Kind != SyntaxKind.GanttTask)
                continue;
            ref GanttTaskData task = ref _document.Table<GanttTaskData>().Items[current.Payload];
            if (task.StartKind == GanttStartKind.Date && !TryStart(_document.Text(task.Start), out task.StartDate, out task.StartMissing)) {
                task.StartKind = GanttStartKind.Invalid;
                _document.Report(DiagnosticSeverity.Warning, task.Start, DiagnosticCode.InvalidDate);
            }
            if (task.EndKind == GanttEndKind.Until)
                continue;
            ReadOnlySpan<char> end = _document.Text(task.End);
            if (TryDate(end, out task.EndDate, out task.EndMissing)) {
                task.EndKind = GanttEndKind.Date;
            }
            else if (!Duration(end, out task.Duration, out task.Months)) {
                // Mermaid ends a task whose end it cannot read where it starts.
                _document.Report(DiagnosticSeverity.Warning, task.End, DiagnosticCode.InvalidDate);
                (task.Duration, task.Months) = (0, 0);
            }
        }
    }

    /// <summary>A date in the format; parts it does not read are named in <paramref name="missing"/>, never read from the clock.</summary>
    private readonly bool TryDate(ReadOnlySpan<char> text, out DateTime date, out GanttDateParts missing) {
        (date, missing) = (default, GanttDateParts.None);
        if (_dateFormat is { } format && GanttFormats.TryDate(text, format, _dateEncoding, out date, out missing))
            return true;
        missing = GanttDateParts.None;
        return false;
    }

    /// <summary>A start as Mermaid reads it: in the format, else as the JavaScript <c>Date</c> constructor reads it.</summary>
    private readonly bool TryStart(ReadOnlySpan<char> text, out DateTime date, out GanttDateParts missing) {
        if (TryDate(text, out date, out missing))
            return true;
        missing = GanttDateParts.None;
        return DateTime.TryParseExact(text, s_scriptDates, CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
            || (_dateEncoding == GanttDateEncoding.Calendar && _dateFormat is { } format
                && GanttFormats.TryExact(text, GanttFormats.Loose(format), out date, out missing));
    }

    /// <summary>
    /// A duration as Mermaid reads it (<c>^\d+(\.\d+)?(M|d|h|m|s|w|y|ms)$</c>), up to 3660 days. Days and weeks are whole
    /// days, rounded half up as Mermaid's <c>addDays</c> rounds them; months and years are calendar steps, given in
    /// <paramref name="months"/> (truncated, as <c>setMonth</c> and <c>setFullYear</c> truncate them) with no ticks.
    /// </summary>
    internal static bool Duration(ReadOnlySpan<char> text, out long ticks, out int months) {
        ticks = 0;
        months = 0;
        int suffix = text.EndsWith("ms") ? 2 : 1;
        if (text.Length <= suffix)
            return false;
        ReadOnlySpan<char> number = text[..^suffix];
        int dot = number.IndexOf('.');
        if (!Digits(dot < 0 ? number : number[..dot]) || (dot >= 0 && !Digits(number[(dot + 1)..]))
            || !double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value)) {
            return false;
        }

        switch (text[^suffix..]) {
            case "M" or "y": {
                double count = Math.Truncate(value) * (text[^1] == 'y' ? 12 : 1);
                if (count > MaxDurationTicks / (TimeSpan.TicksPerDay * 30))
                    return false;
                months = (int)count;
                return true;
            }
            case "d" or "w": {
                double days = Math.Floor((value * (text[^1] == 'w' ? 7 : 1)) + 0.5);
                if (days * TimeSpan.TicksPerDay > MaxDurationTicks)
                    return false;
                ticks = (long)days * TimeSpan.TicksPerDay;
                return true;
            }
        }
        long unit = text[^suffix..] switch {
            "ms" => TimeSpan.TicksPerMillisecond,
            "s" => TimeSpan.TicksPerSecond,
            "m" => TimeSpan.TicksPerMinute,
            "h" => TimeSpan.TicksPerHour,
            _ => 0,
        };
        if (unit == 0 || value * unit > MaxDurationTicks)
            return false;
        ticks = (long)Math.Round(value * unit);
        return true;

        static bool Digits(ReadOnlySpan<char> part) {
            return !part.IsEmpty && !part.ContainsAnyExcept(MermaidText.Digits);
        }
    }
}
