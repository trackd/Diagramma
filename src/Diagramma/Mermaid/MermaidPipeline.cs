using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Mermaid;

/// <summary>
/// One built-in diagram type's parser, as registered in a <see cref="MermaidPipeline"/>. It writes the document's internal tables, so it
/// is no way for a host to add a type of its own.
/// </summary>
internal interface IDiagramParser {
    /// <summary>What <see cref="MermaidDocument.Type"/> says of a document it read; a swimlane diagram is told apart there.</summary>
    DiagramType Type { get; }

    /// <summary>True when <paramref name="header"/> (the first non-comment line, trimmed) starts this diagram type.</summary>
    bool CanParse(ReadOnlySpan<char> header);

    /// <summary>The words that <see cref="CanParse"/> takes, as Mermaid writes them, for a correction to offer (<see cref="FixFinder"/>).</summary>
    string[] Headers { get; }

    /// <summary>The words that a line of this type may start with, as Mermaid writes them; those that every type has are left out.</summary>
    string[] Keywords => [];

    /// <summary>What <c>@{ … }</c> behind an element may set, for a type that has it.</summary>
    string[] Properties => [];

    /// <summary>The words that may stand behind a header, a keyword or a property, where they are a fixed few (<see cref="MermaidNames.GetValues"/>).</summary>
    (string Word, string[] Values)[] Values => [];

    /// <summary>Adds the diagram's rows under <see cref="MermaidDocument.Root"/> and reports diagnostics; never throws for bad input.</summary>
    void Parse(MermaidDocument document);
}

/// <summary>Builds a <see cref="TextScene"/> from a document a built-in parser produced. Implemented explicitly by every built-in <see cref="IDiagramParser"/>.</summary>
internal interface ITextLayout {
    /// <summary>
    /// Arranges at <paramref name="width"/> columns, with the dates and numbers a reader sees written in <paramref name="culture"/>;
    /// null keeps the type's Mermaid 13 forms (<see cref="DisplayCulture.OrInvariant"/>). <paramref name="now"/> is the time
    /// the drawing reads as now (a Gantt chart's today marker and the date parts its format leaves out); null reads the local clock.
    /// </summary>
    bool Arrange(MermaidDocument document, int width, CultureInfo? culture, DateTime? now, out TextScene? scene);
}

/// <summary>
/// A cell layout that draws the front matter title itself, where Mermaid 13's text output puts it, instead of the caption the scene
/// parser adds above every other drawing.
/// </summary>
internal interface ICaptionedTextLayout {
    /// <inheritdoc cref="ITextLayout.Arrange(MermaidDocument, int, CultureInfo?, DateTime?, out TextScene?)"/>
    bool Arrange(MermaidDocument document, int width, string? caption, CultureInfo? culture, DateTime? now, out TextScene? scene);
}

/// <summary>Arranges a document in pixels. Implemented explicitly by the built-in parsers whose type has a pixel layout.</summary>
internal interface IPixelLayout {
    bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out System.Numerics.Vector2 size);
}

/// <summary>The diagram parsers a <see cref="MermaidParserContext"/> dispatches to, in registration order.</summary>
internal sealed class MermaidPipeline {
    /// <summary>How many parsers <see cref="Default"/> has, in the order of <see cref="BuiltIn"/>.</summary>
    private const int BuiltInCount = 34, EventModelingIndex = 30;
    private readonly IDiagramParser?[] _parsers;
    /// <summary>
    /// Whether this is <see cref="Default"/>, whose slots are filled on first use: a parser's type initialiser and its
    /// <c>Instance</c> run when a header is first tried against it, so a cold start JITs only the parsers it reaches.
    /// </summary>
    private readonly bool _builtIn;

    internal MermaidPipeline(IDiagramParser[] parsers) {
        _parsers = parsers;
    }

    private MermaidPipeline() {
        (_parsers, _builtIn) = (new IDiagramParser?[BuiltInCount], true);
    }

    /// <summary>The built-in Mermaid parsers, including pixel-only families and JSON/YAML data diagrams.</summary>
    public static MermaidPipeline Default { get; } = new();

    /// <summary>The registered parsers, in the order headers are tried.</summary>
    public IReadOnlyList<IDiagramParser> Parsers {
        get {
            for (int i = 0; i < _parsers.Length; i++)
                At(i);
            return _parsers!;
        }
    }

    private IDiagramParser At(int index) => _parsers[index] ?? (_parsers[index] = BuiltIn(index));

