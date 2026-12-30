using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Suggestions;

/// <summary>
/// Finds what may be written at a place. All names come from <see cref="MermaidNames"/>, <see cref="Kinds"/> and <see cref="Offers"/>, and from the diagram
/// itself; here is only where each may stand. In a text or a comment there is nothing.
/// </summary>
internal sealed class Completer {
    private const int MaxItems = 60, MaxProperties = 2000;

    /// <summary>The keywords behind which the id of an element stands. A test holds that each is a keyword of a parser.</summary>
    internal static readonly string[] BeforeIds = [
        "style", "class", "click", "link", "links", "callback", "cssClass", "properties", "details", "activate", "deactivate", "destroy", "checkout", "switch", "merge", "note",
    ];

    private readonly SourceModel _model;
    private readonly string _source;
    private readonly int _at;
    private readonly DiagramType? _type;
    private readonly List<Completion> _starting = [], _containing = [];
    private int _word;
    private bool _isChoice;

    public Completer(SourceModel model, int at) => (_model, _source, _at, _type) = (model, model.Document.Source, at, model.Document.Type);

    private ReadOnlySpan<char> Word => _source.AsSpan(_word, _at - _word);

    public CompletionList Find() {
        _word = _at;
        int body = BodyStart(_source);
        if (_at < body || body == 0 && _source.AsSpan().TrimStart('\uFEFF').StartsWith("---"))
            Settings();
        else if (Directive() is >= 0 and var map)
            Setting(map, [], true);
        else
            Line(body);
        if (_starting.Count < MaxItems)
            _starting.AddRange(_containing);
        if (_starting.Count > MaxItems)
            _starting.RemoveRange(MaxItems, _starting.Count - MaxItems);
        // What stands there already needs no list.
        return _starting.Count == 0 || _starting.Count == 1 && Word.SequenceEqual(_starting[0].Insert)
            ? CompletionList.None : new(SourceSpan.FromBounds(_word, _at), _starting, _isChoice);
    }

