using System.Globalization;
using System.Text.Json;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Edits;

/// <summary>A setting: its value as it is written, or the settings in it.</summary>
internal readonly record struct ConfigValue(string Key, string Written, List<ConfigValue>? Children) {
    /// <summary>The value without quotes.</summary>
    public string Text => Written.Length > 1 && Written[0] is '"' or '\'' && Written[^1] == Written[0]
        ? Written[0] == '"' ? Unescape(Written) : Written[1..^1].Replace("''", "'", StringComparison.Ordinal) : Written;

    public string Json() => Children is { } inner
        ? $"{{{string.Join(", ", inner.ConvertAll(entry => $"{Quoted(entry.Key)}: {entry.Json()}"))}}}"
        : Written is ['[', ..] && ConfigEdit.IsJson(Written) ? Written
        : Written is ['[', .. var items, ']'] ? $"[{string.Join(", ", Array.ConvertAll(items.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), Item))}]"
        : Written is "" or ['"' or '\'', ..] ? Quoted(Text) : ConfigEdit.Plain(Written, true);

    private static string Item(string item) => new ConfigValue("", item, null).Json();

    private static string Quoted(string text) => ConfigEdit.Json(text);

    private static string Unescape(string quoted) {
        try {
            using var json = JsonDocument.Parse(quoted);
            return json.RootElement.GetString() ?? "";
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException) {
            return quoted[1..^1]; // YAML has escapes that JSON has not
        }
    }
}

/// <summary>
/// Changes one setting: in the <c>%%{init: }%%</c> that has it, since a directive wins over the front matter, or else in the
/// front matter. The tree gives the front matter's own keys only, so the maps in it are read here: indented YAML, and the
/// <c>{…}</c> form that a directive has as well.
/// </summary>
internal sealed class ConfigEdit : TextChange {
    /// <summary>A key with its value. <paramref name="End"/> is behind all that belongs to it.</summary>
    private readonly record struct Entry(int Start, SourceSpan Key, SourceSpan Value, int End);

    private readonly MermaidDocument _document;

    public ConfigEdit(MermaidDocument document) : base(document.Source) {
        _document = document;
    }

    /// <summary>A text as JSON writes it. JSON has no way to write half of a surrogate pair, which a text cut at the wrong place has.</summary>
    internal static string Json(string text) {
        try {
            return $"\"{JsonEncodedText.Encode(text, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";
        }
        catch (ArgumentException) {
            throw new EditException("This text has half of a character in it.");
        }
    }

    /// <summary>The value of a setting as it is written, without quotes; empty when the source does not have it.</summary>
    public string Read(string key) {
        string[] path = Path(key);
        string value = "";
        foreach (SourceSpan map in Directives()) {
            if (Value(map, true, path.AsSpan(1)) is { } found)
                value = found; // the last directive wins
        }
        return value.Length > 0 || FrontMatter() is not { } content ? value : Value(content, false, path) ?? "";
    }

    public void Set(string key, string? value) {
        string[] path = Path(key);
        foreach (string name in path) {
            if (name != "wardley-beta" && !IsPlainId(name))
                throw new EditException("There is no such setting.");
        }
        bool own = path[0] != "config";
        if (string.IsNullOrWhiteSpace(value)) {
            if (!own) {
                foreach (SourceSpan map in Directives())
                    _ = RemoveIn(map, true, path.AsSpan(1), () => Remove(DirectiveAround(map)));
            }
            if (FrontMatter() is { } content)
                _ = RemoveIn(content, false, path, () => Remove(FrontMatterNode()));
            return;
        }
        if (value.AsSpan().ContainsAny('\r', '\n'))
            throw new EditException("A setting is one line.");
        if (!own) {
            SourceSpan last = default;
            foreach (SourceSpan map in Directives()) {
                if (Value(map, true, path.AsSpan(1)) is not null)
                    last = map;
            }
            if (!last.IsEmpty) {
                SetInFlow(last, path.AsSpan(1), value, true);
                return;
            }
        }
        if (FrontMatter() is { } block) {
            SetInBlock(block, "", path, value, isTop: true);
            return;
        }
        if (Source.AsSpan().TrimStart().StartsWith("---"))
            throw new EditException("The settings at the top have no end.");
        int start = Source.StartsWith('\uFEFF') ? 1 : 0;
        Insert(start, $"---{Eol}{Lines(path, "", value)}---{Eol}");
        SelectLast(Plain(value, false));
    }

