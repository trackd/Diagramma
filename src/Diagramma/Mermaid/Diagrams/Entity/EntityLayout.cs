using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.InteropServices;
using Diagramma.Layout.Pixels;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Entity;

/// <summary>
/// Entity relationship scene path: parse into a <see cref="MermaidDocument"/>, then <see cref="Arranger"/> turns the rows into the shared
/// graph layout. Rows are walked in creation order; an alias written in any statement replaces the label, and attributes are
/// appended last. Renderer limits are 3xx diagnostics.
/// </summary>
internal static class EntityLayout {
    // Tighter than Mermaid 13's limits (deliberate-differences.json, "Size limits"). The cell path and the grid and swimlane
    // engines keep 2,000 entities and 2,000 relationships: at 10,000 with 5,000, grid takes 6 s and swimlane over 40 s. The
    // layered, tidy-tree and compass engines take Mermaid's 10,000 entities, and compass its 5,000 relationships too; with 5,000
    // random ones layered takes 1.8 s and tidy-tree over 3 s, so layered keeps 4,000 (1.4 s) and tidy-tree 2,000.
    internal const int MaxLayoutNodes = 2000;
    internal const int MaxLayoutEdges = 2000;
    internal const int MaxLayeredEdges = 4000;

    /// <summary>The entities and relationships an ER diagram may have: on the cell path, or in pixels under <paramref name="engine"/>.</summary>
    internal static (int Nodes, int Edges) Caps(bool pixels, GraphEngine engine) => !pixels ? (MaxLayoutNodes, MaxLayoutEdges) : engine switch {
        GraphEngine.Default => (MermaidLimits.MaxNodes, MaxLayeredEdges),
        GraphEngine.Compass => (MermaidLimits.MaxNodes, MermaidLimits.MaxEdges),
        GraphEngine.TidyTree => (MermaidLimits.MaxNodes, MaxLayoutEdges),
        _ => (MaxLayoutNodes, MaxLayoutEdges),
    };
    internal const int MaxAttributes = 128;
    /// <summary>Mermaid 13's gap between entities on a rank when <c>er.nodeSpacing</c> is not set (diagram-er layout/size-keys.ts).</summary>
    private const float V12NodeGap = 40;
    /// <summary>Mermaid 13's <c>er.wrappingWidth</c> when unset (config-defaults.ts).</summary>
    private const float NameWrap = 120;

    internal static bool Arrange(MermaidDocument document, int availableWidth, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        return Read(document, false, out Arranger? layout) && layout.Layout(availableWidth, out scene);
    }

