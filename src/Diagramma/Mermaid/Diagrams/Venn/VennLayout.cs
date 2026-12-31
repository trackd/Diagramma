using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Venn;

/// <summary>
/// Venn diagrams in pixels, as Mermaid 13.0.0 lays them out (<c>diagram-venn/src/layout/layout.ts</c>): circles whose areas are the
/// sets' sizes and whose overlaps are the unions' (<see cref="VennSolver"/>), a label at each area's own middle, clear of the labels
/// before it, and the text nodes in a grid below it.
/// </summary>
internal static class VennLayout {
    private const int MaxSets = 32, MaxAreas = 512;

    private sealed class Area {
        internal required int[] Sets { get; init; }
        internal string Label = string.Empty;
        internal string Id = string.Empty;
        internal SourceSpan Span;
        internal AstName? Ast { get => AstNames.Of(_ast); set => _ast = AstNames.Keep(value); }
        private int _ast;
        internal double Size;
        internal readonly List<Text> Texts = [];
        internal RgbaColor? Fill, Stroke, Color;
        internal float? Width, Opacity;
        internal float Fade = 1;
        /// <summary>A pair the source did not write, added for the layout alone: it has no part and draws nothing.</summary>
        internal bool Implied;
        internal bool IsSet => Sets.Length == 1;
    }

    private sealed class Text {
        internal required string Id { get; init; }
        internal required string Label { get; init; }
        internal RgbaColor? Color;
    }

    /// <summary>A text and the box it stands in.</summary>
    private readonly record struct Placed(PixelText Text, float X, float Y, RgbaColor Color) {
        internal float Bottom => Y + Text.Size.Y;

        internal bool Meets(float left, float top, float right, float bottom) =>
            X < right && left < X + Text.Size.X && Y < bottom && top < Bottom;

        internal bool Meets(in Placed other) => Meets(other.X, other.Y, other.X + other.Text.Size.X, other.Bottom);
    }

    /// <summary>
    /// Mermaid 13's (and v12's) <c>ensurePairwiseSubsets</c>: each pair of sets inside a union of three or more that the source
    /// does not size itself overlaps at a quarter of the smaller set, so a triple union has room where all of them meet.
    /// </summary>
    private static void AddImpliedPairs(List<Area> areas, string[] ids) {
        int written = areas.Count;
        for (int a = 0; a < written; a++) {
            if (areas[a].Sets.Length < 3)
                continue;
            int[] members = ById(areas[a].Sets, ids);
            for (int i = 0; i < members.Length - 1; i++) {
                for (int j = i + 1; j < members.Length; j++) {
                    (int first, int second) = (Math.Min(members[i], members[j]), Math.Max(members[i], members[j]));
                    if (first < 0 || Find(areas, first, second) >= 0)
                        continue;
                    double size = Math.Min(SetSize(areas, written, first), SetSize(areas, written, second)) / 4;
                    areas.Add(new Area { Sets = [first, second], Size = size, Implied = true });
                }
            }
        }

        static int Find(List<Area> areas, int first, int second) {
            for (int i = 0; i < areas.Count; i++) {
                if (areas[i].Sets is [var x, var y] && x == first && y == second)
                    return i;
            }

            return -1;
        }

        static double SetSize(List<Area> areas, int written, int set) {
            for (int i = 0; i < written; i++) {
                if (areas[i].Sets is [var only] && only == set)
                    return areas[i].Size;
            }

            return 0;
        }
    }

