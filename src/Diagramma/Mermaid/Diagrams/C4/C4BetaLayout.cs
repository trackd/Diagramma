using System.Numerics;
using static Diagramma.Layout.Cells.GraphLayout;

namespace Diagramma.Mermaid.Diagrams.C4;

/// <summary>Source-spanned beta elements and relationships, arranged as a layered compound graph.</summary>
internal static class C4BetaLayout {
    internal static PixelGraph? Arrange(MermaidDocument document, in LayoutSettings options, ref string? caption) =>
        Arrange(document, options, ref caption, out _, out _, out _);

    private static PixelGraph? Arrange(MermaidDocument document, in LayoutSettings options, ref string? caption, out LayoutSettings effective, out List<PixelTextLine>? titleRuns, out C4BetaThemeColors colors) {
        titleRuns = null;
        colors = C4Configuration.C4BetaPaint(document, options);
        C4Configuration.C4BetaMetrics beta = C4Configuration.C4BetaGeometry(document);
        effective = beta.Padding is float padding ? options with { Margin = padding }
            // 13.0.0's c4-beta margin is 10 (diagram-c4 beta/metrics.ts c4betaDiagramPadding).
            : options.HasMargin ? options : options with { Margin = 10 };
        if (document.HasErrors)
            return null;
        int[] rows = ArrayPool<int>.Shared.Rent(document.NodeCount);
        try {
            rows.AsSpan(0, document.NodeCount).Fill(-1);
            return ArrangeCore(document, effective, beta, colors, ref caption, rows, out titleRuns);
        }
        finally {
            ArrayPool<int>.Shared.Return(rows);
        }
    }