    /// <summary>Writes settings under those that the front matter has; a directive wins over both.</summary>
    public void AddBelow(string json) {
        List<ConfigValue> settings;
        try {
            using var given = JsonDocument.Parse(json, new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 16 });
            if (given.RootElement.ValueKind != JsonValueKind.Object)
                throw new EditException("The settings are not a JSON object.");
            settings = Given(given.RootElement);
        }
        catch (JsonException exception) {
            throw new EditException(string.Create(CultureInfo.InvariantCulture, $"The settings are not JSON: see line {exception.LineNumber + 1}."));
        }
        if (settings.Count == 0)
            return;
        if (FrontMatter() is not { } content) {
            if (Source.AsSpan().TrimStart().StartsWith("---"))
                throw new EditException("The settings at the top have no end.");
            Insert(Source.StartsWith('\uFEFF') ? 1 : 0, $"---{Eol}{Line(settings)}---{Eol}");
            return;
        }
        foreach (Entry entry in Entries(content, false)) {
            if (!IsKey(entry, "config"))
                continue;
            List<ConfigValue> own = Tree(content, false).Find(static value => value.Key == "config").Children ?? [];
            Merge(settings, own);
            Replace(entry.Start, entry.End, Line(settings));
            return;
        }
        Insert(content.End, (content.End > 0 && Source[content.End - 1] != '\n' ? Eol : "") + Line(settings));