    /// <summary>The sets of an area in the order of their ids, as Mermaid lists them; a set the source does not have stays first.</summary>
    private static int[] ById(int[] sets, string[] ids) {
        int[] sorted = [.. sets];
        Array.Sort(sorted, (a, b) => a < 0 || b < 0 ? a.CompareTo(b) : string.CompareOrdinal(ids[a], ids[b]));
        return sorted;
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        (float width, float height, float padding, bool debug) = VennConfiguration.VennCanvas(document);
        var chart = new PixelChart(options, caption);
        (scene, size) = (chart.Scene, default);
        string? title = null;
        var sets = new Dictionary<string, int>(StringComparer.Ordinal);
        var areas = new List<Area>();
        // Sets, unions and text nodes count against the host node limit (Mermaid 13 limits.spec.ts); the set and area caps
        // of this layout stay below it.
        int nodes = 0;
        for (int row = 1; row < document.NodeCount; row++) {
            SourceSpan span = document.Row(row).Span;
            var node = new SyntaxNode(document, row);
            switch (document.Row(row).Kind) {
                case SyntaxKind.Title:
                    LabelWarnings.CheckWritten(document, new Title(node).TextSpan);
                    title = LabelMarkup.Decode(document, chart, document.Text(new Title(node).TextSpan));
                    if (!ValidDiagramLabel(title))
                        return document.Fail(span, DiagnosticCode.InvalidLabelText);
                    break;
                case SyntaxKind.VennArea: {
                    if (++nodes > options.MaxNodes)
                        return document.Fail(span, DiagnosticCode.TooManyNodes, Cap.Nodes(options.MaxNodes, "areas and texts", host: true));
                    var written = new VennArea(node);
                    // Mermaid 13 (D417): a negative size, or one whose square is not finite, is laid out as 0 with a warning; any
                    // other size is drawn, however large.
                    double? writtenSize = written.Size;
                    bool invalidSize = writtenSize is { } value && (value < 0 || !double.IsFinite(value * value));
                    if (invalidSize && !document.Diagnostics.ToArray().Any(diagnostic => diagnostic.Code == DiagnosticCode.ValueOutOfRange && diagnostic.Span == written.SizeSpan))
                        document.Report(DiagnosticSeverity.Warning, written.SizeSpan, DiagnosticCode.ValueOutOfRange);
                    if (!written.IsUnion) {
                        foreach (VennMember member in written.Members)
                            sets.TryAdd(member.Name.ToString(), sets.Count);
                        if (sets.Count > MaxSets)
                            return document.Fail(span, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxSets, "sets", host: false));
                    }
                    int[] of = Members(written.Members);
                    if (areas.Count == MaxAreas)
                        return document.Fail(span, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxAreas, "areas", host: false));
                    Area? area = areas.Find(other => other.Sets.AsSpan().SequenceEqual(of));
                    // `union A,A` is the set A itself: its name and label stay, as Mermaid 13 draws them.
                    if (area is { IsSet: true } && written.IsUnion)
                        break;
                    if (area is null)
                        areas.Add(area = new Area { Sets = of });
                    string id = string.Empty;
                    foreach (VennMember member in written.Members)
                        id += (id.Length > 0 ? "," : string.Empty) + member.Name.ToString();
                    area.Id = id;
                    if (AstNames.On && written.IsUnion) {
                        var names = new List<string>();
                        foreach (VennMember member in written.Members)
                            names.Add(member.Name.ToString());
                        // Mermaid 13 names a union by its sets in the order of their names (diagram-venn parser/ast.ts).
                        names.Sort(StringComparer.Ordinal);
                        area.Ast = new("union:", Suffix: string.Join('+', names.ConvertAll(static name => SvgAstIds.Escape(name, "%>@#+"))));
                    }
                    area.Span = span;
                    LabelWarnings.CheckWritten(document, span, written.Label, written.LabelForm == TextForm.Quoted);
                    area.Label = LabelMarkup.Decode(document, chart, MermaidText.WithoutComments(written.Label), quoted: written.LabelForm == TextForm.Quoted);
                    if (!written.HasLabel && !written.IsUnion)
                        area.Label = LabelMarkup.Decode(document, chart, area.Id, quoted: VennTable.HasQuotedName(written));
                    // As venn.js has it: ten for a set, and less for where more of them meet.
                    area.Size = invalidSize ? 0 : writtenSize ?? (10.0 / (of.Length * of.Length));
                    if (!ValidDiagramLabel(area.Label, literal: true))
                        return document.Fail(span, DiagnosticCode.InvalidLabelText);
                    break;
                }
                case SyntaxKind.VennText: {
                    if (++nodes > options.MaxNodes)
                        return document.Fail(span, DiagnosticCode.TooManyNodes, Cap.Nodes(options.MaxNodes, "areas and texts", host: true));
                    var written = new VennText(node);
                    bool quoted = (written.HasLabel ? written.LabelForm : written.IdForm) == TextForm.Quoted;
                    LabelWarnings.CheckWritten(document, node.Span, written.HasLabel ? written.Label : written.Id, quoted);
                    string text = LabelMarkup.Decode(document, chart, MermaidText.WithoutComments(written.HasLabel ? written.Label : written.Id), quoted: quoted);
                    if (!ValidDiagramLabel(text, literal: true))
                        return document.Fail(span, DiagnosticCode.InvalidLabelText);
                    int[] of = Members(written.TryGetArea(out VennArea owner) ? owner.Members : written.Members);
                    if (areas.Find(other => other.Sets.AsSpan().SequenceEqual(of)) is { } area)
                        area.Texts.Add(new() { Id = written.Id.ToString(), Label = text });
                    else
                        document.Report(DiagnosticSeverity.Warning, span, DiagnosticCode.NotRendered);
                    break;
                }
            }
        }
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind == SyntaxKind.VennStyle)
                Style(new VennStyle(new SyntaxNode(document, row)));
        }
        string[] ids = new string[sets.Count];
        foreach ((string id, int index) in sets)
            ids[index] = id;
        AddImpliedPairs(areas, ids);

        var circles = new Area[sets.Count];
        foreach (Area area in areas) {
            if (area.IsSet)
                circles[area.Sets[0]] = area;
        }
        // Empty sets have no painted area; only the local solve indices change.
        int[] visible = [.. Enumerable.Range(0, circles.Length).Where(i => circles[i].Size > 0)];
        if (visible.Length != circles.Length) {
            int[] indices = Enumerable.Repeat(-1, circles.Length).ToArray();
            for (int i = 0; i < visible.Length; i++)
                indices[visible[i]] = i;
            areas.RemoveAll(area => area.Sets.Any(index => indices[index] < 0));
            foreach (Area area in areas) {
                for (int i = 0; i < area.Sets.Length; i++)
                    area.Sets[i] = indices[area.Sets[i]];
            }

            circles = [.. visible.Select(index => circles[index])];
            ids = [.. visible.Select(index => ids[index])];
        }
        if (circles.Length == 0) {
            LabelFont font = chart.Font with { Size = chart.Em(2) };
            string? blankHeading = string.IsNullOrEmpty(title) ? caption : title;
            float middle = 16 * width / 800;
            (width, height) = (MathF.Max(width, chart.Em(8)), MathF.Max(height, chart.Em(8)));
            if (!string.IsNullOrEmpty(blankHeading)) {
                Vector2 extent = chart.Wrap(blankHeading, font, float.PositiveInfinity, false).Size;
                width = MathF.Max(width, extent.X + (chart.Margin * 2));
                // The title stands as it does over sets, and what is above the canvas is added to it.
                float above = MathF.Max(0, (extent.Y / 2) - middle);
                (middle, height) = (middle + above, height + above);
            }
            chart.Begin(blankHeading, font, false, width / 2, middle, color: (options.Theme?.VennTitleText ?? options.Theme?.Title)?.Rgb, emptyHeight: 0);
            chart.Finish(width, height);
            size = chart.Size;
            return true;
        }
        // Mermaid 13's lengths are for a canvas 1600 px wide (metrics.ts); the title keeps its 32 px on any canvas and the labels and
        // texts a floor of 8 px a 20 px line.
        width = MathF.Max(width, chart.Em(8));
        float scale = width / 1600, typeScale = MathF.Max(scale * 2, 0.4f);
        LabelFont headingFont = chart.Font with { Size = chart.Em(2) };
        string? heading = string.IsNullOrEmpty(title) ? chart.Caption : title;
        PixelText? headingText = string.IsNullOrEmpty(heading) ? null : chart.Wrap(heading, headingFont, float.PositiveInfinity, false, headingFont.LineHeight);
        float top = headingText is null ? 0 : 48 * scale;
        height = MathF.Max(height, top + chart.Em(8));
        if (padding * 2 >= MathF.Min(width, height - top))
            padding = 0;
        var regions = new List<VennSolver.Region>(areas.Count);
        foreach (Area area in areas)
            regions.Add(new(ById(area.Sets, ids), area.Size));
        (double X, double Y)?[] centres = [];
        var at = new Vector2[circles.Length];
        float[] radii = new float[circles.Length];
        LabelFont labelFont = chart.Font with { Size = chart.Em(1.5f) * typeScale };
        LabelFont textFont = chart.Font with { Size = chart.Em(1.25f) * typeScale };
        // An overlap's label and a text node take vennSetTextColor where the author writes it (diagram-venn render/paint.ts).
        RgbaColor ink = new(options.Theme?.VennSetText ?? PixelScene.Foreground);
        var labels = new List<Placed>();
        int[] own = new int[areas.Count];
        var texts = new List<Placed>();
        var debugCircles = new List<(Vector2 At, float Radius)>();
        var debugCells = new List<(Vector2 Min, Vector2 Max)>();
        // On a canvas so small that its text stands at that floor, a drawing whose texts leave their areas grows to the least one
        // where they are in proportion.
        if (Arrange() && typeScale > scale * 2) {
            float grown = typeScale / (scale * 2);
            (width, height, scale, top) = (width * grown, height * grown, scale * grown, top * grown);
            Arrange();
        }

        Vector2 shift = new(0, top), low = Vector2.Zero, high = new(width, height);
        for (int i = 0; i < at.Length; i++) {
            at[i] += shift;
            Hold(at[i] - new Vector2(radii[i] + (StrokeOf(i) / 2)), at[i] + new Vector2(radii[i] + (StrokeOf(i) / 2)));
        }
        foreach (Placed label in labels)
            Hold(new Vector2(label.X, label.Y) + shift, new Vector2(label.X + label.Text.Size.X, label.Bottom) + shift);
        foreach (Placed text in texts)
            Hold(new Vector2(text.X, text.Y) + shift, new Vector2(text.X + text.Text.Size.X, text.Bottom) + shift);
        if (debug) {
            foreach ((Vector2 centre, float radius) in debugCircles)
                Hold(centre + shift - new Vector2(radius + (0.75f * scale)), centre + shift + new Vector2(radius + (0.75f * scale)));
            foreach ((Vector2 min, Vector2 max) in debugCells)
                Hold(min + shift - new Vector2(scale / 2), max + shift + new Vector2(scale / 2));
        }
        if (headingText is not null)
            Hold(new((width - headingText.Size.X) / 2, (32 * scale) - (headingText.Size.Y / 2)), new((width + headingText.Size.X) / 2, (32 * scale) + (headingText.Size.Y / 2)));
        shift -= low;
        for (int i = 0; i < at.Length; i++)
            at[i] -= low;
        chart.Begin(heading, headingFont, false, (width / 2) - low.X, (32 * scale) - (headingText is null ? 0 : (headingText.Size.Y - headingFont.LineHeight) / 2) - low.Y,
            color: (options.Theme?.VennTitleText ?? options.Theme?.Title)?.Rgb, lineHeight: headingFont.LineHeight, emptyHeight: 0);

        // A set's part has its index; unions are over them.
        foreach (Area circle in circles)
            chart.Scene.Part(ScenePartKind.Group, circle.Id, Told(circle), sourceSpan: circle.Span, ast: circle.Ast);
        for (int i = 0; i < circles.Length; i++) {
            Vector2[] outline = Circle(at[i], radii[i]);
            Area set = circles[i];
            // A set without a fill keeps its outline: it is the set.
            RgbaColor outer = set.Stroke ?? (set.Fill is { Alpha: > 0 } filled ? filled : new(SetColor(i)));
            if (set.Size > 0 && set.Fill?.Alpha != 0)
                chart.Scene.FillPolygon(outline, new ArcRuns(new(radii[i]), outline.Length), Faded(set.Fill ?? new(SetColor(i)), (set.Opacity ?? 0.1f) * set.Fade));
            if (outer.Alpha > 0 && StrokeOf(i) > 0)
                chart.Scene.StrokeEllipse(at[i], new(radii[i]), Faded(outer, 0.95f * set.Fade), StrokeOf(i) * PixelScene.LinePixel);
            chart.Scene.Area(i, outline);
        }
        foreach (Area area in areas.Where(static area => !area.IsSet && !area.Implied && area.Size > 0).OrderBy(static area => area.Sets.Length)) {
            int part = chart.Scene.Part(ScenePartKind.Group, area.Id, Told(area), sourceSpan: area.Span, ast: area.Ast);
            List<Vector2> overlap = [.. Circle(at[area.Sets[0]], radii[area.Sets[0]])];
            foreach (int other in area.Sets.AsSpan(1))
                overlap = Clip(overlap, at[other], radii[other]);
            if (overlap.Count < 3)
                continue;
            if (area.Fill is { Alpha: > 0 } fill)
                chart.Scene.FillPolygon(CollectionsMarshal.AsSpan(overlap), fill);
            chart.Scene.Area(part, [.. overlap]);
        }
        foreach (Placed label in labels)
            Put(label);
        if (debug) {
            var dash = new StrokePattern(6 * scale, 4 * scale);
            foreach ((Vector2 centre, float radius) in debugCircles)
                chart.Scene.StrokeEllipse(centre + shift, new(radius), 0x800080, 1.5f * scale * PixelScene.LinePixel, dash);
            dash = new(4 * scale, 3 * scale);
            foreach ((Vector2 min, Vector2 max) in debugCells)
                chart.Scene.StrokeRectangle(min + shift, max + shift, 0, 0x008080, scale * PixelScene.LinePixel, dash);
        }
        foreach (Placed text in texts)
            Put(text);
        chart.Finish(high.X - low.X, high.Y - low.Y, titleMargin: 0);
        size = chart.Size;
        return true;

        // Solves and places everything; true when a text crosses the edge of a circle.
        bool Arrange() {
            (VennSolver.Circle[] solved, centres) = VennSolver.Solve(ids, regions, width, height - top, padding);
            for (int i = 0; i < at.Length; i++) {
                // The speck a set is beside one a hundred digits larger still has a size.
                (at[i], radii[i]) = (new((float)solved[i].X, (float)solved[i].Y), MathF.Max((float)solved[i].Radius, 0.01f));
            }
            labels.Clear();
            texts.Clear();
            debugCircles.Clear();
            debugCells.Clear();
            bool crosses = false;
            for (int i = 0; i < areas.Count; i++) {
                Area area = areas[i];
                own[i] = -1;
                // The circles of a union may not meet at all.
                if (area.Implied || area.Label.Length == 0 || centres[i] is not { } centre)
                    continue;
                PixelText text = Capped(area.Label, radii[regions[i].Sets[0]]);
                Placed label = Clear(new(text, MathF.Floor((float)centre.X) - (text.Size.X / 2), MathF.Floor((float)centre.Y) - (text.Size.Y / 2),
                    area.Color ?? (area.IsSet ? OnFill(area.Fill is { Alpha: > 0 } fill ? fill : new(SetColor(area.Sets[0]))) : ink)), labels);
                own[i] = labels.Count;
                labels.Add(label);
                crosses |= Crosses(label, area);
            }
            for (int i = 0; i < areas.Count; i++) {
                if (areas[i].Texts.Count == 0 || centres[i] is not { } centre)
                    continue;
                int first = texts.Count;
                Grid(i, new((float)centre.X, (float)centre.Y));
                foreach (Placed text in CollectionsMarshal.AsSpan(texts)[first..])
                    crosses |= Crosses(text, areas[i]);
            }
            return crosses;
        }

        bool Crosses(in Placed text, Area area) {
            Vector2 min = new(text.X, text.Y), max = new(text.X + text.Text.Size.X, text.Bottom);
            for (int set = 0; set < at.Length; set++) {
                float near = Vector2.Distance(Vector2.Clamp(at[set], min, max), at[set]);
                float far = Vector2.Max(Vector2.Abs(min - at[set]), Vector2.Abs(max - at[set])).Length();
                float gap = MathF.Max(StrokeOf(set), 1.5f);
                if (far > radii[set] - gap && (near < radii[set] + gap || Array.IndexOf(area.Sets, set) >= 0))
                    return true;
            }
            return false;
        }

        void Hold(Vector2 min, Vector2 max) {
            (low, high) = (Vector2.Min(low, min), Vector2.Max(high, max));
        }

        void Put(in Placed text) {
            chart.Block(text.Text, text.X + shift.X + (text.Text.Size.X / 2), text.Y + shift.Y, GeometryAnchor.Middle, text.Color.Rgb, lineHeight: text.Text.Font.LineHeight, alpha: text.Color.IsOpaque ? null : text.Color.Alpha);
        }

        float StrokeOf(int set) {
            return circles[set].Width ?? (2.5f * typeScale);
        }

        static RgbaColor Faded(RgbaColor ink, float opacity) {
            return ink with { Alpha = (byte)MathF.Round(ink.Alpha * opacity) };
        }

        RgbaColor OnFill(RgbaColor fill) {
            // khroma's isDark (diagram-venn render/colour.ts): a relative luminance below one half.
            bool dark = PixelChart.Luminance((chart.Options.Theme?.Background ?? 0xffffff).Rgb) < 0.5;
            return fill with { Rgb = ThemeVariables.Adjust(fill.Rgb, 0, lightness: dark ? 30 : -30) };
        }

        // A label at most three lines high: its lines past the third join it, and it is as wide as that takes.
        PixelText Capped(string label, float wrap) {
            const int Most = 3;
            ReadOnlySpan<char> rest = label;
            for (int line = 1; line < Most && rest.IndexOf('\n') is >= 0 and int feed; line++)
                rest = rest[(feed + 1)..];
            if (rest.Contains('\n') && !chart.IsStyled(label))
                label = string.Concat(label.AsSpan(0, label.Length - rest.Length), rest.ToString().Replace('\n', ' '));
            PixelText text = chart.Wrap(label, labelFont, wrap, lineHeight: labelFont.LineHeight);
            if (Lines(text) <= Most)
                return text;
            PixelText best = chart.Wrap(label, labelFont, float.PositiveInfinity, lineHeight: labelFont.LineHeight);
            if (Lines(best) >= Most)
                return best;
            float narrow = wrap, wide = best.Size.X;
            for (int step = 0; step < 24; step++) {
                float middle = (narrow + wide) / 2;
                text = chart.Wrap(label, labelFont, middle, lineHeight: labelFont.LineHeight);
                if (Lines(text) <= Most)
                    (wide, best) = (middle, text);
                else
                    narrow = middle;
            }
            return best;

            int Lines(PixelText of) {
                return (int)MathF.Round(of.Size.Y / labelFont.LineHeight);
            }
        }

        static Placed Clear(Placed label, List<Placed> taken) {
            while (true) {
                float under = label.Y;
                foreach (Placed other in taken) {
                    if (label.Meets(other))
                        under = MathF.Max(under, other.Bottom);
                }
                if (under <= label.Y)
                    return label;
                label = label with { Y = under };
            }
        }

        // The text nodes of an area: a grid in its inner circle, below its own label and clear of the others' (layout.ts textAreasOf).
        void Grid(int index, Vector2 centre) {
            const float Cell = 0.9f, Box = 1.9f;
            Area area = areas[index];
            int count = area.Texts.Count;
            float inner = float.PositiveInfinity, least = float.PositiveInfinity;
            foreach (int set in area.Sets) {
                inner = MathF.Min(inner, radii[set] - Vector2.Distance(centre, at[set]));
                least = MathF.Min(least, radii[set]);
            }
            if (inner <= 0)
                inner = least * 0.6f;
            float gridWidth = MathF.Max(80 * scale, inner * Box), gridHeight = MathF.Max(60 * scale, inner * Box);
            float gridTop = centre.Y - (gridHeight / 2) + (area.Label.Length > 0 ? MathF.Min(32 * scale, inner * 0.25f) : 0) + (count <= 2 ? 30 * scale : 0);
            int columns = (int)MathF.Ceiling(MathF.Sqrt(count)), rows = (count + columns - 1) / columns;
            float cellWidth, cellHeight;
            Cells();
            float below = float.NegativeInfinity;
            if (own[index] >= 0) {
                below = labels[own[index]].Bottom;
            }
            else {
                for (int node = 0; node < count; node++) {
                    Placed text = Node(node);
                    foreach (Placed label in labels) {
                        if (text.Meets(label))
                            below = MathF.Max(below, label.Bottom);
                    }
                }
            }
            if (below > float.NegativeInfinity) {
                float word = 1;
                foreach (Text node in area.Texts)
                    word = MathF.Max(word, chart.Wrap(node.Label, textFont, 0, lineHeight: textFont.LineHeight).Size.X);
                columns = Math.Clamp((int)(gridWidth * Cell / word), 1, columns);
                rows = (count + columns - 1) / columns;
                float full = gridWidth;
                gridTop = MathF.Max(gridTop, below + (10 * scale));
                for (int pass = 0; ; pass++) {
                    gridWidth = full;
                    Fit();
                    below = float.NegativeInfinity;
                    for (int node = 0; node < count; node++) {
                        float x = centre.X - (gridWidth / 2) + (cellWidth * ((node % columns) + ((1 - Cell) / 2))), y = gridTop + (cellHeight * ((node / columns) + ((1 - Cell) / 2)));
                        foreach (Placed label in labels) {
                            // A source with hundreds of labels in the way goes below them all.
                            if (pass == 8 || label.Meets(x, y, x + (cellWidth * Cell), y + (cellHeight * Cell)))
                                below = MathF.Max(below, label.Bottom);
                        }
                    }
                    if (below + (10 * scale) <= gridTop)
                        break;
                    gridTop = below + (10 * scale);
                }
            }
            debugCircles.Add((centre, inner));
            for (int node = 0; node < count; node++) {
                Vector2 min = new(centre.X - (gridWidth / 2) + (cellWidth * (node % columns)), gridTop + (cellHeight * (node / columns)));
                debugCells.Add((min, min + new Vector2(cellWidth, cellHeight)));
                texts.Add(Node(node));
            }

            void Cells() {
                (cellWidth, cellHeight) = (gridWidth / columns, gridHeight / rows);
            }

            Placed Node(int node) {
                Text of = area.Texts[node];
                PixelText text = chart.Wrap(of.Label, textFont, cellWidth * Cell, lineHeight: textFont.LineHeight);
                return new(text, centre.X - (gridWidth / 2) + (cellWidth * ((node % columns) + 0.5f)) - (text.Size.X / 2),
                    gridTop + (cellHeight * ((node / columns) + 0.5f)) - (text.Size.Y / 2), of.Color ?? ink);
            }

            // As wide as the circle is where the grid stands, while its texts still fit.
            void Fit() {
                (gridHeight, _) = Tall(gridWidth);
                for (int pass = 0; pass < 8; pass++) {
                    float from = gridTop - centre.Y, to = from + gridHeight;
                    float far = to <= inner ? MathF.Max(MathF.Abs(from), to) : MathF.Abs(from);
                    float next = MathF.Max(80 * scale, MathF.Min(gridWidth, 2 * MathF.Sqrt(MathF.Max(0, (inner * inner) - (far * far)))));
                    if (next >= gridWidth)
                        break;
                    (float tall, bool fits) = Tall(next);
                    if (!fits || gridTop + tall > centre.Y + inner)
                        break;
                    (gridWidth, gridHeight) = (next, tall);
                }
                Cells();
            }

            (float Height, bool Fits) Tall(float of) {
                float box = of / columns * Cell, tall = 0;
                bool fits = true;
                foreach (Text node in area.Texts) {
                    Vector2 extent = chart.Wrap(node.Label, textFont, box, lineHeight: textFont.LineHeight).Size;
                    tall = MathF.Max(tall, extent.Y);
                    fits &= extent.X <= box;
                }
                return (MathF.Max(60 * scale, rows * tall / Cell), fits);
            }
        }

        int SetColor(int index) {
            IReadOnlyList<RgbaColor>? colors = chart.Options.Theme?.Venn;
            return colors is null ? chart.Color(index) : colors[index % colors.Count].Rgb;
        }

        int[] Members(SyntaxChildren<VennMember> members) {
            var of = new SortedSet<int>();
            foreach (VennMember member in members)
                of.Add(sets.GetValueOrDefault(member.Name.ToString(), -1));
            return [.. of];
        }

        void Style(VennStyle style) {
            int[] of = Members(style.Members);
            // One name is also that of a text node.
            string? name = null;
            int names = 0;
            foreach (VennMember member in style.Members)
                (name, names) = (member.Name.ToString(), names + 1);
            bool texts = false;
            if (names == 1) {
                foreach (Area owner in areas) {
                    foreach (Text text in owner.Texts) {
                        if (text.Id != name)
                            continue;
                        texts = true;
                        foreach (StyleDeclaration declaration in style.Declarations) {
                            if (declaration.Property is "color")
                                Color(declaration.Value.Trim('"'), ref text.Color, words: true);
                        }
                    }
                }
            }
            if (areas.Find(other => other.Sets.AsSpan().SequenceEqual(of)) is not { } area) {
                if (texts)
                    return;
                document.Report(DiagnosticSeverity.Warning, style.Node.Span, DiagnosticCode.NotRendered);
                return;
            }
            foreach (StyleDeclaration declaration in style.Declarations) {
                ReadOnlySpan<char> value = declaration.Value.Trim('"');
                bool known = declaration.Property switch {
                    "fill" => Color(value, ref area.Fill),
                    "stroke" when area.IsSet => Color(value, ref area.Stroke),
                    "color" => Color(value, ref area.Color, words: true),
                    "stroke-width" when area.IsSet => Width(value, ref area.Width),
                    "fill-opacity" when area.IsSet => Share(value, ref area.Opacity),
                    "opacity" when area.IsSet => Faint(value, area),
                    _ => false,
                };
                if (!known)
                    document.Report(DiagnosticSeverity.Info, declaration.Node.Span, DiagnosticCode.NotRendered);
            }
        }

        // Words that paint nothing would be lost: they keep their ink.
        static bool Color(ReadOnlySpan<char> text, ref RgbaColor? color, bool words = false) {
            if (!StyleDirectives.StyleRegistry.Color(text, out TextColor read) || read.IsDefault || (words && read.Alpha == 0))
                return false;
            color = new(read.Rgb, read.Alpha);
            return true;
        }

        static bool Width(ReadOnlySpan<char> text, ref float? width) {
            if (!StyleDirectives.StyleRegistry.DashLength(text, out float value) || value is not (>= 0 and <= 64) || StrokePattern.IsRelative(value, out _, out _))
                return false;
            width = value;
            return true;
        }

        static bool Share(ReadOnlySpan<char> text, ref float? share) {
            if (StyleValues.Dropped("fill-opacity", text) is not null || !StyleDirectives.StyleRegistry.TryFillOpacity(text, out byte alpha))
                return false;
            share = alpha / 255f;
            return true;
        }

        static bool Faint(ReadOnlySpan<char> text, Area area) {
            float? share = null;
            if (!Share(text, ref share))
                return false;
            area.Fade = share.GetValueOrDefault();
            return true;
        }

        static string Told(Area area) {
            return string.Join('\n', area.Texts.Select(static text => text.Label).Prepend(area.Label.Length > 0 ? area.Label : area.Id.Replace(",", " ∩ ", StringComparison.Ordinal)));
        }
    }

    private static Vector2[] Circle(Vector2 center, float radius) {
        var points = new Vector2[96];
        for (int i = 0; i < points.Length; i++) {
            (float sin, float cos) = Angle.SinCos(MathF.Tau * i / points.Length);
            points[i] = center + (new Vector2(cos, sin) * radius);
        }
        return points;
    }

    /// <summary>The part of a convex outline in a circle.</summary>
    private static List<Vector2> Clip(List<Vector2> outline, Vector2 center, float radius) {
        Vector2[] by = Circle(center, radius);
        for (int edge = 0; edge < by.Length && outline.Count > 0; edge++) {
            Vector2 from = by[edge], along = by[(edge + 1) % by.Length] - from;
            var kept = new List<Vector2>();
            Vector2 previous = outline[^1];
            foreach (Vector2 point in outline) {
                float a = Side(previous), b = Side(point);
                if ((a >= 0) != (b >= 0))
                    kept.Add(Between.Lerp(previous, point, a / (a - b)));
                if (b >= 0)
                    kept.Add(point);
                previous = point;
            }
            outline = kept;

            float Side(Vector2 point) {
                return (along.X * (point.Y - from.Y)) - (along.Y * (point.X - from.X));
            }
        }
        return outline;
    }
}