    /// <summary>Arranges a parsed diagram in pixels, from the same rows and with the same limits. Null when it cannot be drawn.</summary>
    internal static PixelGraph? Arrange(MermaidDocument document, in LayoutSettings options) =>
        Read(document, true, out Arranger? layout, options.Engine, options.MaxStyleEntries) ? layout.Arrange(options) : null;

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        scene = new PixelSceneBuilder(options.DrawnOnce);
        size = default;
        if (Arrange(document, options) is not { } graph)
            return false;
        using LayeredGraph layout = graph.Graph;
        size = graph.Draw(scene, caption);
        return true;
    }

    private static bool Read(MermaidDocument document, bool pixels, [NotNullWhen(true)] out Arranger? layout, GraphEngine engine = GraphEngine.Default,
        int maxStyles = MermaidLimits.MaxStyleEntries) {
        layout = null;
        int[] graphIndex = ArrayPool<int>.Shared.Rent(document.NodeCount);
        try {
            layout = new Arranger(document, graphIndex, pixels, Caps(pixels, engine), maxStyles);
            for (int row = 1; row < document.NodeCount; row++) {
                if (document.Row(row).Kind == SyntaxKind.EntitySubgraph && !layout.Subgraph(row))
                    return false;
            }

            layout.GroupParents();
            for (int row = 1; row < document.NodeCount; row++) {
                bool ok = document.Row(row).Kind switch {
                    SyntaxKind.EntityDiagram => layout.Diagram(row),
                    SyntaxKind.EntityNode => layout.Entity(row),
                    SyntaxKind.EntityDeclaration => layout.Declaration(row),
                    SyntaxKind.EntityField => layout.Attribute(row),
                    SyntaxKind.EntityRelationship => layout.Relationship(row),
                    SyntaxKind.EntityDirection => layout.Direction(row),
                    SyntaxKind.StyleClassDefinition or SyntaxKind.StyleClassAssignment or SyntaxKind.StyleStatement => layout.Style(row),
                    SyntaxKind.StyleClassReference => layout.ClassRef(row),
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

    private sealed class Arranger(MermaidDocument document, int[] graphIndex, bool pixels, (int Nodes, int Edges) caps, int maxStyles) {
        private readonly List<Node> _nodes = [];
        private readonly List<Edge> _edges = [];
        private readonly Dictionary<int, List<string>> _attributes = [];
        private readonly Dictionary<string, int> _groups = new(StringComparer.Ordinal);
        private int _subgraphs;
        private readonly HashSet<int> _aliased = [];
        private StyleRegistry? _styles;
        private string _direction = "TD";
        private SourceSpan _keyword;
        private Dictionary<int, List<PixelTextLine>>? _richLabels;
        /// <summary>Per entity, the styled cells of each attribute row (null for a plain row).</summary>
        private Dictionary<int, List<List<PixelTextRun>?[]?>>? _cellRuns;
        /// <summary>Per entity, in pixels, each attribute's cells as Mermaid 13 draws them: type, name, keys and comment.</summary>
        private readonly Dictionary<int, List<string[]>> _tables = [];
        /// <summary>Mermaid reads every label of this type as markdown: names, bare or quoted, and each cell of an attribute too.</summary>
        private readonly bool _markdown = MermaidLabelText.MarkdownAlwaysOn(document, "er", byDefault: true);

        private MermaidLabelText Label(SourceSpan span) => _markdown ? MermaidLabelText.ReadMarkdown(document, span)
            : pixels ? MermaidLabelText.Read(document, span, false) : new(Decode(document.Text(span)), null);

        private ref SyntaxRow Row(int row) => ref document.Row(row);
        private ref T Data<T>(int row) where T : struct => ref document.Table<T>().Items[document.Row(row).Payload];

        internal bool Diagram(int row) {
            _keyword = Data<EntityDiagramData>(row).Keyword;
            return true;
        }

        /// <summary>The name <c>data-ast</c> has where the entity's own is not what is written, as with a style in it.</summary>
        private static AstName? Written(ReadOnlySpan<char> text, string name) {
            if (text is ['"', .. var quoted, '"'])
                text = quoted;
            return text.SequenceEqual(name) ? null : new("n:", text.ToString());
        }

        internal bool Entity(int row) {
            SourceSpan span = Data<EntityNodeData>(row).Name;
            // Mermaid 13 counts the entities alone (diagram-er parser/model.ts); the subgraphs have as much room again.
            if (_nodes.Count - _subgraphs >= caps.Nodes)
                return document.FailOnce(span, DiagnosticCode.TooManyNodes, Cap.Nodes(caps.Nodes, "entities", host: false));
            // The name as a key; the label it draws is read below.
            MermaidLabelText parsed = pixels ? MermaidLabelText.Read(document, span, false, warn: !_markdown) : default;
            string name = pixels ? parsed.Text : Decode(document.Text(span));
            if (_groups.TryGetValue(name, out int group)) {
                graphIndex[row] = group;
                return true;
            }
            if (name.Length == 0 || !ValidDiagramLabel(name))
                return document.Fail(span, DiagnosticCode.InvalidLabelText);
            string label = name;
            if (_markdown) {
                parsed = Label(span);
                label = parsed.Text;
                if (!ValidDiagramLabel(label))
                    return document.Fail(span, DiagnosticCode.InvalidLabelText);
            }
            graphIndex[row] = _nodes.Count;
            int parent = Row(row).Parent;
            _nodes.Add(new Node(name) {
                Label = label,
                Shape = ShapeKind.Entity,
                SourceSpan = Row(row).Span,
                Ast = AstNames.On ? Written(document.Text(span), name) : null,
                Parent = Row(parent).Kind == SyntaxKind.EntitySubgraph ? graphIndex[parent] : -1
            });
            if (parsed.Runs is { } runs)
                (_richLabels ??= [])[graphIndex[row]] = runs;
            return true;
        }

        private bool Alias(in EntityReference reference) {
            if (!reference.HasAlias)
                return true;
            MermaidLabelText parsed = Label(reference.Alias);
            string alias = parsed.Text;
            if (alias.Length == 0 || !_aliased.Add(graphIndex[reference.Row]))
                return true;
            if (!ValidDiagramLabel(alias))
                return document.Fail(reference.Alias, DiagnosticCode.InvalidLabelText);
            _nodes[graphIndex[reference.Row]].Label = alias;
            if (parsed.Runs is { } runs)
                (_richLabels ??= [])[graphIndex[reference.Row]] = runs;
            else
                _richLabels?.Remove(graphIndex[reference.Row]);
            return true;
        }

        internal bool Declaration(int row) => Alias(Data<EntityDeclarationData>(row).Entity);

        internal bool Subgraph(int row) {
            if (_subgraphs++ >= caps.Nodes)
                return document.FailOnce(Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(caps.Nodes, "subgraphs", host: false));
            EntitySubgraphData data = Data<EntitySubgraphData>(row);
            string name = document.Text(data.Name).ToString();
            MermaidLabelText parsed;
            if (data.TitleNames > 1) {
                // A title of several names is read as one text, without the quotes of each.
                string joined = document.Text(data.Title).ToString().Replace("\"", "", StringComparison.Ordinal);
                parsed = _markdown ? MermaidLabelText.ReadDecoded(document, data.Title, joined, true) : new(Decode(joined), null);
            }
            else {
                parsed = data.Title == data.Name && !_markdown ? new(Decode(document.Text(data.Title)), null) : Label(data.Title);
            }

            string title = parsed.Text;
            if (!ValidDiagramLabel(title))
                return document.Fail(data.Title, DiagnosticCode.InvalidLabelText);
            graphIndex[row] = _nodes.Count;
            _groups[name] = _nodes.Count;
            if (parsed.Runs is { } runs)
                (_richLabels ??= [])[_nodes.Count] = runs;
            _nodes.Add(new Node(name) { Label = title, Shape = ShapeKind.Cluster, SourceSpan = Row(row).Span });
            return true;
        }

        internal void GroupParents() {
            for (int row = 1; row < document.NodeCount; row++) {
                if (Row(row).Kind != SyntaxKind.EntitySubgraph)
                    continue;
                int parent = Row(row).Parent;
                if (Row(parent).Kind == SyntaxKind.EntitySubgraph)
                    _nodes[graphIndex[row]].Parent = graphIndex[parent];
            }
        }

        internal bool Attribute(int row) {
            // A stackalloc here would have this method, which loops, fully optimised on a cold start.
            Buffer256<char> unquoted = default;
            SourceSpan written = Row(row).Span, comment = Data<EntityFieldData>(row).Comment;
            bool markdown = !comment.IsEmpty && Marks(comment);
            if (markdown)
                written = SourceSpan.FromBounds(written.Start, comment.Start - 1);
            ref EntityFieldData field = ref Data<EntityFieldData>(row);
            string text = _markdown && !field.Name.IsEmpty && (Marked(field.Type) || Marked(field.Name))
                ? Cells(written, field)
                : Decode(Unquoted(written, field, unquoted));
            if (markdown)
                text = string.Concat(text, " \"", Label(comment).Text, "\"");
            // Each line of the label is an attribute row, so a broken comment stays on its row's line.
            if (text.AsSpan().ContainsAny('\n', '\r') || (document.Text(Data<EntityFieldData>(row).Type).EndsWith('?') && text.Contains("  ", StringComparison.Ordinal)))
                text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            // Mermaid 13 draws a type's generics as v12's parseGenericTypes wrote them: `List~T~` is `List<T>`.
            string type = TypeCell(field.Type);
            if (type.Contains('<') && text.StartsWith(Raw(field.Type), StringComparison.Ordinal))
                text = string.Concat(type, text.AsSpan(type.Length));
            Comparison.MemberNote note = default;
            bool noted = document.MemberNotes?.TryGetValue(Row(row).Span.Start, out note) == true;
            text += note.Text;
            if (!ValidDiagramLabel(text))
                return document.Fail(Row(row).Span, DiagnosticCode.InvalidLabelText);
            int entity = graphIndex[Data<EntityFieldData>(row).Entity];
            if (!_attributes.TryGetValue(entity, out List<string>? values))
                _attributes[entity] = values = [];
            if (values.Count == MaxAttributes)
                return document.Fail(Row(row).Span, DiagnosticCode.TooManyStatements, Cap.Nodes(MaxAttributes, "attributes of an entity", host: false));
            if (!_tables.TryGetValue(entity, out List<string[]>? table))
                _tables[entity] = table = [];
            string[] shown = [type, field.Name.IsEmpty ? string.Empty : CellText(field.Name), Keys(field.Keys), comment.IsEmpty ? string.Empty : CommentCell(comment)];
            table.Add(shown);
            if (pixels) {
                List<PixelTextRun>?[]? cells = _markdown || Marks(field.Type) || Marks(field.Name) || Marks(comment) ? StyledCells(field, comment) : null;
                if (noted)
                    cells = Noted(cells, shown, note);
                if (cells is not null) {
                    _cellRuns ??= [];
                    if (!_cellRuns.TryGetValue(entity, out List<List<PixelTextRun>?[]?>? rows))
                        _cellRuns[entity] = rows = [];
                    while (rows.Count < values.Count)
                        rows.Add(null);
                    rows.Add(cells);
                }
            }
            if (noted)
                shown[3] = string.Concat(shown[3], shown[3].Length > 0 ? note.Text : note.Text.AsSpan(1));
            values.Add(text);
            return true;
        }

        /// <summary>The cells of a field in a comparison, each with the mark of what happened to it, and the words behind the last.</summary>
        private static List<PixelTextRun>?[] Noted(List<PixelTextRun>?[]? cells, string[] shown, in Comparison.MemberNote note) {
            cells ??= new List<PixelTextRun>?[shown.Length];
            for (int i = 0; i < shown.Length; i++) {
                List<PixelTextRun> runs = cells[i] ??= shown[i].Length > 0 ? [new(shown[i])] : [];
                if (i == 3)
                    runs.Add(new(shown[i].Length > 0 ? note.Text : note.Text[1..]));
                foreach (ref PixelTextRun run in CollectionsMarshal.AsSpan(runs))
                    run = run with { Decoration = run.Decoration | note.Mark };
                if (runs.Count == 0)
                    cells[i] = null;
            }
            return cells;
        }

        /// <summary>A cell as drawn, before generics: read as markdown when er reads it so, its blanks and line breaks one space each.</summary>
        private string Raw(SourceSpan span) {
            string text = Marks(span) ? Label(span).Text : Decode(document.Text(span), quoted: MermaidLabelText.IsQuoted(document, span));
            return text.AsSpan().ContainsAny('\n', '\r') || text.Contains("  ", StringComparison.Ordinal)
                ? string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : text;
        }

        private string CellText(SourceSpan span) => Raw(span);

        /// <summary>
        /// A comment, the one cell that Mermaid 13 can break: in pixels its lines stay apart, and an empty one is dropped. In text a row
        /// has one line.
        /// </summary>
        private string CommentCell(SourceSpan span) {
            string text = pixels ? Marks(span) ? Label(span).Text : Decode(document.Text(span), quoted: MermaidLabelText.IsQuoted(document, span)) : Raw(span);
            return !text.AsSpan().ContainsAny('\n', '\r') ? Raw(span)
                : string.Join('\n', text.Split(['\n', '\r'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>
        /// The type cell, with its generics' brackets. Mermaid pairs the tildes of the type as written, so a tilde or comma that a
        /// character reference writes (`List#126;int#126;`) is text: the drawn type is formatted only when it holds the written ones.
        /// </summary>
        private string TypeCell(SourceSpan span) {
            string text = Raw(span);
            ReadOnlySpan<char> written = document.Text(span);
            return written.Contains('~') && text.AsSpan().Count('~') == written.Count('~') && text.AsSpan().Count(',') == written.Count(',')
                ? GenericTypes.Format(text) : text;
        }

        /// <summary>The keys as Mermaid 13 draws them: as written, joined by a comma alone (`PK,FK`).</summary>
        private string Keys(SourceSpan span) {
            if (span.IsEmpty)
                return string.Empty;
            string[] keys = document.Text(span).ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            return keys.Length == 1 ? keys[0] : string.Join(',', keys);
        }

        /// <summary>
        /// Mermaid 13 reads every cell of an attribute as markdown and draws its bold and italic text so: the runs of the type, the
        /// name, the keys (never styled) and the comment, or null when none of them is styled.
        /// </summary>
        private List<PixelTextRun>?[]? StyledCells(in EntityFieldData field, SourceSpan comment) {
            List<PixelTextRun>? type = Styled(field.Type), name = field.Name.IsEmpty ? null : Styled(field.Name);
            List<PixelTextRun>? note = comment.IsEmpty ? null : Styled(comment, "\n");
            if (type is not null && TypeCell(field.Type) is var generic && generic.Contains('<')) {
                // The brackets keep the text's length, so each run takes its slice of the formatted type.
                int at = 0;
                for (int i = 0; i < type.Count; i++) {
                    type[i] = type[i] with { Text = generic.Substring(at, Math.Min(type[i].Text.Length, generic.Length - at)) };
                    at += type[i].Text.Length;
                }
            }
            return type is null && name is null && note is null ? null : [type, name, null, note];
        }

        /// <summary>The runs of a cell that markdown styles, or null when it is drawn as plain text.</summary>
        private List<PixelTextRun>? Styled(SourceSpan span, string lineBreak = " ") {
            if (span.IsEmpty || !MermaidLabelText.NeedsMarkup(document.Text(span), true))
                return null;
            if (Label(span).Runs is not [{ Runs: var runs }, ..] lines)
                return null;
            // Only a comment keeps its breaks (CommentCell); those of another cell are blanks (Raw).
            for (int i = 1; i < lines.Count; i++) {
                if (lines[i].Runs.Count == 0)
                    continue;
                if (runs.Count > 0)
                    runs.Add(new(lineBreak));
                runs.AddRange(lines[i].Runs);
            }
            return runs.Exists(static run => run.Styled) ? runs : null;
        }

        /// <summary>
        /// Whether a cell is read for its marks: every one under <c>markdownAlwaysOn</c>, and else, in pixels, one with a tag, whose style
        /// Mermaid 13 draws either way, or a comment written as a markdown string (<c>"`…`"</c>).
        /// </summary>
        private bool Marks(SourceSpan span) => _markdown || (pixels && (document.Text(span).Contains('<') || document.Text(span) is ['`', _, .., '`']));

        /// <summary>Whether a type or name cell has text that markdown reads differently from its letters.</summary>
        private bool Marked(SourceSpan span) => MermaidLabelText.NeedsMarkup(document.Text(span), true);

        /// <summary>The type and name drawn as markdown, then the keys as written, each cell after one space.</summary>
        private string Cells(SourceSpan written, in EntityFieldData field) {
            string type = Label(field.Type).Text, name = Label(field.Name).Text;
            int after = field.Name.End < written.End && document.Text(written)[field.Name.End - written.Start] == '`' ? field.Name.End + 1 : field.Name.End;
            ReadOnlySpan<char> rest = after < written.End ? document.Text(SourceSpan.FromBounds(after, written.End)).Trim() : default;
            if (rest.IsEmpty)
                return string.Concat(type, " ", name);
            var writer = TextBufferWriter.Rent();
            try {
                writer.Write(type);
                writer.Write(' ');
                writer.Write(name);
                writer.Write(' ');
                writer.Write(rest);
                return writer.ToString();
            }
            finally {
                TextBufferWriter.Return(writer);
            }
        }

        /// <summary>The attribute as written, less the backticks Mermaid takes off a quoted type or name.</summary>
        private ReadOnlySpan<char> Unquoted(SourceSpan span, in EntityFieldData field, Span<char> scratch) {
            ReadOnlySpan<char> text = document.Text(span);
            if (!text.Contains('`'))
                return text;
            Span<char> buffer = text.Length <= scratch.Length ? scratch : new char[text.Length];
            int length = 0;
            for (int index = 0; index < text.Length; index++) {
                int at = span.Start + index;
                if (text[index] == '`' && (at == field.Type.Start - 1 || at == field.Type.End || at == field.Name.Start - 1 || at == field.Name.End))
                    continue;
                buffer[length++] = text[index];
            }
            return buffer[..length];
        }

        internal bool Relationship(int row) {
            ref EntityRelationshipData data = ref Data<EntityRelationshipData>(row);
            if (!Alias(data.From) || !Alias(data.To))
                return false;
            if (_edges.Count == caps.Edges)
                return document.FailOnce(data.Operator, DiagnosticCode.TooManyEdges, Cap.Edges(caps.Edges, "relationships", host: false));
            MermaidLabelText parsed = Label(data.Label);
            string label = parsed.Text;
            if (!ValidDiagramLabel(label))
                return document.Fail(data.Label, DiagnosticCode.InvalidLabelText);
            if (parsed.Runs is { } runs)
                (_richLabels ??= [])[~_edges.Count] = runs;
            _edges.Add(new(graphIndex[data.From.Row], graphIndex[data.To.Row], label, false, !data.Identifying, Relation: RelationKind.EntityRelationship,
                FromCardinality: Cardinality(data.FromCardinality), ToCardinality: Cardinality(data.ToCardinality)) { SourceSpan = Row(row).Span });
            return true;
        }

        private static EdgeCardinality Cardinality(EntityCardinality cardinality) => cardinality switch {
            EntityCardinality.ZeroOrOne => EdgeCardinality.ZeroOrOne,
            EntityCardinality.ZeroOrMore => EdgeCardinality.ZeroOrMore,
            EntityCardinality.OneOrMore => EdgeCardinality.OneOrMore,
            EntityCardinality.Parent => EdgeCardinality.Parent,
            _ => EdgeCardinality.ExactlyOne,
        };

        internal bool Direction(int row) {
            string direction = DiagramDirections.Keyword(Data<EntityDirectionData>(row).Direction);
            int parent = Row(row).Parent;
            if (Row(parent).Kind == SyntaxKind.EntitySubgraph)
                _nodes[graphIndex[parent]].Direction = direction;
            else
                _direction = direction;
            return true;
        }

        // On the text path a style Mermaid 13's text cannot read costs only that style.
        internal bool Style(int row) => (pixels ? (_styles ??= Registry()).Parse(Canonical(row))
            : TextDrops.Style(document, _styles ??= Registry(), Row(row).Span, Canonical(row), "colours and styles (style, classDef, class)"))
            || document.Fail(Row(row).Span, _styles!.LimitExceeded ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, _styles.Over);

        private StyleRegistry Registry() => new(pixels, hostEntries: pixels ? maxStyles : null);

        /// <summary>The style statement as <see cref="StyleRegistry.Parse"/> reads one: a keyword may have any case, and a name more than an identifier's characters.</summary>
        private ReadOnlySpan<char> Canonical(int row) {
            StyleStatementData data = Data<StyleStatementData>(row);
            string keyword = Row(row).Kind switch {
                SyntaxKind.StyleClassDefinition => "classDef ",
                SyntaxKind.StyleStatement => "style ",
                _ => "class ",
            };
            ReadOnlySpan<char> text = document.Text(Row(row).Span);
            bool plain = text.StartsWith(keyword, StringComparison.Ordinal);
            var names = new NameList(document, data.Targets);
            foreach (SourceSpan name in names)
                plain &= DiagramIdentifier(document.Text(name));
            if (plain && !document.Text(data.Targets).ContainsAny(' ', '\t', '\n') && !document.Text(data.Value).ContainsAny('\n', '\r'))
                return text;
            var written = new List<string>();
            foreach (SourceSpan name in names)
                written.Add(string.Concat("\"", document.Text(name), "\""));
            return string.Concat(keyword, string.Join(',', written), " ", document.Text(data.Value));
        }

        internal bool ClassRef(int row) {
            _styles ??= Registry();
            return _styles.AddClass(_nodes[graphIndex[new StyleClassReference(new SyntaxNode(document, row)).Owner.Index]].Id, document.Text(Row(row).Span))
                || document.Fail(Row(row).Span, DiagnosticCode.StyleLimitExceeded, _styles.Over);
        }

        /// <summary>What both layouts need after the last row, while the row map is rented.</summary>
        internal bool Finish() {
            if (!pixels && _nodes.Count == 0)
                return document.Fail(_keyword, DiagnosticCode.EmptyDiagram);
            foreach ((int node, List<string> fields) in _attributes) {
                if (pixels)
                    _nodes[node].HeaderLines = 1 + _nodes[node].Label.AsSpan().Count('\n');
                _nodes[node].Table = _tables[node];
                _nodes[node].Label += "\n" + string.Join('\n', fields);
            }
            _styles?.Apply(_nodes, groups: false);
            return true;
        }

        internal bool Layout(int width, out TextScene? scene) {
            scene = null;
            if (!MermaidLimits.FitsCellLayout(document, _nodes.Count))
                return false;
            return (_groups.Count > 0
                ? ArrangeCompound(_nodes, _edges, _direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene)
                : GraphLayout.Arrange(_nodes, _edges, _direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene)) || document.Fail(_keyword, DiagnosticCode.LayoutFailed);
        }

        /// <summary>
        /// The room each entity keeps for its relations' markers. Apart from <see cref="Arrange"/>, and its scratch taken here, out
        /// of the loops: a method with a loop and a stackalloc is fully optimised on its first call, the others stay quick-jitted.
        /// </summary>
        private void ReserveMarkerRoom(float? minimumWidth) {
            int count = _edges.Count > 1 ? _nodes.Count : 0;
            if (count > 0)
                ReserveMarkerRoom(minimumWidth, stackalloc float[count], stackalloc int[count]);
        }

        private void ReserveMarkerRoom(float? minimumWidth, Span<float> markerRoom, Span<int> attachments) {
            attachments.Clear();
            markerRoom.Fill(2);
            foreach (Edge edge in _edges) {
                attachments[edge.From]++;
                markerRoom[edge.From] = MathF.Max(markerRoom[edge.From], edge.Style.StrokeWidth ?? 2);
                if (edge.To != edge.From) {
                    attachments[edge.To]++;
                    markerRoom[edge.To] = MathF.Max(markerRoom[edge.To], edge.Style.StrokeWidth ?? 2);
                }
            }
            for (int i = 0; i < _nodes.Count; i++) {
                // The shared layout spreads attachments across 65 percent of the node breadth.
                markerRoom[i] = MathF.Max(0, attachments[i] - 1) * ((PixelEdges.EntityMarkerHalfWidth * 2) + markerRoom[i] + 2) / LayeredGraph.AttachmentFraction;
                if (_nodes[i].Shape == ShapeKind.Entity) {
                    if (_direction is "TD" or "TB" or "BT")
                        _nodes[i].MinPixelWidth = MathF.Max(minimumWidth ?? (_nodes[i].Table is null ? 100 : 0), markerRoom[i]);
                    else
                        _nodes[i].MinPixelHeight = markerRoom[i];
                }
            }
        }

        internal PixelGraph? Arrange(in LayoutSettings options) {
            // Mermaid 13's ER ink is one rule table for every family (diagram-er theme/table.ts); palette slots only where the
            // theme writes a palette (shared/src/svg/document.ts paletteSlots). A slot is an entity's place among the entities:
            // the frames in the list take none.
            int slot = 0;
            for (int i = 0; i < _nodes.Count; i++) {
                if (_nodes[i].Shape == ShapeKind.Cluster) {
                    if (options.Theme is { } frameTheme)
                        _nodes[i].Style = PixelClusters.TitleInk(_nodes[i].Style, frameTheme);
                    continue;
                }
                if (options.Theme is { } theme) {
                    _nodes[i].Style = theme.NodeSlot(slot++).Merge(PixelClusters.Ink(_nodes[i].Style, theme));
                }
                _nodes[i].EntityGrid = true;
            }
            var defaults = new LayoutSettings();
            // Mermaid 13 draws an unset `er.nodeSpacing` as v12's 40 px gap in every theme (diagram-er layout/size-keys.ts
            // V12_NODE_GAP, D921), not the schema's 140.
            LayoutSettings layout = options with { NodeSpacing = options.NodeSpacing == defaults.NodeSpacing ? V12NodeGap : options.NodeSpacing };
            // Mermaid 13's ER sizes in every theme; the font is the theme's fontSize (16 px classic, 14 redux).
            float fontSize = options.Theme?.Tokens.FontSize ?? 16;
            layout = layout with {
                Font = fontSize == 16 ? options.Font : options.Font with { Size = MathF.Max(1, options.Font.Size * (fontSize / 16)) },
                Padding = options.Padding == defaults.Padding ? 15 : options.Padding,
                RankSpacing = options.RankSpacing == defaults.RankSpacing ? 80 : options.RankSpacing,
                Margin = options.Margin == defaults.Margin ? 20 : options.Margin,
            };
            List<PixelRichLabel>? rich = null;
            ThemeReader.GraphGeometry geometry = ThemeReader.GraphMetrics(document);
            layout = layout with {
                Padding = geometry.Padding ?? layout.Padding,
                Margin = geometry.Margin ?? layout.Margin,
                NodeSpacing = geometry.NodeSpacing ?? layout.NodeSpacing,
                RankSpacing = geometry.RankSpacing ?? layout.RankSpacing,
                GroupTitlePlace = FlowchartConfiguration.GroupTitlePosition(document, ThemeReader.Found.ErGroupTitlePosition, topOnly: false),
                TitleShift = ThemeReader.TitleShift(document),
                RootTitlePad = 8,
            };
            // `er.wrappingWidth`: where the name of an entity without attributes wraps; one with attributes keeps its name on one
            // line (diagram-er layout/name-wrap.ts, prepare.ts entityView). Unset it is Mermaid 13's 120, or what the host sets.
            float nameWrap = MathF.Max(1, geometry.WrapWidth ?? (options.HasWrapWidth ? options.WrapWidth : NameWrap));
            foreach (Node node in _nodes) {
                if (node.Shape == ShapeKind.Entity && node.Table is null) {
                    node.PixelWrapWidth = nameWrap;
                    // Each line of it is its name; none is an attribute.
                    node.HeaderLines = 1 + node.Label.AsSpan().Count('\n');
                }
            }

            if (geometry.MinimumWidth is float minimumWidth) {
                foreach (Node node in _nodes) {
                    if (node.Shape == ShapeKind.Entity)
                        node.MinPixelWidth = MathF.Max(1, minimumWidth); // 0 stands for no width of its own
                }
            }
            // Grid and swimlane bring many ends to one side of a box; under the others Mermaid 13's boxes hold as many marks apart as larger ones.
            if (layout.Engine is GraphEngine.Grid or GraphEngine.Swimlane)
                ReserveMarkerRoom(geometry.MinimumWidth);
            if (_richLabels is { Count: > 0 } || _cellRuns is { Count: > 0 }) {
                rich = new((_richLabels?.Count ?? 0) + (_cellRuns?.Count ?? 0));
                for (int i = 0; i < _nodes.Count; i++) {
                    List<PixelTextLine>? runs = null;
                    List<List<PixelTextRun>?[]?>? cells = null;
                    if (_richLabels?.TryGetValue(i, out runs) == true | _cellRuns?.TryGetValue(i, out cells) == true)
                        rich.Add(new(i, runs, null) { TableCells = cells });
                }
                if (_richLabels is { } labels) {
                    for (int i = 0; i < _edges.Count; i++) {
                        if (labels.TryGetValue(~i, out List<PixelTextLine>? runs))
                            rich.Add(new(~i, runs, null));
                    }
                }
            }
            if (!MermaidLimits.FitsPixelGraph(document, _keyword, Math.Max(_nodes.Count - _subgraphs, _subgraphs), _edges.Count, layout))
                return null;
            var graph = PixelGraph.Arrange(_nodes, _edges, [], _direction, layout, responsiveLayout: true, richLabels: rich, routing: EdgeRouting.Stepped, entityDiagram: true);
            if (graph is null) {
                MermaidLimits.FailLayout(document, _keyword);
            }
            else {
                MermaidLimits.ReportSimplified(document, graph.Graph.Simplified);
                graph.HopStyle = ThemeReader.GraphLineHops(document);
            }
            return graph;
        }
    }
}
