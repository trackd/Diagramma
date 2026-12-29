using System.Buffers;
using System.Text;
using Diagramma.Mermaid.Parsing;
using Diagramma.Text;

namespace Diagramma.Mermaid.Diagrams.Sequence;

/// <summary>
/// Sequence parser: the token rules of Mermaid 13's sequence lexer (v12's <c>sequenceDiagram.jison</c>, its start conditions and
/// rule order) over the <see cref="JisonText"/> view, read statement by statement. Positions are offsets in the view, and
/// <c>Span</c> maps them to the source. A statement starts with a keyword, otherwise it is a message. A malformed one reports
/// one diagnostic and parsing resumes at the next line break or <c>;</c>. Nothing here allocates once the document's pooled
/// tables are warm.
/// </summary>
internal ref struct SequenceSyntaxParser {
    private enum Key : byte {
        None, Box, Participant, Actor, Create, Destroy, Loop, Rect, Opt, Alt, Else, Par, ParOver, And, Critical, Option, Break, End,
        LeftOf, RightOf, Links, Link, Properties, Details, Over, Note, Activate, Deactivate, Title, Accessible, Header, Autonumber, Off,
    }

    /// <summary>What follows a participant id in its statement.</summary>
    private enum IdTail : byte { None, Metadata, Alias }

    private readonly record struct Arrow(string Text, SequenceLineStyle Line, SequenceArrowHead Head, bool Both = false, bool Reverse = false);

    /// <summary>The keywords that end in <c>\b</c>; <c>left of</c> and <c>right of</c> hold a blank and are read apart.</summary>
    private static readonly (string Word, Key Key)[] s_keywords = [
        ("box", Key.Box), ("participant", Key.Participant), ("actor", Key.Actor), ("create", Key.Create), ("destroy", Key.Destroy),
        ("loop", Key.Loop), ("rect", Key.Rect), ("opt", Key.Opt), ("alt", Key.Alt), ("else", Key.Else), ("par", Key.Par),
        ("par_over", Key.ParOver), ("and", Key.And), ("critical", Key.Critical), ("option", Key.Option), ("break", Key.Break),
        ("end", Key.End), ("links", Key.Links), ("link", Key.Link), ("properties", Key.Properties), ("details", Key.Details),
        ("over", Key.Over), ("note", Key.Note), ("activate", Key.Activate), ("deactivate", Key.Deactivate),
        ("sequencediagram", Key.Header), ("autonumber", Key.Autonumber), ("off", Key.Off),
    ];

    /// <summary>The arrows in jison's rule order: the first that matches wins.</summary>
    private static readonly Arrow[] s_arrows = [
        new("->>", SequenceLineStyle.Solid, SequenceArrowHead.Filled), new("<<->>", SequenceLineStyle.Solid, SequenceArrowHead.Filled, Both: true),
        new("-->>", SequenceLineStyle.Dotted, SequenceArrowHead.Filled), new("<<-->>", SequenceLineStyle.Dotted, SequenceArrowHead.Filled, Both: true),
        new("->", SequenceLineStyle.Solid, SequenceArrowHead.None), new("-->", SequenceLineStyle.Dotted, SequenceArrowHead.None),
        new("-x", SequenceLineStyle.Solid, SequenceArrowHead.Cross), new("--x", SequenceLineStyle.Dotted, SequenceArrowHead.Cross),
        new("-)", SequenceLineStyle.Solid, SequenceArrowHead.Async), new("--)", SequenceLineStyle.Dotted, SequenceArrowHead.Async),
        new(@"--|\", SequenceLineStyle.Dotted, SequenceArrowHead.FilledTop), new("--|/", SequenceLineStyle.Dotted, SequenceArrowHead.FilledBottom),
        new(@"--\\", SequenceLineStyle.Dotted, SequenceArrowHead.StickTop), new("--//", SequenceLineStyle.Dotted, SequenceArrowHead.StickBottom),
        new("/|--", SequenceLineStyle.Dotted, SequenceArrowHead.FilledTop, Reverse: true), new(@"\|--", SequenceLineStyle.Dotted, SequenceArrowHead.FilledBottom, Reverse: true),
        new("//--", SequenceLineStyle.Dotted, SequenceArrowHead.StickTop, Reverse: true), new(@"\\--", SequenceLineStyle.Dotted, SequenceArrowHead.StickBottom, Reverse: true),
        new(@"-|\", SequenceLineStyle.Solid, SequenceArrowHead.FilledTop), new("-|/", SequenceLineStyle.Solid, SequenceArrowHead.FilledBottom),
        new(@"-\\", SequenceLineStyle.Solid, SequenceArrowHead.StickTop), new("-//", SequenceLineStyle.Solid, SequenceArrowHead.StickBottom),
        new("/|-", SequenceLineStyle.Solid, SequenceArrowHead.FilledTop, Reverse: true), new(@"\|-", SequenceLineStyle.Solid, SequenceArrowHead.FilledBottom, Reverse: true),
        new("//-", SequenceLineStyle.Solid, SequenceArrowHead.StickTop, Reverse: true), new(@"\\-", SequenceLineStyle.Solid, SequenceArrowHead.StickBottom, Reverse: true),
    ];

    private static readonly SearchValues<char> s_wordCharacters = SearchValues.Create("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ_abcdefghijklmnopqrstuvwxyz");
    /// <summary>Not in <c>[^#\n;]</c>, which labels, titles and message texts are made of.</summary>
    private static readonly SearchValues<char> s_textStops = SearchValues.Create("#\n;");
    /// <summary>Not in the first class of a message's participant, <c>[^/\\+()&lt;\-&gt;:\n,;]</c>.</summary>
    private static readonly SearchValues<char> s_actorStops = SearchValues.Create("/\\()+<->:\n,;");
    /// <summary>Not in its repeated class, <c>[^+&lt;\-&gt;:\n,;]</c>.</summary>
    private static readonly SearchValues<char> s_actorTailStops = SearchValues.Create("+<->:\n,;");
    /// <summary>Not in the class of a declared id, <c>[^&lt;&gt;:\n,;@]</c>.</summary>
    private static readonly SearchValues<char> s_idStops = SearchValues.Create("<>:\n,;@");
    /// <summary>Not in the lookahead class of the menu keywords, <c>[^/\\+()&lt;&gt;:\n,;\s-]</c>; white space apart.</summary>
    private static readonly SearchValues<char> s_menuStops = SearchValues.Create("/\\+()<>:\n,;-");
    /// <summary>The control characters, which no label can show, but for the tab and line breaks.</summary>
    private static readonly SearchValues<char> s_controls = SearchValues.Create(
        "\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u000b\u000c\u000e\u000f\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f\u007f" +
        "\u0080\u0081\u0082\u0083\u0084\u0085\u0086\u0087\u0088\u0089\u008a\u008b\u008c\u008d\u008e\u008f\u0090\u0091\u0092\u0093\u0094\u0095\u0096\u0097\u0098\u0099\u009a\u009b\u009c\u009d\u009e\u009f");

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private readonly JisonText _jison;
    private readonly ReadOnlySpan<char> _text;
    private readonly int _n;
    private readonly SideTable<SequenceParticipantData> _participants;
    private readonly SideTable<SequenceScope> _scopes;
    private int _p;
    private int _diagram;
    private int _container; // row new statements are appended to: the diagram, a block, a branch or a box
    private int _previousEnd; // source end of the previous statement; closes a branch's span
    private int _clean; // no control character stands before this position, so statements that share a line scan it once
    private int _lastBrace; // past the last `}`, or int.MaxValue until a search finds none
    private int _closedBox; // the depth of a box closed without its `end`, which may still come; or -1
    private SourceSpan _created, _createdId; // a `create` whose message has not come yet
    private SourceSpan _destroyed, _destroyedId; // and a `destroy`

    private SequenceSyntaxParser(MermaidDocument document, JisonText jison) {
        _source = document.SourceText;
        _document = document;
        _jison = jison;
        _text = jison.Text.AsSpan(0, jison.Length);
        _n = jison.Length;
        _participants = document.Table<SequenceParticipantData>();
        _scopes = document.Table<SequenceScope>();
        _diagram = -1;
        _container = -1;
        _closedBox = -1;
        _lastBrace = int.MaxValue;
    }

    /// <summary>Parses <see cref="MermaidDocument.Source"/> into a freshly reset document.</summary>
    internal static void Parse(MermaidDocument document) {
        JisonText jison = JisonText.Build(document, v12Directives: false);
        try {
            var parser = new SequenceSyntaxParser(document, jison);
            parser.Run();
        }
        finally {
            jison.Release();
        }
    }

    private readonly ref PooledBuffer<SequenceScope> Scopes => ref _scopes.Items;

    private readonly int Add<T>(SyntaxKind kind, SourceSpan span, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, span, parent, payload);
    }

    private readonly SourceSpan Span(int start, int end) => _jison.Span(start, end, _source.Length);

    private readonly SourceSpan Span(SourceSpan view) => view.IsEmpty ? default : Span(view.Start, view.End);

    /// <summary>Reports <paramref name="code"/> over the statement at <paramref name="start"/> and resumes behind what was read of it.</summary>
    private void Fail(int start, DiagnosticCode code) => Fail(Trimmed(start, TextEnd(start)), code);

    private void Fail(SourceSpan span, DiagnosticCode code) {
        _document.Error(span, code);
        _p = TextEnd(_p);
    }

    /// <summary>Ends a statement at <paramref name="end"/>, where the next one starts, and returns its source span.</summary>
    private SourceSpan Finish(int start, int end) {
        _p = end;
        SourceSpan span = Trimmed(start, end);
        _previousEnd = span.End;
        return span;
    }

    private void Run() {
        while (_p < _n) {
            if (JavaScriptWhitespace.IsSpace(_text[_p]) || _text[_p] == ';')
                _p++;
            else if (IsComment(_p))
                _p = LineEnd(_p);
            else
                break;
        }
        if (_p < _n)
            Header();
        while (_p < _n)
            Statement();

        if (_diagram < 0)
            _document.Error(default, DiagnosticCode.ExpectedHeader);
        // An unclosed block spans to the last statement, like one closed there.
        for (int i = Scopes.Count - 1; i >= 0; i--) {
            CloseBranch(Scopes[i]);
            ref SyntaxRow row = ref _document.Row(Scopes[i].Row);
            row.Span = SourceSpan.FromBounds(row.Span.Start, _previousEnd);
            _document.Error(row.Span, DiagnosticCode.UnclosedBlock);
        }
        Activations();
    }

    private void Header() {
        int start = _p;
        bool known = KeywordAt(start, out int word) == Key.Header;
        SourceSpan span = Finish(start, known ? word : TextEnd(start));
        _diagram = _container = Add(SyntaxKind.SequenceDiagram, SourceSpan.FromBounds(span.Start, _source.Length), 0, new SequenceDiagramData { Keyword = span });
        if (!known)
            _document.Error(span, DiagnosticCode.ExpectedHeader);
    }

    private void Statement() {
        int start = _p;
        char first = _text[start];
        if (JavaScriptWhitespace.IsSpace(first)) {
            _p = Spaces(start);
            return;
        }
        if (first == ';') {
            _p++;
            return;
        }
        if (IsComment(start)) {
            _p = LineEnd(start);
            return;
        }
        if (start >= _clean) {
            int end = TextEnd(start);
            if (_text[start..end].IndexOfAny(s_controls) is var control and >= 0) {
                _document.Error(Span(start + control, start + control + 1), DiagnosticCode.ControlCharacter);
                _p = end;
                return;
            }
            _clean = end;
        }

        Key key = KeywordAt(start, out int word);
        // A box holds participant lines only: another line means its `end` is missing. The box closes here and the line is read as
        // any other; the `end` that may still come for it closes nothing.
        if (InBox && key is not (Key.Participant or Key.Actor or Key.Destroy or Key.End)) {
            _document.Error(Trimmed(start, TextEnd(start)), DiagnosticCode.InvalidBox);
            CloseScope(_previousEnd);
            _closedBox = Scopes.Count;
        }
        if (key != Key.None)
            _p = word;
        switch (key) {
            case Key.Participant:
                Participant(start, SequenceParticipantKind.Participant, created: false);
                return;
            case Key.Actor:
                Participant(start, SequenceParticipantKind.Actor, created: false);
                return;
            case Key.Create:
                Create(start);
                return;
            case Key.Destroy:
                Target(SyntaxKind.SequenceDestroy, start, activate: false);
                return;
            case Key.Activate:
                Target(SyntaxKind.SequenceActivation, start, activate: true);
                return;
            case Key.Deactivate:
                Target(SyntaxKind.SequenceActivation, start, activate: false);
                return;
            case Key.Title:
                Title(start);
                return;
            case Key.Accessible:
                Accessible(start);
                return;
            case Key.Autonumber:
                Autonumber(start, word);
                return;
            case Key.Box:
                Box(start, word);
                return;
            case Key.End:
                End(start, word);
                return;
            case Key.Loop:
                Block(SequenceBlockKind.Loop, start, word);
                return;
            case Key.Alt:
                Block(SequenceBlockKind.Alt, start, word);
                return;
            case Key.Opt:
                Block(SequenceBlockKind.Opt, start, word);
                return;
            case Key.Par or Key.ParOver:
                Block(SequenceBlockKind.Par, start, word);
                return;
            case Key.Critical:
                Block(SequenceBlockKind.Critical, start, word);
                return;
            case Key.Break:
                Block(SequenceBlockKind.Break, start, word);
                return;
            case Key.Rect:
                Block(SequenceBlockKind.Rect, start, word);
                return;
            case Key.Else:
                Branch(SequenceBranchKind.Else, SequenceBlockKind.Alt, start, word);
                return;
            case Key.And:
                Branch(SequenceBranchKind.And, SequenceBlockKind.Par, start, word);
                return;
            case Key.Option:
                Branch(SequenceBranchKind.Option, SequenceBlockKind.Critical, start, word);
                return;
            case Key.Links or Key.Link or Key.Properties or Key.Details:
                Menu(start, key);
                return;
            case Key.Note:
                Note(start, word);
                return;
            case Key.None:
                Message(start);
                return;
            default:
                // Mermaid reads the keyword and what follows as an actor's name, and fails at what ends it.
                Fail(Span(ActorEnd(start), TextEnd(start)), DiagnosticCode.InvalidMessage);
                return;
        }
    }

    /// <summary>Where an actor's name read from <paramref name="at"/> ends: at an arrow's character, a colon, a comma, a <c>;</c> or the line's end.</summary>
    private readonly int ActorEnd(int at) {
        while (at < _n && _text[at] is not ('-' or '>' or ':' or ',' or ';' or '\n'))
            at++;
        return at;
    }

    private readonly bool InBox => Scopes.Count > 0 && _document.Row(Scopes[Scopes.Count - 1].Row).Kind == SyntaxKind.SequenceBox;

    // ----- participants -----

    /// <summary>
    /// The id after <c>participant</c>, <c>actor</c>, <c>destroy</c>, <c>activate</c> or <c>deactivate</c>: one word when
    /// <c>@{</c> or <c>as</c> follows it, else the rest of the line. The position moves to the <c>{</c>, past <c>as</c> or past
    /// the id. Reports what is no id.
    /// </summary>
    private bool DeclaredId(int statement, out int start, out int end, out IdTail tail) {
        start = end = Blanks(_p);
        tail = IdTail.None;
        if (_text[start] == '\n') {
            Fail(Span(start, start), DiagnosticCode.InvalidIdentifier); // Mermaid: at the line's end, where the id should be
            return false;
        }
        if (_text[start] == '#') {
            Fail(statement, DiagnosticCode.InvalidIdentifier);
            return false;
        }
        while (!JavaScriptWhitespace.IsSpace(_text[end]) && !s_idStops.Contains(_text[end]))
            end++;
        if (end > start) {
            int next = Blanks(end);
            if (At(next) == '@' && At(next + 1) == '{')
                (tail, _p) = (IdTail.Metadata, next + 1);
            else if (next > end && AliasAt(next))
                (tail, _p) = (IdTail.Alias, next + 2);
        }
        if (tail == IdTail.None) {
            end += _text[end..].IndexOfAny(s_idStops);
            // A run that meets another character ends at its last `#`, which opens a comment.
            if (_text[end] is not ('\n' or ';'))
                end = start + Math.Max(0, _text[start..end].LastIndexOf('#'));
            _p = end;
            if (end == start) {
                SourceSpan bad = Trimmed(start, TextEnd(start));
                Fail(bad.IsEmpty ? Trimmed(statement, start) : bad, DiagnosticCode.InvalidIdentifier);
                return false;
            }
            while (JavaScriptWhitespace.IsSpace(_text[end - 1]))
                end--;
        }
        if (IsWellFormed(_text[start..end]))
            return true;
        Fail(Span(start, end), DiagnosticCode.InvalidIdentifier);
        return false;
    }

    /// <summary><c>as\s</c>.</summary>
    private readonly bool AliasAt(int at) => Literal("as", at) && JavaScriptWhitespace.IsSpace(At(at + 2));

    private void Participant(int start, SequenceParticipantKind kind, bool created, bool bare = false) {
        if (!DeclaredId(start, out int id, out int idEnd, out IdTail tail))
            return;
        if (bare && tail != IdTail.None) {
            Fail(start, DiagnosticCode.InvalidIdentifier);
            return;
        }
        int end = idEnd;
        SequenceMetadataValue metadataAlias = default;
        if (tail == IdTail.Metadata) {
            // Settings run to the first `}`, on this line or a later one; one inside a string on this line is text.
            int open = _p, limit = LineEnd(open);
            int close = Brace(open);
            bool block = false;
            if (close >= limit) {
                limit = close + 1;
                block = _text[(open + 1)..close].Trim().Contains('\n');
            }
            if (!SequenceMetadata.TryRead(_text, open, limit, block, out end, out SequenceMetadataValue type, out metadataAlias, out SourceSpan invalid)) {
                if (close < 0) {
                    // No `}` closes the settings: Mermaid's lexer reads them to the end of the text, and fails there.
                    int eof = SourceLines.EndOfText(_source);
                    Fail(new SourceSpan(eof, 0), DiagnosticCode.InvalidParticipant);
                    return;
                }
                // The participant stands without its settings, and the statement goes on behind them.
                _document.Error(Span(open - 1, invalid.End), DiagnosticCode.InvalidParticipant); // Mermaid: at the `@`
                end = Brace(Math.Max(open, invalid.Start)) is var after && after >= 0 && after < limit ? after + 1 : close + 1;
                type = metadataAlias = default;
            }
            int rest = Blanks(end);
            _p = rest;
            if (rest > end && AliasAt(rest))
                (tail, _p) = (IdTail.Alias, rest + 2);
            else if (!EndsStatement(rest)) {
                Fail(rest, DiagnosticCode.UnexpectedToken);
                return;
            }

            if (type.Token.Length > 0 && type.Kind != Diagrams.Json.JsonDatumKind.Null) {
                SequenceParticipantKind? known = type.Matches(_text, "participant") ? SequenceParticipantKind.Participant
                    : type.Matches(_text, "actor") ? SequenceParticipantKind.Actor
                    : type.Matches(_text, "boundary") ? SequenceParticipantKind.Boundary
                    : type.Matches(_text, "control") ? SequenceParticipantKind.Control
                    : type.Matches(_text, "entity") ? SequenceParticipantKind.Entity
                    : type.Matches(_text, "database") ? SequenceParticipantKind.Database
                    : type.Matches(_text, "collections") ? SequenceParticipantKind.Collections
                    : type.Matches(_text, "queue") ? SequenceParticipantKind.Queue : null;
                if (known is null)
                    _document.Report(DiagnosticSeverity.Warning, Span(type.Inner), DiagnosticCode.InvalidSetting);
                kind = known ?? SequenceParticipantKind.Participant;
            }
        }

        bool hasAlias = tail == IdTail.Alias;
        int alias = 0, aliasEnd = 0;
        if (hasAlias) {
            alias = Blanks(_p);
            aliasEnd = TextEnd(alias);
            end = aliasEnd == alias ? _p : aliasEnd;
            _p = aliasEnd;
        }
        SourceSpan idSpan = Span(id, idEnd);
        SourceSpan span = Trimmed(start, end);
        int row = Find(idSpan);
        if (row < 0) {
            row = AddParticipant(_container, span, new SequenceParticipantData { Id = idSpan, Kind = kind, Created = created });
            if (created)
                (_created, _createdId) = (span, idSpan);
        }
        else if (created) {
            Fail(span, DiagnosticCode.DuplicateIdentifier);
            return;
        }
        else {
            // A participant stays in its box, and can be in one box only.
            int parent = _document.Row(row).Parent;
            if (_document.Row(parent).Kind != SyntaxKind.SequenceBox)
                _document.Reparent(row, _container);
            else if (InBox && parent != _container) {
                Fail(span, DiagnosticCode.InvalidBox);
                return;
            }
            _document.Row(row).Span = span;
        }
        _previousEnd = span.End;

        ref SequenceParticipantData data = ref ParticipantData(row);
        data.Implicit = false;
        bool settingsAlias = metadataAlias.IsString && !metadataAlias.Inner.IsEmpty;
        if (hasAlias) {
            int text = TextStart(_text, alias, aliasEnd, out data.Wrap, out SourceSpan wrap);
            data.WrapSpan = Span(wrap);
            data.Alias = Trimmed(text, aliasEnd);
            data.AliasForm = TextForm.Plain;
            // `as` with the id again says nothing, so the alias in the settings stands.
            settingsAlias &= data.Alias.Of(_source).SequenceEqual(idSpan.Of(_source));
        }
        if (settingsAlias) {
            data.Alias = Span(metadataAlias.Inner);
            data.AliasForm = metadataAlias.Form;
            if (!hasAlias)
                (data.Wrap, data.WrapSpan) = (SequenceTextWrap.Default, default);
        }
        // Without a label, a declaration changes nothing about a participant that is already there.
        if (hasAlias || settingsAlias)
            (data.Kind, data.HasAlias) = (kind, true);
    }

    /// <summary>Well-formed Unicode without control characters.</summary>
    private static bool IsWellFormed(ReadOnlySpan<char> id) {
        for (int at = 0; at < id.Length; at++) {
            char value = id[at];
            if (value is '\ufffe' or '\uffff' || char.IsControl(value))
                return false;
            if (char.IsHighSurrogate(value)) {
                if (at + 1 == id.Length || !char.IsLowSurrogate(id[at + 1]))
                    return false;
                at++;
            }
            else if (char.IsLowSurrogate(value))
                return false;
        }

        return true;
    }

    /// <summary>Where text starts after an optional wrapping prefix.</summary>
    internal static int TextStart(ReadOnlySpan<char> source, int start, int end, out SequenceTextWrap wrap, out SourceSpan wrapSpan) {
        while (start < end && char.IsWhiteSpace(source[start]))
            start++;
        ReadOnlySpan<char> text = source[start..end];
        int colon = text.StartsWith(':') ? 1 : 0;
        ReadOnlySpan<char> prefix = text[colon..];
        wrap = prefix.StartsWith("wrap:") ? SequenceTextWrap.Wrap : prefix.StartsWith("nowrap:") ? SequenceTextWrap.NoWrap : SequenceTextWrap.Default;
        int length = wrap == SequenceTextWrap.Wrap ? 5 + colon : wrap == SequenceTextWrap.NoWrap ? 7 + colon : 0;
        wrapSpan = length == 0 ? default : new SourceSpan(start, length);
        start += length;
        while (start < end && char.IsWhiteSpace(source[start]))
            start++;
        return start;
    }

    private void Create(int start) {
        Key key = KeywordAt(Blanks(_p), out int word);
        if (key is not (Key.Participant or Key.Actor or Key.Destroy)) {
            Fail(start, DiagnosticCode.InvalidParticipant);
            return;
        }
        _p = word;
        // `create destroy X` creates too, but takes the id alone.
        Participant(start, key == Key.Actor ? SequenceParticipantKind.Actor : SequenceParticipantKind.Participant, created: true, bare: key == Key.Destroy);
    }

    private readonly ref SequenceParticipantData ParticipantData(int row) => ref _participants.Items[_document.Row(row).Payload];

    private int AddParticipant(int parent, SourceSpan span, in SequenceParticipantData data) {
        int row = Add(SyntaxKind.SequenceParticipant, span, parent, data);
        AddName(data.Id, row);
        return row;
    }

    /// <summary>Registers the row an id stands for. An id that holds something cut is found by its text without that.</summary>
    private readonly void AddName(SourceSpan id, int row) {
        _document.AddId(id, row);
        if (IsCut(id)) {
            ref SequenceDiagramData diagram = ref _document.Table<SequenceDiagramData>().Items[_document.Row(_diagram).Payload];
            (diagram.CutIds ??= [])[CutText.Cooked(id.Of(_source))] = row;
        }
    }

    /// <summary>The participant row for an identifier, adding an implicit one under the diagram on first mention.</summary>
    private int Mention(SourceSpan id) => Find(id) is var row and >= 0 ? row
        : AddParticipant(_diagram, id, new SequenceParticipantData { Id = id, Implicit = true });

    /// <summary>The row of the participant written as <paramref name="id"/>, or -1. A directive or comment line inside an id is no part of it.</summary>
    private readonly int Find(SourceSpan id) {
        int row = _document.FindId(id.Of(_source));
        if (row >= 0)
            return row;
        ref SequenceDiagramData diagram = ref _document.Table<SequenceDiagramData>().Items[_document.Row(_diagram).Payload];
        return IsCut(id) ? diagram.Find(_document, CutText.Cooked(id.Of(_source))) : diagram.Find(_document, id.Of(_source));
    }

    /// <summary>Whether Mermaid's preprocessing cut something from <paramref name="id"/>: a directive, or a comment line behind a line separator.</summary>
    private readonly bool IsCut(SourceSpan id) {
        ReadOnlySpan<char> text = id.Of(_source);
        int percent = text.IndexOf("%%", StringComparison.Ordinal);
        return percent >= 0 && (text[percent..].Contains("%%{", StringComparison.Ordinal) || text.IndexOfAny("\r\n\u2028\u2029") >= 0);
    }

    private readonly bool Same(SourceSpan left, SourceSpan right) => left.Of(_source).SequenceEqual(right.Of(_source))
        || ((IsCut(left) || IsCut(right)) && CutText.Cooked(left.Of(_source)) == CutText.Cooked(right.Of(_source)));

    /// <summary>
    /// <c>destroy</c>, <c>activate</c> and <c>deactivate</c> name a participant without adding it, so one added later keeps its own
    /// place; <see cref="Activations"/> finds it then.
    /// </summary>
    private void Target(SyntaxKind kind, int start, bool activate) {
        if (!DeclaredId(start, out int id, out int end, out IdTail tail))
            return;
        if (tail != IdTail.None) {
            Fail(start, DiagnosticCode.InvalidIdentifier);
            return;
        }
        SourceSpan span = Finish(start, _p), name = Span(id, end);
        Add(kind, span, _container, new SequenceTargetData { Participant = -1, Id = name, Activate = activate });
        if (kind == SyntaxKind.SequenceDestroy)
            (_destroyed, _destroyedId) = (span, name);
    }

    /// <summary>Finds the participants of the <see cref="Target"/> statements, and reports each deactivation of one that is not active.</summary>
    private readonly void Activations() {
        SideTable<SequenceTargetData> targets = _document.Table<SequenceTargetData>();
        SideTable<SequenceMessageData> messages = _document.Table<SequenceMessageData>();
        for (int row = 1; row < _document.NodeCount; row++) {
            SyntaxRow item = _document.Row(row);
            if (item.Kind is SyntaxKind.SequenceActivation or SyntaxKind.SequenceDestroy) {
                ref SequenceTargetData target = ref targets.Items[item.Payload];
                int named = Find(target.Id);
                if (named >= 0 && _document.Row(named).Kind == SyntaxKind.SequenceParticipant)
                    target.Participant = named;
                if (item.Kind == SyntaxKind.SequenceDestroy)
                    continue;
                if (target.Participant >= 0) {
                    Activate(ref ParticipantData(named).Active, target.Activate, item.Span);
                    continue;
                }
                // No statement adds this participant, so the first statement that names it counts for it.
                if (named < 0)
                    AddName(target.Id, named = row);
                Activate(ref targets.Items[_document.Row(named).Payload].Active, target.Activate, item.Span);
            }
            else if (item.Kind == SyntaxKind.SequenceMessage) {
                ref SequenceMessageData message = ref messages.Items[item.Payload];
                if (message.Activation == SequenceActivationChange.Activate)
                    Activate(ref ParticipantData(message.To).Active, true, message.Operator);
                else if (message.Activation == SequenceActivationChange.Deactivate)
                    Activate(ref ParticipantData(message.From).Active, false, message.Operator);
            }
        }
    }

    private readonly void Activate(ref int active, bool start, SourceSpan span) {
        if (start)
            active++;
        else if (active > 0)
            active--;
        else
            _document.Error(span, DiagnosticCode.InactiveParticipant);
    }

    // ----- messages, notes and menus -----

    /// <summary>
    /// The next participant of a message, note or menu. A keyword is none, nor is a number with a blank behind it, as in Mermaid's
    /// lexer. Reports what is no participant.
    /// </summary>
    private bool Actor(int statement, out SourceSpan id) {
        int start = _p = Skip(_p);
        id = default;
        if (KeywordAt(start, out int word) != Key.None) {
            Fail(Span(start, word), DiagnosticCode.ReservedIdentifier);
            return false;
        }
        if (s_actorStops.Contains(_text[start])) {
            // Mermaid 13 reports what stands where the id should be (`A->>: x` at its `:`, a line break where it is).
            Fail(start == statement ? Trimmed(statement, TextEnd(statement)) : Span(start, start + 1), DiagnosticCode.InvalidIdentifier);
            return false;
        }
        if (NumberEnd(start) is var number and > 0 && _text[number] is ' ' or '\n') {
            Fail(Span(start, number), DiagnosticCode.InvalidIdentifier);
            return false;
        }
        int end = start + _text[start..].IndexOfAny(s_actorStops);
        while (!IsArrowPrefix(end)) {
            int next = end;
            while (_text[next] == '-')
                next++;
            if (s_actorTailStops.Contains(_text[next]))
                break;
            end = next + _text[next..].IndexOfAny(s_actorTailStops);
        }
        _p = end;
        id = Trimmed(start, end);
        if (IsWellFormed(_text[start..end].Trim()))
            return true;
        Fail(id, DiagnosticCode.InvalidIdentifier);
        return false;
    }

    /// <summary>The lookahead that ends a participant: <c>-x</c>, <c>-)</c>, <c>--</c>, <c>-\</c>, <c>-/</c>, <c>-|\</c>, <c>-|/</c>, <c>/|-</c>, <c>\|-</c>, <c>//-</c>, <c>\\-</c> or <c>()</c>.</summary>
    private readonly bool IsArrowPrefix(int at) => (_text[at], At(at + 1), At(at + 2)) is
        ('-', 'x' or 'X' or ')' or '\\' or '/' or '-', _) or ('-', '|', '\\' or '/')
        or ('/', '|' or '/', '-') or ('\\', '|' or '\\', '-') or ('(', ')', _);

    private static int ArrowAt(ReadOnlySpan<char> text) {
        if (text is ['-' or '<' or '/' or '\\', ..]) {
            for (int i = 0; i < s_arrows.Length; i++) {
                string arrow = s_arrows[i].Text;
                if (text.Length >= arrow.Length && Ascii.EqualsIgnoreCase(text[..arrow.Length], arrow))
                    return i;
            }
        }
        return -1;
    }

    private readonly bool Parentheses(int at) => At(at) == '(' && At(at + 1) == ')';

    private void Message(int start) {
        if (ArrowAt(_text[start..]) is var bare and >= 0) {
            Fail(Span(start, start + s_arrows[bare].Text.Length), DiagnosticCode.InvalidIdentifier);
            return;
        }
        // Mermaid's grammar skips a character that no rule takes between statements.
        if (_text[start] is '/' or '\\' or '<' or '>' or ')' || (_text[start] == '(' && !Parentheses(start))) {
            _p = start + 1;
            return;
        }
        if (!Actor(start, out SourceSpan from))
            return;
        _p = Skip(_p);
        bool fromCentral = Parentheses(_p);
        if (fromCentral)
            _p = Skip(_p + 2);
        int arrowStart = _p, index = ArrowAt(_text[arrowStart..]);
        if (index < 0) {
            int end = arrowStart;
            while (_text[end] is '<' or '-' or '>')
                end++;
            // Mermaid fails at what follows the actor where an arrow should.
            Fail(end > arrowStart ? Span(arrowStart, end) : Span(arrowStart, Math.Max(arrowStart, TextEnd(start))), DiagnosticCode.InvalidMessage);
            return;
        }
        Arrow arrow = s_arrows[index];
        int arrowEnd = _p = arrowStart + arrow.Text.Length;
        // Right behind an arrow, blanks may hold line breaks, and `+` or `-` is the activation, never the start of another arrow.
        if (_text[_p] != '\n')
            _p = Spaces(_p);
        SequenceActivationChange activation = SequenceActivationChange.None;
        bool toCentral = false;
        if (!fromCentral && At(_p) is '+' or '-')
            activation = _text[_p++] == '+' ? SequenceActivationChange.Activate : SequenceActivationChange.Deactivate;
        else {
            _p = Skip(_p);
            toCentral = Parentheses(_p);
            if (toCentral)
                _p += 2;
        }
        if (!Actor(start, out SourceSpan to))
            return;
        int after = Blanks(_p);
        if (!Text(out int text, out int textEnd)) {
            // Where its text should start, when that is on the statement's line.
            if (_text[start..after].Contains('\n'))
                Fail(start, DiagnosticCode.InvalidMessage);
            else
                Fail(Span(after, Math.Max(after, TextEnd(start))), DiagnosticCode.InvalidMessage);
            return;
        }
        SourceSpan span = Finish(start, textEnd);
        text = TextStart(_text, text, textEnd, out SequenceTextWrap wrap, out SourceSpan wrapSpan);
        int fromRow = Mention(from);
        int toRow = Mention(to);
        Lifetimes(from, to);
        Add(SyntaxKind.SequenceMessage, span, _container, new SequenceMessageData {
            From = fromRow,
            To = toRow,
            FromSpan = from,
            ToSpan = to,
            Operator = Span(arrowStart, arrowEnd),
            Text = Trimmed(text, textEnd),
            Wrap = wrap,
            WrapSpan = Span(wrapSpan),
            Line = arrow.Line,
            Head = arrow.Head,
            Bidirectional = arrow.Both,
            Reverse = arrow.Reverse,
            FromCentral = fromCentral,
            ToCentral = toCentral,
            Activation = activation,
        });
    }

    private const string CreateMessage = "A participant is created here, so the next message must go to it.";
    private const string DestroyMessage = "A participant is destroyed here, so the next message must come from it or go to it.";

    /// <summary>The message after <c>create</c> goes to the new participant; the one after <c>destroy</c> comes from or goes to its participant.</summary>
    private void Lifetimes(SourceSpan from, SourceSpan to) {
        if (!_createdId.IsEmpty) {
            if (!Same(to, _createdId))
                _document.Report(DiagnosticSeverity.Error, _created, DiagnosticCode.InvalidParticipant, CreateMessage, default);
            _createdId = default;
        }
        else if (!_destroyedId.IsEmpty) {
            if (!Same(to, _destroyedId) && !Same(from, _destroyedId))
                _document.Report(DiagnosticSeverity.Error, _destroyed, DiagnosticCode.InvalidParticipant, DestroyMessage, default);
            _destroyedId = default;
        }
    }

    /// <summary>The <c>:</c> that comes next and the text behind it.</summary>
    private bool Text(out int start, out int end) {
        _p = Skip(_p);
        start = end = _p + 1;
        if (At(_p) != ':')
            return false;
        end = TextEnd(start);
        return true;
    }

    private void Note(int start, int word) {
        Key place = KeywordAt(Skip(word), out int after);
        if (place is not (Key.Over or Key.LeftOf or Key.RightOf)) {
            Fail(start, DiagnosticCode.InvalidNote);
            return;
        }
        _p = after;
        if (!Actor(start, out SourceSpan first))
            return;
        _p = Skip(_p);
        SourceSpan second = first;
        if (At(_p) == ',') {
            if (place != Key.Over) {
                Fail(Span(_p, _p + 1), DiagnosticCode.InvalidNote);
                return;
            }
            _p++;
            if (!Actor(start, out second))
                return;
        }
        if (!Text(out int text, out int textEnd)) {
            Fail(start, DiagnosticCode.InvalidNote);
            return;
        }
        SourceSpan span = Finish(start, textEnd);
        text = TextStart(_text, text, textEnd, out SequenceTextWrap wrap, out SourceSpan wrapSpan);
        int firstRow = Mention(first);
        int secondRow = Mention(second);
        Add(SyntaxKind.SequenceNote, span, _container, new SequenceNoteData {
            First = firstRow,
            Second = secondRow,
            FirstSpan = first,
            SecondSpan = second,
            Text = Trimmed(text, textEnd),
            Wrap = wrap,
            WrapSpan = Span(wrapSpan),
            Placement = place switch {
                Key.LeftOf => SequenceNotePlacement.LeftOf,
                Key.RightOf => SequenceNotePlacement.RightOf,
                _ => SequenceNotePlacement.Over,
            },
        });
    }

    /// <summary>
    /// <c>links</c>, <c>link</c>, <c>properties</c> and <c>details</c>: a menu of a participant, which they add. There is nothing to
    /// open in a drawing: Mermaid 13's SVG holds no menu either (its interactions plugin builds one in the page). The statement is kept
    /// as a <see cref="Syntax.Setting"/> a host can read. Like Mermaid 13 (diagram-sequence parser/normalise.ts menuData), the text of
    /// <c>links</c> and <c>properties</c>, past any <c>wrap:</c>, must be a JSON value, or the statement is ignored with a warning.
    /// </summary>
    private void Menu(int start, Key key) {
        if (!Actor(start, out SourceSpan id))
            return;
        if (!Text(out int text, out int end)) {
            Fail(start, DiagnosticCode.InvalidMessage);
            return;
        }
        SourceSpan span = Finish(start, end);
        Mention(id);
        Syntax.Setting.Add(_document, span.Start, span.End, _container);
        if (key is Key.Links or Key.Properties) {
            // The text is read where the parser reads it, which a cut directive can make differ from the source's offsets.
            int data = TextStart(_text, text, end, out _, out _), last = end;
            while (last > data && JavaScriptWhitespace.IsSpace(_text[last - 1]))
                last--;
            if (!DirectiveJson.IsValid(_text[data..last], apostrophes: false))
                _document.Report(DiagnosticSeverity.Warning, Trimmed(text - 1, end), DiagnosticCode.InvalidMenuData);
        }
    }

    // ----- titles and autonumber -----

    /// <summary><c>title\s[^#\n;]+</c> and <c>title:\s[^#\n;]+</c>: the one blank may be a line break.</summary>
    private readonly bool TitleAt(int at, out int value) {
        value = at + 5;
        if (!Literal("title", at))
            return false;
        if (At(value) == ':')
            value++;
        return JavaScriptWhitespace.IsSpace(At(value)) && ++value < _n && TextEnd(value) > value;
    }

    private void Title(int start) {
        TitleAt(start, out int value);
        int end = TextEnd(value);
        Add(SyntaxKind.Title, Finish(start, end), _diagram, new PreambleData { Value = Trimmed(value, end) });
    }

    /// <summary><c>accTitle\s*:</c>, <c>accDescr\s*:</c> and <c>accDescr\s*\{</c>; <paramref name="mark"/> is the <c>:</c> or <c>{</c>.</summary>
    private readonly bool AccessibleAt(int at, out int mark) {
        mark = at;
        bool title = Literal("acctitle", at);
        if (!title && !Literal("accdescr", at))
            return false;
        mark = Spaces(at + 8);
        return At(mark) == ':' || (!title && At(mark) == '{');
    }

    private void Accessible(int start) {
        AccessibleAt(start, out int mark);
        int value = Math.Min(Spaces(mark + 1), _n - 1);
        bool block = _text[mark] == '{';
        int close = block ? _text[value..].IndexOf('}') : -1;
        int end = !block ? LineEnd(value) : close >= 0 ? value + close : _n;
        // A description whose `}` is missing takes the rest of the diagram. Mermaid accepts that and says nothing.
        if (block && close < 0)
            _document.Report(DiagnosticSeverity.Warning, Trimmed(start, LineEnd(start)), DiagnosticCode.UnclosedDescription);
        SourceSpan text = Trimmed(value, end);
        SourceSpan span = Finish(start, block ? Math.Min(end + 1, _n) : end);
        Preamble.AddAccessible(_document, _text[start + 3] is 't' or 'T', span.Start, span.End, text, block);
    }

    private void Autonumber(int start, int word) {
        var data = new SequenceAutonumberData { Step = 1 };
        int first = Blanks(word), at = word, end = word;
        if (KeywordAt(Skip(word), out int off) == Key.Off) {
            data.Off = true;
            at = end = off;
        }
        else if (Number(ref at, ref end, out data.StartSpan, out data.Start) && Number(ref at, ref end, out data.StepSpan, out double step))
            data.Step = step;
        _p = Blanks(at);
        if (EndsStatement(_p))
            Add(SyntaxKind.SequenceAutonumber, Finish(start, end), _container, data);
        else
            Fail(first, DiagnosticCode.InvalidAutonumber);
    }

    /// <summary>
    /// The next number, with a blank or line break behind it, or a <c>;</c>, where Mermaid's lexer reads a participant instead. It may
    /// stand on a later line when a blank ends this one.
    /// </summary>
    private readonly bool Number(ref int at, ref int end, out SourceSpan span, out double value) {
        int start = Skip(at), stop = NumberEnd(start);
        (span, value) = (default, 0);
        if (stop < 0 || _text[stop] is not (' ' or '\n' or ';'))
            return false;
        at = end = stop;
        span = Span(start, stop);
        return SequenceNumbering.TryRead(_text[start..stop], out value);
    }

    /// <summary>The end of <c>[0-9]+(\.[0-9]{1,2})?|\.[0-9]{1,2}</c> at <paramref name="at"/>, or -1.</summary>
    private readonly int NumberEnd(int at) {
        int end = at;
        while (char.IsAsciiDigit(At(end)))
            end++;
        if (At(end) == '.' && char.IsAsciiDigit(At(end + 1)))
            return char.IsAsciiDigit(At(end + 2)) ? end + 3 : end + 2;
        return end > at ? end : -1;
    }

    // ----- blocks and boxes -----

    /// <summary>A block's or branch's keyword and the label behind it, without a wrapping prefix.</summary>
    private SequenceBlockData BlockData(int start, int word) {
        int label = Blanks(word), end = TextEnd(label);
        _p = end;
        label = TextStart(_text, label, end, out _, out _);
        return new() { Keyword = Span(start, word), Label = Trimmed(label, end), Header = Trimmed(start, end) };
    }

    private void Block(SequenceBlockKind kind, int start, int word) {
        SequenceBlockData data = BlockData(start, word);
        data.Block = kind;
        int row = Add(SyntaxKind.SequenceBlock, data.Header, _container, data);
        Scopes.Add(new SequenceScope { Row = row, Container = row });
        _container = row;
        _previousEnd = data.Header.End;
    }

    private void Branch(SequenceBranchKind kind, SequenceBlockKind owner, int start, int word) {
        if (Scopes.Count == 0) {
            Fail(start, DiagnosticCode.MisplacedBranch);
            return;
        }

        ref SequenceScope scope = ref Scopes[Scopes.Count - 1];
        ref SyntaxRow block = ref _document.Row(scope.Row);
        if (block.Kind != SyntaxKind.SequenceBlock || _document.Table<SequenceBlockData>().Items[block.Payload].Block != owner) {
            Fail(Span(start, word), DiagnosticCode.MisplacedBranch);
            return;
        }

        CloseBranch(scope);
        SequenceBlockData data = BlockData(start, word);
        data.Branch = kind;
        scope.Container = Add(SyntaxKind.SequenceBranch, data.Header, scope.Row, data);
        _container = scope.Container;
        _previousEnd = data.Header.End;
    }

    private void Box(int start, int word) {
        int color = Blanks(word), colorEnd = color;
        // `#hex` is a colour here; Mermaid's lexer reads a comment and loses the title behind it.
        if (_text[color] == '#' && _text[(color + 1)..].IndexOfAnyExcept(s_wordCharacters) is (3 or 4 or 6 or 8) and var hex && IsHex(_text.Slice(color + 1, hex)))
            colorEnd += 1 + hex;
        int end = TextEnd(colorEnd);
        if (colorEnd == color)
            colorEnd += SequenceBoxColor.Length(_text[color..end]);

        int text = TextStart(_text, colorEnd, end, out SequenceTextWrap wrap, out _);
        int row = Add(SyntaxKind.SequenceBox, Finish(start, end), _container, new SequenceBoxData {
            Color = Span(color, colorEnd),
            Label = Trimmed(colorEnd, end),
            Title = Trimmed(text, end),
            Wrap = wrap,
        });
        Scopes.Add(new SequenceScope { Row = row, Container = row });
        _container = row;
    }

    private static bool IsHex(ReadOnlySpan<char> text) {
        foreach (char c in text) {
            if (!char.IsAsciiHexDigit(c))
                return false;
        }
        return true;
    }

    private void End(int start, int end) {
        if (_closedBox == Scopes.Count) {
            _closedBox = -1;
            Finish(start, end);
            return;
        }
        if (Scopes.Count == 0) {
            Fail(Span(start, end), DiagnosticCode.UnmatchedEnd);
            return;
        }
        // A branch ends at the statement before the `end`.
        CloseBranch(Scopes[Scopes.Count - 1]);
        CloseScope(Finish(start, end).End);
    }

    /// <summary>Closes the innermost block or box at source position <paramref name="end"/>.</summary>
    private void CloseScope(int end) {
        ref PooledBuffer<SequenceScope> scopes = ref Scopes;
        ref SyntaxRow row = ref _document.Row(scopes[scopes.Count - 1].Row);
        row.Span = SourceSpan.FromBounds(row.Span.Start, end);
        scopes.RemoveLast();
        _container = scopes.Count == 0 ? _diagram : scopes[scopes.Count - 1].Container;
    }

    /// <summary>Extends the open branch, if any, over the statements read since its header.</summary>
    private readonly void CloseBranch(in SequenceScope scope) {
        if (scope.Container == scope.Row)
            return;
        ref SyntaxRow branch = ref _document.Row(scope.Container);
        branch.Span = SourceSpan.FromBounds(branch.Span.Start, Math.Max(branch.Span.End, _previousEnd));
    }

    // ----- scanning: the view ends with a line break, which every run of text stops at -----

    private readonly char At(int at) => at < _n ? _text[at] : '\0';

    /// <summary>Whether <paramref name="word"/> (lower case) is at <paramref name="at"/>, in any ASCII case.</summary>
    private readonly bool Literal(string word, int at) => at + word.Length <= _n && Ascii.EqualsIgnoreCase(_text.Slice(at, word.Length), word);

    /// <summary>The keyword that Mermaid's lexer reads at <paramref name="at"/>, and where its word ends.</summary>
    private readonly Key KeywordAt(int at, out int end) {
        ReadOnlySpan<char> rest = _text[at..];
        int length = rest.IndexOfAnyExcept(s_wordCharacters);
        end = at + length;
        if (length == 0)
            return Key.None;
        char first = char.ToLowerInvariant(rest[0]);
        foreach ((string word, Key key) in s_keywords) {
            if (word[0] != first || word.Length != length || !Ascii.EqualsIgnoreCase(rest[..length], word))
                continue;
            if (key is not (Key.Links or Key.Link or Key.Properties or Key.Details))
                return key;
            // A menu keyword needs blanks and the start of a participant behind it; else it is a participant itself.
            int next = end;
            while (_text[next] is ' ' or '\t')
                next++;
            return next > end && !JavaScriptWhitespace.IsSpace(_text[next]) && !s_menuStops.Contains(_text[next]) ? key : Key.None;
        }
        if (first is 'l' or 'r') {
            string placement = first == 'l' ? "left of" : "right of";
            int after = at + placement.Length;
            if (Literal(placement, at) && !s_wordCharacters.Contains(At(after))) {
                end = after;
                return first == 'l' ? Key.LeftOf : Key.RightOf;
            }
        }
        return first == 't' && TitleAt(at, out _) ? Key.Title : first == 'a' && AccessibleAt(at, out _) ? Key.Accessible : Key.None;
    }

    /// <summary><c>#[^\n]*</c>, <c>%(?!\{)[^\n]*</c> and <c>[^}]%%[^\n]*</c>, where a token starts.</summary>
    private readonly bool IsComment(int at) => _text[at] == '#' || (_text[at] == '%' && At(at + 1) != '{')
        || (_text[at] != '}' && At(at + 1) == '%' && At(at + 2) == '%');

    /// <summary>Past the white space and comments between two tokens. A line break ends it, unless a blank stands before it.</summary>
    private readonly int Skip(int at) {
        while (at < _n && _text[at] != '\n') {
            if (JavaScriptWhitespace.IsSpace(_text[at]))
                at = Spaces(at);
            else if (IsComment(at))
                at = LineEnd(at);
            else
                break;
        }
        return Math.Min(at, _n - 1);
    }

    /// <summary>
    /// Whether a statement may end at <paramref name="at"/>. Mermaid's lexer takes a line break along with blanks before it and
    /// then misses the break; here a blank at the end of a line is no error.
    /// </summary>
    private readonly bool EndsStatement(int at) => _text[at] is '\n' or ';' || IsComment(at);

    /// <summary>The next <c>}</c> from <paramref name="at"/>, or -1. The text behind the last one is searched only once.</summary>
    private int Brace(int at) {
        if (at >= _lastBrace)
            return -1;
        int brace = _text[at..].IndexOf('}');
        if (brace < 0)
            _lastBrace = at;
        return brace < 0 ? -1 : at + brace;
    }

    private readonly int LineEnd(int at) => _text[at..].IndexOf('\n') is var end and >= 0 ? at + end : _n;

    private readonly int Spaces(int at) {
        while (at < _n && JavaScriptWhitespace.IsSpace(_text[at]))
            at++;
        return at;
    }

    /// <summary>Past the white space on the line.</summary>
    private readonly int Blanks(int at) {
        while (_text[at] != '\n' && JavaScriptWhitespace.IsSpace(_text[at]))
            at++;
        return at;
    }

    /// <summary>
    /// The end of the run of <c>[^#\n;]</c> from <paramref name="at"/>. The <c>;</c> of an HTML reference such as <c>&amp;amp;</c>
    /// belongs to the text too, where Mermaid would end the statement inside it.
    /// </summary>
    private readonly int TextEnd(int at) {
        int start = at;
        while (at < _n) {
            int stop = _text[at..].IndexOfAny(s_textStops);
            if (stop < 0)
                return _n;
            at += stop;
            if (_text[at] != ';')
                return at;
            int name = at;
            while (name > start && s_wordCharacters.Contains(_text[name - 1]))
                name--;
            if (name == at || name == start || _text[name - 1] != '&')
                return at;
            at++;
            // Behind a reference the text goes on to where the run of this line ended that was read for control characters.
            if (at < _clean)
                return _clean;
        }
        return _n;
    }

    /// <summary>The source of <paramref name="start"/>..<paramref name="end"/> without the white space around it.</summary>
    private readonly SourceSpan Trimmed(int start, int end) {
        while (start < end && JavaScriptWhitespace.IsSpace(_text[start]))
            start++;
        while (end > start && JavaScriptWhitespace.IsSpace(_text[end - 1]))
            end--;
        return Span(start, end);
    }
}
