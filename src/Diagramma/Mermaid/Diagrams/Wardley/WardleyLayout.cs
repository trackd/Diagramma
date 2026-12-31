using System.Linq;
using System.Numerics;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Wardley;

/// <summary>Wardley maps in pixels, laid out as Mermaid's renderer does: everything is where it says, on a map of a set size.</summary>
internal static class WardleyLayout {
    private const float Radius = 6, AnnotationLine = 16, AnnotationCorner = 4;
    // Mermaid 13's arrowheads in px (diagram-wardley layout/metrics.ts `head`).
    private const float LinkHead = 5, TrendHead = 6;
    private const int Width = 900, Height = 600, Evolving = 0xdc3545;
    /// <summary>How wide the bar beside a component with inertia is.</summary>
    private const float InertiaBar = 6;

    /// <summary>What a word or a mark under a label counts, where a line counts one.</summary>
    private const int Covered = 4;

    private readonly record struct CaptionBox(float Left, float Right, float Top, float Height);

    private sealed class Node(string id, string label, WardleyComponent component, double visibility, float radius) {
        internal readonly string Id = id;
        internal readonly string Label = label;
        internal readonly WardleyComponentKind Kind = component.Kind;
        internal readonly WardleyStrategy Strategy = component.Strategy;
        internal readonly bool Inertia = component.HasInertia;
        internal (int X, int Y)? Offset = component.LabelOffset;
        internal readonly double Visibility = visibility, Evolution = component.Evolution;
        internal bool IsParent;
        /// <summary>A later component has the same name and stands for both.</summary>
        internal bool IsReplaced;
        /// <summary>The component whose pipeline this one is in.</summary>
        internal Node? Owner;
        internal Vector2 At;
        internal int Part;
        /// <summary>Where its label starts (an anchor's: its middle) when a narrow map had to find it another place.</summary>
        internal Vector2? Settled;
        internal float Reach => IsParent ? radius * 1.6f / MathF.Sqrt(2) : Strategy == WardleyStrategy.None ? radius : radius * 2;
        internal readonly SourceSpan SourceSpan = component.Node.Span;
    }

    /// <summary>A box turned to run along <paramref name="Way"/>: the room of a label, a mark or, with no height, a line.</summary>
    private readonly record struct Plate(Vector2 Center, Vector2 Half, Vector2 Way) {
        /// <summary>Whether two boxes share more than an edge: no side of either parts them.</summary>
        internal bool Meets(in Plate other) {
            Vector2 between = other.Center - Center;
            return Reaches(Way, between, other) && Reaches(Across(Way), between, other) && Reaches(other.Way, between, other) && Reaches(Across(other.Way), between, other);
        }

        private bool Reaches(Vector2 axis, Vector2 between, in Plate other) => MathF.Abs(Vector2.Dot(axis, between)) < Extent(axis) + other.Extent(axis);
        private float Extent(Vector2 axis) => (Half.X * MathF.Abs(Vector2.Dot(axis, Way))) + (Half.Y * MathF.Abs(Vector2.Dot(axis, Across(Way))));
        private static Vector2 Across(Vector2 way) => new(-way.Y, way.X);
    }

    /// <summary>
    /// Mermaid 13's limits (diagram-wardley parser/limits.ts): every anchor and component statement, a pipeline's included, counts
    /// against the node limit and every link against the edge limit, in source order; the error is at the first statement over.
    /// </summary>
    internal static bool WithinLimits(MermaidDocument document, int maxNodes, int maxEdges, bool host) {
        int nodes = 0, edges = 0;
        for (int row = 1; row < document.NodeCount; row++) {
            switch (document.Row(row).Kind) {
                case SyntaxKind.WardleyComponent when ++nodes > maxNodes:
                    return document.Fail(document.Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(maxNodes, "components", host));
                case SyntaxKind.WardleyLink when ++edges > maxEdges:
                    return document.Fail(document.Row(row).Span, DiagnosticCode.TooManyEdges, Cap.Edges(maxEdges, "links", host));
            }
        }
        return true;
    }

    /// <summary>A name or a note: a string's Langium escapes applied (a name has no <c>\\</c>). A name that is an id keeps its
    /// blanks (<paramref name="fold"/> false): <c>A  B</c> and <c>A B</c> are two components, both drawn with one blank.</summary>
    internal static string Text(ReadOnlySpan<char> written, bool fold = true) => Decode(MermaidText.UnescapeLangium(written, stackalloc char[128], lineFeeds: true, writtenBreaks: true), fold: fold);

    /// <summary>A name or a note as the drawing shows it, with its tags and markdown; <paramref name="form"/> is how it is written.</summary>
    internal static string Shown(MermaidDocument document, PixelChart? chart, ReadOnlySpan<char> written, TextForm form) =>
        LabelMarkup.Decode(document, chart, MermaidText.UnescapeLangium(written, stackalloc char[128], lineFeeds: true, writtenBreaks: true), quoted: form == TextForm.Quoted);

    /// <summary>
    /// A stage's label as its reader takes it (diagram-wardley normalise.ts stageLabel): its two names on both sides of a slash,
    /// which are one markdown string (<paramref name="quoted"/>, in backticks) only when each is one.
    /// </summary>
    internal static string StageLabel(MermaidDocument document, WardleyStage stage, out bool quoted) {
        ReadOnlySpan<char> first = MermaidText.UnescapeLangium(stage.Name, stackalloc char[128], lineFeeds: true, writtenBreaks: true).Trim();
        quoted = MermaidLabelText.IsQuoted(document, stage.NameSpan);
        if (!stage.HasSecondName)
            return first.ToString();
        ReadOnlySpan<char> second = MermaidText.UnescapeLangium(stage.SecondName, stackalloc char[128], lineFeeds: true, writtenBreaks: true).Trim();
        ReadOnlySpan<char> left = first, right = second;
        quoted = MermaidLabelText.TakeMarkdownString(ref left, unquote: false, quoted)
            && MermaidLabelText.TakeMarkdownString(ref right, unquote: false, MermaidLabelText.IsQuoted(document, stage.SecondNameSpan));
        return quoted ? $"`{left} / {right}`" : $"{first} / {second}";
    }

