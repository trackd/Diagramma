using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;

namespace Diagramma.Mermaid.Diagrams.Railroad;

/// <summary>Railroad diagrams in pixels, laid out as Mermaid's renderer does: a rule for each track, from a dot to a dot.</summary>
internal sealed class RailroadLayout {
    /// <summary>A piece of track: how wide it is, and how far it reaches above and below where the track enters and leaves it.</summary>
    private abstract class Piece {
        internal float Width, Up, Down;

        /// <summary>Names its parts by their place in the rule, <c>rule:expr/0/1</c> (diagram-railroad parser/tree.ts).</summary>
        internal abstract void Name(PixelSceneBuilder scene, string path);

        internal abstract void Draw(RailroadLayout on, float x, float y);
    }

    private sealed class Station(PixelText text, RailroadElementKind kind, int part, float shift) : Piece {
        internal override void Name(PixelSceneBuilder scene, string path) => scene.Name(part, new(string.Empty, path));

        internal override void Draw(RailroadLayout on, float x, float y) {
            PixelChart chart = on._chart;
            DiagramTheme? theme = chart.Options.Theme;
            float left = x, top = y - Up, height = Up + Down;
            // Mermaid 13's railroad table (diagram-railroad theme/table.ts): a terminal in clusterBkg (#ffffde in the redux and neo families, a lighter mainBkg in their dark themes),
            // a nonterminal in mainBkg and primaryBorderColor, a special in tertiaryColor and tertiaryBorderColor; an authored
            // railroad variable wins over each.
            RailroadThemeColors authored = on._paint;
            (RgbaColor fill, RgbaColor stroke) = theme is not null && (theme.ReduxColorSlots || theme.Tokens.Family is not ThemeFamily.Classic) ? kind switch {
                RailroadElementKind.Terminal => (theme.IsDark == true ? ThemeVariables.Adjust(theme.NodeFill.Rgb, 0, 0, 16) : 0xffffde,
                    (theme.Tokens.Family == ThemeFamily.Neo, theme.IsDark == true) switch { (true, true) => theme.SecondaryBorder ?? 0x6c6d6d, (true, false) => 0xb3b3b3, (false, true) => 0x2f2f2f, _ => theme.SecondaryBorder ?? 0xadadad }),
                RailroadElementKind.NonTerminal => (theme.NodeFill, theme.PrimaryBorder ?? theme.NodeStroke),
                _ => (theme.Tertiary ?? theme.NoteFill, theme.TertiaryBorder ?? theme.NoteStroke),
            } : kind switch {
                // a terminal outlined in secondaryBorderColor (#eeeebc in classic), not the cluster border;
                RailroadElementKind.Terminal => (theme?.ClusterFill ?? chart.Color(0), theme?.SecondaryBorder ?? theme?.ClusterStroke ?? chart.Color(0)),
                RailroadElementKind.NonTerminal => (theme?.NodeFill ?? chart.Color(1), theme?.PrimaryBorder ?? theme?.NodeStroke ?? chart.Color(1)),
                _ => (theme?.Tertiary ?? theme?.NoteFill ?? chart.Color(4), theme?.TertiaryBorder ?? theme?.NoteStroke ?? chart.Color(4)),
            };
            (fill, stroke) = kind switch {
                RailroadElementKind.Terminal => (authored.TerminalFill ?? fill, authored.TerminalStroke ?? stroke),
                RailroadElementKind.NonTerminal => (authored.NonTerminalFill ?? fill, authored.NonTerminalStroke ?? stroke),
                _ => (authored.SpecialFill ?? fill, authored.SpecialStroke ?? stroke),
            };
            float radius = kind == RailroadElementKind.Terminal ? 10 : 0;
            chart.Fill(left, top, Width, height, fill.Rgb, theme is null ? (byte)70 : (byte)255, radius);
            if (kind == RailroadElementKind.Special) {
                Vector2 previous = new(left, top + height);
                foreach (Vector2 corner in (ReadOnlySpan<Vector2>)[new(left, top), new(left + Width, top), new(left + Width, top + height), new(left, top + height)]) {
                    chart.Scene.StrokePolyline([previous, corner], stroke, on.Stroke, true);
                    previous = corner;
                }
            }
            else {
                chart.Outline(left, top, Width, height, stroke.Rgb, on.Stroke, radius);
            }
            // A terminal's text in secondaryTextColor, a nonterminal's in primaryTextColor in the classic family; a special's text is
            // drawn in the nonterminal text colour, as Mermaid 13 draws it.
            int color = theme is null ? PixelScene.Foreground
                : kind == RailroadElementKind.Terminal ? authored.TerminalText ?? theme.SecondaryText ?? (theme.BaseInk ?? theme.NodeText).Rgb
                : authored.NonTerminalText ?? ((theme.ReduxColorSlots ? theme.BaseInk : theme.PrimaryText) ?? theme.NodeText).Rgb;
            on.Text(text, left + (Width / 2) + shift, y - ((text.Lines.Count - 1) * on._font.LineHeight / 2), color, LabelDecoration.None, GeometryAnchor.Middle);
            chart.Scene.Area(part, new(left, top), new(left + Width, top + height));
        }
    }

