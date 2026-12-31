using static Diagramma.Mermaid.Parsing.Tokens.SyntaxReader;
using static Diagramma.Rendering.Palette;

namespace Diagramma.Mermaid.Diagrams.Cartesian;

/// <summary>
/// The XY chart as text, as Mermaid 13 writes it (diagram-xychart's ascii.ts with ascii/axes.ts and ascii/marks.ts): the value axis
/// down the left with a row per tick, the plot at most 60 cells wide, one mark per bar cell and line point with the line's
/// stroke between, then the legend (a mark and a name per plot, a line's point labels under it), the ticks that share a cell with
/// another and a note for each cell where marks of different points meet. The statements are read as Mermaid's builder reads
/// them: each plot keeps the x positions of the axis it was written under.
/// </summary>
internal static partial class CartesianLayout {
    /// <summary>The widest plot, in cells, and the most rows.</summary>
    private const int PlotColumns = 60, PlotRows = 20;
    /// <summary>Mermaid's <c>valueLimit</c>: values and domains are held inside it before they are scaled.</summary>
    private const double ValueLimit = 1e300;

    /// <summary>One plot as written: its values on the positions of the x axis it was written under.</summary>
    private sealed class TextPlot {
        internal required bool Bar;
        internal required string Name;
        /// <summary>Its place among the plots of its kind: the mark it draws with.</summary>
        internal required int Ordinal;
        /// <summary>A band axis's categories, one datum each; the values run out first when there are fewer.</summary>
        internal string[]? Categories;
        /// <summary>A linear axis's positions, one per value.</summary>
        internal double[]? Positions;
        internal required double[] Values;
        /// <summary>A line's point labels, when it has any.</summary>
        internal string?[]? Labels;
        internal TextColor Color;
    }

    /// <summary>One axis on its cells: a band of categories or a linear domain (Mermaid's <c>axis</c> in ascii/axes.ts).</summary>
    private sealed class TextScale {
        internal string[]? Categories;
        /// <summary>The domain as the layout has it: reversed on the left axis, where rows count down.</summary>
        internal double From, To;
        internal int Cells;
        internal readonly List<(double Value, string Label, int At)> Ticks = [];

        /// <summary>The cell of a number on a linear axis; the first cell on a band.</summary>
        internal int At(double value) {
            if (Categories is not null)
                return 0;
            double low = From, high = To, first = 0, last = Cells - 1;
            if (high < low)
                (low, high, first, last) = (high, low, last, first);
            double span = high - low, share = span != 0 ? (value - low) / span : 0.5;
            return Cell((first * (1 - share)) + (last * share));
        }

        /// <summary>The cell of a category: d3's point scale over the distinct categories; the first cell for one the axis lacks.</summary>
        internal int At(ReadOnlySpan<char> category) {
            if (Categories is not { } categories)
                return At(Parsed(category));
            int distinct = 0, rank = -1;
            for (int i = 0; i < categories.Length; i++) {
                bool repeated = false;
                for (int before = 0; before < i && !repeated; before++)
                    repeated = categories[before] == categories[i];
                if (repeated)
                    continue;
                if (rank < 0 && category.SequenceEqual(categories[i]))
                    rank = distinct;
                distinct++;
            }
            if (rank < 0)
                return 0;
            double stop = Cells - 1, step = stop / Math.Max(1, distinct - 1);
            return Cell(((stop - (step * (distinct - 1))) * 0.5) + (step * rank));
        }

        /// <summary>JavaScript's <c>Math.round</c>, held on the axis; what is no number is the first cell.</summary>
        private int Cell(double position) => double.IsFinite(position) ? (int)Math.Clamp(Math.Floor(position + 0.5), 0, Cells - 1) : 0;

        /// <summary>JavaScript's <c>Number(text)</c>, as far as a category can be a position.</summary>
        private static double Parsed(ReadOnlySpan<char> text) {
            text = text.Trim();
            return text.IsEmpty ? 0 : double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : double.NaN;
        }
    }

    /// <summary>One marked cell of the plot: the first mark written there, and what else was written over it.</summary>
    private sealed class TextMark {
        internal required int X, Y, Plot, Datum;
        /// <summary>The stroke between two points of a line, not a point or a bar.</summary>
        internal required bool Stroke;
        /// <summary>The descriptions of the marks that share the cell, once a second one arrives.</summary>
        internal List<string>? Shared;
    }

