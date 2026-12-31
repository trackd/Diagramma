using System.Numerics;
using Diagramma.Layout.Pixels;
using static Diagramma.Layout.Cells.GraphLayout;
using static Diagramma.Mermaid.Parsing.Styles.StyleDirectives;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Requirement;

/// <summary>
/// Requirement scene path: parse into a <see cref="MermaidDocument"/>, then lay the definitions out as class boxes (a
/// <c>&lt;&lt;Kind&gt;&gt;</c> and name header, one line per field) joined by <c>&lt;&lt;relation&gt;&gt;</c> edges, labelled as Mermaid 13 labels both outputs. Renderer limits are 3xx diagnostics.
/// </summary>
internal static class RequirementLayout {
    // Tighter than Mermaid 13's limits (deliberate-differences.json, "Size limits"). The cell path and the grid and swimlane
    // engines keep 2,000 definitions and 2,000 relationships: at 10,000 with 5,000, grid takes 6 s and swimlane over 40 s. The
    // layered, tidy-tree and compass engines take Mermaid's 10,000 definitions, and compass its 5,000 relationships too; with
    // 5,000 random ones layered takes 1.8 s and tidy-tree about 3 s, so layered keeps 4,000 (1.4 s) and tidy-tree 2,000.
    internal const int MaxDefinitions = 2000;
    internal const int MaxRelationships = 2000;
    internal const int MaxLayeredRelationships = 4000;

    /// <summary>The definitions and relationships a requirement diagram may have: on the cell path, or in pixels under <paramref name="engine"/>.</summary>
    internal static (int Nodes, int Edges) Caps(bool pixels, GraphEngine engine) => !pixels ? (MaxDefinitions, MaxRelationships) : engine switch {
        GraphEngine.Default => (MermaidLimits.MaxNodes, MaxLayeredRelationships),
        GraphEngine.Compass => (MermaidLimits.MaxNodes, MermaidLimits.MaxEdges),
        GraphEngine.TidyTree => (MermaidLimits.MaxNodes, MaxRelationships),
        _ => (MaxDefinitions, MaxRelationships),
    };

    internal static bool Arrange(MermaidDocument document, int width, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        var nodes = new List<Node>();
        var edges = new List<Edge>();
        string direction = "TB";
        string? title = null;
        if (!Read(document, nodes, edges, out SourceSpan keyword, ref direction, ref title, false, out _) || !MermaidLimits.FitsCellLayout(document, nodes.Count))
            return false;
        return (GraphLayout.Arrange(nodes, edges, direction.AsMemory(), document.SourceMemory, MermaidLimits.TextColumns(width), out scene) && SceneComposer.Caption(scene!, title, width, out scene))
            || document.Fail(keyword, DiagnosticCode.LayoutFailed);
    }

