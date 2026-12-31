using System.Numerics;
using System.Runtime.InteropServices;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using static Diagramma.Rendering.Scenes.SceneComposer;
using Role = Diagramma.Mermaid.Diagrams.C4.C4Arguments.Role;

namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>
/// C4 scene path: parse into a <see cref="MermaidDocument"/>, then lay elements out as filled boxes (cylinders for Db and Queue)
/// with solid relationship lines, boundaries and deployment nodes as compound clusters, and the title as a caption. Renderer
/// limits are 3xx diagnostics; unsupported sprites, tags, links, arguments and macros report
/// <see cref="DiagnosticCode.NotRendered"/> diagnostics.
/// </summary>
internal static class C4Layout {
    // Counted as Mermaid 13's C4 parser counts them (parser/limits.ts): elements and boundaries, relations, boundary depth.
    // Elements and depth are the shared limits. Relations are tighter: a label is placed clear of the lines and labels near it,
    // and where thousands crowd one place (every relation a loop on a few elements, or long lines across a tall drawing) 5,000
    // relations take 3 to 7 s, where 2,000 stay under 1 s (deliberate-differences.json, "Size limits").
    internal const int MaxElements = MermaidLimits.MaxNodes;
    internal const int MaxRelationships = 2000;
    internal const int MaxDepth = MermaidLimits.MaxDepth;
    internal const int MaxArguments = 12;

    /// <summary>What Mermaid 13's C4 text names when it drops a colour (diagram-c4 ascii/warnings.ts).</summary>
    private const string C4Colours = "colours ($bgColor, $fontColor, $borderColor, $textColor, $lineColor)";

    internal static bool Arrange(MermaidDocument document, int width, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        var nodes = new List<Node>();
        var edges = new List<Edge>();
        string? title = null;
        if (!Read(document, nodes, edges, false, out bool groups, out _, out _, out _, out _, ref title, out string direction, out SourceSpan keyword)
            || !MermaidLimits.FitsCellLayout(document, nodes.Count)) {
            return false;
        }

        C4Configuration.C4Metrics metrics = C4Configuration.C4Geometry(document);
        int shapesPerRow = metrics.ShapesPerRow ?? 4, boundariesPerRow = metrics.BoundariesPerRow ?? 2;
        bool rows = edges.Count == 0 && direction is "TD" or "TB";
        if (!RowCounts(document, rows, ref shapesPerRow, ref boundariesPerRow))
            return false;
        if (rows)
            LinkRows(nodes, edges, shapesPerRow, boundariesPerRow);
        bool arranged = (groups ? ArrangeCompound(nodes, edges, direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene)
            : GraphLayout.Arrange(nodes, edges, direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene)) && Caption(scene!, title, width, out scene);
        return arranged || document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
    }

    /// <summary>Arranges the parsed rows in pixels, using the host's node, relationship and boundary-depth budgets.</summary>
    internal static PixelGraph? Arrange(MermaidDocument document, in LayoutSettings options, ref string? caption) =>
        Arrange(document, options, ref caption, out _);

