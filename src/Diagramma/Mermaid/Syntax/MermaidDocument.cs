using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Diagramma.Mermaid;

/// <summary>
/// A Mermaid text that has been read: its type, its errors and warnings, and its parts. <see cref="Parse(string)"/> makes it, and
/// <see cref="MermaidDiagram"/> draws it without reading the text again. A program that reads many texts can let a
/// <see cref="MermaidParserContext"/> use one document for all of them.
/// </summary>
/// <example><code>
/// using MermaidDocument document = MermaidDocument.Parse("gantt\nWrite :2026-01-05, 5d");
/// Console.WriteLine($"{document.Type}, {(document.HasErrors ? "with errors" : "without errors")}");
/// </code></example>
public sealed partial class MermaidDocument : IDisposable {
    private PooledBuffer<SyntaxRow> _rows;
    /// <summary>The sibling before each row, filled once a row far into its parent's children is unlinked. Read it through <see cref="Previous"/>.</summary>
    private PooledBuffer<int> _previous;
    private PooledBuffer<int> _lineStarts;
    private bool _hasLineStarts;
    private PooledBuffer<SourceSpan> _idKeys;
    private PooledBuffer<int> _idRows;
    private SpanIdTable _ids;
    private ReadOnlyMemory<char> _source;
    private string? _sourceText;
    private bool _hasSourceView;
    private char[] _ownView = []; // reused by each parse that cuts text, until a scene keeps its memory
    private SideTable?[] _tables = [];
    private SourceSpan _separators;
    /// <summary>The row of the recorded directive a lexer last read again, or 0.</summary>
    internal int DirectiveRow;
    /// <summary>The directive closes in <see cref="SourceText"/>.</summary>
    internal Parsing.Tokens.DirectiveCloses ViewCloses;
    /// <summary>The directive closes in <see cref="AuthoredText"/>.</summary>
    internal Parsing.Tokens.DirectiveCloses AuthoredCloses;
    /// <summary>In a comparison, what is said behind the members of classes and entities, by where each starts; null in any other drawing.</summary>
    internal Dictionary<int, Comparison.MemberNote>? MemberNotes;
    private int _version;
    private bool _disposed;

    internal MermaidDocument() => Reset(ReadOnlySpan<char>.Empty);

    /// <summary>Whether a <see cref="MermaidParserContext"/> reads its next text into this document, and so gives the memory back itself.</summary>
    internal bool IsShared { get; init; }

    /// <summary>Reads a Mermaid text, for its messages, its parts or several drawings of it. A text with mistakes gives a document too, whose <see cref="Diagnostics"/> name them.</summary>
    /// <param name="source">The Mermaid text.</param>
    /// <returns>A document of the caller's own.</returns>
    /// <example><code>
    /// using MermaidDocument document = MermaidDocument.Parse("flowchart LR\nA[Start --&gt; B");
    /// foreach (Diagnostic found in document.Diagnostics) {
    ///     var (line, column) = document.GetLineColumn(found.Span.Start);
    ///     Console.WriteLine($"{found.Severity} at {line}:{column}: {found.Message}");
    /// }
    ///
    /// bool isDrawn = MermaidDiagram.TryArrange(document, out PixelScene? scene);
    /// Console.WriteLine(isDrawn ? "Drawn" : "Not drawn");
    /// </code></example>
    public static MermaidDocument Parse(string source) => new MermaidParserContext(MermaidPipeline.Default, isShared: false).ParseReused(source);

    /// <summary>Reads a Mermaid text that may change after the call: the document has a copy of its own.</summary>
    /// <param name="source">The Mermaid text.</param>
    /// <returns>A document of the caller's own.</returns>
    public static MermaidDocument Parse(ReadOnlySpan<char> source) => new MermaidParserContext(MermaidPipeline.Default, isShared: false).ParseReused(source);