    private static void NameAll(List<Piece> pieces, PixelSceneBuilder scene, string path) {
        for (int i = 0; i < pieces.Count; i++)
            pieces[i].Name(scene, string.Create(CultureInfo.InvariantCulture, $"{path}/{i}"));
    }

    private sealed class Sequence(List<Piece> pieces) : Piece {
        internal override void Name(PixelSceneBuilder scene, string path) => NameAll(pieces, scene, path);

        internal override void Draw(RailroadLayout on, float x, float y) {
            for (int i = 0; i < pieces.Count; i++) {
                pieces[i].Draw(on, x, y);
                x += pieces[i].Width;
                if (i + 1 < pieces.Count)
                    on.Track(new(x, y), new(x += on._gap, y));
            }
        }
    }

    /// <summary>Pieces one below the other; <paramref name="tracks"/> is how far below the choice's own track each one's is.</summary>
    private sealed class Choice(List<Piece> pieces, float[] tracks) : Piece {
        internal override void Name(PixelSceneBuilder scene, string path) => NameAll(pieces, scene, path);

        /// <summary>
        /// Up to this many pieces each has its whole track, as in Mermaid 13. Those lie on one another, so painting n of them
        /// takes n times the drawing's height; of more, each track leaves the one before it: the same lines, painted once.
        /// </summary>
        private const int MostOwnTracks = 64;

        internal override void Draw(RailroadLayout on, float x, float y) {
            float bend = on._radius * 2, inner = Width - (bend * 2);
            for (int i = 0; i < pieces.Count; i++) {
                Piece piece = pieces[i];
                float at = y + tracks[i], left = x + bend + ((inner - piece.Width) / 2);
                piece.Draw(on, left, at);
                // The next one in, whose track goes most of this one's way.
                int within = tracks[i] < 0 ? i + 1 : i - 1;
                if (pieces.Count > MostOwnTracks && (uint)within < (uint)pieces.Count && tracks[within] * tracks[i] > 0 && MathF.Abs(tracks[i]) >= bend) {
                    on.Spur(x + on._radius, y, y + tracks[within], at, left);
                    on.Spur(x + Width - on._radius, y, y + tracks[within], at, left + piece.Width);
                    continue;
                }
                on.Track(new(x, y), new(x + bend, at), new(left, at));
                on.Track(new(left + piece.Width, at), new(x + Width - bend, at), new(x + Width, y));
            }
        }
    }

    /// <summary>A way around a piece, a way back, or both.</summary>
    private sealed class Loop(Piece piece, bool around, bool back, PixelText? times) : Piece {
        internal override void Name(PixelSceneBuilder scene, string path) => piece.Name(scene, path + "/0");

        internal override void Draw(RailroadLayout on, float x, float y) {
            float r = on._radius, left = x + (r * 2), right = left + piece.Width, end = x + Width;
            float shift = (Width - (r * 4) - piece.Width) / 2;
            piece.Draw(on, left + shift, y);
            on.Track(new(x, y), new(left + shift, y));
            on.Track(new(right + shift, y), new(end, y));
            if (around) {
                float over = y - Up;
                on.Track(new(x, y), new(left, over), new(end - (r * 2), over), new(end, y));
            }
            if (back) {
                // Out of the piece's end and back into its start.
                float under = y + piece.Down + on.Gap;
                const float k = 0.55228475f;
                on.Curve([new(end - (r * 2), y), new(end - (r * 2) + (k * r), y), new(end - r, y + (r * (1 - k))), new(end - r, y + r)],
                    new(end - r, under - r), [new(end - r, under - r + (k * r)), new(end - (r * 2) + (k * r), under), new(end - (r * 2), under)]);
                on.Track(new(end - (r * 2), under), new(left, under));
                on.Curve([new(left, under), new(left - (k * r), under), new(x + r, under - (r * (1 - k))), new(x + r, under - r)],
                    new(x + r, y + r), [new(x + r, y + r - (k * r)), new(left - (k * r), y), new(left, y)]);
                if (times is not null) {
                    on.Text(times, x + (Width / 2), under + 1 + (on._font.LineHeight / 2), on._lineColor, LabelDecoration.None, GeometryAnchor.Middle);
                }
            }
        }
    }