        string Line(List<ConfigValue> values) {
            return $"config: {new ConfigValue("", "", values).Json()}{Eol}";
        }
    }

    private static List<ConfigValue> Given(JsonElement map) {
        var values = new List<ConfigValue>();
        foreach (JsonProperty entry in map.EnumerateObject()) {
            if (entry.Value.ValueKind == JsonValueKind.Object)
                Merge(values, [new(entry.Name, "", Given(entry.Value))]);
            else if (entry.Value.ValueKind != JsonValueKind.Null)
                Merge(values, [new(entry.Name, Compact(entry.Value), null)]);
        }
        return values;
    }

    private static string Compact(JsonElement value) {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            value.WriteTo(writer);
        return System.Text.Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    internal static bool IsJson(string text) {
        try {
            using var json = JsonDocument.Parse(text);
            return true;
        }
        catch (JsonException) {
            return false;
        }
    }

    private static void Merge(List<ConfigValue> into, List<ConfigValue> from) {
        foreach (ConfigValue entry in from) {
            int at = into.FindIndex(known => known.Key == entry.Key);
            if (at < 0)
                into.Add(entry);
            else if (into[at].Children is { } known && entry.Children is { } added)
                Merge(known, added);
            else
                into[at] = entry;
        }
    }

    /// <summary>All settings, those of the front matter first and each directive over them, as Mermaid reads them.</summary>
    public List<ConfigValue> Settings() {
        var settings = new List<ConfigValue>();
        if (FrontMatter() is { } content) {
            foreach (ConfigValue entry in Tree(content, false)) {
                if (entry is { Key: "config", Children: { } config })
                    Merge(settings, config);
                else if (entry.Key == "displayMode")
                    Merge(settings, [new("gantt", "", [entry])]);
            }
        }
        foreach (SourceSpan map in Directives())
            Merge(settings, Tree(map, true));
        return settings;
    }

    // The reader limits how deep settings can nest.
    private List<ConfigValue> Tree(SourceSpan map, bool isFlow) {
        var tree = new List<ConfigValue>();
        foreach (Entry entry in Entries(map, isFlow)) {
            string key = Whole(entry.Key.Of(Source)), value = Whole(entry.Value.Of(Source));
            if (value.StartsWith('{')) {
                tree.Add(new(key, "", Tree(entry.Value, true)));
            }
            else if (value.Length > 0 || isFlow) {
                tree.Add(new(key, value, null));
            }
            else if (Children(entry) is { IsEmpty: false } below) {
                tree.Add(Source.AsSpan(below.Start, below.Length).TrimStart()[0] == '-'
                    ? new(key, Items(below), null) : new(key, "", Tree(below, false)));
            }
        }
        return tree;
    }

    /// <summary>The text with a sign for each half of a surrogate pair, which JSON cannot hold.</summary>
    private static string Whole(ReadOnlySpan<char> text) =>
        text.ContainsAnyInRange('\ud800', '\udfff') ? System.Text.Encoding.Unicode.GetString(System.Text.Encoding.Unicode.GetBytes(text.ToString())) : text.ToString();

    /// <summary>A list with an item on each line, as <c>[…]</c>.</summary>
    private string Items(SourceSpan lines) {
        var items = new List<string>();
        foreach (ReadOnlySpan<char> line in lines.Of(Source).EnumerateLines()) {
            if (line.TrimStart() is ['-', .. var item])
                items.Add(Whole(item.Trim()));
        }
        return $"[{string.Join(", ", items)}]";
    }

    /// <summary>The title and the display mode stand beside <c>config</c>, everything else in it.</summary>
    private static string[] Path(string key) => key is "title" or "displayMode" ? [key] : ("config." + key).Split('.');

    private SyntaxNode FrontMatterRow() => _document.TryGetFrontMatter(out FrontMatter written) ? written.Node : default;

    private SourceSpan FrontMatterNode() => FrontMatterRow().Span;

    /// <summary>The lines between the two <c>---</c>.</summary>
    private SourceSpan? FrontMatter() {
        if (FrontMatterRow() is not { IsDefault: false } node)
            return null;
        int start = Source.IndexOf('\n', node.Span.Start) + 1;
        int close = Source.AsSpan(0, node.Span.End).LastIndexOf("---");
        return start > 0 && close >= start ? Between(start, LineStart(close)) : null;
    }

    private List<SourceSpan> Directives() {
        var maps = new List<SourceSpan>();
        Collect(_document.Root);
        return maps;

        // The reader limits how deep a source can nest.
        void Collect(SyntaxNode parent) {
            foreach (SyntaxNode node in parent.Children()) {
                if (node.Kind != SyntaxKind.Directive)
                    Collect(node);
                else if (node.As<Directive>() is { HasArguments: true, Name: "init" or "initialize" } init && Source[init.ArgumentsSpan.Start] == '{')
                    maps.Add(init.ArgumentsSpan);
            }
        }
    }

    private SourceSpan DirectiveAround(SourceSpan map) {
        int start = Source.AsSpan(0, map.Start).LastIndexOf("%%{");
        int end = Source.IndexOf("}%%", map.End, StringComparison.Ordinal);
        return Between(start, end < 0 ? map.End : end + 3);
    }

    private string? Value(SourceSpan map, bool isFlow, ReadOnlySpan<string> path) {
        foreach (Entry entry in Entries(map, isFlow)) {
            if (!IsKey(entry, path[0]))
                continue;
            if (path.Length == 1)
                return entry.Value.Of(Source).Trim("\"'").ToString();
            return entry.Value.IsEmpty ? isFlow ? null : Value(Children(entry), false, path[1..])
                : Source[entry.Value.Start] == '{' ? Value(entry.Value, true, path[1..]) : null;
        }
        return null;
    }

    private void SetInBlock(SourceSpan map, string outer, ReadOnlySpan<string> path, string value, bool isTop = false) {
        string? indent = null;
        foreach (Entry entry in Entries(map, false)) {
            indent ??= Source[entry.Start..entry.Key.Start].TrimEnd('"', '\'');
            if (!IsKey(entry, path[0]))
                continue;
            if (path.Length > 1) {
                if (entry.Value.IsEmpty)
                    SetInBlock(Children(entry), indent, path[1..], value);
                else if (Source[entry.Value.Start] == '{')
                    SetInFlow(entry.Value, path[1..], value, false);
                else
                    throw new EditException($"“{path[0]}” has a value of its own.");
                return;
            }
            if (!Children(entry).Of(Source).IsWhiteSpace())
                throw new EditException($"“{path[0]}” holds other settings.");
            string text = Plain(value, false);
            if (entry.Value.IsEmpty)
                Insert(Source.IndexOf(':', entry.Key.End) + 1, " " + text);
            else
                Replace(entry.Value, text);
            SelectLast(text);
            return;
        }
        indent ??= isTop ? "" : outer + "  ";
        Insert(map.End, (map.End > 0 && Source[map.End - 1] != '\n' ? Eol : "") + Lines(path, indent, value));
        SelectLast(Plain(value, false));
    }

    private void SetInFlow(SourceSpan map, ReadOnlySpan<string> path, string value, bool isJson) {
        int last = map.Start + 1;
        foreach (Entry entry in Entries(map, true)) {
            last = entry.End;
            if (!IsKey(entry, path[0]))
                continue;
            bool isMap = !entry.Value.IsEmpty && Source[entry.Value.Start] == '{';
            if ((path.Length > 1) != isMap)
                throw new EditException(isMap ? $"“{path[0]}” holds other settings." : $"“{path[0]}” has a value of its own.");
            if (isMap) {
                SetInFlow(entry.Value, path[1..], value, isJson);
                return;
            }
            string text = Plain(value, isJson);
            Replace(entry.Value, text);
            SelectLast(text);
            return;
        }
        var line = new System.Text.StringBuilder(last > map.Start + 1 ? ", " : "");
        for (int i = 0; i < path.Length; i++)
            line.Append(i > 0 ? "{" : "").Append(isJson ? $"\"{path[i]}\"" : path[i]).Append(": ");
        Insert(last, line.Append(Plain(value, isJson)).Append('}', path.Length - 1).ToString());
        SelectLast(Plain(value, isJson));
    }

    /// <summary>Takes the key out, or calls <paramref name="removeMap"/> when the map would have nothing left. False without the key.</summary>
    private bool RemoveIn(SourceSpan map, bool isFlow, ReadOnlySpan<string> path, Action removeMap) {
        List<Entry> entries = Entries(map, isFlow);
        int at = -1;
        for (int i = 0; i < entries.Count; i++) {
            if (IsKey(entries[i], path[0]))
                at = i;
        }
        if (at < 0)
            return false;
        Entry entry = entries[at];
        if (path.Length > 1) {
            bool inner = !entry.Value.IsEmpty;
            return (!inner || Source[entry.Value.Start] == '{') && RemoveIn(inner ? entry.Value : Children(entry), inner, path[1..], RemoveEntry);
        }
        RemoveEntry();
        return true;

        void RemoveEntry() {
            // Comments beside the key count: they stay, and so does what holds them.
            SourceSpan inside = isFlow ? Between(map.Start + 1, map.End - 1) : map;
            if (Source.AsSpan(inside.Start, entry.Start - inside.Start).IsWhiteSpace() && Source.AsSpan(entry.End, inside.End - entry.End).Trim().Trim(',').IsWhiteSpace())
                removeMap();
            else if (!isFlow)
                Replace(entry.Start, entry.End, "");
            else if (at + 1 < entries.Count)
                Replace(entry.Start, entries[at + 1].Start, "");
            else
                Replace(at > 0 ? entries[at - 1].End : entry.Start, entry.End, "");
        }
    }

    private bool IsKey(Entry entry, string name) => entry.Key.Of(Source).SequenceEqual(name);

    /// <summary>What stands indented under a key.</summary>
    private SourceSpan Children(Entry entry) {
        int line = Source.IndexOf('\n', entry.Key.End);
        return line < 0 || line + 1 > entry.End ? Between(entry.End, entry.End) : Between(line + 1, entry.End);
    }

    private List<Entry> Entries(SourceSpan map, bool isFlow) {
        var entries = new List<Entry>();
        if (isFlow)
            ReadFlow(map, entries);
        else
            ReadBlock(map, entries);
        return entries;
    }

    private void ReadBlock(SourceSpan map, List<Entry> entries) {
        int indent = -1;
        for (int line = map.Start; line < map.End;) {
            int next = NextLine(line, map.End);
            ReadOnlySpan<char> text = Source.AsSpan(line, next - line);
            int first = text.IndexOfAnyExcept(' ', '\t');
            if (text.IsWhiteSpace() || text[first] == '#' || (indent >= 0 && first != indent) || !TryKey(line + first, next, out SourceSpan key, out int value)) {
                line = next;
                continue;
            }
            indent = first;
            int end = next;
            SourceSpan written = Scalar(value, next);
            if (!written.IsEmpty && Source[written.Start] == '{') {
                int close = Closed(written.Start, map.End);
                written = Between(written.Start, close);
                end = NextLine(close, map.End);
            }
            // Deeper lines belong to the key; blank ones and comments only with a deeper line behind them.
            for (int below = end; below < map.End;) {
                int after = NextLine(below, map.End);
                ReadOnlySpan<char> deeper = Source.AsSpan(below, after - below);
                int depth = deeper.IndexOfAnyExcept(' ', '\t');
                if (!deeper.IsWhiteSpace()) {
                    if (depth <= first && deeper[depth] != '#' && !(depth == first && deeper[depth] == '-'))
                        break;
                    if (depth > first || deeper[depth] == '-')
                        end = after;
                }
                below = after;
            }
            entries.Add(new(line, key, written, end));
            line = end;
        }
    }

    private void ReadFlow(SourceSpan map, List<Entry> entries) {
        int end = map.End - 1;
        for (int at = map.Start + 1; at < end;) {
            if (char.IsWhiteSpace(Source[at]) || Source[at] == ',') {
                at++;
                continue;
            }
            if (!TryKey(at, end, out SourceSpan key, out int value))
                return;
            while (value < end && char.IsWhiteSpace(Source[value]))
                value++;
            int stop = value;
            if (value < end && Source[value] is '{' or '[') {
                stop = Math.Min(Closed(value, end), end);
            }
            else if (value < end && Source[value] is '"' or '\'') {
                stop = Quoted(value, end);
            }
            else {
                while (stop < end && Source[stop] != ',')
                    stop++;
                stop = value + Source.AsSpan(value, stop - value).TrimEnd().Length;
            }
            entries.Add(new(at, key, Between(value, stop), stop));
            at = Math.Max(stop, at + 1);
        }
    }

    /// <summary>Reads <c>key:</c>, in quotes or not.</summary>
    private bool TryKey(int at, int end, out SourceSpan key, out int value) {
        int stop;
        if (Source[at] is '"' or '\'') {
            stop = Quoted(at, end);
            key = Between(at + 1, Math.Max(at + 1, stop - 1));
        }
        else {
            stop = at;
            while (stop < end && Source[stop] is not (':' or '\n' or '{' or '}' or ','))
                stop++;
            key = Between(at, at + Source.AsSpan(at, stop - at).TrimEnd().Length);
        }
        while (stop < end && Source[stop] is ' ' or '\t')
            stop++;
        value = stop + 1;
        return stop < end && Source[stop] == ':' && !key.IsEmpty;
    }

    /// <summary>A value on its line, without the blanks and the comment behind it.</summary>
    private SourceSpan Scalar(int at, int end) {
        while (at < end && char.IsWhiteSpace(Source[at]))
            at++;
        if (at == end || Source[at] == '#')
            return default;
        int stop;
        if (Source[at] is '"' or '\'') {
            stop = Quoted(at, end);
        }
        else {
            int comment = Source.AsSpan(at, end - at).IndexOf(" #");
            stop = comment < 0 ? end : at + comment;
        }
        return Between(at, at + Source.AsSpan(at, stop - at).TrimEnd().Length);
    }

    private int Quoted(int at, int end) {
        char quote = Source[at];
        for (int i = at + 1; i < end; i++) {
            if (Source[i] == '\\' && quote == '"')
                i++;
            else if (Source[i] == quote)
                return i + 1;
        }
        return end;
    }

    private int Closed(int at, int end) {
        int depth = 0;
        for (int i = at; i < end; i++) {
            switch (Source[i]) {
                case '"' or '\'':
                    i = Quoted(i, end) - 1;
                    break;
                case '{' or '[':
                    depth++;
                    break;
                case '}' or ']' when --depth == 0:
                    return i + 1;
            }
        }
        return end;
    }

    private int NextLine(int at, int end) => Source.IndexOf('\n', at, end - at) is var line and >= 0 ? line + 1 : end;

    private string Lines(ReadOnlySpan<string> path, string indent, string value) {
        var text = new System.Text.StringBuilder();
        for (int i = 0; i < path.Length; i++, indent += "  ")
            text.Append(indent).Append(path[i]).Append(i + 1 < path.Length ? ":" : ": " + Plain(value, false)).Append(Eol);
        return text.ToString();
    }

    /// <summary>The value as YAML or JSON reads it back: numbers and truth values stay what they are.</summary>
    internal static string Plain(string value, bool isJson) {
        value = value.Trim();
        if (value is "true" or "false" || (double.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _) && char.IsAsciiDigit(value[^1])))
            return value;
        bool plain = !isJson && char.IsAsciiLetter(value[0]) && value != "null";
        foreach (char c in value)
            plain &= char.IsLetterOrDigit(c) || c is '-' or '_' or ' ' or '.' or '/' or '(' or ')';
        return plain ? value : $"\"{JsonEncodedText.Encode(value, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";
    }

    private static SourceSpan Between(int start, int end) => new(start, end - start);
}