    /// <summary>The Mermaid text that was read.</summary>
    public string Source => Alive()._sourceText ??= _source.ToString();

    /// <summary>The source view used by parsers and source-span lookups: the source, with a header in other large and small letters corrected, any <c>;</c> that Mermaid drops from a style line written as a space, and the directives inside the header word cut from it (blanks stand before the word). The view of a flowchart, a wardley map, a railroad diagram or a cynefin has every directive and comment line cut.</summary>
    internal ReadOnlySpan<char> SourceText => _source.Span;

    /// <summary>The source as authored where <see cref="SourceText"/> is Mermaid's view of it, else <see cref="SourceText"/>.</summary>
    internal ReadOnlySpan<char> AuthoredText => _hasSourceView ? _sourceText.AsSpan() : _source.Span;
    /// <summary><see cref="SourceText"/> as memory that stays valid after the next parse.</summary>
    internal ReadOnlyMemory<char> SourceMemory {
        get {
            _ownView = [];
            return _source;
        }
    }

    /// <summary>Where the written header word ends when directives were cut from it (see <see cref="Parsing.Tokens.HeaderSplice"/>), else 0.</summary>
    internal int HeaderWordEnd { get; private set; }

    /// <summary>The source view as an array of this document's own, for a parser that cuts more from it; <see cref="Source"/> stays as authored.</summary>
    internal Span<char> OwnView() {
        int length = _source.Length;
        if (_ownView.Length < length)
            _ownView = new char[Math.Max(length, 2 * _ownView.Length)];
        _source.Span.CopyTo(_ownView);
        if (!_hasSourceView)
            _sourceText ??= _source.ToString();
        _source = _ownView.AsMemory(0, length);
        _hasSourceView = true;
        ViewCloses = default;
        return _ownView.AsSpan(0, length);
    }

    /// <summary>
    /// The end of the blanks and line or paragraph separators at <paramref name="at"/> in <see cref="SourceText"/>. The last run is
    /// kept, for a lexer that asks again at each character of it.
    /// </summary>
    internal int SeparatorsEnd(int at) {
        if (at < _separators.Start || at >= _separators.End) {
            int end = at;
            ReadOnlySpan<char> source = SourceText;
            while (end < source.Length && source[end] is ' ' or '\t' or '\u2028' or '\u2029')
                end++;
            _separators = SourceSpan.FromBounds(at, end);
        }
        return _separators.End;
    }

    /// <summary>
    /// What the parse found, then what the last layout or render of this document reported (3xx), in the order reported. Each layout or
    /// render replaces what the one before it reported, whether that one drew or was refused; what the parse found stays.
    /// </summary>
    /// <remarks>
    /// Several threads may lay out and render one document at the same time. Each call collects its own diagnostics, and they are shown here
    /// when it ends, so this is the list of the call that ended last, on any thread, and not always that of the reader's own call: a thread
    /// that needs its own parses its own document. A list that was read does not change. Disposing the document, or parsing again with its
    /// <see cref="MermaidParserContext"/>, is not safe while another thread uses the document or a list read from it.
    /// </remarks>
    public ReadOnlySpan<Diagnostic> Diagnostics => Alive().Drawing is { } draw ? draw.Of(this).Items.Span : Volatile.Read(ref _shown) is { } shown ? shown : _parse.Items.Span;

    /// <summary>
    /// The <see cref="Diagnostics"/> in a new array, for a caller that cannot use a span: a PowerShell script, a LINQ query, or code
    /// that keeps them across an <c>await</c>.
    /// </summary>
    public Diagnostic[] GetDiagnostics() => Diagnostics.ToArray();

    /// <summary>True when any of the <see cref="Diagnostics"/> is an error.</summary>
    public bool HasErrors {
        get {
            if (Alive().Drawing is { } draw)
                return draw.Of(this).HasErrors;
            if (Volatile.Read(ref _shown) is not { } shown)
                return _parse.HasErrors;
            foreach (Diagnostic diagnostic in shown) {
                if (diagnostic.Severity == DiagnosticSeverity.Error)
                    return true;
            }
            return false;
        }
    }

