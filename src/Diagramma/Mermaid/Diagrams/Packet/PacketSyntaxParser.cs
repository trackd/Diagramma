namespace Diagramma.Mermaid.Diagrams.Packet;

/// <summary>
/// Token parser for packet diagrams, following Mermaid 13's grammar (v12's <c>packet.langium</c>):
/// <c>packet (title | accTitle | accDescr | bits : "label")*</c>, each statement ending its line, where bits are
/// <c>INT (- INT)?</c> or <c>+INT</c>. Blanks between tokens are skipped, statements may follow the header on its line, strings may
/// span lines, and comments, directives and fenced YAML are hidden. Ranges are resolved as Mermaid's <c>populate</c> checks them:
/// a reversed range, a gap or overlap, or <c>+0</c> is an error, and counting goes on after the field so one misplaced field
/// gives one error. A malformed statement reports one diagnostic and parsing resumes on the next line. Allocation-free once the
/// document's tables are warm.
/// </summary>
internal ref struct PacketSyntaxParser {
    private enum Kind : byte {
        End,
        Newline,
        Packet,
        Dash,
        Plus,
        Colon,
        Int,
        String,
        Title,
        AccTitle,
        AccDescr,
        Unknown,
    }

    private readonly record struct Token(Kind Kind, int Start, int End);

    /// <summary>Bits as written: a start and an optional end, or a <c>+count</c>.</summary>
    private readonly record struct Bits(long Start, long End, long Count, bool Relative, int From, int To);

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private int _diagram;
    private int _at;
    private int _unclosed; // the first `accDescr {` without a `}`
    private Token _last;
    private int _headerLineEnd;
    /// <summary>The last bit counted so far (Mermaid's <c>lastBit</c>).</summary>
    private long _lastBit;

    private PacketSyntaxParser(MermaidDocument document) {
        _source = document.SourceText;
        _document = document;
        _diagram = -1;
        _lastBit = -1;
    }

    internal static void Parse(MermaidDocument document) {
        var parser = new PacketSyntaxParser(document);
        parser.Run();
    }

    private readonly int Add<T>(SyntaxKind kind, int start, int end, int parent, in T data) where T : struct {
        int payload = _document.Table<T>().Items.Add(data);
        return _document.AddRow(kind, SourceSpan.FromBounds(start, end), parent, payload);
    }

    private void Run() {
        _at = _document.BodyStart;
        if (_at >= _source.Length) {
            _document.Error(default, DiagnosticCode.ExpectedHeader);
            return;
        }

        Header();
        // After a field whose bits could not be read, counting restarts at the next field.
        bool restart = false;
        while (Lex() is var token && token.Kind != Kind.End) {
            switch (token.Kind) {
                case Kind.Newline:
                    continue;
                case Kind.Int or Kind.Plus:
                    restart = Field(token, restart);
                    break;
                case Kind.Unknown when char.IsAsciiDigit(_source[token.Start]):
                    // Text no rule took that starts with a digit (`8.5: "a"`): a field whose bits are broken.
                    Fail(token.Start, token.End, DiagnosticCode.InvalidValue);
                    restart = true;
                    break;
                case Kind.Title: {
                    int textStart = token.Start + 5;
                    SourceSpan text = SourceLines.Trim(_source, Math.Min(textStart + 1, token.End), token.End);
                    if (LineEnds(token.Start))
                        Add(SyntaxKind.Title, token.Start, Math.Max(textStart, text.End), _diagram, new PreambleData { Value = text });
                    break;
                }
                case Kind.AccTitle or Kind.AccDescr:
                    if (LineEnds(token.Start))
                        LangiumTokens.AddAccessible(_document, token.Kind == Kind.AccTitle ? LangiumText.AccTitle : LangiumText.AccDescr, token.Start, token.End);
                    break;
                default:
                    Fail(token.Start, token.End, token.Kind == Kind.Packet || token.Start < _headerLineEnd ? DiagnosticCode.UnexpectedToken : DiagnosticCode.InvalidField);
                    break;
            }
        }
    }

    /// <summary><c>packet</c> (before a blank, <c>%%</c> or the end) or <c>packet-beta</c> (before anything).</summary>
    private void Header() {
        int start = _at;
        int length = _source[start..].StartsWith("packet-beta") ? 11 : LangiumTokens.Keyword(_source, start, "packet") ? 6 : 0;
        if (length == 0) {
            int word = start;
            while (word < _source.Length && !char.IsWhiteSpace(_source[word]))
                word++;
            _diagram = Add(SyntaxKind.PacketDiagram, start, _source.Length, 0, new PacketDiagramData { Keyword = SourceSpan.FromBounds(start, word) });
            _document.Error(SourceSpan.FromBounds(start, LangiumTokens.LineEnd(_source, start)), DiagnosticCode.ExpectedHeader);
            _at = LangiumTokens.LineEnd(_source, start);
            return;
        }

        _headerLineEnd = LangiumTokens.LineEnd(_source, start);
        _diagram = Add(SyntaxKind.PacketDiagram, start, _source.Length, 0, new PacketDiagramData { Keyword = new SourceSpan(start, length) });
        _at = start + length;
    }

    /// <summary><c>bits : STRING EOL</c>. Returns whether counting restarts at the next field: when its bits could not be read.</summary>
    private bool Field(Token first, bool restart) {
        Bits bits;
        if (first.Kind == Kind.Plus) {
            Token count = Lex();
            if (count.Kind != Kind.Int) {
                Fail(count.Start, count.End, DiagnosticCode.InvalidField);
                return true;
            }
            bits = new(0, 0, Integer(count), true, first.Start, count.End);
        }
        else {
            long start = Integer(first);
            int saved = _at;
            Token next = Lex();
            if (next.Kind == Kind.Int) {
                // A bit number has no leading zeros (`01` is `0`, `1`).
                Fail(next.Start, next.End, DiagnosticCode.InvalidValue);
                return true;
            }

            if (next.Kind == Kind.Dash) {
                Token end = Lex();
                if (end.Kind != Kind.Int) {
                    Fail(end.Start, end.End, DiagnosticCode.InvalidField);
                    return true;
                }
                bits = new(start, Integer(end), 0, false, first.Start, end.End);
            }
            else {
                _at = saved;
                bits = new(start, start, 0, false, first.Start, first.End);
            }
        }

        bool valid = Resolve(bits, restart, out long resolvedStart, out long resolvedEnd);
        Token colon = Lex();
        if (colon.Kind != Kind.Colon) {
            Fail(colon.Start, colon.End, DiagnosticCode.InvalidField);
            return false;
        }

        Token label = Lex();
        if (label.Kind != Kind.String) {
            Fail(label.Start, label.End, DiagnosticCode.InvalidField);
            return false;
        }

        if (!LineEnds(first.Start) || !valid)
            return false;
        Add(SyntaxKind.PacketField, first.Start, label.End, _diagram, new PacketFieldData {
            Bounds = SourceSpan.FromBounds(bits.From, bits.To),
            Label = SourceSpan.FromBounds(label.Start, label.End),
            Start = (int)Math.Min(resolvedStart, int.MaxValue),
            End = (int)Math.Min(resolvedEnd, int.MaxValue),
            Relative = bits.Relative,
        });
        return false;
    }

    /// <summary>Mermaid's <c>populate</c> checks, in its order; moves the count on as it does. False when the field is an error.</summary>
    private bool Resolve(in Bits bits, bool restart, out long start, out long end) {
        var where = SourceSpan.FromBounds(bits.From, bits.To);
        if (!bits.Relative && bits.End < bits.Start) {
            (start, end) = (bits.Start, bits.End);
            _lastBit = bits.Start;
            _document.Error(where, DiagnosticCode.InvalidRange);
            return false;
        }

        long next = restart && !bits.Relative ? bits.Start : _lastBit + 1;
        start = bits.Relative ? next : bits.Start;
        end = bits.Relative ? start + bits.Count - 1 : bits.End;
        if (bits.Relative && bits.Count == 0) {
            _document.Error(where, DiagnosticCode.InvalidValue);
            return false;
        }

        _lastBit = end;
        if (start == next)
            return true;
        _document.Error(where, DiagnosticCode.InvalidRange);
        return false;
    }

    /// <summary>An INT token's value, saturated where it passes what a bit number can count to.</summary>
    private readonly long Integer(Token token) {
        long value = 0;
        foreach (char digit in _source[token.Start..token.End]) {
            value = (value * 10) + (digit - '0');
            if (value > int.MaxValue)
                return (long)int.MaxValue * 2;
        }
        return value;
    }

    /// <summary>Mermaid's <c>EOL</c>: a line break or the end must follow; reports the statement otherwise.</summary>
    private bool LineEnds(int statementStart) {
        int saved = _at;
        Token token = Lex();
        _at = saved;
        if (token.Kind is Kind.Newline or Kind.End)
            return true;
        Lex();
        Fail(token.Start, token.End, DiagnosticCode.UnexpectedToken);
        return false;
    }

    /// <summary>Reports a malformed statement and resumes on the next line, from the token that did not fit.</summary>
    private void Fail(int start, int end, DiagnosticCode code) {
        end = Math.Clamp(end, start, _source.Length);
        _document.Error(SourceSpan.FromBounds(start, Math.Max(end, SourceLines.Trim(_source, start, LangiumTokens.LineEnd(_source, start)).End)), code);
        _at = LangiumTokens.LineEnd(_source, _last.Start);
    }

    // ----- lexer: packet-beta, packet, `-` (YAML is trivia), `+`, `:`, ACC_DESCR, ACC_TITLE, TITLE, INT, STRING, in Mermaid's order -----

    private Token Lex() {
        _at = LangiumTokens.Trivia(_document, _at);
        int p = _at;
        if (p >= _source.Length)
            return Take(Kind.End, p, p);
        if (LangiumTokens.Newline(_source, p) is var newline and > 0)
            return Take(Kind.Newline, p, p + newline);
        ReadOnlySpan<char> rest = _source[p..];
        if (rest.StartsWith("packet-beta"))
            return Take(Kind.Packet, p, p + 11);
        if (LangiumTokens.Keyword(_source, p, "packet"))
            return Take(Kind.Packet, p, p + 6);
        switch (rest[0]) {
            case '-':
                return Take(Kind.Dash, p, p + 1);
            case '+':
                return Take(Kind.Plus, p, p + 1);
            case ':':
                return Take(Kind.Colon, p, p + 1);
            case >= '0' and <= '9':
                return IntEnd(p) is var end and >= 0 ? Take(Kind.Int, p, end) : Take(Kind.Unknown, p, p + 1);
            case '"' or '\'':
                return LangiumTokens.StringEnd(_source, p) is var close and >= 0 ? Take(Kind.String, p, close) : Take(Kind.Unknown, p, p + 1);
        }

        if (LangiumTokens.Accessibility(_source, p, out LangiumText text, ref _unclosed) is var accessible and >= 0)
            return Take(text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr }, p, accessible);
        return Take(Kind.Unknown, p, p + 1);
    }

    /// <summary>
    /// INT: <c>0|[1-9][0-9]*(?!\.)</c>. <c>0</c> binds without the lookahead (<c>01</c> is <c>0</c>, <c>1</c>); a digit run before a
    /// <c>.</c> gives up its last digit (<c>10.</c> is <c>1</c>), and a single digit before it fails. The end, or -1.
    /// </summary>
    private readonly int IntEnd(int at) {
        if (_source[at] == '0')
            return at + 1;
        int end = _source[(at + 1)..].IndexOfAnyExcept(MermaidText.Digits);
        end = end < 0 ? _source.Length : at + 1 + end;
        if (end >= _source.Length || _source[end] != '.')
            return end;
        return end - at >= 2 ? end - 1 : -1;
    }

    private Token Take(Kind kind, int start, int end) {
        _at = end;
        return _last = new(kind, start, end);
    }
}
