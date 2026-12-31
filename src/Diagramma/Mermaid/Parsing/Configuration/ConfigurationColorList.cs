namespace Diagramma.Mermaid.Parsing.Configuration;

/// <summary>Source ranges of flow-array or YAML block-list items, without copied tokens.</summary>
internal ref struct ConfigurationColorList(ReadOnlySpan<char> text, bool yaml) {
    private readonly ReadOnlySpan<char> _text = text;
    private readonly bool _yaml = yaml;
    private readonly bool _block = !text.TrimStart().StartsWith('[');
    private int _at = text.TrimStart().StartsWith('[') ? 1 : 0;
    private int _indent = -1;

    internal bool MoveNext(out SourceSpan item, out bool balanced) {
        if (_block)
            return Block(out item, out balanced);
        while (_at < _text.Length - 1 && char.IsWhiteSpace(_text[_at]))
            _at++;
        item = default;
        balanced = true;
        if (_at >= _text.Length - 1)
            return false;
        int start = _at, depth = 0;
        char quote = '\0';
        for (; _at < _text.Length - 1; _at++) {
            char character = _text[_at];
            if (quote != '\0') {
                if (character == '\\' && !(_yaml && quote == '\'')) {
                    _at++;
                }
                else if (character == quote) {
                    if (_yaml && quote == '\'' && _at + 1 < _text.Length - 1 && _text[_at + 1] == quote)
                        _at++;
                    else
                        quote = '\0';
                }
            }
            else if (character is '\'' or '"') {
                quote = character;
            }
            else if (character is '{' or '[' or '(') {
                depth++;
            }
            else if (character is '}' or ']' or ')') {
                depth--;
            }
            else if (character == ',' && depth == 0) {
                break;
            }
        }
        int end = Math.Min(_at, _text.Length - 1);
        item = new(start, _text[start..end].TrimEnd().Length);
        balanced = quote == '\0' && depth == 0;
        _at++;
        return true;
    }

    private bool Block(out SourceSpan item, out bool balanced) {
        item = default;
        balanced = true;
        int start = -1, end = -1;
        while (_at < _text.Length) {
            int begin = _at;
            int length = _text[_at..].IndexOf('\n');
            int stop = length < 0 ? _text.Length : _at + length;
            ReadOnlySpan<char> raw = _text[begin..stop], line = raw.Trim();
            if (!line.IsEmpty && line[0] != '#') {
                int indent = raw.Length - raw.TrimStart().Length;
                bool entry = Dash(line);
                if (_indent < 0)
                    _indent = indent;
                if (start >= 0 && indent == _indent && entry)
                    break;
                if (start < 0) {
                    int dash = begin + indent;
                    int content = dash + 1;
                    while (content < stop && char.IsWhiteSpace(_text[content]))
                        content++;
                    ReadOnlySpan<char> token = WithoutComment(_text[content..stop]).TrimEnd();
                    start = token.IsEmpty ? dash : content;
                    end = token.IsEmpty ? dash + 1 : content + token.Length;
                    balanced &= entry && !token.IsEmpty;
                }
                else {
                    // A nested sequence/map or multiline scalar is one unsupported item, never extra colors.
                    end = stop;
                    balanced = false;
                }
            }
            _at = length < 0 ? _text.Length : stop + 1;
        }
        if (start < 0)
            return false;
        item = new(start, end - start);
        return true;
    }

    internal static bool Dash(ReadOnlySpan<char> line) => !line.IsEmpty && line[0] == '-' && (line.Length == 1 || char.IsWhiteSpace(line[1]));

    private static ReadOnlySpan<char> WithoutComment(ReadOnlySpan<char> text) {
        char quote = '\0';
        for (int i = 0; i < text.Length; i++) {
            char character = text[i];
            if (quote != '\0') {
                if (character == '\\' && quote == '"') {
                    i++;
                }
                else if (character == quote) {
                    if (quote == '\'' && i + 1 < text.Length && text[i + 1] == quote)
                        i++;
                    else
                        quote = '\0';
                }
            }
            else if (character is '\'' or '"') {
                quote = character;
            }
            else if (character == '#' && (i == 0 || char.IsWhiteSpace(text[i - 1]))) {
                return text[..i];
            }
        }
        return text;
    }
}