    /// <summary>The type of diagram the first line names; null when it names none, or nothing was read.</summary>
    public DiagramType? Type => Alive().Parser is not { Type: var type } ? null
        : type == DiagramType.Flowchart && Diagrams.MermaidLimits.IsSwimlaneType(this) ? DiagramType.Swimlane : type;

    /// <summary>The <see cref="SyntaxKind.Document"/> node; diagrams are its children.</summary>
    [Experimental(Experiments.SyntaxTrees)]
    public SyntaxNode Root => new(Alive(), 0);

    /// <summary>Number of syntax nodes, including the root.</summary>
    [Experimental(Experiments.SyntaxTrees)]
    public int NodeCount => Alive()._rows.Count;

    /// <summary>The source text covered by <paramref name="span"/>.</summary>
    public ReadOnlySpan<char> Text(SourceSpan span) {
        Alive();
        if (span.Start > _source.Length && Host is not null)
            return Resolve(ref span).Text(span);
        ReadOnlySpan<char> text = span.Of(_source.Span);
        if (!_hasSourceView || text.IndexOfAnyExcept(' ') >= 0)
            return text;
        // Nothing but blanks in the view: a part of a cut directive, such as one of its settings, is read as written.
        ReadOnlySpan<char> written = span.Of(_sourceText);
        return written.Contains("%%", StringComparison.Ordinal) ? text : written;
    }

    /// <summary>Every node of type <typeparamref name="T"/> in document order. The enumerator is a struct and allocates nothing.</summary>
    [Experimental(Experiments.SyntaxTrees)]
    public SyntaxDescendants<T> Descendants<T>() where T : struct, ISyntaxNode<T> => new(Alive(), 0, _version);

    /// <summary>The front matter block, when the source starts with one.</summary>
    [Experimental(Experiments.SyntaxTrees)]
    public bool TryGetFrontMatter(out FrontMatter frontMatter) {
        foreach (SyntaxNode child in Root.Children()) {
            if (child.Kind == SyntaxKind.FrontMatter) {
                frontMatter = new(child);
                return true;
            }
        }

        frontMatter = default;
        return false;
    }

    /// <summary>The diagram's title: the last body <see cref="Title"/>, else the front matter's <c>title:</c>.</summary>
    public bool TryGetTitle(out SourceSpan title) {
        bool found = false;
        title = default;
        foreach (Title body in Descendants<Title>()) {
            title = body.TextSpan;
            found = true;
        }

        if (!found && TryGetFrontMatter(out FrontMatter frontMatter) && frontMatter.TryGetEntry("title", out FrontMatterEntry entry)) {
            title = entry.ValueSpan;
            found = true;
        }

        return found;
    }

    /// <summary>Offset of the diagram header: the first statement after the front matter, directives, comments and accessibility statements.</summary>
    internal int BodyStart { get; set; }

    /// <summary>The parser that produced this document; its scene layout is what <see cref="MermaidDiagram.ArrangeText(string, TextLayoutOptions?, CancellationToken)"/> uses.</summary>
    internal IDiagramParser? Parser { get; set; }

    /// <summary>
    /// The source's configuration as <see cref="Parsing.Configuration.ThemeReader.Read"/> finds it, kept once the diagram's parser has run (the
    /// front matter and directives are final then) so each reader of one parse shares one read. Every parse clears it.
    /// </summary>
    internal Parsing.Configuration.ThemeReader.Found? Configuration {
        get => Volatile.Read(ref _configuration);
        set => Volatile.Write(ref _configuration, value);
    }
    private Parsing.Configuration.ThemeReader.Found? _configuration;

    /// <summary>Whether the diagram's parser has run on this parse, so <see cref="Configuration"/> may be kept.</summary>
    internal bool Parsed { get; set; }

