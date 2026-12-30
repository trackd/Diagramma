using System.Buffers;
using System.Collections.Frozen;
using Diagramma.Layout;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Mermaid.Parsing;

/// <summary>
/// Finds corrections: a guess for each kind of mistake, and then a second reading of the corrected text. Only a guess after which that
/// mistake is gone and no other error or warning has come is offered, so a wrong guess costs time and never a diagram.
/// </summary>
internal sealed class FixFinder : IDisposable {
    /// <summary>The most characters that are read again for one document: 80 tries of the longest text that <see cref="SecurityProfile.Strict"/> takes.</summary>
    private const int MaxRead = 4_000_000;
    /// <summary>What a drawing costs, in readings of the same text.</summary>
    private const int DrawingCost = 10;
    private const int MaxDiagnostics = 50, MaxChoices = 3, MaxWord = 32;

    private static readonly SearchValues<char> s_arrow = SearchValues.Create("-=.<>→—–");
    private static readonly string[] s_directions = ["TB", "TD", "BT", "LR", "RL"];
    // Longer names first: `circle` before `circ`, which is the same shape.
    private static readonly Lazy<string[]> s_shapes = new(static () => {
        string[] names = [.. FlowchartSyntaxParser.ShapeNameList];
        Array.Sort(names, static (a, b) => a.Length != b.Length ? b.Length - a.Length : string.CompareOrdinal(a, b));
        return names;
    });

    /// <summary>The mistakes of one line, whose signs and first word are looked at. docs/internal/diagnostic-fixes.md says of every code why it is here or not.</summary>
    private static readonly FrozenSet<DiagnosticCode> s_ofALine = [
        DiagnosticCode.UnterminatedString, DiagnosticCode.UnbalancedBracket, DiagnosticCode.InvalidIdentifier, DiagnosticCode.UnexpectedToken, DiagnosticCode.InvalidEdge,
        DiagnosticCode.InvalidEdgeLabel, DiagnosticCode.UnterminatedShape, DiagnosticCode.InvalidShapeLabel, DiagnosticCode.InvalidMessage, DiagnosticCode.InvalidNote,
        DiagnosticCode.InvalidRegion, DiagnosticCode.InvalidAttribute, DiagnosticCode.InvalidTask, DiagnosticCode.InvalidField, DiagnosticCode.InvalidSlice,
        DiagnosticCode.InvalidPoint, DiagnosticCode.InvalidAxis, DiagnosticCode.InvalidLink, DiagnosticCode.InvalidItem, DiagnosticCode.InvalidCurve,
        DiagnosticCode.InvalidSeries, DiagnosticCode.InvalidJson, DiagnosticCode.UnsupportedYaml,
    ];

    private readonly string _source, _eol;
    private readonly DiagramType? _type;
    private readonly IDiagramParser? _parser;
    private readonly Diagnostic[] _mistakes;
    private readonly List<DiagnosticFix> _found = [];
    private readonly MermaidParserContext _reader = new();
    /// <summary>What a reading of the source itself says, and what a drawing of it says; the second is made when a mistake needs it.</summary>
    private readonly HashSet<(DiagnosticCode Code, int Start)> _read = [];
    private HashSet<(DiagnosticCode Code, int Start)>? _drawn;
    /// <summary>The statements of the source.</summary>
    private readonly (SyntaxKind Kind, int Start)[] _rows;
    private bool _draws;
    /// <summary>Whether an earlier mistake got no fix.</summary>
    private bool _isUnsure;
    /// <summary>The mistakes that a fix of an earlier one takes away too: they only followed from it, so a fix of their own would be a wrong guess.</summary>
    private readonly HashSet<(DiagnosticCode Code, int Start)> _solved = [];
    /// <summary>Where the last mistake is that a full list has room for: what is said after it was there before. The end of the text when all are listed.</summary>
    private readonly int _listed;
    private Diagnostic _mistake;
    private int _left = MaxRead;

