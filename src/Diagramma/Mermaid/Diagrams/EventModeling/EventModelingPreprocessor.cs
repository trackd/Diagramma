namespace Diagramma.Mermaid.Diagrams.EventModeling;

/// <summary>Applies reference source-view rewrites while retaining ranges into the original source.</summary>
internal sealed class EventModelingPreprocessor {
    private readonly MermaidDocument _document;
    private readonly List<SourceSpan> _directives = [];
    private readonly List<int> _positions = [];
    private readonly string _text;
    private bool _changed;

    internal EventModelingPreprocessor(MermaidDocument document) {
        _document = document;
        ReadOnlySpan<char> source = document.SourceText;
        int scanStart = document.TryGetFrontMatter(out FrontMatter frontMatter) ? frontMatter.Node.Span.End : 0;
        var existing = new HashSet<int>();
        foreach (Directive directive in document.Descendants<Directive>())
            existing.Add(directive.Node.Span.Start);
        var reported = new HashSet<int>();
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.InvalidDirective)
                reported.Add(diagnostic.Span.Start);
        }
        bool[]? quotes = TagQuotes(source, document.BodyStart);
        TextBufferWriter text = TextBufferWriter.Rent();
        try {
            int directiveClose = -1;
            bool searchedToEnd = false;
            for (int i = 0; i < source.Length;) {
                if (i >= scanStart && source[i..].StartsWith("%%{", StringComparison.Ordinal)) {
                    if (!searchedToEnd && directiveClose < i + 3) {
                        int closeOffset = source[(i + 3)..].IndexOf("}%%", StringComparison.Ordinal);
                        directiveClose = closeOffset < 0 ? -1 : i + 3 + closeOffset;
                        searchedToEnd = directiveClose < 0;
                    }
                    int close = directiveClose;
                    // In the body, an unclosed directive takes what Mermaid 13's (v12's) directive regex takes: the word after its
                    // name, which may stand on a later line, or else the rest of the text, with a warning. What is left is lexed:
                    // `%%{ x` over `tf 01 evt A` leaves `01 evt A`, a syntax error, as in Mermaid.
                    if (close < 0 && i >= document.BodyStart && Preamble.InlineDirective(document, i) is var resume and >= 0) {
                        _changed = true;
                        i = resume;
                        continue;
                    }
                    bool hasName = close < 0 ? HasName(source, i, lineOnly: true) : HasName(source[..close], i);
                    if (close < 0 && hasName) {
                        if (reported.Add(i))
                            document.Error(new SourceSpan(i, 3), DiagnosticCode.InvalidDirective);
                    }
                    else if (close >= 0 && hasName) {
                        int end = close + 3;
                        if (!existing.Contains(i))
                            _directives.Add(SourceSpan.FromBounds(i, end));
                        if (i >= document.BodyStart) {
                            _changed = true;
                            i = end;
                            continue;
                        }
                        while (i < end) {
                            _positions.Add(i);
                            text.Write(source[i++]);
                        }
                        continue;
                    }
                }
                _positions.Add(i);
                bool quote = quotes is not null && quotes[i];
                _changed |= quote;
                text.Write(quote ? '\'' : source[i]);
                i++;
            }
            _text = DropSemicolons(text.WrittenSpan, document.BodyStart);
        }
        finally {
            TextBufferWriter.Return(text);
        }
    }

    private static bool[]? TagQuotes(ReadOnlySpan<char> source, int start) {
        bool[]? result = null;
        int next = source[start..].IndexOf('<');
        int at = next < 0 ? -1 : start + next;
        while (at >= 0 && at + 1 < source.Length) {
            if (!(char.IsAsciiLetterOrDigit(source[at + 1]) || source[at + 1] == '_')) {
                next = source[(at + 1)..].IndexOf('<');
                at = next < 0 ? -1 : at + 1 + next;
                continue;
            }
            int relativeEnd = source[at..].IndexOf('>');
            if (relativeEnd < 0)
                break;
            int end = at + relativeEnd;
            for (int i = at + 1; i + 1 < end; i++) {
                if (source[i] != '=' || source[i + 1] != '"')
                    continue;
                int relativeClose = source.Slice(i + 2, end - i - 2).IndexOf('"');
                if (relativeClose < 0)
                    break;
                int close = i + 2 + relativeClose;
                result ??= new bool[source.Length];
                result[i + 1] = result[close] = true;
                i = close;
            }
            next = source[(end + 1)..].IndexOf('<');
            at = next < 0 ? -1 : end + 1 + next;
        }
        return result;
    }

    private string DropSemicolons(ReadOnlySpan<char> text, int start) {
        if (!text[start..].Contains(';') ||
            !(text[start..].Contains("style", StringComparison.Ordinal) || text[start..].Contains("classDef", StringComparison.Ordinal)))
            return text.ToString();
        bool[]? dropped = null;
        for (int line = start; line < text.Length;) {
            int end = line;
            while (end < text.Length && text[end] is not ('\r' or '\n' or '\u2028' or '\u2029'))
                end++;
            Drop(text, line, end, "style", ref dropped);
            Drop(text, line, end, "classDef", ref dropped);
            line = end < text.Length && text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? end + 2 : end + 1;
        }
        if (dropped is null)
            return text.ToString();
        _changed = true;
        TextBufferWriter result = TextBufferWriter.Rent();
        int kept = 0;
        try {
            for (int i = 0; i < text.Length; i++) {
                if (dropped[i])
                    continue;
                result.Write(text[i]);
                _positions[kept++] = _positions[i];
            }
            _positions.RemoveRange(kept, _positions.Count - kept);
            return result.ToString();
        }
        finally {
            TextBufferWriter.Return(result);
        }
    }

    private static void Drop(ReadOnlySpan<char> text, int line, int end, ReadOnlySpan<char> word, ref bool[]? dropped) {
        int offset = text.Slice(line, end - line).IndexOf(word, StringComparison.Ordinal);
        if (offset < 0)
            return;
        bool colon = false;
        int hash = -1;
        for (int i = line + offset + word.Length; i < end; i++) {
            if (dropped is not null && dropped[i])
                continue;
            if (text[i] == ':')
                colon = true;
            else if (text[i] == '#' && colon) {
                hash = i;
                break;
            }
            else if (JavaScriptWhitespace.IsSpace(text[i]))
                colon = false;
        }
        if (hash < 0)
            return;
        for (int i = end - 1; i > hash; i--) {
            if (text[i] != ';' || dropped is not null && dropped[i])
                continue;
            (dropped ??= new bool[text.Length])[i] = true;
            return;
        }
    }

    internal static string RemoveDirectives(ReadOnlySpan<char> source) {
        TextBufferWriter result = TextBufferWriter.Rent();
        try {
            RemoveDirectives(source, result);
            return result.ToString();
        }
        finally {
            TextBufferWriter.Return(result);
        }
    }

    internal static void RemoveDirectives(ReadOnlySpan<char> source, TextBufferWriter result) {
        if (!source.Contains("%%{", StringComparison.Ordinal)) {
            result.Write(source);
            return;
        }
        int at = 0, search = 0;
        while (search < source.Length) {
            int first = source[search..].IndexOf("%%{", StringComparison.Ordinal);
            if (first < 0)
                break;
            first += search;
            if (!HasName(source, first)) {
                search = first + 3;
                continue;
            }
            int close = source[(first + 3)..].IndexOf("}%%", StringComparison.Ordinal);
            if (close < 0)
                break;
            result.Write(source[at..first]);
            at = first + 3 + close + 3;
            search = at;
        }
        result.Write(source[at..]);
    }

    internal static bool HasName(ReadOnlySpan<char> source, int start, bool lineOnly = false) {
        int at = start + 3;
        while (at < source.Length && JavaScriptWhitespace.IsJsonSpace(source[at]) &&
            (!lineOnly || source[at] is not ('\r' or '\n')))
            at++;
        return at < source.Length && (char.IsAsciiLetterOrDigit(source[at]) || source[at] == '_');
    }

    internal void Parse() {
        if (_directives.Count == 0 && !_changed && _positions.Count == _document.SourceText.Length) {
            EventModelingParser.ParseNormalized(_document);
            return;
        }
        foreach (AccessibleTitle title in _document.Descendants<AccessibleTitle>())
            title.Node.Data<PreambleData>().NormalizedValue = RemoveDirectives(EventModelingData.NormalizeTagQuotes(title.Text));
        foreach (AccessibleDescription description in _document.Descendants<AccessibleDescription>())
            description.Node.Data<PreambleData>().NormalizedValue = RemoveDirectives(EventModelingData.NormalizeTagQuotes(description.Text));

        using var normalized = new MermaidDocument();
        normalized.Reset(_text.AsSpan(), _text.AsMemory());
        normalized.BodyStart = _document.BodyStart;
        EventModelingParser.ParseNormalized(normalized, _document.SourceText, _positions);

        int diagram = -1;
        foreach (SyntaxNode child in normalized.Root.Children()) {
            int row = Copy(normalized, child, 0);
            if (child.Kind == SyntaxKind.EventModelingDiagram)
                diagram = row;
        }
        foreach (Diagnostic diagnostic in normalized.Diagnostics) {
            DiagnosticRelatedInformation[] related = diagnostic.Related.ToArray();
            for (int i = 0; i < related.Length; i++)
                related[i] = related[i] with { Span = Map(related[i].Span) };
            if (diagnostic.SpecificMessage is string message)
                _document.Report(diagnostic.Severity, Map(diagnostic.Span), diagnostic.Code, message.AsSpan(), related);
            else
                _document.Report(diagnostic.Severity, Map(diagnostic.Span), diagnostic.Code);
        }
        foreach (SourceSpan directive in _directives)
            AddDirective(directive, directive.Start < _document.BodyStart || diagram < 0 ? 0 : diagram);
        SortChildren(0);
        if (diagram >= 0)
            SortChildren(diagram);
    }

    private int Copy(MermaidDocument source, SyntaxNode node, int parent) {
        SyntaxRow row = source.Row(node.Index);
        int payload = row.Payload < 0 ? -1 : CopyPayload(source, row);
        SourceSpan span = Map(row.Span);
        if (row.Kind == SyntaxKind.EventModelingDiagram)
            span = SourceSpan.FromBounds(span.Start, _document.SourceText.Length);
        int added = _document.AddRow(row.Kind, span, parent, payload);
        _document.Row(added).Flags = row.Flags;
        foreach (SyntaxNode child in node.Children())
            Copy(source, child, added);
        return added;
    }

    private int CopyPayload(MermaidDocument source, SyntaxRow row) {
        switch (row.Kind) {
            case SyntaxKind.EventModelingFrame: {
                    EventModelingFrameData data = source.Table<EventModelingFrameData>().Items[row.Payload];
                    data.Id = Map(data.Id);
                    data.Name = Map(data.Name);
                    data.DataRef = Map(data.DataRef);
                    data.KindKeyword = Map(data.KindKeyword);
                    return _document.Table<EventModelingFrameData>().Items.Add(data);
                }
            case SyntaxKind.EventModelingSource:
            case SyntaxKind.EventModelingEntity:
            case SyntaxKind.EventModelingDataBlock:
            case SyntaxKind.EventModelingNote:
            case SyntaxKind.EventModelingScenario: {
                    EventModelingNameData data = source.Table<EventModelingNameData>().Items[row.Payload];
                    data.Name = Map(data.Name);
                    return _document.Table<EventModelingNameData>().Items.Add(data);
                }
            case SyntaxKind.EventModelingData: {
                    EventModelingDataData data = source.Table<EventModelingDataData>().Items[row.Payload];
                    data.PreprocessedText = source.SourceMemory.Slice(data.Text.Start, data.Text.Length);
                    data.Text = MapContent(data.Text);
                    data.Type = Map(data.Type);
                    return _document.Table<EventModelingDataData>().Items.Add(data);
                }
            case SyntaxKind.EventModelingStep: {
                    EventModelingStepData data = source.Table<EventModelingStepData>().Items[row.Payload];
                    data.Name = Map(data.Name);
                    data.KindKeyword = Map(data.KindKeyword);
                    return _document.Table<EventModelingStepData>().Items.Add(data);
                }
            case SyntaxKind.Title:
            case SyntaxKind.AccessibleTitle:
            case SyntaxKind.AccessibleDescription: {
                    PreambleData data = source.Table<PreambleData>().Items[row.Payload];
                    data.NormalizedValue = source.Text(data.Value).ToString();
                    data.Key = Map(data.Key);
                    data.Value = Map(data.Value);
                    data.Raw = Map(data.Raw);
                    return _document.Table<PreambleData>().Items.Add(data);
                }
            default:
                throw new InvalidOperationException($"Unexpected Eventmodeling syntax kind {row.Kind}.");
        }
    }

    private SourceSpan Map(SourceSpan span) {
        if (span == default)
            return default;
        int start = Right(span.Start);
        return span.IsEmpty ? new SourceSpan(start, 0) : SourceSpan.FromBounds(start, Left(span.End));
    }

    private SourceSpan MapContent(SourceSpan span) =>
        SourceSpan.FromBounds(Left(span.Start), Right(span.End));

    private int Right(int offset) => offset < _positions.Count ? _positions[offset] : _document.SourceText.Length;
    private int Left(int offset) => offset > 0 ? _positions[offset - 1] + 1 : 0;

    private void AddDirective(SourceSpan span, int parent) {
        ReadOnlySpan<char> source = _document.SourceText;
        int close = span.End - 3, key = span.Start + 3;
        while (key < close && JavaScriptWhitespace.IsJsonSpace(source[key]))
            key++;
        int end = key;
        while (end < close && (char.IsAsciiLetterOrDigit(source[end]) || source[end] == '_'))
            end++;
        if (end == key) {
            _document.Error(span, DiagnosticCode.InvalidDirective);
            return;
        }
        int arguments = end;
        while (arguments < close && JavaScriptWhitespace.IsJsonSpace(source[arguments]))
            arguments++;
        if (arguments < close && source[arguments] == ':')
            arguments++;
        SourceSpan value = EventModelingParser.Trim(source, arguments, close, json: true);
        int payload = _document.Table<PreambleData>().Items.Add(new PreambleData {
            Key = SourceSpan.FromBounds(key, end),
            Value = value,
            Raw = value,
        });
        _document.AddRow(SyntaxKind.Directive, span, parent, payload);
    }

    private void SortChildren(int parent) {
        var children = new List<int>();
        for (int child = _document.Row(parent).FirstChild; child >= 0; child = _document.Row(child).NextSibling)
            children.Add(child);
        children.Sort((a, b) => {
            int order = _document.Row(a).Span.Start.CompareTo(_document.Row(b).Span.Start);
            return order != 0 ? order : a.CompareTo(b);
        });
        if (children.Count == 0)
            return;
        _document.Row(parent).FirstChild = children[0];
        _document.Row(parent).LastChild = children[^1];
        for (int i = 0; i < children.Count; i++)
            _document.Row(children[i]).NextSibling = i + 1 < children.Count ? children[i + 1] : -1;
    }
}
