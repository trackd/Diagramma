using System.Buffers;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Mermaid.Parsing;

/// <summary>
/// Finds corrections: a guess for each kind of mistake, and then a second reading of the corrected text. Only a guess after which that
/// mistake is gone and no other error or warning has come is offered, so a wrong guess costs time and never a diagram.
/// </summary>
internal sealed class FixFinder : IDisposable {
    /// <summary>The most characters that are read again for one document: 80 tries of the longest text that <see cref="SecurityProfile.Strict"/> takes.</summary>
    private const int MaxRead = 4_000_000;
    private const int MaxDiagnostics = 50, MaxChoices = 3, MaxWord = 32;

    private static readonly SearchValues<char> s_arrow = SearchValues.Create("-=.<>→—–");
    private static readonly string[] s_headers = [
        "flowchart", "graph", "swimlane-beta", "sequenceDiagram", "classDiagram", "stateDiagram-v2", "erDiagram", "gantt", "pie", "xychart-beta", "quadrantChart",
        "radar-beta", "sankey-beta", "treemap-beta", "timeline", "journey", "kanban", "mindmap", "gitGraph", "requirementDiagram", "architecture-beta",
        "block-beta", "packet-beta", "C4Context", "C4Container", "C4Component", "C4Dynamic", "C4Deployment", "zenuml",
    ];
    private static readonly string[] s_directions = ["TB", "TD", "BT", "LR", "RL"];
    private static readonly string[] s_shapes = [
        "rect", "rounded", "stadium", "subroutine", "cylinder", "circle", "diamond", "hexagon", "trapezoid", "database", "document", "event", "decision", "process",
        "terminal", "cloud", "delay", "flag", "fork", "join", "junction", "card", "text", "triangle", "hourglass", "bolt", "doc", "cyl", "diam", "hex",
    ];

    private readonly MermaidDocument _document;
    private readonly string _source;
    private readonly Diagnostic[] _before;
    private readonly string _eol;
    private readonly List<DiagnosticFix> _found = [];
    private readonly MermaidParserContext _reader = new();
    private Diagnostic _mistake;
    private int _left = MaxRead;

    private FixFinder(MermaidDocument document) {
        (_document, _source, _before) = (document, document.Source, document.GetDiagnostics());
        int line = _source.IndexOf('\n', StringComparison.Ordinal);
        _eol = line > 0 && _source[line - 1] == '\r' ? "\r\n" : "\n";
    }

    public void Dispose() => _reader.Dispose();

    internal static DiagnosticFix[] Find(MermaidDocument document) {
        if (document.Diagnostics.IsEmpty)
            return [];
        using var finder = new FixFinder(document);
        for (int i = 0; i < finder._before.Length && i < MaxDiagnostics && finder._left > 0; i++) {
            finder._mistake = finder._before[i];
            if (finder._mistake.Severity != DiagnosticSeverity.Info)
                finder.Guess();
        }
        return [.. finder._found];
    }

    private void Guess() {
        int before = _found.Count;
        switch (_mistake.Code) {
            case DiagnosticCode.ExpectedHeader:
                Words(FirstWord(LineAt(_mistake.Span.Start)), s_headers);
                return;
            case DiagnosticCode.InvalidDirection:
                Words(WordAt(_mistake.Span), s_directions);
                break;
            case DiagnosticCode.UnknownShape:
                Words(ValueOf("shape:"), s_shapes);
                return;
            case DiagnosticCode.UnclosedSubgraph or DiagnosticCode.UnclosedBlock or DiagnosticCode.ZenUmlUnclosedBlock or DiagnosticCode.UnclosedEmbeddedDiagram or DiagnosticCode.UnclosedDescription:
                _ = Close("end") || Close("}");
                return;
            case DiagnosticCode.UnmatchedEnd:
                RemoveLine();
                break;
        }
        // The likeliest first, and no more once one is right.
        _ = _found.Count > before || Arrows() || Brackets() || Surplus() || Quotes() || Keyword();
    }

    // ---- The guesses ----

    /// <summary>Closes a block after the lines that are indented deeper than its first, or else at the end of the text.</summary>
    private bool Close(string closer) {
        SourceSpan opener = LineAt(_mistake.Span.Start);
        int indent = Indent(opener), end = opener.End;
        for (int at = Next(opener); at < _source.Length;) {
            SourceSpan line = LineAt(at);
            if (Indent(line) is var depth && depth < line.Length) {
                if (depth <= indent)
                    break;
                end = line.End;
            }
            at = Next(line);
        }
        string text = string.Concat(_eol, _source.AsSpan(opener.Start, indent), closer), title = $"Add '{closer}'";
        int last = _source.AsSpan().TrimEnd().Length;
        return end > opener.End && Try(title, At(new(end, 0), text)) || last != end && Try(title, At(new(last, 0), text));
    }

