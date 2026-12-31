namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Streaming decoding for YAML flow scalars, including physical line folding.</summary>
internal ref struct YamlFlowText {
    [InlineArray(64)]
    private struct KeyBuffer { private char _first; }
    private KeyBuffer _key;
    private readonly ReadOnlySpan<char> _raw;
    private readonly DataEncoding _encoding;
    private readonly int _end;
    private int _at, _breaks;
    private char _pending;

    internal YamlFlowText(ReadOnlySpan<char> raw, DataEncoding encoding) {
        _raw = raw;
        _encoding = encoding;
        if (encoding >= DataEncoding.KeyNull) {
            _at = 0;
            _end = YamlKeyText.Write(raw, encoding, _key);
            return;
        }
        bool plain = encoding is DataEncoding.Plain or DataEncoding.YamlPlain;
        _at = plain ? 0 : 1;
        _end = raw.Length - (plain ? 0 : 1);
    }

    internal bool MoveNext(out char unit) {
        unit = default;
        if (_encoding >= DataEncoding.KeyNull) {
            if (_at == _end)
                return false;
            unit = _key[_at++];
            return true;
        }
        if (_pending != 0) {
            unit = _pending;
            _pending = default;
            return true;
        }
        if (_breaks > 0) {
            _breaks--;
            unit = '\n';
            return true;
        }
        while (_at < _end) {
            if (_encoding < DataEncoding.YamlPlain) {
                unit = DataText.Unit(_raw, _encoding, ref _at);
                return true;
            }
            int next = _at;
            while (next < _end && _raw[next] is ' ' or '\t')
                next++;
            if (next < _end && _raw[next] is '\r' or '\n') {
                _at = next;
                int breaks = Fold();
                unit = breaks == 1 ? ' ' : '\n';
                _breaks = Math.Max(0, breaks - 2);
                return true;
            }
            unit = _raw[_at++];
            if (_encoding == DataEncoding.YamlSingle && unit == '\'') {
                _at++;
            }
            else if (_encoding == DataEncoding.YamlDouble && unit == '\\') {
                if (_raw[_at] is '\r' or '\n') {
                    int remaining = Fold() - 1;
                    if (remaining > 0) {
                        _breaks = Math.Max(0, remaining - 2);
                        unit = remaining == 1 ? ' ' : '\n';
                        return true;
                    }
                    continue;
                }
                char escape = _raw[_at++];
                int digits = escape switch { 'x' => 2, 'u' => 4, 'U' => 8, _ => 0 };
                if (digits > 0) {
                    uint scalar = 0;
                    for (int i = 0; i < digits; i++)
                        scalar = (scalar << 4) | (uint)JsonText.Hex(_raw[_at++]);
                    if (scalar > 0xffff) {
                        scalar -= 0x10000;
                        unit = (char)(0xd800 + (scalar >> 10));
                        _pending = (char)(0xdc00 + (scalar & 1023));
                    }
                    else {
                        unit = (char)scalar;
                    }
                }
                else {
                    unit = escape switch {
                        '0' => '\0',
                        'a' => '\a',
                        'b' => '\b',
                        't' => '\t',
                        'n' => '\n',
                        'v' => '\v',
                        'f' => '\f',
                        'r' => '\r',
                        'e' => (char)27,
                        'N' => (char)0x85,
                        '_' => (char)0xa0,
                        'L' => (char)0x2028,
                        'P' => (char)0x2029,
                        _ => escape,
                    };
                }
            }
            return true;
        }
        return false;
    }

    private int Fold() {
        int breaks = 0;
        while (_at < _end && _raw[_at] is '\r' or '\n') {
            if (_raw[_at++] == '\r' && _at < _end && _raw[_at] == '\n')
                _at++;
            breaks++;
            while (_at < _end && _raw[_at] is ' ' or '\t')
                _at++;
        }
        return breaks;
    }
}
