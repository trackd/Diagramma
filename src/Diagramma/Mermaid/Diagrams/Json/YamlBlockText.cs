namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Decodes normalized block lines on demand without retaining a second copy of the input.</summary>
internal static class YamlBlockText {
    internal static int Length(ReadOnlySpan<char> source, YamlValueData data, bool folded) {
        var reader = new Reader(source, data, folded);
        int length = 0;
        while (reader.MoveNext(out _))
            length++;
        return length;
    }

    internal static string Decode(ReadOnlyMemory<char> source, YamlValueData data, bool folded) =>
        string.Create(Length(source.Span, data, folded), (source, data, folded), static (destination, state) => {
            var reader = new Reader(state.source.Span, state.data, state.folded);
            for (int i = 0; reader.MoveNext(out char unit); i++)
                destination[i] = unit;
        });

    internal ref struct Reader(ReadOnlySpan<char> source, YamlValueData data, bool folded) {
        private readonly ReadOnlySpan<char> _source = source;
        private readonly YamlValueData _data = data;
        private readonly bool _folded = folded;
        private int _at = data.Content.Start, _text, _stop, _empty, _breaks;
        private bool _seen, _previousMore, _space, _done;

        internal bool MoveNext(out char unit) {
            unit = default;
            while (true) {
                if (_breaks > 0) {
                    _breaks--;
                    unit = '\n';
                    return true;
                }
                if (_space) {
                    _space = false;
                    unit = ' ';
                    return true;
                }
                if (_text < _stop) {
                    unit = _source[_text++];
                    return true;
                }
                if (_done)
                    return false;
                int end = _data.Content.End;
                if (_data.EmptyBlock) {
                    if (_data.Chomp != YamlChomp.Keep)
                        return false;
                    while (_at < end) {
                        char current = _source[_at++];
                        if (current is not ('\r' or '\n'))
                            continue;
                        if (current == '\r' && _at < end && _source[_at] == '\n')
                            _at++;
                        unit = '\n';
                        return true;
                    }
                    return false;
                }
                if (_at == end) {
                    _done = true;
                    _breaks = _data.Chomp switch {
                        YamlChomp.Keep => _empty + (_seen ? 1 : 0),
                        YamlChomp.Clip => _seen ? 1 : 0,
                        _ => 0,
                    };
                    continue;
                }
                int begin = _at;
                while (_at < end && _source[_at] is not ('\r' or '\n'))
                    _at++;
                int stop = _at;
                bool lineBreak = _at < end;
                if (lineBreak && _source[_at++] == '\r' && _at < end && _source[_at] == '\n')
                    _at++;
                int indent = 0;
                while (begin < stop && indent < _data.Indent && _source[begin] == ' ') {
                    begin++;
                    indent++;
                }
                if (begin == stop) {
                    if (lineBreak)
                        _empty++;
                    continue;
                }
                bool more = _source[begin] is ' ' or '\t';
                _breaks = !_seen ? _empty : !_folded || _previousMore || more ? _empty + 1 : _empty;
                _space = _seen && _folded && !_previousMore && !more && _empty == 0;
                _text = begin;
                _stop = stop;
                _seen = true;
                _previousMore = more;
                _empty = 0;
            }
        }
    }
}