    /// <summary>A component's id: its name with the string's escapes applied and references decoded, but a <c>&lt;br&gt;</c> kept, as
    /// Mermaid 13 keeps it in the id: <c>a&lt;br&gt;b</c> and <c>a\nb</c> are two components, both drawn on two lines.</summary>
    internal static string Id(ReadOnlySpan<char> written) => MermaidText.DecodeReferences(MermaidText.UnescapeLangium(written, stackalloc char[128], lineFeeds: true, writtenBreaks: true), htmlBreaks: false);

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var chart = new PixelChart(options, caption);
        WardleyConfiguration.WardleyMetrics geometry = WardleyConfiguration.WardleyGeometry(document);
        float radius = geometry.NodeRadius ?? Radius, square = radius * 1.6f, overlay = radius * 2;
        (scene, size) = (chart.Scene, default);
        PixelSceneBuilder on = chart.Scene;
        DiagramTheme? theme = options.Theme;
        // Mermaid 13's wardley paints (diagram-wardley render/paint.ts) where the theme carries them; a host-built theme its own.
        WardleyThemeColors? paint = theme?.Wardley is { IsSet: true } set ? set : null;
        int axisInk = paint?.Axis ?? PixelScene.Foreground, axisText = (paint?.AxisText ?? theme?.Text ?? PixelScene.Foreground).Rgb;
        int labelInk = (paint?.ComponentLabel ?? theme?.Text ?? PixelScene.Foreground).Rgb, linkInk = paint?.Link ?? PixelScene.Foreground;
        int evolutionInk = paint?.Evolution ?? Evolving;
        string? title = null;
        bool authoredSize = false;
        (float width, float height) = (geometry.Width ?? Width, geometry.Height ?? Height);
        var nodes = new List<Node>();
        var nodesById = new Dictionary<string, Node>(StringComparer.Ordinal);
        var stages = new List<(string Name, double? End)>();
        var links = new List<WardleyLink>();
        var evolves = new List<WardleyEvolve>();
        var pipelines = new List<WardleyPipeline>();
        var marks = new List<WardleyMark>();
        bool? markdownAlwaysOn = null;
        for (int row = 1; row < document.NodeCount; row++) {
            var node = new SyntaxNode(document, row);
            SourceSpan span = document.Row(row).Span;
            string? text = null;
            switch (document.Row(row).Kind) {
                case SyntaxKind.Title:
                    text = title = LabelMarkup.Decode(document, chart, new Title(node).Text);
                    break;
                case SyntaxKind.WardleySize: {
                    // The last size wins. Mermaid 13 warns about a side below 1 and takes the config's (or the default) for it.
                    var written = new WardleySize(node);
                    (int across, int down) = (written.Width, written.Height);
                    if (across < 1 || down < 1)
                        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.ValueOutOfRange);
                    authoredSize = across >= 1 || down >= 1;
                    (width, height) = (across >= 1 ? across : geometry.Width ?? Width, down >= 1 ? down : geometry.Height ?? Height);
                    if (width is < 200 or > 8192 || height is < 160 or > 8192)
                        return document.Fail(span, DiagnosticCode.ValueOutOfRange);
                    break;
                }
                case SyntaxKind.WardleyEvolution:
                    // The last `evolution` wins, as in Mermaid 13: its stages replace the earlier ones (which follow it).
                    stages.Clear();
                    break;
                case SyntaxKind.WardleyStage: {
                    var stage = new WardleyStage(node);
                    text = LabelMarkup.Decode(document, chart, StageLabel(document, stage, out bool quoted), quoted: quoted);
                    stages.Add((text, stage.Boundary));
                    break;
                }
                case SyntaxKind.WardleyComponent: {
                    var component = new WardleyComponent(node);
                    text = Text(component.Name, fold: false);
                    // Those of a pipeline come after everything else, when the pipeline's place is known.
                    if (component.Kind == WardleyComponentKind.Pipeline)
                        break;
                    string id = component.Name.Contains("<br", StringComparison.OrdinalIgnoreCase) ? Id(component.Name) : text;
                    if (nodesById.TryGetValue(id, out Node? earlier))
                        earlier.IsReplaced = true;
                    nodes.Add(nodesById[id] = new Node(id, Shown(document, chart, component.Name, component.NameForm), component, component.Visibility, radius));
                    break;
                }
                case SyntaxKind.WardleyPipeline:
                    pipelines.Add(new WardleyPipeline(node));
                    break;
                case SyntaxKind.WardleyLink:
                    links.Add(new WardleyLink(node));
                    text = links[^1].HasLabel ? LabelMarkup.Decode(document, chart, links[^1].Label) : null;
                    break;
                case SyntaxKind.WardleyEvolve:
                    evolves.Add(new WardleyEvolve(node));
                    break;
                case SyntaxKind.WardleyMark:
                    marks.Add(new WardleyMark(node));
                    text = Text(marks[^1].Text);
                    break;
            }
            if (text is not null && !ValidDiagramLabel(text, literal: true))
                return document.Fail(span, DiagnosticCode.InvalidLabelText);
            // Each drawn text is read by Mermaid 13's label rule (readLabel), which warns once for markdown drawn as written.
            if (text is not null && document.Row(row).Kind != SyntaxKind.WardleyEvolution)
                LabelWarnings.Check(document, span, text, markdownAlwaysOn ??= ThemeReader.MarkdownAlwaysOn(document));
        }
        nodes.RemoveAll(static node => node.IsReplaced);
        var nodesByLabel = new Dictionary<string, Node>(StringComparer.Ordinal); // those of pipelines; the label of any other is its id
        var groups = new List<(Node Parent, List<Node> Children, SourceSpan Span)>();
        foreach (WardleyPipeline pipeline in pipelines) {
            if (Find(pipeline.Name, idOnly: true) is not { } parent)
                return document.Fail(pipeline.NameSpan, DiagnosticCode.InvalidIdentifier);
            string name = parent.Id;
            var children = new List<Node>();
            foreach (WardleyComponent component in pipeline.Components) {
                string label = Text(component.Name, fold: false);
                var child = new Node(name + "_" + label, Shown(document, chart, component.Name, component.NameForm), component, parent.Visibility, radius) { Owner = parent };
                children.Add(child);
                // A child whose id a component already has is merged with it, as Mermaid 13 merges them: the child's label and
                // place, without the component's inertia and strategy, but with its label offset (conformance wardley
                // parser.spec.ts, `parser-pipeline-id-collision`).
                if (nodesById.TryGetValue(child.Id, out Node? taken) && taken.Owner is null && !taken.IsParent) {
                    taken.IsReplaced = true;
                    child.Offset ??= taken.Offset;
                    nodesById[child.Id] = child;
                }
                else {
                    nodesById.TryAdd(child.Id, child);
                }

                nodesByLabel.TryAdd(label, child);
            }
            nodes.AddRange(children);
            parent.IsParent = true;
            groups.Add((parent, children, pipeline.Node.Span));
        }
        nodes.RemoveAll(static node => node.IsReplaced);
        if (!WithinLimits(document, options.MaxNodes, options.MaxEdges, host: true))
            return false;

        // Mermaid 13 has one wardley layout in every theme; the theme gives only colours.
        // It draws links, trends and pipeline joins 1 px wide (`metrics.link.stroke`), dashed 6 6, 4 4 and 4 4; a scene unit is 1.25 px.
        const float thin = PixelScene.LinePixel;
        float padding = WardleyConfiguration.WardleyPlotPadding(document, geometry, width, height);
        LabelFont small = options.Font with { Size = geometry.LabelFontSize ?? MathF.Max(1, options.Font.Size * 10f / 16) };
        LabelFont axisFont = options.Font with { Size = geometry.AxisFontSize ?? MathF.Max(1, options.Font.Size * 12f / 16) };
        // Stage names are 2 px under the axis font, whatever labelFontSize is (layout.ts fontsOf, metrics.ts stage.fontDelta).
        LabelFont stageFont = axisFont with { Size = MathF.Max(1, axisFont.Size - 2) };
        // Mermaid 13's fixed sizes (layout/metrics.ts, the 16 px body scaled): (de)accelerator labels and annotation numbers 10 px
        // bold, notes 11 px bold, the annotation box's lines 11 px.
        LabelFont markFont = options.Font with { Size = MathF.Max(1, options.Font.Size * 10f / 16) }, numberFont = markFont;
        LabelFont noteFont = options.Font with { Size = MathF.Max(1, options.Font.Size * 11f / 16) }, boxFont = noteFont;
        if (stages.Count == 0)
            stages.AddRange((ReadOnlySpan<(string Name, double? End)>)[("Genesis", null), ("Custom Built", null), ("Product", null), ("Commodity", null)]);
        LabelFont captionFont = stageFont;
        bool responsive = !authoredSize && !geometry.Width.HasValue && options.Width is { } available &&
            float.IsFinite(available) && available > 0 && available < width;
        if (responsive) {
            float requested = MathF.Min(width, MathF.Max(options.Width!.Value, (2 * padding) + (stages.Count * captionFont.Size)));
            responsive = requested < width;
            width = requested;
        }
        // With little padding the outer texts stay on the canvas, which Mermaid 13 grows to hold them.
        float header = padding;
        float top = 0;
        LabelFont titleFont = options.Font with { Size = MathF.Max(1, axisFont.Size * 1.05f) };
        string? heading = string.IsNullOrEmpty(title) ? caption : title;
        bool wrapTitle = responsive || (heading is not null &&
            (heading.Contains('\n') || titleFont.Measure(heading, true) > width - (2 * chart.Margin)));
        // The first line stands in the middle of the padding whatever follows it (layout.ts), and the map starts under the last.
        float titleMiddle = MathF.Max(padding, titleFont.LineHeight) / 2;
        chart.Begin(title, titleFont, color: paint?.AxisText, center: width / 2f, middle: titleMiddle,
            wrapWidth: MathF.Max(1, width - (2 * chart.Margin)));
        if (wrapTitle)
            header = MathF.Max(header, titleMiddle - (titleFont.LineHeight / 2) + chart.TitleSize.Y);
        bool measuredAxes = responsive || geometry.AxisFontSize.HasValue || header > padding;
        float left = padding, right = width - padding, floor = top + height - padding, ceiling = top + header;
        if (!DrawAxes())
            return Arrange(document, options with { Width = null }, caption, out scene, out size);
        foreach (Node node in nodes) {
            node.At = Place(node.Visibility, node.Evolution);
            node.Part = on.Part(node.Kind == WardleyComponentKind.Anchor ? ScenePartKind.Group : ScenePartKind.Node, node.Id, node.Label, sourceSpan: node.SourceSpan);
        }
        foreach ((Node parent, List<Node> children, SourceSpan span) in groups) {
            if (children.Count == 0)
                continue;
            children.Sort(static (a, b) => a.Evolution.CompareTo(b.Evolution));
            Vector2 first = children[0].At, last = children[^1].At, low = first - new Vector2(15, radius * 2), high = last + new Vector2(15, radius * 2);
            for (int i = 1; i < children.Count; i++)
                on.StrokePolyline([children[i - 1].At, children[i].At], new RgbaColor(linkInk), thin, true, (4f, 4f));
            chart.Outline(low.X, low.Y, high.X - low.X, high.Y - low.Y, axisInk, 1.5f * thin, 4);
            on.Area(on.Part(ScenePartKind.Group, string.Empty, parent.Label, sourceSpan: span, ast: AstNames.On ? new("pipeline:", parent.Id) : null), low, high);
            // Two thirds of the parent are outside, over the middle.
            parent.At = new((low.X + high.X) / 2, low.Y - (square / 6));
        }
        // A label or an arrow stands where 13.0.0 puts it, over the frame too, and the drawing grows for it as far as a host's width goes.
        bool grows = options.Width is not { } host || (!responsive && !(Reach() > host));
        // A map narrower than 13.0.0's keeps its type size, so its labels meet where 13.0.0's stand apart.
        bool settles = responsive && nodes.Count + marks.Count + links.Count <= 128;
        PooledBuffer<Plate> plates = default;
        PooledBuffer<Vector2> settledNotes = default;
        List<(string Text, PixelText? Wrapped)>? listTexts = null;
        Vector2 listAt = default, listExtent = default;
        PlaceList();
        if (settles)
            Settle(ref plates, ref settledNotes);
        DrawStageLines();
        var labels = new List<(int Part, string Text, Vector2 At, Vector2 Way, float Reach)>();
        foreach (WardleyLink link in links) {
            Node? a = Find(link.From), b = Find(link.To);
            // Mermaid leaves these out too, and a link whose ends are at the same place (diagram-wardley layout.ts, D425).
            if (a is null || b is null || a == b || a.Owner == b || a.At == b.At) {
                document.Report(DiagnosticSeverity.Warning, link.Node.Span, DiagnosticCode.NotRendered);
                continue;
            }
            Vector2 way = Unit(b.At - a.At), start = a.At + (way * a.Reach), finish = b.At - (way * b.Reach);
            bool back = link.Flow is WardleyFlow.Backward or WardleyFlow.Both, forth = link.Flow is WardleyFlow.Forward or WardleyFlow.Both;
            on.StrokePolyline([back ? start + (way * (LinkHead / 2)) : start, forth ? finish - (way * (LinkHead / 2)) : finish], new RgbaColor(linkInk), thin, link.IsDashed, (6f, 6f));
            if (forth)
                Head(finish, way, LinkHead, linkInk);
            if (back)
                Head(start, -way, LinkHead, linkInk);
            string label = link.HasLabel ? LabelMarkup.Decode(document, chart, link.Label) : string.Empty;
            int part = link.Flow == WardleyFlow.Backward
                ? on.Part(ScenePartKind.Edge, string.Empty, label, b.Part, a.Part, true, sourceSpan: link.Node.Span, astReversed: true)
                : on.Part(ScenePartKind.Edge, string.Empty, label, a.Part, b.Part, link.Flow != WardleyFlow.Both, sourceSpan: link.Node.Span);
            on.Line(part, start, finish);
            if (label.Length > 0)
                labels.Add((part, label, (a.At + b.At) / 2, way, Vector2.Distance(start, finish) / 2));
        }
        foreach (WardleyEvolve evolve in evolves) {
            if (Find(evolve.Name) is not { } node) {
                document.Report(DiagnosticSeverity.Warning, evolve.Node.Span, DiagnosticCode.NotRendered);
                continue;
            }
            // The target keeps the component's own visibility, so the line of a pipeline's parent, which stands on its box, slopes; it
            // ends a component's radius and 2 px before the target (diagram-wardley layout.ts trendsOf).
            Vector2 target = Place(node.Visibility, evolve.Target), way = Unit(target - node.At);
            if (way == Vector2.Zero)
                continue;
            if (Vector2.Distance(node.At, target) > radius + 2)
                target -= way * (radius + 2);
            on.StrokePolyline([node.At + (way * MathF.Min(node.Reach, Vector2.Distance(node.At, target))), target - (way * (TrendHead / 2))], new RgbaColor(evolutionInk), thin, true, (4f, 4f));
            Head(target, way, TrendHead, evolutionInk);
        }
        int ink = (paint?.ComponentStroke ?? theme?.NodeStroke ?? PixelScene.Foreground).Rgb, inside = (paint?.ComponentFill ?? theme?.NodeFill ?? 0xffffff).Rgb;
        int marketInk = paint?.ComponentStroke ?? 0x333333;
        foreach (Node node in nodes) {
            if (node.Strategy != WardleyStrategy.None) {
                on.FillEllipse(node.At, new(overlay), node.Strategy switch { WardleyStrategy.Outsource => 0x666666, WardleyStrategy.Buy => 0xcccccc, WardleyStrategy.Build => 0xeeeeee, _ => 0xffffff });
                // Mermaid 13 strokes the build overlay black in every theme (render.ts OVERLAYS).
                on.StrokeEllipse(node.At, new(overlay), paint is not null && node.Strategy == WardleyStrategy.Build ? 0 : ink, thin);
                on.Area(node.Part, node.At - new Vector2(overlay), node.At + new Vector2(overlay));
            }
            if (node.IsParent) {
                chart.Fill(node.At.X - (square / 2), node.At.Y - (square / 2), square, square, inside);
                chart.Outline(node.At.X - (square / 2), node.At.Y - (square / 2), square, square, ink, thin);
            }
            else if (node.Strategy == WardleyStrategy.Market) {
                Span<Vector2> corners = [node.At + new Vector2(0, -radius * 1.2f), node.At + (new Vector2(-0.866f, 0.5f) * radius * 1.2f), node.At + (new Vector2(0.866f, 0.5f) * radius * 1.2f)];
                on.StrokePolygon(corners, new RgbaColor(marketInk), thin);
                foreach (Vector2 corner in corners) {
                    on.FillEllipse(corner, new(radius * 0.7f), 0xffffff);
                    on.StrokeEllipse(corner, new(radius * 0.7f), marketInk, 2 * thin);
                }
            }
            else if (node.Kind != WardleyComponentKind.Anchor) {
                on.FillEllipse(node.At, new(radius), inside);
                on.StrokeEllipse(node.At, new(radius), ink, thin);
            }
            if (node.Inertia) {
                // A bar rather than a line: 13.0.0's has square ends.
                chart.Fill(InertiaX(node) - (InertiaBar / 2), node.At.Y - radius, InertiaBar, radius * 2, paint?.ComponentStroke ?? PixelScene.Foreground);
            }
            if (node.Kind != WardleyComponentKind.Anchor)
                on.Area(node.Part, node.At - new Vector2(radius), node.At + new Vector2(radius));
        }
        float drawn = width;
        foreach (WardleyMark mark in marks) {
            if (mark.Kind is not (WardleyMarkKind.Accelerator or WardleyMarkKind.Deaccelerator))
                continue;
            Vector2 at = Place(mark.Visibility, mark.Evolution);
            if (!grows)
                at.X = MathF.Max(0, MathF.Min(at.X, width - 60 - (thin / 2)));
            drawn = MathF.Max(drawn, at.X + 60 + (thin / 2));
            bool speeds = mark.Kind == WardleyMarkKind.Accelerator;
            Span<Vector2> points = [new(0, -15), new(40, -15), new(40, -23), new(60, 0), new(40, 23), new(40, 15), new(0, 15)];
            foreach (ref Vector2 point in points)
                point = at + (speeds ? point : new(60 - point.X, point.Y));
            on.FillPolygon(points, paint is not null ? new RgbaColor(0xffffff) : new RgbaColor((theme?.NoteFill ?? chart.Color(0)).Rgb, theme is null ? (byte)70 : (byte)255));
            on.StrokePolygon(points, ink, thin);
            string text = Shown(document, chart, mark.Text, mark.TextForm);
            on.Area(on.Part(ScenePartKind.Note, string.Empty, text, sourceSpan: mark.Node.Span, ast: AstNames.On ? new(speeds ? "accelerator:" : "deaccelerator:", mark.Text.ToString()) : null), at - new Vector2(0, 23), at + new Vector2(60, 23));
            float wide = chart.Width(text, markFont, true), baseline = at.Y + 30 - (markFont.Size * 0.35f);
            if (!grows && wide > width - 4) {
                // A caption wider than the map breaks, and loses no letter.
                PixelText broken = chart.WrapBounded(text, markFont, width - 4, true);
                chart.Block(broken, width / 2, baseline - (markFont.LineHeight / 2), GeometryAnchor.Middle, axisText, LabelDecoration.Bold, lineHeight: markFont.LineHeight);
                continue;
            }
            float middle = MarkMiddle(at.X, wide);
            drawn = MathF.Max(drawn, middle + (wide / 2));
            Put(text, new(middle, baseline), markFont, GeometryAnchor.Middle, decoration: LabelDecoration.Bold);
        }
        on.MarkHere();
        foreach (Node node in nodes) {
            float wide = chart.Width(node.Label, small);
            if (node.Kind == WardleyComponentKind.Anchor) {
                wide = chart.Width(node.Label, small, true);
                float budget = MathF.Max(1, right - left - chart.Em(0.5f));
                if (wide > budget) {
                    LabelFont font = small;
                    PixelText text = chart.WrapBounded(node.Label, font, budget, bold: true);
                    float x = Math.Clamp(node.At.X - (text.Size.X / 2), left + chart.Em(0.25f), MathF.Max(left + chart.Em(0.25f), right - text.Size.X - chart.Em(0.25f)));
                    float y = Math.Clamp(node.At.Y - (text.Size.Y / 2), ceiling, MathF.Max(ceiling, floor - text.Size.Y));
                    chart.Block(text, x, y, color: axisText, decoration: LabelDecoration.Bold, lineHeight: font.LineHeight);
                    on.Area(node.Part, new(x, y), new(x + text.Size.X, y + text.Size.Y));
                    continue;
                }
                float line = small.LineHeight;
                Vector2 middle = node.Settled ?? AnchorMiddle(node, wide);
                chart.Put(node.Label, small, middle.X, middle.Y, wide, axisText, LabelDecoration.Bold, GeometryAnchor.Middle);
                on.Area(node.Part, middle - new Vector2(wide / 2, line / 2), middle + new Vector2(wide / 2, line / 2));
                continue;
            }
            PixelText? wrapped = wide > right - left - chart.Em(0.5f)
                ? chart.WrapBounded(node.Label, small, MathF.Max(1, right - left - chart.Em(0.5f))) : null;
            if (wrapped is not null)
                wide = wrapped.Size.X;
            Vector2 at = Beside(node, wide, wrapped is not null);
            drawn = MathF.Max(drawn, at.X + wide);
            if (wrapped is not null) {
                float y = at.Y - (small.LineHeight / 2);
                if (node.Offset is null)
                    y = Math.Clamp(y, ceiling, MathF.Max(ceiling, floor - wrapped.Size.Y));
                chart.Block(wrapped, at.X, y, color: labelInk, lineHeight: small.LineHeight);
                on.Area(node.Part, new(at.X, y), new(at.X + wide, y + wrapped.Size.Y));
            }
            else {
                Put(node.Label, at, small, color: labelInk);
                on.Area(node.Part, at - new Vector2(0, small.Size * 0.6f), at + new Vector2(wide, small.Size * 0.6f));
            }
        }
        foreach ((int part, string text, Vector2 middle, Vector2 way, float reach) in labels) {
            // Mermaid 13 sets a link's label 8 px off the middle of its centres, along the line, turned the right way up (layout.ts
            // linksOf, metrics.ts link.labelOffset and flipAngle).
            Vector2 at = middle + (new Vector2(way.Y, -way.X) * 8);
            float angle = Angle.Atan2(way.Y, way.X) * 180 / MathF.PI;
            if (angle is > 90 or < -90)
                angle += 180;
            float wide = chart.Width(text, small);
            Vector2 half = new((wide / 2) + 2, small.Size * 0.6f);
            if (settles)
                at = BesideLink(ref plates, middle, way, at, half, reach);
            // Along the line, as far as it takes to have the whole label on the page.
            float across = (MathF.Abs(way.X) * half.X) + (MathF.Abs(way.Y) * half.Y), down = (MathF.Abs(way.Y) * half.X) + (MathF.Abs(way.X) * half.Y);
            float over = Math.Clamp(at.Y, down, MathF.Max(down, top + height - down)) - at.Y;
            if (over != 0)
                at += MathF.Abs(way.Y) > 0.1f ? way * (over / way.Y) : new Vector2(0, over);
            over = Math.Clamp(at.X, across, MathF.Max(across, grows ? float.PositiveInfinity : width - across)) - at.X;
            if (over != 0)
                at += MathF.Abs(way.X) > 0.1f ? way * (over / way.X) : new Vector2(over, 0);
            drawn = MathF.Max(drawn, at.X + across);
            on.Area(part, at - half, at + half);
            chart.Put(text, small, at.X, at.Y, wide, axisText, anchor: GeometryAnchor.Middle, rotation: angle);
        }
        Annotate();
        int notes = 0;
        foreach (WardleyMark mark in marks) {
            if (mark.Kind != WardleyMarkKind.Note)
                continue;
            string text = Shown(document, chart, mark.Text, mark.TextForm);
            float wide = chart.Width(text, noteFont, true);
            Vector2 at = settles ? settledNotes[notes++] : NoteStart(mark, wide);
            drawn = MathF.Max(drawn, at.X + wide);
            Put(text, at, noteFont, decoration: LabelDecoration.Bold);
            on.Area(on.Part(ScenePartKind.Note, string.Empty, text, sourceSpan: mark.Node.Span), at - new Vector2(0, noteFont.Size * 0.6f), at + new Vector2(wide, noteFont.Size * 0.6f));
        }
        chart.Finish(drawn, top + height, titleCenter: drawn > width ? width / 2 : null);
        chart.Resize(drawn, top + height);
        // Mermaid 13 fills the map in wardleyBackgroundColor (render.ts drawFrame); the page already is the theme's background.
        if (paint is { } canvas && canvas.Background != (theme?.Background ?? 0xffffff))
            chart.Scene.Backdrop(chart.Size, canvas.Background);
        size = chart.Size;
        plates.Release();
        settledNotes.Release();
        return true;

        Vector2 Place(double visibility, double evolution) {
            return new(left + ((float)(evolution / 100) * (right - left)), floor - ((float)(visibility / 100) * (floor - ceiling)));
        }

        // How far to the right the map's words and arrows go where 13.0.0 puts them.
        float Reach() {
            float reach = width;
            foreach (Node node in nodes) {
                if (node.Kind != WardleyComponentKind.Anchor)
                    reach = MathF.Max(reach, node.At.X + (node.Offset?.X ?? NameOffset(node)) + chart.Width(node.Label, small));
            }
            foreach (WardleyMark mark in marks) {
                float x = Place(mark.Visibility, mark.Evolution).X;
                if (mark.Kind == WardleyMarkKind.Note)
                    reach = MathF.Max(reach, x + chart.Width(Shown(document, chart, mark.Text, mark.TextForm), noteFont, true));
                else if (mark.Kind is WardleyMarkKind.Accelerator or WardleyMarkKind.Deaccelerator)
                    reach = MathF.Max(reach, x + MathF.Max(60 + (thin / 2), 30 + (chart.Width(Shown(document, chart, mark.Text, mark.TextForm), markFont, true) / 2)));
            }
            return reach;
        }

        // How far right of its component's middle a name starts, and above it.
        float NameOffset(Node node) {
            return (geometry.LabelOffset ?? 8) + (node.Strategy == WardleyStrategy.None ? 0 : 10);
        }

        // The middle of the caption under an arrow at x: the arrow's own, or as near as the whole caption stays on the map.
        float MarkMiddle(float x, float wide) {
            return MathF.Max(wide / 2, grows ? x + 30 : MathF.Min(x + 30, width - (wide / 2) - 2));
        }

        // The middle of the name written up the left side.
        float VisibilityX() {
            return MathF.Max(axisFont.LineHeight / 2, (padding / 3) - (axisFont.Size * 0.35f));
        }

        float InertiaX(Node node) {
            return node.At.X + (node.IsParent ? square / 2 : radius) + 15 + (node.Strategy == WardleyStrategy.None ? 0 : radius + 10);
        }

        bool DrawAxes() {
            PixelText?[]? wrapped = null;
            CaptionBox[]? rented = null;
            Buffer16<CaptionBox> positionBuffer = default;
            Span<CaptionBox> positions = positionBuffer;
            if (measuredAxes && stages.Count > positions.Length)
                positions = (rented = ArrayPool<CaptionBox>.Shared.Rent(stages.Count)).AsSpan(0, stages.Count);
            bool bounded = stages.TrueForAll(static stage => stage.End is not null);
            float gap = chart.Em(0.25f), axisLine = axisFont.LineHeight;
            try {
                if (measuredAxes) {
                    float captionHeight = captionFont.LineHeight;
                    double start = 0;
                    for (int i = 0; i < stages.Count; i++) {
                        double end = bounded ? stages[i].End!.Value : (i + 1.0) / stages.Count;
                        float center = left + ((float)(start + end) * (right - left) / 2);
                        float column = MathF.Max(1, ((float)(end - start) * (right - left)) - (2 * gap));
                        float limit = MathF.Max(1, 2 * MathF.Min(center - 2, width - center - 2));
                        float budget = MathF.Min(limit, MathF.Max(column, WordWidth(stages[i].Name, captionFont)));
                        float textWidth = captionFont.Measure(stages[i].Name), textHeight = captionFont.LineHeight;
                        if (textWidth > budget) {
                            if (wrapped is null) {
                                wrapped = ArrayPool<PixelText?>.Shared.Rent(stages.Count);
                                wrapped.AsSpan(0, stages.Count).Clear();
                            }
                            PixelText text = chart.WrapBounded(stages[i].Name, captionFont, budget);
                            wrapped[i] = text;
                            (textWidth, textHeight) = (text.Size.X, text.Size.Y);
                        }
                        float captionLeft = center - (textWidth / 2), captionRight = center + (textWidth / 2), offset = 0;
                        for (int pass = 0; pass < 16; pass++) {
                            float next = offset, fallback = 0;
                            for (int previous = 0; previous < i; previous++) {
                                CaptionBox box = positions[previous];
                                if (captionLeft >= box.Right + gap || captionRight + gap <= box.Left)
                                    continue;
                                fallback = MathF.Max(fallback, box.Top + box.Height + gap);
                                if (offset < box.Top + box.Height + gap && offset + textHeight + gap > box.Top)
                                    next = MathF.Max(next, box.Top + box.Height + gap);
                            }
                            if (next == offset)
                                break;
                            // Bound packing work; dense captions can fall back to source-ordered stacking.
                            offset = pass == 15 ? fallback : next;
                        }
                        positions[i] = new(captionLeft, captionRight, offset, textHeight);
                        captionHeight = MathF.Max(captionHeight, offset + textHeight);
                        start = end;
                    }
                    float footer = MathF.Max(padding, captionHeight + axisLine + (3 * gap));
                    float minimumHeight = header + footer + (2 * radius) + small.LineHeight;
                    if (height < minimumHeight) {
                        if (geometry.Height.HasValue || authoredSize) {
                            if (responsive)
                                return false;
                        }
                        else {
                            height = minimumHeight;
                        }
                    }
                    floor = MathF.Max(ceiling + (2 * radius), top + height - footer);
                }
                if (geometry.ShowGrid == true) {
                    for (int division = 1; division < 4; division++) {
                        float x = left + ((right - left) * division / 4), y = floor - ((floor - ceiling) * division / 4);
                        if (paint is { } grid) {
                            // Mermaid 13's grid: wardleyGridColor, 1 px, dashed 2 6 (render.ts drawGrid, layout/metrics.ts grid).
                            on.StrokePolyline([new(x, ceiling), new(x, floor)], new RgbaColor(grid.Grid), thin, true, (2f, 6f));
                            on.StrokePolyline([new(left, y), new(right, y)], new RgbaColor(grid.Grid), thin, true, (2f, 6f));
                            continue;
                        }
                        on.StrokeLine(new(x, ceiling), new(x, floor), PixelChart.Quiet, 0.5f);
                        on.StrokeLine(new(left, y), new(right, y), PixelChart.Quiet, 0.5f);
                    }
                }
                Axis(left, ceiling, left, floor);
                Axis(left, floor, right, floor);
                float evolutionY = top + height - gap - (axisLine / 2);
                chart.Put("Visibility", axisFont, VisibilityX(), measuredAxes ? (ceiling + floor) / 2 : height / 2f, axisFont.Measure("Visibility"), axisText,
                    LabelDecoration.Bold, GeometryAnchor.Middle, -90);
                chart.Put("Evolution", axisFont, width / 2f, measuredAxes ? evolutionY : height - MathF.Max((padding / 4) + (axisFont.Size * 0.35f), axisFont.LineHeight / 2), axisFont.Measure("Evolution"),
                    axisText, LabelDecoration.Bold, GeometryAnchor.Middle);
                double from = 0;
                for (int i = 0; i < stages.Count; i++) {
                    double end = bounded ? stages[i].End!.Value : (i + 1.0) / stages.Count;
                    float x = left + ((float)from * (right - left)), next = left + ((float)end * (right - left));
                    if (measuredAxes) {
                        if (wrapped?[i] is { } text) {
                            chart.Block(text, (x + next) / 2, floor + gap + positions[i].Top, GeometryAnchor.Middle, axisText, lineHeight: captionFont.LineHeight);
                        }
                        else {
                            chart.Put(stages[i].Name, captionFont, (x + next) / 2, floor + gap + positions[i].Top + (captionFont.LineHeight / 2),
                                captionFont.Measure(stages[i].Name), axisText, anchor: GeometryAnchor.Middle);
                        }
                    }
                    else {
                        chart.Put(stages[i].Name, stageFont, (x + next) / 2, height - MathF.Max((padding / 1.5f) + (stageFont.Size * 0.35f), stageFont.LineHeight / 2),
                            stageFont.Measure(stages[i].Name), axisText, anchor: GeometryAnchor.Middle);
                    }

                    from = end;
                }
                return true;
            }
            finally {
                if (wrapped is not null)
                    ArrayPool<PixelText?>.Shared.Return(wrapped, clearArray: true);
                if (rented is not null)
                    ArrayPool<CaptionBox>.Shared.Return(rented);
            }

            static float WordWidth(string text, LabelFont font) {
                float width = 0;
                int start = 0;
                for (int i = 0; i <= text.Length; i++) {
                    if (i < text.Length && !char.IsWhiteSpace(text[i]))
                        continue;
                    width = MathF.Max(width, font.Measure(text.AsSpan(start, i - start)));
                    start = i + 1;
                }
                return width;
            }
        }

        // The middle of an anchor's name, inside the map.
        Vector2 AnchorMiddle(Node node, float wide) {
            float line = small.LineHeight;
            return new(Math.Clamp(node.At.X, (wide / 2) + 2, MathF.Max((wide / 2) + 2, width - (wide / 2) - 2)),
                Math.Clamp(node.At.Y - 3, ceiling + (line / 2), MathF.Max(ceiling + (line / 2), floor - (line / 2))));
        }

        Vector2 NoteStart(WardleyMark mark, float wide) {
            Vector2 at = Place(mark.Visibility, mark.Evolution) - new Vector2(0, noteFont.Size * 0.35f);
            at.X = Math.Clamp(at.X, 2, MathF.Max(2, grows ? float.PositiveInfinity : width - wide - 2));
            return at;
        }

        // The places of the labels of a narrow map: each one's own place, or the nearest beside it with less of the map under it.
        // `plates` is what is taken: the names, circles, arrows and lines, to which the links' labels are added later.
        void Settle(ref PooledBuffer<Plate> plates, ref PooledBuffer<Vector2> notes) {
            plates.Add(new(new(VisibilityX(), (ceiling + floor) / 2), new(axisFont.LineHeight / 2, axisFont.Measure("Visibility") / 2), Vector2.UnitX));
            foreach (Node node in nodes) {
                if (node.Kind != WardleyComponentKind.Anchor)
                    plates.Add(new(node.At, new(node.Reach), Vector2.UnitX));
                if (node.Inertia)
                    plates.Add(new(new(InertiaX(node), node.At.Y), new(InertiaBar / 2, radius), Vector2.UnitX));
            }
            foreach (WardleyMark mark in marks) {
                Vector2 at = Place(mark.Visibility, mark.Evolution);
                if (mark.Kind is WardleyMarkKind.Accelerator or WardleyMarkKind.Deaccelerator) {
                    at.X = MathF.Max(0, MathF.Min(at.X, width - 60 - (thin / 2)));
                    plates.Add(new(at + new Vector2(30, 0), new(30, 23), Vector2.UnitX));
                    string text = Shown(document, chart, mark.Text, mark.TextForm);
                    float wide = chart.Width(text, markFont, true);
                    plates.Add(Around(new(MarkMiddle(at.X, wide) - (wide / 2), at.Y + 30 - (markFont.Size * 0.35f)), wide, markFont, text));
                }
                else if (mark.Kind == WardleyMarkKind.Annotation) {
                    plates.Add(new(at, new(10), Vector2.UnitX));
                }
            }
            if (listTexts is not null)
                plates.Add(new(listAt + (listExtent / 2), listExtent / 2, Vector2.UnitX));
            Buffer16<Vector2> room = default;
            Span<Vector2> places = room;
            places = places[..11];
            foreach (Node node in nodes) {
                float wide = chart.Width(node.Label, small, true);
                if (node.Kind != WardleyComponentKind.Anchor || node.Label.Length == 0 || wide > right - left - chart.Em(0.5f))
                    continue;
                Vector2 at = AnchorMiddle(node, wide), half = new(wide / 2, 0);
                for (int i = 0; i < 5; i++)
                    places[i] = at - half + new Vector2(0, Step(i) * small.LineHeight);
                node.Settled = Best(ref plates, places[..5], wide, small, node.Label) + half;
            }
            foreach (WardleyLink link in links) {
                if (Find(link.From) is { } a && Find(link.To) is { } b && a.At != b.At)
                    plates.Add(Line(a.At, b.At));
            }
            foreach (WardleyEvolve evolve in evolves) {
                if (Find(evolve.Name) is { } node && Place(node.Visibility, evolve.Target) is var target && target != node.At)
                    plates.Add(Line(node.At, target));
            }
            foreach ((_, List<Node> children, _) in groups) {
                if (children.Count == 0)
                    continue;
                Vector2 low = children[0].At - new Vector2(15, radius * 2), high = children[^1].At + new Vector2(15, radius * 2);
                plates.Add(Line(low, new(high.X, low.Y)));
                plates.Add(Line(new(low.X, high.Y), high));
                plates.Add(Line(low, new(low.X, high.Y)));
                plates.Add(Line(new(high.X, low.Y), high));
            }
            plates.Add(Line(new(left, floor), new(right, floor)));
            plates.Add(Line(new(left, ceiling), new(left, floor)));
            // Where an author moved a name it stays, as long as no other word or mark is there in the narrow map.
            foreach (Node node in nodes) {
                float wide = chart.Width(node.Label, small);
                if (node.Offset is null || node.Kind == WardleyComponentKind.Anchor || node.Label.Length == 0 || wide > right - left - chart.Em(0.5f))
                    continue;
                Vector2 at = Beside(node, wide, false);
                Plate name = Around(at, wide, small, node.Label);
                if (Hits(plates.Span, name) - (name.Meets(new(node.At, new(node.Reach), Vector2.UnitX)) ? Covered : 0) >= Covered)
                    continue;
                node.Settled = at;
                plates.Add(name);
            }
            foreach (Node node in nodes) {
                float wide = chart.Width(node.Label, small);
                if (node.Settled is not null || node.Kind == WardleyComponentKind.Anchor || node.Label.Length == 0 || wide > right - left - chart.Em(0.5f))
                    continue;
                Vector2 at = Beside(node, wide, false);
                // Right of it and above, as 13.0.0's; left; below; then further up and down, where a pipeline's frame is passed too.
                float more = at.X > node.At.X ? at.X - node.At.X : (geometry.LabelOffset ?? 8) + (node.Strategy == WardleyStrategy.None ? 0 : 10);
                float far = more + small.LineHeight, high = small.Size * 0.35f, start = node.At.X + more, end = node.At.X - more - wide;
                places[0] = at;
                (places[1], places[2], places[3]) = (new(end, at.Y), new(start, node.At.Y + more - high), new(end, node.At.Y + more - high));
                (places[4], places[5]) = (new(start, node.At.Y - far - high), new(start, node.At.Y + far - high));
                (places[6], places[7]) = (new(end, node.At.Y - far - high), new(end, node.At.Y + far - high));
                (places[8], places[9]) = (new(node.At.X - (wide / 2), node.At.Y - far - high), new(node.At.X - (wide / 2), node.At.Y + far - high));
                places[10] = new(node.At.X - (wide / 2), node.At.Y + far + small.LineHeight - high);
                node.Settled = Best(ref plates, places, wide, small, node.Label);
            }
            foreach (WardleyMark mark in marks) {
                if (mark.Kind != WardleyMarkKind.Note)
                    continue;
                string text = Shown(document, chart, mark.Text, mark.TextForm);
                float wide = chart.Width(text, noteFont, true);
                Vector2 at = NoteStart(mark, wide);
                for (int i = 0; i < 9; i++)
                    places[i] = at + new Vector2(0, Step(i) * noteFont.LineHeight * 0.75f);
                notes.Add(Best(ref plates, places[..9], wide, noteFont, text));
            }

            // 0, -1, 1, -2, 2 …
            static int Step(int i) {
                return (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
            }

            static Plate Line(Vector2 from, Vector2 to) {
                return new((from + to) / 2, new(Vector2.Distance(from, to) / 2, 0), from == to ? Vector2.UnitX : Vector2.Normalize(to - from));
            }

            Vector2 Best(ref PooledBuffer<Plate> plates, Span<Vector2> places, float wide, LabelFont font, string text) {
                Vector2 best = places[0];
                int least = int.MaxValue;
                foreach (Vector2 place in places) {
                    // The place of its own may lean over the map's frame, as 13.0.0's does; no other does.
                    if (place != places[0] && (place.X < 2 || place.X + wide > width - 2 || place.Y < ceiling || place.Y > floor))
                        continue;
                    int count = Hits(plates.Span, Around(place, wide, font, text));
                    if (count < least)
                        (best, least) = (place, count);
                }
                plates.Add(Around(best, wide, font, text));
                return best;
            }
        }

        static Plate Around(Vector2 at, float wide, LabelFont font, string text) {
            float high = (font.Size * 0.5f) + 1, more = text.AsSpan().Count('\n') * font.LineHeight / 2;
            return new(new(at.X + (wide / 2), at.Y + more), new((wide / 2) + 2, high + more), Vector2.UnitX);
        }

        // How much a place would cover: words and marks more than any line that runs through it.
        static int Hits(ReadOnlySpan<Plate> plates, in Plate plate) {
            int count = 0;
            foreach (ref readonly Plate other in plates) {
                if (plate.Meets(other))
                    count += other.Half.Y == 0 ? 1 : Covered;
            }
            return count;
        }

        // A link's label in a narrow map: 13.0.0's place, or another along the link and on its other side.
        static Vector2 BesideLink(ref PooledBuffer<Plate> plates, Vector2 middle, Vector2 way, Vector2 at, Vector2 half, float reach) {
            Vector2 off = at - middle, best = at;
            float room = MathF.Max(0, reach - half.X);
            int least = int.MaxValue;
            // Close to the line at five places along it, then farther off at the same five.
            for (int i = 0; i < 20 && least > 0; i++) {
                float along = (i / 2 % 5) switch { 0 => 0, 1 => -0.5f, 2 => 0.5f, 3 => -1, _ => 1 } * room;
                Vector2 place = middle + (way * along) + (off * ((i < 10 ? 1 : 2.5f) * (i % 2 == 0 ? 1 : -1)));
                int count = Hits(plates.Span, new(place, half with { Y = half.Y - 1 }, way));
                if (count < least)
                    (best, least) = (place, count);
            }
            plates.Add(new(best, half, way));
            return best;
        }

        // Where a component's label starts: right of it and above, or where the author moved it.
        Vector2 Beside(Node node, float wide, bool wrapped) {
            if (node.Settled is { } settled)
                return settled;
            float more = NameOffset(node);
            Vector2 at = node.At + (node.Offset is var (offsetX, offsetY) ? new Vector2(offsetX, offsetY) : new Vector2(more, -more)) - new Vector2(0, small.Size * 0.35f);
            // On the other side of it, when there is no room.
            if (!grows && node.Offset is null && at.X + wide > width - 2)
                at.X = node.At.X - more - wide;
            at.X = Math.Clamp(at.X, 2, MathF.Max(2, grows && !wrapped ? float.PositiveInfinity : width - wide - 2));
            if (!wrapped && node.Offset is null)
                at.Y = MathF.Max(at.Y, small.LineHeight / 2);
            // The annotations' box is drawn over what lies under it, so a name that would be there stands on the other side, or below.
            if (listTexts is null || wrapped || node.Offset is not null || node.Label.Length == 0 || !UnderList(at))
                return at;
            float other = at.X > node.At.X ? node.At.X - more - wide : node.At.X + more, below = node.At.Y + more - (small.Size * 0.35f);
            foreach (Vector2 place in (ReadOnlySpan<Vector2>)[new(other, at.Y), new(at.X, below), new(other, below)]) {
                if (place.X >= 2 && place.X + wide <= width - 2 && place.Y <= floor && !UnderList(place) && !OnAnother(place))
                    return place;
            }
            return at;

            bool OnAnother(Vector2 start) {
                Plate name = Around(start, wide, small, node.Label);
                foreach (Node next in nodes) {
                    if (next == node)
                        continue;
                    float span = chart.Width(next.Label, small);
                    Vector2 there = next.Kind == WardleyComponentKind.Anchor ? next.At - new Vector2(span / 2, 3)
                        : next.At + (next.Offset is var (x, y) ? new Vector2(x, y) : new Vector2(more, -more)) - new Vector2(0, small.Size * 0.35f);
                    if ((next.Label.Length > 0 && name.Meets(Around(there, span, small, next.Label))) || (next.Kind != WardleyComponentKind.Anchor && name.Meets(new(next.At, new(next.Reach), Vector2.UnitX))))
                        return true;
                }
                return false;
            }

            bool UnderList(Vector2 start) {
                return Around(start, wide, small, node.Label).Meets(new(listAt + (listExtent / 2), listExtent / 2, Vector2.UnitX));
            }
        }

        // The dashed lines between the stages, open where a component's, an anchor's or a note's label lies on one: Mermaid 13.0.0
        // draws them through the labels (deliberate-differences.json).
        void DrawStageLines() {
            if (stages.Count < 2)
                return;
            var boxes = new List<(float Left, float Right, float Top, float Bottom)>(nodes.Count);
            foreach (Node node in nodes) {
                float wide = chart.Width(node.Label, small, node.Kind == WardleyComponentKind.Anchor);
                // A label wider than the map is wrapped into it and crosses every stage.
                if (node.Label.Length == 0 || wide > right - left - chart.Em(0.5f))
                    continue;
                Vector2 at = node.Kind == WardleyComponentKind.Anchor ? (node.Settled ?? new(node.At.X, node.At.Y - 3)) - new Vector2(wide / 2, 0) : Beside(node, wide, false);
                Add(at, wide, small, node.Label);
            }
            int notes = 0;
            foreach (WardleyMark mark in marks) {
                if (mark.Kind != WardleyMarkKind.Note)
                    continue;
                string text = Shown(document, chart, mark.Text, mark.TextForm);
                float wide = chart.Width(text, noteFont, true);
                Vector2 at = settles ? settledNotes[notes++] : NoteStart(mark, wide);
                Add(at, wide, noteFont, text);
            }
            boxes.Sort(static (a, b) => a.Top.CompareTo(b.Top));
            bool bounded = stages.TrueForAll(static stage => stage.End is not null);
            for (int i = 1; i < stages.Count; i++) {
                double at = bounded ? stages[i - 1].End!.Value : (double)i / stages.Count;
                float x = left + ((float)at * (right - left)), from = ceiling;
                foreach ((float Left, float Right, float Top, float Bottom) box in boxes) {
                    if (x <= box.Left || x >= box.Right || box.Bottom <= from)
                        continue;
                    Dash(x, from, MathF.Min(box.Top, floor));
                    from = box.Bottom;
                }
                Dash(x, from, floor);
            }

            void Add(Vector2 at, float wide, LabelFont font, string text) {
                boxes.Add((at.X - 2, at.X + wide + 2, at.Y - (font.Size * 0.6f), at.Y + (font.Size * 0.6f) + (text.AsSpan().Count('\n') * font.LineHeight)));
            }

            void Dash(float x, float from, float to) {
                if (to - from > 1)
                    on.StrokePolyline([new(x, from), new(x, to)], new RgbaColor(axisInk, 204), thin, true, (5f, 5f));
            }
        }

        // Canonical ids win over pipeline display names, including when a display-name match occurs first.
        Node? Find(ReadOnlySpan<char> name, bool idOnly = false) {
            name = name.Trim();
            ReadOnlySpan<char> id = name, label = name;
            if (name.IndexOfAny('&', '#', '<') >= 0 || name.IndexOf('\\') >= 0 ||
                (name.Length >= 2 && name[0] is '"' or '`') || name.StartsWith("fa:fa-")) {
                id = label = Text(name, fold: false);
            }

            if (name.Contains("<br", StringComparison.OrdinalIgnoreCase))
                id = Id(name);
            return nodesById.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(id, out Node? node)
                || (!idOnly && nodesByLabel.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(label, out node)) ? node : null;
        }

        // As long as wide, its tip a tenth past the line's end (diagram-wardley layout.ts head).
        void Head(Vector2 end, Vector2 way, float size, int color) {
            Vector2 back = end - (way * (size * 0.9f)), side = new Vector2(-way.Y, way.X) * (size / 2);
            on.FillPolygon([end + (way * (size * 0.1f)), back + side, back - side], color);
        }

        // Mermaid 13 places a label's first line where one line sits, and any further line (a written \n) below it.
        void Put(string text, Vector2 at, LabelFont font, GeometryAnchor anchor = GeometryAnchor.Start, int? color = null, LabelDecoration decoration = LabelDecoration.None) {
            if (chart.IsStyled(text)) {
                chart.Put(text, font, at.X, at.Y, 0, color ?? axisText, decoration, anchor);
                return;
            }
            for (int start = 0; ; at.Y += font.LineHeight) {
                int end = text.IndexOf('\n', start);
                string line = end < 0 ? start == 0 ? text : text[start..] : text[start..end];
                float wide = font.Measure(line, decoration);
                chart.Put(line, font, anchor == GeometryAnchor.Middle ? at.X - (wide / 2) : at.X, at.Y, wide, color ?? axisText, decoration);
                if (end < 0)
                    return;
                start = end + 1;
            }
        }

        // Where the box with the annotations' texts goes, and its lines.
        void PlaceList() {
            List<WardleyMark> listed = [.. marks.Where(static mark => mark.Kind == WardleyMarkKind.Annotation)];
            if (listed.Count == 0 || marks.FindIndex(static mark => mark.Kind == WardleyMarkKind.Annotations) is not (>= 0 and int box))
                return;
            listed.Sort(static (a, b) => a.Number.CompareTo(b.Number));
            Vector2 corner = Place(marks[box].Visibility, marks[box].Evolution);
            // Mermaid 13 sets an annotation box's lines 16 apart, whatever their font (diagram-wardley layout/metrics.ts annotation.lineHeight).
            float line = AnnotationLine, wide = 0, below = 0;
            // Only an annotation with text has a line, and a box with no such line is not drawn (layout.ts annotationsBoxOf).
            List<(string Text, PixelText? Wrapped)> texts = [];
            // A narrow map wraps them into its own width, beside the name up its side.
            float space = responsive ? MathF.Max(21, width - 2 - (VisibilityX() + (axisFont.LineHeight / 2) + 2)) : float.PositiveInfinity, most = space - 20;
            foreach (WardleyMark mark in listed) {
                if (Shown(document, chart, mark.Text, mark.TextForm) is not { Length: > 0 } text)
                    continue;
                text = chart.Join(mark.Number.ToString(CultureInfo.InvariantCulture) + ". ", text, "");
                float reach = chart.Width(text, boxFont);
                PixelText? wrapped = reach > most ? chart.WrapBounded(text, boxFont, most) : null;
                wide = MathF.Max(wide, wrapped?.Size.X ?? reach);
                below += (wrapped is null ? text.AsSpan().Count('\n') : wrapped.Lines.Count - 1) * boxFont.LineHeight;
                texts.Add((text, wrapped));
            }
            if (texts.Count == 0)
                return;
            // Mermaid 13 sizes the box from its widest line, padded 10, plus 105 (metrics.ts annotation.extraWidth), and half a line taller
            // with the further lines of its texts; the first line stands a whole line down.
            listExtent = new(MathF.Min(wide + 20 + 105, MathF.Max(wide + 20, space)), (texts.Count * line) + below + 20 + (boxFont.LineHeight / 2));
            listAt = Vector2.Max(Vector2.Min(corner, new Vector2(right, floor) - listExtent), new Vector2(MathF.Min(left, width - listExtent.X), ceiling));
            listTexts = texts;
        }

        void Annotate() {
            List<WardleyMark> listed = [.. marks.Where(static mark => mark.Kind == WardleyMarkKind.Annotation)];
            foreach (WardleyMark mark in listed) {
                Vector2 at = Place(mark.Visibility, mark.Evolution);
                string number = mark.Number.ToString(CultureInfo.InvariantCulture);
                var reach = new Vector2(MathF.Max(10, (small.Measure(number) / 2) + 3));
                on.FillEllipse(at, reach, paint?.AnnotationFill ?? theme?.NoteFill ?? PixelScene.Backdrop);
                on.StrokeEllipse(at, reach, paint?.AnnotationStroke ?? theme?.NoteStroke ?? PixelScene.Foreground, 1.5f * thin);
                on.Area(on.Part(ScenePartKind.Note, string.Empty, number + ". " + Shown(document, chart, mark.Text, mark.TextForm), sourceSpan: mark.Node.Span, ast: AstNames.On ? new("annotation:", number) : null), at - reach, at + reach);
                Put(number, at, numberFont, GeometryAnchor.Middle, (paint?.AnnotationText ?? theme?.NoteText)?.Rgb, LabelDecoration.Bold);
            }
            if (listTexts is null)
                return;
            (Vector2 corner, Vector2 extent) = (listAt, listExtent);
            on.FillRectangle(corner, corner + extent, AnnotationCorner, paint?.AnnotationFill ?? theme?.NoteFill ?? PixelScene.Backdrop);
            on.StrokeRectangle(corner, corner + extent, AnnotationCorner, paint?.AnnotationStroke ?? theme?.NoteStroke ?? PixelScene.Foreground, 1.5f * thin);
            float down = 10;
            foreach ((string text, PixelText? wrapped) in listTexts) {
                Vector2 at = corner + new Vector2(10, down += AnnotationLine);
                int? words = (paint?.AnnotationText ?? theme?.NoteText)?.Rgb;
                if (wrapped is not null)
                    chart.Block(wrapped, at.X, at.Y - (boxFont.LineHeight / 2), color: words ?? axisText, lineHeight: boxFont.LineHeight);
                else
                    Put(text, at, boxFont, color: words);
                down += (wrapped is null ? text.AsSpan().Count('\n') : wrapped.Lines.Count - 1) * boxFont.LineHeight;
            }
        }

        void Axis(float x1, float y1, float x2, float y2) {
            on.StrokeLine(new(x1, y1), new(x2, y2), axisInk, thin);
        }

        static Vector2 Unit(Vector2 vector) {
            return vector == Vector2.Zero ? vector : Vector2.Normalize(vector);
        }
    }
}