    /// <summary>Arranges a parsed diagram in pixels, from the same rows and with the same limits. Null when it cannot be drawn.</summary>
    internal static PixelGraph? Arrange(MermaidDocument document, in LayoutSettings options, ref string? caption) {
        var nodes = new List<Node>();
        var edges = new List<Edge>();
        string direction = "TB";
        string? title = null;
        if (!Read(document, nodes, edges, out SourceSpan keyword, ref direction, ref title, true, out List<PixelRichLabel>? rich, options.Engine, options.MaxStyleEntries))
            return null;
        // Mermaid 13's requirement paint is one rule table for every family (diagram-requirement theme/table.ts): the box ink
        // reads on its fill, the lines are the line colour and the labels the edge-label ink.
        if (options.Theme is { } modern) {
            foreach (Node node in nodes)
                node.Style = PixelClusters.Ink(node.Style, modern);
        }

        // requirementBackground, requirementBorderColor and requirementTextColor as the author set them: over a palette slot
        // (diagram-requirement render/render.ts boxOutline, D815), under the box's own style.
        Paints paints = options.Theme is { } painted ? Read(document, options, painted) : default;
        if (paints.Box != default) {
            foreach (Node node in nodes)
                node.Style = paints.Box.Merge(node.Style);
        }

        // Palette slots only where the theme writes a palette (shared/src/svg/document.ts paletteSlots): redux-color's family.
        // A slot gives its colours; the outline's width is `requirementBorderSize` (below) unless the author styled the box.
        if (options.Theme?.ReduxColorSlots == true) {
            for (int i = 0; i < nodes.Count; i++)
                nodes[i].Style = options.Theme.SlotStyle(i).Merge(nodes[i].Style) with { StrokeWidth = nodes[i].Style.StrokeWidth };
        }
        // `requirementBorderSize`: 1.3 in the classic family, the theme's `strokeWidth` in the others (diagram-requirement
        // theme/table.ts, render/render.ts:86), an author's value over either.
        LayoutSettings bordered = options.Theme is { } boxTheme && BorderSize(document, options, boxTheme) is float border && border != boxTheme.Tokens.RequirementBorderSize
            ? options with { Theme = boxTheme with { Tokens = boxTheme.Tokens with { RequirementBorderSize = border } } } : options;
        // relationStrokeWidth, relationArrowScale and the tag's relationLabelBackground and relationLabelColor (v12's names, which
        // win over requirementEdgeLabel*: theme/table.ts); an authored tag alone is inked by contrast.
        if (bordered.Theme is { } related && (paints.LineWidth.HasValue || paints.ArrowScale.HasValue || paints.LabelFill.HasValue || paints.LabelInk.HasValue)) {
            int? ink = paints.LabelInk ?? (paints.LabelFill is { } tag ? ThemeReader.LabelInk(related, tag) : null);
            bordered = bordered with {
                Theme = related with {
                    Tokens = related.Tokens with { RelationStrokeWidth = paints.LineWidth ?? related.Tokens.RelationStrokeWidth, RelationArrowScale = paints.ArrowScale ?? related.Tokens.RelationArrowScale },
                    EdgeLabelBackground = paints.LabelFill ?? related.EdgeLabelBackground,
                    EdgeLabelText = ink ?? related.EdgeLabelText,
                }
            };
        }
        if (bordered.Theme is { } theme) {
            for (int i = 0; i < edges.Count; i++)
                edges[i] = edges[i] with { Style = new SceneStyle { Stroke = TextColor.Of(paints.Line ?? theme.Line), Color = TextColor.Of(theme.EdgeLabelText ?? theme.Text) }.Merge(edges[i].Style) };
        }
        caption = title ?? caption;
        (EdgeCurve? curve, EdgeRouting routing) = ThemeReader.TypeRouting(document, curvedByDefault: false);
        if (!MermaidLimits.FitsPixelGraph(document, keyword, nodes.Count, edges.Count, bordered))
            return null;
        var graph = PixelGraph.Arrange(nodes, edges, [], direction, bordered, responsiveLayout: true, requirementDiagram: true, richLabels: rich, routing: routing);
        if (graph is null) {
            MermaidLimits.FailLayout(document, keyword);
        }
        else {
            MermaidLimits.ReportSimplified(document, graph.Graph.Simplified);
            graph.Curve = curve;
            graph.HopStyle = ThemeReader.GraphLineHops(document);
        }
        return graph;
    }

    private readonly record struct Paints(SceneStyle Box, int? Line, float? LineWidth, float? ArrowScale, int? LabelFill, int? LabelInk);

