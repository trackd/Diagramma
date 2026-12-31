namespace Diagramma.Mermaid.Diagrams.Railroad;

/// <summary>
/// The railroad diagram as text, as Mermaid 13 draws it (diagram-railroad's ascii.ts, ascii/draw.ts and layout/cells.ts): the
/// pixel layout run again on cell lengths (padding 1, separations 1 and 2, arc radius 1), each point a cell's centre. Track is
/// drawn as arms, so where tracks meet they join (<c>┬ ┴ ├ ┤</c>) and a lone turn is rounded; terminals have rounded corners
/// (<c>/ \</c> in ASCII), nonterminals square ones and specials a dotted frame; <c>●</c> markers. The title is not drawn, as in
/// the pixels, and a repeat shows no count.
/// </summary>
internal static class RailroadTrack {
    // Mermaid's compact cell lengths and metrics (layout/metrics.ts).
    private const double Padding = 1, VerticalSeparation = 1, HorizontalSeparation = 2, Radius = 1;
    private const double NameGap = 1, DefinitionGap = 2, EndGap = 2, TextRoom = 1, MainClearance = 2, RuleRoom = 1;
    private const double OnLine = 1e-6;

    private enum Kind : byte { Terminal, NonTerminal, Special, Other }

    private readonly record struct Segment(bool Arc, bool Sweep, double X, double Y);

    private sealed class TrackPath(double x, double y) {
        internal readonly double X = x, Y = y;
        internal readonly List<Segment> Segments = [];

        internal TrackPath Line(double x, double y) {
            Segments.Add(new Segment(false, false, x, y));
            return this;
        }

        internal TrackPath Arc(bool sweep, double x, double y) {
            Segments.Add(new Segment(true, sweep, x, y));
            return this;
        }
    }

    /// <summary>A laid-out expression: <see cref="Width"/> wide, its track <see cref="Up"/> from its top.</summary>
    private sealed class Laid {
        internal Kind Kind = Kind.Other;
        internal double Width, Up, Down;
        internal string? Text;
        internal readonly List<(Laid Child, double X, double Y)> Children = [];
        internal readonly List<TrackPath> Paths = [];
    }

    private sealed class Rule(string label, double nameWidth, Laid definition) {
        internal readonly string Label = label;
        internal readonly Laid Definition = definition;
        internal double Y;
        internal readonly double MarkerX = nameWidth + NameGap;
        internal double DefinitionX => MarkerX + DefinitionGap;
        internal double Baseline => Math.Max(0, Definition.Up);
        internal double EndX => DefinitionX + Definition.Width + EndGap;
        internal double Height => Baseline + Definition.Down + RuleRoom;
    }

    internal static bool Arrange(MermaidDocument document, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        bool raw = false;
        foreach (RailroadDiagram diagram in document.Descendants<RailroadDiagram>())
            raw = diagram.Notation == RailroadNotation.Abnf;
        bool markdown = MermaidLabelText.MarkdownAlwaysOn(document, "railroad", byDefault: false);
        var rules = new List<Rule>();
        int count = 0;
        foreach (RailroadRule rule in document.Descendants<RailroadRule>()) {
            // A rule with nothing to draw is not drawn in pixels either.
            if (Choice(rule.Alternatives) is not { } definition)
                return false;
            string label = string.Concat(rule.Name, " =");
            rules.Add(new Rule(label, TerminalCells.Measure(label), definition));
        }
        Warnings(document);

        double y = Padding;
        foreach (Rule rule in rules) {
            rule.Y = y;
            y += rule.Height + VerticalSeparation;
        }
        // The size is known only once the tracks are painted, and nested choices double it every few levels: painting stops at the first
        // line that takes it past the limit.
        if (Draw(rules, ascii: true)?.Write() is not { } ascii || Draw(rules, ascii: false) is not { } sketch)
            return document.Fail(default, DiagnosticCode.DrawingTooLarge);
        return sketch.Arrange(document, ascii, out scene);

        Laid? Choice(SyntaxChildren<RailroadAlternative> alternatives) {
            WorkWatch.Check();
            var items = new List<Laid>();
            foreach (RailroadAlternative alternative in alternatives) {
                var elements = new List<Laid>();
                foreach (RailroadElement element in alternative.Elements) {
                    // Mermaid reads `A - B` as the row A, a `-` terminal, B.
                    if (element.IsException)
                        elements.Add(Leaf(Kind.Terminal, "-"));
                    if (Element(element) is not { } laid)
                        return null;
                    elements.Add(laid);
                }
                if (elements.Count == 0)
                    return null;
                items.Add(elements.Count == 1 ? elements[0] : Sequence(elements));
            }
            return items.Count switch {
                0 => null,
                1 => items[0],
                _ => Branches(items),
            };
        }

        Laid? Element(RailroadElement element) {
            if (++count > MermaidLimits.MaxNodes) {
                document.Error(element.Node.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(MermaidLimits.MaxNodes, "elements", host: false));
                return null;
            }
            if (element.Lookahead != RailroadLookahead.None)
                return Leaf(Kind.Special, RailroadLayout.Lookahead(document, element, raw, markdown));
            Laid? inner;
            if (element.Kind == RailroadElementKind.Group) {
                inner = Choice(element.Alternatives);
            }
            else {
                string text = RailroadLayout.Text(document, element, raw, markdown);
                inner = element.Kind switch {
                    RailroadElementKind.Special => Leaf(Kind.Special, "? " + text + " ?"),
                    RailroadElementKind.NonTerminal => Leaf(Kind.NonTerminal, text),
                    _ => Leaf(Kind.Terminal, text),
                };
            }
            if (inner is null)
                return null;
            (int minimum, int? maximum) = (element.Minimum, element.Maximum);
            if (minimum == 1 && maximum == 1)
                return inner;
            return minimum == 0 && maximum == 1 ? Optional(inner) : Repetition(inner, skippable: minimum == 0);
        }
    }

