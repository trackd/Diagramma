using System.Linq;
using System.Numerics;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Ishikawa;

/// <summary>
/// Fishbone diagrams in pixels, laid out as Mermaid's renderer does: the first causes are nearest the effect, above and below the
/// spine by turns. What causes a cause is a level bone on its slanted one, what causes that a slanted bone on the level one, and
/// so on. Each has a row of its own, which here is as high as the highest text, so no two texts meet.
/// </summary>
internal sealed class IshikawaLayout {
    private sealed class Cause(int part, PixelText text) {
        internal readonly int Part = part;
        internal readonly PixelText Text = text;
        internal readonly List<Cause> Causes = [];
        // Its bone, from what it is on to its text.
        internal Vector2 From, To;
        internal int Row;
        internal int Below {
            get {
                RuntimeHelpers.EnsureSufficientExecutionStack();
                int below = Causes.Count;
                foreach (Cause cause in Causes)
                    below += cause.Below;
                return below;
            }
        }
    }

    private static readonly Vector2 s_slant = new(-Angle.Cos(82 * MathF.PI / 180), Angle.Sin(82 * MathF.PI / 180));
    private readonly PixelChart _chart;
    private readonly List<(Vector2 From, Vector2 To, float Width, int Part)> _bones = [];
    private readonly List<(PixelText Text, Vector2 Corner, bool Boxed, int Part)> _texts = [];
    private float _left;
    private readonly bool _sourcePadding;

    private IshikawaLayout(PixelChart chart, bool sourcePadding) {
        _chart = chart;
        _sourcePadding = sourcePadding;
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        LayoutSettings layout = options.Theme is { } theme ? options with { Font = theme.Tokens.Font(options.Font) } : options;
        float? padding = IshikawaConfiguration.IshikawaPadding(document);
        if (padding.HasValue)
            layout = layout with { Margin = padding.Value };
        var chart = new PixelChart(layout, caption);
        (scene, size) = (chart.Scene, default);
        var causes = new Dictionary<int, (Cause Cause, int Depth)>();
        Cause? effect = null;
        bool markdown = MermaidLabelText.MarkdownAlwaysOn(document, "ishikawa", byDefault: false);
        for (int row = 1; row < document.NodeCount; row++) {
            if (document.Row(row).Kind != SyntaxKind.IshikawaNode)
                continue;
            // The causes count against the node limit, the effect does not (Mermaid 13 limits.spec.ts).
            if (causes.Count > options.MaxNodes)
                return document.Fail(document.Row(row).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(options.MaxNodes, "causes", host: true));
            string text = LineLabel.Read(document, WithoutDirectives(new IshikawaNode(new SyntaxNode(document, row)).Text), document.Row(row).Span, markdown, chart);
            if (!ValidDiagramLabel(text))
                return document.Fail(document.Row(row).Span, DiagnosticCode.InvalidLabelText);
            (Cause? owner, int depth) = causes.TryGetValue(document.Row(row).Parent, out (Cause Cause, int Depth) above) ? (above.Cause, above.Depth + 1) : (null, 0);
            if (depth > options.MaxDepth)
                return document.Fail(document.Row(row).Span, DiagnosticCode.NestingTooDeep, Cap.Depth(options.MaxDepth, "Causes", host: true));
            LabelFont font = depth == 0 ? chart.Font with { Size = 14 } : chart.Font;
            float wrap = depth == 0 ? 110f * font.Size / 16 : depth == 1 ? float.PositiveInfinity : 144f * font.Size / 16;
            PixelText label = chart.Wrap(text, font, wrap, depth == 0);
            // Mermaid 13 names a cause by its place among its siblings and theirs (diagram-ishikawa parser/ast.ts).
            AstName? place = !AstNames.On ? null : owner is null ? new("effect")
                : chart.Scene.SceneParts[owner.Part].Ast is { Number: > 0 } outer ? new("cause:", outer.Name + outer.Number.ToString(CultureInfo.InvariantCulture) + ".", Number: owner.Causes.Count + 1)
                : new("cause:", Number: owner.Causes.Count + 1);
            var cause = new Cause(chart.Scene.Part(ScenePartKind.Node, string.Empty, text, owner?.Part ?? -1, sourceSpan: document.Row(row).Span, ast: place), label);
            causes[row] = (cause, depth);
            owner?.Causes.Add(cause);
            effect ??= cause;
        }
        if (effect is null) {
            // Mermaid draws an empty canvas.
            chart.Empty();
            size = chart.Size;
            return true;
        }
        new IshikawaLayout(chart, padding.HasValue).Draw(effect);
        size = chart.Size;
        return true;
    }