    private void RemoveLine() {
        SourceSpan line = LineAt(_mistake.Span.Start);
        ReadOnlySpan<char> text = _source.AsSpan(line.Start, line.Length).Trim();
        if (text is "end" or "}")
            _ = Try($"Remove this '{text}'", At(SourceSpan.FromBounds(line.Start, Next(line)), ""));
    }

    /// <summary>Writes every arrow of the line that its type does not know as the nearest one that it does.</summary>
    private bool Arrows() {
        string? usual = _document.Type switch {
            DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.State or DiagramType.Class or DiagramType.Block or DiagramType.Architecture => "-->",
            DiagramType.Sequence => "->>",
            _ => null,
        };
        if (usual is null)
            return false;
        SourceSpan line = LineAt(_mistake.Span.Start);
        ReadOnlySpan<char> text = _source.AsSpan(line.Start, line.Length);
        var changes = new List<DiagnosticFixChange>();
        for (int at = 0, depth = 0; at < text.Length; at++) {
            // What stands in a label is no arrow, and a message's text starts after its colon.
            if (text[at] is '"' && text[(at + 1)..].IndexOf('"') is >= 0 and var quoted) {
                at += quoted + 1;
                continue;
            }
            if (text[at] is ':' && _document.Type is not DiagramType.Flowchart and not DiagramType.Swimlane)
                break;
            depth += text[at] is '[' or '(' or '{' ? 1 : text[at] is ']' or ')' or '}' && depth > 0 ? -1 : 0;
            if (depth > 0 || !s_arrow.Contains(text[at]))
                continue;
            int length = text[at..].IndexOfAnyExcept(s_arrow) is >= 0 and var end ? end : text.Length - at;
            ReadOnlySpan<char> arrow = text.Slice(at, length);
            if (arrow.IndexOfAny('>', '→') >= 0 && !IsArrow(arrow, _document.Type))
                changes.Add(new(new(line.Start + at, length), Arrow(arrow, usual)));
            at += length - 1;
        }
        return changes.Count > 0 && Try(changes.Count == 1 ? $"Change to '{changes[0].Text}'" : "Correct the arrows", [.. changes]);
    }

    private string Arrow(ReadOnlySpan<char> written, string usual) => _document.Type switch {
        DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.Block when written.Contains('=') => "==>",
        DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.Block when written.Contains('.') => "-.->",
        DiagramType.Class when written.Contains('.') => "..>",
        DiagramType.Sequence when written.StartsWith("--") => "-->>",
        _ => usual,
    };

    private static bool IsArrow(ReadOnlySpan<char> arrow, DiagramType? type) => type switch {
        DiagramType.Sequence => arrow is "->" or "-->" or "->>" or "-->>" or "<<->>" or "<<-->>",
        DiagramType.State => arrow is "-->",
        _ => arrow is "-->" or "==>" or "-.->" or "..>",
    };

    /// <summary>Closes a quote or brackets that are open: before the next arrow, or else at the end of the line.</summary>
    private bool Brackets() {
        SourceSpan line = LineAt(_mistake.Span.Start);
        ReadOnlySpan<char> text = _source.AsSpan(line.Start, line.Length).TrimEnd("\r; \t");
        var open = new Stack<char>();
        int quote = -1, first = -1;
        for (int i = 0; i < text.Length; i++) {
            char c = text[i];
            if (c == '"')
                quote = quote < 0 ? i : -1;
            else if (quote >= 0)
                continue;
            else if (c is '[' or '(' or '{') {
                if (open.Count == 0)
                    first = i;
                open.Push(c switch { '[' => ']', '(' => ')', _ => '}' });
            }
            else if (open.Count > 0 && c == open.Peek())
                open.Pop();
        }
        if (quote >= 0) {
            // A["text] has its bracket: the quote goes before it.
            int close = quote + 1 + Math.Max(0, text[(quote + 1)..].IndexOfAny("])}"));
            return close > quote + 1 && Insert("\"", close) || Insert(string.Concat("\"", new string([.. open])), text.Length);
        }
        if (open.Count == 0)
            return false;
        string closers = new([.. open]);
        int arrow = first + Math.Max(0, text[first..].IndexOfAny("-=<>"));
        while (arrow > first && text[arrow - 1] is ' ' or '\t')
            arrow--;
        return arrow > first + 1 && Insert(closers, arrow) || Insert(closers, text.Length);

        bool Insert(string added, int at) => Try($"Add the missing {added}", At(new(line.Start + at, 0), added));
    }