    // A slot written twice by two threads gets the same singleton both times.
    private static IDiagramParser BuiltIn(int index) => index switch {
        0 => FlowchartParser.Instance,
        1 => SequenceParser.Instance,
        2 => StateParser.Instance,
        3 => ClassParser.Instance,
        4 => EntityParser.Instance,
        5 => JourneyParser.Instance,
        6 => TimelineParser.Instance,
        7 => PacketParser.Instance,
        8 => PieParser.Instance,
        9 => QuadrantParser.Instance,
        10 => SankeyParser.Instance,
        11 => TreemapParser.Instance,
        12 => RadarParser.Instance,
        13 => GanttParser.Instance,
        14 => CartesianParser.Instance,
        15 => RequirementParser.Instance,
        16 => MindmapParser.Instance,
        17 => KanbanParser.Instance,
        18 => ArchitectureParser.Instance,
        19 => C4Parser.Instance,
        20 => GitParser.Instance,
        21 => BlockParser.Instance,
        22 => TreeViewParser.Instance,
        23 => IshikawaParser.Instance,
        24 => VennParser.Instance,
        25 => CynefinParser.Instance,
        26 => RailroadParser.Instance,
        27 => WardleyParser.Instance,
        28 => UsecaseParser.Instance,
        29 => InfoParser.Instance,
        EventModelingIndex => EventModelingParser.Instance,
        31 => Diagrams.Agentflow.AgentflowParser.Instance,
        32 => JsonParser.Instance,
        33 => ZenUmlParser.Instance,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    internal IDiagramParser? Find(ReadOnlySpan<char> source) {
        int start = Preamble.HeaderStart(source);
        ReadOnlySpan<char> line = Line(source, start);
        if (line.Contains("%%{", StringComparison.Ordinal))
            return FindSpliced(source, start);
        return Find(source, Trim(line));
    }

    /// <summary>The parser of a document's header, read in any case: <c>Flowchart</c> is corrected in the document's source view, with a warning that Mermaid 13 refuses it.</summary>
    internal IDiagramParser? Find(MermaidDocument document) {
        ReadOnlySpan<char> source = document.SourceText;
        if (Find(source) is { } parser)
            return parser;
        if (Miscased(source, out SourceSpan at) is not { } header)
            return null;
        char[] corrected = source.ToArray();
        header.CopyTo(corrected.AsSpan(at.Start));
        parser = Find(corrected);
        if (parser is not null) {
            document.CorrectHeader(corrected);
            document.Report(DiagnosticSeverity.Warning, at, DiagnosticCode.NotInMermaid,
                $"This is drawn as '{header}'. Mermaid 13 tells large and small letters apart here, so other Mermaid tools will not draw this diagram.", default);
        }
        return parser;
    }

    /// <summary>The header that a source has in other large and small letters than Mermaid; null when it has none, or has it as Mermaid writes it.</summary>
    internal static string? Miscased(ReadOnlySpan<char> source, out SourceSpan at) {
        at = HeaderWord(source, HeaderStart(source));
        ReadOnlySpan<char> written = at.Of(source);
        if (!written.IsEmpty) {
            foreach (string header in MermaidNames.Headers) {
                if (written.Equals(header, StringComparison.OrdinalIgnoreCase))
                    return written.SequenceEqual(header) ? null : header;
            }
        }
        return null;
    }

    /// <summary>The word at <paramref name="start"/>; empty for one that is too long, or that is no word of its own, as in <c>flow.mmd</c>.</summary>
    private static SourceSpan HeaderWord(ReadOnlySpan<char> source, int start) {
        int end = start;
        while (end < source.Length && end - start <= NearWords.MaxLength && (char.IsAsciiLetterOrDigit(source[end]) || source[end] is '-' or '_'))
            end++;
        return new(start, end < source.Length && !(JavaScriptWhitespace.IsSpace(source[end]) || source[end] is ':' or ';') ? 0 : end - start);
    }

    /// <summary>
    /// Where Mermaid 13 reports a header no parser takes: after a <c>flowchart</c>, <c>graph</c>, <c>swimlane-beta</c>,
    /// <c>block-beta</c> or <c>block</c> it begins with as a whole word (those types are detected by the prefix and fail at what follows), else where the
    /// keyword was looked for, past front matter, directives, comments and blank space.
    /// A <c>block:</c> is a composite block's opener, which fails where it starts.
    /// </summary>
    internal static int HeaderStart(ReadOnlySpan<char> source) {
        int start = Preamble.HeaderStart(source);
        while (start < source.Length && JavaScriptWhitespace.IsSpace(source[start]))
            start++;
        return start;
    }

    internal static SourceSpan UnknownHeader(ReadOnlySpan<char> source) {
        int start = HeaderStart(source);
        ReadOnlySpan<char> rest = source[start..];
        // `swimlane-beta` keeps a `\b` boundary (diagram-flowchart parser/detect.ts SWIMLANE), so a `-` or `:` after it is a
        // swimlane whose direction is unknown.
        int length = Prefix(rest, "block-beta") is var beta and > 0 ? beta
            : Prefix(rest, "swimlane-beta") is var swimlane and > 0 ? swimlane
            : Prefix(rest, "flowchart") is var flowchart and > 0 ? flowchart
            : Prefix(rest, "graph") is var graph and > 0 ? graph : rest.StartsWith("block:", StringComparison.Ordinal) ? 0 : Prefix(rest, "block");
        return length > 0 ? new(start + length, 0) : new(start, 0);

        static int Prefix(ReadOnlySpan<char> text, ReadOnlySpan<char> word) {
            return text.StartsWith(word, StringComparison.Ordinal) && text.Length > word.Length && !(char.IsAsciiLetterOrDigit(text[word.Length]) || text[word.Length] == '_')
                ? word.Length : 0;
        }
    }

    private const string SecondFrontMatter = "Another front matter block stands where the diagram's header is expected. Write its keys into the first block.";

    /// <summary>Reports a header no parser takes (<see cref="UnknownHeader"/>), and says so when it is a second front matter block.</summary>
    internal static void ReportUnknownHeader(MermaidDocument document, ReadOnlySpan<char> source) {
        SourceSpan at = UnknownHeader(source);
        if (Preamble.AtFurtherBlock(document, at.Start))
            document.Report(DiagnosticSeverity.Error, at, DiagnosticCode.ExpectedHeader, SecondFrontMatter, default);
        else if (Meant(source, HeaderStart(source)) is { } meant)
            document.Report(DiagnosticSeverity.Error, at, DiagnosticCode.ExpectedHeader, string.Concat(DiagnosticMessages.Get(DiagnosticCode.ExpectedHeader), meant), default);
        else
            document.Error(at, DiagnosticCode.ExpectedHeader);
    }

    /// <summary>The question whether a known header was meant by the word at <paramref name="start"/>; null for a word that is near none.</summary>
    private static string? Meant(ReadOnlySpan<char> source, int start) =>
        NearWords.Nearest(HeaderWord(source, start).Of(source), [.. MermaidNames.Headers]) is { } near ? $" Did you mean '{near}'?" : null;

    private IDiagramParser? Find(ReadOnlySpan<char> source, ReadOnlySpan<char> header) {
        for (int i = 0; i < _parsers.Length; i++) {
            IDiagramParser parser = At(i);
            if (parser.CanParse(header))
                return parser;
        }

        ReadOnlySpan<char> body = source[Preamble.HeaderStart(source)..];
        for (int i = 0; i < _parsers.Length; i++) {
            if ((_builtIn ? i == EventModelingIndex : _parsers[i] is EventModelingParser) && At(i).CanParse(body))
                return At(i);
        }
        return null;
    }

    /// <summary>Mermaid 13 cuts directives before it detects the type, so <c>archi%%{init: {}}%%tecture-beta</c> is one header word.</summary>
    private IDiagramParser? FindSpliced(ReadOnlySpan<char> source, int start) {
        const int Stack = 256;
        char[]? rented = null;
        Span<char> buffer = source.Length - start <= Stack ? stackalloc char[Stack] : (rented = ArrayPool<char>.Shared.Rent(source.Length - start));
        try {
            int n = 0;
            var closes = new DirectiveCloses();
            for (int i = start; i < source.Length && source[i] is not ('\r' or '\n');) {
                if (source[i] == '%' && Preamble.InlineDirectiveEnd(source, i, ref closes) is var end and > 0) {
                    i = end;
                    continue;
                }
                buffer[n++] = source[i++];
            }
            // Mermaid tests the start of the text for a type's word, or the text with its `%%` comments cut: `%%{}%%` has no name, so it
            // is no directive and stays behind the word, for the type's own parser to take or refuse.
            ReadOnlySpan<char> header = Trim(buffer[..n]);
            return Find(source, header) ?? (header.IndexOf("%%", StringComparison.Ordinal) is var mark and > 0 ? Find(source, Trim(header[..mark])) : null);
        }
        finally {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented);
        }
    }