    /// <summary>Set when its parser ran short of stack: what it read is a part, which nothing draws.</summary>
    internal bool Unread { get; private set; }

    /// <summary>
    /// Reports source that nests deeper than the thread's stack holds, at the innermost statement that holds something, else over the
    /// whole source. Whatever calls itself on nesting asks <see cref="System.Runtime.CompilerServices.RuntimeHelpers"/> for room
    /// first: a stack that runs out ends the process, which no host can catch.
    /// </summary>
    internal void NestsTooDeeply(bool parsing = false) {
        Unread |= parsing;
        var depths = new int[_rows.Count];
        int deepest = 0;
        for (int row = 1; row < depths.Length; row++) {
            int parent = _rows[row].Parent;
            depths[row] = parent >= 0 && parent < row ? depths[parent] + 1 : 0;
            if (depths[row] > depths[deepest])
                deepest = row;
        }
        // A diagram's own statements nest in nothing.
        SourceSpan span = depths[deepest] > 2 ? _rows[_rows[deepest].Parent].Span : new(0, SourceText.Length);
        ErrorOnce(span, DiagnosticCode.NestingTooDeep);
    }

    /// <summary>1-based line and column of a source offset, recognizing LF, CRLF and CR. The line table is built on first use.</summary>
    public (int Line, int Column) GetLineColumn(int offset) {
        Alive();
        if (!Volatile.Read(ref _hasLineStarts))
            FindLines();

        int line = _lineStarts.Span.BinarySearch(offset);
        if (line < 0)
            line = ~line - 1;
        return (line + 1, offset - _lineStarts[line] + 1);
    }

    // Threads that lay out one document may all be the first to ask, so one of them fills the table and the others see it whole.
    private void FindLines() {
        lock (_additions) {
            if (_hasLineStarts)
                return;
            _lineStarts.Clear();
            _lineStarts.Add(0);
            ReadOnlySpan<char> source = AuthoredText;
            int at = 0;
            while (at < source.Length) {
                int next = source[at..].IndexOfAny('\r', '\n');
                if (next < 0)
                    break;
                int end = at + next;
                at = end + 1 < source.Length && source[end] == '\r' && source[end + 1] == '\n' ? end + 2 : end + 1;
                _lineStarts.Add(at);
            }
            Volatile.Write(ref _hasLineStarts, true);
        }
    }

    // ----- rows -----

    internal int Version => _version;

    internal ref SyntaxRow Row(int index) => ref _rows[index];

    internal ReadOnlySpan<SyntaxRow> Rows => _rows.Span;

    /// <summary>Appends a row as the last child of <paramref name="parent"/>.</summary>
    internal int AddRow(SyntaxKind kind, SourceSpan span, int parent, int payload = -1) {
        int index = _rows.Add(new SyntaxRow { Kind = kind, Span = span, Parent = parent, FirstChild = -1, LastChild = -1, NextSibling = -1, Payload = payload });
        if (parent >= 0)
            LinkChild(parent, index);
        return index;
    }

    /// <summary>Moves <paramref name="index"/> to the end of <paramref name="parent"/>'s children.</summary>
    internal void Reparent(int index, int parent) {
        Detach(index);
        _rows[index].Parent = parent;
        LinkChild(parent, index);
    }

    /// <summary>Unlinks a failed syntax subtree while retaining pooled rows and payloads.</summary>
    internal void Detach(int index) {
        ref SyntaxRow row = ref _rows[index];
        ref SyntaxRow owner = ref _rows[row.Parent];
        if (owner.FirstChild == index) {
            owner.FirstChild = row.NextSibling;
            if (owner.LastChild == index)
                owner.LastChild = -1;
        }
        else {
            int previous = Previous(index, owner.FirstChild);
            _rows[previous].NextSibling = row.NextSibling;
            if (owner.LastChild == index)
                owner.LastChild = previous;
            else if (row.NextSibling < _previous.Count)
                _previous[row.NextSibling] = previous;
        }
        row.Parent = -1;
        row.NextSibling = -1;
    }

