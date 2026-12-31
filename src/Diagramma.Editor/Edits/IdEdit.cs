using Diagramma.Mermaid;


namespace Diagramma.Editor.Edits;

/// <summary>
/// Gives an element another id wherever the source names it. The uses are found by their letters, outside texts and comments, and the new source is read
/// again: it has to be the same diagram, with the one name changed.
/// </summary>
internal static class IdEdit {
    public static DiagramId? Find(SourceModel model, int at) {
        string source = model.Document.Source;
        int start = at, end = at;
        while (start > 0 && IsOfId(source[start - 1]))
            start--;
        while (end < source.Length && IsOfId(source[end]))
            end++;
        if (start == end)
            return null;
        string? id = null;
        foreach ((string known, _) in Completer.Ids(model)) {
            // An id may have signs and blanks, or a line glued to it.
            string bare = known.Trim('"', '\'');
            if ((id is null || bare.Length > id.Length) && bare.Length > 0
                && source.AsSpan(Math.Max(0, start - bare.Length), Math.Min(source.Length, end + bare.Length) - Math.Max(0, start - bare.Length)).Contains(bare, StringComparison.Ordinal)
                && Holding(source, bare, start, at) >= 0) {
                id = bare;
            }
        }
        if (id is null)
            return null;
        List<SourceSpan> uses = Uses(model, id);
        foreach (SourceSpan use in uses) {
            if (use.Start <= at && use.End >= at)
                return new(id, use, uses);
        }
        return null;
    }

    private static int Holding(string source, string id, int start, int at) {
        for (int from = Math.Max(0, start - id.Length); from <= at && source.IndexOf(id, from, StringComparison.Ordinal) is >= 0 and var found && found <= at; from = found + 1) {
            if (found + id.Length >= at)
                return found;
        }
        return -1;
    }

    public static string Apply(SourceModel model, int at, string id, Func<string, SourceModel> read) {
        DiagramId old = Find(model, at) ?? throw new EditException("There is no id here.");
        id = id.Trim();
        if (id.Length == 0 || id.AsSpan().ContainsAny("\r\n\""))
            throw new EditException("An id is one word.");
        if (id == old.Id)
            return model.Document.Source;
        foreach ((string known, _) in Completer.Ids(model)) {
            if (known.AsSpan().Trim("\"'").SequenceEqual(id))
                throw new EditException($"There is a “{id}” already.");
        }
        string source = model.Document.Source;
        var text = new System.Text.StringBuilder(source.Length + 64);
        int from = 0;
        foreach (SourceSpan use in old.Uses) {
            text.Append(source, from, use.Start - from).Append(id);
            from = use.End;
        }
        string changed = text.Append(source, from, source.Length - from).ToString();
        // The reader keeps one document at a time.
        Shape before = Shape.Of(model, old.Id, id), after = Shape.Of(read(changed), old.Id, id);
        return before.Equals(after) ? changed : throw new EditException($"Mermaid would not read the same diagram with “{id}” as this id.");
    }

    /// <summary>What a diagram is but for its places and the one id.</summary>
    private sealed record Shape(string Text) {
        public static Shape Of(SourceModel model, string old, string id) {
            var text = new System.Text.StringBuilder(model.Type);
            var at = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Element element in model.Elements)
                at.TryAdd(element.Id, at.Count);
            foreach (Element group in model.Groups)
                at.TryAdd(group.Id, at.Count);
            foreach (Element element in model.Elements)
                Add(element);
            foreach (Element group in model.Groups)
                Add(group);
            foreach (Link link in model.Links)
                text.Append('\n').Append(Place(link.From)).Append(' ').Append(link.Kind).Append(' ').Append(Place(link.To)).Append(' ').Append(link.Label);
            return new(text.ToString());

            int Place(string? name) {
                return name is not null && at.TryGetValue(name, out int place) ? place : -1;
            }