    private static ReadOnlySpan<char> Line(ReadOnlySpan<char> source, int start) {
        int newline = source[start..].IndexOfAny('\r', '\n');
        return newline < 0 ? source[start..] : source.Slice(start, newline);
    }

    private static ReadOnlySpan<char> Trim(ReadOnlySpan<char> line) => JavaScriptWhitespace.TrimEnd(JavaScriptWhitespace.TrimStart(line));
}

/// <summary>
/// Reads many Mermaid texts, one after the other, into one and the same <see cref="MermaidDocument"/>: the way for an editor or a server, which
/// then takes no new memory for each text. The document of one text is gone once the next is read, or once the context is disposed. One thread at
/// a time may use a context. For a document that stays, call <see cref="MermaidDocument.Parse(string)"/>.
/// </summary>
/// <example><code>
/// using var context = new MermaidParserContext();
/// foreach (string source in (string[])["flowchart LR\nA --&gt; B", "pie\n\"Cats\" : 3"]) {
///     MermaidDocument document = context.ParseReused(source);
///     Console.WriteLine(document.Type);
/// }
/// </code></example>
public sealed class MermaidParserContext : IDisposable {
    private readonly MermaidDocument _document;
    private readonly MermaidPipeline _pipeline;
    private bool _disposed;

    /// <summary>Creates a context that knows every diagram type.</summary>
    public MermaidParserContext() : this(MermaidPipeline.Default) { }