    private FixFinder(MermaidDocument document) {
        (_source, _mistakes, _type, _parser) = (document.Source, document.GetDiagnostics(), document.Type, document.Parser);
        int line = _source.IndexOf('\n', StringComparison.Ordinal);
        _eol = line > 0 && _source[line - 1] == '\r' ? "\r\n" : "\n";
        MermaidDocument read = Read(_source, draw: false);
        Collect(read, _read);
        _listed = _source.Length;
        if (read.Diagnostics is [.., var before, { Code: DiagnosticCode.TooManyDiagnostics }])
            _listed = before.Span.Start;
        _rows = new (SyntaxKind, int)[read.Rows.Length];
        for (int i = 0; i < _rows.Length; i++)
            _rows[i] = (read.Rows[i].Kind, read.Rows[i].Span.Start);
    }

    public void Dispose() => _reader.Dispose();

    /// <summary>Whether a mistake with this code may get a fix.</summary>
    internal static bool Knows(DiagnosticCode code) => s_ofALine.Contains(code) || code is DiagnosticCode.ExpectedHeader or DiagnosticCode.InvalidDirection
        or DiagnosticCode.UnknownShape or DiagnosticCode.UnclosedSubgraph or DiagnosticCode.UnclosedBlock or DiagnosticCode.ZenUmlUnclosedBlock
        or DiagnosticCode.UnclosedEmbeddedDiagram or DiagnosticCode.ConfigUnknownKey or DiagnosticCode.ConfigRemovedKey or DiagnosticCode.LookRemoved
        or DiagnosticCode.LayoutUnknown or DiagnosticCode.CurveUnknown or DiagnosticCode.UnclosedFrontMatter or DiagnosticCode.ReservedIdentifier
        or DiagnosticCode.InvalidDirective or DiagnosticCode.UnmatchedEnd or DiagnosticCode.UnclosedDescription or DiagnosticCode.ControlCharacter
        or DiagnosticCode.InvalidValue;

    internal static DiagnosticFix[] Find(MermaidDocument document) {
        if (document.Diagnostics.IsEmpty)
            return [];
        using var finder = new FixFinder(document);
        for (int i = 0; i < finder._mistakes.Length && i < MaxDiagnostics && finder._left > 0; i++) {
            finder._mistake = finder._mistakes[i];
            if (finder._mistake.Severity != DiagnosticSeverity.Info && !finder._solved.Contains((finder._mistake.Code, finder._mistake.Span.Start)) && finder.CanProve()) {
                int found = finder._found.Count;
                finder.Guess();
                finder._isUnsure |= finder._found.Count == found;
            }
        }
        return [.. finder._found];
    }

    /// <summary>
    /// Whether a second reading says this mistake of the source itself: one that it doesn't say would look mended after any guess. Those of
    /// the drawing (an unknown layout) need a drawing.
    /// </summary>
    private bool CanProve() {
        (DiagnosticCode, int) mistake = (_mistake.Code, _mistake.Span.Start);
        _draws = !_read.Contains(mistake);
        if (!_draws)
            return true;
        if (_mistake.Code is not (DiagnosticCode.LayoutUnknown or DiagnosticCode.CurveUnknown))
            return false;
        if (_drawn is null)
            Collect(Read(_source, draw: true), _drawn = []);
        return _drawn.Contains(mistake);
    }