    /// <summary>Takes a name that starts with the word, or at the end of the list one that has it within.</summary>
    private void Offer(CompletionKind kind, string text, string name = "", string? insert = null, bool isLoose = true) {
        ReadOnlySpan<char> word = Word;
        if (text.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            _starting.Add(new(kind, text, name, insert));
        else if (isLoose && word.Length > 2 && (text.Contains(word, StringComparison.OrdinalIgnoreCase) || name.Contains(word, StringComparison.OrdinalIgnoreCase)))
            _containing.Add(new(kind, text, name, insert));
    }

    private void OfferAll(CompletionKind kind, IReadOnlyList<string> names) {
        for (int i = 0; i < names.Count; i++)
            Offer(kind, names[i]);
    }

    // ---- The settings ----

    /// <summary>Behind the settings at the top; 0 when there are none, or when they have no end.</summary>
    internal static int BodyStart(string source) {
        int at = source.StartsWith('\uFEFF') ? 1 : 0;
        while (at < source.Length && char.IsWhiteSpace(source[at]))
            at++;
        if (!source.AsSpan(at).StartsWith("---"))
            return 0;
        for (int line = Next(source, at); line < source.Length; line = Next(source, line)) {
            if (LineAt(source, line).TrimEnd() is "---")
                return Next(source, line);
        }
        return 0;
    }

    private static int Next(string source, int at) => source.IndexOf('\n', at) is >= 0 and var end ? end + 1 : source.Length;
    private static ReadOnlySpan<char> LineAt(string source, int start) => source.AsSpan(start) is var rest && rest.IndexOf('\n') is >= 0 and var end ? rest[..end] : rest;
    private int LineStart(int at) => at == 0 ? 0 : _source.LastIndexOf('\n', at - 1) + 1;

    /// <summary>The indented lines between the dashes: each name that is indented less is a part of the path.</summary>
    private void Settings() {
        int start = LineStart(_at);
        if (start == 0 || LineAt(_source, start) is var line && line.TrimStart() is ['#', ..] || line.TrimEnd() is "---" or "--" or "-" && _at > start)
            return;
        var path = new List<string>();
        int indent = line.Length - line.TrimStart(' ').Length;
        for (int above = start; above > 0 && indent > 0;) {
            above = LineStart(above - 1);
            ReadOnlySpan<char> outer = LineAt(_source, above);
            ReadOnlySpan<char> text = outer.TrimStart(' ');
            int depth = outer.Length - text.Length;
            if (depth >= indent || text.IsWhiteSpace() || text[0] == '#')
                continue;
            indent = depth;
            if (text.IndexOf(':') is > 0 and var colon)
                path.Insert(0, text[..colon].Trim("\"' ").ToString());
        }
        ReadOnlySpan<char> before = _source.AsSpan(start, _at - start);
        if (before.IndexOf(':') is var end && end > 0 && before[end..].IndexOf('{') is >= 0 and var brace) {
            path.Add(before[..end].Trim("\"' ").ToString());
            Setting(start + end + brace, path, false);
            return;
        }
        if (end > 0) {
            path.Add(before[..end].Trim("\"' ").ToString());
            _word = start + end + 1;
            if (_word < _at && _source[_word] == ' ')
                Value(path);
            return;
        }
        _word = start;
        Name(path, false);
    }

    /// <summary>The settings of the <c>%%{init: …}%%</c> that is around the caret; -1 outside of one.</summary>
    private int Directive() {
        int start = _source.AsSpan(0, _at).LastIndexOf("%%{");
        if (start < 0 || _source.AsSpan(start, _at - start).Contains("}%%", StringComparison.Ordinal))
            return -1;
        int map = _source.AsSpan(start + 3, _at - start - 3).IndexOf('{');
        return map < 0 ? -1 : start + 3 + map;
    }

    /// <summary>In <c>{…}</c>, from its brace on.</summary>
    private void Setting(int map, List<string> path, bool isJson) {
        string key = "";
        int start = map + 1, depth = path.Count;
        bool isValue = false;
        char quote = '\0';
        for (int at = map + 1; at < _at; at++) {
            char sign = _source[at];
            if (quote != '\0') {
                if (sign == '\\')
                    at++;
                else if (sign == quote)
                    quote = '\0';
                continue;
            }
            switch (sign) {
                case '"' or '\'':
                    quote = sign;
                    break;
                case ':' when !isValue:
                    (key, isValue, start) = (_source.AsSpan(start, at - start).Trim("\"' \r\n\t").ToString(), true, at + 1);
                    break;
                case ',':
                    (isValue, start) = (false, at + 1);
                    break;
                case '{':
                    path.Add(key);
                    (isValue, start) = (false, at + 1);
                    break;
                case '}':
                    if (path.Count == depth)
                        return;
                    path.RemoveAt(path.Count - 1);
                    (isValue, start) = (true, at + 1);
                    break;
            }
        }
        _word = Math.Min(start, _at);
        if (isValue) {
            path.Add(key);
            Value(path, isJson);
        }
        else
            Name(path, isJson);
    }

    private bool SkipToWord() {
        while (_word < _at && char.IsWhiteSpace(_source[_word]))
            _word++;
        bool isQuoted = _word < _at && _source[_word] is '"' or '\'';
        if (isQuoted)
            _word++;
        return isQuoted;
    }

    private void Name(List<string> path, bool isJson) {
        bool isQuoted = SkipToWord();
        _isChoice = true;
        string end = isQuoted ? "" : isJson ? "\": " : ": ", start = isJson && !isQuoted ? "\"" : "";
        if (path.Count == 0 && !isJson) {
            foreach (string own in (ReadOnlySpan<string>)["config", "title", "displayMode"])
                Offer(CompletionKind.Setting, own, "", own + (own == "config" ? ":" : ": "));
            return;
        }
        if (!isJson) {
            if (path[0] != "config")
                return;
            path.RemoveAt(0);
        }
        if (path is [.., "themeVariables"]) {
            foreach (string variable in DiagramTheme.VariableNames)
                Offer(CompletionKind.Setting, variable.Replace('#', '1'), "", start + variable.Replace('#', '1') + end);
            return;
        }
        string outer = path.Count == 0 ? "" : string.Join('.', path) + ".", last = "";
        foreach (MermaidSetting setting in MermaidNames.GetSettings(_type)) {
            if (!setting.Key.StartsWith(outer, StringComparison.Ordinal))
                continue;
            ReadOnlySpan<char> rest = setting.Key.AsSpan(outer.Length);
            int dot = rest.IndexOf('.');
            bool holds = dot >= 0 || setting is { Type: MermaidSettingType.List, Values.Count: 0 };
            string name = (dot < 0 ? rest : rest[..dot]).ToString();
            if (name != last)
                Offer(CompletionKind.Setting, name, dot >= 0 || setting.Default is null ? "" : $"usually {setting.Default}", start + name + (holds && !isJson && !isQuoted ? ":" : end));
            last = name;
        }
    }

    private void Value(List<string> path, bool isJson = false) {
        bool isQuoted = SkipToWord();
        _isChoice = true;
        if (path[0] == "config")
            path.RemoveAt(0);
        else if (!isJson && path is not ["displayMode"])
            return;
        string key = path is ["displayMode"] ? "gantt.displayMode" : string.Join('.', path);
        foreach (MermaidSetting setting in MermaidNames.GetSettings(path is ["displayMode"] ? DiagramType.Gantt : _type)) {
            if (setting.Key != key)
                continue;
            if (setting.Type == MermaidSettingType.Boolean) {
                Offer(CompletionKind.Value, "true");
                Offer(CompletionKind.Value, "false");
            }
            foreach (string value in setting.Values)
                Offer(CompletionKind.Value, value, value == setting.Default ? "usual" : "", isJson && !isQuoted ? $"\"{value}\"" : value);
            return;
        }
    }

    // ---- The diagram ----

    private void Line(int body) {
        int start = LineStart(_at);
        while (start < _at && _source[start] is ' ' or '\t' or '\r')
            start++;
        ReadOnlySpan<char> line = _source.AsSpan(start, _at - start);
        if (line.StartsWith("%%"))
            return;
        int header = Header(body);
        if (header >= start && line.IndexOfAny(' ', '\t') < 0) {
            _word = start;
            foreach (string known in MermaidNames.Headers)
                Offer(CompletionKind.Type, known);
            return;
        }
        if (_type is not { } type || Icon(line) || Property(type) || IsText(line))
            return;
        int word = _at;
        while (word > start && IsOfWord(_source[word - 1], word - 1 == start || line.IndexOfAny(' ', '\t') < 0))
            word--;
        _word = word;
        ReadOnlySpan<char> before = _source.AsSpan(start, word - start);
        if (before.IsEmpty) {
            OfferAll(CompletionKind.Keyword, MermaidNames.GetKeywords(type));
            Offer(CompletionKind.Keyword, "accTitle", "Title for screen readers", "accTitle: ");
            Offer(CompletionKind.Keyword, "accDescr", "Description for screen readers", "accDescr: ");
            if (_model.HasLinks || _model.Offers.LinkKinds.Length > 0)
                Ids();
            return;
        }
        ReadOnlySpan<char> first = before[..(before.IndexOfAny(' ', '\t') is >= 0 and var blank ? blank : before.Length)], rest = before.TrimEnd();
        bool hasBlank = rest.Length < before.Length, hasColon = rest is [.., ':'];
        ReadOnlySpan<char> name = rest.TrimEnd(':').TrimEnd();
        name = name[(name.LastIndexOfAny(" \t,(") + 1)..];
        if ((hasBlank || hasColon) && (hasColon || name.Length == rest.Length) && MermaidNames.GetValues(type, name.ToString()) is { Count: > 0 } values) {
            _isChoice = true;
            OfferAll(CompletionKind.Value, values);
            return;
        }
        if (rest.EndsWith(":::") || first is "class" && _model.Type is not "class" && rest.Length < before.Length && rest.IndexOfAny(' ', '\t') > 0 && rest[^1] != ',') {
            StyleClasses();
            return;
        }
        // The arrow may still grow; once it cannot, what it points to is next.
        if (word == _at && !hasBlank && IsLinkSign(rest[^1])) {
            Links(start);
            if (_starting.Count > 0)
                return;
            _word = _at;
        }
        if (EndsInLink(rest) || rest[^1] == '&') {
            Ids();
            if (_model.Type == "state")
                Offer(CompletionKind.Element, "[*]", "Start or end");
            return;
        }
        if (hasBlank && (name.Length == rest.Length || rest[^1] == ',') && IsBeforeIds(first) || type == DiagramType.C4 && first.IndexOf('(') > 0 && first is ['R' or 'B' or 'U', ..] && before.Count(',') < 2) {
            Ids();
            return;
        }
        if (hasColon || IsOfWord(_source[_at - 1], false) && word < _at)
            return;
        Links(start);
    }

    private static bool IsBeforeIds(ReadOnlySpan<char> word) {
        foreach (string known in BeforeIds) {
            if (word.Equals(known, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>The line that says what the diagram is, or the end of a source without one.</summary>
    private int Header(int body) {
        int at = body;
        while (at < _source.Length) {
            if (char.IsWhiteSpace(_source[at]) || _source[at] == '\uFEFF')
                at++;
            else if (_source.AsSpan(at).StartsWith("%%{") && _source.IndexOf("}%%", at, StringComparison.Ordinal) is >= 0 and var end)
                at = end + 3;
            else if (_source.AsSpan(at).StartsWith("%%"))
                at = Next(_source, at);
            else
                break;
        }
        return at;
    }

    // A minus belongs to the first word (x-axis), and to a line behind an id (A--).
    private static bool IsOfWord(char sign, bool isFirst) => char.IsLetterOrDigit(sign) || sign == '_' || sign == '-' && isFirst;

    private static bool IsLinkSign(char sign) => sign is '-' or '=' or '.' or '<' or '>' or '|' or '{' or '}' or '*' or '~' or ')';

    /// <summary>Whether a line or an arrow is the last there, with its text or the sign of an activation.</summary>
    private static bool EndsInLink(ReadOnlySpan<char> text) {
        if (text is [.., '|'] && text[..^1].LastIndexOf('|') is > 0 and var open)
            text = text[..open].TrimEnd();
        if (text is [.., '+' or '-'] && text.TrimEnd("+-") is [.., '>' or ')'] arrow)
            text = arrow;
        if (text is [.., 'x' or 'o', _] or [.., 'x' or 'o'])
            text = text.TrimEnd("xo") is [.., '-' or '='] line ? line : text;
        return text.Length > 1 && IsLinkSign(text[^1]) && (IsLinkSign(text[^2]) || text[^1] == '>') && text[^1] != '}' || text is [.., '-' or '.', '-' or '.' or 'o', '{'];
    }

    private void Links(int start) {
        int signs = _at;
        while (signs > start && IsLinkSign(_source[signs - 1]))
            signs--;
        ReadOnlySpan<char> before = _source.AsSpan(start, signs - start).TrimEnd();
        if (before.IsEmpty || !(IsOfWord(before[^1], false) || before[^1] is ']' or ')' or '}' or '"' or '`'))
            return;
        // Words such as `satisfies` stand between two signs, which only the requirements have.
        bool isRelation = _model.Type == "requirement";
        _word = signs;
        foreach (DiagramKind kind in _model.HasLinks ? Kinds.Of(_model.Type).Links : _model.Offers.LinkKinds) {
            if (isRelation)
                Offer(CompletionKind.Link, $"- {kind.Id} ->", kind.Name, isLoose: false);
            else if (!char.IsUpper(kind.Id[0]) && !Word.SequenceEqual(kind.Id))
                Offer(CompletionKind.Link, kind.Id, kind.Name, isLoose: false);
        }
    }

    /// <summary>What stands in quotes, or in the brackets of a shape, is the author's own.</summary>
    private bool IsText(ReadOnlySpan<char> line) {
        if ((line.Count('"') & 1) != 0)
            return true;
        bool hasShapes = _model.Type is "flowchart" or "swimlane" or "block" or "agentflow" or "architecture" or "usecase";
        if (hasShapes)
            return line.Count('[') > line.Count(']') || line.Count('(') > line.Count(')') || line.Count('{') > line.Count('}') || line.LastIndexOf('|') is > 0 and var bar && (line.Count('|') & 1) != 0 && bar > 0;
        // A message, a transition or a relationship has its text behind a colon.
        return _model.Type is "sequence" or "state" or "class" or "er" && line.IndexOf(':') is > 0 and var colon && line[colon..] is not [':', ':', ':', ..] && !line.Contains(":::", StringComparison.Ordinal);
    }

    private bool Icon(ReadOnlySpan<char> line) {
        int label = line.LastIndexOf("fa:"), node = line.LastIndexOf("::icon(");
        bool isOwn = label >= 0 && line[label..].IndexOfAny(" ]\")") < 0;
        if (!isOwn && (node < 0 || line[node..].Contains(')'))) {
            // An architecture has its own few.
            int open = line.LastIndexOf('(');
            if (_type != DiagramType.Architecture || open < 0 || line[open..].Contains(')') || (line.Count('"') & 1) != 0)
                return false;
            (_word, _isChoice) = (_at - line.Length + open + 1, true);
            OfferAll(CompletionKind.Icon, MermaidNames.GetValues(DiagramType.Architecture, "icon"));
            return true;
        }
        _word = isOwn ? _at - line.Length + label + 3 : _at - line.Length + node + 7 + (line[(node + 7)..].LastIndexOf(' ') + 1);
        _isChoice = true;
        OfferAll(CompletionKind.Icon, MermaidNames.Icons);
        return true;
    }

    /// <summary>In <c>@{ shape: … }</c>.</summary>
    private bool Property(DiagramType type) {
        int from = Math.Max(0, _at - MaxProperties), start = _source.AsSpan(from, _at - from).LastIndexOf("@{");
        if (start < 0 || _source.AsSpan(from + start, _at - from - start).Contains('}') || MermaidNames.GetProperties(type) is not { Count: > 0 } properties)
            return false;
        start += from + 2;
        int part = start + _source.AsSpan(start, _at - start).LastIndexOfAny(',', '\n') + 1;
        ReadOnlySpan<char> text = _source.AsSpan(part, _at - part);
        _isChoice = true;
        if (text.IndexOf(':') is >= 0 and var colon) {
            string name = text[..colon].Trim("\"' \r\t").ToString();
            _word = part + colon + 1;
            _ = SkipToWord();
            if (name == "icon")
                OfferAll(CompletionKind.Icon, MermaidNames.Icons);
            else if (name == "shape")
                Shapes(MermaidNames.GetValues(type, name));
            else
                OfferAll(CompletionKind.Value, MermaidNames.GetValues(type, name));
            return true;
        }
        _word = part;
        _ = SkipToWord();
        foreach (string property in properties)
            Offer(CompletionKind.Setting, property, "", property + ": ");
        return true;
    }

    /// <summary>The shapes that have a name for people first, then their other names.</summary>
    private void Shapes(IReadOnlyList<string> names) {
        foreach (ref readonly Shape shape in Kinds.Shapes.AsSpan())
            Offer(CompletionKind.Shape, shape.Id, shape.Name);
        foreach (string name in names) {
            if (Word.Length > 0 && !Array.Exists(Kinds.Shapes, shape => shape.Id == name))
                Offer(CompletionKind.Shape, name);
        }
    }

    private void StyleClasses() {
        for (int at = 0; at < _source.Length; at = Next(_source, at)) {
            ReadOnlySpan<char> line = LineAt(_source, at).Trim();
            if (line.StartsWith("classDef ") && line[9..].TrimStart() is var name && name.IndexOf(' ') is > 0 and var end)
                Offer(CompletionKind.Value, name[..end].ToString(), "Style");
        }
    }

    private void Ids() {
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach ((string id, Element element) in Ids(_model)) {
            // The word being typed reads as an element of its own.
            if (!(Word.SequenceEqual(id) && element.Span.Start <= _word && element.Span.End >= _at) && known.Add(id))
                Offer(CompletionKind.Element, id, element.Label == id ? "" : element.Label.ReplaceLineEndings(" "));
        }
    }

    /// <summary>The ids by which other statements name an element, as they are written.</summary>
    public static IEnumerable<(string Id, Element Element)> Ids(SourceModel model) {
        foreach (Element element in model.Elements) {
            string id = model.HasLinks ? element.Id
                : model.Offers.IsEnd(element.Kind) || element.Kind == "branch" ? ItemEdit.Written(model, element) : "";
            if (id.Length > 0 && !id.StartsWith("[*]", StringComparison.Ordinal))
                yield return (id, element);
        }
        if (model.Type is not ("flowchart" or "swimlane"))
            yield break;
        foreach (Element group in model.Groups)
            yield return (group.Id, group);
    }
}