    private static void Warnings(MermaidDocument document) {
        // Mermaid names each px length set to other than its default (padding 10, separations 8 and 10, arc radius 10, marker 5, stroke 2).
        RailroadConfiguration.RailroadMetrics geometry = RailroadConfiguration.RailroadGeometry(document);
        var named = new List<string>();
        if (geometry.Padding is { } padding && padding != 10)
            named.Add("railroad.padding");
        if (geometry.VerticalSeparation is { } vertical && vertical != 8)
            named.Add("railroad.verticalSeparation");
        if (geometry.HorizontalSeparation is { } horizontal && horizontal != 10)
            named.Add("railroad.horizontalSeparation");
        if (geometry.ArcRadius is { } radius && radius != 10)
            named.Add("railroad.arcRadius");
        if (geometry.MarkerRadius is { } marker && marker != 5)
            named.Add("railroad.markerRadius");
        if (geometry.StrokeWidth is { } stroke && stroke != 2)
            named.Add("railroad.strokeWidth");
        if (named.Count > 0) {
            string message = string.Concat("Text output has no px lengths (text has its own); ", string.Join(", ", named), " dropped.");
            document.Report(DiagnosticSeverity.Warning, default, DiagnosticCode.AsciiDropped, message, default);
        }
        TextDrops.Accessibility(document);
    }

    // ---- layout: Mermaid's Placer (layout/layout.ts) on the cell lengths ----------------------------------------------------------

    /// <summary>A terminal, nonterminal or special: its text a cell wider, padded on every side.</summary>
    private static Laid Leaf(Kind kind, string text) {
        WorkWatch.Check();
        string drawn = CellText(text);
        double width = TerminalCells.Measure(drawn) + TextRoom + (2 * Padding);
        return new Laid { Kind = kind, Text = drawn, Width = width, Up = Padding, Down = Padding };
    }

    /// <summary>Mermaid's <c>cellText</c>: a control character or line or paragraph separator is a space.</summary>
    private static string CellText(string text) {
        if (!text.AsSpan().ContainsAny(s_controls))
            return text;
        char[] chars = text.ToCharArray();
        chars.AsSpan().ReplaceAny(s_controls, ' ');
        return new string(chars);
    }

    private static readonly SearchValues<char> s_controls = SearchValues.Create(
        "\u0000\u0001\u0002\u0003\u0004\u0005\u0006\u0007\u0008\u0009\u000a\u000b\u000c\u000d\u000e\u000f" +
        "\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f" +
        "\u007f\u0080\u0081\u0082\u0083\u0084\u0085\u0086\u0087\u0088\u0089\u008a\u008b\u008c\u008d\u008e\u008f" +
        "\u0090\u0091\u0092\u0093\u0094\u0095\u0096\u0097\u0098\u0099\u009a\u009b\u009c\u009d\u009e\u009f\u2028\u2029");