    private void Guess() {
        switch (_mistake.Code) {
            case DiagnosticCode.ExpectedHeader:
                Words(FirstWord(LineAt(_mistake.Span.Start)), Headers());
                return;
            case DiagnosticCode.InvalidDirection:
                Words(WordAt(_mistake.Span), s_directions);
                return;
            case DiagnosticCode.UnknownShape:
                Words(ValueOf("shape:"), s_shapes.Value);
                return;
            case DiagnosticCode.UnclosedSubgraph or DiagnosticCode.UnclosedBlock or DiagnosticCode.ZenUmlUnclosedBlock or DiagnosticCode.UnclosedEmbeddedDiagram:
                _ = Close("end") || Close("}");
                return;
            case DiagnosticCode.ConfigUnknownKey:
                Words(WordAt(_mistake.Span), Keys());
                return;
            case DiagnosticCode.ConfigRemovedKey or DiagnosticCode.LookRemoved:
                RemoveSetting();
                return;
            case DiagnosticCode.LayoutUnknown:
                Words(Unquoted(_mistake.Span), LayoutEngines.Names);
                return;
            case DiagnosticCode.CurveUnknown:
                Words(Unquoted(_mistake.Span), ThemeReader.CurveNames);
                return;
            case DiagnosticCode.UnclosedFrontMatter:
                CloseFrontMatter();
                return;
            case DiagnosticCode.ReservedIdentifier:
                Capital();
                return;
            case DiagnosticCode.InvalidDirective:
                Directive();
                return;
            case DiagnosticCode.UnmatchedEnd:
                RemoveLine();
                return;
            case DiagnosticCode.UnclosedDescription:
                CloseDescription();
                return;
            case DiagnosticCode.ControlCharacter:
                _ = Try("Remove the control character", At(_mistake.Span, ""));
                return;
            case DiagnosticCode.InvalidValue when _type == DiagramType.Requirement:
                Words(WordAt(_mistake.Span), ["low", "medium", "high", "analysis", "demonstration", "inspection", "test"]);
                return;
        }
        if (!s_ofALine.Contains(_mistake.Code))
            return;
        // The likeliest first, and no more once one is right.
        _ = Arrows() || Brackets() || Surplus() || Quotes() || Colon() || Comma() || Keyword();
    }

    // ---- The names ----

    private static string[] Headers() {
        var words = new List<string>();
        foreach (IDiagramParser parser in MermaidPipeline.Default.Parsers)
            words.AddRange(parser.Headers);
        return [.. words];
    }

    /// <summary>The keys that may stand where the unknown one does, whose path the message has: <c>flowchart.nodeSpacing</c>.</summary>
    private string[] Keys() {
        ReadOnlySpan<char> path = _mistake.SpecificMessage;
        int open = path.IndexOf('"'), close = path.LastIndexOf('"');
        if (open < 0 || close <= open)
            return [];
        path = path[(open + 1)..close];
        int branch = ConfigKeySchema.Root;
        while (path.IndexOf('.') is >= 0 and var dot) {
            ConfigKeySchema.Entry parent = ConfigKeySchema.Find(branch, path[..dot].ToString());
            if (parent.Kind != ConfigKeyKind.Branch)
                return [];
            branch = parent.Index;
            path = path[(dot + 1)..];
        }
        var keys = new List<string>();
        foreach (ConfigKeySchema.Entry entry in ConfigKeySchema.Branch(branch))
            if (entry.Kind != ConfigKeyKind.Removed)
                keys.Add(entry.Key);
        return [.. keys];
    }

    // ---- The guesses ----

    /// <summary>Ends the settings at the top before the line that starts a diagram, or makes a line of dashes the end that it was meant to be.</summary>
    private void CloseFrontMatter() {
        for (int at = Next(LineAt(0)), tries = 0; at < _source.Length && tries < MaxChoices;) {
            SourceSpan line = LineAt(at);
            ReadOnlySpan<char> text = _source.AsSpan(line.Start, line.Length).TrimEnd();
            if (text.Length >= 2 && text.IndexOfAnyExcept('-', '—', '–') < 0) {
                tries++;
                if (Try("Change to '---'", At(new(line.Start, text.Length), "---")))
                    return;
            }
            else if (Indent(line) == 0 && text.Length > 0 && StartsDiagram(text)) {
                tries++;
                if (Try("Add '---'", At(new(line.Start, 0), string.Concat("---", _eol))))
                    return;
            }
            at = Next(line);
        }

        static bool StartsDiagram(ReadOnlySpan<char> line) {
            foreach (IDiagramParser parser in MermaidPipeline.Default.Parsers)
                if (parser.CanParse(line))
                    return true;
            return false;
        }
    }