    private readonly MermaidDocument _document;
    private readonly PixelChart _chart;
    private readonly float _radius, _gap, _space, _pad;
    private readonly float? _strokeWidth, _markerRadius;
    // Mermaid 13 draws every line and box at railroad.strokeWidth, 2 px by default, the dashed special box too (diagram-railroad
    // generated/config-defaults.ts, render/render.ts writes it once on the root). A scene stroke unit is drawn 1.25 px wide at
    // the default line width, so a width in px is 0.8 of it in scene units.
    private float Stroke => (_strokeWidth ?? DefaultStrokeWidth) * SceneUnitsPerPixel;
    private const float SceneUnitsPerPixel = 0.8f;
    private const float DefaultStrokeWidth = 2;
    private readonly bool _configuredPadding, _configuredSpace;
    private readonly int _most, _lineColor, _markerColor, _ruleNameColor;
    /// <summary>The railroad colours the author set: the <c>railroad</c> config's keys over the <c>railroad*</c> theme variables.</summary>
    private readonly RailroadThemeColors _paint;
    /// <summary>ABNF's strings have no escapes.</summary>
    private readonly bool _raw;
    /// <summary>Whether every description is markdown.</summary>
    private readonly bool _markdown;
    private readonly LabelFont _font;
    private int _count, _rule;

    private RailroadLayout(MermaidDocument document, in LayoutSettings options, string? caption) {
        (_document, _chart, _most) = (document, new PixelChart(options, caption), options.MaxNodes);
        // Mermaid 13 has one railroad geometry in every theme but for the theme's font size (diagram-railroad layout/layout.ts:103).
        RailroadThemeColors authored = _paint = RailroadConfiguration.RailroadPaint(document, options);
        _lineColor = (authored.Line ?? options.Theme?.Line ?? PixelScene.Foreground).Rgb;
        // The dots take markerFill, else lineColor (not railroadLineColor), and a rule name titleColor.
        _markerColor = (authored.MarkerFill ?? options.Theme?.Line ?? PixelScene.Foreground).Rgb;
        _ruleNameColor = (authored.RuleName ?? options.Theme?.Title ?? PixelScene.Foreground).Rgb;
        _font = RailroadConfiguration.RailroadFont(document, options, (options.Theme?.Tokens ?? ThemeTokens.Indigo).Font(options.Font));
        (_radius, _gap, _space, _pad) = (10, 10, 8, 10);
        foreach (RailroadDiagram diagram in document.Descendants<RailroadDiagram>())
            _raw = diagram.Notation == RailroadNotation.Abnf;
        _markdown = MermaidLabelText.MarkdownAlwaysOn(document, "railroad", byDefault: false);
        RailroadConfiguration.RailroadMetrics geometry = RailroadConfiguration.RailroadGeometry(document);
        _radius = geometry.ArcRadius ?? _radius;
        _gap = geometry.HorizontalSeparation ?? _gap;
        _space = geometry.VerticalSeparation ?? _space;
        _pad = geometry.Padding ?? _pad;
        _strokeWidth = geometry.StrokeWidth;
        _markerRadius = geometry.MarkerRadius;
        _configuredPadding = geometry.Padding.HasValue;
        _configuredSpace = geometry.VerticalSeparation.HasValue;
    }

    internal static bool Arrange(MermaidDocument document, in LayoutSettings options, string? caption, out PixelSceneBuilder scene, out Vector2 size) {
        var layout = new RailroadLayout(document, options, caption);
        bool drawn = layout.Draw();
        (scene, size) = (layout._chart.Scene, layout._chart.Size);
        return drawn;
    }