            void Add(in Element element) {
                text.Append('\n').Append(element.Kind).Append(' ').Append(Place(element.Group)).Append(' ').Append(element.Label == old ? id : element.Label);
            }
        }
    }

    private static bool IsOfId(char sign) => char.IsLetterOrDigit(sign) || sign is '_' or '-';

    // ---- The uses ----

    private static List<SourceSpan> Uses(SourceModel model, string id) {
        string source = model.Document.Source, type = model.Type;
        var uses = new List<SourceSpan>();
        var texts = new List<SourceSpan>();
        foreach (Element element in model.Elements)
            AddText(element.LabelSpan, element.Label, !element.Item.Id.IsEmpty && element.Item.Id.Start != element.LabelSpan.Start);
        foreach (Element group in model.Groups)
            AddText(group.LabelSpan, group.Label);
        foreach (Link link in model.Links)
            AddText(link.LabelSpan, null);
        texts.Sort(static (a, b) => a.Start - b.Start);
        IReadOnlyList<string> keywords = model.Document.Type is { } own ? MermaidNames.GetKeywords(own) : [];
        bool isBody = false;
        int nextText = 0;
        for (int line = Completer.BodyStart(source); line < source.Length;) {
            int end = source.IndexOf('\n', line) is >= 0 and var feed ? feed : source.Length;
            ReadOnlySpan<char> text = source.AsSpan(line, end - line), bare = text.Trim();
            ReadOnlySpan<char> first = bare[..(bare.IndexOfAny(" \t:") is >= 0 and var blank ? blank : bare.Length)];
            bool wasBody = isBody;
            if (type is "class" or "er" or "requirement")
                isBody = isBody ? bare is not ['}', ..] : bare is [.., '{'] && first is not ("namespace" or "subgraph");
            if (!wasBody && !bare.StartsWith("%%") && !IsTextLine(first)) {
                int stop = type is "sequence" or "state" or "class" or "er" ? Colon(text) : text.Length;
                for (int at = 0; at < stop && text[at..stop].IndexOf(id) is >= 0 and var found; at += found + id.Length) {
                    int place = line + at + found;
                    while (nextText < texts.Count && texts[nextText].End <= place)
                        nextText++;
                    bool isText = nextText < texts.Count && texts[nextText].Start <= place;
                    if (!isText && StandsAlone(text, at + found, id.Length, type == "sequence") && !IsQuoted(text, at + found, id.Length))
                        uses.Add(new(place, id.Length));
                }
            }
            line = end + 1;
        }
        return uses;

        // Without a label of its own an element shows its id.
        void AddText(SourceSpan span, string? label, bool isApart = false) {
            if (!span.IsEmpty && (label != id || isApart || IsShape(span)))
                texts.Add(span);
        }

        // A label that is the same word as the id stays: A[A].
        bool IsShape(SourceSpan span) {
            return span.Start > 0 && source[span.Start - 1] is '[' or '(' or '{' or '/' or '\\' or '>' && model.HasLinks;
        }

        // The first word is the id itself, or a keyword before one; the text of any other keyword is not looked at.
        bool IsTextLine(ReadOnlySpan<char> first) {
            if (first.Trim(':') is "title" or "accTitle" or "accDescr" or "classDef" or "linkStyle" or "direction")
                return true;
            if (type != "sequence")
                return false;
            foreach (string keyword in keywords) {
                if (first.Equals(keyword, StringComparison.OrdinalIgnoreCase))
                    return !(keyword is "participant" or "actor" or "create" || Array.IndexOf(Completer.BeforeIds, keyword) >= 0);
            }
            return false;
        }
    }

    /// <summary>Where the text of a line begins: at its colon, but not at the three before a style.</summary>
    private static int Colon(ReadOnlySpan<char> line) {
        for (int at = 0; at < line.Length; at++) {
            if (line[at] != ':')
                continue;
            if (line[at..].StartsWith(":::"))
                at += 2;
            else
                return at;
        }
        return line.Length;
    }

    private static bool StandsAlone(ReadOnlySpan<char> line, int at, int length, bool isSequence) {
        ReadOnlySpan<char> before = line[..at], after = line[(at + length)..];
        if ((after is [var next, ..] && (char.IsLetterOrDigit(next) || next == '_')) || (!isSequence && after is ['-', var letter, ..] && char.IsLetterOrDigit(letter)))
            return false;
        if (before is not [.., var last])
            return true;
        if (isSequence && last == 'x' && before is [.., '-', 'x'])
            return true;
        return !(char.IsLetterOrDigit(last) || last == '_' || (!isSequence && last == '-' && before is [.., var letterBefore, '-'] && char.IsLetterOrDigit(letterBefore)));
    }

    /// <summary>In quotes it is a text, unless it is all there is in them: <c>"My id"</c>.</summary>
    private static bool IsQuoted(ReadOnlySpan<char> line, int at, int length) =>
        (line[..at].Count('"') & 1) != 0 && !(line[at - 1] == '"' && at + length < line.Length && line[at + length] == '"');
}