    /// <summary>The requirement theme variables the author set (diagram-requirement render/render.ts paints); an unreadable one is reported and dropped.</summary>
    private static Paints Read(MermaidDocument document, in LayoutSettings options, DiagramTheme theme) {
        if (!options.ReadsSourceTheme || !ThemeReader.HasConfiguration(document))
            return default;
        ThemeReader.Found found = ThemeReader.Read(document);
        IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
        if (variables.Count == 0)
            return default;
        int? fill = Color("requirementBackground"), stroke = Color("requirementBorderColor"), text = Color("requirementTextColor");
        var box = new SceneStyle { Stroke = stroke is { } s ? TextColor.Of(s) : default, Fill = fill is { } f ? TextColor.Of(f) : default, Color = text is { } t ? TextColor.Of(t) : default };
        return new(box, Color("relationColor") ?? Color("canvasLineColor"), Length("relationStrokeWidth", 100), Length("relationArrowScale", 100), Color("relationLabelBackground"), Color("relationLabelColor"));

        int? Color(string key) {
            if (!variables.TryGetValue(key, out string? value))
                return null;
            if (ThemeVariables.TryColor(value, theme.Background.Rgb, out int color))
                return color;
            Warn(key);
            return null;
        }

        float? Length(string key, float max) {
            if (!variables.TryGetValue(key, out string? text))
                return null;
            ReadOnlySpan<char> value = text.AsSpan().Trim();
            if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                value = value[..^2];
            if (float.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float parsed) && parsed >= 0 && parsed <= max)
                return parsed;
            Warn(key);
            return null;
        }