    private static PixelGraph? ArrangeCore(MermaidDocument document, in LayoutSettings options, in C4Configuration.C4BetaMetrics beta, in C4BetaThemeColors colors, ref string? caption, Span<int> rows, out List<PixelTextLine>? titleRuns) {
        titleRuns = null;
        Span<float?> fontSizes = stackalloc float?[C4Configuration.C4FontCount];
        C4Configuration.C4FontFamilies fontFamilies = default;
        Span<int?> fontWeights = stackalloc int?[C4Configuration.C4FontCount];
        C4Configuration.C4Metrics metrics = C4Configuration.C4Geometry(document, fontSizes, fontFamilies, options, fontWeights);
        C4Fonts.Cache fonts = default;
        var styles = new C4BetaStyles(document, options.MaxStyleEntries);
        if (styles.Over is { } over) {
            Report(document, over.TargetSpan, DiagnosticCode.StyleLimitExceeded, Cap.Styles(options.MaxStyleEntries, "styled kinds and tags", host: true));
            return null;
        }
        var nodes = new List<Node>();
        var edges = new List<Edge>();
        List<PixelRichLabel>? labels = null;
        int page = (options.Theme?.Background ?? 0xffffff).Rgb;
        string direction = "TB";
        bool dynamic = false;
        foreach (C4BetaDiagram diagram in document.Descendants<C4BetaDiagram>())
            dynamic = diagram.Kind == C4DiagramKind.Dynamic;
        foreach (C4BetaDirection setting in document.Descendants<C4BetaDirection>())
            direction = DiagramDirections.Keyword(setting.Direction);
        foreach (Title title in document.Descendants<Title>()) {
            if (!ValidLabel(document, title.Text, title.TextSpan, options.MaxLabelLength))
                return null;
            C4BetaLabels.Field field = C4BetaLabels.ReadLiteral(document, title.TextSpan, beta.MarkdownAlwaysOn);
            if (!ValidLabel(document, field.Text, title.TextSpan, options.MaxLabelLength))
                return null;
            caption = field.Text;
            titleRuns = field.Runs;
        }
        foreach (C4BetaElement element in document.Descendants<C4BetaElement>()) {
            if (nodes.Count >= Math.Min(options.MaxNodes, C4Layout.MaxElements)) {
                document.FailOnce(element.Node.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(options.MaxNodes, C4Layout.MaxElements, "elements"));
                return null;
            }
            int parent = element.Node.Parent.Is<C4BetaElement>() ? rows[element.Node.Parent.Index] : -1;
            int depth = 0;
            for (int ancestor = parent; ancestor >= 0; ancestor = nodes[ancestor].Parent)
                depth++;
            if (element.IsBoundary && depth >= options.MaxDepth) {
                Report(document, element.IdSpan, DiagnosticCode.NestingTooDeep, Cap.Depth(options.MaxDepth, "Boundaries", host: true));
                return null;
            }
            if (!WithinLabelBudget(document, element.NameSpan, options.MaxLabelLength)
                || !WithinLabelBudget(document, element.DescriptionSpan, options.MaxLabelLength)
                || !WithinLabelBudget(document, element.TechnologySpan, options.MaxLabelLength)
                || !WithinLabelBudget(document, element.InstancesSpan, options.MaxLabelLength)) {
                return null;
            }

            C4BetaLabels.Field name = C4BetaLabels.Read(document, element.NameSpan, Form(element.NameForm, beta.MarkdownAlwaysOn));
            string type = Type(document, element, beta.Shows(element.Kind), beta.MarkdownAlwaysOn, out List<PixelTextLine>? typeRuns);
            C4BetaLabels.Field description = C4BetaLabels.Read(document, element.DescriptionSpan, Form(element.DescriptionForm, beta.MarkdownAlwaysOn));
            string label = Join(name.Text, type, description.Text);
            if (!ValidLabel(document, label, element.Node.Span, options.MaxLabelLength)) {
                return null;
            }
            bool external = HasTag(element.Node, "external");
            int ink = external ? 0x6c6c6c : element.Kind switch {
                C4BetaElementKind.Person => 0x08427b,
                C4BetaElementKind.SoftwareSystem => 0x1168bd,
                C4BetaElementKind.Component => 0x216ec8,
                C4BetaElementKind.InfrastructureNode => 0x6b6b6b,
                _ => 0x296eb8,
            };
            // A translucent colour shows what lies under it: an element sits on its boundary's fill, else on the page.
            int backdrop = parent >= 0 && !nodes[parent].Style.Fill.IsDefault ? nodes[parent].Style.Fill.Over(page) : page;
            // Mermaid 13 (diagram-c4 beta/paint.ts): a card fills the page's background and a boundary is not filled, so it shows
            // what lies under it. Every c4-beta boundary, a deployment node's too, is framed in 7 7 dashes (render/render.ts: only the
            // legacy Deployment_Node carries the solid nodeKind frame).
            SceneStyle style = element.IsBoundary
                ? new SceneStyle { Stroke = TextColor.Of(0x687385), Fill = TextColor.Of(backdrop), StrokeDash = (7, 7) }
                : new() { Stroke = TextColor.Of(ink), Fill = TextColor.Of(page), Color = TextColor.Of(ink) };
            style = style.Merge(element.IsBoundary
                ? new SceneStyle { Stroke = colors[C4BetaThemeColors.Role.Boundary], Color = colors[C4BetaThemeColors.Role.Boundary] }
                : new SceneStyle { Stroke = colors.Border(element.Kind, external), Color = colors.Text(element.Kind, external) });
            C4BetaStyles.Keys keys = styles.Of(element.Node, element.KindSpan);
            SceneStyle authored = ResolveStyle(document, keys, false, backdrop, style.Fill.IsDefault ? backdrop : style.Fill.Rgb);
            style = style.Merge(authored);
            // The theme's ink stays where it reads on the author's fill, as in every other type (render/paint.ts, theme.ink).
            if (authored.Color.IsDefault && PixelChart.Ground(authored.Fill, backdrop, out int ground)) {
                style = style with {
                    Color = !style.Color.IsDefault && PixelChart.ContrastRatio(style.Color.Over(ground), ground) >= 4.5 ? TextColor.Of(style.Color.Over(ground))
                    : TextColor.Of(options.Theme is { } theme ? PixelChart.ReadableOn(theme.NodeText.Rgb, ground) : PixelChart.ReadableContrast(ground))
                };
            }

            rows[element.Node.Index] = nodes.Count;
            float wrapWidth = element.Kind == C4BetaElementKind.Person && !element.IsBoundary && metrics.WrapElements is not false && beta.PersonWrappingWidth is float wrap ? MathF.Max(32, wrap) : 0;
            if (name.Runs is not null || typeRuns is not null || description.Runs is not null || wrapWidth > 0) {
                labels ??= [];
                labels.Add(new(nodes.Count, name.Runs, description.Runs) { WrapWidth = wrapWidth, C4Type = typeRuns });
            }
            nodes.Add(new Node(element.Id.ToString()) {
                SourceSpan = element.Node.Span,
                Ast = AstNames.On ? new("element:", element.Id.ToString()) : null,
                Parent = parent,
                Label = label,
                C4Sections = [name.Text, type, description.Text],
                Shape = element.IsBoundary ? ShapeKind.Cluster : keys.Cylinder ? PixelShapes.Mermaid13Cylinder
                    : element.Kind == C4BetaElementKind.Person ? PixelShapes.C4Person : PixelShapes.C4Box,
                Style = style,
                MinPixelWidth = element.IsBoundary ? 0 : 160,
                PixelFont = C4Fonts.Resolve(element.IsBoundary ? C4Configuration.C4BoundaryFontIndex : FontRole(element.Kind, external), fontSizes, fontFamilies, fontWeights, fonts),
            });
        }
        foreach (C4BetaRelation relation in document.Descendants<C4BetaRelation>()) {
            if (edges.Count >= Math.Min(options.MaxEdges, C4Layout.MaxRelationships)) {
                document.FailOnce(relation.Node.Span, DiagnosticCode.TooManyEdges, Cap.Edges(options.MaxEdges, C4Layout.MaxRelationships, "relations"));
                return null;
            }
            if (!WithinLabelBudget(document, relation.DescriptionSpan, options.MaxLabelLength)
                || !WithinLabelBudget(document, relation.TechnologySpan, options.MaxLabelLength)) {
                return null;
            }

            string label = RelationLabel(document, relation, dynamic, beta.MarkdownAlwaysOn, out List<PixelTextLine>? runs);
            if (!ValidLabel(document, label, relation.Node.Span, options.MaxLabelLength)) {
                return null;
            }
            int from = document.FindId(relation.From), to = document.FindId(relation.To);
            if (from < 0 || to < 0)
                return null;
            if (label.Length > 0) {
                labels ??= [];
                labels.Add(new(~edges.Count, runs, null));
            }
            TextColor labelBackground = colors[C4BetaThemeColors.Role.EdgeBackground];
            SceneStyle relationStyle = ResolveStyle(document, styles.Of(relation.Node, default), true, page, labelBackground.IsDefault ? page : labelBackground.Rgb);
            edges.Add(new Edge(rows[from], rows[to], label, relation.Kind != C4BetaRelationKind.Undirected, false) {
                SourceSpan = relation.Node.Span,
                FromArrow = relation.Kind == C4BetaRelationKind.Bidirectional,
                FromGroup = nodes[rows[from]].Shape == ShapeKind.Cluster,
                ToGroup = nodes[rows[to]].Shape == ShapeKind.Cluster,
                Style = new SceneStyle { Stroke = colors[C4BetaThemeColors.Role.Relation], Color = colors[C4BetaThemeColors.Role.EdgeLabel] }
                    .Merge(relationStyle) with { Fill = labelBackground },
                // A style's stroke paints the arrowheads too; c4RelationColor paints only the line (beta/paint.ts:211-218).
                HeadColor = relationStyle.Stroke.IsDefault && options.Theme is { } theme ? TextColor.Of(theme.Text) : relationStyle.Stroke,
                PixelFont = C4Fonts.Resolve(C4Configuration.C4MessageFontIndex, fontSizes, fontFamilies, fontWeights, fonts),
            });
        }
        // 80 px between elements in one rank and 60 between ranks (diagram-c4 beta/metrics.ts nodeSpacing, rankSpacing), unless the
        // host sets its own.
        LayoutSettings spaced = options with {
            NodeSpacing = options.NodeSpacing == 50 ? 80 : options.NodeSpacing,
            RankSpacing = options.RankSpacing == 50 ? 60 : options.RankSpacing,
        };
        C4GridSpacing spacing = new(null, null, metrics.ShapeMargin) {
            NodeWidth = metrics.Width ?? 216,
            NodePadding = metrics.ShapePadding ?? 20,
            WrapElements = metrics.WrapElements,
            WrapOthers = metrics.WrapOthers,
            WrapTitle = metrics.WrapOthers,
            TitleRow = C4GridSpacing.Mermaid13TitleRow,
            BoundaryRelations = true,
        };
        PixelGraph? graph = Arranged();
        // A title that a line runs through moves aside; a frame too narrow for that gets the room.
        if (graph is not null && (direction is "BT" || graph.RunsDown) && graph.ReserveHeaderRoom(nodes))
            graph = Arranged() ?? graph;
        graph?.Graph.FrameDrawn(options.Margin);
        if (graph is not null && options.Width is float available && graph.Graph.Width > available
            && metrics.Width is null && metrics.WrapElements is not false) {
            bool changed = false;
            for (int i = 0; i < nodes.Count; i++) {
                PixelGraph.Box box = graph.Boxes[i];
                if (box.IsCluster && metrics.WrapOthers is false)
                    continue;
                float minimum = box.Text.Font.Size * 4;
                if (!box.IsCluster && metrics.ShapePadding is null && nodes[i].MinPixelWidth > minimum) {
                    nodes[i].MinPixelWidth = minimum;
                    changed = true;
                }
                // Retain every other measured reserve, including siblings, compound padding and routes.
                float wrap = MathF.Max(box.Text.Font.Size * 6, available - (graph.Graph.Width - box.LabelSize.X));
                if (box.LabelSize.X <= wrap)
                    continue;
                nodes[i].PixelWrapWidth = wrap;
                changed = true;
            }
            if (changed) {
                // Too narrow for them, the elements stand as close as in every other type.
                var fitted = PixelGraph.Arrange(nodes, edges, [], graph.RunsDown ? "TB" : direction, options, responsiveLayout: true,
                    c4Spacing: spacing with { NodeWidth = metrics.Width, NodePadding = metrics.ShapePadding, CompactElements = metrics.ShapePadding is null }, richLabels: labels, compoundPadding: metrics.ShapeMargin, routing: EdgeRouting.Stepped);
                fitted?.Graph.FrameDrawn(options.Margin);
                if (fitted is not null && fitted.Graph.Width < graph.Graph.Width)
                    graph = fitted;
            }
        }
        if (graph is null) {
            MermaidLimits.FailLayout(document, document.Row(1).Span);
        }
        else {
            graph.AvoidHeaderEdges = true;
            MermaidLimits.ReportSimplified(document, graph.Graph.Simplified);
        }
        return graph;

        // c4ShapeMargin inside a frame (beta/prepare.ts pxGraph). On a page too narrow the gaps close up, and a sideways drawing turns
        // down, as in every layered type (core/src/layout/layered/index.ts).
        PixelGraph? Arranged() {
            return PixelGraph.Arrange(nodes, edges, [], direction, spaced, responsiveLayout: true,
            c4Spacing: spacing, richLabels: labels, compoundPadding: metrics.ShapeMargin ?? 50, routing: EdgeRouting.Stepped);
        }
    }