    /// <summary>Creates a context that tries the parsers of <paramref name="pipeline"/> only.</summary>
    internal MermaidParserContext(MermaidPipeline pipeline, bool isShared = true) {
        (_pipeline, _document) = (pipeline, new() { IsShared = isShared });
    }

    /// <summary>Reads a text into the document of this context, over the one that was read before. A text of no known type has the message <see cref="DiagnosticCode.ExpectedHeader"/>.</summary>
    /// <param name="source">The Mermaid text.</param>
    /// <returns>The same document at each call, until the next one or <see cref="Dispose"/>.</returns>
    public MermaidDocument ParseReused(string source) {
        ArgumentNullException.ThrowIfNull(source);
        return ParseReused(source.AsSpan(), source.AsMemory(), out _);
    }

    /// <summary>Reads a text that may change after the call into the document of this context, over the one that was read before.</summary>
    /// <param name="source">The Mermaid text, of which the document has a copy.</param>
    /// <returns>The same document at each call, until the next one or <see cref="Dispose"/>.</returns>
    public MermaidDocument ParseReused(ReadOnlySpan<char> source) => ParseReused(source, default, out _);

    /// <summary>Parses a source of one of <paramref name="types"/>; the parser of another does not run, and arrange refuses the document (<see cref="SceneParser.RefusedAsParsed"/>).</summary>
    internal MermaidDocument ParseReused(string source, TypeList types) => ParseReused(source.AsSpan(), source.AsMemory(), out _, types);

    internal MermaidDocument ParseReused(ReadOnlySpan<char> source, ReadOnlyMemory<char> owner, out IDiagramParser? parser, TypeList? types = null) {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _document.Reset(source, owner);
        Preamble.Parse(_document);
        parser = _pipeline.Find(_document);
        if (parser is null)
            MermaidPipeline.ReportUnknownHeader(_document, source);
        else if (types is null || Reads(parser, types))
            RunAll(parser, types);
        else
            _document.Parser = parser;
        return _document;
    }

    /// <summary>Parses with <paramref name="parser"/> regardless of the pipeline and the header.</summary>
    internal MermaidDocument ParseReused(string source, IDiagramParser parser) {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(parser);
        return ParseReused(source.AsSpan(), parser, source.AsMemory());
    }

    /// <summary>Parses source with <paramref name="parser"/> regardless of the pipeline and the header.</summary>
    internal MermaidDocument ParseReused(ReadOnlySpan<char> source, IDiagramParser parser) {
        ArgumentNullException.ThrowIfNull(parser);
        return ParseReused(source, parser, default);
    }

    private MermaidDocument ParseReused(ReadOnlySpan<char> source, IDiagramParser parser, ReadOnlyMemory<char> owner) {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _document.Reset(source, owner);
        Preamble.Parse(_document);
        RunAll(parser);
        return _document;
    }

    /// <summary>Whether a parser reads one of <paramref name="types"/>: that of flowcharts reads swimlanes too, and only then knows which it is.</summary>
    internal static bool Reads(IDiagramParser parser, TypeList types) =>
        types.Has(parser.Type) || (parser.Type == DiagramType.Flowchart && types.Has(DiagramType.Swimlane));

    /// <summary>The diagram, then the diagrams embedded in it.</summary>
    private void RunAll(IDiagramParser parser, TypeList? types = null) {
        Run(parser, _document);
        EmbeddedBlocks.Parse(_document, _pipeline, types);
    }

    internal static void Run(IDiagramParser parser, MermaidDocument document) {
        document.Parser = parser;
        try {
            parser.Parse(document);
        }
        catch (InsufficientExecutionStackException) {
            document.NestsTooDeeply(parsing: true);
        }
        document.Parsed = true;
        UnknownClasses.Report(document);
        ThemeReader.ReportConfigKeys(document);
    }

    /// <summary>Gives the memory back. The context can't parse any more, and its document and what was taken from it stop working.</summary>
    public void Dispose() {
        _disposed = true;
        _document.Release();
    }
}
