using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.State;

/// <summary>
/// State scene path: parse into a <see cref="MermaidDocument"/>, then <see cref="Arranger"/> turns the rows into the shared graph layout
/// and append notes. Rows are walked in creation order, so graph nodes keep first-mention order. Composites and regions are
/// clusters; <c>[*]</c> markers are named after the scope they were created in. Renderer limits are 3xx diagnostics.
/// </summary>
internal static class StateLayout {
    internal const int MaxLayoutNodes = MermaidLimits.MaxNodes;
    internal const int MaxLayoutEdges = MermaidLimits.MaxEdges;
    internal const int MaxCompositeDepth = MermaidLimits.MaxDepth;
    internal const int MaxNotes = MermaidLimits.MaxNodes;
    internal const int MaxNoteLength = MermaidLimits.MaxLabelLength;
    /// <summary>Mermaid 13's <c>state.wrappingWidth</c> when unset (diagram-state layout/prepare.ts); a host's own <see cref="PixelLayoutOptions.WrapWidth"/> wins over it.</summary>
    internal const float DefaultWrappingWidth = 120;

    /// <summary>Arranges a parsed state diagram. Renderer limits are reported on the document.</summary>
    internal static bool Arrange(MermaidDocument document, int availableWidth, CultureInfo? culture, DateTime? now, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        return Read(document, false, out Arranger? layout, width: availableWidth, culture: culture, now: now) && layout.Layout(availableWidth, out scene);
    }