    /// <summary>The sibling before <paramref name="index"/>, which is not <paramref name="first"/>, the first child. A parser may link rows itself, so a kept sibling counts only while it still leads to the row.</summary>
    private int Previous(int index, int first) {
        for (int steps = 0, row = first; steps < 32; steps++, row = _rows[row].NextSibling)
            if (_rows[row].NextSibling == index)
                return row;
        if (index < _previous.Count && _rows[_previous[index]].NextSibling == index)
            return _previous[index];
        _previous.Clear();
        for (int row = 0; row < _rows.Count; row++)
            _previous.Add(0);
        for (int row = 0; row < _rows.Count; row++)
            if (_rows[row].NextSibling is var next and >= 0)
                _previous[next] = row;
        return _previous[index];
    }

    private void LinkChild(int parent, int index) {
        ref SyntaxRow owner = ref _rows[parent];
        if (owner.LastChild < 0)
            owner.FirstChild = index;
        else {
            _rows[owner.LastChild].NextSibling = index;
            if (_previous.Count > 0) {
                while (_previous.Count <= index)
                    _previous.Add(0);
                _previous[index] = owner.LastChild;
            }
        }
        owner.LastChild = index;
    }

    internal SideTable<T> Table<T>() where T : struct => Slot<SideTable<T>>(SideTableSlot<T>.Index);

    /// <summary>The rows of a side table, without making one: empty when no parse has added to it.</summary>
    internal ReadOnlySpan<T> TableItems<T>() where T : struct {
        int slot = SideTableSlot<T>.Index;
        return slot < _tables.Length && _tables[slot] is SideTable<T> table ? table.Items.Span : default;
    }

    /// <summary>
    /// The working buffers of a parser's builder, cleared by each parse and kept for the next like a table. Rented anew for each
    /// parse, several buffers of one type would have to come from the pool's shared part, which other threads can empty.
    /// </summary>
    internal T Scratch<T>() where T : SideTable, new() => Slot<T>(SideTableSlot<T>.Index);

    /// <summary>
    /// The table at <paramref name="slot"/>, made when there is none. A draw may be the first to ask for one while other threads draw, so
    /// adding it takes the lock, and a longer array takes the place of the old one when it is whole.
    /// </summary>
    private TTable Slot<TTable>(int slot) where TTable : SideTable, new() {
        SideTable?[] tables = Volatile.Read(ref _tables);
        return slot < tables.Length && Volatile.Read(ref tables[slot]) is { } table ? (TTable)table : AddSlot<TTable>(slot);
    }

    private TTable AddSlot<TTable>(int slot) where TTable : SideTable, new() {
        lock (_additions) {
            SideTable?[] tables = _tables;
            if (slot >= tables.Length) {
                Array.Resize(ref tables, Math.Max(slot + 1, tables.Length * 2));
                Volatile.Write(ref _tables, tables);
            }
            if (tables[slot] is not { } table)
                Volatile.Write(ref tables[slot], table = new TTable());
            return (TTable)table;
        }
    }

    // ----- identifiers -----

    /// <summary>Row of the element whose identifier is <paramref name="id"/>, or -1.</summary>
    internal int FindId(ReadOnlySpan<char> id) {
        int key = _ids.Find(_source.Span, id, _idKeys.Span);
        return key < 0 ? -1 : _idRows[key];
    }

    internal void AddId(SourceSpan id, int row) {
        int key = _idKeys.Add(id);
        _idRows.Add(row);
        _ids.Add(_source.Span, key, _idKeys.Span);
    }

    /// <summary>Forgets every identifier.</summary>
    internal void ClearIds() {
        _idKeys.Clear();
        _idRows.Clear();
        _ids.Clear();
    }

