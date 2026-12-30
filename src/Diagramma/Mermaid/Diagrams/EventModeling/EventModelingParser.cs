using System.Buffers;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Mermaid.Diagrams.EventModeling;

internal sealed partial class EventModelingParser : IDiagramParser, IConfiguredDiagram, ISceneLowering, IPixelLowering {
    public static EventModelingParser Instance { get; } = new();
    private EventModelingParser() { }

    private static readonly DiagramProfile ConfigurationProfile = new() {
        Family = DiagramFamily.EventModeling,
        ThemeSection = "eventmodeling",
    };

    DiagramProfile IConfiguredDiagram.Profile(MermaidDocument document) => ConfigurationProfile;

    /// <inheritdoc/>
    public DiagramType Type => DiagramType.EventModeling;

    string[] IDiagramParser.Headers => ["eventmodeling"];
    string[] IDiagramParser.Keywords => ["timeframe", "resetframe", "data", "entity", "note", "gwt", "style", "classDef"];

    public bool CanParse(ReadOnlySpan<char> header) {
        ReadOnlySpan<char> expected = "eventmodeling";
        int at = 0;
        foreach (char character in expected) {
            while (header[at..].StartsWith("%%{", StringComparison.Ordinal) && EventModelingPreprocessor.HasName(header, at)) {
                int close = header[(at + 3)..].IndexOf("}%%", StringComparison.Ordinal);
                if (close < 0)
                    return false;
                at += close + 6;
            }
            if (at >= header.Length || header[at++] != character)
                return false;
        }
        return true;
    }

    void IDiagramParser.Parse(MermaidDocument document) {
        ReadOnlySpan<char> source = document.SourceText[document.BodyStart..];
        if (document.SourceText.Contains("%%{", StringComparison.Ordinal) ||
            (source.Contains('<') && source.Contains("=\"", StringComparison.Ordinal)) ||
            (source.Contains(';') && (source.Contains("style", StringComparison.Ordinal) || source.Contains("classDef", StringComparison.Ordinal))))
            new EventModelingPreprocessor(document).Parse();
        else
            ParseNormalized(document);
        NormalizeMetadata(document);
    }

    internal static void ParseNormalized(MermaidDocument document) => new Reader(document, document.SourceText, null).Parse();

    internal static void ParseNormalized(MermaidDocument document, ReadOnlySpan<char> original, IReadOnlyList<int> positions) =>
        new Reader(document, original, positions).Parse();

    internal static SourceSpan Trim(ReadOnlySpan<char> source, int start, int end, bool json = false) {
        while (start < end && (json ? JavaScriptWhitespace.IsJsonSpace(source[start]) : JavaScriptWhitespace.IsSpace(source[start])))
            start++;
        while (end > start && (json ? JavaScriptWhitespace.IsJsonSpace(source[end - 1]) : JavaScriptWhitespace.IsSpace(source[end - 1])))
            end--;
        return SourceSpan.FromBounds(start, end);
    }

    private static void NormalizeMetadata(MermaidDocument document) {
        foreach (AccessibleTitle title in document.Descendants<AccessibleTitle>()) {
            ref PreambleData data = ref title.Node.Data<PreambleData>();
            ReadOnlySpan<char> text = data.NormalizedValue is { } value ? value.AsSpan() : title.Text;
            data.NormalizedValue = Metadata(text, multiline: false, data.NormalizedValue is null);
        }
        foreach (AccessibleDescription description in document.Descendants<AccessibleDescription>()) {
            ref PreambleData data = ref description.Node.Data<PreambleData>();
            ReadOnlySpan<char> text = data.NormalizedValue is { } value ? value.AsSpan() : description.Text;
            data.NormalizedValue = Metadata(text, description.IsMultiline, data.NormalizedValue is null);
        }
        foreach (Title title in document.Descendants<Title>()) {
            if (title.Node.Kind != SyntaxKind.Title)
                continue;
            ref PreambleData data = ref title.Node.Data<PreambleData>();
            ReadOnlySpan<char> text = data.NormalizedValue is { } value ? value.AsSpan() : title.Text;
            data.NormalizedValue = Metadata(text, multiline: false, data.NormalizedValue is null);
        }
    }