    /// <summary>Elements in a row on one track.</summary>
    private static Laid Sequence(List<Laid> items) {
        var laid = new Laid { Width = (items.Count - 1) * HorizontalSeparation };
        foreach (Laid item in items) {
            laid.Width += item.Width;
            laid.Up = Math.Max(laid.Up, item.Up);
            laid.Down = Math.Max(laid.Down, item.Down);
        }
        double x = 0;
        for (int i = 0; i < items.Count; i++) {
            Laid item = items[i];
            laid.Children.Add((item, x, laid.Up - item.Up));
            if (i < items.Count - 1)
                laid.Paths.Add(new TrackPath(x + item.Width, laid.Up).Line(x + item.Width + HorizontalSeparation, laid.Up));
            x += item.Width + HorizontalSeparation;
        }
        return laid;
    }

    /// <summary>Branches stacked one row apart, centred; the main line on a whole row clear of the branches off it (<c>cellGuard</c>).</summary>
    private static Laid Branches(List<Laid> items) {
        double widest = 0, total = (items.Count - 1) * VerticalSeparation;
        foreach (Laid item in items) {
            widest = Math.Max(widest, item.Width);
            total += item.Up + item.Down;
        }
        double width = widest + (4 * Radius), centre = total / 2;
        double[] tops = new double[items.Count];
        int[] side = new int[items.Count];
        double y = 0;
        for (int i = 0; i < items.Count; i++) {
            tops[i] = y;
            y += items[i].Up + items[i].Down + VerticalSeparation;
            double d = tops[i] + items[i].Up - centre;
            side[i] = Math.Abs(d) <= OnLine ? 0 : Math.Sign(d);
        }
        centre = Guard(items, tops, side, centre);
        double bottom = 0;
        for (int i = 0; i < items.Count; i++)
            bottom = Math.Max(bottom, tops[i] + items[i].Up + items[i].Down);

        var laid = new Laid { Width = width, Up = centre, Down = bottom - centre };
        for (int i = 0; i < items.Count; i++) {
            Laid item = items[i];
            double top = tops[i], track = top + item.Up, x = (2 * Radius) + ((widest - item.Width) / 2), exit = x + item.Width;
            laid.Children.Add((item, x, top));
            if (side[i] == 0) {
                laid.Paths.Add(new TrackPath(0, centre).Line(x, track));
                laid.Paths.Add(new TrackPath(exit, track).Line(width, centre));
                continue;
            }
            bool below = side[i] > 0;
            double toward = below ? Radius : -Radius;
            laid.Paths.Add(new TrackPath(0, centre).Arc(below, Radius, centre + toward).Line(Radius, track - toward)
                .Arc(!below, 2 * Radius, track).Line(x, track));
            laid.Paths.Add(new TrackPath(exit, track).Line(width - (2 * Radius), track).Arc(!below, width - Radius, track - toward)
                .Line(width - Radius, centre + toward).Arc(below, width, centre));
        }
        return laid;
    }

    /// <summary>
    /// Mermaid's <c>cellGuard</c>: the main line on a whole row, two rows clear of every branch above it; the branches on or below it
    /// move down as far as that needs, then those below as far as they need to be two rows below it.
    /// </summary>
    private static double Guard(List<Laid> items, double[] tops, int[] side, double centre) {
        double main = Array.IndexOf(side, 0) >= 0 ? Math.Floor(centre + 0.5) : Math.Ceiling(centre);
        double above = double.NegativeInfinity;
        for (int i = 0; i < items.Count; i++) {
            if (side[i] < 0)
                above = Math.Max(above, tops[i] + items[i].Up + items[i].Down);
        }
        double raise = Math.Max(0, above + MainClearance - main);
        main += raise;
        double below = double.PositiveInfinity;
        for (int i = 0; i < items.Count; i++) {
            if (side[i] == 0)
                tops[i] = main - items[i].Up;
            else if (side[i] > 0)
                below = Math.Min(below, tops[i] += raise);
        }
        double lower = Math.Max(0, main + MainClearance - below);
        for (int i = 0; i < items.Count; i++) {
            if (side[i] > 0)
                tops[i] += lower;
        }
        return main;
    }

    /// <summary>The gap between an element and a bypass above or a loop below it.</summary>
    private const double Gap = 2 * Radius > VerticalSeparation ? 2 * Radius : VerticalSeparation;

    private static TrackPath Bypass(double width, double track) =>
        new TrackPath(0, track).Arc(false, Radius, track - Radius).Line(Radius, Radius).Arc(true, 2 * Radius, 0)
            .Line(width - (2 * Radius), 0).Arc(true, width - Radius, Radius).Line(width - Radius, track - Radius).Arc(false, width, track);