    /// <summary>A line's text without the <c>%%{…}%%</c> inside it, which Mermaid removes before it reads the line.</summary>
    internal static ReadOnlySpan<char> WithoutDirectives(ReadOnlySpan<char> text) {
        char[]? kept = null;
        int length = 0;
        while (true) {
            // What a cut joins may be the start of a directive too.
            ReadOnlySpan<char> before = kept.AsSpan(0, length);
            int joined = before.EndsWith("%%") && text.StartsWith("{") ? 2 : before.EndsWith("%") && text.StartsWith("%{") ? 1 : 0;
            int open = joined > 0 ? 0 : text.IndexOf("%%{");
            int close = open < 0 ? -1 : text[open..].IndexOf("}%%");
            if (close < 0)
                break;
            kept ??= new char[text.Length];
            text[..open].CopyTo(kept.AsSpan(length));
            length += open - joined;
            text = text[(open + close + 3)..];
        }
        if (kept is null)
            return text;
        text.CopyTo(kept.AsSpan(length));
        return kept.AsSpan(0, length + text.Length);
    }

    private void Draw(Cause effect) {
        // Bones of a side are as long as the longest, those with nothing on them short.
        Vector2 half = new(MathF.Max(60, effect.Text.Size.X + 6), MathF.Max(40, (effect.Text.Size.Y * 2) + 40) / 2);
        float up = Length(0), down = Length(1), x = effect.Causes.Count == 0 ? 0 : -20;
        for (int i = 0; i < effect.Causes.Count; i += 2) {
            // A label that is wider than its bone leans must not reach what is to its right.
            float overlap = 0;
            for (int side = 0; side < 2 && i + side < effect.Causes.Count; side++) {
                Cause cause = effect.Causes[i + side];
                float length = Reach(cause, side == 0 ? up : down), direction = side == 0 ? -1 : 1;
                float y = (s_slant.Y * length * direction) + (direction * 11);
                if (y - (cause.Text.Size.Y / 2) - 2 < half.Y && y + (cause.Text.Size.Y / 2) + 2 > -half.Y)
                    overlap = MathF.Max(overlap, x + (s_slant.X * length) + (cause.Text.Size.X / 2) + 20);
            }
            x -= overlap;
            _left = x;
            for (int side = 0; side < 2 && i + side < effect.Causes.Count; side++)
                Branch(effect.Causes[i + side], x, side == 0 ? -1 : 1, Reach(effect.Causes[i + side], side == 0 ? up : down));
            x = _left;
        }

        Vector2 low = new(MathF.Min(x, 0), -half.Y), high = new(half.X * 1.2f, half.Y);
        foreach ((Vector2 from, Vector2 to, _, _) in _bones)
            (low, high) = (Vector2.Min(low, Vector2.Min(from, to)), Vector2.Max(high, Vector2.Max(from, to)));
        foreach ((PixelText text, Vector2 corner, bool boxed, _) in _texts) {
            Vector2 room = boxed ? new Vector2(20, 2) : Vector2.Zero;
            (low, high) = (Vector2.Min(low, corner - room), Vector2.Max(high, corner + text.Size + room));
        }
        // Keep stroke ink inside even when the authored outer padding is zero.
        if (_sourcePadding) {
            low -= Vector2.One;
            high += Vector2.One;
        }
        PixelSceneBuilder scene = _chart.Scene;
        // Mermaid 13 draws no front-matter title: the effect overrides it (v12's setDiagramTitle). It stays the heading.
        float top = _chart.BeginUntitled(null, null);
        float margin = _chart.Margin + (_sourcePadding ? 0 : 13);
        Vector2 shift = new Vector2(margin, top + margin - _chart.Margin) - low;
        // Mermaid 13's one layout in every theme; without a theme, the default theme's colours.
        DiagramTheme theme = _chart.Options.Theme ?? DiagramTheme.Mermaid12;
        // The spine ends at the leftmost label, not at its box (layout.ts `spineX`).
        if (effect.Causes.Count > 0)
            scene.StrokeLine(new Vector2(MathF.Min(x, 0), 0) + shift, shift, PixelScene.Foreground, 2 * PixelScene.LinePixel);
        foreach ((Vector2 from, Vector2 to, float width, int part) in _bones) {
            Vector2 a = from + shift, b = to + shift, way = Vector2.Normalize(b - a), side = new(-way.Y, way.X);
            scene.StrokeLine(a, b, PixelScene.Foreground, width * PixelScene.LinePixel);
            // It leads to what it is on.
            float arrow = 6 * width, arrowHalf = arrow / 2;
            scene.FillPolygon([a, a + (way * arrow) + (side * arrowHalf), a + (way * arrow) - (side * arrowHalf)], PixelScene.Foreground);
            scene.Line(part, a, b);
        }
        // The head bulges to about half as far as its curve is drawn.
        var head = new List<Vector2>();
        for (int i = 0; i <= 32; i++) {
            float t = i / 32f, u = 1 - t;
            head.Add(shift + new Vector2(2 * u * t * half.X * 2.4f, (u * u * -half.Y) + (t * t * half.Y)));
        }
        Vector2[] outline = [.. head];
        scene.FillPolygon(outline, theme.NodeFill);
        // Outlined in the line colour, as the spine (13.0.0 styles: `stroke: var(--_l)`).
        scene.StrokePolygon(outline, PixelScene.Foreground, 2 * PixelScene.LinePixel);
        scene.Area(effect.Part, outline);
        effect.Text.Draw(scene, shift + new Vector2((half.X / 2) + 3, 0), theme.Text.Rgb, LabelDecoration.Bold);
        foreach ((PixelText text, Vector2 at, bool boxed, int part) in _texts) {
            Vector2 corner = at + shift, room = boxed ? new Vector2(20, 2) : Vector2.Zero;
            if (boxed) {
                _chart.Fill(corner.X - room.X, corner.Y - room.Y, text.Size.X + (room.X * 2), text.Size.Y + (room.Y * 2), theme.NodeFill.Rgb);
                scene.StrokeRectangle(corner - room, corner + text.Size + room, 0, PixelScene.Foreground, 2 * PixelScene.LinePixel);
            }
            scene.Area(part, corner - room, corner + text.Size + room);
            // A sub-cause's lines end together, at its bone (render/render.ts `endAligned`).
            text.Draw(scene, corner + (text.Size / 2), theme.Text.Rgb, LabelDecoration.None, rightAligned: !boxed);
        }
        Vector2 extent = high - low;
        _chart.Finish(extent.X + (margin * 2), top + extent.Y + (margin * 2) - _chart.Margin);

        float Length(int side) {
            int upper = 0, lower = 0, max = 0;
            for (int i = 0; i < effect.Causes.Count; i++) {
                int count = effect.Causes[i].Below;
                if (i % 2 == 0)
                    upper += count;
                else
                    lower += count;
                if (i % 2 == side)
                    max = Math.Max(max, count);
            }
            int total = upper + lower;
            float share = total == 0 ? 250 : MathF.Max(75, 500f * (side == 0 ? upper : lower) / total);
            return MathF.Max(share, max * 2 * _chart.Font.Size);
        }

        static float Reach(Cause cause, float length) {
            return MathF.Max(cause.Causes.Count > 0 ? length : length * 0.2f, ((cause.Text.Size.Y / 2) + 2 - 11) / s_slant.Y);
        }
    }

