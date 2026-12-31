namespace Diagramma.Mermaid.Diagrams.Wardley;

/// <summary>
/// Token parser for Wardley maps, following Mermaid 13's grammar (v12's <c>wardley.langium</c>):
/// <code>
/// Wardley: NEWLINE* "wardley-beta" (NEWLINE | Title | AccTitle | AccDescr | Statement)*
/// Size: "size" "[" INT "," INT "]"          Evolution: "evolution" Stage ("->" Stage)+
/// Anchor: "anchor" Name Coordinates          Stage: Name ("@" DECIMAL)? ("/" Name)?
/// Component: "component" Name Coordinates Label? ("(" STRATEGY ")")? ("inertia" | "(" "inertia" ")")?
/// Link: Name LINK_PORT? (LINK_ARROW | "->")? Name LINK_PORT? LINK_LABEL?
/// Evolve: "evolve" Name DECIMAL               Pipeline: "pipeline" Name "{" NEWLINE+ ("component" Name "[" DECIMAL "]" Label?)+ "}"
/// Note: "note" STRING Coordinates            Annotations: "annotations" "[" C "," C "]"
/// Annotation: "annotation" INT "," "[" C "," C "]" STRING      (De)Accelerator: kw Name Coordinates
/// </code>
/// each ending its line, where <c>Coordinates</c> is <c>"[" DECIMAL "," DECIMAL "]"</c>, <c>C</c> a decimal or an integer and a
/// <c>Name</c> a string, an id or words. Keywords have no word boundary (<c>notebook</c> is <c>note</c> then <c>book</c>), as in
/// Mermaid's lexer. A coordinate past 100 % is an error that keeps the statement (as 100 %), and a pipeline must name an anchor or a
/// component. A malformed statement reports one diagnostic and parsing resumes on the next line; inside a pipeline's braces, on its
/// next line. Allocation-free once the document's tables are warm.
/// </summary>
internal ref struct WardleySyntaxParser {
    private enum Kind : byte {
        End,
        Newline,
        LBracket,
        Comma,
        RBracket,
        At,
        Slash,
        LParen,
        RParen,
        Dash,
        LBrace,
        RBrace,
        Decimal,
        Arrow,
        LinkPort,
        LinkArrow,
        LinkLabel,
        Strategy,
        WardleyBeta,
        Size,
        Evolution,
        Anchor,
        Component,
        Label,
        Inertia,
        Evolve,
        Pipeline,
        Note,
        Annotations,
        Annotation,
        Accelerator,
        Deaccelerator,
        Name,
        AccDescr,
        AccTitle,
        Title,
        Int,
        String,
        Id,
        Unknown,
    }

    private readonly record struct Token(Kind Kind, int Start, int End) {
        public SourceSpan Span => SourceSpan.FromBounds(Start, End);

        public bool IsName => Kind is Kind.String or Kind.Id or Kind.Name;

        /// <summary>Whether it can start a statement (a link starts with a name).</summary>
        public bool StartsStatement => Kind is (>= Kind.Size and <= Kind.Deaccelerator and not Kind.Label and not Kind.Inertia) or (>= Kind.Name and <= Kind.Title) or Kind.String or Kind.Id;
    }

    /// <summary>The keywords after the header in Chevrotain's order: the first that starts the text wins.</summary>
    private static readonly (string Word, Kind Kind)[] s_keywords = [
        ("size", Kind.Size),
        ("evolution", Kind.Evolution),
        ("anchor", Kind.Anchor),
        ("component", Kind.Component),
        ("label", Kind.Label),
        ("inertia", Kind.Inertia),
        ("evolve", Kind.Evolve),
        ("pipeline", Kind.Pipeline),
        ("note", Kind.Note),
        ("annotations", Kind.Annotations),
        ("annotation", Kind.Annotation),
        ("accelerator", Kind.Accelerator),
        ("deaccelerator", Kind.Deaccelerator),
    ];

    private static readonly (string Word, WardleyStrategy Strategy)[] s_strategies = [
        ("build", WardleyStrategy.Build),
        ("buy", WardleyStrategy.Buy),
        ("outsource", WardleyStrategy.Outsource),
        ("market", WardleyStrategy.Market),
    ];

    private readonly ReadOnlySpan<char> _source;
    private readonly MermaidDocument _document;
    private int _diagram;
    private bool _annotations, _quietRanges; // an annotations box was read; read a later one's coordinates without range errors
    private int _at;
    private LangiumTokens.TagEnd _tag;
    private int _unclosed; // the first `accDescr {` without a `}`
    private bool _seenToken;
    private Token _last;

    private WardleySyntaxParser(MermaidDocument document) {
        _document = document;
        _source = document.SourceText;
        _diagram = -1;
    }

    /// <summary>
    /// <c>wardley-beta</c>, or <c>wardley</c> before no word character or <c>-</c>. Mermaid's detector ignores the case and its grammar then
    /// refuses <c>Wardley</c>; here that is corrected as in every type (<see cref="MermaidPipeline.Miscased"/>).
    /// </summary>
    internal static bool IsHeader(ReadOnlySpan<char> header) =>
        header.StartsWith("wardley-beta", StringComparison.Ordinal)
        || (header.StartsWith("wardley", StringComparison.Ordinal) && (header.Length == 7 || !(LangiumTokens.IsWord(header[7]) || header[7] == '-')));

    internal static void Parse(MermaidDocument document) {
        // Mermaid 13's lexer reads the source view, every directive and comment line cut: `ab%%{…}%%cd` is the name `abcd`.
        bool cut = CutText.Cut(document);
        var parser = new WardleySyntaxParser(document);
        parser.Run();
        if (cut)
            CutText.Record(document);
        if (parser._diagram >= 0)
            CheckPipelines(document, parser._diagram);
    }

    private readonly int Add<T>(SyntaxKind kind, int start, int end, int parent, in T data) where T : struct =>
        _document.AddRow(kind, SourceSpan.FromBounds(start, end), parent, _document.Table<T>().Items.Add(data));

    private void Run() {
        _at = _document.BodyStart;
        Token token = Lex();
        while (token.Kind == Kind.Newline)
            token = Lex();
        if (token.Kind != Kind.WardleyBeta) {
            int word = token.Start;
            while (word < _source.Length && !char.IsWhiteSpace(_source[word]))
                word++;
            _diagram = _document.AddRow(SyntaxKind.WardleyDiagram, SourceSpan.FromBounds(token.Start, _source.Length), 0, -1);
            _document.Error(SourceSpan.FromBounds(token.Start, word), DiagnosticCode.ExpectedHeader);
            if (token.Kind == Kind.End)
                return;
            SkipLine();
        }
        else {
            _diagram = _document.AddRow(SyntaxKind.WardleyDiagram, SourceSpan.FromBounds(token.Start, _source.Length), 0, -1);
        }

        while (true) {
            token = Lex();
            if (token.Kind == Kind.End)
                return;
            if (token.Kind != Kind.Newline)
                Statement(token);
        }
    }

    private void Statement(Token token) {
        switch (token.Kind) {
            case Kind.Title or Kind.AccTitle or Kind.AccDescr:
                Text(token);
                break;
            case Kind.Size:
                Size(token);
                break;
            case Kind.Evolution:
                Evolution(token);
                break;
            case Kind.Anchor or Kind.Component:
                Component(token);
                break;
            case Kind.Evolve:
                Evolve(token);
                break;
            case Kind.Pipeline:
                Pipeline(token);
                break;
            case Kind.Note or Kind.Annotations or Kind.Annotation or Kind.Accelerator or Kind.Deaccelerator:
                Mark(token);
                break;
            case Kind.String or Kind.Id or Kind.Name:
                Link(token);
                break;
            default:
                Fail(token, token, Unmatched(token) ?? DiagnosticCode.UnexpectedToken);
                break;
        }
    }

    /// <summary><c>(TITLE | ACC_TITLE | ACC_DESCR) EOL</c>.</summary>
    private void Text(Token token) {
        if (!LineEnds(token))
            return;
        if (token.Kind == Kind.Title) {
            SourceSpan text = SourceLines.Trim(_source, Math.Min(token.Start + 6, token.End), token.End);
            Add(SyntaxKind.Title, token.Start, token.End, _diagram, new PreambleData { Value = text });
            return;
        }

        LangiumTokens.AddAccessible(_document, token.Kind == Kind.AccTitle ? LangiumText.AccTitle : LangiumText.AccDescr, token.Start, token.End);
    }

    /// <summary><c>"size" "[" INT "," INT "]" EOL</c>.</summary>
    private void Size(Token keyword) {
        var data = new WardleySizeData();
        if (!Expect(keyword, Kind.LBracket) || !Integer(keyword, out data.Width) || !Expect(keyword, Kind.Comma)
            || !Integer(keyword, out data.Height) || !Expect(keyword, Kind.RBracket) || !LineEnds(keyword)) {
            return;
        }

        Add(SyntaxKind.WardleySize, keyword.Start, _last.End, _diagram, data);
    }

    /// <summary><c>"evolution" Stage ("->" Stage)+ EOL</c>, where <c>Stage: Name ("@" DECIMAL)? ("/" Name)?</c>.</summary>
    private void Evolution(Token keyword) {
        int row = _document.AddRow(SyntaxKind.WardleyEvolution, keyword.Span, _diagram, -1);
        int stages = 0;
        do {
            var data = new WardleyStageData();
            if (!Name(keyword, out data.Name, out _))
                break;
            int start = _last.Start - (_source[_last.Start] is '"' or '\'' ? 1 : 0);
            (int, Token) saved = Save();
            if (Lex().Kind == Kind.At) {
                Token boundary = Lex();
                if (boundary.Kind != Kind.Decimal) {
                    Fail(keyword, boundary, Unmatched(boundary) ?? DiagnosticCode.InvalidValue);
                    break;
                }

                (data.Boundary, data.HasBoundary) = (Number(boundary), true);
                saved = Save();
            }

            Restore(saved);
            if (Lex().Kind == Kind.Slash) {
                if (!Name(keyword, out data.Second, out _))
                    break;
                data.HasSecond = true;
            }
            else {
                Restore(saved);
            }

            Add(SyntaxKind.WardleyStage, start, _last.End, row, data);
            stages++;
            saved = Save();
            if (Lex().Kind == Kind.Arrow)
                continue;
            Restore(saved);
            if (stages < 2) {
                Fail(keyword, Lex(), DiagnosticCode.UnexpectedToken);
                break;
            }

            if (LineEnds(keyword)) {
                _document.Row(row).Span = SourceSpan.FromBounds(keyword.Start, _last.End);
                return;
            }

            break;
        }
        while (true);
        _document.Detach(row);
    }

    /// <summary>
    /// <c>"anchor" Name Coordinates EOL</c>, or <c>"component" Name Coordinates Label? ("(" STRATEGY ")")?
    /// ("inertia" | "(" "inertia" ")")? EOL</c>.
    /// </summary>
    private void Component(Token keyword) {
        var data = new WardleyComponentData { Kind = keyword.Kind == Kind.Anchor ? WardleyComponentKind.Anchor : WardleyComponentKind.Component };
        if (!Name(keyword, out data.Name, out data.Form) || !Coordinates(keyword, out data.Visibility, out data.Evolution))
            return;
        if (data.Kind == WardleyComponentKind.Component) {
            (int, Token) saved = Save();
            Token next = Lex();
            if (next.Kind == Kind.Label) {
                if (!LabelOffset(keyword, ref data))
                    return;
                saved = Save();
                next = Lex();
            }

            if (next.Kind == Kind.LParen && Peek().Kind == Kind.Strategy) {
                data.Strategy = Strategy(Lex());
                if (!Expect(keyword, Kind.RParen))
                    return;
                saved = Save();
                next = Lex();
            }

            if (next.Kind == Kind.Inertia) {
                data.Inertia = true;
            }
            else if (next.Kind == Kind.LParen && Peek().Kind == Kind.Inertia) {
                Lex();
                if (!Expect(keyword, Kind.RParen))
                    return;
                data.Inertia = true;
            }
            else {
                Restore(saved);
            }
        }

        if (LineEnds(keyword))
            Add(SyntaxKind.WardleyComponent, keyword.Start, _last.End, _diagram, data);
    }

    /// <summary><c>"label" "[" "-"? INT "," "-"? INT "]"</c>, after <c>label</c>.</summary>
    private bool LabelOffset(Token keyword, ref WardleyComponentData data) {
        if (!Expect(keyword, Kind.LBracket) || !Signed(keyword, out data.OffsetX) || !Expect(keyword, Kind.Comma)
            || !Signed(keyword, out data.OffsetY) || !Expect(keyword, Kind.RBracket)) {
            return false;
        }

        data.HasOffset = true;
        return true;
    }

    /// <summary><c>Name LINK_PORT? (LINK_ARROW | "->")? Name LINK_PORT? LINK_LABEL? EOL</c>.</summary>
    private void Link(Token from) {
        var data = new WardleyLinkData { From = NameSpan(from) };
        Token next = Lex();
        WardleyFlow fromPort = WardleyFlow.None, arrowFlow = WardleyFlow.None;
        bool joined = next.Kind is Kind.LinkPort or Kind.LinkArrow or Kind.Arrow;
        if (next.Kind == Kind.LinkPort) {
            fromPort = Port(next);
            next = Lex();
        }

        if (next.Kind is Kind.LinkArrow or Kind.Arrow) {
            ReadOnlySpan<char> arrow = _source[next.Start..next.End];
            data.Dashed = arrow is "-.->";
            if (arrow is ['+', '\'', ..]) {
                int close = arrow[2..].IndexOf('\'') + 2;
                (data.Label, data.HasLabel) = (SourceSpan.FromBounds(next.Start + 2, next.Start + close), close > 2);
                arrowFlow = arrow[(close + 1)..] switch {
                    "<>" => WardleyFlow.Both,
                    "<" => WardleyFlow.Backward,
                    _ => WardleyFlow.Forward,
                };
            }

            next = Lex();
        }

        if (!next.IsName) {
            // A bare accTitle or accDescr is no name in Mermaid's lexer, so the statement fails at its first word.
            bool accessible = _source[from.Start..] is ['a', 'c', 'c', 'T', 'i', 't', 'l', 'e', ..] or ['a', 'c', 'c', 'D', 'e', 's', 'c', 'r', ..];
            Fail(from, accessible ? from : next, Unmatched(next) ?? (joined ? DiagnosticCode.InvalidIdentifier : DiagnosticCode.InvalidLink));
            return;
        }

        data.To = NameSpan(next);
        (int, Token) saved = Save();
        next = Lex();
        WardleyFlow toPort = WardleyFlow.None;
        if (next.Kind == Kind.LinkPort) {
            toPort = Port(next);
            saved = Save();
            next = Lex();
        }

        if (next.Kind == Kind.LinkLabel) {
            // The arrow's own label comes first.
            if (!data.HasLabel) {
                SourceSpan label = SourceLines.Trim(_source, next.Start + 1, next.End);
                (data.Label, data.HasLabel) = (label, !label.IsEmpty);
            }
        }
        else {
            Restore(saved);
        }

        data.Flow = fromPort != WardleyFlow.None ? fromPort : toPort != WardleyFlow.None ? toPort : arrowFlow;
        if (LineEnds(from))
            Add(SyntaxKind.WardleyLink, from.Start, _last.End, _diagram, data);
    }

    /// <summary><c>"evolve" Name DECIMAL EOL</c>.</summary>
    private void Evolve(Token keyword) {
        var data = new WardleyEvolveData();
        if (!Name(keyword, out data.Name, out _))
            return;
        Token target = Lex();
        if (target.Kind != Kind.Decimal) {
            Fail(keyword, target, Unmatched(target) ?? DiagnosticCode.InvalidValue);
            return;
        }

        // The range is checked once every name is known (CheckPipelines).
        data.Target = Percent(target, report: false);
        (data.TargetSpan, data.OutOfRange) = (target.Span, OutOfRange(target));
        if (LineEnds(keyword))
            Add(SyntaxKind.WardleyEvolve, keyword.Start, _last.End, _diagram, data);
    }

    /// <summary>
    /// <c>"pipeline" Name "{" NEWLINE+ ("component" Name "[" DECIMAL "]" Label? EOL)+ "}" EOL</c>. A header that fails still opens
    /// the block when its line, or the start of the next, has the <c>{</c>: the components are then checked but kept by no pipeline.
    /// A line that starts another statement ends an unclosed block.
    /// </summary>
    private void Pipeline(Token keyword) {
        var data = new WardleyPipelineData();
        int row = -1;
        Token brace = default;
        if (Name(keyword, out data.Name, out data.Form)) {
            brace = Lex();
            if (brace.Kind == Kind.LBrace)
                row = Add(SyntaxKind.WardleyPipeline, keyword.Start, brace.End, _diagram, data);
            else
                Fail(keyword, brace, Unmatched(brace) ?? DiagnosticCode.UnexpectedToken);
        }

        if (row < 0 && !OpenBrace(out brace))
            return;
        if (row >= 0) {
            Token after = Peek();
            if (after.Kind is not (Kind.Newline or Kind.End)) {
                Fail(keyword, Lex(), DiagnosticCode.UnexpectedToken);
            }
        }

        int children = 0;
        bool failed = false;
        while (true) {
            (int, Token) saved = Save();
            Token token = Lex();
            while (token.Kind == Kind.Newline) {
                saved = Save();
                token = Lex();
            }

            if (token.Kind == Kind.RBrace) {
                if (children == 0 && !failed)
                    _document.Error(token.Span, DiagnosticCode.UnexpectedToken);
                if (row >= 0)
                    _document.Row(row).Span = SourceSpan.FromBounds(keyword.Start, token.End);
                LineEnds(token);
                return;
            }

            if (token.Kind == Kind.End || (token.StartsStatement && token.Kind != Kind.Component)) {
                _document.Error(brace.Span, DiagnosticCode.UnclosedBlock);
                Restore(saved);
                return;
            }

            if (token.Kind == Kind.Component && PipelineComponent(token, row)) {
                children++;
                continue;
            }

            if (token.Kind != Kind.Component)
                failed |= Report(token, token, Unmatched(token) ?? DiagnosticCode.UnexpectedToken);
            failed = true;
            if (SkipLine()) {
                if (row >= 0)
                    _document.Row(row).Span = SourceSpan.FromBounds(keyword.Start, _last.End);
                return;
            }
        }
    }

    /// <summary><c>"component" Name "[" DECIMAL "]" Label? EOL</c> in a pipeline; false after its error, before its line is skipped.</summary>
    private bool PipelineComponent(Token keyword, int pipeline) {
        var data = new WardleyComponentData { Kind = WardleyComponentKind.Pipeline };
        if (!Name(keyword, out data.Name, out data.Form, skip: false) || !Expect(keyword, Kind.LBracket, skip: false))
            return false;
        Token evolution = Lex();
        if (evolution.Kind != Kind.Decimal) {
            Report(keyword, evolution, Unmatched(evolution) ?? DiagnosticCode.InvalidValue);
            return false;
        }

        data.Evolution = Percent(evolution);
        if (!Expect(keyword, Kind.RBracket, skip: false))
            return false;
        (int, Token) saved = Save();
        if (Lex().Kind == Kind.Label) {
            if (!Expect(keyword, Kind.LBracket, skip: false) || !Signed(keyword, out data.OffsetX, skip: false) || !Expect(keyword, Kind.Comma, skip: false)
                || !Signed(keyword, out data.OffsetY, skip: false) || !Expect(keyword, Kind.RBracket, skip: false)) {
                return false;
            }

            data.HasOffset = true;
        }
        else {
            Restore(saved);
        }

        int end = _last.End;
        Token next = Peek();
        if (next.Kind == Kind.RBrace) {
            // Mermaid 13 reports the brace and still closes the pipeline with it.
            Report(next, next, DiagnosticCode.UnexpectedToken);
            return false;
        }
        if (next.Kind is not (Kind.Newline or Kind.End)) {
            Report(keyword, Lex(), Unmatched(next) ?? DiagnosticCode.UnexpectedToken);
            return false;
        }

        if (pipeline >= 0)
            Add(SyntaxKind.WardleyComponent, keyword.Start, end, pipeline, data);
        return true;
    }

    /// <summary>After a failed pipeline header: a <c>{</c> later on its line, or at the start of the next, with the cursor after it.</summary>
    private bool OpenBrace(out Token brace) {
        (int, Token) saved = Save();
        brace = _last;
        while (brace.Kind is not (Kind.Newline or Kind.End or Kind.LBrace))
            brace = Lex();
        while (brace.Kind == Kind.Newline)
            brace = Lex();
        if (brace.Kind == Kind.LBrace)
            return true;
        Restore(saved);
        return false;
    }

    /// <summary>
    /// <c>"note" STRING Coordinates</c>, <c>"annotations" "[" C "," C "]"</c>, <c>"annotation" INT "," "[" C "," C "]" STRING</c>, or
    /// <c>("accelerator" | "deaccelerator") Name Coordinates</c>, each with <c>EOL</c>.
    /// </summary>
    private void Mark(Token keyword) {
        var data = new WardleyMarkData {
            Kind = keyword.Kind switch {
                Kind.Note => WardleyMarkKind.Note,
                Kind.Annotations => WardleyMarkKind.Annotations,
                Kind.Annotation => WardleyMarkKind.Annotation,
                Kind.Accelerator => WardleyMarkKind.Accelerator,
                _ => WardleyMarkKind.Deaccelerator,
            },
        };
        switch (data.Kind) {
            case WardleyMarkKind.Note:
                if (!Quoted(keyword, out data.Text, out data.Form) || !Coordinates(keyword, out data.Visibility, out data.Evolution))
                    return;
                break;
            case WardleyMarkKind.Annotations:
                // Mermaid 13 keeps the first annotations box and reads no range of a later one.
                _quietRanges = _annotations;
                bool read = Expect(keyword, Kind.LBracket) && Coordinate(keyword, out data.Visibility) && Expect(keyword, Kind.Comma)
                    && Coordinate(keyword, out data.Evolution) && Expect(keyword, Kind.RBracket);
                _quietRanges = false;
                if (!read)
                    return;
                _annotations = true;
                break;
            case WardleyMarkKind.Annotation:
                if (!Integer(keyword, out data.Number) || !Expect(keyword, Kind.Comma) || !Expect(keyword, Kind.LBracket)
                    || !Coordinate(keyword, out data.Visibility) || !Expect(keyword, Kind.Comma) || !Coordinate(keyword, out data.Evolution)
                    || !Expect(keyword, Kind.RBracket) || !Quoted(keyword, out data.Text, out data.Form)) {
                    return;
                }

                break;
            default:
                if (!Name(keyword, out data.Text, out data.Form) || !Coordinates(keyword, out data.Visibility, out data.Evolution))
                    return;
                break;
        }

        if (LineEnds(keyword))
            Add(SyntaxKind.WardleyMark, keyword.Start, _last.End, _diagram, data);
    }

    /// <summary>
    /// Mermaid's check of the model: a pipeline names an anchor or a component, wherever it is declared. A name is compared by its
    /// value, a string's escapes applied.
    /// </summary>
    private static void CheckPipelines(MermaidDocument document, int diagram) {
        HashSet<string>? escaped = null; // the values of component names with escapes; the others are the document's ids
        Dictionary<int, (int Pipeline, int Component)>? inPipelines = null;
        bool indexed = false;
        for (int row = document.Row(diagram).FirstChild; row >= 0; row = document.Row(row).NextSibling) {
            SyntaxKind kind = document.Row(row).Kind;
            if (kind == SyntaxKind.WardleyEvolve) {
                // Mermaid 13 skips an evolve of an unknown name before its range check, so past 100 is an error only for a known name.
                WardleyEvolveData evolve = document.Table<WardleyEvolveData>().Items[document.Row(row).Payload];
                if (!evolve.OutOfRange)
                    continue;
                if (!indexed)
                    escaped = IndexComponents(document, diagram);
                indexed = true;
                if (Contains(document, escaped, document.Text(evolve.Name)) || NamesEarlierComponent(document, inPipelines ??= IndexPipelines(document, diagram), int.MaxValue, document.Text(evolve.Name)))
                    document.Error(evolve.TargetSpan, DiagnosticCode.InvalidValue);
                continue;
            }
            if (kind != SyntaxKind.WardleyPipeline)
                continue;
            if (!indexed)
                escaped = IndexComponents(document, diagram);
            indexed = true;
            SourceSpan name = document.Table<WardleyPipelineData>().Items[document.Row(row).Payload].Name;
            if (!Contains(document, escaped, document.Text(name)) && !NamesEarlierComponent(document, inPipelines ??= IndexPipelines(document, diagram), row, document.Text(name)))
                document.Error(name, DiagnosticCode.InvalidIdentifier);
        }

        // A name that is no string has no backslash, so it is its own value.
        static bool Contains(MermaidDocument document, HashSet<string>? escaped, ReadOnlySpan<char> name) {
            ReadOnlySpan<char> value = MermaidText.UnescapeLangium(name, stackalloc char[128]);
            return document.FindId(value) >= 0 || (escaped is not null && escaped.GetAlternateLookup<ReadOnlySpan<char>>().Contains(value));
        }
    }

    /// <summary>
    /// Mermaid 13 names a pipeline's component <c>&lt;pipeline&gt;_&lt;component&gt;</c>, and a later pipeline may name it (it nests there:
    /// e2e wardley parser-pipeline-of-child). This gives the first component of each such name by the name's hash.
    /// </summary>
    private static Dictionary<int, (int Pipeline, int Component)> IndexPipelines(MermaidDocument document, int diagram) {
        var index = new Dictionary<int, (int, int)>();
        Span<char> buffer = stackalloc char[128];
        for (int row = document.Row(diagram).FirstChild; row >= 0; row = document.Row(row).NextSibling) {
            if (document.Row(row).Kind != SyntaxKind.WardleyPipeline)
                continue;
            // The pipeline's part is hashed once for all its components, so a long name costs its length and not that times them.
            var parent = new HashCode();
            AddCharacters(ref parent, MermaidText.UnescapeLangium(PipelineName(document, row), buffer));
            parent.Add('_');
            for (int child = document.Row(row).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                if (document.Row(child).Kind != SyntaxKind.WardleyComponent)
                    continue;
                HashCode name = parent;
                AddCharacters(ref name, MermaidText.UnescapeLangium(ComponentName(document, child), buffer));
                index.TryAdd(name.ToHashCode(), (row, child));
            }
        }
        return index;
    }

    /// <summary>Whether a pipeline before row <paramref name="before"/> has the component that <paramref name="written"/> names.</summary>
    private static bool NamesEarlierComponent(MermaidDocument document, Dictionary<int, (int Pipeline, int Component)> index, int before, ReadOnlySpan<char> written) {
        ReadOnlySpan<char> name = MermaidText.UnescapeLangium(written, stackalloc char[128]);
        var hash = new HashCode();
        AddCharacters(ref hash, name);
        if (!index.TryGetValue(hash.ToHashCode(), out (int Pipeline, int Component) first) || first.Pipeline >= before)
            return false;
        if (Is(name, first.Pipeline, first.Component))
            return true;
        // Another name with the same hash came first.
        for (int row = first.Pipeline; row >= 0 && row < before; row = document.Row(row).NextSibling) {
            if (document.Row(row).Kind != SyntaxKind.WardleyPipeline)
                continue;
            for (int child = document.Row(row).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                if (document.Row(child).Kind == SyntaxKind.WardleyComponent && Is(name, row, child))
                    return true;
            }
        }
        return false;

        bool Is(ReadOnlySpan<char> name, int pipeline, int component) {
            ReadOnlySpan<char> parent = MermaidText.UnescapeLangium(PipelineName(document, pipeline), default);
            return name.Length > parent.Length && name[parent.Length] == '_' && name.StartsWith(parent)
                && name[(parent.Length + 1)..].SequenceEqual(MermaidText.UnescapeLangium(ComponentName(document, component), default));
        }
    }

    private static void AddCharacters(ref HashCode hash, ReadOnlySpan<char> text) {
        foreach (char character in text)
            hash.Add(character);
    }

    private static ReadOnlySpan<char> PipelineName(MermaidDocument document, int row) =>
        document.Text(document.Table<WardleyPipelineData>().Items[document.Row(row).Payload].Name);

    private static ReadOnlySpan<char> ComponentName(MermaidDocument document, int row) =>
        document.Text(document.Table<WardleyComponentData>().Items[document.Row(row).Payload].Name);

    /// <summary>Makes the names of the anchors and components outside pipelines ids of the document, and returns the values of those with escapes.</summary>
    private static HashSet<string>? IndexComponents(MermaidDocument document, int diagram) {
        HashSet<string>? escaped = null;
        for (int row = document.Row(diagram).FirstChild; row >= 0; row = document.Row(row).NextSibling) {
            if (document.Row(row).Kind != SyntaxKind.WardleyComponent)
                continue;
            SourceSpan name = document.Table<WardleyComponentData>().Items[document.Row(row).Payload].Name;
            ReadOnlySpan<char> text = document.Text(name);
            if (text.Contains('\\'))
                (escaped ??= new(StringComparer.Ordinal)).Add(MermaidText.UnescapeLangium(text, default).ToString());
            else if (document.FindId(text) < 0)
                document.AddId(name, row);
        }
        return escaped;
    }

    // ----- values -----

    /// <summary><c>Name: STRING | ID | NAME_WITH_SPACES</c>; a string's span is its body.</summary>
    private bool Name(Token keyword, out SourceSpan name, out TextForm form, bool skip = true) {
        Token token = Lex();
        (name, form) = (NameSpan(token), token.Kind != Kind.String ? TextForm.Plain : _source[token.Start] == '"' ? TextForm.Quoted : TextForm.SingleQuoted);
        if (token.IsName)
            return true;
        Report(keyword, token, Unmatched(token) ?? DiagnosticCode.InvalidIdentifier, skip);
        return false;
    }

    private bool Quoted(Token keyword, out SourceSpan text, out TextForm form) {
        Token token = Lex();
        // Only a string has a quote to read: another token, such as the end of the text after a bare `note`, may sit past the last character.
        (text, form) = (NameSpan(token), token.Kind == Kind.String && _source[token.Start] == '"' ? TextForm.Quoted : TextForm.SingleQuoted);
        if (token.Kind == Kind.String)
            return true;
        Fail(keyword, token, Unmatched(token) ?? DiagnosticCode.InvalidNote);
        return false;
    }

    private static SourceSpan NameSpan(Token token) => token.Kind == Kind.String ? SourceSpan.FromBounds(token.Start + 1, token.End - 1) : token.Span;

    /// <summary><c>"[" DECIMAL "," DECIMAL "]"</c>: visibility, then evolution.</summary>
    private bool Coordinates(Token keyword, out double visibility, out double evolution) {
        visibility = evolution = 0;
        if (!Expect(keyword, Kind.LBracket))
            return false;
        Token first = Lex();
        if (first.Kind != Kind.Decimal) {
            Fail(keyword, first, Unmatched(first) ?? DiagnosticCode.InvalidValue);
            return false;
        }

        visibility = Percent(first);
        if (!Expect(keyword, Kind.Comma))
            return false;
        Token second = Lex();
        if (second.Kind != Kind.Decimal) {
            Fail(keyword, second, Unmatched(second) ?? DiagnosticCode.InvalidValue);
            return false;
        }

        evolution = Percent(second);
        return Expect(keyword, Kind.RBracket);
    }

    /// <summary><c>DECIMAL | INT</c>, as a percentage.</summary>
    private bool Coordinate(Token keyword, out double value) {
        Token token = Lex();
        if (token.Kind is Kind.Decimal or Kind.Int) {
            value = Percent(token);
            return true;
        }

        value = 0;
        Fail(keyword, token, Unmatched(token) ?? DiagnosticCode.InvalidValue);
        return false;
    }

    /// <summary>Mermaid's <c>toPercent</c>: up to 1 a fraction of the axis, above it a percentage; past 100 % an error, kept as 100.</summary>
    private readonly double Percent(Token token, bool report = true) {
        if (!OutOfRange(token)) {
            double value = Number(token);
            return value <= 1 ? value * 100 : value;
        }
        if (report && !_quietRanges)
            _document.Error(token.Span, DiagnosticCode.InvalidValue);
        return 100;
    }

    private readonly bool OutOfRange(Token token) => Number(token) is var value && (value <= 1 ? value * 100 : value) > 100;

    private readonly double Number(Token token) =>
        double.Parse(_source[token.Start..token.End], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

    private bool Integer(Token keyword, out int value, bool skip = true) {
        Token token = Lex();
        value = 0;
        if (token.Kind != Kind.Int) {
            Report(keyword, token, Unmatched(token) ?? DiagnosticCode.InvalidValue, skip);
            return false;
        }

        foreach (char c in _source[token.Start..token.End])
            value = value > (int.MaxValue - 9) / 10 ? int.MaxValue : (value * 10) + (c - '0');
        return true;
    }

    private bool Signed(Token keyword, out int value, bool skip = true) {
        bool negative = Peek().Kind == Kind.Dash;
        if (negative)
            Lex();
        bool valid = Integer(keyword, out value, skip);
        value = negative ? -value : value;
        return valid;
    }

    private readonly WardleyStrategy Strategy(Token token) {
        foreach ((string word, WardleyStrategy strategy) in s_strategies) {
            if (_source[token.Start..token.End].SequenceEqual(word))
                return strategy;
        }

        return WardleyStrategy.None;
    }

    private readonly WardleyFlow Port(Token token) => _source[token.Start..token.End] switch {
        "+<>" => WardleyFlow.Both,
        "+<" => WardleyFlow.Backward,
        _ => WardleyFlow.Forward,
    };

    // ----- recovery -----

    private bool Expect(Token keyword, Kind kind, bool skip = true) {
        Token token = Lex();
        if (token.Kind == kind)
            return true;
        Report(keyword, token, Unmatched(token) ?? (kind is Kind.RBracket or Kind.RParen ? DiagnosticCode.UnbalancedBracket : DiagnosticCode.UnexpectedToken), skip);
        return false;
    }

    /// <summary>Mermaid's <c>EOL</c>: a line break or the end must follow; reports the statement otherwise.</summary>
    private bool LineEnds(Token start) {
        Token next = Peek();
        if (next.Kind is Kind.Newline or Kind.End)
            return true;
        Fail(start, Lex(), Unmatched(next) ?? DiagnosticCode.UnexpectedToken);
        return false;
    }

    /// <summary>The code for text no token rule matched: an unclosed string or arrow label; null for any other token.</summary>
    private readonly DiagnosticCode? Unmatched(Token token) =>
        token.Kind == Kind.Unknown && (_source[token.Start] is '"' or '\'' || _source[token.Start..] is ['+', '\'', ..]) ? DiagnosticCode.UnterminatedString : null;

    /// <summary>Reports a malformed statement and resumes at the line break after the token that did not fit.</summary>
    private void Fail(Token start, Token bad, DiagnosticCode code) => Report(start, bad, code, skip: true);

    /// <summary>Reports a malformed statement at the token that did not fit, as Mermaid does, spanning to the line's end.</summary>
    /// <returns>Always true: a diagnostic was reported.</returns>
    private bool Report(Token start, Token bad, DiagnosticCode code, bool skip = false) {
        int end = Math.Clamp(bad.End, start.Start, _source.Length);
        int lineEnd = SourceLines.Trim(_source, start.Start, LangiumTokens.LineEnd(_source, start.Start)).End;
        int at = Math.Clamp(bad.Start, start.Start, Math.Max(end, lineEnd));
        var span = SourceSpan.FromBounds(at, Math.Max(end, lineEnd));
        if (code == DiagnosticCode.InvalidLink)
            _document.Report(DiagnosticSeverity.Error, span, code, "Expected a link after the name: 'A -> B', 'A -.-> B' or 'A +'label'> B'.", default);
        else
            _document.Error(span, code);
        if (skip)
            SkipLine();
        return true;
    }

    /// <summary>Skips to the line break that ends the current line (left for the caller); whether a <c>}</c> was skipped.</summary>
    private bool SkipLine() {
        bool brace = false;
        if (_last.Kind is Kind.Newline or Kind.End) {
            _at = _last.Start;
            return false;
        }

        while (true) {
            (int, Token) saved = Save();
            Token token = Lex();
            if (token.Kind is Kind.Newline or Kind.End) {
                Restore(saved);
                return brace;
            }

            brace |= token.Kind == Kind.RBrace;
        }
    }

    // ----- lexer: in Mermaid's order -----

    private readonly (int At, Token Last) Save() => (_at, _last);

    private void Restore((int At, Token Last) saved) => (_at, _last) = saved;

    private Token Peek() {
        (int, Token) saved = Save();
        Token token = Lex();
        Restore(saved);
        return token;
    }

    private Token Lex() {
        _at = LangiumTokens.Trivia(_document, _at);
        int p = _at;
        if (p >= _source.Length)
            return Take(Kind.End, p, p);
        if (LangiumTokens.Newline(_source, p) is var newline and > 0)
            return Take(Kind.Newline, p, p + newline);
        char c = _source[p];
        if (Symbol(p, c, out Kind kind) is var symbol and >= 0)
            return Take(kind, p, symbol);
        if (Word(p, out kind) is var word and >= 0)
            return Take(kind, p, word);
        if (char.IsAsciiLetter(c) && NameEnd(p) is var name and >= 0)
            return Take(Kind.Name, p, name);
        if (c is 'a' or 't' && LangiumTokens.Accessibility(_source, p, out LangiumText text, ref _unclosed) is var accessible and >= 0)
            return Take(text switch { LangiumText.Title => Kind.Title, LangiumText.AccTitle => Kind.AccTitle, _ => Kind.AccDescr }, p, accessible);
        if (char.IsAsciiDigit(c) && IntEnd(p) is var number and >= 0)
            return Take(Kind.Int, p, number);
        if (c is '"' or '\'' && LangiumTokens.StringEnd(_source, p, ref _tag) is var close and >= 0)
            return Take(Kind.String, p, close);
        if (LangiumTokens.IsWord(c))
            return Take(Kind.Id, p, LangiumTokens.IdEnd(_source, p));
        return Take(Kind.Unknown, p, p + 1);
    }

    /// <summary>Punctuation, <c>-</c> and its longer arrows, WARDLEY_NUMBER, LINK_PORT, LINK_ARROW and LINK_LABEL: the end, or -1.</summary>
    private readonly int Symbol(int p, char c, out Kind kind) {
        ReadOnlySpan<char> rest = _source[p..];
        (kind, int length) = c switch {
            '[' => (Kind.LBracket, 1),
            ',' => (Kind.Comma, 1),
            ']' => (Kind.RBracket, 1),
            '@' => (Kind.At, 1),
            '/' => (Kind.Slash, 1),
            '(' => (Kind.LParen, 1),
            ')' => (Kind.RParen, 1),
            '{' => (Kind.LBrace, 1),
            '}' => (Kind.RBrace, 1),
            '>' => (Kind.LinkArrow, 1),
            '-' => rest switch {
                ['-', '>', ..] => (Kind.Arrow, 2),
                ['-', '-', '>', ..] => (Kind.LinkArrow, 3),
                ['-', '.', '-', '>', ..] => (Kind.LinkArrow, 4),
                _ => (Kind.Dash, 1),
            },
            '+' => rest switch {
                ['+', '<', '>', ..] => (Kind.LinkPort, 3),
                ['+', '<' or '>', ..] => (Kind.LinkPort, 2),
                ['+', '\'', ..] => (Kind.LinkArrow, QuotedArrowLength(rest)),
                _ => (Kind.Unknown, 0),
            },
            ';' when rest.Length > 1 && rest[1] is not ('\n' or '\r') => (Kind.LinkLabel, LangiumTokens.LineEnd(_source, p) - p),
            >= '0' and <= '9' => (Kind.Decimal, DecimalLength(rest)),
            _ => (Kind.Unknown, 0),
        };
        return length > 0 ? p + length : -1;
    }

    /// <summary>LINK_ARROW's <c>+'[^']*'</c> then <c>&lt;&gt;</c>, <c>&lt;</c> or <c>&gt;</c>: its length, or 0.</summary>
    private static int QuotedArrowLength(ReadOnlySpan<char> rest) {
        int close = rest[2..].IndexOf('\'');
        if (close < 0)
            return 0;
        int at = close + 3;
        return rest[at..] switch {
            ['<', '>', ..] => at + 2,
            ['<' or '>', ..] => at + 1,
            _ => 0,
        };
    }

    /// <summary>WARDLEY_NUMBER: <c>[0-9]+\.[0-9]+</c>; its length, or 0.</summary>
    private static int DecimalLength(ReadOnlySpan<char> rest) {
        int dot = rest.IndexOfAnyExcept(MermaidText.Digits);
        if (dot < 0 || rest[dot] != '.' || dot + 1 >= rest.Length || !char.IsAsciiDigit(rest[dot + 1]))
            return 0;
        int end = rest[(dot + 1)..].IndexOfAnyExcept(MermaidText.Digits);
        return end < 0 ? rest.Length : dot + 1 + end;
    }

    /// <summary>STRATEGY, the header and the keywords: the first word that starts the text, with no boundary; the end, or -1.</summary>
    private readonly int Word(int p, out Kind kind) {
        ReadOnlySpan<char> rest = _source[p..];
        kind = Kind.Unknown;
        if (!char.IsAsciiLetterLower(rest[0]))
            return -1;
        foreach ((string word, _) in s_strategies) {
            if (rest.StartsWith(word, StringComparison.Ordinal)) {
                kind = Kind.Strategy;
                return p + word.Length;
            }
        }

        if (rest.StartsWith("wardley-beta", StringComparison.Ordinal)) {
            kind = Kind.WardleyBeta;
            return p + 12;
        }

        if (!_seenToken && rest.StartsWith("wardley", StringComparison.Ordinal) && (rest.Length == 7 || !(LangiumTokens.IsWord(rest[7]) || rest[7] == '-'))) {
            kind = Kind.WardleyBeta;
            return p + 7;
        }

        foreach ((string word, Kind candidate) in s_keywords) {
            if (rest.StartsWith(word, StringComparison.Ordinal)) {
                kind = candidate;
                return p + word.Length;
            }
        }
        return -1;
    }

    /// <summary>
    /// NAME_WITH_SPACES from a letter: <c>(?!title\s|accTitle|accDescr)</c>, then name characters (<c>[A-Za-z0-9_()&amp;]</c> or a
    /// <c>-</c> not before <c>&gt;</c>), then words of <c>[ \t]+[A-Za-z(]</c> and name characters; the end, or -1.
    /// </summary>
    private readonly int NameEnd(int p) {
        ReadOnlySpan<char> rest = _source[p..];
        if (rest.StartsWith("accTitle", StringComparison.Ordinal) || rest.StartsWith("accDescr", StringComparison.Ordinal)
            || (rest.StartsWith("title", StringComparison.Ordinal) && (rest.Length == 5 || JavaScriptWhitespace.IsSpace(rest[5])))) {
            return -1;
        }

        int end = NameChars(p + 1);
        while (true) {
            int next = LangiumTokens.Blanks(_source, end);
            if (next == end || next >= _source.Length || !(char.IsAsciiLetter(_source[next]) || _source[next] == '('))
                return end;
            end = NameChars(next + 1);
        }
    }

    private readonly int NameChars(int at) {
        while (at < _source.Length && (_source[at] is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_' or '(' or ')' or '&'
            || (_source[at] == '-' && (at + 1 >= _source.Length || _source[at + 1] != '>')))) {
            at++;
        }

        return at;
    }

    /// <summary>INT: <c>0|[1-9][0-9]*(?!\.)</c>, giving up a digit before a <c>.</c> as the regex backtracks; the end, or -1.</summary>
    private readonly int IntEnd(int p) {
        if (_source[p] == '0')
            return p + 1;
        int digits = _source[p..].IndexOfAnyExcept(MermaidText.Digits);
        int end = digits < 0 ? _source.Length : p + digits;
        if (end >= _source.Length || _source[end] != '.')
            return end;
        return end - p >= 2 ? end - 1 : -1;
    }

    private Token Take(Kind kind, int start, int end) {
        _at = end;
        _seenToken |= kind != Kind.Newline;
        return _last = new(kind, start, end);
    }
}
