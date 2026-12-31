namespace Diagramma.Mermaid.Diagrams.ZenUml;

/// <summary>The lexer half of the parser: reads one token at <c>_at</c>, tracking nesting, line payloads and comments.</summary>
internal ref partial struct ZenUmlSyntaxParser {
    private enum TokenKind : byte { End, Word, Number, Title, String, Text, NewLine, Open, Close, Begin, Finish, Comma, Dot, Colon, Equal, Arrow, ReturnArrow, Annotator, Color, Stereotype, Divider, Other }
    private enum LineMode : byte { None, Title, Message }
    private readonly record struct Token(TokenKind Kind, SourceSpan Span, int Start, int End);

    /// <summary>The current token as written, with its quotes or <c>@</c>: Mermaid reports an error at it from its first character.</summary>
    private readonly SourceSpan TokenExtent => SourceSpan.FromBounds(_token.Start, _token.End);

    private void Next(bool diagnoseStrings = true) {
        if (_lineMode != LineMode.None && ReadLinePayload())
            return;
        int annotationEnd = -1;
        while (_at < _source.Length) {
            char c = _source[_at];
            if (c == '[' && ZenUmlShortcodes.End(_source, _at) is int shortcodeEnd and >= 0) {
                _at = shortcodeEnd;
                _lineStart = false;
                continue;
            }
            if (c is ' ' or '\t' or '\uFEFF' || (_parentheses > 0 && !_inBalancedText && c is '\r' or '\n')) {
                _at++;
                continue;
            }
            if (_source[_at..].StartsWith("//", StringComparison.Ordinal) || (_source[_at..].StartsWith("%%", StringComparison.Ordinal) && !Preamble.IsNamedDirectiveStart(_source, _at))) {
                _lineStart = false;
                int start = _at;
                while (_at < _source.Length && _source[_at] is not ('\n' or '\r'))
                    _at++;
                if (c == '/') {
                    _comment = _comment.IsEmpty ? SourceSpan.FromBounds(start, _at) : SourceSpan.FromBounds(_comment.Start, _at);
                    // A line comment remains a statement boundary after a stray open
                    // parenthesis; balanced payloads consume comments as their own text.
                    if (_parentheses > 0 && !_inBalancedText) {
                        var span = SourceSpan.FromBounds(start, _at);
                        _token = new(TokenKind.NewLine, span, start, _at);
                        return;
                    }
                }
                continue;
            }
            if (_source[_at..].StartsWith("/*", StringComparison.Ordinal)) {
                _lineStart = false;
                int end = _source[(_at + 2)..].IndexOf("*/", StringComparison.Ordinal);
                if (end < 0) {
                    _document.Report(DiagnosticSeverity.Warning, SourceSpan.FromBounds(_at, _source.Length), DiagnosticCode.ZenUmlUnterminatedComment);
                    _at = _source.Length;
                    break;
                }
                _at += end + 4;
                continue;
            }
            if (c == '@') {
                annotationEnd = AnnotationEnd(_at);
                if (annotationEnd > 0) {
                    ReadOnlySpan<char> annotation = _source[(_at + 1)..annotationEnd];
                    if (ZenUmlText.IsWrapper(annotation)) {
                        _at = annotationEnd;
                        _lineStart = false;
                        continue;
                    }
                }
            }
            break;
        }
        int begin = _at;
        if (_at >= _source.Length) {
            _at = _source.Length;
            _token = new(TokenKind.End, new(_at, 0), _at, _at);
            return;
        }
        bool lineStart = _lineStart;
        _lineStart = false;
        char value = _source[_at++];
        if (value == '@' && annotationEnd > 0) {
            _at = annotationEnd;
            _token = new(TokenKind.Annotator, SourceSpan.FromBounds(begin + 1, _at), begin, _at);
            return;
        }
        if (value == '"') {
            int start = _at;
            bool closed = false;
            while (_at < _source.Length && _source[_at] is not ('\r' or '\n')) {
                if (_source[_at] == '\\' && _at + 1 < _source.Length && _source[_at + 1] is not ('\r' or '\n')) {
                    _at += 2;
                    continue;
                }
                if (_source[_at] == '"') {
                    if (_at > start && _at + 1 < _source.Length && _source[_at + 1] == '"') {
                        _at += 2;
                        continue;
                    }
                    closed = true;
                    break;
                }
                _at++;
            }
            int end = _at;
            if (closed)
                _at++;
            else if (diagnoseStrings)
                Error(SourceSpan.FromBounds(begin, _at), DiagnosticCode.UnterminatedString);
            _token = new(TokenKind.String, SourceSpan.FromBounds(start, end), begin, _at);
            return;
        }
        if (char.IsAsciiDigit(value)) {
            while (_at < _source.Length && char.IsAsciiDigit(_source[_at]))
                _at++;
            if (_at >= _source.Length || !IdentStart(_source[_at])) {
                if (_at + 1 < _source.Length && _source[_at] == '.' && char.IsAsciiDigit(_source[_at + 1])) {
                    _at += 2;
                    while (_at < _source.Length && char.IsAsciiDigit(_source[_at]))
                        _at++;
                }
                _token = new(TokenKind.Number, SourceSpan.FromBounds(begin, _at), begin, _at);
                return;
            }
        }
        if (IdentStart(value) || char.IsAsciiDigit(value)) {
            while (_at < _source.Length && (IdentPart(_source[_at]) || (_source[_at] == '-' && _at + 1 < _source.Length && IdentPart(_source[_at + 1]))))
                _at++;
            var word = SourceSpan.FromBounds(begin, _at);
            bool title = _parentheses == 0 && lineStart && _document.Text(word) is "title" && TitleFollows(_at);
            if (title)
                _lineMode = LineMode.Title;
            _token = new(title ? TokenKind.Title : TokenKind.Word, word, begin, _at);
            return;
        }
        TokenKind kind = value switch {
            '\n' or '\r' or ';' => TokenKind.NewLine,
            '(' => TokenKind.Open,
            ')' => TokenKind.Close,
            '{' => TokenKind.Begin,
            '}' => TokenKind.Finish,
            ',' => TokenKind.Comma,
            '.' => TokenKind.Dot,
            ':' => TokenKind.Colon,
            '=' => TokenKind.Equal,
            _ => TokenKind.Other,
        };
        if (value == '\r' && _at < _source.Length && _source[_at] == '\n')
            _at++;
        if (value is '\r' or '\n')
            _lineStart = true;
        if (char.IsHighSurrogate(value) && _at < _source.Length && char.IsLowSurrogate(_source[_at]))
            _at++;
        if (value == '-' && _at < _source.Length && _source[_at] == '>') {
            _at++;
            kind = TokenKind.Arrow;
        }
        else if (value == '-' && _source[_at..].StartsWith("->", StringComparison.Ordinal)) {
            _at += 2;
            kind = TokenKind.ReturnArrow;
        }
        else if (value == '=' && lineStart && _at < _source.Length && _source[_at] == '=') {
            _at++;
            kind = TokenKind.Divider;
        }
        else if (value == '#') {
            int end = _at;
            while (end < _source.Length && char.IsAsciiHexDigit(_source[end]))
                end++;
            if (!(end - _at is >= 3 and <= 8 && (end == _source.Length || !IdentPart(_source[end])))) {
                end = _at;
                while (end < _source.Length && char.IsAsciiLetter(_source[end]))
                    end++;
            }
            if (end > _at && (end == _source.Length || !IdentPart(_source[end]))) {
                _at = end;
                kind = TokenKind.Color;
            }
        }
        else if (value == '<' && _at < _source.Length && _source[_at] == '<') {
            int start = ++_at;
            int end = StereotypeEnd(start);
            if (end > 0) {
                _at += end + 2;
                _token = new(TokenKind.Stereotype, Trim(start, _at - 2), begin, _at);
                return;
            }
        }
        if (kind == TokenKind.Open)
            _parentheses++;
        else if (kind == TokenKind.Close)
            _parentheses = Math.Max(0, _parentheses - 1);
        else if (kind == TokenKind.Begin)
            _braces++;
        else if (kind == TokenKind.Finish)
            _braces = Math.Max(0, _braces - 1);
        else if (kind == TokenKind.Colon && _parentheses == 0)
            _lineMode = LineMode.Message;
        _token = new(kind, SourceSpan.FromBounds(begin, _at), begin, _at);
    }

    /// <summary>How far the next <c>>></c> of the line is from <paramref name="start"/>, or -1. A line without one is searched once.</summary>
    private int StereotypeEnd(int start) {
        if (start < _stereotypeFrom || start > _stereotypeLineEnd) {
            int newline = _source[start..].IndexOfAny('\r', '\n');
            (_stereotypeFrom, _stereotypeLineEnd, _noStereotypeEnd) = (start, newline < 0 ? _source.Length : start + newline, false);
        }
        if (_noStereotypeEnd)
            return -1;
        int end = _source[start.._stereotypeLineEnd].IndexOf(">>", StringComparison.Ordinal);
        _noStereotypeEnd = end < 0;
        return end;
    }

    private bool ReadLinePayload() {
        LineMode mode = _lineMode;
        _lineMode = LineMode.None;
        while (_at < _source.Length && _source[_at] is ' ' or '\t' or '\uFEFF')
            _at++;
        bool nested = mode == LineMode.Message && _braces > 0;
        if (_at == _source.Length || _source[_at] is '\r' or '\n' || (nested && _source[_at] == '}'))
            return false;
        int start = _at;
        int end = LineEnd(start, nested);
        if (nested) {
            while (end > start && _source[end - 1] is ' ' or '\t')
                end--;
        }

        _at = end;
        _token = new(TokenKind.Text, SourceSpan.FromBounds(start, end), start, end);
        return true;
    }

    private static bool IdentStart(char value) => char.IsLetter(value) || value is '_' or '$';
    private static bool IdentPart(char value) => IdentStart(value) || char.IsAsciiDigit(value);
    private readonly int AnnotationEnd(int start) {
        int at = start + 1;
        if (at >= _source.Length || (!char.IsAsciiLetter(_source[at]) && _source[at] != '_'))
            return -1;
        while (at < _source.Length && (char.IsAsciiLetterOrDigit(_source[at]) || _source[at] is '_' or '-'))
            at++;
        return at;
    }
    // A bare `title` line is an empty title, not a participant.
    private readonly bool TitleFollows(int at) {
        int start = at;
        while (at < _source.Length && _source[at] is ' ' or '\t')
            at++;
        if (at >= _source.Length || _source[at] is '\r' or '\n')
            return true;
        return at > start && _source[at] is not ('=' or '.' or '(' or ':')
            && !(_source[at] == '-' && at + 1 < _source.Length && _source[at + 1] is '-' or '>');
    }
}