    private bool Draw() {
        string? title = null;
        var rules = new List<(int Part, PixelText Name, Piece Track)>();
        Dictionary<string, int>? named = AstNames.On ? new(StringComparer.Ordinal) : null;
        for (int row = 1; row < _document.NodeCount; row++) {
            if (_document.Row(row).Kind == SyntaxKind.Title) {
                SourceSpan text = new Title(new SyntaxNode(_document, row)).TextSpan;
                // In quotes, which are not part of the span, it has a string's escapes.
                bool quoted = !_raw && text.Start > row && !text.IsEmpty && _document.SourceText[text.Start - 1] is '"' or '\'' && text.End < _document.SourceText.Length && _document.SourceText[text.End] == _document.SourceText[text.Start - 1];
                title = Decode(quoted ? Unescape(_document.Text(text)) : _document.Text(text));
                if (!ValidDiagramLabel(title))
                    return Fail(text, DiagnosticCode.InvalidLabelText);
            }
            else if (_document.Row(row).Kind == SyntaxKind.RailroadRule) {
                var rule = new RailroadRule(new SyntaxNode(_document, row));
                string name = rule.Name.ToString();
                _rule = _chart.Scene.Part(ScenePartKind.Group, name, name, sourceSpan: rule.Node.Span);
                int part = _rule;
                if (Alternatives(rule.Alternatives) is not { } track)
                    return false;
                if (named is not null) {
                    int count = ++CollectionsMarshal.GetValueRefOrAddDefault(named, name, out _);
                    track.Name(_chart.Scene, count == 1 ? $"rule:{name}/0" : string.Create(CultureInfo.InvariantCulture, $"rule:{name}@{count}/0"));
                }
                rules.Add((part, _chart.Wrap(name + " =", _font, float.PositiveInfinity, true), track));
            }
        }
        // Mermaid 13 draws no railroad title, written or front matter (D218, as v12): it stays the scene's heading only.
        if (rules.Count == 0)
            return _chart.Finish(_chart.Margin * 2, _chart.BeginUntitled(title, null) + _chart.Margin);
        float strokeRoom = _strokeWidth.GetValueOrDefault() / 2;
        // The canvas has `padding` over the first rule and under the last, and twice that at the right (diagram-railroad layout/layout.ts).
        const float margin = 0;
        float y = _chart.BeginUntitled(title, _pad), right = 0;
        float dot = _markerRadius ?? 5, half = _font.LineHeight / 2;
        foreach ((int part, PixelText name, Piece track) in rules) {
            float up = MathF.Max(MathF.Max(track.Up, dot), 20), at = y + up;
            float start = margin + name.Size.X + 20, x = start + 20, end = x + track.Width + 10;
            _chart.Scene.Area(part, new(margin, y), new(end + dot, at + MathF.Max(track.Down, half)));
            Text(name, margin, at - (_font.Size * 0.3f), _ruleNameColor, LabelDecoration.Bold, GeometryAnchor.Start);
            _chart.Scene.FillEllipse(new(start, at), new(dot), _markerColor);
            Track(new(start, at), new(x, at));
            track.Draw(this, x, at);
            Track(new(x + track.Width, at), new(end, at));
            _chart.Scene.FillEllipse(new(end, at), new(dot), _markerColor);
            right = MathF.Max(right, end + dot);
            float down = MathF.Max(track.Down, dot);
            y += MathF.Max(40, up + down + (_configuredPadding ? _pad * 2 : 20)) + _space;
        }
        _chart.Finish(right + MathF.Max(_pad * 2, strokeRoom), y + MathF.Max(_pad, strokeRoom));
        return true;
    }

    private bool Fail(SourceSpan span, DiagnosticCode code, in Cap cap = default) {
        _document.Error(span, code, cap);
        return false;
    }

    // ----- pieces

    private Piece? Alternatives(SyntaxChildren<RailroadAlternative> alternatives) {
        var pieces = new List<Piece>();
        foreach (RailroadAlternative alternative in alternatives) {
            var elements = new List<Piece>();
            foreach (RailroadElement element in alternative.Elements) {
                if (element.IsException)
                    elements.Add(Plain("-", RailroadElementKind.Terminal, string.Empty));
                if (Element(element) is not { } piece)
                    return null;
                elements.Add(piece);
            }
            if (elements.Count == 0)
                return null;
            Piece made = elements.Count == 1 ? elements[0] : new Sequence(elements);
            if (elements.Count > 1) {
                made.Width = ((elements.Count - 1) * _gap) + elements.Sum(static piece => piece.Width);
                (made.Up, made.Down) = (elements.Max(static piece => piece.Up), elements.Max(static piece => piece.Down));
            }
            pieces.Add(made);
        }
        if (pieces.Count < 2)
            return pieces.Count == 0 ? null : pieces[0];
        return Stacked(pieces);
    }

