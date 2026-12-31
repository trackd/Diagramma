namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>Source-backed beta grammar, with iterative body/recovery frames and deferred endpoint binding.</summary>
internal ref struct C4BetaSyntaxParser {
    private readonly MermaidDocument _document;
    private readonly ReadOnlySpan<char> _source;
    private PooledBuffer<Frame> _frames;
    private int _diagram, _parent, _at, _end;
    private bool _failed;

    private struct Frame {
        public int Owner, Parent;
    }

    private C4BetaSyntaxParser(MermaidDocument document) {
        _document = document;
        _source = document.SourceText;
        _diagram = _parent = -1;
    }

    internal static bool IsHeader(ReadOnlySpan<char> text) => text.StartsWith("c4-beta")
        && (text.Length == 7 || !(WordCharacter(text[7]) || text[7] == '-'));

    internal static bool IsBeta(MermaidDocument document) {
        foreach (SyntaxNode child in document.Root.Children()) {
            if (child.Kind == SyntaxKind.C4BetaDiagram)
                return true;
            if (child.Kind == SyntaxKind.C4Diagram)
                return false;
        }
        return false;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new C4BetaSyntaxParser(document);
        try {
            parser.Run();
        }
        finally {
            parser._frames.Release();
        }
    }

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct =>
        _document.AddRow(kind, span, parent, _document.Table<T>().Items.Add(data));

    private readonly ref T Data<T>(int row) where T : struct => ref _document.Table<T>().Items[_document.Row(row).Payload];

    private bool Fail(SourceSpan span, DiagnosticCode code = DiagnosticCode.UnexpectedToken) {
        if (!_failed)
            _document.Error(span, code);
        _failed = true;
        return false;
    }

    private readonly SourceSpan Here => new(_at, _at < _end ? 1 : 0);

    private void Run() {
        int next = _document.BodyStart;
        while (next <= _source.Length) {
            int start = next;
            int newline = _source[start..].IndexOfAny('\r', '\n');
            int end = newline < 0 ? _source.Length : start + newline;
            next = end + 1;
            if (end < _source.Length && _source[end] == '\r' && next < _source.Length && _source[next] == '\n')
                next++;
            while (start < end && (_diagram < 0 ? JavaScriptWhitespace.IsSpace(_source[start]) : Blank(_source[start])))
                start++;
            if (start == end || _source[start..end].StartsWith("%%"))
                continue;
            if (_frames.Count == 0 && Preamble.TryStatement(_document, start, ref next, eventModelingWhitespace: true))
                continue;
            end = CommentEnd(start, end);
            while (end > start && Blank(_source[end - 1]))
                end--;
            if (start == end)
                continue;
            (_at, _end, _failed) = (start, end, false);
            if (_diagram < 0) {
                Header(start);
                continue;
            }
            int depth = _frames.Count;
            Statement(start);
            if (_failed && _frames.Count == depth && _source[end - 1] == '{')
                _frames.Add(new Frame { Owner = -1, Parent = _parent });
        }
        if (_diagram < 0) {
            _document.Error(default, DiagnosticCode.ExpectedHeader);
            return;
        }
        foreach (Frame frame in _frames.Span) {
            if (frame.Owner >= 0)
                _document.Error(Data<C4BetaElementData>(frame.Owner).Id, DiagnosticCode.UnclosedBlock);
        }

        Validate();
    }

    private readonly int CommentEnd(int start, int end) {
        char quote = '\0';
        bool title = _source[start..end].StartsWith("title") && (end - start == 5 || Blank(_source[start + 5]));
        for (int i = start; i < end; i++) {
            char value = _source[i];
            if (!title && quote != '\0') {
                if (value == '\\')
                    i++;
                else if (value == quote)
                    quote = '\0';
            }
            else if (!title && value is '\'' or '"') {
                quote = value;
            }
            else if (value == '%' && i + 1 < end && _source[i + 1] == '%') {
                return i;
            }
        }
        return end;
    }

    private void Header(int start) {
        _at = Math.Min(start + 7, _end);
        SourceSpan kindSpan = default;
        C4DiagramKind kind = C4DiagramKind.Context;
        Space();
        if (_at < _end && Word(out kindSpan)) {
            kind = _document.Text(kindSpan) switch {
                "context" => C4DiagramKind.Context,
                "container" => C4DiagramKind.Container,
                "component" => C4DiagramKind.Component,
                "dynamic" => C4DiagramKind.Dynamic,
                "deployment" => C4DiagramKind.Deployment,
                _ => (C4DiagramKind)byte.MaxValue,
            };
            if (kind == (C4DiagramKind)byte.MaxValue) {
                Fail(kindSpan, DiagnosticCode.InvalidSetting);
                kind = C4DiagramKind.Context;
            }
        }
        _diagram = Add(SyntaxKind.C4BetaDiagram, SourceSpan.FromBounds(start, _source.Length), 0,
            new C4BetaDiagramData { Keyword = new(start, Math.Min(7, _end - start)), KindSpan = kindSpan, Kind = kind });
        _parent = _diagram;
        End();
    }

    private void Statement(int start) {
        if (Take('}')) {
            if (_frames.Count == 0) {
                Fail(new(start, 1), DiagnosticCode.UnmatchedEnd);
                return;
            }
            Frame frame = _frames[_frames.Count - 1];
            _frames.RemoveLast();
            if (frame.Owner >= 0) {
                _document.Row(frame.Owner).Span = SourceSpan.FromBounds(_document.Row(frame.Owner).Span.Start, _at);
                Data<C4BetaElementData>(frame.Owner).IsClosed = true;
            }
            _parent = frame.Parent;
            End();
            return;
        }
        if (!Word(out SourceSpan first))
            return;
        int afterWord = _at;
        Space();
        bool relation = Arrow(out _, out _, consume: false) || (Digits(_document.Text(first)) && _at < _end && _source[_at] == ':');
        C4BetaElementKind? kind = ElementKind(_document.Text(first));
        if (_frames.Count > 0) {
            if (kind.HasValue && !relation)
                Element(start, first, kind.Value);
            else
                Fail(first);
            return;
        }
        if (relation) {
            Relation(start, first);
            return;
        }
        if (kind.HasValue) {
            Element(start, first, kind.Value);
            return;
        }
        switch (_document.Text(first)) {
            case "title":
                ReadOnlySpan<char> titleTail = JavaScriptWhitespace.TrimStart(_source[afterWord.._end]);
                ReadOnlySpan<char> title = JavaScriptWhitespace.TrimEnd(titleTail);
                int titleStart = _end - titleTail.Length;
                Add(SyntaxKind.Title, new(start, _end - start), _diagram, new PreambleData { Value = new(titleStart, title.Length) });
                break;
            case "direction":
                Direction(start);
                break;
            case "legend":
                Legend(start);
                break;
            case "style":
                Style(start);
                break;
            default:
                Fail(first);
                break;
        }
    }

    private void Element(int start, SourceSpan kindSpan, C4BetaElementKind kind) {
        var data = new C4BetaElementData { Kind = kind, KindSpan = kindSpan };
        if (!Identifier(out data.Id) || !Quoted(out data.Name))
            return;
        Space();
        if (IsQuote && !Quoted(out data.Description))
            return;
        Space();
        if (IsQuote && !Quoted(out data.Technology))
            return;
        Space();
        int saved = _at;
        if (_at < _end && WordAt(_at, out int end) && _source[_at..end] is "instances") {
            _at = end;
            if (!Quoted(out data.Instances))
                return;
        }
        else {
            _at = saved;
        }

        Space();
        int tags = _at;
        if (!Tags(-1))
            return;
        int tagsEnd = _at;
        data.HasBody = Take('{');
        data.IsClosed = !data.HasBody;
        if (data.HasBody && Take('}'))
            data.IsClosed = true;
        int row = Add(SyntaxKind.C4BetaElement, new(start, _end - start), _parent, data);
        int final = _at;
        _at = tags;
        _end = tagsEnd;
        _ = Tags(row);
        _end = start + _document.Row(row).Span.Length;
        _at = final;
        int existing = _document.FindId(_document.Text(data.Id));
        if (existing < 0) {
            _document.AddId(data.Id, row);
        }
        else {
            _document.Report(DiagnosticSeverity.Error, data.Id, DiagnosticCode.DuplicateIdentifier,
                "This element id is already declared; every C4 beta element needs its own id.".AsSpan(),
                new[] { new DiagnosticRelatedInformation(Data<C4BetaElementData>(existing).Id, "First declared here.") });
        }
        if (!End())
            return;
        if (data.HasBody && !data.IsClosed) {
            _frames.Add(new Frame { Owner = row, Parent = _parent });
            _parent = row;
        }
    }

    private void Relation(int start, SourceSpan first) {
        var data = new C4BetaRelationData();
        if (Digits(_document.Text(first)) && Take(':')) {
            data.Step = first;
            _ = double.TryParse(_document.Text(first), NumberStyles.None, CultureInfo.InvariantCulture, out data.StepValue);
            if (!Identifier(out first))
                return;
        }
        else if (Reserved(_document.Text(first))) {
            Fail(first, DiagnosticCode.ReservedIdentifier);
            return;
        }
        data.Left = first;
        if (!Arrow(out data.Arrow, out data.Kind, consume: true)) {
            Fail(Here, DiagnosticCode.InvalidEdge);
            return;
        }
        if (!Identifier(out data.Right))
            return;
        Space();
        if (!_source[_at.._end].StartsWith(":::") && Take(':')) {
            if (!Quoted(out data.Description))
                return;
            Space();
            if (IsQuote && !Quoted(out data.Technology))
                return;
        }
        Space();
        int tags = _at;
        if (!Tags(-1))
            return;
        int row = Add(SyntaxKind.C4BetaRelation, new(start, _end - start), _diagram, data);
        int final = _at;
        _at = tags;
        _ = Tags(row);
        _at = final;
        End();
    }

    private void Direction(int start) {
        if (!Word(out SourceSpan span))
            return;
        DiagramDirection? value = _document.Text(span) switch {
            "TB" => DiagramDirection.TopToBottom,
            "BT" => DiagramDirection.BottomToTop,
            "LR" => DiagramDirection.LeftToRight,
            "RL" => DiagramDirection.RightToLeft,
            _ => null,
        };
        if (!value.HasValue) {
            Fail(span, DiagnosticCode.InvalidDirection);
            return;
        }
        Add(SyntaxKind.C4BetaDirection, new(start, _end - start), _diagram, new C4BetaDirectionData { Direction = span, Value = value.Value });
        End();
    }

    private void Legend(int start) {
        if (!Word(out SourceSpan span))
            return;
        ReadOnlySpan<char> value = _document.Text(span);
        if (value is not ("on" or "off")) {
            Fail(span, DiagnosticCode.InvalidSetting);
            return;
        }
        Add(SyntaxKind.C4BetaLegend, new(start, _end - start), _diagram, new C4BetaLegendData { Value = span, Visible = value is "on" });
        End();
    }

    private void Style(int start) {
        if (!Identifier(out SourceSpan target))
            return;
        int row = Add(SyntaxKind.C4BetaStyle, new(start, _end - start), _diagram, new C4BetaStyleData { Target = target, IsValid = true });
        do {
            if (!Identifier(out SourceSpan key) || !Take(':')) {
                Data<C4BetaStyleData>(row).IsValid = false;
                Fail(Here, DiagnosticCode.InvalidStyle);
                return;
            }
            if (!StyleValue(out SourceSpan span, out bool readable)) {
                Data<C4BetaStyleData>(row).IsValid = false;
                return;
            }
            C4BetaStylePropertyKind kind = _document.Text(key) switch {
                "fill" => C4BetaStylePropertyKind.Fill,
                "stroke" => C4BetaStylePropertyKind.Stroke,
                "color" => C4BetaStylePropertyKind.Color,
                "line" => C4BetaStylePropertyKind.Line,
                "shape" => C4BetaStylePropertyKind.Shape,
                _ => C4BetaStylePropertyKind.Unknown,
            };
            Add(SyntaxKind.C4BetaStyleEntry, SourceSpan.FromBounds(key.Start, span.End), row, new C4BetaStyleEntryData { Key = key, Value = span, Kind = kind });
            ReadOnlySpan<char> text = _document.Text(span);
            if (!readable) {
                Data<C4BetaStyleData>(row).IsValid = false;
                _document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.C4BetaStyleIgnored);
                return;
            }
            if (!readable || kind == C4BetaStylePropertyKind.Unknown
                || (kind == C4BetaStylePropertyKind.Line && text is not ("solid" or "dashed" or "dotted"))
                || (kind == C4BetaStylePropertyKind.Shape && text is not "cylinder")) {
                _document.Report(DiagnosticSeverity.Warning, kind == C4BetaStylePropertyKind.Unknown ? key : span, DiagnosticCode.C4BetaStyleIgnored);
            }
        } while (Take(','));
        End();
    }

    private bool StyleValue(out SourceSpan span, out bool readable) {
        Space();
        int start = _at;
        span = default;
        readable = true;
        if (start == _end || IsQuote)
            return Fail(Here, DiagnosticCode.InvalidStyle);
        if (_source[_at] == '#') {
            _at++;
            while (_at < _end && char.IsAsciiHexDigit(_source[_at]))
                _at++;
            readable = _at - start is 4 or 5 or 7 or 9;
            if (_at < _end && WordCharacter(_source[_at])) {
                readable = false;
                while (_at < _end && (WordCharacter(_source[_at]) || _source[_at] == '-'))
                    _at++;
            }
        }
        else if (WordAt(start, out int end)) {
            _at = end;
            if (Reserved(_source[start..end]))
                return Fail(new(start, end - start), DiagnosticCode.ReservedIdentifier);
            if (_at < _end && _source[_at] == '(') {
                readable = _source[start..end] is "rgb" or "rgba" or "hsl" or "hsla";
                _at++;
                while (_at < _end && _source[_at] != ')') {
                    if (_source[_at] == '(')
                        readable = false;
                    _at++;
                }
                if (_at < _end)
                    _at++;
                else
                    readable = false;
            }
            else if (_at < _end && !Blank(_source[_at]) && _source[_at] is not (',' or ':' or '{' or '}' or '\'' or '"')
                && !WordCharacter(_source[_at]) && _source[_at] != '#') {
                readable = false;
                while (_at < _end && _source[_at] != ',')
                    _at++;
            }
        }
        else {
            readable = false;
            while (_at < _end && _source[_at] != ',')
                _at++;
        }
        span = new(start, _at - start);
        return true;
    }

    private readonly void Validate() {
        for (int row = 1; row < _document.NodeCount; row++) {
            if (_document.Row(row).Kind == SyntaxKind.C4BetaElement) {
                ref C4BetaElementData data = ref Data<C4BetaElementData>(row);
                if (data.Kind is C4BetaElementKind.Person or C4BetaElementKind.SoftwareSystem && data.Technology.Length > 2)
                    _document.Report(DiagnosticSeverity.Warning, C4BetaText.Inner(_document, data.Technology), DiagnosticCode.C4BetaFieldIgnored);
                if (data.Kind != C4BetaElementKind.DeploymentNode && data.Instances.Start > 0)
                    _document.Report(DiagnosticSeverity.Warning, C4BetaText.Inner(_document, data.Instances), DiagnosticCode.C4BetaFieldIgnored);
            }
            else if (_document.Row(row).Kind == SyntaxKind.C4BetaRelation) {
                ref C4BetaRelationData data = ref Data<C4BetaRelationData>(row);
                if (_document.FindId(_document.Text(data.Left)) < 0)
                    _document.Error(data.Left, DiagnosticCode.InvalidEdge);
                if (_document.FindId(_document.Text(data.Right)) < 0)
                    _document.Error(data.Right, DiagnosticCode.InvalidEdge);
                if (data.Step.Start > 0 && Data<C4BetaDiagramData>(_diagram).Kind != C4DiagramKind.Dynamic)
                    _document.Report(DiagnosticSeverity.Warning, data.Step, DiagnosticCode.C4BetaStepIgnored);
            }
        }
    }

    private bool Tags(int owner) {
        while (true) {
            Space();
            if (!_source[_at.._end].StartsWith(":::"))
                return true;
            int start = _at;
            _at += 3;
            int name = _at;
            if (!WordAt(_at, out int end))
                return Fail(Here, DiagnosticCode.InvalidIdentifier);
            _at = end;
            if (owner >= 0)
                Add(SyntaxKind.C4BetaTag, new(start, end - start), owner, new C4BetaTagData { Name = new(name, end - name) });
        }
    }

    private bool Quoted(out SourceSpan span) {
        Space();
        int start = _at;
        span = default;
        if (!IsQuote)
            return Fail(Here, DiagnosticCode.InvalidLabelText);
        char quote = _source[_at++];
        while (_at < _end) {
            char value = _source[_at++];
            if (value is '\u2028' or '\u2029')
                break;
            if (value == quote) {
                span = new(start, _at - start);
                return true;
            }
            if (value == '\\')
                _at++;
        }
        _at = _end;
        return Fail(new(start, _end - start), DiagnosticCode.UnterminatedString);
    }

    private readonly bool IsQuote => _at < _end && _source[_at] is '\'' or '"';

    private bool Identifier(out SourceSpan span) {
        if (!Word(out span))
            return false;
        return !Reserved(_document.Text(span)) || Fail(span, DiagnosticCode.ReservedIdentifier);
    }

    private bool Word(out SourceSpan span) {
        Space();
        int start = _at;
        span = default;
        if (!WordAt(start, out int end))
            return Fail(Here, DiagnosticCode.InvalidIdentifier);
        _at = end;
        span = new(start, end - start);
        return true;
    }

    private readonly bool WordAt(int start, out int end) {
        end = start;
        while (end < _end) {
            char value = _source[end];
            if (WordCharacter(value))
                end++;
            else if (value == '-' && end > start && end + 1 < _end && WordCharacter(_source[end + 1]))
                end++;
            else
                break;
        }
        return end > start;
    }

    private bool Arrow(out SourceSpan span, out C4BetaRelationKind kind, bool consume) {
        Space();
        ReadOnlySpan<char> rest = _source[_at.._end];
        int length = 0;
        kind = C4BetaRelationKind.Forward;
        if (rest.StartsWith("<-->")) {
            length = 4;
            kind = C4BetaRelationKind.Bidirectional;
        }
        else if (rest.StartsWith("-->")) {
            length = 3;
        }
        else if (rest.StartsWith("<--")) {
            length = 3;
            kind = C4BetaRelationKind.Backward;
        }
        else if (rest.StartsWith("---") && (rest.Length == 3 || rest[3] is not ('-' or '>'))) {
            length = 3;
            kind = C4BetaRelationKind.Undirected;
        }
        span = new(_at, length);
        if (consume)
            _at += length;
        return length > 0;
    }

    private void Space() {
        while (_at < _end && Blank(_source[_at]))
            _at++;
    }

    private bool Take(char value) {
        Space();
        if (_at == _end || _source[_at] != value)
            return false;
        _at++;
        return true;
    }

    private bool End() {
        Space();
        return _at == _end || Fail(Here);
    }

    private static bool Reserved(ReadOnlySpan<char> value) => value is "title" or "direction" or "legend" or "style" or "accTitle" or "accDescr";
    private static bool WordCharacter(char value) => char.IsAsciiLetterOrDigit(value) || value == '_';
    private static bool Blank(char value) => value is ' ' or '\t';
    private static bool Digits(ReadOnlySpan<char> text) {
        foreach (char value in text) {
            if (value is < '0' or > '9')
                return false;
        }

        return !text.IsEmpty;
    }
    private static C4BetaElementKind? ElementKind(ReadOnlySpan<char> word) => word switch {
        "person" => C4BetaElementKind.Person,
        "softwareSystem" => C4BetaElementKind.SoftwareSystem,
        "container" => C4BetaElementKind.Container,
        "component" => C4BetaElementKind.Component,
        "group" => C4BetaElementKind.Group,
        "deploymentNode" => C4BetaElementKind.DeploymentNode,
        "infrastructureNode" => C4BetaElementKind.InfrastructureNode,
        _ => null,
    };

}
