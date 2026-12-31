using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Mermaid.Diagrams.Sequence;

internal readonly record struct SequenceMetadataValue(SourceSpan Token, TextForm Form, JsonDatumKind Kind) {
    internal SourceSpan Inner => Form == TextForm.Plain ? Token : new(Token.Start + 1, Token.Length - 2);
    internal bool IsString => Kind == JsonDatumKind.String && Token.Length > 0;
    internal bool Matches(ReadOnlySpan<char> source, ReadOnlySpan<char> expected) => IsString &&
        DataText.Equal(source.Slice(Token.Start, Token.Length), Form switch {
            TextForm.Quoted => DataEncoding.YamlDouble,
            TextForm.SingleQuoted => DataEncoding.YamlSingle,
            _ => DataEncoding.Plain,
        }, expected, DataEncoding.Plain);
}

/// <summary>Source-backed inline participant settings. Only alias and type are retained; strings are not materialized.</summary>
internal ref struct SequenceMetadata {
    private readonly ReadOnlySpan<char> _source;
    private readonly int _start, _end;
    private readonly bool _block;
    private int _at;
    private SourceSpan _invalid;

    private SequenceMetadata(ReadOnlySpan<char> source, int start, int end, bool block) {
        _source = source;
        _start = start;
        _end = end;
        _block = block;
        _at = start + 1;
    }

    /// <summary>
    /// Reads the settings from the <c>{</c> at <paramref name="start"/> to their <c>}</c>. Mermaid reads settings of several lines as a
    /// <paramref name="block"/> mapping, one <c>key: value</c> at the start of each line, and others as a flow mapping.
    /// </summary>
    internal static bool TryRead(ReadOnlySpan<char> source, int start, int end, bool block, out int after,
        out SequenceMetadataValue type, out SequenceMetadataValue alias, out SourceSpan invalid) {
        var reader = new SequenceMetadata(source, start, end, block);
        bool result = reader.Read(out type, out alias);
        after = reader._at;
        invalid = reader._invalid;
        return result;
    }

    private bool Fail(int start, int length = 1) {
        _invalid = start >= _end ? SourceSpan.FromBounds(_start - 1, _end) : new(start, Math.Min(length, _end - start));
        return false;
    }

    private void Space() {
        while (_at < _end && char.IsWhiteSpace(_source[_at]))
            _at++;
    }

    private bool Read(out SequenceMetadataValue type, out SequenceMetadataValue alias) {
        type = alias = default;
        int seen = 0;
        while (true) {
            Space();
            if (_at == _end)
                return Fail(_at);
            if (_source[_at] == '}') {
                _at++;
                return true;
            }
            if (!Scalar(key: true, out SequenceMetadataValue key))
                return false;
            if (!_block)
                Space();
            else if (_at == _end || _source[_at] != ':')
                return Fail(key.Token.Start, key.Token.Length); // a line of a block mapping has a value
            SequenceMetadataValue value = default;
            if (_at < _end && _source[_at] == ':') {
                _at++;
                Space();
                if (_at < _end && _source[_at] is not (',' or '}') && !(_block && _source[_at - 1] == '\n') && !Scalar(key: false, out value))
                    return false;
            }
            int flag = key.Matches(_source, "type") ? 1 : key.Matches(_source, "alias") ? 2 : 0;
            if ((seen & flag) != 0)
                return Fail(key.Token.Start, key.Token.Length);
            seen |= flag;
            if (flag == 1)
                type = value;
            else if (flag == 2)
                alias = value;
            Space();
            if (_at == _end)
                return Fail(_at);
            if (_source[_at] == '}') {
                _at++;
                return true;
            }
            if (_block ? _source[_at - 1] != '\n' : _source[_at++] != ',')
                return Fail(_block ? _at : _at - 1);
        }
    }

    private bool Scalar(bool key, out SequenceMetadataValue value) {
        int start = _at;
        value = default;
        char first = _source[_at];
        if (first is '\'' or '"') {
            if (!Quoted())
                return false;
            value = new(SourceSpan.FromBounds(start, _at), first == '"' ? TextForm.Quoted : TextForm.SingleQuoted, JsonDatumKind.String);
            return true;
        }
        if (first is '[' or '{') {
            if (key)
                return Fail(start);
            if (!Collection())
                return false;
            value = new(SourceSpan.FromBounds(start, _at), TextForm.Plain, first == '[' ? JsonDatumKind.Array : JsonDatumKind.Object);
            return true;
        }
        if (first is ',' or '}' or ']' or '&' or '*' or '!' or '|' or '>' or '%' or '@' or '`')
            return Fail(start);
        while (_at < _end && (_block ? _source[_at] is not ('\n' or '}') : _source[_at] is not (',' or '}' or ']'))) {
            char unit = _source[_at];
            if (unit == ':' && (_at + 1 == _end || char.IsWhiteSpace(_source[_at + 1]) || _source[_at + 1] is '[' or '{' or ']' or '}' or ',')) {
                if (key)
                    break;
                return Fail(_at);
            }
            if (unit == '#' && (_at == start || char.IsWhiteSpace(_source[_at - 1]))) {
                if (key || !_block)
                    return Fail(_at);
                break;
            }
            _at++;
        }
        int finish = _at;
        while (finish > start && char.IsWhiteSpace(_source[finish - 1]))
            finish--;
        if (finish == start)
            return Fail(start);
        // A comment ends with its line.
        if (_at < _end && _source[_at] == '#')
            _at = _source[_at.._end].IndexOf('\n') is var end and >= 0 ? _at + end : _end - 1;
        JsonDatumKind kind = key ? JsonDatumKind.String : YamlSyntaxParser.Scalar(_source[start..finish], out _);
        value = new(SourceSpan.FromBounds(start, finish), TextForm.Plain, kind);
        return true;
    }

    private bool Quoted() {
        char quote = _source[_at++];
        while (_at < _end) {
            char unit = _source[_at++];
            if (unit == quote) {
                if (quote == '\'' && _at < _end && _source[_at] == '\'') {
                    _at++;
                    continue;
                }
                return true;
            }
            if (unit is < ' ' and not '\t')
                return Fail(_at - 1);
            if (quote != '"' || unit != '\\')
                continue;
            if (_at == _end)
                return Fail(_at);
            char escape = _source[_at++];
            if (escape is 'x' or 'u' or 'U') {
                int digits = escape == 'x' ? 2 : escape == 'u' ? 4 : 8;
                uint scalar = 0;
                for (int index = 0; index < digits; index++) {
                    if (_at == _end)
                        return Fail(_at);
                    int digit = JsonText.Hex(_source[_at++]);
                    if (digit < 0)
                        return Fail(_at - 1);
                    scalar = (scalar << 4) | (uint)digit;
                }
                if (scalar > 0x10ffff)
                    return Fail(_at - digits, digits);
            }
            else if (escape is not ('"' or '\\' or '/' or 'b' or 'f' or 'n' or 'r' or 't' or '0' or 'a' or 'v' or 'e' or ' ' or '\t' or 'N' or '_' or 'L' or 'P')) {
                return Fail(_at - 1);
            }
        }
        return Fail(_at);
    }

    private bool Collection() {
        Span<char> closes = stackalloc char[64];
        int depth = 0;
        while (_at < _end) {
            char unit = _source[_at];
            if (unit is '\'' or '"') {
                if (!Quoted())
                    return false;
                continue;
            }
            _at++;
            if (unit is '[' or '{') {
                if (depth == closes.Length)
                    return Fail(_at - 1);
                closes[depth++] = unit == '[' ? ']' : '}';
            }
            else if (unit is ']' or '}') {
                if (depth == 0 || closes[--depth] != unit)
                    return Fail(_at - 1);
                if (depth == 0)
                    return true;
            }
        }
        return Fail(_at);
    }
}