    /// <summary>
    /// A choice: its pieces a gap apart, its track at half their height. A piece nearer to that track than two arcs, but not on it,
    /// has no room for its bend, so it and all beyond it move out until there is (diagram-railroad layout/layout.ts pxGuard).
    /// </summary>
    private Choice Stacked(List<Piece> pieces) {
        const float onLine = 0.001f;
        float height = (pieces.Count - 1) * _space, widest = 0;
        foreach (Piece piece in pieces) {
            height += piece.Up + piece.Down;
            widest = MathF.Max(widest, piece.Width);
        }
        float centre = height / 2, top = 0, above = float.PositiveInfinity, below = float.PositiveInfinity;
        float[] tracks = new float[pieces.Count];
        for (int i = 0; i < tracks.Length; i++) {
            float track = tracks[i] = top + pieces[i].Up - centre;
            if (track < -onLine)
                above = MathF.Min(above, -track);
            else if (track > onLine)
                below = MathF.Min(below, track);
            else
                tracks[i] = 0;
            top += pieces[i].Up + pieces[i].Down + _space;
        }
        float raise = MathF.Max(0, (_radius * 2) - above), lower = MathF.Max(0, (_radius * 2) - below), foot = 0;
        for (int i = 0; i < tracks.Length; i++) {
            tracks[i] += tracks[i] < 0 ? -raise : tracks[i] > 0 ? lower : 0;
            foot = MathF.Max(foot, tracks[i] + pieces[i].Down);
        }
        return new Choice(pieces, tracks) { Width = widest + (_radius * 4), Up = centre + raise, Down = foot };
    }

    /// <summary>Between a piece and the way over or under it (diagram-railroad layout/layout.ts gap).</summary>
    private float Gap => MathF.Max(_radius * 2, _space);

    private Station Plain(string text, RailroadElementKind kind, string id, SourceSpan? sourceSpan = null) {
        PixelText block = new(text.AsMemory(), _font, float.PositiveInfinity, false, literal: true);
        float height = block.Size.Y + (_pad * 2);
        // The blanks at a string's ends take their room, as part of what it matches; a string of blanks alone has none in 13.0.0.
        ReadOnlySpan<char> inside = text.AsSpan().Trim(' ');
        int before = inside.IsEmpty ? 0 : text.Length - text.AsSpan().TrimStart(' ').Length, after = inside.IsEmpty ? 0 : text.Length - before - inside.Length;
        float blank = before + after == 0 ? 0 : _font.Measure(" ");
        return new Station(block, kind, _chart.Scene.Part(ScenePartKind.Node, id, text, _rule, sourceSpan: sourceSpan), (before - after) * blank / 2) {
            Width = block.Size.X + ((before + after) * blank) + (_pad * 2),
            Up = height / 2,
            Down = height / 2,
        };
    }

    private Piece? Element(RailroadElement element) {
        if (++_count > _most) {
            Fail(element.Node.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(_most, "elements", host: true));
            return null;
        }
        Piece? piece;
        if (element.Lookahead != RailroadLookahead.None) {
            string looked = Lookahead(_document, element, _raw, _markdown, _chart);
            piece = Plain(looked, RailroadElementKind.Special, string.Empty, element.Node.Span);
            return piece;
        }
        if (element.Kind == RailroadElementKind.Group) {
            piece = Alternatives(element.Alternatives);
        }
        else {
            // A line break or tab in a string is a blank, as in the SVG text of Mermaid 13; a description is a label, which breaks.
            string text = Text(element);
            if (element.Kind != RailroadElementKind.Special)
                text = text.Replace('\n', ' ');
            text = text.Replace('\r', ' ').Replace('\t', ' ');
            if (!ValidDiagramLabel(text, literal: true)) {
                Fail(element.TextSpan, DiagnosticCode.InvalidLabelText);
                return null;
            }
            piece = Plain(text.Length == 0 ? "ε" : element.Kind == RailroadElementKind.Special ? _chart.Join("? ", text, " ?") : text, element.Kind, element.Kind == RailroadElementKind.NonTerminal ? text : string.Empty, element.Node.Span);
        }
        (int minimum, int? maximum) = (element.Minimum, element.Maximum);
        if (piece is null || (minimum == 1 && maximum == 1))
            return piece;
        // Mermaid 13 draws EBNF's stacked loops one around the other.
        if (element.Loops is not 0 and var loops) {
            for (int at = 62 - (BitOperations.LeadingZeroCount(loops) / 2 * 2); at >= 0; at -= 2)
                piece = Around(piece, ((loops >> at) & 1) != 0, ((loops >> at) & 2) != 0);
            return piece;
        }
        bool around = minimum == 0, back = maximum != 1;
        // Mermaid's loop does not say how often; a grammar does.
        string times = maximum is null ? minimum < 2 ? string.Empty : $"{minimum}+" : !back ? string.Empty : minimum == maximum ? $"{minimum}×" : $"{minimum}–{maximum}×";
        PixelText? block = times.Length == 0 ? null : _chart.Wrap(times, _font, float.PositiveInfinity);
        return Around(piece, around, back, block);
    }