    internal void AddOrUpdateId(SourceSpan id, int row) {
        int key = _ids.Find(_source.Span, Text(id), _idKeys.Span);
        if (key < 0)
            AddId(id, row);
        else
            _idRows[key] = row;
    }

    // ----- diagnostics -----

    internal void Report(DiagnosticSeverity severity, SourceSpan span, DiagnosticCode code) {
        if (span.Start > _source.Length && Host is not null) {
            Resolve(ref span).WarnOnce(span, code);
            return;
        }
        DiagnosticList list = Said;
        if (Admit(list, severity, code))
            Add(list, new Diagnostic(severity, span, code));
    }

    /// <summary>
    /// How many diagnostics a document keeps. A hostile source can report one per few characters (5,000 unclosed packages gave
    /// 10,000); past this many a host learns nothing more, so the rest are dropped behind one <see cref="DiagnosticCode.TooManyDiagnostics"/>.
    /// </summary>
    internal const int MaxDiagnostics = 1000;

    /// <summary>
    /// Whether a diagnostic of <paramref name="severity"/> is kept: an error always counts toward <see cref="HasErrors"/>, but past
    /// <see cref="MaxDiagnostics"/> it is dropped, and the first dropped one adds a <see cref="DiagnosticCode.TooManyDiagnostics"/>
    /// warning at the end of the text, so it stays last when the diagnostics are sorted by place. The first error of each kind
    /// (below 300, from 300) is kept past the cap, so a check that looks for an error in the list, as arrange does, still finds it.
    /// </summary>
    private bool Admit(DiagnosticList list, DiagnosticSeverity severity, DiagnosticCode code) {
        bool error = severity == DiagnosticSeverity.Error;
        list.HasErrors |= error;
        bool limit = (int)code >= 300;
        if (list.Items.Count >= MaxDiagnostics) {
            if (!list.Capped) {
                list.Capped = true;
                list.Items.Add(new Diagnostic(DiagnosticSeverity.Warning, SourceSpan.FromBounds(_source.Length, _source.Length), DiagnosticCode.TooManyDiagnostics));
            }
            if (!error || (limit ? list.KeptLimitError : list.KeptError))
                return false;
        }
        if (error)
            _ = limit ? list.KeptLimitError = true : list.KeptError = true;
        return true;
    }

    internal void Report(DiagnosticSeverity severity, SourceSpan span, DiagnosticCode code, ReadOnlySpan<char> message, DiagnosticRelatedInformation[]? related) =>
        Report(severity, span, code, message.ToString(), related);

    /// <summary>A diagnostic whose message is already a string (often a constant): it is kept, not copied.</summary>
    internal void Report(DiagnosticSeverity severity, SourceSpan span, DiagnosticCode code, string message, DiagnosticRelatedInformation[]? related) {
        if (span.Start > _source.Length && Host is not null) {
            MermaidDocument host = Resolve(ref span);
            if (host.Said.Reported(span, code))
                return;
            host.Report(severity, span, code, message, related);
            return;
        }
        DiagnosticList list = Said;
        if (Admit(list, severity, code))
            Add(list, new Diagnostic(severity, span, code) { SpecificMessage = message, Related = related is null ? [] : Array.AsReadOnly(related) });
    }

    internal void Error(SourceSpan span, DiagnosticCode code) => Report(DiagnosticSeverity.Error, span, code);

    /// <summary>As <see cref="Error(SourceSpan, DiagnosticCode)"/>, with a message that says which limit the diagram is over.</summary>
    internal void Error(SourceSpan span, DiagnosticCode code, in Diagrams.Cap cap) => Report(DiagnosticSeverity.Error, span, code, cap);