    /// <summary><c>End</c> for <c>end</c>, as Mermaid's own pages advise.</summary>
    private void Capital() {
        SourceSpan word = WordAt(_mistake.Span);
        if (word.Length > 1 && char.IsAsciiLetterLower(_source[word.Start])) {
            string text = string.Concat([char.ToUpperInvariant(_source[word.Start])], _source.AsSpan(word.Start + 1, word.Length - 1));
            _ = Try($"Change to '{text}'", At(word, text));
        }
    }

    /// <summary>The settings of <c>%%{init: …}%%</c>: a brace that is missing at the end, or a comma that nothing follows.</summary>
    private void Directive() {
        ReadOnlySpan<char> text = _source.AsSpan(_mistake.Span.Start);
        int end = text.IndexOf("}%%");
        if (end < 0 || Try("Add the missing }", At(new(_mistake.Span.Start + end, 0), "}")))
            return;
        for (int at = 0; at < end; at++) {
            if (text[at] == ',' && text[(at + 1)..].TrimStart() is ['}' or ']', ..]) {
                _ = Try("Remove this ','", At(new(_mistake.Span.Start + at, 1), ""));
                return;
            }
        }
    }

    /// <summary>The colon before a text or a number: <c>A-&gt;&gt;B Hello</c>, <c>"Cats" 10</c>.</summary>
    private bool Colon() {
        SourceSpan line = LineAt(_mistake.Span.Start);
        ReadOnlySpan<char> text = _source.AsSpan(line.Start, line.Length).TrimEnd();
        if (text.Contains(':'))
            return false;
        if (_type is DiagramType.Entity or DiagramType.Pie or DiagramType.Packet or DiagramType.Treemap or DiagramType.Requirement)
            return _mistake.Span.Start > line.Start && _mistake.Span.Start < line.End && Try("Add ':'", At(new(_mistake.Span.Start, 0), ": "));
        int name = _type is not DiagramType.Sequence ? 0
            : _mistake.Code is not DiagnosticCode.InvalidNote ? text.LastIndexOf('>') + 1
            : text.IndexOf(" over ") is > 0 and var over ? over + 6 : text.IndexOf(" of ") is > 0 and var of ? of + 4 : 0;
        if (name == 0)
            return false;
        while (name < text.Length && text[name] is ' ' or '+' or '-')
            name++;
        int blank = text[name..].IndexOf(' ');
        return blank > 0 && Try("Add ':'", At(new(line.Start + name + blank, 0), ":"));
    }

    /// <summary>A comma before the end of a list, which JSON doesn't have.</summary>
    private bool Comma() {
        int last = _source.AsSpan(0, Math.Min(_mistake.Span.Start, _source.Length)).TrimEnd().Length - 1;
        return _mistake.Code == DiagnosticCode.InvalidJson && last > 0 && _source[last] == ',' && Try("Remove this ','", At(new(last, 1), ""));
    }