    private Loop Around(Piece piece, bool around, bool back, PixelText? times = null) => new(piece, around, back, times) {
        Width = MathF.Max(piece.Width, times?.Size.X ?? 0) + (_radius * 4),
        Up = piece.Up + (around ? Gap : 0),
        Down = piece.Down + (back ? Gap + (times?.Size.Y ?? 0) : 0),
    };

    private void Text(PixelText text, float x, float y, int color, LabelDecoration decoration, GeometryAnchor anchor) {
        if (text.IsStyled) {
            _chart.Block(text, x, y - (_font.LineHeight / 2), anchor, color, decoration, _font.LineHeight);
            return;
        }
        foreach ((string value, float width) in text.Lines) {
            _chart.Put(value, _font, x, y, width, color, decoration, anchor);
            y += _font.LineHeight;
        }
    }

    /// <summary>What is drawn for an element: a description as a label, anything else as written but for escapes and <c>#name;</c> codes.</summary>
    /// <summary>
    /// What a PEG predicate reads as, <c>? !"a" ?</c>: brackets around a single element say nothing, as in <c>!("a")</c>, and anything longer
    /// is <c>(...)</c>, as in Mermaid 13.
    /// </summary>
    internal static string Lookahead(MermaidDocument document, RailroadElement element, bool raw, bool markdown, PixelChart? chart = null) {
        string marks = string.Empty;
        while (true) {
            marks += element.Lookahead switch { RailroadLookahead.Positive => "&", RailroadLookahead.Negative => "!", _ => "" };
            if (element.Minimum != 1 || element.Maximum != 1)
                return $"? {marks}(...) ?";
            if (element.Kind != RailroadElementKind.Group) {
                string quote = element.Kind == RailroadElementKind.Terminal ? "\"" : string.Empty, text = Text(document, element, raw, markdown, chart);
                return chart is null ? $"? {marks}{quote}{text}{quote} ?" : chart.Join($"? {marks}{quote}", text, quote + " ?");
            }
            if (Only(element) is not { } inner)
                return $"? {marks}(...) ?";
            element = inner;
        }
    }

    /// <summary>The one element between a group's brackets, or null where there are more.</summary>
    private static RailroadElement? Only(RailroadElement group) {
        RailroadElement? only = null;
        foreach (RailroadAlternative alternative in group.Alternatives) {
            foreach (RailroadElement element in alternative.Elements) {
                if (only is not null)
                    return null;
                only = element;
            }
        }

        return only;
    }

    private string Text(RailroadElement element) => Text(_document, element, _raw, _markdown, _chart);