    private void Branch(Cause cause, float x, int way, float length) {
        var lean = new Vector2(s_slant.X, s_slant.Y * way);
        (cause.From, cause.To) = (new(x, 0), new Vector2(x, 0) + (lean * length));
        _bones.Add((cause.From, cause.To, 2, cause.Part));
        Put(cause, new(cause.To.X - (cause.Text.Size.X / 2), cause.To.Y + (way * 11) - (cause.Text.Size.Y / 2)), true);
        // Rows from the spine outward. A level bone is nearer to it than what is on it, a slanted one farther, so that what is
        // on it lies along it.
        int rows = 0;
        Number(cause, true);
        float step = cause.To.Y / (rows + 1);
        Bones(cause, true);

        void Number(Cause of, bool level) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            foreach (Cause inner in Ordered(of)) {
                if (level)
                    inner.Row = ++rows;
                Number(inner, !level);
                if (!level)
                    inner.Row = ++rows;
            }
        }

        void Bones(Cause of, bool level) {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            int index = 0;
            foreach (Cause inner in Ordered(of)) {
                float y = inner.Row * step;
                Vector2 bone = of.To - of.From;
                if (level) {
                    inner.From = new(of.From.X + (bone.X * (bone.Y == 0 ? 0.5f : (y - of.From.Y) / bone.Y)), y);
                    inner.To = inner.From - new Vector2(inner.Causes.Count > 0 ? 60 + (inner.Causes.Count * 5) : 30, 0);
                    Put(inner, new(inner.To.X - inner.Text.Size.X, y - (inner.Text.Size.Y / 2)), false);
                }
                else {
                    inner.From = new(of.From.X + (bone.X * (of.Causes.Count - index) / (of.Causes.Count + 1)), of.From.Y);
                    inner.To = new(inner.From.X + (lean.X * (y - inner.From.Y) / lean.Y), y);
                    // Over the end of a bone that goes up, its last text line's baseline on it, and under one that goes down (layout.ts
                    // `placeLabel`): of more lines, half of what they add is above.
                    float extra = MathF.Max(0, inner.Text.Size.Y - _chart.Font.LineHeight) / 2;
                    Put(inner, new(inner.To.X - inner.Text.Size.X, y - extra - (way < 0 ? _chart.Font.Ascent : 0)), false);
                }
                _bones.Add((inner.From, inner.To, 1, inner.Part));
                index++;
                Bones(inner, !level);
            }
        }

        // From the top down on both sides.
        IEnumerable<Cause> Ordered(Cause of) {
            return way < 0 ? Enumerable.Reverse(of.Causes) : of.Causes;
        }
    }

    private void Put(Cause cause, Vector2 corner, bool boxed) {
        _texts.Add((cause.Text, corner, boxed, cause.Part));
        _left = MathF.Min(_left, corner.X);
    }
}