    private static void Stubs(Laid laid, Laid inner, double track) {
        laid.Paths.Add(new TrackPath(0, track).Line(2 * Radius, track));
        laid.Paths.Add(new TrackPath((2 * Radius) + inner.Width, track).Line(laid.Width, track));
    }

    /// <summary>The element on the track with a bypass above.</summary>
    private static Laid Optional(Laid inner) {
        double track = Gap + inner.Up;
        var laid = new Laid { Width = inner.Width + (4 * Radius), Up = track, Down = inner.Down };
        laid.Children.Add((inner, 2 * Radius, Gap));
        Stubs(laid, inner, track);
        laid.Paths.Add(Bypass(laid.Width, track));
        return laid;
    }

    /// <summary>The element on the track with a loop back below it, and a bypass above when it may be skipped.</summary>
    private static Laid Repetition(Laid inner, bool skippable) {
        double top = skippable ? Gap : 0, track = top + inner.Up, enter = 2 * Radius, exit = enter + inner.Width;
        double loop = top + inner.Up + inner.Down + Gap - Radius;
        var laid = new Laid { Width = inner.Width + (4 * Radius), Up = track, Down = loop + Radius - track };
        laid.Children.Add((inner, enter, top));
        Stubs(laid, inner, track);
        laid.Paths.Add(new TrackPath(exit, track).Arc(true, exit + Radius, track + Radius).Line(exit + Radius, loop).Arc(true, exit, loop + Radius)
            .Line(enter, loop + Radius).Arc(true, Radius, loop).Line(Radius, track + Radius).Arc(true, enter, track));
        if (skippable)
            laid.Paths.Add(Bypass(laid.Width, track));
        return laid;
    }

    // ---- drawing: Mermaid's drawRailroad (ascii/draw.ts) ---------------------------------------------------------------------------

    private sealed class Painter(CellSketch sketch, double dy) {
        private readonly Dictionary<(int X, int Y), int> _arms = [];
        private readonly List<(int X, int Y)> _order = [];
        private readonly HashSet<(int X, int Y)> _turns = [];
        private int _right, _bottom;

        /// <summary>The tracks painted so far already take more cells than a drawing may have.</summary>
        internal bool TooLarge { get; private set; }

        // Past the int range by far, a place is past the limit too.
        internal (int X, int Y) Cell(double x, double y) => (Whole(x), Whole(y - dy));

        private static int Whole(double at) => (int)Math.Clamp(Math.Floor(at), -Farthest, Farthest);

        private const double Farthest = 1 << 29;

        private void Add(int x, int y, int direction) {
            if (_arms.TryGetValue((x, y), out int arms)) {
                _arms[(x, y)] = arms | CellSketch.Arm(direction);
            }
            else {
                _arms[(x, y)] = CellSketch.Arm(direction);
                _order.Add((x, y));
            }
        }

        private void Line(int ax, int ay, int bx, int by) {
            if (ax == bx && ay == by)
                return;
            (_right, _bottom) = (Math.Max(_right, Math.Max(ax, bx)), Math.Max(_bottom, Math.Max(ay, by)));
            // Without the last cells, whose lone arm may draw nothing.
            TooLarge |= (long)_right * _bottom > CellSketch.MaxCells;
            if (TooLarge)
                return;
            int direction = bx > ax ? CellSketch.Right : bx < ax ? CellSketch.Left : by > ay ? CellSketch.Down : CellSketch.Up;
            int back = (direction + 2) % 4;
            int steps = Math.Abs(bx - ax) + Math.Abs(by - ay), dx = Math.Sign(bx - ax), dy = Math.Sign(by - ay);
            for (int i = 0; i <= steps; i++) {
                int x = ax + (i * dx), y = ay + (i * dy);
                if (i < steps)
                    Add(x, y, direction);
                if (i > 0)
                    Add(x, y, back);
            }
        }

        /// <summary>A quarter circle from (px, py) to (qx, qy): a line to the corner it bends around, a line on, and a turn there.</summary>
        private void Arc(double px, double py, double qx, double qy, bool sweep) {
            // Of (px, qy) and (qx, py), the corner is the one p turns around to q in the sweep's direction (y down: clockwise is a
            // positive cross product).
            double cross = -(py - qy) * (qx - px);
            (double cx, double cy) = (cross > 0) == sweep ? (qx, py) : (px, qy);
            (int ax, int ay) = Cell(px, py);
            (int bx, int by) = Cell(qx, qy);
            (int tx, int ty) = Cell(cx, cy);
            Line(ax, ay, tx, ty);
            Line(tx, ty, bx, by);
            _turns.Add((tx, ty));
        }