    private static int FontRole(C4BetaElementKind kind, bool external) => (int)(kind switch {
        C4BetaElementKind.Person => C4ElementKind.Person,
        C4BetaElementKind.SoftwareSystem => C4ElementKind.System,
        C4BetaElementKind.Component => C4ElementKind.Component,
        _ => C4ElementKind.Container,
    }) + (external ? 1 : 0);

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        scene = new PixelSceneBuilder(options.DrawnOnce);
        size = default;
        if (Arrange(document, options, ref caption, out LayoutSettings effective, out List<PixelTextLine>? titleRuns, out C4BetaThemeColors colors) is not { } graph)
            return false;
        using LayeredGraph layout = graph.Graph;
        size = graph.Draw(scene, caption, captionRuns: titleRuns, captionColor: colors[C4BetaThemeColors.Role.Title].IsDefault ? null : colors[C4BetaThemeColors.Role.Title].Rgb, useEdgeLabelFill: true, captionWrapWidth: C4Caption.WrapWidth(effective, effective.Margin));
        bool legend = true;
        foreach (C4BetaLegend setting in document.Descendants<C4BetaLegend>())
            legend = setting.IsVisible;
        if (legend)
            size = Legend(document, effective, colors, scene, size);
        return true;
    }

    /// <summary>
    /// Mermaid 13's text output (diagram-c4's ascii.ts over beta/cells.ts): the same graph laid out in cells, each element a box (rounded, or
    /// capped for a cylinder) with its name, <c>[Kind: technology]</c> and description, a boundary a frame, a relation's <c>[technology]</c>
    /// after its label. The legend, whose swatches key colours, is dropped with a warning, as Mermaid 13 drops it.
    /// </summary>
    internal static bool Arrange(MermaidDocument document, int width, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        C4Configuration.C4BetaMetrics beta = C4Configuration.C4BetaGeometry(document);
        var nodes = new List<Node>();
        var edges = new List<Edge>();
        string direction = "TB";
        string? title = null;
        SourceSpan keyword = default;
        bool dynamic = false, groups = false, legend = true;
        foreach (C4BetaDiagram diagram in document.Descendants<C4BetaDiagram>())
            (dynamic, keyword) = (diagram.Kind == C4DiagramKind.Dynamic, diagram.KeywordSpan);
        foreach (C4BetaDirection setting in document.Descendants<C4BetaDirection>())
            direction = DiagramDirections.Keyword(setting.Direction);
        foreach (C4BetaLegend setting in document.Descendants<C4BetaLegend>())
            legend = setting.IsVisible;
        foreach (Title statement in document.Descendants<Title>()) {
            title = C4BetaLabels.ReadLiteral(document, statement.TextSpan, beta.MarkdownAlwaysOn).Text;
            if (!SyntaxReader.ValidDiagramLabel(title, literal: true))
                return document.FailOnce(statement.TextSpan, DiagnosticCode.InvalidLabelText);
        }
        var styles = new C4BetaStyles(document);
        if (styles.Over is { } over)
            return document.FailOnce(over.TargetSpan, DiagnosticCode.StyleLimitExceeded, Cap.Styles(MermaidLimits.MaxStyleEntries, "styled kinds and tags", host: false));
        int[] rows = ArrayPool<int>.Shared.Rent(document.NodeCount);
        try {
            rows.AsSpan(0, document.NodeCount).Fill(-1);
            foreach (C4BetaElement element in document.Descendants<C4BetaElement>()) {
                if (nodes.Count >= C4Layout.MaxElements)
                    return document.FailOnce(element.Node.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(C4Layout.MaxElements, "elements", host: false));
                int parent = element.Node.Parent.Is<C4BetaElement>() ? rows[element.Node.Parent.Index] : -1;
                int depth = 0;
                for (int ancestor = parent; ancestor >= 0; ancestor = nodes[ancestor].Parent)
                    depth++;
                if (element.IsBoundary && depth >= C4Layout.MaxDepth)
                    return document.FailOnce(element.IdSpan, DiagnosticCode.NestingTooDeep, Cap.Depth(C4Layout.MaxDepth, "Boundaries", host: false));
                string label = Join(C4BetaLabels.Read(document, element.NameSpan, Form(element.NameForm, beta.MarkdownAlwaysOn)).Text,
                    Type(document, element, beta.Shows(element.Kind), beta.MarkdownAlwaysOn, out _),
                    C4BetaLabels.Read(document, element.DescriptionSpan, Form(element.DescriptionForm, beta.MarkdownAlwaysOn)).Text);
                if (!SyntaxReader.ValidDiagramLabel(label, literal: true))
                    return document.FailOnce(element.Node.Span, DiagnosticCode.InvalidLabelText);
                C4BetaStyles.Keys keys = styles.Of(element.Node, element.KindSpan);
                rows[element.Node.Index] = nodes.Count;
                groups |= element.IsBoundary;
                nodes.Add(new Node(element.Id.ToString()) {
                    SourceSpan = element.Node.Span,
                    Parent = parent,
                    Label = label,
                    Shape = element.IsBoundary ? ShapeKind.Cluster : keys.Cylinder ? ShapeKind.Cylinder : ShapeKind.RoundedRectangle,
                    Style = ResolveStyle(document, keys, false, 0xffffff, 0xffffff),
                });
            }
            foreach (C4BetaRelation relation in document.Descendants<C4BetaRelation>()) {
                if (edges.Count >= C4Layout.MaxRelationships)
                    return document.FailOnce(relation.Node.Span, DiagnosticCode.TooManyEdges, Cap.Edges(C4Layout.MaxRelationships, "relations", host: false));
                string label = RelationLabel(document, relation, dynamic, beta.MarkdownAlwaysOn, out _).Replace('\n', ' ');
                if (!SyntaxReader.ValidDiagramLabel(label, literal: true))
                    return document.FailOnce(relation.Node.Span, DiagnosticCode.InvalidLabelText);
                int from = document.FindId(relation.From), to = document.FindId(relation.To);
                if (from < 0 || to < 0)
                    return document.FailOnce(relation.Node.Span, DiagnosticCode.InvalidEdge);
                edges.Add(new Edge(rows[from], rows[to], label, relation.Kind != C4BetaRelationKind.Undirected, false) {
                    SourceSpan = relation.Node.Span,
                    FromArrow = relation.Kind == C4BetaRelationKind.Bidirectional,
                    Style = ResolveStyle(document, styles.Of(relation.Node, default), true, 0xffffff, 0xffffff),
                });
            }
        }
        finally {
            ArrayPool<int>.Shared.Return(rows);
        }
        if (nodes.Count == 0)
            return SceneComposer.TitleAlone(document, title, keyword, width, out scene);
        if (!MermaidLimits.FitsCellLayout(document, nodes.Count))
            return false;
        if (legend)
            TextDrops.Warn(document, keyword, "legend (its swatches key colours)");
        TextDrops.Accessibility(document);
        bool arranged = (groups
            ? ArrangeCompound(nodes, edges, direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene)
            : GraphLayout.Arrange(nodes, edges, direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene))
            && SceneComposer.Caption(scene!, title, width, out scene);
        return arranged || document.FailOnce(keyword, DiagnosticCode.LayoutFailed);
    }

    private readonly record struct LegendEntry(string Label, SceneStyle Style);

    private static Vector2 Legend(MermaidDocument document, in LayoutSettings options, in C4BetaThemeColors palette, PixelSceneBuilder scene, Vector2 size) {
        var entries = new List<LegendEntry>();
        int page = (options.Theme?.Background ?? 0xffffff).Rgb;
        int kinds = 0;
        var styles = new C4BetaStyles(document, options.MaxStyleEntries);
        foreach (C4BetaElement element in document.Descendants<C4BetaElement>()) {
            if (element.IsBoundary)
                continue;
            bool external = HasTag(element.Node, "external");
            int bit = 1 << ((int)element.Kind + (external ? 7 : 0));
            if ((kinds & bit) != 0)
                continue;
            kinds |= bit;
            SceneStyle style = ResolveStyle(document, styles.Of(document.Text(element.KindSpan)), false, page, page);
            int stroke = external ? 0x6c6c6c : element.Kind switch {
                C4BetaElementKind.Person => 0x08427b,
                C4BetaElementKind.SoftwareSystem => 0x1168bd,
                C4BetaElementKind.Component => 0x216ec8,
                C4BetaElementKind.InfrastructureNode => 0x6b6b6b,
                _ => 0x296eb8,
            };
            TextColor border = palette.Border(element.Kind, external);
            style = new SceneStyle { Stroke = border.IsDefault ? TextColor.Of(stroke) : border }.Merge(style);
            entries.Add(new(external ? string.Concat("External ", KindName(element.Kind)) : KindName(element.Kind), style));
        }
        var tags = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string>.AlternateLookup<ReadOnlySpan<char>> used = tags.GetAlternateLookup<ReadOnlySpan<char>>();
        foreach (C4BetaTag tag in document.Descendants<C4BetaTag>())
            used.Add(tag.Name);
        foreach ((string name, C4BetaStyles.Keys keys) in styles.All) {
            if (!tags.Contains(name))
                continue;
            SceneStyle colors = ResolveStyle(document, keys, false, page, page);
            if (!colors.Fill.IsDefault || !colors.Stroke.IsDefault)
                entries.Add(new(name, colors));
        }
        if (entries.Count == 0)
            return size;
        Span<float?> fontSizes = stackalloc float?[C4Configuration.C4FontCount];
        C4Configuration.C4FontFamilies fontFamilies = default;
        Span<int?> fontWeights = stackalloc int?[C4Configuration.C4FontCount];
        C4Configuration.C4Geometry(document, fontSizes, fontFamilies, options, fontWeights);
        C4Fonts.Cache fonts = default;
        PixelFontOverride? titleOverride = C4Fonts.Resolve(C4Configuration.C4BoundaryFontIndex, fontSizes, fontFamilies, fontWeights, fonts);
        PixelFontOverride? rowOverride = C4Fonts.Resolve(C4Configuration.C4MessageFontIndex, fontSizes, fontFamilies, fontWeights, fonts);
        // The heading is in the boundary font, 14 px, and the rows in the relations', 12 px (beta/legend.ts measureLegend).
        float unit = options.Font.Size / 16;
        LabelFont titleFont = options.Font with { Size = 14 * unit }, font = options.Font with { Size = 12 * unit };
        titleFont = titleOverride?.Apply(titleFont) ?? titleFont;
        font = rowOverride?.Apply(font) ?? font;
        bool rowBold = rowOverride?.Bold == true;
        // 24 px under the drawing, 12 px swatches 6 px from their text, rows 6 px apart (diagram-c4 beta/metrics.ts).
        float margin = options.Margin, side = 12 * unit, gap = 6 * unit;
        float top = size.Y - margin + (24 * unit);
        var title = new PixelText("Legend".AsMemory(), titleFont, float.PositiveInfinity, true);
        title.Draw(scene, new(margin + (title.Size.X / 2), top + (title.Size.Y / 2)), PixelScene.Foreground, LabelDecoration.Bold);
        float width = MathF.Max(size.X, title.Size.X + (margin * 2));
        top += title.Size.Y + gap;
        float wrap = options.Width is float available ? MathF.Max(font.Size * 4, available - (margin * 2) - side - gap) : options.WrapWidth;
        foreach (LegendEntry entry in entries) {
            var text = new PixelText(entry.Label.AsMemory(), font, wrap, rowBold, breakLongWords: true);
            float height = MathF.Max(side, text.Size.Y);
            Vector2 min = new(margin, top + ((height - side) / 2)), max = min + new Vector2(side);
            if (!entry.Style.Fill.IsDefault)
                scene.FillRectangle(min, max, 0, entry.Style.Fill.Paint);
            scene.StrokeRectangle(min, max, 0, entry.Style.Stroke.IsDefault ? PixelScene.Foreground : entry.Style.Stroke.Paint, entry.Style.LineWidth(2));
            text.Draw(scene, new(margin + side + gap + (text.Size.X / 2), top + (height / 2)), PixelScene.Foreground, rowBold ? LabelDecoration.Bold : LabelDecoration.None);
            width = MathF.Max(width, (margin * 2) + side + gap + text.Size.X);
            top += height + gap;
        }
        return new(width, top - gap + margin);
    }

    private static bool WithinLabelBudget(MermaidDocument document, SourceSpan span, int maximum) {
        if (C4BetaText.DecodedLength(document.Text(span)) <= maximum)
            return true;
        Report(document, span, DiagnosticCode.TextTooLong, Cap.Length(maximum, "A label", host: true));
        return false;
    }

    private static bool ValidLabel(MermaidDocument document, ReadOnlySpan<char> label, SourceSpan span, int maximum) {
        if (SyntaxReader.ValidDiagramLabel(label, literal: true, maxLength: maximum))
            return true;
        Report(document, span, label.Length > maximum ? DiagnosticCode.TextTooLong : DiagnosticCode.InvalidLabelText, Cap.Length(maximum, "A label", host: true, label.Length));
        return false;
    }

    private static TextForm Form(TextForm form, bool markdown) => markdown ? form | TextForm.Markdown : form;

    private static string Type(MermaidDocument document, C4BetaElement element, bool showStereotype, bool markdown, out List<PixelTextLine>? runs) {
        runs = null;
        bool technology = element.Kind is not (C4BetaElementKind.Person or C4BetaElementKind.SoftwareSystem) && element.TechnologySpan.Length > 0;
        bool instances = element.IsBoundary && element.Kind == C4BetaElementKind.DeploymentNode && element.InstancesSpan.Length > 0;
        C4BetaLabels.Field? tech = technology && C4BetaLabels.NeedsMarkup(element.Technology, Form(element.TechnologyForm, markdown))
            ? C4BetaLabels.Read(document, element.TechnologySpan, Form(element.TechnologyForm, markdown)) : null;
        C4BetaLabels.Field? count = instances && C4BetaLabels.NeedsMarkup(element.Instances, Form(element.InstancesForm, markdown))
            ? C4BetaLabels.Read(document, element.InstancesSpan, Form(element.InstancesForm, markdown)) : null;
        string kind = element.IsBoundary || !showStereotype ? string.Empty : KindName(element.Kind);
        int technologyLength = tech?.Text.Length ?? (technology ? C4BetaText.DecodedLength(element.Technology) : 0);
        int instanceLength = count?.Text.Length ?? (instances ? C4BetaText.DecodedLength(element.Instances) : 0);
        int bracket = kind.Length + technologyLength;
        int length = bracket == 0 ? 0 : bracket + 2 + (kind.Length > 0 && technologyLength > 0 ? 2 : 0);
        length += instanceLength == 0 ? 0 : instanceLength + (length > 0 ? 2 : 1);
        string text = string.Create(length, (element, kind, technologyLength, instanceLength, Technology: tech?.Text, Instances: count?.Text), static (target, state) => {
            int at = 0;
            if (state.kind.Length + state.technologyLength > 0) {
                target[at++] = '[';
                state.kind.AsSpan().CopyTo(target[at..]);
                at += state.kind.Length;
                if (state.kind.Length > 0 && state.technologyLength > 0) {
                    target[at++] = ':';
                    target[at++] = ' ';
                }
                if (state.technologyLength > 0) {
                    if (state.Technology is { } technologyText) {
                        technologyText.AsSpan().CopyTo(target[at..]);
                        at += technologyText.Length;
                    }
                    else {
                        at += C4BetaText.Write(state.element.Technology, target[at..]);
                    }
                }
                target[at++] = ']';
            }
            if (state.instanceLength > 0) {
                if (at > 0)
                    target[at++] = ' ';
                target[at++] = 'x';
                if (state.Instances is { } instanceText)
                    instanceText.AsSpan().CopyTo(target[at..]);
                else
                    C4BetaText.Write(state.element.Instances, target[at..]);
            }
        });
        if (tech?.Runs is null && count?.Runs is null)
            return text;
        runs = [];
        if (bracket > 0) {
            C4BetaLabels.Append(runs, "[");
            C4BetaLabels.Append(runs, kind);
            if (kind.Length > 0 && technologyLength > 0)
                C4BetaLabels.Append(runs, ": ");
            if (technologyLength > 0)
                C4BetaLabels.Append(runs, tech ?? new(C4BetaText.Decode(document, element.TechnologySpan), null));
            C4BetaLabels.Append(runs, "]");
        }
        if (instanceLength > 0) {
            C4BetaLabels.Append(runs, bracket > 0 ? " x" : "x");
            C4BetaLabels.Append(runs, count ?? new(C4BetaText.Decode(document, element.InstancesSpan), null));
        }
        return text;
    }

    internal static string KindName(C4BetaElementKind kind) => kind switch {
        C4BetaElementKind.Person => "Person",
        C4BetaElementKind.SoftwareSystem => "Software System",
        C4BetaElementKind.Container => "Container",
        C4BetaElementKind.Component => "Component",
        C4BetaElementKind.Group => "Group",
        C4BetaElementKind.DeploymentNode => "Deployment Node",
        _ => "Infrastructure Node",
    };

    private static string Join(string name, string type, string description) => string.Concat(name, type.Length > 0 ? "\n" : "", type, description.Length > 0 ? "\n" : "", description);

    private static string RelationLabel(MermaidDocument document, C4BetaRelation relation, bool dynamic, bool markdown, out List<PixelTextLine> runs) {
        C4BetaLabels.Field descriptionField = C4BetaLabels.Read(document, relation.DescriptionSpan, Form(relation.DescriptionForm, markdown));
        C4BetaLabels.Field technology = C4BetaLabels.Read(document, relation.TechnologySpan, Form(relation.TechnologyForm, markdown));
        string description = descriptionField.Text;
        // The description is bold and [technology] italic (diagram-c4 beta/prepare.ts measureEdge).
        runs = [];
        if (dynamic && relation.Step is double step) {
            Span<char> number = stackalloc char[32];
            int length = JavaScriptNumber.Write(step, number);
            description = string.Concat(number[..length], ". ", description);
            C4BetaLabels.Append(runs, string.Concat(number[..length], ". "), LabelDecoration.Bold);
        }
        C4BetaLabels.Append(runs, descriptionField, LabelDecoration.Bold);
        if (technology.Text.Length > 0) {
            C4BetaLabels.Append(runs, description.Length > 0 ? "\n[" : "[", LabelDecoration.Italic);
            C4BetaLabels.Append(runs, technology, LabelDecoration.Italic);
            C4BetaLabels.Append(runs, "]", LabelDecoration.Italic);
        }
        return technology.Text.Length == 0 ? description : string.Concat(description, description.Length > 0 ? "\n[" : "[", technology.Text, "]");
    }

    private static bool HasTag(SyntaxNode node, ReadOnlySpan<char> name) {
        foreach (C4BetaTag tag in node.Children<C4BetaTag>()) {
            if (tag.Name.SequenceEqual(name))
                return true;
        }

        return false;
    }

    /// <summary>
    /// A style's colours, each one with an alpha channel drawn over what lies under it, as the browser composites
    /// Mermaid's paint attributes (beta/paint.ts:88-98, render/paint.ts:153-167): a fill over
    /// <paramref name="backdrop"/>, a stroke (the fill when none is given) and the text over that fill, else over the
    /// backdrop and <paramref name="textBackdrop"/>.
    /// </summary>
    private static SceneStyle ResolveStyle(MermaidDocument document, in C4BetaStyles.Keys keys, bool relation, int backdrop, int textBackdrop) {
        TextColor fillColor = Color(document, keys.Fill, backdrop);
        // The outline straddles the body's edge; its inner half, the half that shows, lies over the fill.
        int under = fillColor.IsDefault ? backdrop : fillColor.Rgb;
        TextColor strokeColor = Color(document, keys.Stroke.Length > 0 ? keys.Stroke : keys.Fill, under);
        TextColor textColor = Color(document, keys.Color, relation ? textBackdrop : fillColor.IsDefault ? textBackdrop : under);
        if (textColor.Alpha == 0) {
            // Words that paint nothing would be lost: they keep their ink.
            Report(document, keys.Color, DiagnosticCode.NotRendered);
            textColor = default;
        }
        SceneStyle result = new() { Stroke = strokeColor, Fill = fillColor, Color = textColor };
        if (relation)
            result = result with { StrokeDash = document.Text(keys.Line) switch { "dotted" => (2, 2), "dashed" => (3, 3), _ => (0, 0) } };
        return result;
    }

    private static TextColor Color(MermaidDocument document, SourceSpan value, int backdrop) {
        if (value.Length == 0)
            return default;
        ReadOnlySpan<char> raw = document.Text(value);
        if (TextColor.TryParse(raw, out TextColor parsed))
            return parsed;
        if (ThemeVariables.TryColorComponents(raw, out int rgb, out double alpha))
            return alpha >= 1 ? TextColor.Of(rgb) : TextColor.FromInk(new RgbaColor(rgb, (byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255)));
        Report(document, value, DiagnosticCode.NotRendered);
        return default;
    }

    private static void Report(MermaidDocument document, SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == code && diagnostic.Span == span)
                return;
        }

        document.Report(code == DiagnosticCode.NotRendered ? DiagnosticSeverity.Info : DiagnosticSeverity.Warning, span, code, cap);
    }
}