    /// <summary>As <see cref="Report(DiagnosticSeverity, SourceSpan, DiagnosticCode)"/>, with the message of <paramref name="cap"/>, made only when it is added.</summary>
    internal void Report(DiagnosticSeverity severity, SourceSpan span, DiagnosticCode code, in Diagrams.Cap cap) {
        if (span.Start > _source.Length && Host is not null) {
            MermaidDocument host = Resolve(ref span);
            if (!host.Said.Warned(span, code))
                host.Report(DiagnosticSeverity.Warning, span, code, cap);
            return;
        }
        DiagnosticList list = Said;
        if (Admit(list, severity, code))
            Add(list, new Diagnostic(severity, span, code) { SpecificMessage = list.Message(cap, code) });
    }

    /// <summary>Adds diagnostics taken before a <see cref="RewindDiagnostics"/>, as they were.</summary>
    internal void Restore(ReadOnlySpan<Diagnostic> diagnostics) {
        DiagnosticList list = Said;
        foreach (Diagnostic diagnostic in diagnostics) {
            // What a cache of the configuration keeps may have been said again since.
            if (_ofConfiguration.AsSpan().Contains(diagnostic) && list.Items.Span.Contains(diagnostic))
                continue;
            if (diagnostic.Code != DiagnosticCode.TooManyDiagnostics && Admit(list, diagnostic.Severity, diagnostic.Code))
                list.Items.Add(diagnostic);
        }
    }

    /// <summary>
    /// Orders the diagnostics from index <paramref name="from"/> by where they start, those that start together kept in the
    /// order they were reported. Mermaid 13's parsers for these types sort their diagnostics so, which puts a check made after
    /// the parse (an unknown id) before a syntax error further on.
    /// </summary>
    internal void SortDiagnostics(int from) {
        DiagnosticList list = Said;
        ReadOnlySpan<Diagnostic> all = list.Items.Span;
        if ((uint)from >= (uint)all.Length)
            return;
        Span<Diagnostic> items = MemoryMarshal.CreateSpan(ref MemoryMarshal.GetReference(all), all.Length)[from..];
        bool sorted = true;
        for (int i = 1; i < items.Length && sorted; i++)
            sorted = items[i - 1].Span.Start <= items[i].Span.Start;
        if (sorted)
            return;
        var order = new (int Start, int Index)[items.Length];
        for (int i = 0; i < items.Length; i++)
            order[i] = (items[i].Span.Start, i);
        Array.Sort(order);
        list.ForgetReported();
        var copy = items.ToArray();
        for (int i = 0; i < items.Length; i++)
            items[i] = copy[order[i].Index];
    }

    /// <summary>Discard speculative diagnostics after a parser checkpoint.</summary>
    internal void RewindDiagnostics(int count) => Said.Rewind(count);

    /// <summary>Reports an error unless it is there already: one draw may try several layouts under the same limit.</summary>
    internal void ErrorOnce(SourceSpan span, DiagnosticCode code, in Diagrams.Cap cap = default) {
        foreach (Diagnostic diagnostic in Said.Items.Span)
            if (diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Span == span && diagnostic.Code == code)
                return;
        Error(span, code, cap);
    }

    /// <summary>Reports an error and returns false, for a layout that stops at it.</summary>
    internal bool Fail(SourceSpan span, DiagnosticCode code, in Diagrams.Cap cap = default) {
        Error(span, code, cap);
        return false;
    }

    /// <summary>Reports an error unless it is reported already (<see cref="ErrorOnce"/>) and returns false.</summary>
    internal bool FailOnce(SourceSpan span, DiagnosticCode code, in Diagrams.Cap cap = default) {
        ErrorOnce(span, code, cap);
        return false;
    }

    /// <summary>Reports, at the header word, that there is nothing to draw, and returns false.</summary>
    internal bool FailEmpty() {
        int start = Math.Min(BodyStart, SourceText.Length), length = SourceText[start..].IndexOfAny(" \t\r\n");
        return FailOnce(new SourceSpan(start, length < 0 ? SourceText.Length - start : length), DiagnosticCode.EmptyDiagram);
    }

