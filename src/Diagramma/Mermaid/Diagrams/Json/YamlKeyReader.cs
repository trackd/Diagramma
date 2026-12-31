namespace Diagramma.Mermaid.Diagrams.Json;

/// <summary>Bounded key coercion over source-backed values. Visited arrays suppress cycles and repeated DAG branches.</summary>
internal ref struct YamlKeyReader {
    private readonly MermaidDocument _document;
    private YamlFlowText _text;
    private YamlBlockText.Reader _blockText;
    private int[]? _frames;
    private bool[]? _seen;
    private int _node, _depth;
    private bool _active;
    private bool _activeBlock;

    private YamlKeyReader(MermaidDocument document, JsonMemberData key) {
        _document = document;
        _node = key.KeyRoot - 1;
        if (_node < 0) {
            _text = new(document.Text(key.Key), key.Encoding);
            _active = true;
        }
    }

    internal static int Length(MermaidDocument document, JsonMemberData key) {
        using var reader = new YamlKeyReader(document, key);
        int length = 0;
        while (reader.MoveNext(out _))
            length++;
        return length;
    }

    internal static uint Hash(MermaidDocument document, JsonMemberData key) {
        using var reader = new YamlKeyReader(document, key);
        uint hash = 2166136261;
        while (reader.MoveNext(out char unit))
            hash = unchecked((hash ^ unit) * 16777619);
        return hash;
    }

    internal static bool Equal(MermaidDocument document, JsonMemberData a, JsonMemberData b) {
        using var left = new YamlKeyReader(document, a);
        using var right = new YamlKeyReader(document, b);
        while (left.MoveNext(out char unit)) {
            if (!right.MoveNext(out char other) || unit != other)
                return false;
        }

        return !right.MoveNext(out _);
    }

    internal static bool Matches(MermaidDocument document, JsonMemberData key, ReadOnlySpan<char> text, DataEncoding encoding) {
        using var reader = new YamlKeyReader(document, key);
        var target = new YamlFlowText(text, encoding);
        while (reader.MoveNext(out char unit)) {
            if (!target.MoveNext(out char other) || unit != other)
                return false;
        }

        return !target.MoveNext(out _);
    }

    internal static string Decode(MermaidDocument document, JsonMemberData key) =>
        string.Create(Length(document, key), (document, key), static (target, state) => {
            using var reader = new YamlKeyReader(state.document, state.key);
            for (int i = 0; reader.MoveNext(out char unit); i++)
                target[i] = unit;
        });

    private bool MoveNext(out char unit) {
        unit = default;
        while (true) {
            if (_active) {
                if (_activeBlock ? _blockText.MoveNext(out unit) : _text.MoveNext(out unit))
                    return true;
                _active = false;
            }
            if (_node >= 0) {
                var value = new JsonDatum(new SyntaxNode(_document, _node));
                if (value.TryGetAliasTarget(out JsonDatum target))
                    value = target;
                _node = -1;
                if (value.Kind == JsonDatumKind.Array) {
                    int count = _document.Table<JsonDatumData>().Items.Count;
                    _frames ??= ArrayPool<int>.Shared.Rent(count * 2);
                    if (_seen is null) {
                        _seen = ArrayPool<bool>.Shared.Rent(count);
                        Array.Clear(_seen, 0, count);
                    }
                    int payload = value.Node.Row.Payload;
                    if (!_seen[payload]) {
                        _seen[payload] = true;
                        _frames[_depth * 2] = value.Node.Row.FirstChild;
                        _frames[(_depth * 2) + 1] = 0;
                        _depth++;
                    }
                }
                else {
                    ReadOnlySpan<char> raw = value.Kind switch {
                        JsonDatumKind.Object => "[object Object]",
                        JsonDatumKind.Null => "null",
                        JsonDatumKind.Boolean => value.GetBoolean() ? "true" : "false",
                        _ => value.RawText,
                    };
                    DataEncoding encoding = value.Kind == JsonDatumKind.Number ? DataEncoding.KeyNumber
                        : value.Kind == JsonDatumKind.String ? value.Node.Data<JsonDatumData>().Encoding : DataEncoding.Plain;
                    if (value.IsBlockString) {
                        _blockText = new(_document.SourceText, value.Extension, encoding == DataEncoding.Folded);
                        _activeBlock = true;
                    }
                    else {
                        _text = new(raw, encoding);
                        _activeBlock = false;
                    }
                    _active = true;
                }
                continue;
            }
            if (_depth == 0)
                return false;
            int frame = (_depth - 1) * 2, next = _frames![frame];
            if (next < 0) {
                _depth--;
                continue;
            }
            _frames[frame] = _document.Row(next).NextSibling;
            _node = next;
            if (_frames[frame + 1] != 0) {
                unit = ',';
                return true;
            }
            _frames[frame + 1] = 1;
        }
    }

    public readonly void Dispose() {
        if (_frames is not null)
            ArrayPool<int>.Shared.Return(_frames);
        if (_seen is not null)
            ArrayPool<bool>.Shared.Return(_seen);
    }
}