        void Warn(string key) {
            if (found.VariableSpans.TryGetValue(key, out SourceSpan span))
                document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
        }
    }

    /// <summary>
    /// <c>requirementBorderSize</c>: the author's, else the family's token (classic 1.3), else the theme's <c>strokeWidth</c> (the
    /// author's, else the family's 2). Null where the source's theme is not read and the family has no token.
    /// </summary>
    private static float? BorderSize(MermaidDocument document, in LayoutSettings options, DiagramTheme theme) {
        if (options.ReadsSourceTheme && ThemeReader.HasConfiguration(document)) {
            ThemeReader.Found found = ThemeReader.Read(document);
            IReadOnlyDictionary<string, string> variables = options.ResolvedThemeVariables ?? found.Variables;
            if (Length("requirementBorderSize") is float own)
                return own;
            if (theme.Tokens.RequirementBorderSize is null && Length("strokeWidth") is float stroke)
                return stroke;

            float? Length(string key) {
                if (!variables.TryGetValue(key, out string? text))
                    return null;
                ReadOnlySpan<char> value = text.AsSpan().Trim();
                if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                    value = value[..^2];
                if (float.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float parsed) && parsed is >= 0 and <= 100)
                    return parsed;
                if (found.VariableSpans.TryGetValue(key, out SourceSpan span))
                    document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
                return null;
            }
        }
        return theme.Tokens.RequirementBorderSize ?? (theme.Tokens.Family == ThemeFamily.Classic ? null : theme.Tokens.StrokeWidth);
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        scene = new PixelSceneBuilder(options.DrawnOnce);
        size = default;
        if (Arrange(document, options, ref caption) is not { } graph)
            return false;
        using LayeredGraph layout = graph.Graph;
        size = graph.Draw(scene, caption);
        return true;
    }

    /// <summary>A name or value as Mermaid's lexer read it: directives and comment lines cut, CR and CRLF read as LF.</summary>
    private static string Lexed(ReadOnlySpan<char> raw) {
        if (!raw.ContainsAny('%', '\r'))
            return raw.ToString();
        string text = CutText.Cooked(raw);
        return text.Contains('\r', StringComparison.Ordinal) ? text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n') : text;
    }

    /// <summary>A name or field as markdown, after <paramref name="prefix"/>, from the text the lexer kept (<see cref="Lexed"/>).</summary>
    private static MermaidLabelText Markdown(MermaidDocument document, SourceSpan span, string prefix = "") {
        ReadOnlySpan<char> raw = document.Text(span);
        if (!raw.ContainsAny('%', '\r'))
            return MermaidLabelText.ReadMarkdown(document, span, prefix);
        string lexed = Lexed(raw);
        return MermaidLabelText.ReadDecoded(document, span, string.Concat(prefix, Unquote(lexed.AsSpan().Trim())), true);
    }

    /// <summary>Whether a line's runs draw differently from its plain text.</summary>
    private static bool Styled(List<PixelTextRun> runs) {
        foreach (PixelTextRun run in runs) {
            if (run.Styled)
                return true;
        }
        return false;
    }

    /// <summary>The styled runs of one box: its name's lines, and for each body row its one cell (null where the row is plain).</summary>
    private sealed class Runs {
        internal List<PixelTextLine>? Name;
        internal List<List<PixelTextRun>?[]?>? Rows;
    }

    /// <summary>Mermaid's drawn spelling of a risk or verify method, whatever case it was written in.</summary>
    private static string? Canonical(ReadOnlySpan<char> value) => value.Length switch {
        3 when value.Equals("low", StringComparison.OrdinalIgnoreCase) => "Low",
        4 when value.Equals("high", StringComparison.OrdinalIgnoreCase) => "High",
        4 when value.Equals("test", StringComparison.OrdinalIgnoreCase) => "Test",
        6 when value.Equals("medium", StringComparison.OrdinalIgnoreCase) => "Medium",
        8 when value.Equals("analysis", StringComparison.OrdinalIgnoreCase) => "Analysis",
        10 when value.Equals("inspection", StringComparison.OrdinalIgnoreCase) => "Inspection",
        13 when value.Equals("demonstration", StringComparison.OrdinalIgnoreCase) => "Demonstration",
        _ => null,
    };

    /// <summary>A style line; on the text path one Mermaid 13's text cannot read costs only that style (<see cref="TextDrops.Style"/>).</summary>
    private static bool Style(MermaidDocument document, StyleRegistry styles, SourceSpan span, ReadOnlySpan<char> line, bool pixels) =>
        pixels ? styles.Parse(line) : TextDrops.Style(document, styles, span, line, "colours and styles (style, classDef, class)");

    private static bool Read(MermaidDocument document, List<Node> nodes, List<Edge> edges, out SourceSpan keyword, ref string direction, ref string? title, bool pixels, out List<PixelRichLabel>? rich, GraphEngine engine = GraphEngine.Default, int maxStyles = MermaidLimits.MaxStyleEntries) {
        keyword = default;
        rich = null;
        Dictionary<int, Runs>? runs = null;
        // How many boxes the last `classDef default` found defined: the ones after them do not get its styles.
        int defaults = int.MaxValue;
        // Whether each box is an element, and whether one stands before a requirement.
        var elements = new List<bool>();
        bool mixed = false;
        (int maxDefinitions, int maxRelationships) = Caps(pixels, engine);
        var nodeOfRow = new Dictionary<int, int>();
        StyleRegistry? styles = null;
        // Mermaid reads this type's labels as markdown: the name, bare or quoted, and each field's line.
        bool markdown = MermaidLabelText.MarkdownAlwaysOn(document, "requirement", byDefault: true);
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.RequirementDiagram:
                    keyword = document.Data<RequirementDiagramData>(row).Keyword;
                    break;
                case SyntaxKind.Title: {
                    SourceSpan text = new Title(new SyntaxNode(document, row)).TextSpan;
                    title = Decode(document.Text(text));
                    if (!ValidDiagramLabel(title))
                        return document.Fail(text, DiagnosticCode.InvalidLabelText);
                    break;
                }
                case SyntaxKind.RequirementDirection:
                    // Mermaid reads the direction in any case: `direction lr`.
                    direction = document.Text(document.Data<RequirementDirectionData>(row).Value) switch {
                        ['b' or 'B', 't' or 'T'] => "BT",
                        ['l' or 'L', 'r' or 'R'] => "LR",
                        ['r' or 'R', 'l' or 'L'] => "RL",
                        _ => "TB",
                    };
                    break;
                case SyntaxKind.StyleClassAssignment when document.Data<StyleStatementData>(row) is { Flags: StyleFlags.Shorthand } shorthand: {
                    // `a:::c` reaches the boxes defined before it (diagram-requirement parser/builder.ts, D433).
                    ReadOnlySpan<char> names = document.Text(shorthand.Targets);
                    string? kept = Defined(document, nodeOfRow, names, stopAtFirst: false);
                    if (kept is not null)
                        Warn(document, current.Span, DiagnosticCode.NotRendered);
                    if (kept is not { Length: 0 } && !(styles ??= Registry()).Assign(kept ?? names, document.Text(shorthand.Value)))
                        return document.Fail(current.Span, styles?.LimitExceeded == true ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, styles?.Over ?? default);
                    break;
                }
                case SyntaxKind.StyleClassDefinition:
                    if (!Style(document, styles ??= Registry(), current.Span, document.Text(current.Span), pixels))
                        return document.Fail(current.Span, styles.LimitExceeded ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, styles.Over);
                    // `classDef default` reaches the boxes defined before it only (builder.ts defineClass, D433).
                    if (DefinesDefault(document.Text(current.Span)))
                        defaults = nodes.Count;
                    break;
                case SyntaxKind.StyleClassAssignment or SyntaxKind.StyleStatement: {
                    // `class` skips a name no box before it has, and `style` stops at the first (builder.ts, D433).
                    ReadOnlySpan<char> statement = document.Text(current.Span);
                    int word = statement.IndexOf(' ');
                    ReadOnlySpan<char> rest = word < 0 ? default : statement[(word + 1)..].Trim();
                    int separator = word < 0 ? -1 : StyleRegistry.Separator(rest, list: current.Kind == SyntaxKind.StyleClassAssignment);
                    string? kept = separator < 1 ? null : Defined(document, nodeOfRow, rest[..separator], stopAtFirst: current.Kind == SyntaxKind.StyleStatement);
                    if (kept is not null)
                        Warn(document, current.Span, DiagnosticCode.NotRendered);
                    if (kept is { Length: 0 }) {
                        // Nothing is left to style; the statement is still checked.
                        StyleRegistry unused = Registry();
                        if (!Style(document, unused, current.Span, statement, pixels))
                            return document.Fail(current.Span, unused.LimitExceeded ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, unused.Over);
                        break;
                    }
                    if (!Style(document, styles ??= Registry(), current.Span, kept is null ? statement : string.Concat(statement[..(word + 1)], kept, rest[separator..]), pixels))
                        return document.Fail(current.Span, styles.LimitExceeded ? DiagnosticCode.StyleLimitExceeded : DiagnosticCode.InvalidStyle, styles.Over);
                    break;
                }
                case SyntaxKind.RequirementDefinition: {
                    if (document.Data<RequirementDefinitionData>(row).IsDuplicate)
                        break;
                    if (nodes.Count >= maxDefinitions)
                        return document.FailOnce(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maxDefinitions, "definitions", host: false));
                    ref RequirementDefinitionData data = ref document.Data<RequirementDefinitionData>(row);
                    string id = Lexed(document.Text(data.Name));
                    if (!ValidDiagramLabel(id))
                        return document.Fail(data.Name, DiagnosticCode.InvalidLabelText);
                    nodeOfRow[row] = nodes.Count;
                    bool shared = data.Kind == RequirementKind.Element && RequirementSyntaxParser.FindDefinition(document, document.Text(data.Name), element: false) >= 0;
                    // Mermaid 13 writes the same header in text as in SVG (diagram-requirement/src/ascii.ts draws the laid-out labels).
                    string stereotype = "<<" + PixelKindName(data.Kind) + ">>";
                    // Without markdownAlwaysOn a name is a plain label: tags draw and entities decode, and a quoted markdown string
                    // ("`…`") is still markdown (core text/label-source.ts `labelSource`, D797, D927).
                    MermaidLabelText named = markdown ? Markdown(document, data.Name)
                        : id.AsSpan().ContainsAny("#&\\<`") ? MermaidLabelText.ReadText(document, data.Name, data.IsQuoted ? $"\"{id}\"" : id, markdown: false, unquote: true) : new(id, null);
                    string name = named.Text;
                    var node = new Node(id) { Label = stereotype + "\n" + name, Shape = ShapeKind.Class, HeaderLines = 2 + name.AsSpan().Count('\n'), SourceSpan = current.Span };
                    if (AstNames.On && data.Kind == RequirementKind.Element)
                        node.Ast = new("element:", id);
                    if (shared)
                        node.StyleKey = ElementKey(id);
                    if (!data.Class.IsEmpty) {
                        // `requirement a:::b,c`: each class of the list.
                        ReadOnlySpan<char> list = document.Text(data.Class);
                        node.Classes = new List<string>(list.Count(',') + 1);
                        foreach (Range item in list.Split(','))
                            node.Classes.Add(list[item].ToString());
                    }
                    // The name is bold on each of its lines, and its markdown styles the words in it (diagram-requirement
                    // layout/prepare.ts boxView).
                    if (pixels && (name.Contains('\n') || named.Runs?.Exists(static line => Styled(line.Runs)) == true))
                        (runs ??= [])[nodes.Count] = new Runs { Name = named.Runs ?? [.. Array.ConvertAll(name.Split('\n'), static line => new PixelTextLine([new PixelTextRun(line)]))] };
                    bool element = data.Kind == RequirementKind.Element;
                    mixed |= !element && elements.Count > 0 && elements[^1];
                    elements.Add(element);
                    nodes.Add(node);
                    break;
                }
                case SyntaxKind.RequirementField: {
                    ref RequirementFieldData data = ref document.Data<RequirementFieldData>(row);
                    if (data.IsDuplicate || document.Data<RequirementDefinitionData>(current.Parent).IsDuplicate)
                        break;
                    string value = data.Kind is RequirementFieldKind.Risk or RequirementFieldKind.VerifyMethod && Canonical(Unquote(document.Text(data.Value))) is { } canonical
                        ? canonical
                        : Decode(Lexed(document.Text(data.Value)));
                    if (value.Length == 0 || !ValidDiagramLabel(value))
                        return document.Fail(data.Value, DiagnosticCode.InvalidLabelText);
                    // A risk or a verification method is one of a few words, which markdown leaves alone.
                    bool words = data.Kind is RequirementFieldKind.Risk or RequirementFieldKind.VerifyMethod;
                    string lexed = Lexed(document.Text(data.Value)).Trim();
                    bool formatted = !words && (markdown || (lexed is ['"', '`', .., '`', '"'] && lexed.Length > 4));
                    Node node = nodes[nodeOfRow[current.Parent]];
                    string key = data.Kind switch {
                        RequirementFieldKind.Id => "ID",
                        RequirementFieldKind.Text => "Text",
                        RequirementFieldKind.Risk => "Risk",
                        RequirementFieldKind.VerifyMethod => "Verification",
                        RequirementFieldKind.Type => "Type",
                        RequirementFieldKind.DocRef => "Doc Ref",
                        _ => document.Text(data.Key).ToString(),
                    };
                    // The key is part of the label's first line, so a list starts on the next one.
                    MermaidLabelText line = formatted ? Markdown(document, data.Value, key + ": ")
                        : pixels && !words && RichLabel.TryReadTags(string.Concat(key, ": ", Unquote(lexed)), sequence: false, out List<PixelTextLine>? tagged, out string drawn) ? new(drawn, tagged)
                        : new(key + ": " + value, null);
                    if (pixels && line.Runs is { } fieldLines && fieldLines.Exists(static line => Styled(line.Runs))) {
                        runs ??= [];
                        if (!runs.TryGetValue(nodeOfRow[current.Parent], out Runs? own))
                            runs[nodeOfRow[current.Parent]] = own = new Runs();
                        own.Rows ??= [];
                        // The rows before this one that have no runs stay plain.
                        for (int rows = node.Label.AsSpan().Count('\n') + 1 - node.HeaderLines; own.Rows.Count < rows;)
                            own.Rows.Add(null);
                        foreach (PixelTextLine fieldLine in fieldLines)
                            own.Rows.Add(Styled(fieldLine.Runs) ? [fieldLine.Runs] : null);
                    }
                    node.Label += "\n" + line.Text;
                    break;
                }

            }
        }

        // Mermaid draws an empty canvas; the terminal has nothing to show.
        if (!pixels && nodes.Count == 0)
            return document.Fail(keyword, DiagnosticCode.EmptyDiagram);
        if (styles is not null && defaults < nodes.Count) {
            // Still in the order written here: the boxes a `classDef default` was read after, then the rest.
            styles.Apply(nodes.GetRange(0, defaults));
            styles.Apply(nodes.GetRange(defaults, nodes.Count - defaults), includeDefault: false);
        }
        else {
            styles?.Apply(nodes);
        }
        // Mermaid 13 lays out the requirements, then the elements, each in the order written (diagram-requirement
        // layout/prepare.ts prepareRequirement `boxes`): the order gives each box its place in a rank and its palette slot.
        int[]? place = null;
        if (mixed) {
            place = new int[nodes.Count];
            var ordered = new List<Node>(nodes.Count);
            for (int pass = 0; pass < 2; pass++) {
                for (int i = 0; i < nodes.Count; i++) {
                    if (elements[i] == (pass == 1)) {
                        place[i] = ordered.Count;
                        ordered.Add(nodes[i]);
                    }
                }
            }
            nodes.Clear();
            nodes.AddRange(ordered);
        }
        if (runs is not null) {
            rich = new List<PixelRichLabel>(runs.Count);
            foreach ((int index, Runs own) in runs) {
                List<PixelTextLine>? header = null;
                if (own.Name is { } nameLines) {
                    // The kind's line as it is, then the name's lines in bold.
                    header = new List<PixelTextLine>(nameLines.Count + 1) { new([new PixelTextRun(nodes[place?[index] ?? index].Label[..nodes[place?[index] ?? index].Label.IndexOf('\n')])]) };
                    foreach (PixelTextLine nameLine in nameLines) {
                        var bold = new List<PixelTextRun>(nameLine.Runs.Count);
                        foreach (PixelTextRun run in nameLine.Runs)
                            bold.Add(run with { Decoration = run.Decoration | LabelDecoration.Bold });
                        header.Add(nameLine with { Runs = bold });
                    }
                }
                rich.Add(new PixelRichLabel(place?[index] ?? index, header, null) { TableCells = own.Rows });
            }
            rich.Sort(static (a, b) => a.Node.CompareTo(b.Node));
        }
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            if (current.Kind != SyntaxKind.RequirementRelationship)
                continue;
            if (edges.Count >= maxRelationships)
                return document.FailOnce(current.Span, DiagnosticCode.TooManyEdges, Cap.Edges(maxRelationships, "relationships", host: false));
            ref RequirementRelationshipData data = ref document.Data<RequirementRelationshipData>(row);
            int from = RequirementSyntaxParser.FindDefinition(document, document.Text(data.Source));
            int to = RequirementSyntaxParser.FindDefinition(document, document.Text(data.Target));
            if (from < 0 || to < 0) {
                Warn(document, current.Span, DiagnosticCode.InvalidEdge);
                continue;
            }
            bool contains = data.Kind == RequirementRelationKind.Contains;
            string relation = "<<" + RelationName(data.Kind) + ">>";
            // Mermaid 13's text marks what contains the other with a `⊕` and gives the contained end no head (diagram-requirement ascii/draw.ts).
            bool contained = contains && !pixels;
            edges.Add(new(place?[nodeOfRow[from]] ?? nodeOfRow[from], place?[nodeOfRow[to]] ?? nodeOfRow[to], relation, !contained, !contains,
                Relation: contains ? RelationKind.Composition : RelationKind.Dependency) {
                FromArrow = contained,
                FromMark = contained ? '⊕' : '\0',
                SourceSpan = current.Span,
            });
        }

        return true;

        // `style` and `class` reach the requirement of a name, or its element while the requirement is not defined yet
        // (diagram-requirement parser/boxes.ts boxNamed).
        StyleRegistry Registry() {
            return new(pixels, hostEntries: pixels ? maxStyles : null) {
                Target = name => RequirementSyntaxParser.FindDefinition(document, name, element: false) is >= 0 and var row && !nodeOfRow.ContainsKey(row) ? ElementKey(name) : name,
            };
        }
    }

    /// <summary>The <see cref="Node.StyleKey"/> of an element whose name a requirement has too; no name can hold its first character.</summary>
    private static string ElementKey(string name) => "\u0001" + name;

    /// <summary>Whether a <c>classDef</c> statement names the class <c>default</c>.</summary>
    private static bool DefinesDefault(ReadOnlySpan<char> statement) {
        int word = statement.IndexOf(' ');
        ReadOnlySpan<char> rest = word < 0 ? default : statement[(word + 1)..].Trim();
        int separator = rest.IndexOf(' ');
        ReadOnlySpan<char> names = separator < 0 ? rest : rest[..separator];
        foreach (Range name in names.Split(',')) {
            if (names[name].Trim() is "default")
                return true;
        }
        return false;
    }

    /// <summary>
    /// The names of a styling statement that a box defined before it has, or null when all of them do. A <c>style</c>
    /// statement stops at the first name without one (<paramref name="stopAtFirst"/>); <c>class</c> and <c>:::</c> skip it.
    /// </summary>
    private static string? Defined(MermaidDocument document, Dictionary<int, int> nodeOfRow, ReadOnlySpan<char> names, bool stopAtFirst) {
        bool all = true;
        foreach (Range range in names.Split(',')) {
            if (!Known(names[range])) {
                all = false;
                break;
            }
        }
        if (all)
            return null;
        var kept = new StringBuilder(names.Length);
        foreach (Range range in names.Split(',')) {
            if (Known(names[range]))
                kept.Append(kept.Length > 0 ? "," : "").Append(names[range].Trim());
            else if (stopAtFirst)
                break;
        }
        return kept.ToString();

        bool Known(ReadOnlySpan<char> name) {
            name = Unquote(name.Trim());
            if (name.IsEmpty)
                return true;
            return nodeOfRow.ContainsKey(RequirementSyntaxParser.FindDefinition(document, name, element: false))
                || nodeOfRow.ContainsKey(RequirementSyntaxParser.FindDefinition(document, name, element: true));
        }
    }

    private static void Warn(MermaidDocument document, SourceSpan span, DiagnosticCode code) {
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Code == code && diagnostic.Span.Equals(span) && diagnostic.Severity == DiagnosticSeverity.Warning)
                return;
        }

        document.Report(DiagnosticSeverity.Warning, span, code);
    }

    private static string PixelKindName(RequirementKind kind) => kind switch {
        RequirementKind.FunctionalRequirement => "Functional Requirement",
        RequirementKind.InterfaceRequirement => "Interface Requirement",
        RequirementKind.PerformanceRequirement => "Performance Requirement",
        RequirementKind.PhysicalRequirement => "Physical Requirement",
        RequirementKind.DesignConstraint => "Design Constraint",
        RequirementKind.Element => "Element",
        _ => "Requirement",
    };

    internal static string RelationName(RequirementRelationKind kind) => kind switch {
        RequirementRelationKind.Contains => "contains",
        RequirementRelationKind.Copies => "copies",
        RequirementRelationKind.Derives => "derives",
        RequirementRelationKind.Satisfies => "satisfies",
        RequirementRelationKind.Verifies => "verifies",
        RequirementRelationKind.Refines => "refines",
        _ => "traces",
    };
}