    /// <summary>Takes a closing bracket out that nothing opened.</summary>
    private bool Surplus() {
        SourceSpan line = LineAt(_mistake.Span.Start);
        ReadOnlySpan<char> text = _source.AsSpan(line.Start, line.Length);
        var open = new Stack<char>();
        for (int i = 0; i < text.Length; i++) {
            char c = text[i];
            if (c == '"' && text[(i + 1)..].IndexOf('"') is >= 0 and var quoted)
                i += quoted + 1;
            else if (c is '[' or '(' or '{')
                open.Push(c switch { '[' => ']', '(' => ')', _ => '}' });
            else if (c is ']' or ')' or '}') {
                if (open.Count == 0 || open.Peek() != c)
                    return Try($"Remove this '{c}'", At(new(line.Start + i, 1), ""));
                open.Pop();
            }
        }
        return false;
    }

    /// <summary>Puts the text of a shape in quotes, when it has brackets or other signs that end it too early.</summary>
    private bool Quotes() {
        if (_document.Type is not (DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.Block))
            return false;
        SourceSpan line = LineAt(_mistake.Span.Start);
        ReadOnlySpan<char> text = _source.AsSpan(line.Start, line.Length);
        for (int at = 0; at < text.Length;) {
            int open = text[at..].IndexOfAny("[({");
            if (open < 0)
                return false;
            open += at;
            int stop = text[open..].IndexOf("--") is >= 0 and var next ? open + next : text.Length, start = open;
            int end = text[..stop].LastIndexOfAny("])}");
            if (end <= open)
                return false;
            // ((text)) and its like have their quotes innermost.
            for (int last = end; start < last && text[start] is '[' or '(' or '{' && text[last] == text[start] switch { '[' => ']', '(' => ')', _ => '}' }; start++, last--)
                end = last;
            if (start < end && !text[start..end].Contains('"')
                && Try("Put the text in quotes", At(new(line.Start + start, 0), "\""), At(new(line.Start + end, 0), "\"")))
                return true;
            at = stop + 1;
        }
        return false;
    }

    /// <summary>The first word of the line is nearly a keyword of the type.</summary>
    private bool Keyword() => Words(FirstWord(LineAt(_mistake.Span.Start)), _document.Type switch {
        DiagramType.Flowchart or DiagramType.Swimlane => ["subgraph", "end", "direction", "classDef", "class", "style", "linkStyle", "click"],
        DiagramType.Sequence => ["participant", "actor", "create", "destroy", "box", "loop", "alt", "else", "opt", "par", "and", "critical", "option", "break", "rect", "Note", "activate", "deactivate", "autonumber", "end", "title"],
        DiagramType.Class => ["class", "namespace", "direction", "note", "classDef", "style", "click", "link", "callback", "cssClass"],
        DiagramType.State => ["state", "direction", "note", "classDef", "class", "style", "end"],
        DiagramType.Gantt => ["title", "dateFormat", "axisFormat", "tickInterval", "excludes", "includes", "section", "todayMarker", "weekday", "weekend", "inclusiveEndDates", "topAxis"],
        DiagramType.Journey or DiagramType.Timeline => ["title", "section"],
        DiagramType.Git => ["commit", "branch", "merge", "checkout", "switch", "cherry-pick"],
        DiagramType.XyChart => ["title", "x-axis", "y-axis", "bar", "line"],
        DiagramType.Quadrant => ["title", "x-axis", "y-axis", "quadrant-1", "quadrant-2", "quadrant-3", "quadrant-4"],
        DiagramType.Radar => ["title", "axis", "curve", "max", "min", "ticks", "graticule", "showLegend"],
        DiagramType.Architecture => ["service", "group", "junction", "align"],
        DiagramType.Block => ["columns", "space", "block", "end", "classDef", "class", "style"],
        DiagramType.Pie => ["title", "showData"],
        _ => [],
    });

    /// <summary>Offers the known words that are nearest to the one that is written, when that is near.</summary>
    private bool Words(SourceSpan place, ReadOnlySpan<string> known) {
        if (place.Length is < 2 or > MaxWord)
            return false;
        ReadOnlySpan<char> written = _source.AsSpan(place.Start, place.Length);
        int least = written.Length <= 4 ? 1 : 2, choices = 0, before = _found.Count;
        foreach (string word in known)
            least = Math.Min(least, Distance(written, word));
        foreach (string word in known) {
            if (choices < MaxChoices && Distance(written, word) == least && !written.SequenceEqual(word)) {
                choices++;
                _ = Try($"Change to '{word}'", At(place, word));
            }
        }
        return _found.Count > before;
    }

    // ---- The proof ----

    private static DiagnosticFixChange At(SourceSpan place, string text) => new(place, text);