    /// <summary>The payload of row <paramref name="row"/>, in the side table of its type.</summary>
    internal ref T Data<T>(int row) where T : struct => ref Table<T>().Items[Row(row).Payload];

    /// <summary>A warning reported once for its span and code, for lexers that may read a token more than once.</summary>
    internal void WarnOnce(SourceSpan span, DiagnosticCode code) {
        if (!Said.Warned(span, code))
            Report(DiagnosticSeverity.Warning, span, code);
    }

    // ----- lifetime -----

    /// <summary>Clears every table for a new parse of <paramref name="source"/>, keeping rented storage.</summary>
    internal void Reset(ReadOnlySpan<char> source, ReadOnlyMemory<char> owner = default) {
        _disposed = false;
        _version++;
        if (owner.Length == source.Length && owner.Span.SequenceEqual(source)) {
            _source = owner;
            _sourceText = null;
        }
        else {
            _sourceText = source.ToString();
            _source = _sourceText.AsMemory();
        }
        // Parsers read Mermaid's source view, in which a style line's last `;` may be dropped and directives inside the header
        // word are cut; Source stays as authored.
        _hasSourceView = false;
        char[]? view = Parsing.Tokens.HeaderSplice.View(source, Parsing.Styles.StyleSemicolons.View(source), out int headerWordEnd);
        HeaderWordEnd = headerWordEnd;
        ViewCloses = AuthoredCloses = default;
        _separators = default;
        DirectiveRow = 0;
        if (view is not null) {
            _sourceText ??= source.ToString();
            _source = view;
            _hasSourceView = true;
        }
        ForgetDraws();
        MemberNotes = null;
        BodyStart = 0;
        Parser = null;
        Configuration = null;
        Parsed = Unread = false;
        ResetEmbedding();
        _rows.Clear();
        _previous.Clear();
        _parse.Clear();
        _hasLineStarts = false;
        ClearIds();
        foreach (SideTable? table in _tables)
            table?.Clear();
        AddRow(SyntaxKind.Document, new(0, source.Length), -1);
    }

    /// <summary>Makes <paramref name="view"/>, the source with its header as Mermaid writes it, what the parsers read; <see cref="Source"/> stays as authored.</summary>
    internal void CorrectHeader(char[] view) {
        if (!_hasSourceView)
            _sourceText ??= _source.ToString();
        // The styles of some types lose a last `;`, which was not looked for under the header as it was.
        _source = Parsing.Styles.StyleSemicolons.View(view) ?? view;
        _hasSourceView = true;
    }

    /// <summary>This document; throws once it is disposed, when it holds nothing and would look like an empty diagram without errors.</summary>
    private MermaidDocument Alive() {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return this;
    }

    internal void CheckVersion(int version) {
        if (version != _version)
            ThrowStale();
    }

    [DoesNotReturn]
    private static void ThrowStale() => throw new ObjectDisposedException(nameof(MermaidDocument), "The syntax handle belongs to a document that was disposed or reparsed.");

    /// <summary>
    /// Gives the memory back for the next document; the document and what was taken from it stop working. A document that is not disposed
    /// is collected like any other object. That of a <see cref="MermaidParserContext"/> stays: the context gives its memory back.
    /// </summary>
    public void Dispose() {
        if (!IsShared)
            Release();
    }

    internal void Release() {
        _disposed = true;
        _version++;
        _rows.Release();
        _previous.Release();
        ForgetDraws();
        _parse.Clear();
        _parse.Items.Release();
        _hasLineStarts = false;
        _lineStarts.Release();
        _idKeys.Release();
        _idRows.Release();
        _ids.Release();
        foreach (SideTable? table in _tables)
            table?.Release();
        DisposeEmbedding();
        _source = ReadOnlyMemory<char>.Empty;
        _sourceText = null;
        _hasSourceView = false;
        Configuration = null;
        Parsed = false;
    }
}