    private static string Metadata(ReadOnlySpan<char> text, bool multiline, bool normalizeTagQuotes) {
        ReadOnlySpan<char> normalized = normalizeTagQuotes ? EventModelingData.NormalizeTagQuotes(text).AsSpan() : text;
        string value = EventModelingData.DecodeEntities(normalized);
        if (!multiline)
            return OneLine(value.AsSpan());
        value = value.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var starts = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length;) {
            while (i < value.Length && JavaScriptWhitespace.IsSpace(value[i]))
                i++;
            int begin = i;
            while (i < value.Length && !IsLineEnd(value[i]))
                i++;
            if (i < value.Length)
                i++;
            starts.Append(value.AsSpan(begin, i - begin));
        }
        string lineStarts = starts.ToString();
        var ends = new StringBuilder(lineStarts.Length);
        for (int i = 0; i < lineStarts.Length;) {
            int begin = i;
            while (i < lineStarts.Length && !JavaScriptWhitespace.IsSpace(lineStarts[i]))
                i++;
            ends.Append(lineStarts.AsSpan(begin, i - begin));
            begin = i;
            while (i < lineStarts.Length && JavaScriptWhitespace.IsSpace(lineStarts[i]))
                i++;
            if (i == lineStarts.Length)
                break;
            for (int j = i - 1; j > begin; j--) {
                if (!IsLineEnd(lineStarts[j]))
                    continue;
                begin = j;
                break;
            }
            ends.Append(lineStarts.AsSpan(begin, i - begin));
        }
        var result = new StringBuilder(ends.Length);
        for (int i = 0; i < ends.Length;) {
            char current = ends[i++];
            if (current is ' ' or '\t') {
                int begin = i;
                while (i < ends.Length && ends[i] is ' ' or '\t')
                    i++;
                result.Append(i > begin ? ' ' : current);
            }
            else if (current is '\n' or '\r') {
                while (i < ends.Length && ends[i] is '\n' or '\r')
                    i++;
                result.Append('\n');
            }
            else
                result.Append(current);
        }
        return result.ToString();
    }

    private static bool IsLineEnd(char c) => c is '\r' or '\n' or '\u2028' or '\u2029';

    private static string OneLine(ReadOnlySpan<char> text) {
        text = JavaScriptWhitespace.TrimEnd(JavaScriptWhitespace.TrimStart(text));
        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length;) {
            if (text[i] is not (' ' or '\t')) {
                result.Append(text[i++]);
                continue;
            }
            int begin = i++;
            while (i < text.Length && text[i] is ' ' or '\t')
                i++;
            result.Append(i - begin > 1 ? ' ' : text[begin]);
        }
        return result.ToString();
    }

    bool ISceneLowering.Lower(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene) => EventModelingCells.Lower(document, out scene);

    bool IPixelLowering.Lower(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size) =>
        EventModelingLowering.Lower(document, options, caption, out scene, out size);

    internal static bool TryYaml(ReadOnlySpan<char> source, int start, ref int searchFrom, ref int searchResult, out int end) {
        end = start;
        if (!source[start..].StartsWith("---", StringComparison.Ordinal))
            return false;
        int position = start + 3;
        while (position < source.Length && source[position] is ' ' or '\t')
            position++;
        if (position == source.Length || source[position] is not ('\r' or '\n'))
            return false;
        int body = position + 1;
        if (source[position] == '\r' && body < source.Length && source[body] == '\n')
            body++;
        int from = body + 1;
        if (searchFrom < 0 || from < searchFrom || (searchResult >= 0 && from > searchResult)) {
            searchFrom = from;
            searchResult = -1;
            for (int i = from; i < source.Length; i++) {
                if (source[i - 1] is ('\r' or '\n') && ClosesYaml(source, i)) {
                    searchResult = i;
                    break;
                }
            }
        }
        int close = searchResult >= 0 ? searchResult : ClosesYaml(source, body) ? body : -1;
        if (close < 0)
            return false;
        end = close + 3;
        return true;
    }

    private static bool ClosesYaml(ReadOnlySpan<char> source, int position) =>
        source[position..].StartsWith("---", StringComparison.Ordinal) &&
        (position + 3 == source.Length || JavaScriptWhitespace.IsSpace(source[position + 3]));

    private static bool TryDataBlock(ReadOnlySpan<char> source, int open, ref int searchFrom, ref int searchResult, out int end) {
        end = open;
        int position = open + 1;
        while (position < source.Length && source[position] is ' ' or '\t')
            position++;
        if (position == source.Length || source[position] is not ('\r' or '\n'))
            return false;
        int body = position + 1;
        if (source[position] == '\r' && body < source.Length && source[body] == '\n')
            body++;
        int from = body + 1;
        if (searchFrom < 0 || from < searchFrom || (searchResult >= 0 && from > searchResult)) {
            searchFrom = from;
            searchResult = -1;
            for (int i = from; i < source.Length; i++) {
                if (source[i - 1] is ('\r' or '\n') && ClosesDataBlock(source, i)) {
                    searchResult = i;
                    break;
                }
            }
        }
        int close = searchResult >= 0 ? searchResult : ClosesDataBlock(source, body) ? body : -1;
        if (close < 0)
            return false;
        end = close + 1;
        return true;
    }

    private static bool ClosesDataBlock(ReadOnlySpan<char> source, int position) =>
        position < source.Length && source[position] == '}' &&
        (position + 1 == source.Length || JavaScriptWhitespace.IsSpace(source[position + 1]));

    internal static bool IsPlainName(ReadOnlySpan<char> source) {
        int plain = 0;
        while (plain < source.Length && !JavaScriptWhitespace.IsSpace(source[plain]) && source[plain] is not ('/' or '%' or '-'))
            plain++;
        return plain == source.Length;
    }

    internal static string NormalizeName(ReadOnlySpan<char> source) {
        if (IsPlainName(source))
            return source.ToString();

        char[]? rented = null;
        Span<char> name = source.Length <= 256 ? stackalloc char[source.Length] : (rented = ArrayPool<char>.Shared.Rent(source.Length));
        try {
            int written = 0, yamlSearchFrom = -1, yamlSearchResult = -1;
            for (int i = 0; i < source.Length; i++) {
                char c = source[i];
                if (JavaScriptWhitespace.IsSpace(c))
                    continue;
                if (TryYaml(source, i, ref yamlSearchFrom, ref yamlSearchResult, out int yamlEnd)) {
                    i = yamlEnd - 1;
                    continue;
                }
                if (source[i..].StartsWith("%%{", StringComparison.Ordinal) && EventModelingPreprocessor.HasName(source, i)) {
                    int close = source[(i + 3)..].IndexOf("}%%", StringComparison.Ordinal);
                    if (close >= 0) {
                        i += close + 5;
                        continue;
                    }
                }
                if (i + 1 < source.Length && ((c == '/' && source[i + 1] == '/') || (c == '%' && source[i + 1] == '%'))) {
                    while (i < source.Length && source[i] is not ('\r' or '\n'))
                        i++;
                    continue;
                }
                if (c == '/' && i + 1 < source.Length && source[i + 1] == '*') {
                    i += 2;
                    while (i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/'))
                        i++;
                    i++;
                    continue;
                }
                name[written++] = c;
            }
            return name[..written].ToString();
        }
        finally {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented, clearArray: true);
        }
    }

    private struct WarningCases(DiagnosticCode code) {
        private List<DiagnosticRelatedInformation>? _cases;

        internal void Add(SourceSpan span, string message) => (_cases ??= []).Add(new DiagnosticRelatedInformation(span, message));

        internal void Report(MermaidDocument document, bool sort = false) {
            if (_cases is null)
                return;
            if (sort)
                _cases.Sort(static (a, b) => a.Span.Start.CompareTo(b.Span.Start));
            DiagnosticRelatedInformation first = _cases[0];
            DiagnosticRelatedInformation[] related = new DiagnosticRelatedInformation[_cases.Count - 1];
            _cases.CopyTo(1, related, 0, related.Length);
            document.Report(DiagnosticSeverity.Warning, first.Span, code, first.Message.AsSpan(), related);
        }
    }
}