    private static PixelGraph? Arrange(MermaidDocument document, in LayoutSettings options, ref string? caption, out List<PixelTextLine>? captionRuns) {
        var nodes = new List<Node>();
        var edges = new List<Edge>();
        Buffer32<float?> fontSizesBuffer = default;
        Span<float?> fontSizes = fontSizesBuffer[..C4Configuration.C4FontCount];
        C4Configuration.C4FontFamilies fontFamilies = default;
        Buffer32<int?> fontWeightsBuffer = default;
        Span<int?> fontWeights = fontWeightsBuffer[..C4Configuration.C4FontCount];
        Buffer32<SceneStyle> colorsBuffer = default;
        Span<SceneStyle> colors = colorsBuffer[..((int)C4ElementKind.ComponentQueueExt + 1)];
        C4Configuration.C4Metrics metrics = C4Configuration.C4Geometry(document, fontSizes, fontFamilies, options, fontWeights, colors);
        // Mermaid 13 lays every C4 diagram out on its grid (diagram-c4 layout/grid.ts), whatever the theme.
        if (!Read(document, nodes, edges, true, out _, out List<(int Edge, Vector2 Offset)>? labelOffsets, out Dictionary<int, int>? scopedNodes, out List<PixelRichLabel>? richLabels, out captionRuns, ref caption, out _, out SourceSpan keyword, true, fontSizes, fontFamilies, fontWeights,
            Math.Min(options.MaxNodes, MaxElements), Math.Min(options.MaxEdges, MaxRelationships), options.MaxDepth, colors, Inks.Of(C4Configuration.C4BetaPaint(document, options), options.Theme ?? DiagramTheme.Mermaid12), options.MaxStyleEntries)) {
            return null;
        }

        bool grid = nodes.Count > 0;
        string gridDirection = "TB";
        int shapesPerRow = metrics.ShapesPerRow ?? 4, boundariesPerRow = metrics.BoundariesPerRow ?? 2;
        if (!RowCounts(document, grid, ref shapesPerRow, ref boundariesPerRow))
            return null;
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind == SyntaxKind.Setting && document.Text(document.Data<PreambleData>(row).Key) is "direction") {
                string value = document.Text(document.Data<PreambleData>(row).Value) switch {
                    "TB" => "TB",
                    "BT" => "BT",
                    "LR" => "LR",
                    "RL" => "RL",
                    _ => string.Empty,
                };
                int parent = document.Row(row).Parent;
                if (document.Row(parent).Kind == SyntaxKind.C4Diagram) {
                    gridDirection = value;
                }
                else if (document.Row(parent).Kind == SyntaxKind.C4Boundary) {
                    if (scopedNodes is not null && scopedNodes.TryGetValue(parent, out int scopedNode)) {
                        nodes[scopedNode].Direction = value;
                        continue;
                    }
                    document.Report(DiagnosticSeverity.Info, document.Row(row).Span, DiagnosticCode.NotRendered);
                }
            }
        }
        // Mermaid 13 wraps an element's text unless `wrap` is false, and a relation or boundary only at a root `wrap: true`
        // (diagram-c4 config.ts `wrap`, `wrapAll`).
        bool wraps13 = options.Theme is not null;
        var graph = PixelGraph.Arrange(nodes, edges, [], gridDirection, options, c4Grid: grid,
            c4ShapesPerRow: shapesPerRow, c4BoundariesPerRow: boundariesPerRow,
            richLabels: richLabels, c4Spacing: new(metrics.MarginX, metrics.MarginY, metrics.ShapeMargin) {
                NodeWidth = metrics.Width,
                NodePadding = metrics.ShapePadding,
                NextLinePadding = metrics.NextLinePadding,
                WrapElements = metrics.WrapElements ?? (wraps13 ? true : null),
                WrapOthers = metrics.WrapOthers ?? (wraps13 ? false : null),
                WrapTitle = metrics.WrapOthers,
                TitleRow = C4GridSpacing.Mermaid13TitleRow,
                LabelOffsets = labelOffsets,
            });
        if (graph is null)
            MermaidLimits.FailLayout(document, keyword);
        return graph;
    }

    /// <summary>
    /// Takes the elements and boundaries of a row from each <c>UpdateLayoutConfig</c>; one whose layout has no such rows, as <paramref name="used"/>
    /// says, is reported instead.
    /// </summary>
    private static bool RowCounts(MermaidDocument document, bool used, ref int shapesPerRow, ref int boundariesPerRow) {
        List<string>? args = null;
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind != SyntaxKind.C4Style || (C4StyleKind)document.Data<C4CallData>(row).Kind != C4StyleKind.UpdateLayoutConfig)
                continue;
            if (!used) {
                document.Report(DiagnosticSeverity.Info, document.Row(row).Span, DiagnosticCode.NotRendered);
                continue;
            }
            args ??= [];
            if (!Arguments(document, row, args))
                return false;
            for (int i = 0; i < args.Count; i++) {
                string item = args[i];
                int equals = item.IndexOf('=');
                string name = equals < 0 ? i switch { 0 => "$c4ShapeInRow", 1 => "$c4BoundaryInRow", _ => "" } : item[..equals].Trim();
                string value = Decode(equals < 0 ? item.AsSpan() : item.AsSpan(equals + 1));
                if (!int.TryParse(value, out int number) || number < 1 || name is not ("$c4ShapeInRow" or "$c4BoundaryInRow")) {
                    document.Report(DiagnosticSeverity.Info, document.Row(row).Span, DiagnosticCode.NotRendered);
                    continue;
                }
                if (name == "$c4ShapeInRow")
                    shapesPerRow = number;
                else
                    boundariesPerRow = number;
            }
        }
        return true;
    }

    /// <summary>
    /// Puts what no relation ranks in Mermaid 13's rows, the elements of each boundary before the boundaries in it: a link that is not drawn
    /// runs from each to the one a row below.
    /// </summary>
    private static void LinkRows(List<Node> nodes, List<Edge> edges, int shapesPerRow, int boundariesPerRow) {
        var scopes = new Dictionary<int, (List<int> Shapes, List<int> Boundaries)>();
        for (int i = 0; i < nodes.Count; i++) {
            ref (List<int> Shapes, List<int> Boundaries) scope = ref CollectionsMarshal.GetValueRefOrAddDefault(scopes, nodes[i].Parent, out bool known);
            if (!known)
                scope = ([], []);
            (nodes[i].Shape == ShapeKind.Cluster ? scope.Boundaries : scope.Shapes).Add(i);
        }
        foreach ((List<int>? shapes, List<int>? boundaries) in scopes.Values) {
            Below(shapes, shapesPerRow);
            Below(boundaries, boundariesPerRow);
            if (shapes.Count == 0)
                continue;
            int last = (shapes.Count - 1) / shapesPerRow * shapesPerRow, inLast = shapes.Count - last;
            for (int i = 0; i < Math.Min(boundaries.Count, boundariesPerRow); i++)
                Link(shapes[last + Math.Min(i, inLast - 1)], boundaries[i]);
        }

        void Below(List<int> items, int perRow) {
            for (int i = 0; i < items.Count - perRow; i++)
                Link(items[i], items[i + perRow]);
        }
        void Link(int from, int to) {
            edges.Add(new(from, to, string.Empty, false, false, Deferred: true));
        }
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        scene = new PixelSceneBuilder(options.DrawnOnce);
        size = default;
        if (Arrange(document, options, ref caption, out List<PixelTextLine>? captionRuns) is not { } graph)
            return false;
        // The title takes c4TitleColor (render/paint.ts), the page's text unless a theme or the author sets it.
        TextColor titleInk = C4Configuration.C4BetaPaint(document, options)[C4BetaThemeColors.Role.Title];
        using LayeredGraph layout = graph.Graph;
        size = graph.Draw(scene, caption, captionRuns: captionRuns, captionColor: titleInk.IsDefault ? null : titleInk.Rgb, useEdgeLabelFill: true, captionWrapWidth: C4Caption.WrapWidth(options, graph.C4Edge().X));
        return true;
    }

    /// <summary>
    /// Mermaid 13's C4 inks for relations, their labels and boundaries, read from the same theme table as c4-beta
    /// (diagram-c4 theme/table.ts:139-147): a relation's line the page's text colour (or <c>c4RelationColor</c>), its tag
    /// <c>c4EdgeLabelBackground</c> inked by contrast (or <c>c4EdgeLabelColor</c>), a boundary v12's <c>#444444</c> on a
    /// light page and the node border on a dark one; arrowheads the page's text colour whatever the line's
    /// (render/paint.ts:286-296).
    /// </summary>
    internal readonly record struct Inks(int Relation, int Label, int Boundary, TextColor Head, TextColor Tag, C4BetaThemeColors Palette) {
        private const int Grey = 0x444444;
        internal int Page { get; private init; } = 0xffffff;

        internal static Inks Of(in C4BetaThemeColors colors, DiagramTheme? theme) => new(
            Or(colors[C4BetaThemeColors.Role.Relation], theme), Or(colors[C4BetaThemeColors.Role.EdgeLabel], theme), Or(colors[C4BetaThemeColors.Role.Boundary], theme),
            theme is null ? default : TextColor.Of(theme.Text), colors[C4BetaThemeColors.Role.EdgeBackground], colors) { Page = (theme?.Background ?? 0xffffff).Rgb };

        /// <summary>The colour as it looks on the page, for a half transparent one.</summary>
        private static int Or(TextColor color, DiagramTheme? theme) => color.IsDefault ? Grey : color.Over((theme?.Background ?? 0xffffff).Rgb);
    }

    private static bool Read(MermaidDocument document, List<Node> nodes, List<Edge> edges, bool pixels, out bool groups, out List<(int Edge, Vector2 Offset)>? labelOffsets, out Dictionary<int, int>? scopedNodes, out List<PixelRichLabel>? richLabels, out List<PixelTextLine>? titleRuns, ref string? title, out string direction, out SourceSpan keyword, bool gridLayout = false,
        ReadOnlySpan<float?> fontSizes = default, ReadOnlySpan<LabelFont?> fontFamilies = default, ReadOnlySpan<int?> fontWeights = default,
        int maxNodes = MaxElements, int maxEdges = MaxRelationships, int maxDepth = MaxDepth, ReadOnlySpan<SceneStyle> colors = default, Inks inks = default,
        int maxStyles = MermaidLimits.MaxStyleEntries) {
        C4Fonts.Cache fonts = default;
        groups = false;
        labelOffsets = null;
        scopedNodes = null;
        richLabels = null;
        titleRuns = null;
        bool markdown = pixels && ThemeReader.MarkdownAlwaysOn(document);
        direction = "TD";
        keyword = default;
        bool sharedDeclarations = C4Structure.HasSharedDeclarations(document);
        bool structuralUpdates = C4Structure.HasUpdates(document);
        var nodeOfRow = new Dictionary<int, int>();
        var args = new List<string>(4);
        Buffer32<SourceSpan> relationshipFieldsBuffer = default;
        Span<SourceSpan> relationshipFields = relationshipFieldsBuffer[..(int)Role.Count];
        StyleRegistry? styles = null;
        (bool Elements, bool Relationships, int Over) styleUsage = C4Arguments.Styles(document, maxStyles);
        if (styleUsage.Over >= 0)
            return document.FailOnce(document.Row(styleUsage.Over).Span, DiagnosticCode.StyleLimitExceeded, Cap.Styles(maxStyles, "style calls", pixels));
        // A cell box has no colours: only a relation's named arguments say more than colour (`$type="birel"`, `$techn`).
        styleUsage.Elements &= pixels;
        using var structure = C4Structure.Create(document, sharedDeclarations || structuralUpdates, maxNodes, out bool validStructure);
        if (!validStructure || !structure.Validate(document, maxDepth, pixels))
            return false;
        bool hasStatements = false;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.Setting when !gridLayout:
                    document.Report(DiagnosticSeverity.Info, current.Span, DiagnosticCode.NotRendered);
                    break;
                case SyntaxKind.C4Diagram:
                    keyword = document.Data<C4DiagramData>(row).Keyword;
                    hasStatements = current.FirstChild >= 0;
                    break;
                case SyntaxKind.Title: {
                    MermaidLabelText parsed = pixels ? MermaidLabelText.Read(document, document.Data<PreambleData>(row).Value, markdown) : default;
                    title = pixels ? parsed.Text : LabelMarkup.Decode(document, null, document.Text(document.Data<PreambleData>(row).Value));
                    titleRuns = parsed.Runs;
                    if (!pixels)
                        LabelWarnings.CheckWritten(document, document.Data<PreambleData>(row).Value);
                    if (!ValidDiagramLabel(title))
                        return document.FailOnce(current.Span, DiagnosticCode.InvalidLabelText);
                    break;
                }
                case SyntaxKind.C4Element:
                case SyntaxKind.C4Boundary:
                    int elementRow = row;
                    if (structure.Enabled) {
                        if (row != structure.First(row))
                            break;
                        elementRow = structure.Last(row);
                    }
                    else if (current.Kind == SyntaxKind.C4Element) {
                        ref C4CallData element = ref document.Data<C4CallData>(row);
                        int effective = document.FindId(document.Text(element.Id));
                        if (pixels ? element.PreviousDefinition > 0 : effective != row)
                            break;
                        if (pixels)
                            elementRow = effective;
                    }
                    if ((!pixels && !Arguments(document, elementRow, args)) || !Element(document, elementRow, args, nodes, nodeOfRow, pixels, ref groups, fontSizes, fontFamilies, fontWeights, fonts, maxNodes, maxDepth, styleUsage.Elements, structure, markdown, ref richLabels, colors, inks))
                        return false;
                    break;
                case SyntaxKind.C4Style when pixels:
                    // Styles are read with the element, boundary or relationships they change.
                    if (!gridLayout && (C4StyleKind)document.Data<C4CallData>(row).Kind == C4StyleKind.UpdateLayoutConfig)
                        document.Report(DiagnosticSeverity.Info, current.Span, DiagnosticCode.NotRendered);
                    break;
                case SyntaxKind.C4Style: {
                    // Mermaid 13's text draws the diagram whatever a style update says (diagram-c4 ascii/warnings.ts): an element's
                    // colours it can read are kept, and what it cannot draw (a relation's colours, a label offset, a colour it cannot
                    // read) is dropped with an ASCII_DROPPED warning. The layout config is the grid's: text output uses it where no relation ranks the boxes.
                    var styleKind = (C4StyleKind)document.Data<C4CallData>(row).Kind;
                    if (styleKind == C4StyleKind.UpdateLayoutConfig)
                        break; // read with the rows, which only what no relation ranks has
                    if (!Arguments(document, row, args))
                        return false;
                    bool relation = styleKind == C4StyleKind.UpdateRelStyle;
                    StringBuilder? css = null;
                    for (int i = relation ? 2 : 1; i < args.Count; i++) {
                        ReadOnlySpan<char> item = args[i].AsSpan();
                        int equals = item.IndexOf('=');
                        string? key = equals < 0
                            ? relation ? i switch { 2 or 3 => "colour", 4 or 5 => "offset", _ => null } : i switch { 1 => "fill", 2 => "color", 3 => "stroke", _ => null }
                            : item[..equals].Trim() switch {
                                "$bgColor" when !relation => "fill",
                                "$fontColor" when !relation => "color",
                                "$borderColor" when !relation => "stroke",
                                "$textColor" or "$lineColor" when relation => "colour",
                                "$offsetX" or "$offsetY" when relation => "offset",
                                _ => null,
                            };
                        string value = Decode(equals < 0 ? item : item[(equals + 1)..]);
                        if (key is null || value.AsSpan().Trim().IsEmpty) {
                            if (key is null)
                                Omitted(document, row);
                            continue;
                        }
                        if (key == "colour") {
                            TextDrops.Warn(document, current.Span, C4Colours);
                        }
                        else if (key == "offset") {
                            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double offset) && offset != 0)
                                TextDrops.Warn(document, current.Span, "label offsets ($offsetX, $offsetY)");
                        }
                        else {
                            if (css is null)
                                css = new StringBuilder("style ").Append(args[0]).Append(' ');
                            else
                                css.Append(',');
                            css.Append(key).Append(':').Append(value);
                        }
                    }
                    if (css is null)
                        break;
                    if (document.FindId(args[0]) < 0) {
                        Omitted(document, row);
                        break;
                    }
                    if (!TextDrops.Style(document, styles ??= new(pixels, hostEntries: pixels ? maxStyles : null), current.Span, css.ToString(), C4Colours))
                        return document.FailOnce(current.Span, DiagnosticCode.StyleLimitExceeded, styles.Over);
                    break;
                }
            }
        }

        if (pixels || structure.Enabled) {
            // A redefinition can move an earlier element into a boundary declared later, in text as in pixels (`$parentBoundary`).
            foreach ((int row, int node) in nodeOfRow) {
                int parent = structure.Enabled ? structure.Parent(row) : document.Row(row).Parent;
                nodes[node].Parent = structure.Enabled ? parent < 0 ? -1 : nodeOfRow[parent]
                    : document.Row(parent).Kind == SyntaxKind.C4Diagram ? -1 : nodeOfRow[parent];
            }
            if (structure.Enabled) {
                for (int row = 1; row < document.NodeCount; row++) {
                    if (document.Row(row).Kind == SyntaxKind.C4Boundary)
                        nodeOfRow[row] = nodeOfRow[structure.Last(row)];
                }
            }
            if (pixels)
                scopedNodes = nodeOfRow;
        }
        bool dynamic = document.Table<C4DiagramData>().Items.Count > 0 && document.Table<C4DiagramData>().Items[0].Kind == C4DiagramKind.Dynamic;
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.C4Relationship: {
                    if (!C4Arguments.Ends(document, row, out SourceSpan writtenFrom, out SourceSpan writtenTo)) {
                        // Mermaid reads a relationship without a label and draws nothing for it.
                        Omitted(document, row);
                        break;
                    }
                    if (edges.Count >= maxEdges)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyEdges, Cap.Edges(maxEdges, "relations", maxEdges < MaxRelationships));
                    var kind = (C4RelationKind)document.Data<C4CallData>(row).Kind;
                    bool indexed = kind == C4Arguments.IndexedRelation;
                    int first = indexed ? 1 : 0;
                    SceneStyle authored = default;
                    MermaidLabelText relationName = default, relationType = default, relationDescription = default;
                    if (pixels) {
                        Span<SourceSpan> fields = relationshipFields;
                        if (!C4Arguments.Read(document, row, fields, out bool extra, out _, styleUsage.Relationships))
                            return false;
                        kind = C4Arguments.RelationshipKind(document, fields, kind);
                        args.Clear();
                        writtenFrom = fields[(int)Role.From];
                        writtenTo = fields[(int)Role.To];
                        if (!LabelField(document, fields[(int)Role.Label], markdown, out relationName)
                            || !LabelField(document, fields[(int)Role.Technology], markdown, out relationType)
                            || !LabelField(document, fields[(int)Role.Description], markdown, out relationDescription)) {
                            return false;
                        }

                        for (int i = 0; i < first + 2; i++)
                            args.Add(string.Empty); // the index and the ends, which are no labels
                        args.Add(relationName.Text);
                        args.Add(relationType.Text);
                        args.Add(relationDescription.Text);
                        if (extra || C4Arguments.HasValue(document, fields, Role.Sprite) || C4Arguments.HasValue(document, fields, Role.Tags)
                            || C4Arguments.HasValue(document, fields, Role.Link) || C4Arguments.HasValue(document, fields, Role.Shape)) {
                            Omitted(document, row);
                        }

                        authored = new SceneStyle { Color = EffectiveColor(document, fields[(int)Role.TextColor], words: true), Stroke = EffectiveColor(document, fields[(int)Role.LineColor]) };
                    }
                    else {
                        // The text path reads the arguments by role too, as Mermaid 13 does: a named one (`$techn`) fills its slot,
                        // and one the drawing has no place for (`$tags`, `$link`, a sprite) is left out.
                        Span<SourceSpan> fields = relationshipFields;
                        if (!Arguments(document, row, args) || !C4Arguments.Read(document, row, fields, out bool extra, out _, styleUsage.Relationships)
                            || !CellField(document, fields[(int)Role.Label], out string name) || !CellField(document, fields[(int)Role.Technology], out string technology)
                            || !CellField(document, fields[(int)Role.Description], out string description)) {
                            return false;
                        }

                        kind = C4Arguments.RelationshipKind(document, fields, kind);
                        args.Clear();
                        for (int i = 0; i < first + 2; i++)
                            args.Add(string.Empty);
                        args.Add(name);
                        args.Add(technology);
                        args.Add(description);
                        if (extra || C4Arguments.HasValue(document, fields, Role.Sprite) || C4Arguments.HasValue(document, fields, Role.Tags) || C4Arguments.HasValue(document, fields, Role.Link))
                            Omitted(document, row);
                    }
                    if (args.Count > first + 5)
                        return document.FailOnce(current.Span, DiagnosticCode.NotRendered);
                    int fromRow = structure.Enabled ? structure.Endpoint(document, writtenFrom) : document.FindId(C4Arguments.RawValue(document, writtenFrom));
                    int toRow = structure.Enabled ? structure.Endpoint(document, writtenTo) : document.FindId(C4Arguments.RawValue(document, writtenTo));
                    if (fromRow < 0 || toRow < 0) {
                        Role missing = fromRow < 0 ? Role.From : Role.To;
                        SourceSpan span = pixels ? C4Arguments.EndpointSpan(document, relationshipFields[(int)missing], current.Span) : current.Span;
                        return document.FailOnce(span, DiagnosticCode.InvalidEdge);
                    }
                    int from = nodeOfRow[fromRow];
                    int to = nodeOfRow[toRow];
                    // Mermaid numbers every relation of a C4Dynamic diagram by its order (the written RelIndex is not
                    // drawn), and draws a relation's label and [technology] but not its description.
                    string label = args[first + 2];
                    if (dynamic)
                        label = $"{edges.Count + 1}: {label}";
                    if (args.Count > first + 3 && args[first + 3].Length > 0)
                        label = $"{label} [{args[first + 3]}]";
                    if (label.Contains('\n'))
                        label = label.Replace('\n', ' ');
                    // As in Mermaid, the technology is drawn in italics on a line of its own, and written line breaks stay.
                    if (pixels && (relationName.Runs is not null || relationType.Runs is not null || relationType.Text.Length > 0 || relationName.Text.Contains('\n'))) {
                        var inline = new List<PixelTextLine> { new([]) };
                        if (dynamic)
                            C4BetaLabels.Append(inline, $"{edges.Count + 1}: ");
                        C4BetaLabels.Append(inline, new C4BetaLabels.Field(relationName.Text, relationName.Runs));
                        if (relationType.Text.Length > 0) {
                            C4BetaLabels.Append(inline, relationName.Text.Length > 0 || dynamic ? "\n[" : "[", LabelDecoration.Italic);
                            C4BetaLabels.Append(inline, new C4BetaLabels.Field(relationType.Text, relationType.Runs), LabelDecoration.Italic);
                            C4BetaLabels.Append(inline, "]", LabelDecoration.Italic);
                        }
                        (richLabels ??= []).Add(new(~edges.Count, inline, null));
                    }
                    // A loop has no way to go: in cells, two ports would lead it round the element.
                    char fromPort = !pixels && from == to ? '\0' : kind switch { C4RelationKind.Up => 'T', C4RelationKind.Down => 'B', C4RelationKind.Left => 'L', C4RelationKind.Right => 'R', _ => '\0' };
                    char toPort = fromPort switch { 'T' => 'B', 'B' => 'T', 'L' => 'R', 'R' => 'L', _ => '\0' };
                    if (fromPort is 'L' or 'R')
                        direction = "LR";
                    if (kind == C4RelationKind.Back)
                        (from, to) = (to, from);
                    if (pixels) {
                        Vector2 offset = new(C4Arguments.Offset(document, relationshipFields[(int)Role.OffsetX]), C4Arguments.Offset(document, relationshipFields[(int)Role.OffsetY]));
                        if (offset != Vector2.Zero)
                            (labelOffsets ??= []).Add((edges.Count, offset));
                    }
                    edges.Add(new(from, to, label, true, false) {
                        FromArrow = kind == C4RelationKind.TwoWay,
                        FromPort = fromPort,
                        ToPort = toPort,
                        // In pixels a line runs as it is written, a Rel_Back's arrowhead at its start.
                        ReverseRanking = pixels ? kind == C4RelationKind.Back : fromPort is 'T' or 'L',
                        SourceSpan = current.Span,
                        PixelFont = C4Fonts.Resolve(C4Configuration.C4MessageFontIndex, fontSizes, fontFamilies, fontWeights, fonts),
                        Style = pixels
                            ? new SceneStyle { Stroke = TextColor.Of(inks.Relation), Color = TextColor.Of(inks.Label) }.Merge(authored) with { Fill = inks.Tag }
                            : authored,
                        HeadColor = pixels ? inks.Head : default,
                    });
                    break;
                }
            }
        }

        // The parser's own report is a 3xx code, which does not stop the pixel path.
        if (nodes.Count == 0 && (!pixels || !hasStatements))
            return document.FailOnce(new SourceSpan(keyword.End, 0), DiagnosticCode.EmptyDiagram); // where the parser reports it
        if (styles is not null) {
            foreach (Node node in nodes)
                node.Style = node.Style.Merge(styles.Resolve(node.Id));
        }
        return true;
    }

    private static bool Element(MermaidDocument document, int row, List<string> args, List<Node> nodes, Dictionary<int, int> nodeOfRow, bool pixels, ref bool groups,
        ReadOnlySpan<float?> fontSizes, ReadOnlySpan<LabelFont?> fontFamilies, ReadOnlySpan<int?> fontWeights, Span<PixelFontOverride?> fonts, int maxNodes, int maxDepth, bool includeStyles, in C4Structure structure, bool markdown, ref List<PixelRichLabel>? richLabels, ReadOnlySpan<SceneStyle> colors, in Inks inks) {
        WorkWatch.Check();
        ref SyntaxRow current = ref document.Row(row);
        ref C4CallData data = ref document.Data<C4CallData>(row);
        bool block = current.Kind == SyntaxKind.C4Boundary;
        var semanticKind = (C4ElementKind)data.Kind;
        if (!pixels && args.Count == 1)
            args.Add(string.Empty);
        ReadOnlySpan<char> method = document.Text(data.Macro);
        bool person = current.Kind == SyntaxKind.C4Element && (C4ElementKind)data.Kind is C4ElementKind.Person or C4ElementKind.PersonExt;
        bool system = method.StartsWith("System"), container = method.StartsWith("Container"), component = method.StartsWith("Component");
        bool database = method.Contains("Db", StringComparison.Ordinal), queue = method.Contains("Queue", StringComparison.Ordinal);
        bool external = method.EndsWith("_Ext");
        int maximum = person || method.StartsWith("System") || (block && (C4BoundaryKind)data.Kind <= C4BoundaryKind.ContainerBoundary) ? 3 : 4;
        string boundaryType = string.Empty;
        string boundaryDescription = string.Empty;
        string technology = string.Empty;
        bool deployment = block && C4Arguments.IsDeployment((C4BoundaryKind)data.Kind);
        ShapeKind? shapeOverride = null;
        SceneStyle authored = default;
        MermaidLabelText nameText = default, typeText = default, descriptionText = default;
        if (nodes.Count >= maxNodes)
            return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maxNodes, "elements", maxNodes < MaxElements));
        if (pixels) {
            Buffer32<SourceSpan> fieldsBuffer = default;
            Span<SourceSpan> fields = fieldsBuffer[..(int)Role.Count];
            if (!C4Arguments.Read(document, row, fields, out bool extra, out _, includeStyles || structure.Enabled, structure)
                || !LabelField(document, fields[(int)Role.Label], markdown, out nameText)) {
                return false;
            }

            if (!block) {
                semanticKind = C4Arguments.Kind(document, row, fields);
                person = semanticKind is C4ElementKind.Person or C4ElementKind.PersonExt;
                system = semanticKind is >= C4ElementKind.System and <= C4ElementKind.SystemQueueExt;
                container = semanticKind is >= C4ElementKind.Container and <= C4ElementKind.ContainerQueueExt;
                component = semanticKind is >= C4ElementKind.Component and <= C4ElementKind.ComponentQueueExt;
                database = semanticKind is C4ElementKind.SystemDb or C4ElementKind.SystemDbExt or C4ElementKind.ContainerDb or C4ElementKind.ContainerDbExt or C4ElementKind.ComponentDb or C4ElementKind.ComponentDbExt;
                queue = semanticKind is C4ElementKind.SystemQueue or C4ElementKind.SystemQueueExt or C4ElementKind.ContainerQueue or C4ElementKind.ContainerQueueExt or C4ElementKind.ComponentQueue or C4ElementKind.ComponentQueueExt;
                external = semanticKind is C4ElementKind.PersonExt or C4ElementKind.SystemExt or C4ElementKind.SystemDbExt or C4ElementKind.SystemQueueExt
                    or C4ElementKind.ContainerExt or C4ElementKind.ContainerDbExt or C4ElementKind.ContainerQueueExt or C4ElementKind.ComponentExt or C4ElementKind.ComponentDbExt or C4ElementKind.ComponentQueueExt;
            }
            args.Clear();
            args.Add(document.Text(structure.Enabled ? structure.Alias(row) : data.Id).ToString());
            args.Add(nameText.Text);
            if (block) {
                if (!LabelField(document, fields[(int)Role.Type], markdown, out typeText)
                    || !LabelField(document, fields[(int)Role.Description], markdown, out descriptionText)) {
                    return false;
                }

                boundaryType = typeText.Text;
                boundaryDescription = descriptionText.Text;
                if (fields[(int)Role.Type].Start == 0)
                    boundaryType = C4Arguments.BoundaryType(document, fields[(int)Role.BoundaryDefaultType]);
            }
            else {
                if (!LabelField(document, fields[(int)Role.Technology], markdown, out typeText)
                    || !LabelField(document, fields[(int)Role.Description], markdown, out descriptionText)) {
                    return false;
                }

                technology = typeText.Text;
                if (maximum == 4)
                    args.Add(technology);
                args.Add(descriptionText.Text);
                shapeOverride = C4Arguments.Shape(document, fields);
            }
            // Kind controls only the frame; caption defaults belong to the authored macro.
            deployment |= block && fields[(int)Role.NodeKind].Start > 0;
            if (extra || C4Arguments.HasValue(document, fields, Role.Link)
                || ((block || !shapeOverride.HasValue) && (C4Arguments.HasValue(document, fields, Role.Shape)
                    || C4Arguments.HasValue(document, fields, Role.Sprite) || C4Arguments.HasValue(document, fields, Role.Tags)))) {
                Omitted(document, row);
            }

            authored = new SceneStyle {
                Fill = EffectiveColor(document, fields[(int)Role.BackgroundColor]),
                Color = EffectiveColor(document, fields[(int)Role.FontColor], words: true),
                Stroke = EffectiveColor(document, fields[(int)Role.BorderColor])
            };
        }
        else {
            // The text path reads the arguments by role too, as Mermaid 13 does: a named one (`$descr`) fills its slot, a
            // boundary has its written or its macro's type, and what the drawing has no place for (`$sprite`, `$tags`, `$link`)
            // is left out.
            Buffer32<SourceSpan> fieldsBuffer = default;
            Span<SourceSpan> fields = fieldsBuffer[..(int)Role.Count];
            if (!C4Arguments.Read(document, row, fields, out bool extra, out _) || !CellField(document, fields[(int)Role.Label], out string name)
                || !CellField(document, fields[(int)Role.Description], out string written)) {
                return false;
            }

            args.RemoveRange(1, args.Count - 1);
            args.Add(name);
            if (block) {
                if (!CellField(document, fields[(int)Role.Type], out boundaryType))
                    return false;
                if (fields[(int)Role.Type].Start == 0)
                    boundaryType = C4Arguments.BoundaryType(document, fields[(int)Role.BoundaryDefaultType]);
                boundaryDescription = written;
            }
            else {
                if (!CellField(document, fields[(int)Role.Technology], out technology))
                    return false;
                if (maximum == 4)
                    args.Add(technology);
                args.Add(written);
            }
            if (extra || C4Arguments.HasValue(document, fields, Role.Link) || C4Arguments.HasValue(document, fields, Role.Sprite) || C4Arguments.HasValue(document, fields, Role.Tags))
                Omitted(document, row);
        }

        if (args.Count > maximum)
            return document.FailOnce(current.Span, DiagnosticCode.NotRendered);
        // The cells find a relation's ends by their ids, and an alias that an element and a boundary share is the element's.
        if (!pixels && block && structure.Enabled && structure.Find(document, args[0]) != structure.Owner(row))
            args[0] += '\n';
        int parent = -1;
        int depth = 0;
        for (int ancestor = current.Parent; document.Row(ancestor).Kind != SyntaxKind.C4Diagram; ancestor = document.Row(ancestor).Parent) {
            if (parent < 0 && nodeOfRow.TryGetValue(ancestor, out int parentNode))
                parent = parentNode;
            depth++;
        }

        if (block && !structure.Enabled && depth >= maxDepth)
            return document.FailOnce(current.Span, DiagnosticCode.NestingTooDeep, Cap.Depth(maxDepth, "Boundaries", pixels));
        string text = person && !pixels ? args[1].Length > 0 ? "👤 " + args[1] : "👤" : args[1];
        string type;
        string description = string.Empty;
        bool appendDescription = false;
        // Mermaid 13 writes an element's type and technology the same way in text as in SVG (diagram-c4/src/ascii.ts draws the
        // laid-out labels): "[Software System]", "[Component: Technology]".
        if (!block) {
            string stereotype = person ? "Person" : system ? "Software System" : container ? "Container" : "Component";
            if (technology.Length > 0)
                stereotype += ": " + technology;
            type = "[" + stereotype + "]";
            int descriptionIndex = maximum == 4 ? 3 : 2;
            if (args.Count > descriptionIndex) {
                description = args[descriptionIndex];
                appendDescription = description.Length > 0;
            }
        }
        else {
            // A boundary's type as Mermaid 13 writes it, in text as in SVG: the written one, or its macro's ("[system]", "[ENTERPRISE]", "[node]").
            type = boundaryType.Length > 0 ? "[" + boundaryType + "]" : string.Empty;
            description = boundaryDescription;
            appendDescription = description.Length > 0;
        }
        if (type.Length > 0)
            text = text.Length == 0 && !pixels ? type : text + "\n" + type;
        if (appendDescription)
            text += "\n" + description;
        int fill = external && pixels ? person ? 0x686868 : component ? 0xcccccc : container ? 0xb3b3b3 : 0x999999
            : external ? 0x6b6b6b : person ? 0x08427b : component ? 0x85bbf0 : container ? 0x438dd5 : 0x1168bd;
        int stroke = external && pixels ? person || system ? 0x8a8a8a : component ? 0xbfbfbf : 0xa6a6a6
            : external ? 0x9e9e9e : pixels ? person ? 0x073b6f : component ? 0x78a8d8 : 0x3c7fc0 : 0x0b4884;
        if (pixels && !block) {
            // The theme's c4<Group>BgColor and c4<Group>BorderColor (theme/table.ts), where the theme or the author sets them;
            // v12's palette above otherwise.
            int page = inks.Page, group = person ? 0 : system ? 1 : container ? 2 : component ? 3 : 1;
            TextColor themeFill = inks.Palette[C4BetaThemeColors.Legacy(group, external, false)], themeStroke = inks.Palette[C4BetaThemeColors.Legacy(group, external, true)];
            fill = themeFill.IsDefault ? fill : themeFill.Over(page);
            stroke = themeStroke.IsDefault ? stroke : themeStroke.Over(page);
        }
        ShapeKind kind = block ? ShapeKind.Cluster : pixels && queue ? PixelShapes.C4Queue : database || queue
            ? ShapeKind.Cylinder : person ? (pixels ? PixelShapes.C4Person : ShapeKind.RoundedRectangle) : pixels && !block ? PixelShapes.C4Box : ShapeKind.Rectangle;
        kind = shapeOverride ?? kind;
        if (pixels && kind == ShapeKind.Cylinder)
            kind = PixelShapes.Mermaid13Cylinder;
        nodeOfRow[row] = nodes.Count;
        SceneStyle style = block ? pixels
            ? new SceneStyle { Stroke = TextColor.Of(inks.Boundary), Color = TextColor.Of(inks.Boundary), StrokeWidth = 1, StrokeDash = deployment ? null : (7, 7) }
            : new() { Stroke = TextColor.Of(0x888888) }
            : new() { Stroke = TextColor.Of(stroke), Fill = TextColor.Of(fill), Color = TextColor.Of(pixels ? PixelChart.ReadableContrast(fill) : fill == 0x85bbf0 ? 0x000000 : 0xffffff) };
        SceneStyle configured = pixels && !block && (int)semanticKind < colors.Length ? colors[(int)semanticKind] : default;
        style = style.Merge(configured).Merge(authored);
        if (pixels && !block && authored.Color.IsDefault)
            style = style with { Color = TextColor.Of(inks.Palette.ElementInk(!authored.Fill.IsDefault ? authored.Fill : configured.Fill, fill)) };
        else if (pixels && block && (!authored.Fill.IsDefault || !configured.Fill.IsDefault) && authored.Color.IsDefault)
            style = style with { Color = TextColor.Of(inks.Palette.ElementInk(style.Fill, style.Fill.Rgb)) };
        if (pixels && (nameText.Runs is not null || typeText.Runs is not null || descriptionText.Runs is not null)) {
            List<PixelTextLine>? typeRuns = null;
            if (typeText.Runs is not null) {
                typeRuns = [];
                int begin = typeText.Text.Length == 0 ? -1 : type.Length - typeText.Text.Length - 1;
                if (begin >= 0) {
                    C4BetaLabels.Append(typeRuns, type[..begin]);
                    C4BetaLabels.Append(typeRuns, new C4BetaLabels.Field(typeText.Text, typeText.Runs));
                    C4BetaLabels.Append(typeRuns, type[(begin + typeText.Text.Length)..]);
                }
            }
            (richLabels ??= []).Add(new(nodes.Count, nameText.Runs, descriptionText.Runs) { C4Type = typeRuns });
        }
        PixelFontOverride? font = C4Fonts.Resolve(block ? C4Configuration.C4BoundaryFontIndex : (int)semanticKind, fontSizes, fontFamilies, fontWeights, fonts);
        nodes.Add(new Node(args[0]) {
            Label = text,
            C4Sections = pixels ? [args[1], type, description] : null,
            Parent = parent,
            Shape = kind,
            MinPixelWidth = pixels && !block ? 216 : 0,
            // A name of one line and a type; an element with an empty name has no line for it, and one of another size other lines, so only
            // its content sizes it.
            MinPixelHeight = !pixels || block || font?.Size is not null ? 0 : kind == PixelShapes.C4Person ? 215.55f : args[1].Length == 0 ? 0
                : kind == PixelShapes.C4Queue ? 43.18f : kind == PixelShapes.Mermaid13Cylinder ? 91.18f : 71.18f,
            PixelFont = font,
            SourceSpan = current.Span,
            Style = style,
        });
        groups |= block;
        return true;
    }

    private static bool LabelField(MermaidDocument document, SourceSpan span, bool markdown, out MermaidLabelText label) {
        label = span.Start == 0 ? new(string.Empty, null)
            : document.Text(span).ContainsAny('\n', '\r') ? ReadLines(document, span, markdown)
            : MermaidLabelText.ReadText(document, span, C4Arguments.Unescaped(MermaidText.WithoutComments(document.Text(span))), markdown, unquote: true);
        return ValidDiagramLabel(label.Text, literal: true) || document.FailOnce(span, DiagnosticCode.InvalidLabelText);
    }

    /// <summary>A quoted argument over several lines, as Mermaid reads and draws it: without the comment lines, and no line indented.</summary>
    private static MermaidLabelText ReadLines(MermaidDocument document, SourceSpan span, bool markdown) {
        string text = JoinLines(C4Arguments.RawValue(document, span)).Replace("\\\"", "\"", StringComparison.Ordinal);
        if (text.Length >= 2 && text[0] == '`' && text[^1] == '`') {
            text = text[1..^1];
            markdown = true;
        }
        return MermaidLabelText.NeedsMarkup(text, markdown) ? MermaidLabelText.ReadDecoded(document, span, text, markdown)
            : new(Decode(text, unquote: false).Replace('\t', ' '), null);
    }

    private static string JoinLines(ReadOnlySpan<char> text) {
        var lines = new StringBuilder(text.Length);
        bool first = true;
        foreach (ReadOnlySpan<char> line in text.EnumerateLines()) {
            ReadOnlySpan<char> trimmed = line.Trim();
            // Mermaid 13 leaves out a blank line between written lines (core text/label-source.ts labelSource).
            if (trimmed is ['%', '%', not '{', ..] || (trimmed.IsEmpty && !first))
                continue;
            if (!first)
                lines.Append('\n');
            first = false;
            lines.Append(trimmed);
        }
        return lines.ToString();
    }

    /// <summary>An authored colour, or none for one that cannot be read and for <paramref name="words"/> that paint nothing: they keep their ink.</summary>
    private static TextColor EffectiveColor(MermaidDocument document, SourceSpan written, bool words = false) {
        if (written.Start == 0)
            return default;
        SourceSpan span = TextForms.Inner(document, written, TextForm.Quoted);
        ReadOnlySpan<char> value = document.Text(span).Trim();
        if (value.IsEmpty)
            return default;
        if (TextColor.TryParse(value, out TextColor color))
            return color;
        if (ThemeVariables.TryColorComponents(value, out int rgb, out double alpha) && alpha == 1)
            return TextColor.Of(rgb);
        if (StyleRegistry.Color(value, out color) && !(words && color.Alpha == 0))
            return color;
        if (value.Contains('&') || value.Contains(';')) {
            string decoded = Decode(value);
            if (ThemeVariables.TryColorComponents(decoded, out rgb, out alpha) && alpha == 1)
                return TextColor.Of(rgb);
        }
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == span)
                return default;
        }

        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
        return default;
    }

    /// <summary>Decodes the call's arguments into <paramref name="args"/>; reports <see cref="DiagnosticCode.InvalidLabelText"/> for one the renderer cannot show.</summary>
    private static bool Arguments(MermaidDocument document, int row, List<string> args) {
        args.Clear();
        for (int child = document.Row(row).FirstChild; child >= 0; child = document.Row(child).NextSibling) {
            if (document.Row(child).Kind != SyntaxKind.C4Argument)
                continue;
            ReadOnlySpan<char> written = document.Text(document.Row(child).Span);
            string value = Decode(C4Arguments.Unescaped(written.ContainsAny('\n', '\r') ? JoinLines(written) : written));
            if (!ValidDiagramLabel(value, literal: true))
                return document.FailOnce(document.Row(child).Span, DiagnosticCode.InvalidLabelText);
            args.Add(value);
        }

        return args.Count <= MaxArguments || document.FailOnce(document.Row(row).Span, DiagnosticCode.TooManyArguments, new Cap(MaxArguments, "arguments", count: args.Count));
    }

    /// <summary>An argument's text on the cell path, decoded as <see cref="Arguments"/> decodes it; empty when the call has none for the role.</summary>
    private static bool CellField(MermaidDocument document, SourceSpan span, out string value) {
        value = string.Empty;
        if (span.Start == 0)
            return true;
        ReadOnlySpan<char> written = document.Text(span);
        LabelWarnings.CheckWritten(document, span);
        value = LabelMarkup.Decode(document, null, C4Arguments.Unescaped(written.ContainsAny('\n', '\r') ? JoinLines(written) : written), quoted: MermaidLabelText.IsQuoted(document, span));
        return ValidDiagramLabel(value, literal: true) || document.FailOnce(span, DiagnosticCode.InvalidLabelText);
    }

    private static void Omitted(MermaidDocument document, int row) {
        SourceSpan span = document.Row(row).Span;
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == DiagnosticCode.NotRendered && diagnostic.Span == span)
                return;
        }

        document.Report(DiagnosticSeverity.Info, span, DiagnosticCode.NotRendered);
    }
}