    /// <summary>Takes a setting out that has no effect: a line of its own, with nothing under it.</summary>
    private void RemoveSetting() {
        SourceSpan line = LineAt(_mistake.Span.Start);
        int next = Next(line), indent = Indent(line);
        if (line.Start + indent == _mistake.Span.Start && _source.AsSpan(_mistake.Span.End, line.End - _mistake.Span.End).TrimStart() is [':', ..]
            && (next == _source.Length || Indent(LineAt(next)) <= indent))
            _ = Try("Remove this setting", At(SourceSpan.FromBounds(line.Start, next), ""));
    }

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
        return end > opener.End && Try(title, At(new(end, 0), text)) || (last != end || end == opener.End) && Try(title, At(new(last, 0), text));
    }

    /// <summary>Ends a description after its indented lines, or after one line: what follows is the diagram.</summary>
    private void CloseDescription() {
        SourceSpan opener = LineAt(_mistake.Span.Start), first = LineAt(Next(opener));
        if (first.Start > opener.End && !(Indent(first) > Indent(opener) && Close("}")))
            _ = Try("Add '}'", At(new(first.End, 0), string.Concat(_eol, "}")));
    }

    private void RemoveLine() {
        SourceSpan line = LineAt(_mistake.Span.Start);
        ReadOnlySpan<char> text = _source.AsSpan(line.Start, line.Length).Trim();
        // After a mistake that has no fix, the line it belongs to may be the one that is wrong.
        if (text is "end" or "}" && !_isUnsure)
            _ = Try($"Remove this '{text}'", At(SourceSpan.FromBounds(line.Start, Next(line)), ""));
    }

    /// <summary>Writes every arrow of the line that its type does not know as the nearest one that it does.</summary>
    private bool Arrows() {
        ReadOnlySpan<string> usual = _type switch {
            DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.State or DiagramType.Class or DiagramType.Block or DiagramType.Architecture
                or DiagramType.Usecase or DiagramType.Agentflow => ["-->"],
            DiagramType.Sequence => ["->>"],
            DiagramType.ZenUml or DiagramType.Wardley or DiagramType.Requirement => ["->"],
            // Which of them is meant only its author knows.
            DiagramType.Entity => ["||--o{", "||--||", "}o--o{"],
            _ => [],
        };
        if (_type == DiagramType.Entity && Cardinality())
            return true;
        foreach (string arrow in usual)
            Arrows(arrow);
        return usual.Length > 0 && _found.Count > 0 && _found[^1].Diagnostic == _mistake;
    }

    /// <summary>The line of <c>||-o{</c>, which has two signs.</summary>
    private bool Cardinality() {
        SourceSpan line = LineAt(_mistake.Span.Start);
        ReadOnlySpan<char> text = _source.AsSpan(line.Start, line.Length);
        for (int at = 1; at < text.Length; at++) {
            if (text[at] is not ('-' or '=') || text[at - 1] is not ('|' or '{' or 'o'))
                continue;
            int length = text[at..].IndexOfAnyExcept('-', '=');
            return length > 0 && text[at + length] is '|' or '}' or 'o' && !(length == 2 && text[at] == '-') && Try("Change to '--'", At(new(line.Start + at, length), "--"));
        }
        return false;
    }

    private void Arrows(string usual) {
        SourceSpan line = LineAt(_mistake.Span.Start);
        ReadOnlySpan<char> text = _source.AsSpan(line.Start, line.Length);
        var changes = new List<DiagnosticFixChange>();
        for (int at = 0, depth = 0; at < text.Length; at++) {
            // What stands in a label is no arrow, and a message's text starts after its colon.
            if (text[at] is '"' && text[(at + 1)..].IndexOf('"') is >= 0 and var quoted) {
                at += quoted + 1;
                continue;
            }
            if (text[at] is ':' && _type is not (DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.Architecture))
                break;
            depth += text[at] is '[' or '(' or '{' ? 1 : text[at] is ']' or ')' or '}' && depth > 0 ? -1 : 0;
            if (depth > 0 || !s_arrow.Contains(text[at]))
                continue;
            int length = text[at..].IndexOfAnyExcept(s_arrow) is >= 0 and var end ? end : text.Length - at;
            // A->>-B: the minus after a message's arrow ends the bar of A.
            if (_type == DiagramType.Sequence && length > 2 && text[at + length - 1] == '-' && text[at + length - 2] == '>')
                length--;
            ReadOnlySpan<char> arrow = text.Slice(at, length);
            if ((arrow.IndexOfAny('>', '→') >= 0 || _type == DiagramType.Requirement && arrow is "--") && !IsArrow(arrow, _type))
                changes.Add(new(new(line.Start + at, length), Arrow(arrow, usual)));
            at += length - 1;
        }
        if (changes.Count > 0)
            _ = Try(changes.Count > 1 ? "Correct the arrows" : usual switch {
                "||--o{" => "Change to '||--o{', one to many",
                "||--||" => "Change to '||--||', one to one",
                "}o--o{" => "Change to '}o--o{', many to many",
                _ => $"Change to '{changes[0].Text}'",
            }, [.. changes]);
    }

    private string Arrow(ReadOnlySpan<char> written, string usual) => _type switch {
        DiagramType.Requirement when written is "--" => "-",
        DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.Block when written.Contains('=') => "==>",
        DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.Block when written.Contains('.') => "-.->",
        DiagramType.Class when written.Contains('.') => "..>",
        DiagramType.Sequence when written.StartsWith("--") => "-->>",
        _ => usual,
    };

    private static bool IsArrow(ReadOnlySpan<char> arrow, DiagramType? type) => type switch {
        DiagramType.Sequence => arrow is "->" or "-->" or "->>" or "-->>" or "<<->>" or "<<-->>",
        DiagramType.State => arrow is "-->",
        DiagramType.Requirement or DiagramType.Wardley or DiagramType.ZenUml => arrow is "->",
        DiagramType.Entity => false,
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
                    return !(_isUnsure && text.Trim().Length == 1) && Try($"Remove this '{c}'", At(new(line.Start + i, 1), ""));
                open.Pop();
            }
        }
        return false;
    }

    /// <summary>Puts the text of a shape in quotes, when it has brackets or other signs that end it too early.</summary>
    private bool Quotes() {
        if (_type is DiagramType.Pie) {
            SourceSpan slice = LineAt(_mistake.Span.Start);
            int from = slice.Start + Indent(slice), colon = _source.AsSpan(from, slice.End - from).LastIndexOf(':');
            ReadOnlySpan<char> name = colon < 0 ? default : _source.AsSpan(from, colon).TrimEnd();
            return name.Length > 0 && !name.Contains('"') && Try("Put the text in quotes", At(new(from, 0), "\""), At(new(from + name.Length, 0), "\""));
        }
        if (_type is not (DiagramType.Flowchart or DiagramType.Swimlane or DiagramType.Block))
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
            if (start < end && !(text[start] == '"' && text[end - 1] == '"') && Try("Put the text in quotes", Quoted(line.Start + start, line.Start + end)))
                return true;
            at = stop + 1;
        }
        return false;
    }

    /// <summary>Quotes around a text, and <c>#quot;</c> for those in it.</summary>
    private DiagnosticFixChange[] Quoted(int start, int end) {
        var changes = new List<DiagnosticFixChange> { At(new(start, 0), "\"") };
        for (int i = start; i < end; i++)
            if (_source[i] == '"')
                changes.Add(At(new(i, 1), "#quot;"));
        changes.Add(At(new(end, 0), "\""));
        return [.. changes];
    }

    /// <summary>The first word of the line is nearly a keyword of the type.</summary>
    private bool Keyword() => _parser is not null && Words(FirstWord(LineAt(_mistake.Span.Start)), [.. _parser.Keywords, "accTitle", "accDescr"]);

    /// <summary>Offers the known words that are nearest to the one that is written, when that is near.</summary>
    private bool Words(SourceSpan place, ReadOnlySpan<string> known) {
        if (place.Length is < 2 or > MaxWord)
            return false;
        ReadOnlySpan<char> written = _source.AsSpan(place.Start, place.Length);
        int least = written.Length <= 4 ? 1 : 2, choices = 0, before = _found.Count;
        foreach (string word in known) {
            // Another word than a known one would be another statement.
            if (written.SequenceEqual(word))
                return false;
            least = Math.Min(least, Distance(written, word));
        }
        FlowchartNodeShape? shape = null;
        foreach (string word in known) {
            if (choices == MaxChoices)
                break;
            if (Distance(written, word) != least)
                continue;
            if (_mistake.Code == DiagnosticCode.UnknownShape) {
                // Two names of one shape are no choice.
                if (shape is not null && shape == FlowchartSyntaxParser.Shape(word))
                    continue;
                shape = FlowchartSyntaxParser.Shape(word);
            }
            choices++;
            _ = Try($"Change to '{word}'", At(place, word));
        }
        // `sequence` for `sequenceDiagram`: the start of one word.
        for (int i = 0; i < known.Length && _found.Count == before && choices < MaxChoices && written.Length >= 4; i++) {
            if (known[i].Length > written.Length + 2 && known[i].StartsWith(written, StringComparison.OrdinalIgnoreCase)) {
                choices++;
                _ = Try($"Change to '{known[i]}'", At(place, known[i]));
            }
        }
        return _found.Count > before;
    }

    // ---- The proof ----

    private static DiagnosticFixChange At(SourceSpan place, string text) => new(place, text);

    /// <summary>Reads a text, and draws it when asked and when it has no error, for what only the drawing says.</summary>
    private MermaidDocument Read(string source, bool draw) {
        _left -= (source.Length + 1) * (draw ? DrawingCost : 1);
        MermaidDocument document = _reader.Parse(source);
        if (draw && SceneParser.Arrange(document, (LayoutSettings)PixelLayoutOptions.Default with { DrawnOnce = true }) is { } scene)
            new PixelScene.Once(scene).Dispose();
        return document;
    }

    private static void Collect(MermaidDocument document, HashSet<(DiagnosticCode, int)> into) {
        foreach (Diagnostic diagnostic in document.Diagnostics)
            if (diagnostic.Severity != DiagnosticSeverity.Info)
                into.Add((diagnostic.Code, diagnostic.Span.Start));
    }

    private bool Try(string title, params DiagnosticFixChange[] changes) {
        if (_left < _source.Length * (_draws ? DrawingCost : 1))
            return false;
        MermaidDocument read = Read(DiagnosticFix.Write(_source, changes), _draws);
        if (!IsBetter(read, changes) || !KeepsTheRest(read, changes))
            return false;
        Solve(read, changes);
        _found.Add(new(_source, _mistake, title, changes));
        return true;
    }

    /// <summary>Whether the mistake is gone, and all that is still wrong was wrong before at the same place.</summary>
    private bool IsBetter(MermaidDocument read, DiagnosticFixChange[] changes) {
        HashSet<(DiagnosticCode, int)> before = _draws ? _drawn! : _read;
        foreach (Diagnostic after in read.Diagnostics) {
            if (after.Severity == DiagnosticSeverity.Info)
                continue;
            int start = Before(after.Span.Start, changes);
            if (after.Code == _mistake.Code && start == _mistake.Span.Start || start <= _listed && !before.Contains((after.Code, start)))
                return false;
        }
        return true;
    }

    private void Solve(MermaidDocument read, DiagnosticFixChange[] changes) {
        if (_draws)
            return;
        var left = new HashSet<(DiagnosticCode, int)>();
        foreach (Diagnostic after in read.Diagnostics)
            left.Add((after.Code, Before(after.Span.Start, changes)));
        foreach ((DiagnosticCode Code, int Start) mistake in _read)
            if (!left.Contains(mistake))
                _solved.Add(mistake);
    }

    /// <summary>
    /// Whether every other line is still read as what it was: a new quote may not swallow it. Of its several rows one is enough: a participant
    /// that a message made is gone once a line of its own names it.
    /// </summary>
    private bool KeepsTheRest(MermaidDocument read, DiagnosticFixChange[] changes) {
        // The front matter ends elsewhere once it is closed, and what it swallowed is a diagram again.
        if (_mistake.Code == DiagnosticCode.UnclosedFrontMatter)
            return true;
        int from = LineAt(Math.Min(_mistake.Span.Start, changes[0].Span.Start)).Start, to = LineAt(Math.Max(_mistake.Span.Start, changes[^1].Span.End)).End;
        var now = new HashSet<(SyntaxKind, int)>(read.Rows.Length);
        foreach (ref readonly SyntaxRow row in read.Rows)
            now.Add((row.Kind, Before(row.Span.Start, changes)));
        var kept = new HashSet<int>(_rows.Length);
        foreach ((SyntaxKind Kind, int Start) row in _rows)
            if (now.Contains(row))
                kept.Add(LineAt(row.Start).Start);
        foreach ((_, int start) in _rows)
            if ((start < from || start > to) && !kept.Contains(LineAt(start).Start))
                return false;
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

    /// <summary>A value without its quotes.</summary>
    private SourceSpan Unquoted(SourceSpan span) =>
        span.Length > 2 && _source[span.Start] is '"' or '\'' && _source[span.End - 1] == _source[span.Start] ? new(span.Start + 1, span.Length - 2) : span;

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