    /// <summary>An element's text as drawn: a special's read as a label, a token's as written with its <c>#name;</c> codes decoded.</summary>
    internal static string Text(MermaidDocument document, RailroadElement element, bool raw, bool markdown, PixelChart? chart = null) {
        string text = element.TextForm == TextForm.Plain || raw ? element.Text.ToString() : Unescape(element.Text);
        if (element.Kind == RailroadElementKind.Special)
            // A line break written in it is a blank, unlike one that the label asks for.
            return LineLabel.Read(document, text.ReplaceLineEndings(" "), element.TextSpan, markdown, chart, icons: false);
        int hash = text.IndexOf('#');
        if (hash < 0)
            return text;
        var decoded = new StringBuilder(text.Length);
        int at = 0;
        for (; hash >= 0; hash = text.IndexOf('#', hash + 1)) {
            int end = hash + 1;
            while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] == '_'))
                end++;
            if (end == hash + 1 || end == text.Length || text[end] != ';')
                continue;
            decoded.Append(text, at, hash - at).Append(Decode(text.AsSpan(hash, end + 1 - hash), fold: false));
            at = end + 1;
        }
        return decoded.Append(text, at, text.Length - at).ToString();
    }

    /// <summary>A string's text: <c>\n</c>, <c>\r</c> and <c>\t</c> are blanks, which is how Mermaid's drawing shows them, and any other <c>\c</c> is <c>c</c>.</summary>
    private static string Unescape(ReadOnlySpan<char> text) {
        int slash = text.IndexOf('\\');
        if (slash < 0)
            return text.ToString();
        var plain = new StringBuilder(text.Length);
        for (; slash >= 0 && slash + 1 < text.Length; slash = text.IndexOf('\\')) {
            plain.Append(text[..slash]).Append(text[slash + 1] is 'n' or 'r' or 't' ? ' ' : text[slash + 1]);
            text = text[(slash + 2)..];
        }
        return plain.Append(text).ToString();
    }

    // ----- tracks

    /// <summary>A track through points. Where it goes up or down, it bends as far as there is room to.</summary>
    private void Track(params ReadOnlySpan<Vector2> points) {
        var curve = new List<Vector2> { points[0] };
        for (int i = 1; i < points.Length; i++) {
            Vector2 a = curve[^1], b = points[i];
            float across = (b.X - a.X) / 2, along = b.Y - a.Y, r = MathF.Min(_radius, MathF.Min(across, MathF.Abs(along) / 2)), way = MathF.Sign(along);
            if (MathF.Abs(along) < 0.1f) {
                Straight(curve, b);
                continue;
            }
            float middle = a.X + across;
            Straight(curve, new(middle - r, a.Y));
            const float k = 0.55228475f;
            curve.AddRange((ReadOnlySpan<Vector2>)[new(middle - r + (k * r), a.Y), new(middle, a.Y + (r * way * (1 - k))), new(middle, a.Y + (r * way))]);
            Straight(curve, new(middle, b.Y - (r * way)));
            curve.AddRange((ReadOnlySpan<Vector2>)[new(middle, b.Y - (r * way * (1 - k))), new(middle + (r * (1 - k)), b.Y), new(middle + r, b.Y)]);
            Straight(curve, b);
        }
        _chart.Scene.StrokeBezier(CollectionsMarshal.AsSpan(curve), _lineColor, Stroke, false);
    }

    /// <summary>
    /// The part of a track that a choice's piece has to itself: from the upright line at <paramref name="x"/>, where the piece
    /// before it at <paramref name="before"/> turns off, to its own bend at <paramref name="at"/> and on to <paramref name="end"/>.
    /// </summary>
    private void Spur(float x, float y, float before, float at, float end) {
        float r = _radius, way = MathF.Sign(at - y), side = MathF.Sign(end - x);
        const float k = 0.55228475f;
        // A unit over the other's upright, so that no seam shows, but not into the bend at the choice's own track.
        float from = MathF.Max(((before - y) * way) - r - 1, r);
        Curve([new(x, y + (from * way))], new(x, at - (r * way)),
            [new(x, at - (r * way * (1 - k))), new(x + (r * (1 - k) * side), at), new(x + (r * side), at)], end);
    }

    private void Curve(ReadOnlySpan<Vector2> first, Vector2 to, ReadOnlySpan<Vector2> last, float? end = null) {
        var curve = new List<Vector2>();
        curve.AddRange(first);
        Straight(curve, to);
        curve.AddRange(last);
        if (end is { } on)
            Straight(curve, new(on, curve[^1].Y));
        _chart.Scene.StrokeBezier(CollectionsMarshal.AsSpan(curve), _lineColor, Stroke, false);
    }

    private static void Straight(List<Vector2> curve, Vector2 to) {
        Vector2 from = curve[^1];
        if (Vector2.DistanceSquared(from, to) > 0.01f)
            curve.AddRange((ReadOnlySpan<Vector2>)[Between.Lerp(from, to, 1 / 3f), Between.Lerp(from, to, 2 / 3f), to]);
    }
}
