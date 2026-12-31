namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>Source cursor with pooled typed rows. No token strings or generated diagram source.</summary>
internal ref partial struct ZenUmlSyntaxParser {
    private const int NoCaller = -2;
    /// <summary>Outside any group, where every statement is allowed.</summary>
    private const int NoGroup = -1;
    /// <summary>Inside a group after a nested one: only declarations are allowed, but they belong to no group.</summary>
    private const int Ungrouped = -2;
    private const int ParticipantLimit = 4096;
    private struct IdentityBucket {
        internal int Row;
    }
    private readonly MermaidDocument _document;
    private readonly ReadOnlySpan<char> _source;
    private Token _token;
    private int _at, _diagram, _participants;
    private SourceSpan _nameToken;
    private SideTable<IdentityBucket>? _identityBuckets;
    private int _identityCapacity;
    private bool _lineStart;
    private bool _hasIncompleteName;
    private bool _inBalancedText;
    private bool _hasTopStatements;
    private bool _starterEndsHead;
    private int _parentheses, _braces;
    private LineMode _lineMode;
    /// <summary>The part of a line last searched for the <c>>></c> of a stereotype, and whether none is in it.</summary>
    private int _stereotypeFrom, _stereotypeLineEnd = -1;
    private bool _noStereotypeEnd;
    private SourceSpan _comment, _statementComment, _additionalStatementComment;

    private ZenUmlSyntaxParser(MermaidDocument document) {
        _document = document;
        _source = document.SourceText;
        _at = document.BodyStart;
        _lineStart = true;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new ZenUmlSyntaxParser(document);
        parser.Run();
        parser.RecordDirectives();
    }

    /// <summary>
    /// Records the directives inside a message, a string or a comment. Mermaid takes the settings from every directive in the source, and
    /// leaves its text where it stands.
    /// </summary>
    private readonly void RecordDirectives() {
        if (_source[_document.BodyStart..].IndexOf("%%{", StringComparison.Ordinal) < 0)
            return;
        // The rows of the directives that the parser read stand in the order of the source, as the walk does.
        int known = _document.NodeCount, read = 1, parent = -1;
        var closes = new DirectiveCloses();
        for (int at = _document.BodyStart; _source[at..].IndexOf("%%{", StringComparison.Ordinal) is var open and >= 0;) {
            at += open;
            int end = Preamble.InlineDirectiveEnd(_source, at, ref closes);
            while (read < known && !(_document.Row(read) is { Kind: SyntaxKind.Directive, Parent: >= 0 } row && row.Span.Start >= at))
                read++;
            if (read < known && _document.Row(read).Span.Start == at) {
                // The last directive wins, so one that stands behind an added one moves behind it.
                if (parent >= 0)
                    _document.Reparent(read, parent);
            }
            else if (end >= 0) {
                int rows = _document.NodeCount;
                Preamble.InlineDirective(_document, at);
                if (_document.NodeCount > rows)
                    parent = _document.Row(rows).Parent;
            }
            at = Math.Max(at + 3, end);
        }
    }

    private readonly ReadOnlySpan<char> Text => _document.Text(_token.Span);
    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, T data) where T : struct =>
        _document.AddRow(kind, span, parent, _document.Table<T>().Items.Add(data));
    private readonly ref ZenUmlParticipantData Participant(int row) => ref _document.Table<ZenUmlParticipantData>().Items[_document.Row(row).Payload];
    private readonly ref ZenUmlDiagramData Diagram => ref _document.Table<ZenUmlDiagramData>().Items[_document.Row(_diagram).Payload];
    private readonly void Error(SourceSpan span, DiagnosticCode code = DiagnosticCode.UnexpectedToken) => _document.Error(span, code);
    private readonly int ActiveCaller(int current) => current == NoCaller ? Diagram.Starter : current;

    private void Run() {
        Next();
        SourceSpan keyword = _token.Span;
        _diagram = Add(SyntaxKind.ZenUmlDiagram, SourceSpan.FromBounds(_token.Start, _source.Length), 0,
            new ZenUmlDiagramData { Keyword = keyword, Starter = -1 });
        if (Text is not "zenuml") {
            Error(keyword, DiagnosticCode.ExpectedHeader);
            return;
        }
        Next();
        if (_token.Kind is not (TokenKind.NewLine or TokenKind.End)) {
            Error(_token.Span);
            Recover();
        }
        Block(_diagram, NoCaller, NoCaller, NoGroup, 0, default);
    }

    private void Block(int parent, int current, int caller, int group, int depth, SourceSpan opening) {
        if (depth > 256 || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            Error(opening, DiagnosticCode.ZenUmlNestingLimit);
            int end = SkipBlock();
            _document.Row(parent).Span = SourceSpan.FromBounds(_document.Row(parent).Span.Start, end);
            return;
        }
        int owner = parent;
        while (_token.Kind != TokenKind.End) {
            if (_token.Kind == TokenKind.NewLine) {
                Next();
                continue;
            }
            if (group >= 0 && _token.Kind == TokenKind.Word && Text is "group") {
                // Groups cannot nest: the inner group stands beside the outer one, which keeps only the members before it.
                _document.Report(DiagnosticSeverity.Warning, _token.Span, DiagnosticCode.ZenUmlNestedGroup);
                owner = _document.Row(parent).Parent;
                group = Ungrouped;
            }
            if (_token.Kind == TokenKind.Finish) {
                if (!opening.IsEmpty) {
                    int end = _token.End;
                    _comment = default;
                    Next();
                    _document.Row(parent).Span = SourceSpan.FromBounds(_document.Row(parent).Span.Start, end);
                    if (group == Ungrouped)
                        DropEmptyGroup(parent);
                    return;
                }
                Error(TokenExtent, DiagnosticCode.UnmatchedEnd);
                Next();
                continue;
            }
            int before = _token.Start;
            Statement(owner, current, caller, group, depth);
            if (_token.Kind != TokenKind.End && _token.Start == before) {
                Error(_token.Span);
                Next();
            }
        }
        if (!opening.IsEmpty) {
            _document.Row(parent).Span = SourceSpan.FromBounds(_document.Row(parent).Span.Start, _token.Start);
            _document.Report(DiagnosticSeverity.Warning, opening, DiagnosticCode.ZenUmlUnclosedBlock);
            if (group != NoGroup)
                DropEmptyGroup(parent);
        }
    }

    /// <summary>A group that a nested group or the end of the source cut short is only shown when it has members.</summary>
    private readonly void DropEmptyGroup(int group) {
        if (_document.Row(group).FirstChild < 0)
            _document.Detach(group);
    }

    private void Statement(int parent, int current, int caller, int group, int depth) {
        int start = _token.Start;
        SourceSpan prefix = ZenUmlShortcodes.Before(_document, _token.Span);
        if (!prefix.IsEmpty)
            start = prefix.Start;
        _statementComment = _comment;
        _additionalStatementComment = default;
        _comment = default;
        if (group == NoGroup && ((_parentheses == 0 && _token.Kind == TokenKind.Word && (Text is "accTitle" or "accDescr")) || Preamble.IsNamedDirectiveStart(_source, start))) {
            int next = _at;
            if (Preamble.TryStatement(_document, start, ref next, allowTrailingStatements: true)) {
                _at = next;
                // It may have taken its line end with it.
                _lineStart |= next > 0 && next <= _source.Length && _source[next - 1] is '\n' or '\r';
                Next();
                // A comment above it belongs to the statement below it.
                if (_comment.IsEmpty)
                    _comment = _statementComment;
                return;
            }
        }
        if (group == NoGroup && _token.Kind == TokenKind.Title) {
            SourceSpan title = LineText(_token.End);
            Add(SyntaxKind.Title, SourceSpan.FromBounds(start, title.End), _diagram, new PreambleData { Value = title });
            return;
        }
        if (_token.Kind == TokenKind.Word && Text is "group") {
            Next();
            ref PooledBuffer<ZenUmlGroupLabelData> labels = ref _document.Table<ZenUmlGroupLabelData>().Items;
            var data = new ZenUmlGroupData { LabelStart = labels.Count };
            int end = start + 5;
            while (_token.Kind is TokenKind.Word or TokenKind.String or TokenKind.Color || IsHash()) {
                if (_token.Kind == TokenKind.Color || IsHash()) {
                    SourceSpan color = GroupColor();
                    end = color.End;
                    if (IsHexColor(_document.Text(color))) {
                        data.Color = color;
                    }
                    else {
                        _document.Report(DiagnosticSeverity.Warning, color, DiagnosticCode.InvalidStyle,
                            "A ZenUML group color must be a hex color such as #f0f0f0; this one is ignored.", default);
                    }
                }
                else {
                    int tokenStart = _token.Start;
                    SourceSpan labelPrefix = ZenUmlShortcodes.Before(_document, _token.Span);
                    if (!labelPrefix.IsEmpty)
                        tokenStart = labelPrefix.Start;
                    SourceSpan value = Name();
                    if (value.Start == 0) {
                        Recover();
                        return;
                    }
                    end = _nameToken.End;
                    labels.Add(new ZenUmlGroupLabelData { Span = SourceSpan.FromBounds(tokenStart, end), Value = value });
                    int labelStart = labelPrefix.IsEmpty ? value.Start : labelPrefix.Start;
                    data.Label = SourceSpan.FromBounds(data.LabelCount++ == 0 ? labelStart : data.Label.Start, value.End);
                }
            }
            SourceSpan boundary = _token.Span;
            bool crossedLine = _comment.IsEmpty && _token.Kind == TokenKind.NewLine && _source[_token.Start] != ';';
            if (_comment.IsEmpty)
                SkipNewLines();
            if (_token.Kind != TokenKind.Begin || !_comment.IsEmpty) {
                Error(crossedLine ? boundary : _comment.IsEmpty ? TokenExtent : _comment, DiagnosticCode.UnbalancedBracket);
                if (!crossedLine) {
                    _comment = default;
                    Recover();
                }
                return;
            }
            int row = Add(SyntaxKind.ZenUmlGroup, SourceSpan.FromBounds(start, end), parent, data);
            OpenBlock(row, current, caller, row, depth);
            return;
        }
        if (_token.Kind is TokenKind.Annotator or TokenKind.Stereotype) {
            ZenUmlParticipantData data = default;
            bool first = true;
            while (_token.Kind is TokenKind.Annotator or TokenKind.Stereotype) {
                if (_token.Kind == TokenKind.Stereotype) {
                    data.Stereotype = _token.Span;
                    Next();
                }
                else {
                    SourceSpan annotation = _token.Span;
                    bool reply = Text.Equals("reply", StringComparison.OrdinalIgnoreCase) || Text.Equals("return", StringComparison.OrdinalIgnoreCase);
                    ZenUmlParticipantKind kind = Kind(Text);
                    Next();
                    if (group == NoGroup && first && reply) {
                        while (_token.Kind == TokenKind.NewLine)
                            Next();
                        if (_statementComment.IsEmpty)
                            _statementComment = _comment;
                        else
                            _additionalStatementComment = _comment;
                        _comment = default;
                        Message(parent, current, caller, group, depth, start, explicitReturn: true);
                        return;
                    }
                    if (group == NoGroup && first && kind == ZenUmlParticipantKind.Starter && _token.Kind == TokenKind.Open) {
                        StarterCall(parent, start, annotation);
                        return;
                    }
                    if (kind == ZenUmlParticipantKind.Starter) {
                        data.Starter = annotation;
                        if (data.Kind == ZenUmlParticipantKind.Participant)
                            data.Kind = kind;
                    }
                    else {
                        data.Kind = kind;
                        data.Annotator = annotation;
                    }
                }
                first = false;
            }
            SourceSpan name = Name();
            if (name.Start > 0)
                Declaration(parent, group, start, name, data);
            else
                Recover();
            return;
        }
        if (group != NoGroup) {
            SourceSpan name = Name();
            if (name.Start > 0)
                Declaration(parent, group, start, name, default);
            else
                Recover();
            return;
        }
        if (_token.Kind == TokenKind.Divider) {
            SourceSpan label = LineText(_token.End);
            int end = _token.Start;
            if (_document.Text(label).EndsWith("==", StringComparison.Ordinal))
                label = Trim(label.Start, label.End - 2);
            AddStatement(parent, start, end, new ZenUmlStatementData { Kind = ZenUmlStatementKind.Divider, Label = label, From = -1, To = -1 });
            return;
        }
        if (_token.Kind == TokenKind.Begin) {
            ParseFragment(parent, current, caller, group, depth, start, ZenUmlFragmentKind.Section);
            return;
        }
        if (_token.Kind == TokenKind.Word && Fragment(Text) is { } fragment) {
            ParseFragment(parent, current, caller, group, depth, start, fragment);
            return;
        }
        if (_token.Kind == TokenKind.Word && Text is "return") {
            Next();
            SourceSpan value = ExpressionText(nested: depth > 0);
            SourceSpan label = ReturnLabel(value);
            int from = ActiveCaller(current);
            int to = caller == NoCaller ? from : caller;
            if (from < 0 || to < 0)
                Diagram.HasImplicitStarter = true;
            AddStatement(parent, start, value.IsEmpty ? start + 6 : value.End, new ZenUmlStatementData { Kind = ZenUmlStatementKind.Return, From = from, To = to, Label = label });
            return;
        }
        if (_token.Kind == TokenKind.Word && Text is "ref") {
            Reference(parent, start);
            return;
        }
        Message(parent, current, caller, group, depth, start);
    }

    private readonly record struct ReferenceBoundary(int At, int Parentheses, int Braces, int Diagnostics);

    private ReferenceBoundary ReferenceNewLines() {
        ReferenceBoundary boundary = default;
        while (_comment.IsEmpty && _token.Kind == TokenKind.NewLine && _source[_token.Start] is '\r' or '\n') {
            if (boundary.At == 0)
                boundary = new(_token.Start, _parentheses, _braces, _document.Diagnostics.Length);
            Next();
        }
        return boundary;
    }

    private void RestoreReferenceBoundary(ReferenceBoundary boundary) {
        if (boundary.At == 0)
            return;
        _document.RewindDiagnostics(boundary.Diagnostics);
        _at = boundary.At;
        _parentheses = boundary.Parentheses;
        _braces = boundary.Braces;
        _lineMode = LineMode.None;
        _lineStart = false;
        _lastEnd = boundary.At;
        _comment = default;
        Next();
    }

    private readonly bool ReferenceNameContinues() {
        if (_token.Kind is not (TokenKind.Word or TokenKind.String))
            return false;
        ReadOnlySpan<char> rest = _source[_token.End..].TrimStart(" \t");
        while (rest.StartsWith("/*", StringComparison.Ordinal)) {
            int close = rest[2..].IndexOf("*/", StringComparison.Ordinal);
            if (close < 0)
                return false;
            rest = rest[(close + 4)..].TrimStart(" \t");
        }
        return !rest.IsEmpty && (rest[0] is '.' or '(' or '{' or ':' or '=' or '#' or '<' or '>'
            || rest.StartsWith("->", StringComparison.Ordinal)
            || (rest.StartsWith("as", StringComparison.Ordinal) && (rest.Length == 2 || !char.IsLetterOrDigit(rest[2])))
            || char.IsDigit(rest[0]));
    }

    private void RecoverReference(int parentheses) {
        while (_token.Kind is not (TokenKind.End or TokenKind.Finish)) {
            if (_token.Kind == TokenKind.Close && _parentheses <= parentheses) {
                Next();
                if (_token.Kind is TokenKind.Word or TokenKind.String && !ReferenceNameContinues())
                    Recover();
                break;
            }
            if (_token.Kind == TokenKind.NewLine && _source[_token.Start] is '\r' or '\n') {
                var boundary = new ReferenceBoundary(_token.Start, _parentheses, _braces, _document.Diagnostics.Length);
                Next();
                if (ReferenceNameContinues()) {
                    RestoreReferenceBoundary(boundary);
                    break;
                }
            }
            else {
                Next();
            }
        }
        _parentheses = parentheses;
        _comment = default;
    }

    private void Reference(int parent, int start) {
        Next();
        int parentheses = _parentheses - (_token.Kind == TokenKind.Open ? 1 : 0);
        bool previousBalanced = _inBalancedText;
        _inBalancedText = true;
        try {
            if (!Take(TokenKind.Open)) {
                Error(TokenExtent, DiagnosticCode.UnbalancedBracket);
                Recover();
                _parentheses = parentheses;
                return;
            }
            ReferenceBoundary boundary = ReferenceNewLines();
            if (!_comment.IsEmpty || !ZenUmlShortcodes.Before(_document, _token.Span).IsEmpty
                || _token.Kind == TokenKind.Close) {
                Error(_comment.IsEmpty ? TokenExtent : _comment, DiagnosticCode.InvalidIdentifier);
                RecoverReference(parentheses);
                return;
            }
            SourceSpan title = Name();
            if (title.Start == 0) {
                RecoverReference(parentheses);
                return;
            }
            int row = AddStatement(parent, start, _nameToken.End, new ZenUmlStatementData {
                Kind = ZenUmlStatementKind.Reference,
                From = -1,
                To = -1,
                Label = title
            });
            while (true) {
                ReferenceBoundary after = ReferenceNewLines();
                if (_comment.IsEmpty && _token.Kind == TokenKind.Close) {
                    int end = _token.End;
                    Next();
                    ResolveReferences(row);
                    _document.Row(row).Span = SourceSpan.FromBounds(start, end);
                    if (_token.Kind == TokenKind.Other && _source[_token.Start] == '\'') {
                        Error(TokenExtent, DiagnosticCode.InvalidIdentifier);
                        do {
                            Next();
                        } while (_token.Kind is not (TokenKind.End or TokenKind.Finish)
                            && !(_token.Kind == TokenKind.NewLine && _source[_token.Start] is '\r' or '\n'));
                        _comment = default;
                        return;
                    }
                    if (!_comment.IsEmpty)
                        return;
                    if ((_token.Kind == TokenKind.String || !ZenUmlShortcodes.Before(_document, _token.Span).IsEmpty)
                        && !ReferenceNameContinues()) {
                        Error(TokenExtent, DiagnosticCode.InvalidIdentifier);
                        Recover();
                    }
                    return;
                }
                if (_comment.IsEmpty && Take(TokenKind.Comma)) {
                    boundary = ReferenceNewLines();
                    if (_comment.IsEmpty && _token.Kind == TokenKind.Close)
                        continue;
                    if (_comment.IsEmpty && ZenUmlShortcodes.Before(_document, _token.Span).IsEmpty) {
                        SourceSpan name = Name();
                        if (name.Start > 0) {
                            Add(SyntaxKind.ZenUmlReference, NameExtent(name), row,
                                new ZenUmlReferenceData { Name = name, Participant = -1 });
                            continue;
                        }
                    }
                    else {
                        Error(_comment.IsEmpty ? TokenExtent : _comment, DiagnosticCode.InvalidIdentifier);
                    }
                }
                else {
                    SourceSpan error = _comment.IsEmpty ? TokenExtent : _comment;
                    RestoreReferenceBoundary(after.At > 0 ? after : boundary);
                    Error(error, DiagnosticCode.UnbalancedBracket);
                }
                DiscardStatement(row, parent);
                RecoverReference(parentheses);
                return;
            }
        }
        finally {
            _inBalancedText = previousBalanced;
        }
    }

    private void ResolveReferences(int owner) {
        for (int child = _document.Row(owner).FirstChild; child >= 0;) {
            int next = _document.Row(child).NextSibling;
            if (_document.Row(child).Kind == SyntaxKind.ZenUmlReference) {
                ref ZenUmlReferenceData reference = ref _document.Table<ZenUmlReferenceData>().Items[_document.Row(child).Payload];
                reference.Participant = Mention(reference.Name, owner);
            }
            child = next;
        }
    }

    private int AddStatement(int parent, int start, int end, ZenUmlStatementData data) {
        if (parent == _diagram)
            _hasTopStatements = true;
        data.Comment = _statementComment;
        data.AdditionalComment = _additionalStatementComment;
        _statementComment = default;
        _additionalStatementComment = default;
        return Add(SyntaxKind.ZenUmlStatement, SourceSpan.FromBounds(start, end), parent, data);
    }

    private void Message(int parent, int current, int caller, int group, int depth, int start, bool explicitReturn = false) {
        bool assignmentModifier = false;
        if (!explicitReturn && _token.Kind == TokenKind.Word && Text is "const" or "readonly" or "static") {
            assignmentModifier = true;
            Next();
        }
        bool leadingAwait = !explicitReturn && !assignmentModifier && _token.Kind == TokenKind.Word && Text is "await";
        if (leadingAwait)
            Next();
        bool creation = !explicitReturn && _token.Kind == TokenKind.Word && Text is "new";
        if (creation)
            Next();
        bool canBeType = !explicitReturn && !leadingAwait && (_token.Kind == TokenKind.Word || assignmentModifier);
        SourceSpan first = Name();
        if (first.Start == 0) {
            Recover();
            return;
        }
        SourceSpan assignee = default, type = default;
        if (leadingAwait && _token.Kind == TokenKind.Equal) {
            Error(first, DiagnosticCode.InvalidMessage);
            Recover();
            return;
        }
        if (!creation && canBeType && _token.Kind == TokenKind.Word && Text is not "as" && AssignmentFollows()) {
            type = first;
            first = Name();
        }
        if (!explicitReturn && Take(TokenKind.Equal)) {
            assignee = first;
            if (_token.Kind == TokenKind.Word && Text is "await")
                Next();
            if (_token.Kind == TokenKind.Word && Text is "new") {
                creation = true;
                Next();
            }
            first = Name();
            if (first.Start == 0) {
                Recover();
                return;
            }
        }
        else if (assignmentModifier) {
            // Mermaid 13: "Expected `=` in variable assignment", at what stands in its place.
            Error(TokenExtent);
            Recover();
            return;
        }
        int from = ActiveCaller(current);
        bool arrow = !creation && _token.Kind is TokenKind.Arrow or TokenKind.ReturnArrow;
        bool returning = explicitReturn || _token.Kind == TokenKind.ReturnArrow;
        if (explicitReturn && !arrow) {
            Mention(first, parent);
            Error(TokenExtent, DiagnosticCode.InvalidMessage);
            Recover();
            return;
        }
        SourceSpan targetName = first;
        if (arrow) {
            from = Mention(first, parent);
            Next();
            if (!returning && _token.Kind == TokenKind.Word && Text is "new") {
                creation = true;
                Next();
            }
            targetName = Name();
            if (targetName.Start == 0) {
                Recover();
                return;
            }
        }
        bool implied = !creation && !arrow && _token.Kind == TokenKind.Colon;
        if (!creation && !arrow && !implied && _token.Kind is not (TokenKind.Dot or TokenKind.Open)) {
            if (assignee.Start > 0 || leadingAwait) {
                // `await run` and `value = run` are self calls, but only when the name ends the statement.
                if (_token.Kind is not (TokenKind.NewLine or TokenKind.End or TokenKind.Finish)) {
                    Error(first, DiagnosticCode.InvalidMessage);
                    Recover();
                    return;
                }
            }
            else {
                if (_token.Start == _nameToken.End && ((_token.Kind == TokenKind.String && !ZenUmlText.ShouldDecodeValue(_document, _token.Span))
                        || (_token.Kind == TokenKind.Other && _source[_token.Start] is '\'' or '`'))) {
                    Error(TokenExtent, DiagnosticCode.InvalidMessage);
                    Recover();
                    return;
                }
                bool declaration = _token.Kind is TokenKind.Color or TokenKind.Number
                    || (_token.Kind == TokenKind.Word && Text is "as")
                    || (depth == 0 && !_starterEndsHead && !_hasTopStatements);
                if (declaration) {
                    Declaration(parent, group, start, first, default, allowSection: depth == 0);
                    return;
                }
            }
            if (_hasIncompleteName && !ZenUmlText.ShouldDecodeValue(_document, first)) {
                Recover();
                return;
            }
        }
        if (implied || (arrow && !creation && (explicitReturn || _token.Kind != TokenKind.Dot))) {
            if (assignee.Start > 0 || leadingAwait) {
                if (!implied)
                    Mention(targetName, parent);
                // An implied message (`value = Api: Read`) is "Expected a method call or `new` expression" at its participant.
                Error(implied ? targetName : TokenExtent, DiagnosticCode.InvalidMessage);
                Recover();
                return;
            }
            int target = Mention(targetName, parent);
            SourceSpan label = default;
            if (_token.Kind == TokenKind.Colon) {
                if (_lineMode == LineMode.Message) {
                    label = LineText(_token.End, nested: depth > 0);
                }
                else {
                    label = new SourceSpan(_token.End, 0);
                    Next();
                }
            }
            if (from < 0)
                Diagram.HasImplicitStarter = true;
            AddStatement(parent, start, Math.Max(_nameToken.End, label.End), new ZenUmlStatementData {
                Kind = returning ? ZenUmlStatementKind.Return : ZenUmlStatementKind.Async,
                From = from,
                To = target,
                Label = label,
                ExplicitArrow = returning
            });
            return;
        }
        SourceSpan method = default;
        bool qualified = false;
        int to;
        if (creation) {
            to = Mention(targetName, parent, assignee);
        }
        else if (Take(TokenKind.Dot)) {
            to = Mention(targetName, parent);
            qualified = true;
            // `A.` at the end of the text is a call without a name yet.
            if (AtTextEnd()) {
                _document.Report(DiagnosticSeverity.Warning, TokenExtent, DiagnosticCode.InvalidIdentifier, MissingMethodName, default);
            }
            else {
                method = Name(method: true);
                if (method.Start == 0) {
                    Recover();
                    return;
                }
            }
        }
        else {
            to = ActiveCaller(current);
            method = first;
        }
        SourceSpan arguments = default;
        int end = _nameToken.End, chainStart = 0, chainCount = 0;
        if (_token.Kind == TokenKind.Open) {
            arguments = Balanced(recoverLineBreaks: true);
            end = _lastEnd;
        }
        // `Api.one(a).two(b)` is one call, named by the whole chain before its last argument list.
        while (qualified && Take(TokenKind.Dot)) {
            ref PooledBuffer<ZenUmlCallPartData> parts = ref _document.Table<ZenUmlCallPartData>().Items;
            if (chainCount == 0) {
                chainStart = parts.Count;
                parts.Add(new ZenUmlCallPartData { Name = method, Arguments = arguments });
                chainCount = 1;
            }
            SourceSpan next = Name(method: true);
            if (next.Start == 0) {
                Recover();
                return;
            }
            end = _nameToken.End;
            arguments = default;
            if (_token.Kind == TokenKind.Open) {
                arguments = Balanced(recoverLineBreaks: true);
                end = _lastEnd;
            }
            _document.Table<ZenUmlCallPartData>().Items.Add(new ZenUmlCallPartData { Name = next, Arguments = arguments });
            chainCount++;
            method = SourceSpan.FromBounds(method.Start, next.End);
        }
        int statement = AddStatement(parent, start, Math.Max(start, end), new ZenUmlStatementData {
            Kind = creation ? ZenUmlStatementKind.Create : ZenUmlStatementKind.Sync,
            From = from,
            To = to,
            Label = creation ? targetName : default,
            Method = method,
            Arguments = arguments,
            ChainStart = chainStart,
            ChainCount = chainCount,
            Assignee = assignee,
            AssigneeType = type,
            HasBlock = !creation && _token.Kind == TokenKind.Begin,
        });
        if (from < 0)
            Diagram.HasImplicitStarter = true;
        if (creation && to >= 0 && Participant(to).CreatedBy < 0)
            Participant(to).CreatedBy = statement;
        if (_token.Kind == TokenKind.Begin)
            OpenBlock(statement, to, from, group, depth);
    }

    private void StarterCall(int parent, int start, SourceSpan annotation) {
        Next();
        SourceSpan name = Name();
        if (name.Start == 0) {
            Recover();
            return;
        }
        int end = _nameToken.End;
        if (_token.Kind == TokenKind.Close) {
            end = _token.End;
            Next();
        }
        else {
            Error(TokenExtent, DiagnosticCode.UnbalancedBracket);
        }

        CommitDeclaration(parent, NoGroup, start, end, name, new ZenUmlParticipantData { Kind = ZenUmlParticipantKind.Starter, Starter = annotation });
        _starterEndsHead = true;
    }

    private readonly bool IsHash() => _token.Kind == TokenKind.Other && _source[_token.Start] == '#';

    /// <summary>Reads a group color with any name or number that touches it, so that `#12` or `#F5F5o` is one wrong color.</summary>
    private SourceSpan GroupColor() {
        int start = _token.Start, end = _token.End;
        Next();
        while (_token.Start == end && _token.Kind is TokenKind.Word or TokenKind.Number) {
            end = _token.End;
            Next();
        }
        return SourceSpan.FromBounds(start, end);
    }

    /// <summary>Whether <paramref name="color"/> is `#` and 3, 4, 6 or 8 hex digits: Mermaid draws no other color here.</summary>
    internal static bool IsHexColor(ReadOnlySpan<char> color) {
        if (color.Length is not (4 or 5 or 7 or 9) || color[0] != '#')
            return false;
        foreach (char digit in color[1..]) {
            if (!char.IsAsciiHexDigit(digit))
                return false;
        }

        return true;
    }

    private void Declaration(int parent, int group, int start, SourceSpan name, ZenUmlParticipantData data, bool allowSection = false) {
        int end = _nameToken.End;
        if (_token.Kind == TokenKind.Word && Text is "as") {
            Next();
            // An alias is one name: `A as X Y` shows A as X and declares Y.
            if (AtTextEnd()) {
                _document.Report(DiagnosticSeverity.Warning, TokenExtent, DiagnosticCode.InvalidIdentifier, MissingAlias, default);
            }
            else {
                data.Label = Name();
                if (data.Label.Start == 0) {
                    Recover();
                    return;
                }
                end = _nameToken.End;
            }
        }
        while (true) {
            if (_token.Kind == TokenKind.Color) {
                data.Color = _token.Span;
                end = _token.End;
                Next();
                continue;
            }
            int widthEnd = _token.End;
            if (_token.Kind != TokenKind.Number || !float.TryParse(_source[_token.Start..widthEnd], NumberStyles.Float, CultureInfo.InvariantCulture, out float width))
                break;
            if (float.IsFinite(width) && width is > 0 and <= 2000) {
                data.Width = width;
                data.WidthSpan = SourceSpan.FromBounds(_token.Start, widthEnd);
            }
            else {
                _document.Report(DiagnosticSeverity.Warning, _token.Span, DiagnosticCode.ZenUmlInvalidWidth);
            }

            end = widthEnd;
            _at = end;
            Next();
        }
        // `A-` at the end of the text is an arrow half written.
        if (_token.Kind == TokenKind.Other && _source[_token.Start] == '-' && _source[_token.End..].IsWhiteSpace()) {
            _document.Report(DiagnosticSeverity.Warning, TokenExtent, DiagnosticCode.UnexpectedToken, UnfinishedArrow, default);
            Next();
        }
        // Several participants may share a line (`A B C`); the line break between two of them is optional.
        bool ends = _token.Kind is TokenKind.NewLine or TokenKind.End or TokenKind.Finish
            or TokenKind.String or TokenKind.Annotator or TokenKind.Stereotype
            || IsIdentifier() || (allowSection && _token.Kind == TokenKind.Begin);
        if (!ends) {
            Error(_token.Span);
            Recover();
            return;
        }
        CommitDeclaration(parent, group, start, end, name, data);
    }

    private void CommitDeclaration(int parent, int group, int start, int end, SourceSpan name, ZenUmlParticipantData data) {
        int canonical = Mention(name, parent);
        if (canonical < 0)
            return;
        ZenUmlParticipantData previous = Participant(Participant(canonical).Definition);
        bool authoredLabel = data.Label.Start > 0;
        bool authoredStarter = data.Starter.Start > 0;
        data.Name = name;
        data.Shortcode = Participant(canonical).Shortcode;
        data.Explicit = true;
        data.CreatedBy = -1;
        data.Group = group >= 0 ? group : previous.Group;
        if (!authoredLabel) {
            data.Label = previous.Label;
            data.LabelOwner = previous.LabelOwner;
        }
        if (data.Kind == ZenUmlParticipantKind.Participant)
            data.Kind = previous.Kind;
        if (data.Annotator.Start == 0)
            data.Annotator = previous.Annotator;
        if (data.Stereotype.Start == 0)
            data.Stereotype = previous.Stereotype;
        if (data.Color.Start == 0)
            data.Color = previous.Color;
        if (data.Width <= 0) {
            data.Width = previous.Width;
            data.WidthSpan = previous.WidthSpan;
        }
        if (!authoredStarter)
            data.Starter = previous.Starter;
        int row = Participant(canonical).Explicit || Participant(canonical).Name.Start != name.Start
            ? Add(SyntaxKind.ZenUmlParticipant, SourceSpan.FromBounds(start, Math.Max(start, end)), parent, data) : canonical;
        data.Canonical = canonical;
        data.Definition = row;
        if (authoredLabel)
            data.LabelOwner = row;
        Participant(row) = data;
        Participant(canonical).Definition = row;
        _document.Row(row).Span = SourceSpan.FromBounds(start, Math.Max(start, end));
        if (authoredStarter) {
            if (Diagram.Starter >= 0 && Diagram.Starter != canonical)
                _document.Report(DiagnosticSeverity.Warning, name, DiagnosticCode.ZenUmlDuplicateStarter);
            Diagram.Starter = canonical;
        }
    }

    private readonly bool AssignmentFollows() {
        ReadOnlySpan<char> remaining = _source[_token.End..];
        while (true) {
            remaining = remaining.TrimStart(" \t");
            if (!remaining.StartsWith("/*", StringComparison.Ordinal))
                return remaining.StartsWith("=", StringComparison.Ordinal);
            int end = remaining[2..].IndexOf("*/", StringComparison.Ordinal);
            if (end < 0)
                return false;
            remaining = remaining[(end + 4)..];
        }
    }

    private int Mention(SourceSpan name, int parent, SourceSpan instance = default) {
        if (name.Start == 0)
            return -1;
        SourceSpan extent = NameExtent(name);
        if (instance.Start > 0)
            extent = SourceSpan.FromBounds(NameExtent(instance).Start, extent.End);
        ReadOnlySpan<char> identity = _document.Text(name);
        bool decode = !_hasIncompleteName || ZenUmlText.ShouldDecodeValue(_document, name);
        int canonical = instance.Start == 0 ? _document.FindId(identity) : -1;
        bool cacheRawIdentity = instance.Start == 0;
        if (canonical >= 0 && _hasIncompleteName && decode != ZenUmlText.ShouldDecodeValue(_document, Participant(canonical).Name)
            && !ZenUmlText.Equal(_document.Text(Participant(canonical).Name), identity,
                ZenUmlText.ShouldDecodeValue(_document, Participant(canonical).Name), decode)) {
            canonical = -1;
            cacheRawIdentity = false;
        }
        bool escaped = identity.IndexOfAny('\\', '"') >= 0;
        if (canonical < 0 && (_identityBuckets is not null || escaped || instance.Start > 0)) {
            EnsureIdentityIndex();
            int bucket = (int)(ZenUmlText.IdentityHash(_document, name, instance) & (uint)(_identityCapacity - 1));
            while (_identityBuckets!.Items[bucket].Row is int candidate and > 0) {
                if (ZenUmlText.EqualIdentity(_document, Participant(candidate).Name, Participant(candidate).Instance, name, instance)) {
                    canonical = candidate;
                    if (cacheRawIdentity)
                        _document.AddId(name, candidate);
                    break;
                }
                bucket = (bucket + 1) & (_identityCapacity - 1);
            }
        }
        if (canonical >= 0) {
            if (Participant(canonical).Shortcode.IsEmpty)
                Participant(canonical).Shortcode = ZenUmlShortcodes.Before(_document, name);
            if (Participant(canonical).Name.Start != name.Start)
                Add(SyntaxKind.ZenUmlParticipant, extent, parent, new ZenUmlParticipantData { Name = name, Instance = instance, Canonical = canonical, Definition = canonical, Group = -1, CreatedBy = -1 });
            return canonical;
        }
        if (_participants >= ParticipantLimit) {
            Error(name, DiagnosticCode.ZenUmlParticipantLimit);
            return -1;
        }
        int row = Add(SyntaxKind.ZenUmlParticipant, extent, parent, new ZenUmlParticipantData { Name = name, Instance = instance, Shortcode = ZenUmlShortcodes.Before(_document, name), Group = -1, CreatedBy = -1 });
        Participant(row).Canonical = row;
        Participant(row).Definition = row;
        if (cacheRawIdentity)
            _document.AddId(name, row);
        _participants++;
        if (_identityBuckets is not null)
            IndexIdentity(row);
        return row;
    }

    private void EnsureIdentityIndex() {
        int capacity = Math.Max(16, _identityCapacity);
        while (capacity < Math.Min(_participants + 1, ParticipantLimit) * 2)
            capacity *= 2;
        if (_identityBuckets is not null && capacity == _identityCapacity)
            return;
        _identityBuckets ??= _document.Table<IdentityBucket>();
        ref PooledBuffer<IdentityBucket> buckets = ref _identityBuckets.Items;
        while (buckets.Count < capacity)
            buckets.Add(default);
        for (int index = 0; index < _identityCapacity; index++)
            buckets[index] = default;
        _identityCapacity = capacity;
        for (int row = 1; row < _document.NodeCount; row++) {
            if (_document.Row(row).Kind == SyntaxKind.ZenUmlParticipant && Participant(row).Canonical == row)
                IndexIdentity(row);
        }
    }

    private readonly void IndexIdentity(int row) {
        ref PooledBuffer<IdentityBucket> buckets = ref _identityBuckets!.Items;
        int mask = _identityCapacity - 1;
        SourceSpan name = Participant(row).Name;
        int bucket = (int)(ZenUmlText.IdentityHash(_document, name, Participant(row).Instance) & (uint)mask);
        while (buckets[bucket].Row != 0)
            bucket = (bucket + 1) & mask;
        buckets[bucket].Row = row;
    }

    internal static ZenUmlParticipantKind Kind(ReadOnlySpan<char> annotation) {
        if (annotation.Equals("Actor", StringComparison.OrdinalIgnoreCase))
            return ZenUmlParticipantKind.Actor;
        if (annotation.Equals("Boundary", StringComparison.OrdinalIgnoreCase))
            return ZenUmlParticipantKind.Boundary;
        if (annotation.Equals("Control", StringComparison.OrdinalIgnoreCase))
            return ZenUmlParticipantKind.Control;
        if (annotation.Equals("Entity", StringComparison.OrdinalIgnoreCase))
            return ZenUmlParticipantKind.Entity;
        if (annotation.Equals("Database", StringComparison.OrdinalIgnoreCase))
            return ZenUmlParticipantKind.Database;
        if (annotation.Equals("Collections", StringComparison.OrdinalIgnoreCase))
            return ZenUmlParticipantKind.Collections;
        if (annotation.Equals("Queue", StringComparison.OrdinalIgnoreCase))
            return ZenUmlParticipantKind.Queue;
        if (annotation.Equals("Starter", StringComparison.OrdinalIgnoreCase))
            return ZenUmlParticipantKind.Starter;
        if (annotation.Equals("Cloud", StringComparison.OrdinalIgnoreCase))
            return ZenUmlParticipantKind.Cloud;
        return ZenUmlParticipantKind.Participant;
    }

    private static ZenUmlFragmentKind? Fragment(ReadOnlySpan<char> word) => word switch {
        "if" => ZenUmlFragmentKind.Alt,
        "while" or "for" or "forEach" or "foreach" or "loop" => ZenUmlFragmentKind.Loop,
        "opt" => ZenUmlFragmentKind.Opt,
        "par" => ZenUmlFragmentKind.Par,
        "try" => ZenUmlFragmentKind.Try,
        "critical" => ZenUmlFragmentKind.Critical,
        "section" or "frame" => ZenUmlFragmentKind.Section,
        _ => null,
    };

    private void ParseFragment(int parent, int current, int caller, int group, int depth, int start, ZenUmlFragmentKind kind) {
        int frame = -1;
        while (true) {
            SourceSpan keyword = _token.Span;
            bool anonymous = _token.Kind == TokenKind.Begin;
            ReadOnlySpan<char> word = Text;
            ZenUmlSectionKind section = word switch {
                "if" => ZenUmlSectionKind.If,
                "else" => ZenUmlSectionKind.Else,
                "while" => ZenUmlSectionKind.While,
                "for" => ZenUmlSectionKind.For,
                "forEach" or "foreach" => ZenUmlSectionKind.ForEach,
                "loop" => ZenUmlSectionKind.Loop,
                "opt" => ZenUmlSectionKind.Opt,
                "par" => ZenUmlSectionKind.Par,
                "try" => ZenUmlSectionKind.Try,
                "catch" => ZenUmlSectionKind.Catch,
                "finally" => ZenUmlSectionKind.Finally,
                "critical" => ZenUmlSectionKind.Critical,
                "frame" => ZenUmlSectionKind.Frame,
                _ => ZenUmlSectionKind.Section,
            };
            SourceSpan label = default;
            int sectionEnd = keyword.End;
            if (!anonymous) {
                Next();
                if (section == ZenUmlSectionKind.Else && _token.Kind == TokenKind.Word && Text is "if") {
                    section = ZenUmlSectionKind.ElseIf;
                    sectionEnd = _token.End;
                    Next();
                }
                label = kind is not (ZenUmlFragmentKind.Alt or ZenUmlFragmentKind.Try)
                    ? FragmentLabel()
                    : section is ZenUmlSectionKind.If or ZenUmlSectionKind.ElseIf or ZenUmlSectionKind.Catch && _token.Kind == TokenKind.Open
                        ? Balanced(rejectAtEnd: depth > 0 && section == ZenUmlSectionKind.If, recoverBeforeParenthesis: true) : default;
            }
            SourceSpan boundary = _token.Span;
            bool crossedLine = _comment.IsEmpty && _token.Kind == TokenKind.NewLine && _source[_token.Start] != ';';
            if (_comment.IsEmpty)
                SkipNewLines();
            // Only `if` needs its condition or its block on its own line.
            if (crossedLine && section == ZenUmlSectionKind.If && label.Start == 0 && _comment.IsEmpty && _token.Kind == TokenKind.Begin) {
                _document.Report(DiagnosticSeverity.Error, boundary, DiagnosticCode.UnbalancedBracket,
                    "A ZenUML `if` needs a condition in parentheses, or its '{' on the same line.", default);
            }

            if (_token.Kind != TokenKind.Begin || !_comment.IsEmpty) {
                // A header that ends its statement without a body is shown empty; what follows stands outside it.
                bool newFrame = frame < 0 && kind != ZenUmlFragmentKind.Try && (kind != ZenUmlFragmentKind.Alt || label.Start > 0);
                bool alternative = frame >= 0 && kind == ZenUmlFragmentKind.Alt;
                int end = Math.Max(sectionEnd, NameExtent(label).End);
                if (label.Start > 0 && _source[label.Start - 1] == '(')
                    end = Math.Max(end, _lastEnd);
                MissingBody missing = FindBody(end);
                bool complete = (newFrame || alternative) && _parentheses == 0 && !_hasIncompleteName;
                // As Mermaid 13 draws them: a header whose statement ends, even before a comment or a `;` and then a block, is
                // drawn empty, and so is an `else` followed by a name and a block, which is a call of its own.
                if (complete && (missing is MissingBody.Ended or MissingBody.Detached
                    || (alternative && section == ZenUmlSectionKind.Else && missing == MissingBody.SameLine && NamedBlockFollows())
                    || (section != ZenUmlSectionKind.Else && kind == ZenUmlFragmentKind.Alt && _token.Kind == TokenKind.Word && Text is "else"))) {
                    var span = SourceSpan.FromBounds(start, end);
                    if (newFrame) {
                        frame = AddStatement(parent, start, end, new ZenUmlStatementData {
                            Kind = ZenUmlStatementKind.Fragment,
                            Fragment = kind,
                            Label = label,
                            From = -1,
                            To = -1,
                        });
                    }
                    else {
                        _document.Row(frame).Span = span;
                    }

                    var sectionSpan = SourceSpan.FromBounds(keyword.Start, end);
                    Add(SyntaxKind.ZenUmlSection, sectionSpan, frame,
                        new ZenUmlSectionData { Kind = section, Keyword = keyword, Label = label });
                    SourceSpan header = newFrame ? span : sectionSpan;
                    DiagnosticCode code = newFrame ? DiagnosticCode.ZenUmlIncompleteFragment : DiagnosticCode.ZenUmlIncompleteSection;
                    _document.Report(DiagnosticSeverity.Warning, header, code);
                    if (AlternativeFollows(kind, section))
                        continue;
                    return;
                }
                // A `try`, `catch` or `finally` needs its block: Mermaid 13 looks for it past the line break, and fails at what it finds.
                SourceSpan place = crossedLine && kind != ZenUmlFragmentKind.Try ? boundary : _comment.IsEmpty ? TokenExtent : _comment;
                // A next line that opens with `(` starts no statement: the error is there, where Mermaid 13 reports it, and the
                // statement loop reports it.
                bool deferred = crossedLine && kind != ZenUmlFragmentKind.Try && _token.Kind == TokenKind.Open;
                // `else Name { }` was meant as a label, which `else` does not have, so the advice would not fit.
                if (!deferred && complete && missing == MissingBody.SameLine && !NamedBlockFollows()) {
                    _document.Report(DiagnosticSeverity.Error, place, DiagnosticCode.UnbalancedBracket,
                        "A statement cannot follow a ZenUML fragment header on its line; put it in '{ }' to make it part of the fragment, or on its own line.", default);
                }
                else if (!deferred) {
                    Error(place, DiagnosticCode.UnbalancedBracket);
                }

                if (frame >= 0)
                    DiscardStatement(frame, parent);
                if (!crossedLine) {
                    _comment = default;
                    Recover();
                }
                return;
            }
            if (frame < 0)
                frame = AddStatement(parent, start, _token.End, new ZenUmlStatementData { Kind = ZenUmlStatementKind.Fragment, Fragment = kind, From = -1, To = -1 });
            if (_document.Row(frame).FirstChild < 0)
                _document.Table<ZenUmlStatementData>().Items[_document.Row(frame).Payload].Label = label;
            int row = Add(SyntaxKind.ZenUmlSection, SourceSpan.FromBounds(keyword.Start, Math.Max(keyword.End, label.End)), frame,
                new ZenUmlSectionData { Kind = section, Keyword = anonymous ? default : keyword, Label = label });
            OpenBlock(row, current, caller, group, depth);
            _document.Row(frame).Span = SourceSpan.FromBounds(start, _document.Row(row).Span.End);
            if (!AlternativeFollows(kind, section))
                break;
        }
    }

    private bool AlternativeFollows(ZenUmlFragmentKind kind, ZenUmlSectionKind section) {
        if (_comment.IsEmpty)
            SkipNewLines();
        return _comment.IsEmpty && _token.Kind == TokenKind.Word
            && ((kind == ZenUmlFragmentKind.Alt && section != ZenUmlSectionKind.Else && Text is "else")
                || (kind == ZenUmlFragmentKind.Try && section != ZenUmlSectionKind.Finally && Text is "catch" or "finally"));
    }

    private enum MissingBody : byte {
        /// <summary>The header ends its statement.</summary>
        Ended,
        /// <summary>
        /// A statement follows on the header's line. Mermaid shows it outside the fragment, which would change the meaning, so
        /// that is an error.
        /// </summary>
        SameLine,
        /// <summary>A block stands after a comment or a semicolon: the header ends there, as in Mermaid 13, and the block is a section of its own.</summary>
        Detached,
    }

    /// <summary>Whether a name and then a block follow, rather than a call or a fragment.</summary>
    private readonly bool NamedBlockFollows() {
        if (_token.Kind != TokenKind.String && (_token.Kind != TokenKind.Word || Fragment(Text) is not null))
            return false;
        int at = _token.End;
        while (at < _source.Length && _source[at] is ' ' or '\t')
            at++;
        return at < _source.Length && _source[at] == '{';
    }

    /// <summary>What follows a fragment header that ends at <paramref name="at"/> and has no block of its own.</summary>
    private readonly MissingBody FindBody(int at) {
        bool ended = false;
        while (at < _source.Length) {
            char value = _source[at];
            if (value is ' ' or '\t' or '\uFEFF') {
                at++;
            }
            else if (value is '\r' or '\n' or ';') {
                ended = true;
                at++;
            }
            else if (_source[at..].StartsWith("/*", StringComparison.Ordinal)) {
                int close = _source[(at + 2)..].IndexOf("*/", StringComparison.Ordinal);
                at = close < 0 ? _source.Length : at + close + 4;
            }
            else if (Preamble.IsNamedDirectiveStart(_source, at)) {
                int close = _source[at..].IndexOf("}%%", StringComparison.Ordinal);
                at = close < 0 ? _source.Length : at + close + 3;
            }
            else if (_source[at..].StartsWith("//", StringComparison.Ordinal) || _source[at..].StartsWith("%%", StringComparison.Ordinal)) {
                ended |= value == '/';
                at = LineEnd(at, nested: false);
            }
            else if (value == '@' && AnnotationEnd(at) is int wrapper and > 0 && ZenUmlText.IsWrapper(_source[(at + 1)..wrapper])) {
                at = wrapper;
            }
            else {
                return value == '{' ? MissingBody.Detached : ended || value == '}' ? MissingBody.Ended : MissingBody.SameLine;
            }
        }
        return MissingBody.Ended;
    }

    private void DiscardStatement(int frame, int parent) {
        // Native recovery discards incomplete statements but retains global declarations.
        // Move only surviving declaration roots; groups keep their own authored children.
        for (int row = frame + 1; row < _document.NodeCount; row++) {
            if (_document.Row(row).Kind is not (SyntaxKind.ZenUmlParticipant or SyntaxKind.ZenUmlGroup))
                continue;
            int ancestor = _document.Row(row).Parent;
            while (ancestor >= 0 && ancestor != frame)
                ancestor = _document.Row(ancestor).Parent;
            if (ancestor == frame)
                _document.Reparent(row, parent);
        }
        _document.Detach(frame);
        if (parent == _diagram) {
            _hasTopStatements = false;
            for (int child = _document.Row(parent).FirstChild; child >= 0; child = _document.Row(child).NextSibling)
                _hasTopStatements |= _document.Row(child).Kind == SyntaxKind.ZenUmlStatement;
        }
    }

    private void OpenBlock(int parent, int current, int caller, int group, int depth) {
        SkipNewLines();
        if (_token.Kind != TokenKind.Begin) {
            Error(TokenExtent, DiagnosticCode.UnbalancedBracket);
            return;
        }
        SourceSpan opening = _token.Span;
        Next();
        Block(parent, current, caller, group, depth + 1, opening);
    }

    private const string MissingMethodName = "This call has no name yet. Write one after the `.`.";
    private const string MissingAlias = "This participant has no alias yet. Write one after `as`.";
    private const string UnfinishedArrow = "This arrow is not finished. Write `->` and the participant it goes to.";
    private const string UnclosedParenthesis = "This `(` is never closed, so it takes the rest of the text. Add `)`.";

    private int _lastEnd;
    /// <summary>
    /// The text in the parentheses at the current <c>(</c>. One never closed takes the rest of the text with a warning, as Mermaid 13
    /// reads it, when no line break stands between it and the end outside comments and directives; a nested <c>if</c> condition
    /// (<paramref name="rejectAtEnd"/>) is refused there, as Mermaid refuses it. One left open before a line break is refused: Mermaid
    /// reads the next line as a call of its own (see the deliberate differences), so <paramref name="recoverLineBreaks"/> only
    /// replays the statements after it to keep the diagnostics of the rest. <paramref name="recoverBeforeParenthesis"/> replays
    /// them only when the next line opens with <c>(</c>, which starts no statement.
    /// </summary>
    private SourceSpan Balanced(bool recoverLineBreaks = false, bool rejectAtEnd = false, bool recoverBeforeParenthesis = false) {
        SourceSpan opening = _token.Span;
        SourceSpan comments = _comment;
        bool previousBalanced = _inBalancedText;
        _inBalancedText = true;
        int start = _token.End, depth = _parentheses;
        int braces = _braces;
        int diagnostics = _document.Diagnostics.Length;
        int lineBreak = -1;
        Next();
        while (_token.Kind != TokenKind.End) {
            if (lineBreak < 0 && _token.Kind == TokenKind.NewLine && _source[_token.Start] is '\r' or '\n') {
                lineBreak = _token.Start;
                recoverLineBreaks |= recoverBeforeParenthesis && OpensWithParenthesis(lineBreak);
                if (recoverLineBreaks)
                    diagnostics = _document.Diagnostics.Length;
            }
            if (_token.Kind == TokenKind.Close && _parentheses < depth) {
                var arguments = SourceSpan.FromBounds(start, _token.Start);
                _lastEnd = _token.End;
                _comment = comments;
                _inBalancedText = previousBalanced;
                Next();
                return arguments;
            }
            else if (SkipDirective()) {
                continue;
            }

            Next();
        }
        _comment = comments;
        _inBalancedText = previousBalanced;
        if (lineBreak < 0 && !rejectAtEnd) {
            _document.Report(DiagnosticSeverity.Warning, opening, DiagnosticCode.UnbalancedBracket, UnclosedParenthesis, default);
            _parentheses = depth - 1;
            _braces = braces;
            _lastEnd = _token.Start;
            return SourceSpan.FromBounds(start, _token.Start);
        }
        bool recover = recoverLineBreaks && lineBreak >= 0;
        for (int index = diagnostics; recover && index < _document.Diagnostics.Length; index++)
            recover = _document.Diagnostics[index].Code != DiagnosticCode.ZenUmlUnterminatedComment;
        if (recover && _document.Diagnostics.Length != diagnostics)
            _document.RewindDiagnostics(diagnostics);
        // A next line that opens with `(` starts no statement: Mermaid 13 leaves the list open with a warning and fails at
        // that `(`, where the replay reports it too, so the refusal is not needed there.
        if (recover && OpensWithParenthesis(lineBreak))
            _document.Report(DiagnosticSeverity.Warning, opening, DiagnosticCode.UnbalancedBracket, UnclosedParenthesis, default);
        else
            Error(opening, DiagnosticCode.UnbalancedBracket);
        if (recover) {
            // Replay from a real separator outside comments; tail diagnostics are reported once on replay.
            _at = lineBreak;
            _parentheses = depth - 1;
            _braces = braces;
            _lineMode = LineMode.None;
            _lineStart = false;
            _lastEnd = lineBreak;
            Next();
            return SourceSpan.FromBounds(start, lineBreak);
        }
        _lastEnd = _token.Start;
        return SourceSpan.FromBounds(start, _token.Start);
    }

    /// <summary>Whether the first text after the line break at <paramref name="lineBreak"/>, past blank space and lines, is <c>(</c>.</summary>
    private readonly bool OpensWithParenthesis(int lineBreak) {
        int index = lineBreak;
        while (index < _source.Length && _source[index] is ' ' or '\t' or '\r' or '\n')
            index++;
        return index < _source.Length && _source[index] == '(';
    }

    private bool SkipDirective(bool diagnoseStrings = true) {
        if (_token.Kind != TokenKind.Other || !Preamble.IsNamedDirectiveStart(_source, _token.Start))
            return false;
        int close = _source[(_token.Start + 3)..].IndexOf("}%%", StringComparison.Ordinal);
        // One never closed is read as Mermaid's preprocessing reads it: a warning, and it takes the text it takes there.
        if (close < 0)
            _at = Preamble.InlineDirective(_document, _token.Start);
        else
            _at = _token.Start + close + 6;
        Next(diagnoseStrings);
        return true;
    }

    private SourceSpan FragmentLabel() {
        if (_token.Kind == TokenKind.Open)
            return Balanced();
        if (_token.Kind == TokenKind.String)
            return Name();
        if (!IsIdentifier())
            return default;
        int start = _token.Start;
        int end = _token.End;
        Next();
        while (IsIdentifier() || _token.Kind == TokenKind.Number) {
            end = _token.End;
            Next();
        }
        return SourceSpan.FromBounds(start, end);
    }

    private readonly bool IsIdentifier() => _token.Kind == TokenKind.Word && !(
            Text is "true" or "false" or "null" or "nil" or "const" or "readonly" or "static" or "await" or "as"
                or "if" or "else" or "while" or "for" or "forEach" or "foreach" or "loop" or "opt" or "par"
                or "try" or "catch" or "finally" or "critical" or "section" or "frame" or "ref" or "group" or "new" or "return" or "zenuml"
                || (_parentheses == 0 && Text is "accTitle" or "accDescr" && AccessibilityFollows()));

    /// <summary>
    /// Whether nothing but blank text and line breaks is left: Mermaid 13 draws a statement half written there, with a warning.
    /// After a stray <c>(</c> line breaks are hidden, so the statement may not be one, and its error stays.
    /// </summary>
    private readonly bool AtTextEnd() => _parentheses == 0 && _token.Kind is TokenKind.End or TokenKind.NewLine && _comment.IsEmpty && _source[_token.Start..].IsWhiteSpace();

    private SourceSpan Name(bool method = false) {
        if (_token.Kind != TokenKind.String && !(method ? _token.Kind == TokenKind.Word : IsIdentifier())) {
            // A comment in the name's place is where Mermaid 13 finds the name missing.
            bool comment = !_comment.IsEmpty && _comment.End <= _token.Start && _source[_comment.End.._token.Start].IsWhiteSpace();
            Error(comment ? _comment : TokenExtent, DiagnosticCode.InvalidIdentifier);
            return default;
        }
        SourceSpan result = _token.Span;
        if (_token.Kind == TokenKind.String && _token.End == result.End)
            _hasIncompleteName = true;
        _nameToken = SourceSpan.FromBounds(_token.Start, _token.End);
        Next();
        return result;
    }
    private readonly SourceSpan NameExtent(SourceSpan name) {
        SourceSpan extent;
        if (name.Start > 0 && name.Start == _nameToken.Start + 1 && _source[_nameToken.Start] == '"') {
            extent = _nameToken;
        }
        else {
            extent = name.Start > 0 && name.End < _source.Length
                && _source[name.Start - 1] is '"' or '\'' && _source[name.End] == _source[name.Start - 1]
                ? SourceSpan.FromBounds(name.Start - 1, name.End + 1) : name;
        }

        SourceSpan prefix = ZenUmlShortcodes.Before(_document, name);
        return prefix.IsEmpty ? extent : SourceSpan.FromBounds(prefix.Start, extent.End);
    }
    private readonly bool AccessibilityFollows() {
        ReadOnlySpan<char> rest = _source[_token.End..].TrimStart(" \t");
        return rest.StartsWith(":", StringComparison.Ordinal) || (Text is "accDescr" && rest.StartsWith("{", StringComparison.Ordinal));
    }
    private SourceSpan ExpressionText(bool nested, bool diagnoseStrings = true, int parentheses = 0) {
        int start = -1, end = -1;
        int braces = 0;
        while (_token.Kind is not (TokenKind.Finish or TokenKind.End) && _comment.IsEmpty) {
            if (_token.Kind == TokenKind.NewLine) {
                if (parentheses == 0 || _source[_token.Start] == ';')
                    break;
                Next(diagnoseStrings);
                continue;
            }
            if (SkipDirective(diagnoseStrings))
                continue;
            if (start < 0)
                start = _token.Start;
            end = _token.End;
            if (_token.Kind == TokenKind.Colon && parentheses == 0 && _lineMode == LineMode.Message) {
                SourceSpan tail = LineText(_token.End, nested || braces > 0);
                if (!tail.IsEmpty)
                    end = tail.End;
                break;
            }
            if (_token.Kind == TokenKind.Open)
                parentheses++;
            else if (_token.Kind == TokenKind.Close && parentheses > 0)
                parentheses--;
            else if (_token.Kind == TokenKind.Begin)
                braces++;
            Next(diagnoseStrings);
        }
        return start < 0 ? new SourceSpan(_token.Start, 0) : Trim(start, end);
    }
    /// <summary>A return value that is one quoted string is shown without its quotes.</summary>
    private readonly SourceSpan ReturnLabel(SourceSpan value) {
        if (value.Length < 2 || _source[value.Start] != '"')
            return value;
        int last = value.End - 1;
        for (int at = value.Start + 1; at < last; at++) {
            if (_source[at] == '\\')
                at++;
            else if (_source[at] == '"' && (++at >= last || _source[at] != '"'))
                return value;
            if (at >= last)
                return value;
        }
        return _source[last] == '"' ? SourceSpan.FromBounds(value.Start + 1, last) : value;
    }
    private SourceSpan LineText(int start, bool nested = false) {
        if (_lineMode == LineMode.Message)
            nested = _braces > 0;
        _lineMode = LineMode.None;
        int end = LineEnd(start, nested);
        _at = end;
        Next();
        return Trim(start, end);
    }
    private readonly int LineEnd(int start, bool nested) {
        int newline = _source[start..].IndexOfAny('\r', '\n');
        int end = newline < 0 ? _source.Length : start + newline;
        if (nested) {
            int depth = 0;
            for (int at = start; at < end;) {
                int brace = _source.Slice(at, end - at).IndexOfAny('{', '}');
                if (brace < 0)
                    break;
                at += brace;
                if (_source[at++] == '{') {
                    depth++;
                }
                else if (depth == 0) {
                    end = at - 1;
                    break;
                }
                else {
                    depth--;
                }
            }
        }
        return end;
    }
    private readonly SourceSpan Trim(int start, int end) => SourceLines.Trim(_source, start, end);
    private bool Take(TokenKind kind) {
        if (_token.Kind != kind)
            return false;
        Next();
        return true;
    }
    private void Expect(TokenKind kind) {
        if (!Take(kind))
            Error(TokenExtent, DiagnosticCode.UnbalancedBracket);
    }
    private void SkipNewLines() {
        while (_token.Kind == TokenKind.NewLine && _source[_token.Start] != ';')
            Next();
    }
    private void Recover() {
        // A comment separates valid statements, but is still discarded with a
        // failed statement while its open parentheses hide physical newlines.
        while (_token.Kind is not (TokenKind.NewLine or TokenKind.End or TokenKind.Finish)
            || (_token.Kind == TokenKind.NewLine && _source[_token.Start] == '/')) {
            Next();
        }

        _comment = default;
    }
    private int SkipBlock() {
        int depth = 1;
        while (_token.Kind != TokenKind.End) {
            if (_token.Kind == TokenKind.Begin)
                depth++;
            if (_token.Kind == TokenKind.Finish && --depth == 0) {
                int end = _token.End;
                Next();
                return end;
            }
            Next();
        }
        return _token.Start;
    }
}