    /// <summary>Arranges the parsed rows in pixels using host node, edge and group-depth budgets.</summary>
    internal static PixelGraph? Arrange(MermaidDocument document, in LayoutSettings options) =>
        Read(document, true, out Arranger? layout, options.MaxNodes, options.MaxEdges, options.MaxDepth, options.MaxLabelLength, options.MaxStyleEntries,
            fillsFrames: document.HasEmbeddedDiagrams && ThemeReader.FillsEmbeddedFrames(document, options)) ? layout.Arrange(options) : null;

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        scene = new PixelSceneBuilder(options.DrawnOnce);
        size = default;
        if (Arrange(document, options) is not { } graph)
            return false;
        using LayeredGraph layout = graph.Graph;
        size = graph.Draw(scene, caption);
        StateInteractions.Attach(document, graph, scene);
        return true;
    }

    private static bool Read(MermaidDocument document, bool pixels, [NotNullWhen(true)] out Arranger? layout,
        int maxNodes = MaxLayoutNodes, int maxEdges = MaxLayoutEdges, int maxDepth = MaxCompositeDepth,
        int maxLabelLength = MermaidLimits.MaxLabelLength, int maxStyleEntries = MermaidLimits.MaxStyleEntries, int width = 0, bool fillsFrames = false, CultureInfo? culture = null, DateTime? now = null) {
        layout = null;
        int[] graphIndex = ArrayPool<int>.Shared.Rent(document.NodeCount);
        try {
            layout = new Arranger(document, graphIndex, pixels) { Width = width, Culture = culture, Now = now, FillsFrames = fillsFrames };
            // The lists take their size from the rows, so a large diagram does not grow them step by step.
            int states = 0, transitions = 0;
            for (int row = 1; row < document.NodeCount; row++) {
                SyntaxKind kind = document.Row(row).Kind;
                if (kind is SyntaxKind.StateNode or SyntaxKind.StateComposite or SyntaxKind.StateRegion)
                    states++;
                else if (kind == SyntaxKind.StateTransition)
                    transitions++;
            }
            layout.Reserve(Math.Min(states, maxNodes), Math.Min(transitions, maxEdges));
            for (int row = 1; row < document.NodeCount; row++) {
                bool ok = document.Row(row).Kind switch {
                    SyntaxKind.StateDiagram => layout.Diagram(row),
                    SyntaxKind.StateNode or SyntaxKind.StateComposite => layout.State(row, maxNodes, maxDepth, maxLabelLength),
                    SyntaxKind.StateRegion => layout.Region(row, maxNodes, maxDepth),
                    SyntaxKind.StateTransition => layout.Transition(row, maxEdges, maxLabelLength),
                    SyntaxKind.StateDeclaration or SyntaxKind.StateDescription => layout.Declaration(row),
                    SyntaxKind.StateNote => layout.Note(row, maxNodes, maxLabelLength),
                    SyntaxKind.StyleClassDefinition or SyntaxKind.StyleClassAssignment or SyntaxKind.StyleStatement => layout.Style(row, maxStyleEntries),
                    SyntaxKind.Click => pixels || layout.NotRendered(row),
                    SyntaxKind.StyleClassReference => layout.ClassRef(row, maxStyleEntries),
                    _ => true,
                };
                if (!ok)
                    return false;
            }

            return layout.Finish();
        }
        finally {
            ArrayPool<int>.Shared.Return(graphIndex);
        }
    }

    private sealed class Arranger(MermaidDocument document, int[] graphIndex, bool pixels) {
        /// <summary>The width in cells the text drawing has, for the diagrams embedded in it.</summary>
        internal int Width { get; init; }
        /// <summary>The culture an embedded diagram's cells write dates and numbers in.</summary>
        internal CultureInfo? Culture { get; init; }
        /// <summary>The time an embedded diagram's cells read as now; null reads the local clock.</summary>
        internal DateTime? Now { get; init; }
        /// <summary>Whether the frames of embedded diagrams take the theme's background.</summary>
        internal bool FillsFrames { get; init; }
        private readonly List<Node> _nodes = [];
        private readonly List<Edge> _edges = [];
        private readonly List<Note> _notes = [];
        private List<PixelRichLabel>? _richLabels;
        private List<PixelRichLabel>? _richEdges;
        private StyleRegistry? _styles;
        private DiagramDirection? _direction;
        private SourceSpan _keyword;
        private int _diagram;
        private bool _groups;
        /// <summary>Mermaid reads this type's labels as markdown. An id is drawn as written.</summary>
        private readonly bool _markdown = MermaidLabelText.MarkdownAlwaysOn(document, "state", byDefault: true);

        private ref SyntaxRow Row(int row) => ref document.Row(row);
        private ref T Data<T>(int row) where T : struct => ref document.Table<T>().Items[document.Row(row).Payload];

        /// <summary>The text of a span without the directives and comment lines it ran over.</summary>
        private ReadOnlySpan<char> Text(SourceSpan span) {
            ReadOnlySpan<char> text = document.Text(span);
            return text.Contains("%%", StringComparison.Ordinal) ? CutText.Cooked(text) : text;
        }

        internal void Reserve(int states, int transitions) {
            _nodes.Capacity = states;
            _edges.Capacity = transitions;
        }

        internal bool Diagram(int row) {
            _diagram = row;
            _keyword = Data<StateDiagramData>(row).Keyword;
            return true;
        }

        private int _regions;

        /// <summary>
        /// Mermaid 13 counts the states, composites among them, and no region or note (diagram-state parser/model.ts countState):
        /// regions and notes each have as much room again.
        /// </summary>
        private bool NodeRoom(int count, SourceSpan span, int maximum, string what) =>
            count < maximum || document.FailOnce(span, DiagnosticCode.TooManyNodes, Cap.Nodes(maximum, what, pixels));

        private bool GroupDepth(int row, int maximum) {
            int depth = 0;
            for (int parent = row; parent > 0; parent = Row(parent).Parent) {
                if (Row(parent).Kind == SyntaxKind.StateComposite || (pixels && Row(parent).Kind == SyntaxKind.StateRegion))
                    depth++;
            }

            return depth <= maximum || document.FailOnce(Row(row).Span, DiagnosticCode.SubgraphTooDeep, Cap.Depth(maximum, "Composite states", pixels));
        }

        private bool PixelLabelValid(ReadOnlySpan<char> label, SourceSpan span, int maximum) =>
            ValidDiagramLabel(label, maxLength: maximum) || document.FailOnce(span, label.Length > maximum ? DiagnosticCode.TextTooLong : DiagnosticCode.InvalidLabelText, Cap.Length(maximum, "A label", pixels, label.Length));

        internal bool State(int row, int maxNodes, int maxDepth, int maxLabelLength) {
            ref StateNodeData data = ref Data<StateNodeData>(row);
            if (data.Undrawn)
                return true;
            if (!NodeRoom(_nodes.Count - _regions, data.Marker, maxNodes, "states"))
                return false;
            Node node;
            PixelRichLabel? rich = null;
            if (data.Kind is StateNodeKind.Initial or StateNodeKind.Final) {
                int scope = data.Scope == _diagram ? -1 : graphIndex[data.Scope];
                string id = (data.Kind == StateNodeKind.Initial ? "$start" : "$end") + scope.ToString(CultureInfo.InvariantCulture);
                node = new Node(id) { Label = string.Empty, Shape = data.Kind == StateNodeKind.Initial ? ShapeKind.InitialState : ShapeKind.FinalState, Ast = Marker(data) };
            }
            else {
                // Mermaid gives `[*]` a box or a bar when it has a description or a stereotype.
                string id = data.Id.IsEmpty ? "$start" + (data.Scope == _diagram ? -1 : graphIndex[data.Scope]).ToString(CultureInfo.InvariantCulture) : Text(data.Id).ToString();
                string label = id.AsSpan().IndexOfAny('#', '&', '<') < 0 ? id : Decode(id);
                int headerLines = 0;
                if (pixels && data.FirstLabel > 0) {
                    if (!PixelLabel(data, maxLabelLength, out label, out headerLines, out rich))
                        return false;
                }
                else if (data.FirstLabel > 0 && document.Table<StateLabelData>().Items[data.FirstLabel - 1].Next != 0) {
                    label = CellDescriptions(data.FirstLabel, out headerLines);
                }
                else if (data.HasLabel) {
                    label = data.LastLabel > 0 ? Entry(document.Table<StateLabelData>().Items[data.LastLabel - 1]).Text : Decode(Text(data.Label));
                }
                else if (data.BlankTitle) {
                    label = string.Empty;
                }

                if (pixels && data.FirstLabel == 0 && !PixelLabelValid(label, data.Id, maxLabelLength))
                    return false;
                // In cells Mermaid 13 draws a choice, fork or join as a box saying so (diagram-state prepare.ts `measureState`).
                bool named = !pixels && data.Kind is StateNodeKind.Choice or StateNodeKind.Fork or StateNodeKind.Join;
                if (named)
                    label = (data.Kind == StateNodeKind.Choice ? "choice " : data.Kind == StateNodeKind.Fork ? "fork " : "join ") + id;
                node = new Node(id) {
                    Ast = data.Id.IsEmpty ? Marker(data) : null,
                    Label = label,
                    HeaderLines = headerLines,
                    Shape = named ? ShapeKind.RoundedRectangle : !pixels && headerLines > 0 ? ShapeKind.Entity : data.Kind switch {
                        StateNodeKind.Choice => ShapeKind.Decision,
                        StateNodeKind.Fork => ShapeKind.ForkState,
                        StateNodeKind.Join => ShapeKind.JoinState,
                        _ => ShapeKind.RoundedRectangle,
                    },
                };
                if (!pixels && data.HasLabel && !ValidDiagramLabel(node.Label))
                    return document.FailOnce(data.Label, DiagnosticCode.InvalidLabelText);
            }

            if (data.Embedded > 0 && Row(row).Kind != SyntaxKind.StateComposite) {
                EmbeddedDiagramData block = document.Table<EmbeddedDiagramData>().Items[data.Embedded - 1];
                string title = block.Title.IsEmpty ? string.Empty : Decode(Text(block.Title));
                node.Shape = ShapeKind.RoundedRectangle;
                node.HeaderLines = 0;
                rich = null;
                if (pixels) {
                    node.Label = title;
                    node.Embedded = new(document, block, FillsFrames);
                }
                else if (!EmbeddedPicture.Cells(document, node, block, title, Width, Culture, Now)) {
                    return false;
                }
            }

            if (Row(row).Kind == SyntaxKind.StateComposite) {
                node.Shape = ShapeKind.Cluster;
                // Mermaid 13 runs a composite with no direction of its own from top to bottom, whichever way the diagram runs (diagram-state
                // layout/prepare.ts `groupDir`; 12's getDir did so too). A region takes its composite's.
                node.Direction = DirectionText(null);
                if (rich is { Body: { } body } styled) {
                    styled.Header!.AddRange(body);
                    rich = styled with { Body = null };
                    node.HeaderLines = 0;
                }
                _groups = true;
                if (!GroupDepth(row, maxDepth))
                    return false;
            }

            node.SourceSpan = Row(row).Span;
            graphIndex[row] = _nodes.Count;
            if (rich is { } labelRuns)
                (_richLabels ??= []).Add(labelRuns);
            _nodes.Add(node);
            return true;
        }

        /// <summary>A start or end's name: the state it is in, and which of the two it is (diagram-state parser/names.ts <c>keyOf</c>).</summary>
        private AstName? Marker(in StateNodeData data) => !AstNames.On ? null
            : data.Scope == _diagram || _nodes[graphIndex[data.Scope]] is not { } scope ? new("n:", data.Kind == StateNodeKind.Final ? "[*]end" : "[*]start")
            : new("n:", scope.Ast?.Name ?? scope.Id, data.Kind == StateNodeKind.Final ? "/[*]end" : "/[*]start");

        private bool PixelLabel(in StateNodeData state, int maximum, out string label, out int headerLines, out PixelRichLabel? rich) {
            SideTable<StateLabelData> labels = document.Table<StateLabelData>();
            StateLabelData first = labels.Items[state.FirstLabel - 1];
            headerLines = 0;
            rich = null;
            if (first.Next == 0) {
                (label, List<PixelTextLine>? runs) = Entry(first);
                if (runs is not null)
                    rich = new(_nodes.Count, runs, null);
                // A label of invisible characters alone, as `#nbsp;`, is read as empty but keeps its line; one of an empty markdown string has none.
                if (label.Length == 0 && !Text(first.Text).Trim("` \t").IsEmpty)
                    label = "\u00A0";
                return PixelLabelValid(label, first.Text, maximum);
            }
            int capacity = 0;
            bool markdown = false;
            for (int current = state.FirstLabel; current > 0; current = labels.Items[current - 1].Next) {
                capacity += labels.Items[current - 1].Text.Length + 1;
                StateLabelData entry = labels.Items[current - 1];
                markdown |= MermaidLabelText.NeedsMarkup(Text(entry.Text), entry.Markdown || _markdown);
            }
            if (markdown)
                return RichPixelLabel(state.FirstLabel, maximum, capacity, out label, out headerLines, out rich);
            var joined = new StringBuilder(Math.Min(capacity, maximum));
            for (int current = state.FirstLabel; current > 0; current = labels.Items[current - 1].Next) {
                StateLabelData entry = labels.Items[current - 1];
                ReadOnlySpan<char> value = Text(entry.Text).Trim();
                if (value.ContainsAny('\\', '\n') || value.StartsWith("fa:fa-"))
                    value = Entry(entry).Text;
                int separator = current == state.FirstLabel ? 0 : 1;
                if (value.Length > maximum - joined.Length - separator) {
                    label = string.Empty;
                    return document.FailOnce(entry.Text, DiagnosticCode.TextTooLong, Cap.Length(maximum, "A label", pixels));
                }
                if (!PixelLabelValid(value, entry.Text, maximum)) {
                    label = string.Empty;
                    return false;
                }
                if (current == state.FirstLabel) {
                    headerLines = 1;
                    foreach (char character in value) {
                        if (character == '\n')
                            headerLines++;
                    }
                }
                else {
                    joined.Append('\n');
                }

                joined.Append(value);
            }
            label = joined.ToString();
            return true;
        }

        /// <summary>
        /// A state with several descriptions, in cells as in pixels and as Mermaid 13 draws it: the first is the header, the rest
        /// below the rule, one per line.
        /// </summary>
        private string CellDescriptions(int first, out int headerLines) {
            SideTable<StateLabelData> labels = document.Table<StateLabelData>();
            var joined = new StringBuilder();
            headerLines = 0;
            for (int current = first; current > 0; current = labels.Items[current - 1].Next) {
                string value = Entry(labels.Items[current - 1]).Text.Trim();
                if (current == first)
                    headerLines = value.AsSpan().Count('\n') + 1;
                else
                    joined.Append('\n');
                joined.Append(value);
            }
            return joined.ToString();
        }

        /// <summary>A state's name or description, without its blank lines, as Mermaid 13 reads one.</summary>
        private MermaidLabelText Entry(in StateLabelData entry) {
            ReadOnlySpan<char> text = Text(entry.Text);
            return WithoutBlankLines(MermaidLabelText.ReadText(document, entry.Text, AgentflowLabelLines.Read(entry.Markdown ? text.Trim()[1..^1] : text), _markdown, markdownString: entry.Markdown));
        }

        /// <summary>A label whose escaped line breaks are breaks only now that it is read.</summary>
        private static MermaidLabelText WithoutBlankLines(in MermaidLabelText read) =>
            read.Runs is null && read.Text.Contains('\n') ? read with { Text = AgentflowLabelLines.ReadDecoded(read.Text, default) } : read;

        private bool RichPixelLabel(int first, int maximum, int capacity, out string label, out int headerLines, out PixelRichLabel? rich) {
            SideTable<StateLabelData> labels = document.Table<StateLabelData>();
            var joined = new StringBuilder(Math.Min(capacity, maximum));
            List<PixelTextLine>? header = null, body = null;
            headerLines = 0;
            rich = null;
            bool styled = false;
            for (int current = first; current > 0; current = labels.Items[current - 1].Next) {
                StateLabelData entry = labels.Items[current - 1];
                (string plain, List<PixelTextLine>? runs) = Entry(entry);
                // As in `PixelLabel`: invisible characters alone keep their line, an empty markdown string has none.
                if (plain.Length == 0 && !Text(entry.Text).Trim("` \t").IsEmpty)
                    (plain, runs) = ("\u00A0", null);
                int separator = current == first ? 0 : 1;
                if (plain.Length > maximum - joined.Length - separator) {
                    label = string.Empty;
                    return document.FailOnce(entry.Text, DiagnosticCode.TextTooLong, Cap.Length(maximum, "A label", pixels));
                }
                if (!PixelLabelValid(plain, entry.Text, maximum)) {
                    label = string.Empty;
                    return false;
                }
                styled |= runs is not null;
                if (runs is null) {
                    runs = [];
                    foreach (Range line in plain.AsSpan().Split('\n'))
                        runs.Add(new([new PixelTextRun(line.Start.Value == 0 && line.End.Value == plain.Length ? plain : plain[line])]));
                }
                if (current == first) {
                    header = runs;
                    headerLines = runs.Count;
                }
                else {
                    joined.Append('\n');
                    if (body is null)
                        body = runs;
                    else
                        body.AddRange(runs);
                }
                joined.Append(plain);
            }
            label = joined.ToString();
            if (styled)
                rich = new(_nodes.Count, header!, body);
            return true;
        }

        internal bool Region(int row, int maxNodes, int maxDepth) {
            if (Data<StateRegionData>(row).Joined)
                return true;
            if (!NodeRoom(_regions, Row(row).Span, maxNodes, "regions") || (pixels && !GroupDepth(row, maxDepth)))
                return false;
            _regions++;
            graphIndex[row] = _nodes.Count;
            _nodes.Add(new Node("$region" + _nodes.Count.ToString(CultureInfo.InvariantCulture)) { Shape = ShapeKind.Cluster, Label = string.Empty, Region = true, Ast = AstNames.On && _nodes[graphIndex[Row(row).Parent]] is var split ? new("r:", split.Ast?.Name ?? split.Id, "#", AstName.Counted) : null });
            _groups = true;
            return true;
        }

        internal bool Transition(int row, int maxEdges, int maxLabelLength) {
            ref StateTransitionData data = ref Data<StateTransitionData>(row);
            if (_edges.Count >= maxEdges)
                return document.FailOnce(data.Operator, DiagnosticCode.TooManyEdges, Cap.Edges(maxEdges, "transitions", pixels));
            (string label, List<PixelTextLine>? runs) = data.Label.IsEmpty ? new(string.Empty, null) : WithoutBlankLines(MermaidLabelText.ReadText(document, data.Label, Text(data.Label), _markdown));
            if (pixels && !PixelLabelValid(label, data.Label, maxLabelLength))
                return false;
            if (!pixels && !ValidDiagramLabel(label, literal: true))
                return document.FailOnce(data.Label, DiagnosticCode.InvalidLabelText);
            if (runs is not null)
                (_richEdges ??= []).Add(new(~_edges.Count, runs, null));
            _edges.Add(new(graphIndex[data.From], graphIndex[data.To], label, true, false) { SourceSpan = Row(row).Span });
            return true;
        }

        /// <summary>Every label written is checked, including ones a later declaration replaces.</summary>
        internal bool Declaration(int row) {
            if (pixels)
                return true;
            ref StateDeclarationData data = ref Data<StateDeclarationData>(row);
            if (data.Label.IsEmpty && !(Row(row).Kind == SyntaxKind.StateDescription))
                return true;
            return ValidDiagramLabel(Decode(Text(data.Label))) || document.FailOnce(data.Label, DiagnosticCode.InvalidLabelText);
        }

        internal bool Note(int row, int maxNodes, int maxLabelLength) {
            ref StateNoteData data = ref Data<StateNoteData>(row);
            if (!data.Id.IsEmpty)
                return true;
            if (!pixels && _notes.Count == MaxNotes)
                return document.FailOnce(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Nodes(MaxNotes, "notes", host: false));
            if (pixels && !NodeRoom(_notes.Count, Row(row).Span, maxNodes, "notes"))
                return false;
            MermaidLabelText read;
            if (!data.Block) {
                read = MermaidLabelText.ReadText(document, data.Text, Text(data.Text), _markdown);
            }
            else {
                // Block notes join their trimmed, non-empty lines with '\n'.
                var builder = new StringBuilder();
                ReadOnlySpan<char> lines = Text(data.Text);
                foreach (Range range in lines.SplitAny('\r', '\n')) {
                    ReadOnlySpan<char> line = lines[range].Trim();
                    if (line.IsEmpty)
                        continue;
                    if (!pixels && builder.Length + line.Length > MaxNoteLength)
                        return document.FailOnce(data.Text, DiagnosticCode.LabelTooLong, Cap.Length(MaxNoteLength, "A note", host: false));
                    if (builder.Length > 0)
                        builder.Append('\n');
                    builder.Append(line);
                }

                read = MermaidLabelText.ReadText(document, data.Text, builder.ToString(), _markdown);
            }
            string text = read.Text;

            if (pixels && !PixelLabelValid(text, data.Text, maxLabelLength))
                return false;
            // Mermaid 13 reads notes as markdown, as it does state labels.
            _notes.Add(new(Text(data.Target).ToString(), text, data.Left) { SourceSpan = Row(row).Span, Runs = pixels ? read.Runs : null });
            return true;
        }

        private void Direction(int row) {
            ref StateDirectionData data = ref Data<StateDirectionData>(row);
            if (data.Scope == _diagram)
                _direction = data.Direction;
            else
                _nodes[graphIndex[data.Scope]].Direction = DirectionText(data.Direction);
        }

        private static string DirectionText(DiagramDirection? direction) => direction is { } written ? DiagramDirections.Keyword(written) : "TD";

        internal bool Style(int row, int maximum) {
            _styles ??= new(pixels, hostEntries: pixels ? maximum : null);
            // The registry reads one line with the keyword as it is usually written, and Mermaid drops the `;` after the last value.
            ref StyleStatementData data = ref Data<StyleStatementData>(row);
            string keyword = Row(row).Kind switch { SyntaxKind.StyleClassDefinition => "classDef ", SyntaxKind.StyleStatement => "style ", _ => "class " };
            ReadOnlySpan<char> statement = document.Text(Row(row).Span);
            if (!statement.StartsWith(keyword, StringComparison.Ordinal) || statement.Contains("%%", StringComparison.Ordinal))
                statement = string.Concat(keyword, document.Text(data.Targets), " ", Text(data.Value));
            statement = statement.TrimEnd(';');
            // On the text path a style Mermaid 13's text cannot read costs only that style.
            return (pixels ? _styles.Parse(statement) : TextDrops.Style(document, _styles, Row(row).Span, statement, "state styles"))
                || document.FailOnce(Row(row).Span, _styles.LimitExceeded ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, _styles.Over);
        }

        /// <summary>Cell mode retains <c>click</c> without pixel interaction metadata.</summary>
        internal bool NotRendered(int row) {
            document.Report(DiagnosticSeverity.Info, Row(row).Span, DiagnosticCode.NotRendered);
            return true;
        }

        internal bool ClassRef(int row, int maximum) {
            int owner = new StyleClassReference(new SyntaxNode(document, row)).Owner.Index;
            if (Data<StateNodeData>(owner).Undrawn)
                return true;
            _styles ??= new(pixels, hostEntries: pixels ? maximum : null);
            return _styles.AddClass(_nodes[graphIndex[owner]].Id, document.Text(Row(row).Span)) || document.FailOnce(Row(row).Span, DiagnosticCode.StyleLimitExceeded, _styles.Over);
        }

        /// <summary>What both layouts need after the last row, while the row map is rented.</summary>
        internal bool Finish() {
            if (!pixels && _nodes.Count == 0)
                return document.FailOnce(_keyword, DiagnosticCode.EmptyDiagram);
            for (int row = 1; row < document.NodeCount; row++) {
                // Only here: a direction before the first `--` is that region's, whose row comes after it.
                if (Row(row).Kind == SyntaxKind.StateDirection) {
                    Direction(row);
                }
                else if (Row(row).Kind == SyntaxKind.StateRegion ? !Data<StateRegionData>(row).Joined
                    : Row(row).Kind is SyntaxKind.StateNode or SyntaxKind.StateComposite && !Data<StateNodeData>(row).Undrawn) {
                    int parent = Row(row).Parent;
                    _nodes[graphIndex[row]].Parent = Row(parent).Kind is SyntaxKind.StateComposite or SyntaxKind.StateRegion ? graphIndex[parent] : -1;
                    // A composite split into regions: on the cell path its regions' dividers run up to its title.
                    if (Row(row).Kind == SyntaxKind.StateRegion && _nodes[graphIndex[row]].Parent >= 0)
                        _nodes[graphIndex[parent]].Split = true;
                }
            }

            if (_groups) {
                foreach (Edge edge in _edges) {
                    if (edge.From != edge.To) {
                        InheritDirection(edge.From, edge.To);
                        InheritDirection(edge.To, edge.From);
                    }
                }
            }

            if (_styles is not null) {
                foreach (Node node in _nodes) {
                    SceneStyle authored = _styles.Resolve(node.Id);
                    node.Style = node.Style.Merge(authored);
                }
            }
            return true;
        }

        /// <summary>
        /// Takes the direction from the groups of <paramref name="node"/> that a transition to <paramref name="other"/> leaves: a
        /// group a transition crosses runs the way its parent does (diagram-state layout/prepare.ts `crossed`).
        /// </summary>
        private void InheritDirection(int node, int other) {
            for (int group = _nodes[node].Parent; group >= 0; group = _nodes[group].Parent) {
                for (int up = _nodes[other].Parent; up >= 0; up = _nodes[up].Parent) {
                    if (up == group)
                        return;
                }
                _nodes[group].Direction = null;
            }
        }

        /// <summary>Mermaid 13's text <c>wrapWidth</c> (core layout/units.ts, the cell profile): where a note's text wraps.</summary>
        private const short NoteWrap = 25;

        internal bool Layout(int width, out TextScene? scene) {
            // Mermaid 13 lays a note out as a box of its state's scope, joined by a dotted line from the state (`right of`) or to
            // it (`left of`), in the cell drawing as in pixels (diagram-state layout/prepare.ts, `scopes`): its line takes a
            // place in the ranks like any other, instead of running round the drawing to a column beside it.
            scene = null;
            if (!MermaidLimits.FitsCellLayout(document, _nodes.Count + _notes.Count))
                return false;
            int states = _nodes.Count, transitions = _edges.Count;
            try {
                for (int i = 0; i < _notes.Count; i++) {
                    Note note = _notes[i];
                    int target = 0;
                    while (target < states && _nodes[target].Id != note.Target)
                        target++;
                    if (target == states || !ValidDiagramLabel(note.Text, literal: true))
                        return document.FailOnce(_keyword, DiagnosticCode.LayoutFailed);
                    int index = _nodes.Count;
                    _nodes.Add(new Node(NoteLayout.NotePrefix + i.ToString(CultureInfo.InvariantCulture)) {
                        Label = note.Text,
                        Parent = _nodes[target].Parent,
                        WrapWidth = NoteWrap,
                        SourceSpan = note.SourceSpan,
                        Style = new() { Stroke = TextColor.Of(0xb9a557), Fill = TextColor.Of(0x443a26), Color = TextColor.Of(0xffffe0) }
                    });
                    _edges.Add(note.Left ? new(index, target, string.Empty, false, true) : new(target, index, string.Empty, false, true));
                }
                bool laidOut = _groups
                    ? ArrangeCompound(_nodes, _edges, DirectionText(_direction).AsMemory(), document.SourceMemory, width, out scene)
                    : GraphLayout.Arrange(_nodes, _edges, DirectionText(_direction).AsMemory(), document.SourceMemory, width, out scene);
                return laidOut || document.FailOnce(_keyword, DiagnosticCode.LayoutFailed);
            }
            finally {
                _nodes.RemoveRange(states, _nodes.Count - states);
                _edges.RemoveRange(transitions, _edges.Count - transitions);
            }
        }

        internal PixelGraph? Arrange(in LayoutSettings options) {
            (float? WrappingWidth, float? MinNodeWidth, float? NodeSpacing, float? RankSpacing, ThemeReader.CurveSetting Curve) geometry = StateConfiguration.StateGeometry(document);
            if (geometry.MinNodeWidth is float minimum) {
                float padding = options.Font.Size;
                foreach (Node node in _nodes) {
                    if (node.Shape == ShapeKind.RoundedRectangle)
                        node.MinPixelWidth = minimum + padding;
                }
            }
            // Mermaid 13's state ink is one rule table for every family (diagram-state theme/table.ts).
            if (options.Theme is null && _styles is not null) {
                foreach (Node node in _nodes) {
                    if (_styles.Resolve(node.Id) is { Color.IsDefault: true } plain && PixelChart.Ground(plain.Fill, 0xffffff, out int ground))
                        node.Style = node.Style with { Color = TextColor.Of(PixelChart.ReadableContrast(ground)) };
                }
            }
            if (options.Theme is { } modern) {
                if (_styles is not null) {
                    // The theme's text stays on an author's fill it reads on (diagram-state render/paint.ts, theme.ink).
                    foreach (Node node in _nodes) {
                        if (_styles.Resolve(node.Id) is { Color.IsDefault: true, Fill.IsDefault: false } filled)
                            node.Style = node.Style with { Color = PixelClusters.Ink(filled, modern).Color };
                    }
                }
                foreach (Node node in _nodes) {
                    if (node.Shape == ShapeKind.Cluster && !node.Region && (_styles?.Resolve(node.Id) ?? default) is { Color.IsDefault: true } authored)
                        node.Style = node.Style with { Color = PixelClusters.TitleInk(authored, modern).Color };
                }
            }
            // The indigo family draws a composite in the box colours, not a palette's (diagram-state theme/table.ts indigo,
            // stateCompositePalette false); the classic and redux ones keep theirs. Its body is the canvas, and #f9f9fb in a
            // composite nested in an odd number of others (altBackground); the dark theme draws every body #16141f (the redux
            // family's values beneath indigo).
            // A redux or neo theme without an item palette draws them alike: the body is the canvas, the outline the box border.
            if (options.Theme is ({ ReduxColorSlots: true } or { MonochromeSlots: true }) and { } theme) {
                bool dark = theme.IsDark == true;
                foreach (Node node in _nodes) {
                    if (node.Shape == ShapeKind.Cluster && !node.Region) {
                        int depth = 0;
                        for (int parent = node.Parent; parent >= 0; parent = _nodes[parent].Parent) {
                            if (_nodes[parent].Shape == ShapeKind.Cluster && !_nodes[parent].Region)
                                depth++;
                        }
                        // The neo family's own values: the canvas, #f0f0f0 or #404040 nested (D189).
                        int body = theme.Tokens.Family == ThemeFamily.Neo ? depth % 2 == 0 ? theme.Background.Rgb : dark ? StateThemeColors.NeoDarkAltComposite : StateThemeColors.NeoAltComposite
                            : theme.ClusterFill != theme.ModernDefaults.ClusterFill ? theme.ClusterFill.Rgb
                            : dark ? StateThemeColors.ModernDarkComposite : depth % 2 == 1 ? StateThemeColors.ModernAltComposite : theme.Background.Rgb;
                        // redux-color's composites take a palette slot (Palette below), which wins over a gradient.
                        int border = (theme.ClusterStroke == theme.ModernDefaults.ClusterStroke ? theme.NodeStroke : theme.ClusterStroke).Rgb;
                        SceneStyle defaults = new() {
                            Stroke = theme.ReduxColorSlots && theme.Tokens.Family == ThemeFamily.Redux ? TextColor.Of(border) : theme.OutlineColor(border),
                            Fill = TextColor.Of(body)
                        };
                        node.Style = defaults.Merge(node.Style);
                    }
                }
            }
            // The classic family draws a composite's body in the canvas (compositeBackground: canvasBkg), nestedBkg when nested in an
            // odd number of others, and its outline in nodeBorder (diagram-state theme/table.ts, render/render.ts drawComposite),
            // not in the flowchart's cluster colours.
            else if (options.Theme is { StateNestedFill: int nested, Tokens.Family: ThemeFamily.Classic } classic) {
                foreach (Node node in _nodes) {
                    if (node.Shape == ShapeKind.Cluster && !node.Region) {
                        int depth = 0;
                        for (int parent = node.Parent; parent >= 0; parent = _nodes[parent].Parent) {
                            if (_nodes[parent].Shape == ShapeKind.Cluster && !_nodes[parent].Region)
                                depth++;
                        }

                        SceneStyle defaults = new() { Stroke = classic.OutlineColor(classic.NodeStroke.Rgb), Fill = TextColor.Of(depth % 2 == 1 ? nested : classic.Background) };
                        node.Style = defaults.Merge(node.Style);
                    }
                }
            }
            LayoutSettings themed = options.Theme is { State: var roles } roleTheme ? Roles(roles, roleTheme, options) : options;
            if (themed.Theme is { } paletteTheme) {
                EmbedFrames(paletteTheme.State);
                themed = Palette(paletteTheme, themed);
                themed = Bands(themed.Theme!, themed);
            }
            LayoutSettings resolvedOptions = themed with {
                NodeSpacing = geometry.NodeSpacing ?? options.NodeSpacing,
                RankSpacing = geometry.RankSpacing ?? options.RankSpacing,
                GroupTitlePlace = FlowchartConfiguration.GroupTitlePosition(document, ThemeReader.Found.StateGroupTitlePosition, topOnly: true),
                TitleShift = ThemeReader.TitleShift(document),
                RootTitlePad = 8,
            };
            // The graph takes the labels of the nodes and then those of the edges.
            if (_richEdges is not null)
                (_richLabels ??= []).AddRange(_richEdges);
            var graph = PixelGraph.Arrange(_nodes, _edges, _notes, DirectionText(_direction), resolvedOptions, responsiveLayout: true, stateDiagram: true, stateWrappingWidth: geometry.WrappingWidth ?? (resolvedOptions.HasWrapWidth ? null : DefaultWrappingWidth), richLabels: _richLabels,
                routing: geometry.Curve.Curve is { } curve ? Parsing.Configuration.ThemeReader.Routing(curve) : EdgeRouting.Stepped);
            if (graph is null) {
                MermaidLimits.FailLayout(document, _keyword);
            }
            else {
                MermaidLimits.ReportSimplified(document, graph.Graph.Simplified);
                graph.Curve = geometry.Curve.Curve;
                graph.HopStyle = ThemeReader.GraphLineHops(document);
            }
            return graph;
        }

        /// <summary>
        /// An embedded diagram's frame takes <c>stateEmbedFrameBkg</c> where it is set, and the state's fill where it is
        /// <c>currentColor</c>; an author's class or style still wins, and a folded block keeps no fill (diagram-state
        /// render/render.ts paints, drawNode).
        /// </summary>
        private void EmbedFrames(in StateThemeColors roles) {
            if (roles.EmbedFrameFill is null && !roles.EmbedFrameCurrent)
                return;
            foreach (Node node in _nodes) {
                if (node.Embedded is not { Block.Folded: false } embedded)
                    continue;
                if (roles.EmbedFrameFill is int frame)
                    node.Style = node.Style.Merge(new SceneStyle { Fill = TextColor.Of(frame) }).Merge(_styles?.Resolve(node.Id) ?? default);
                else
                    node.Embedded = embedded with { FillsFrame = false };
            }
        }

        /// <summary>
        /// Mermaid 13 gives each composite the next slot of the theme's palette in declaration order where
        /// <c>stateCompositePalette</c> is on (diagram-state render/render.ts compositeSlots): its outline, inner frame and
        /// dividers take the slot's border, its title band the slot's fill where the palette has fills. A styled composite
        /// spends its slot unpainted. The default and dark themes turn it off and carry the Tailwind palette (specs/redux-color.ts;
        /// dark has no fills), redux-color and redux-dark-color leave it on; the classic family turns it on but has no palette, so an
        /// author's <c>true</c> matters under the default and dark themes alone. An author's <c>borderColorArray</c> is not read for state.
        /// </summary>
        private LayoutSettings Palette(DiagramTheme theme, in LayoutSettings options) {
            if (!theme.ReduxColorSlots || !(theme.State.CompositePalette ?? (theme.Tokens.Family == ThemeFamily.Redux)))
                return options;
            bool dark = theme.IsDark == true;
            Dictionary<string, (int? Band, int Stroke)> slots = new(StringComparer.Ordinal);
            int next = 0;
            foreach (Node node in _nodes) {
                if (node.Shape != ShapeKind.Cluster || node.Region)
                    continue;
                SceneStyle slot = DiagramTheme.ReduxNodeStyle(next++);
                if ((_styles?.Resolve(node.Id) ?? default) != default)
                    continue;
                int before = node.Style.Stroke.IsDefault || node.Style.Stroke == TextColor.GradientOutline ? theme.NodeStroke.Rgb : node.Style.Stroke.Rgb;
                slots[node.Id] = (dark ? theme.State.CompositeTitleFill ?? StateThemeColors.ModernDarkComposite : slot.Fill.Rgb, before);
                node.Style = node.Style with { Stroke = slot.Stroke };
            }
            return slots.Count == 0 ? options : options with { Theme = theme with { State = theme.State with { CompositeSlots = slots } } };
        }

        /// <summary>
        /// A composite's title band where no palette slot paints it (diagram-state render/render.ts drawComposite: the slot's fill,
        /// else compositeTitleBackground, with the author's <c>style</c> or <c>classDef</c> spread over it): an authored fill fills
        /// the band as it fills the body, and any other composite takes the theme's band, whatever outline the author gave it.
        /// </summary>
        private LayoutSettings Bands(DiagramTheme theme, in LayoutSettings options) {
            int? themeBand = theme.State.CompositeTitleFill
                ?? (theme.Tokens.Family == ThemeFamily.Indigo ? (theme.IsDark == true ? StateThemeColors.ModernDarkComposite : DiagramTheme.SharedDefault.NodeFill.Rgb)
                // Neo bands it in mainBkg, the redux family in its cluster fill (compositeTitleBackground).
                : theme.Tokens.Family == ThemeFamily.Neo ? theme.NodeFill.Rgb : theme.MonochromeSlots
                ? theme.IsDark == true && theme.ClusterFill == theme.ModernDefaults.ClusterFill ? StateThemeColors.ModernDarkComposite : theme.ClusterFill.Rgb
                : theme.StateNestedFill is not null && theme.Tokens.Family == ThemeFamily.Classic ? theme.NodeFill.Rgb : null);
            IReadOnlyDictionary<string, (int? Band, int Stroke)>? painted = theme.State.CompositeSlots;
            Dictionary<string, (int? Band, int Stroke)>? slots = null;
            foreach (Node node in _nodes) {
                if (node.Shape != ShapeKind.Cluster || node.Region || painted?.ContainsKey(node.Id) == true)
                    continue;
                SceneStyle authored = _styles?.Resolve(node.Id) ?? default;
                int? band = !authored.Fill.IsDefault ? node.Style.Fill.Paint : themeBand;
                if (band is null)
                    continue;
                slots ??= painted is null ? new(StringComparer.Ordinal) : new(painted, StringComparer.Ordinal);
                slots[node.Id] = (band, node.Style.Stroke.IsDefault || node.Style.Stroke == TextColor.GradientOutline ? theme.NodeStroke.Rgb : node.Style.Stroke.Paint);
            }
            return slots is null ? options : options with { Theme = theme with { State = theme.State with { CompositeSlots = slots } } };
        }

        /// <summary>
        /// Mermaid 13's state role variables the author wrote (diagram-state theme/table.ts, render/render.ts): stateBkg fills
        /// states, choices and end rings, stateLabelColor inks their text, a composite's body takes compositeBackground (or
        /// altBackground when nested in an odd number of composites), its title compositeTitleColor (stateLabelColor in the
        /// classic family) and its band compositeTitleBackground; transitionColor draws the lines and transitionLabelColor their
        /// text; stateChoiceRadius rounds a choice. An authored class or style still wins.
        /// </summary>
        private LayoutSettings Roles(StateThemeColors roles, DiagramTheme theme, in LayoutSettings options) {
            bool classic = theme.Tokens.Family == ThemeFamily.Classic;
            // The classic family labels a state in primaryTextColor and a composite like a state, not in titleColor (diagram-state
            // theme/table.ts). Where that ink does not read on the box or the title's band, the label takes the one that reads there.
            int? stateText = roles.StateText ?? (classic && theme.PrimaryText is int own && (roles.StateFill is not null || PixelChart.ContrastRatio(own, theme.NodeFill.Rgb) >= 4.5)
                ? PixelChart.ReadableOn(own, (roles.StateFill ?? theme.NodeFill).Rgb) : null);
            // stateEdgeLabelColor: the text colour where it reads on the label's ground, else black or white.
            int label = (roles.TransitionText ?? theme.EdgeLabelText ?? PixelChart.ReadableOn(theme.Text.Rgb, (theme.EdgeLabelBackground ?? theme.Background).Rgb)).Rgb;
            if (label != (theme.EdgeLabelText ?? theme.Text))
                theme = theme with { EdgeLabelText = label };
            // An arrowhead is arrowheadColor, on a line of any colour (render/render.ts markers).
            if (theme.Arrowhead is int head) {
                for (int i = 0; i < _edges.Count; i++)
                    _edges[i] = _edges[i] with { HeadColor = TextColor.Of(head) };
            }

            if (roles == default && stateText is null && !(classic && theme.PrimaryText is not null))
                return options with { Theme = theme };
            int? titleText = roles.CompositeTitleText ?? (!classic ? null : roles.StateText ?? (theme.PrimaryText is int title ? PixelChart.ReadableOn(title, (roles.CompositeTitleFill ?? theme.NodeFill).Rgb) : null));
            for (int i = 0; i < _nodes.Count; i++) {
                Node node = _nodes[i];
                SceneStyle role = default, authored = _styles?.Resolve(node.Id) ?? default;
                // On a fill of the author's own the theme's ink gives way to the one that reads there.
                bool themed = authored.Fill.IsDefault;
                if (node.Shape == ShapeKind.Cluster) {
                    if (node.Region)
                        continue;
                    int depth = 0;
                    for (int parent = node.Parent; parent >= 0; parent = _nodes[parent].Parent) {
                        if (_nodes[parent].Shape == ShapeKind.Cluster && !_nodes[parent].Region)
                            depth++;
                    }

                    role = new() { Fill = Ink(depth % 2 == 1 ? roles.AltFill : roles.CompositeFill), Color = Ink(themed ? titleText : roles.CompositeTitleText ?? (classic ? roles.StateText : null)) };
                }
                else if (node.Shape is ShapeKind.RoundedRectangle or ShapeKind.Decision or ShapeKind.FinalState) {
                    role = new() { Fill = Ink(roles.StateFill), Color = Ink(themed ? stateText : roles.StateText) };
                }

                if (role == default)
                    continue;
                node.Style = node.Style.Merge(role).Merge(authored);
            }
            if (roles.TransitionLine is int line) {
                for (int i = 0; i < _edges.Count; i++)
                    _edges[i] = _edges[i] with { Style = new SceneStyle { Stroke = TextColor.Of(line) }.Merge(_edges[i].Style), HeadColor = TextColor.Of(theme.Arrowhead ?? theme.Line) };
                // A note's line is drawn among the transitions, in their colour.
                for (int i = 0; i < _notes.Count; i++)
                    _notes[i] = _notes[i] with { Line = TextColor.Of(line) };
            }
            if (roles.ChoiceRadius is float radius)
                theme = theme with { Tokens = theme.Tokens with { StateChoiceRadius = radius } };
            return options with { Theme = theme };

            static TextColor Ink(int? rgb) {
                return rgb is int value ? TextColor.Of(value) : default;
            }
        }
    }
}