    internal static bool Arrange(MermaidDocument document, int available, CultureInfo? culture, out TextScene? scene) => Arrange(document, available, null, culture, out scene);

    internal static bool Arrange(MermaidDocument document, int available, string? caption, CultureInfo? culture, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        var plots = new List<TextPlot>();
        // Mermaid's builder: the x axis starts as an empty band, and the first plot written before any x-axis data gives it a range.
        var xAxis = new MermaidAxis { Categories = [] };
        var yAxis = new MermaidAxis();
        bool hasX = false, hasY = false;
        double yMinimum = double.PositiveInfinity, yMaximum = double.NegativeInfinity;
        bool? horizontal = null;
        string? title = null;
        SourceSpan keyword = default;
        int bars = 0, lines = 0;
        Span<char> scratch = stackalloc char[128];
        for (int row = 1; row < document.NodeCount; row++) {
            ref SyntaxRow current = ref document.Row(row);
            switch (current.Kind) {
                case SyntaxKind.CartesianDiagram:
                    keyword = document.Data<CartesianDiagramData>(row).Keyword;
                    SourceSpan orientation = document.Data<CartesianDiagramData>(row).Orientation;
                    if (!orientation.IsEmpty)
                        horizontal = document.Text(orientation).SequenceEqual("horizontal");
                    break;
                case SyntaxKind.Title: {
                    SourceSpan text = document.Data<PreambleData>(row).Value;
                    title = Read(document, null, text, scratch);
                    if (!Label(document, text, title, 512, false))
                        return false;
                    break;
                }
                case SyntaxKind.CartesianAxis: {
                    ref CartesianAxisData data = ref document.Data<CartesianAxisData>(row);
                    bool x = data.Axis == CartesianAxisKind.X;
                    MermaidAxis axis = x ? xAxis : yAxis;
                    if (data.HasTitle) {
                        axis.Title = Read(document, null, data.Title, scratch);
                        if (!Label(document, data.Title, axis.Title, 512, false))
                            return false;
                    }
                    if (data.Form == CartesianAxisForm.Range) {
                        (axis.Categories, axis.Minimum, axis.Maximum) = (null, data.MinimumValue, data.MaximumValue);
                        if (x)
                            hasX = true;
                        else
                            (hasY, yMinimum, yMaximum) = (true, data.MinimumValue, data.MaximumValue);
                    }
                    else if (data.Form == CartesianAxisForm.Categories && x) {
                        var labels = new List<string>();
                        for (int child = current.FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                            SourceSpan span = document.Row(child).Span;
                            // Two categories are one only when they are written alike, blanks and marks too; Flat draws one blank for a run.
                            string value = Read(document, null, span, scratch, fold: false);
                            if (!Label(document, span, value, 512, false))
                                return false;
                            if (labels.Count >= MaxPoints)
                                return document.Fail(span, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxPoints, "categories", host: false));
                            string written = TextGaps.Text(document, span, scratch).ToString();
                            (axis.CategoryLabels ??= new(StringComparer.Ordinal))[written] = value;
                            labels.Add(written);
                        }
                        (axis.Categories, hasX) = ([.. labels], true);
                    }
                    break;
                }
                case SyntaxKind.CartesianSeries: {
                    if (plots.Count >= MaxSeries)
                        return document.Fail(current.Span, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxSeries, "series", host: false));
                    ref CartesianSeriesData data = ref document.Data<CartesianSeriesData>(row);
                    bool bar = data.Kind == CartesianSeriesKind.Bar;
                    string name = data.HasName ? Read(document, null, data.Name, scratch) : string.Empty;
                    if (!Label(document, data.Name, name, 512, false))
                        return false;
                    var values = new List<double>();
                    List<string?>? labels = null;
                    for (int child = current.FirstChild; child >= 0; child = document.Row(child).NextSibling) {
                        if (values.Count >= MaxPoints)
                            return document.Fail(document.Row(child).Span, DiagnosticCode.TooManyNodes, Cap.Nodes(MaxPoints, "values of a series", host: false));
                        // Mermaid keeps the point labels of a line only.
                        if (!bar && new CartesianValue(new SyntaxNode(document, child)).TryGetLabel(out CartesianValueLabel label)) {
                            string text = LabelMarkup.Decode(document, null, document.Text(label.Node.Span));
                            if (!Label(document, label.TextSpan, text, 512, false))
                                return false;
                            if (text.Length > 0) {
                                labels ??= [];
                                while (labels.Count < values.Count)
                                    labels.Add(null);
                                labels.Add(text);
                            }
                        }
                        values.Add(document.Data<CartesianValueData>(child).Number);
                    }
                    var plot = new TextPlot {
                        Bar = bar,
                        Name = name,
                        Ordinal = bar ? bars++ : lines++,
                        Values = [],
                        Categories = [],
                        Labels = labels?.ToArray(),
                        Color = TextColor.Of(ChartColors[plots.Count % ChartColors.Length]),
                    };
                    plots.Add(plot);
                    if (values.Count == 0)
                        break;
                    if (!hasX) {
                        bool ranged = xAxis.Categories is null;
                        (xAxis.Minimum, xAxis.Maximum) = (Math.Min(ranged ? xAxis.Minimum!.Value : double.PositiveInfinity, 1), Math.Max(ranged ? xAxis.Maximum!.Value : double.NegativeInfinity, values.Count));
                        (xAxis.Categories, hasX) = (null, true);
                    }
                    int count = xAxis.Categories is { } band ? Math.Min(values.Count, band.Length) : values.Count;
                    plot.Values = new double[count];
                    values.CopyTo(0, plot.Values, 0, count);
                    if (!hasY) {
                        foreach (double value in plot.Values)
                            (yMinimum, yMaximum) = (Math.Min(yMinimum, value), Math.Max(yMaximum, value));
                    }
                    plot.Categories = xAxis.Categories;
                    if (plot.Categories is null) {
                        double minimum = xAxis.Minimum!.Value, step = count == 1 ? 0 : (xAxis.Maximum!.Value - minimum) / (count - 1);
                        plot.Positions = new double[count];
                        for (int i = 0; i < count; i++)
                            plot.Positions[i] = count == 1 ? minimum : minimum + (i * step);
                    }
                    break;
                }
            }
        }
        if (plots.Count == 0)
            return document.Fail(keyword, DiagnosticCode.EmptyDiagram);
        if (!hasY && yMinimum > yMaximum)
            (yMinimum, yMaximum) = (0, 0);
        (yAxis.Minimum, yAxis.Maximum) = (Finite(yMinimum), Finite(yMaximum));
        if (xAxis.Categories is null)
            (xAxis.Minimum, xAxis.Maximum) = (Finite(xAxis.Minimum!.Value), Finite(xAxis.Maximum!.Value));
        return Draw(document, plots, xAxis, yAxis, horizontal ?? CartesianConfiguration.CartesianHorizontal(document) ?? false,
            string.IsNullOrEmpty(title) ? caption : title, available, DisplayCulture.OrInvariant(culture), out scene);
    }

    private static double Finite(double value) => Math.Clamp(value, -ValueLimit, ValueLimit);

    /// <summary>A label on one row: Mermaid's chart labels join their lines with a space.</summary>
    private static string Flat(string? label) => string.IsNullOrEmpty(label) ? string.Empty : Folded(label.Contains('\n') ? label.Replace('\n', ' ') : label);

    /// <summary>d3's <c>ticks(start, stop, 10)</c>, as Mermaid's layout/scale.ts has it: from the start to the stop, either way round.</summary>
    private static void Ticks(double start, double stop, List<(double Value, string Label, int At)> ticks, CultureInfo culture) {
        if (start == stop) {
            ticks.Add((start, RadarLayout.Number(start, culture), 0));
            return;
        }
        bool reverse = stop < start;
        if (reverse)
            (start, stop) = (stop, start);
        double step = (stop - start) / 10, power = Math.Floor(Math.Log10(step)), error = step / Math.Pow(10, power);
        double factor = error >= Math.Sqrt(50) ? 10 : error >= Math.Sqrt(10) ? 5 : error >= Math.Sqrt(2) ? 2 : 1;
        double first, last, increment;
        if (power < 0) {
            increment = Math.Pow(10, -power) / factor;
            (first, last) = (Math.Floor((start * increment) + 0.5), Math.Floor((stop * increment) + 0.5));
            if (first / increment < start)
                first++;
            if (last / increment > stop)
                last--;
            increment = -increment;
        }
        else {
            increment = Math.Pow(10, power) * factor;
            (first, last) = (Math.Floor((start / increment) + 0.5), Math.Floor((stop / increment) + 0.5));
            if (first * increment < start)
                first++;
            if (last * increment > stop)
                last--;
        }
        if (!(last >= first) || last - first > 64)
            return;
        for (double i = 0; i <= last - first; i++) {
            double index = reverse ? last - i : first + i, value = increment < 0 ? index / -increment : index * increment;
            ticks.Add((value, RadarLayout.Number(value, culture), 0));
        }
    }

    private static bool Draw(MermaidDocument document, List<TextPlot> plots, MermaidAxis xAxis, MermaidAxis yAxis, bool horizontal, string? title, int width, CultureInfo culture, out TextScene? scene) {
        TextDrops.Accessibility(document);
        ThemeReader.CartesianVisibilityValues visibility = CartesianConfiguration.CartesianVisibility(document);
        if (visibility.ShowTitle == false)
            title = null;
        title = Flat(title);
        // The left axis counts down: its ticks and its domain are the other way round.
        TextScale Scale(MermaidAxis axis, Charts.ChartAxisParts hidden, bool left) {
            var scale = new TextScale { Categories = axis.Categories };
            if (axis.Categories is null)
                (scale.From, scale.To) = left ? (axis.Maximum!.Value, axis.Minimum!.Value) : (axis.Minimum!.Value, axis.Maximum!.Value);
            if ((hidden & Charts.ChartAxisParts.Labels) != 0)
                return scale;
            if (axis.Categories is { } categories) {
                foreach (string category in categories)
                    scale.Ticks.Add((0, Flat(axis.CategoryLabels![category]), 0));
            }
            else {
                Ticks(axis.Minimum!.Value, axis.Maximum!.Value, scale.Ticks, culture);
                if (left)
                    scale.Ticks.Reverse();
            }
            return scale;
        }
        TextScale x = Scale(xAxis, visibility.XHidden, horizontal), y = Scale(yAxis, visibility.YHidden, !horizontal);
        TextScale down = horizontal ? x : y, across = horizontal ? y : x;
        string downTitle = (((horizontal ? visibility.XHidden : visibility.YHidden) & Charts.ChartAxisParts.Title) != 0) ? string.Empty : Flat(horizontal ? xAxis.Title : yAxis.Title);
        string acrossTitle = (((horizontal ? visibility.YHidden : visibility.XHidden) & Charts.ChartAxisParts.Title) != 0) ? string.Empty : Flat(horizontal ? yAxis.Title : xAxis.Title);
        int margin = 0;
        foreach ((_, string label, _) in down.Ticks)
            margin = Math.Max(margin, TerminalCells.Measure(label));
        margin += 2;
        across.Cells = Math.Max(3, Math.Min(PlotColumns, width - margin - 2));
        down.Cells = Math.Max(3, Math.Min(PlotRows, down.Ticks.Count == 0 ? 9 : down.Ticks.Count));
        Place(x);
        Place(y);
        double low = Math.Min(y.From, y.To), high = Math.Max(y.From, y.To);
        // Bars grow from zero when the value axis spans it, and else from the axis.
        int baseline = low < 0 && high >= 0 ? y.At(0) : horizontal ? 0 : y.Cells - 1;

        // The plot's cells: each mark once, in the order written, with what was written over it.
        var marks = new List<TextMark>();
        int[] cells = new int[across.Cells * down.Cells];
        string[] names = Names(plots);
        for (int index = 0; index < plots.Count; index++) {
            TextPlot plot = plots[index];
            (int X, int Y)? previous = null;
            for (int datum = 0; datum < plot.Values.Length; datum++) {
                int position = plot.Categories is { } categories ? x.At(categories[datum]) : x.Categories is null ? x.At(plot.Positions![datum])
                    : x.At(RadarLayout.Number(plot.Positions![datum], CultureInfo.InvariantCulture));
                int value = y.At(Finite(plot.Values[datum]));
                (int X, int Y) point = horizontal ? (value, position) : (position, value);
                if (plot.Bar) {
                    (int X, int Y) start = horizontal ? (baseline, point.Y) : (point.X, baseline);
                    Add(start, index, datum, false);
                    Segment(start, point, index, datum, false);
                }
                else if (previous is { } before) {
                    Segment(before, point, index, datum, true);
                }
                Add(point, index, datum, false);
                previous = point;
            }
        }

        string ascii = Sketch(true).Write();
        return Sketch(false).Arrange(document, ascii, out scene);

        void Place(TextScale scale) {
            for (int i = 0; i < scale.Ticks.Count; i++) {
                (double value, string label, _) = scale.Ticks[i];
                scale.Ticks[i] = (value, label, scale.Categories is null ? scale.At(value) : scale.At(scale.Categories[i]));
            }
        }

        // Mermaid's segment: the cells strictly between two points.
        void Segment((int X, int Y) from, (int X, int Y) to, int plot, int datum, bool stroke) {
            int steps = Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y - to.Y));
            for (int i = 1; i < steps; i++)
                Add(((int)Math.Floor(from.X + ((to.X - from.X) * i / (double)steps) + 0.5), (int)Math.Floor(from.Y + ((to.Y - from.Y) * i / (double)steps) + 0.5)), plot, datum, stroke);
        }

        void Add((int X, int Y) cell, int plot, int datum, bool stroke) {
            ref int slot = ref cells[(cell.Y * across.Cells) + cell.X];
            if (slot == 0) {
                marks.Add(new TextMark { X = cell.X, Y = cell.Y, Plot = plot, Datum = datum, Stroke = stroke });
                slot = marks.Count;
                return;
            }
            TextMark mark = marks[slot - 1];
            if (mark.Shared is null && mark.Plot == plot && mark.Datum == datum && mark.Stroke == stroke)
                return;
            mark.Shared ??= [Describe(mark.Plot, mark.Datum, mark.Stroke)];
            string description = Describe(plot, datum, stroke);
            if (!mark.Shared.Contains(description))
                mark.Shared.Add(description);
        }

        // Mermaid's descriptions: "name (x, value)" for a point or a bar, "name (x, value) to (x, value)" for a line's stroke.
        string Describe(int plot, int datum, bool stroke) {
            return stroke
            ? string.Concat(names[plot], " ", Coordinate(plots[plot], datum - 1), " to ", Coordinate(plots[plot], datum))
            : string.Concat(names[plot], " ", Coordinate(plots[plot], datum));
        }

        string Coordinate(TextPlot plot, int datum) {
            return string.Concat("(", Position(plot, datum), ", ", RadarLayout.Number(Finite(plot.Values[datum]), culture), ")");
        }

        string Position(TextPlot plot, int datum) {
            return plot.Categories is { } categories ? Flat(xAxis.CategoryLabels![categories[datum]]) : RadarLayout.Number(plot.Positions![datum], culture);
        }

        CellSketch Sketch(bool plain) {
            var sketch = new CellSketch(plain);
            int top = 0;
            if (title.Length > 0)
                sketch.Text(0, top++, title);
            if (downTitle.Length > 0)
                sketch.Text(0, top++, downTitle);
            for (int row = 0; row < down.Cells; row++)
                sketch.Put(margin - 1, top + row, plain ? '|' : '│');
            int bottom = top + down.Cells;
            sketch.Put(margin - 1, bottom, plain ? '+' : '└');
            for (int column = 0; column < across.Cells; column++)
                sketch.Put(margin + column, bottom, plain ? '-' : '─');
            // A tick whose cell another has taken is listed under the legend instead.
            List<(string Prefix, int Cell, string Label)>? crowded = null;
            Span<bool> taken = stackalloc bool[PlotRows];
            taken.Clear();
            foreach ((_, string label, int at) in down.Ticks) {
                if (taken[at])
                    (crowded ??= []).Add(("row ", at + 1, label));
                else
                    sketch.Text(0, top + at, label);
                taken[at] = true;
            }
            int end = -1;
            for (int cell = 0; cell < across.Cells; cell++) {
                foreach ((_, string label, int at) in across.Ticks) {
                    if (at != cell)
                        continue;
                    if (at < end) {
                        (crowded ??= []).Add(("column ", at + 1, label));
                        continue;
                    }
                    sketch.Text(margin + at, bottom + 1, label);
                    end = at + TerminalCells.Measure(label) + 1;
                }
            }
            if (acrossTitle.Length > 0)
                sketch.Text(margin, bottom + 2, acrossTitle);
            foreach (TextMark mark in marks) {
                if (mark.Shared is { Count: > 1 })
                    // A mark in no series' colour: the high-resolution raster draws marks, not loose glyphs.
                    sketch.Mark(margin + mark.X, top + mark.Y, plain ? 'X' : '×', default);
                else
                    sketch.Mark(margin + mark.X, top + mark.Y, mark.Stroke ? plain ? '.' : '·' : Glyph(plots[mark.Plot], mark.Plot, plain), plots[mark.Plot].Color);
            }
            int next = top + down.Cells + 3 + (acrossTitle.Length > 0 ? 1 : 0);
            for (int index = 0; index < plots.Count; index++) {
                TextPlot plot = plots[index];
                sketch.Mark(0, next, Glyph(plot, index, plain), plot.Color);
                sketch.Text(2, next++, names[index]);
                for (int datum = 0; plot.Labels is { } labels && datum < Math.Min(labels.Length, plot.Values.Length); datum++) {
                    if (labels[datum] is not { } label)
                        continue;
                    int after = sketch.Text(2, next, Position(plot, datum));
                    sketch.Text(after, next, ": ");
                    sketch.Text(after + 2, next++, Flat(label));
                }
            }
            for (int i = 0; crowded is not null && i < crowded.Count; i++) {
                int after = sketch.Text(0, next, crowded[i].Prefix);
                after = sketch.Text(after, next, crowded[i].Cell.ToString(CultureInfo.InvariantCulture));
                sketch.Text(after + 2, next++, crowded[i].Label);
            }
            foreach (TextMark mark in marks) {
                if (mark.Shared is not { Count: > 1 } shared)
                    continue;
                int after = sketch.Text(0, next, plain ? "X [" : "× [");
                after = sketch.Text(after, next, (mark.X + 1).ToString(CultureInfo.InvariantCulture));
                after = sketch.Text(after, next, ",");
                after = sketch.Text(after, next, (mark.Y + 1).ToString(CultureInfo.InvariantCulture));
                after = sketch.Text(after, next, "]") + 2;
                int indent = after;
                for (int i = 0; i < shared.Count; i++) {
                    // One that would pass the widest drawing goes on in the next row, as a quadrant chart's shared cells do.
                    if (i > 0 && after + 3 + TerminalCells.Measure(shared[i]) > SceneParser.MaxCellColumns)
                        (after, next) = (indent, next + 1);
                    else if (i > 0)
                        after = sketch.Text(after, next, " / ");
                    after = sketch.Text(after, next, shared[i]);
                }
                next++;
            }
            return sketch;
        }
    }

    /// <summary>Mermaid's marks: the first four plots of a kind have one of their own, the rest a letter by their place among all.</summary>
    private static char Glyph(TextPlot plot, int index, bool plain) {
        ReadOnlySpan<char> marks = plot.Bar ? plain ? "#%&=" : "█▓▒▤" : plain ? "o*^@" : "●◆▲■";
        return plot.Ordinal < marks.Length ? marks[plot.Ordinal] : (char)('A' + (index % 26));
    }

    /// <summary>
    /// Mermaid's legend names: the plot's name, or its kind and number among its kind; a name more than one plot has gets the plot's
    /// number in brackets, again while it is still a name in use.
    /// </summary>
    private static string[] Names(List<TextPlot> plots) {
        string[] names = new string[plots.Count], written = new string[plots.Count];
        for (int i = 0; i < names.Length; i++) {
            TextPlot plot = plots[i];
            names[i] = written[i] = plot.Name.Length > 0 ? Flat(plot.Name)
                : string.Concat(plot.Bar ? "bar " : "line ", (plot.Ordinal + 1).ToString(CultureInfo.InvariantCulture));
        }
        for (int i = 0; i < names.Length; i++) {
            if (Array.IndexOf(written, written[i]) == i && Array.IndexOf(written, written[i], i + 1) < 0)
                continue;
            string suffix = string.Concat(" [", (i + 1).ToString(CultureInfo.InvariantCulture), "]");
            do
                names[i] = string.Concat(names[i], suffix);
            while (Array.IndexOf(written, names[i]) >= 0);
        }
        return names;
    }
}