    private bool Try(string title, params DiagnosticFixChange[] changes) {
        _left -= _source.Length + 1;
        if (_left < 0)
            return false;
        string source = DiagnosticFix.Write(_source, changes);
        if (!IsBetter(_reader.Parse(source), changes))
            return false;
        _found.Add(new(_source, _mistake, title, changes));
        return true;
    }

    /// <summary>Whether the mistake is gone, and all that is still wrong was wrong before at the same place.</summary>
    private bool IsBetter(MermaidDocument read, DiagnosticFixChange[] changes) {
        foreach (Diagnostic after in read.Diagnostics) {
            if (after.Severity == DiagnosticSeverity.Info)
                continue;
            int start = Before(after.Span.Start, changes);
            if (after.Code == _mistake.Code && start == _mistake.Span.Start)
                return false;
            bool isOld = false;
            foreach (Diagnostic old in _before)
                isOld |= old.Code == after.Code && old.Span.Start == start;
            if (!isOld)
                return false;
        }
        return true;
    }

    /// <summary>Where a place of the corrected text was in the source.</summary>
    private static int Before(int at, DiagnosticFixChange[] changes) {
        int moved = 0;
        foreach (DiagnosticFixChange change in changes) {
            int start = change.Span.Start + moved;
            if (at < start)
                break;
            if (at < start + change.Text.Length)
                return change.Span.Start;
            moved += change.Text.Length - change.Span.Length;
        }
        return at - moved;
    }

    // ---- The text ----

    /// <summary>The line without its end.</summary>
    private SourceSpan LineAt(int at) {
        at = Math.Min(at, _source.Length);
        int start = _source.AsSpan(0, at).LastIndexOf('\n') + 1, length = _source.AsSpan(start).IndexOf('\n');
        int end = length < 0 ? _source.Length : start + length;
        return SourceSpan.FromBounds(start, end > start && _source[end - 1] == '\r' ? end - 1 : end);
    }

    private int Next(SourceSpan line) => _source.AsSpan(line.End).IndexOf('\n') is >= 0 and var end ? line.End + end + 1 : _source.Length;

    private int Indent(SourceSpan line) => _source.AsSpan(line.Start, line.Length).IndexOfAnyExcept(' ', '\t') is >= 0 and var indent ? indent : line.Length;

    /// <summary>The word after a key within the mistake, or the mistake's first word.</summary>
    private SourceSpan ValueOf(string key) {
        int at = _source.AsSpan(_mistake.Span.Start, _mistake.Span.Length).IndexOf(key), start = at < 0 ? _mistake.Span.Start : _mistake.Span.Start + at + key.Length;
        while (start < _mistake.Span.End && _source[start] is ' ' or '"')
            start++;
        return WordAt(new(start, 0));
    }

    private SourceSpan FirstWord(SourceSpan line) => WordAt(new(line.Start + Indent(line), 0));

    private SourceSpan WordAt(SourceSpan span) {
        int start = span.Start, end = start;
        while (end < _source.Length && (char.IsAsciiLetterOrDigit(_source[end]) || _source[end] is '-' or '_'))
            end++;
        return SourceSpan.FromBounds(start, end);
    }

    /// <summary>How many letters to change, add, leave out or swap with the next, up to 9; a different case counts as nothing.</summary>
    private static int Distance(ReadOnlySpan<char> written, ReadOnlySpan<char> word) {
        if (Math.Abs(written.Length - word.Length) > 2)
            return 9;
        Span<byte> rows = stackalloc byte[3 * (MaxWord + 3)];
        return Distance(written, word, rows);
    }

    private static int Distance(ReadOnlySpan<char> written, ReadOnlySpan<char> word, Span<byte> rows) {
        const int width = MaxWord + 3;
        Span<byte> older = rows[..width], last = rows.Slice(width, width), row = rows.Slice(2 * width, width);
        for (int j = 0; j <= word.Length; j++)
            last[j] = (byte)j;
        for (int i = 1; i <= written.Length; i++) {
            row[0] = (byte)i;
            for (int j = 1; j <= word.Length; j++) {
                int same = Same(written[i - 1], word[j - 1]) ? 0 : 1, least = Math.Min(Math.Min(last[j], row[j - 1]) + 1, last[j - 1] + same);
                if (i > 1 && j > 1 && Same(written[i - 1], word[j - 2]) && Same(written[i - 2], word[j - 1]))
                    least = Math.Min(least, older[j - 2] + 1);
                row[j] = (byte)least;
            }
            Span<byte> free = older;
            older = last;
            last = row;
            row = free;
        }
        return Math.Min((int)last[word.Length], 9);

        static bool Same(char a, char b) => char.ToLowerInvariant(a) == char.ToLowerInvariant(b);
    }
}