        internal void Path(TrackPath path, double ox, double oy) {
            WorkWatch.Check();
            double fx = path.X + ox, fy = path.Y + oy;
            foreach (Segment segment in path.Segments) {
                double tx = segment.X + ox, ty = segment.Y + oy;
                if (segment.Arc) {
                    Arc(fx, fy, tx, ty, segment.Sweep);
                }
                else {
                    (int ax, int ay) = Cell(fx, fy);
                    (int bx, int by) = Cell(tx, ty);
                    Line(ax, ay, bx, by);
                }
                (fx, fy) = (tx, ty);
            }
        }

        /// <summary>The arms over what is drawn, box borders becoming tees; a lone turn rounded.</summary>
        internal void Paint() {
            bool ascii = sketch.Ascii;
            foreach ((int x, int y) in _order) {
                int arms = _arms[(x, y)];
                char glyph = '\0';
                if (_turns.Contains((x, y))) {
                    glyph = arms switch {
                        0x14 => ascii ? '+' : '╭',
                        0x05 => ascii ? '+' : '╮',
                        0x50 => ascii ? '+' : '╰',
                        0x41 => ascii ? '+' : '╯',
                        _ => '\0',
                    };
                }
                if (glyph == '\0')
                    glyph = CellSketch.GlyphFor(arms, ascii);
                if (glyph != '\0')
                    sketch.Draw(x, y, glyph);
            }
        }
    }

    /// <summary>The drawing, or null when it takes more cells than one may have.</summary>
    private static CellSketch? Draw(List<Rule> rules, bool ascii) {
        var sketch = new CellSketch(ascii);
        if (rules.Count == 0)
            return sketch;
        // The diagram's top padding is no row of text: the first rule starts on the first line.
        var painter = new Painter(sketch, rules[0].Y);
        foreach (Rule rule in rules) {
            Walk(rule.Definition, rule.DefinitionX, rule.Y + rule.Baseline - rule.Definition.Up);
            painter.Path(new TrackPath(rule.MarkerX, rule.Baseline).Line(rule.DefinitionX, rule.Baseline), 0, rule.Y);
            painter.Path(new TrackPath(rule.DefinitionX + rule.Definition.Width, rule.Baseline).Line(rule.EndX, rule.Baseline), 0, rule.Y);
        }
        if (painter.TooLarge)
            return null;
        painter.Paint();
        foreach (Rule rule in rules) {
            (int nx, int ny) = painter.Cell(0, rule.Y + rule.Baseline);
            sketch.Text(nx, ny, rule.Label);
            foreach (double x in (ReadOnlySpan<double>)[rule.MarkerX, rule.EndX]) {
                (int mx, int my) = painter.Cell(x, rule.Y + rule.Baseline);
                sketch.Put(mx, my, ascii ? 'o' : '●');
            }
        }
        return sketch;

        void Walk(Laid laid, double ox, double oy) {
            WorkWatch.Check();
            if (painter.TooLarge)
                return;
            if (laid.Text is not null)
                Leaf(laid, ox, oy);
            foreach (TrackPath path in laid.Paths)
                painter.Path(path, ox, oy);
            if (painter.TooLarge)
                return;
            foreach ((Laid child, double x, double y) in laid.Children)
                Walk(child, ox + x, oy + y);
        }

        void Leaf(Laid laid, double ox, double oy) {
            WorkWatch.Check();
            (int x0, int y0) = painter.Cell(ox, oy);
            (int x1, int y1) = painter.Cell(ox + laid.Width, oy + laid.Up + laid.Down);
            int width = x1 - x0 + 1, height = y1 - y0 + 1;
            if (laid.Kind == Kind.Special)
                sketch.Frame(x0, y0, width, height, ascii ? ".:++++" : "┄┆┌┐└┘");
            else if (laid.Kind == Kind.NonTerminal || !ascii)
                sketch.BoxFrame(x0, y0, width, height, rounded: laid.Kind == Kind.Terminal);
            else
                sketch.Frame(x0, y0, width, height, "-|/\\\\/");
            (_, int row) = painter.Cell(0, oy + laid.Up);
            sketch.Text(x0 + 1 + Math.Max(0, (width - 2 - TerminalCells.Measure(laid.Text)) / 2), row, laid.Text);
        }
    }
}
