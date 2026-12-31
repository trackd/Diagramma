using System.Numerics;

namespace Diagramma.Charts.Content;

/// <summary>An amount that goes from one place to another, by their indexes.</summary>
internal readonly record struct ChartFlow(int From, int To, double Value);

/// <summary>Flows between places, as wide as they are large: a Sankey diagram. A hit's series is 0 for a flow and 1 for a place.</summary>
internal sealed class FlowContent : ChartContent {
    /// <summary>What a Mermaid sankey's configuration says; null for a host's.</summary>
    internal SankeyLook? Look { get; init; }
    private bool HasLook => Look is not null;
    private static readonly int[] SankeyColors = [0x4e79a7, 0xf28e2c, 0xe15759, 0x76b7b2, 0x59a14f, 0xedc949, 0xaf7aa1, 0xff9da7, 0x9c755f, 0xbab0ab];
    /// <summary>The places' names.</summary>
    public IList<string> Places { get; } = [];
    /// <summary>What goes between them, not in circles.</summary>
    public IList<ChartFlow> Flows { get; } = [];

    /// <summary>
    /// The steps <c>Part</c> takes at most: with thousands of labels on one line, every one of them in the way of the next, what is
    /// left stays where it is, as Mermaid 13 leaves all of them. A chain of 600 nodes in 600 px stays below it.
    /// </summary>
    internal const int MaxPartSteps = 20_000_000;

    /// <summary>The steps the labels of the last sankey of this thread took, for the test that holds them to the size of its input.</summary>
    [ThreadStatic] internal static long t_labelSteps;

    /// <summary>
    /// Moves the <see cref="Depths"/> ranks to the layers of d3-sankey's node <paramref name="alignment"/> (<c>left</c>, <c>right</c>,
    /// <c>center</c> or <c>justify</c>), as Mermaid 13's sankey places its columns; the pixel chart and the text network share it.
    /// </summary>
    internal static void Align(int[] ranks, int layers, ReadOnlySpan<GraphConnection> connections, string alignment) {
        int count = ranks.Length;
        if (alignment == "left")
            return;
        if (alignment == "right") {
            var reverse = new GraphConnection[connections.Length];
            for (int i = 0; i < connections.Length; i++)
                reverse[i] = new(connections[i].To, connections[i].From);
            int[] heights = Depths(count, reverse)!;
            for (int i = 0; i < count; i++)
                ranks[i] = layers - 1 - heights[i];
        }
        else if (alignment == "justify") {
            bool[] leaves = new bool[count];
            foreach (GraphConnection connection in connections)
                leaves[connection.From] = true;
            for (int i = 0; i < count; i++) {
                if (!leaves[i])
                    ranks[i] = layers - 1;
            }
        }
        else {
            // A node nothing flows into stands one column before the first it flows to; the others stay at their depth.
            bool[] entered = new bool[count];
            int[] firstTarget = new int[count];
            Array.Fill(firstTarget, layers);
            foreach (GraphConnection connection in connections) {
                entered[connection.To] = true;
                firstTarget[connection.From] = Math.Min(firstTarget[connection.From], ranks[connection.To]);
            }
            for (int i = 0; i < count; i++) {
                if (!entered[i])
                    ranks[i] = firstTarget[i] < layers ? firstTarget[i] - 1 : 0;
            }
        }
    }

    /// <summary>A node's total as Mermaid 13's sankey writes it after the name: rounded to two decimals (layout.ts <c>valueText</c>).</summary>
    internal static string SankeyTotal(double value, CultureInfo culture) =>
        (value <= double.MaxValue / 100 ? Math.Floor((value * 100) + 0.5) / 100 : value).ToString("G", culture);

    /// <summary>
    /// Each place's depth, the longest run of flows into it, as d3-sankey's computeNodeDepths gives it (diagram-sankey
    /// layout/d3-sankey.ts): in one pass over the places in flow order, so Mermaid's 10,000 nodes rank in linear time. Null
    /// when the flows go in a circle.
    /// </summary>
    internal static int[]? Depths(int count, ReadOnlySpan<GraphConnection> connections) {
        int[] depths = new int[count], waiting = new int[count], offsets = new int[count + 1], targets = new int[connections.Length];
        foreach (GraphConnection connection in connections) {
            offsets[connection.From + 1]++;
            waiting[connection.To]++;
        }
        for (int i = 1; i <= count; i++)
            offsets[i] += offsets[i - 1];
        int[] next = (int[])offsets.Clone();
        foreach (GraphConnection connection in connections)
            targets[next[connection.From]++] = connection.To;
        int[] queue = new int[count];
        int head = 0, tail = 0;
        for (int i = 0; i < count; i++) {
            if (waiting[i] == 0)
                queue[tail++] = i;
        }
        while (head < tail) {
            int place = queue[head++];
            for (int k = offsets[place]; k < offsets[place + 1]; k++) {
                int target = targets[k];
                depths[target] = Math.Max(depths[target], depths[place] + 1);
                if (--waiting[target] == 0)
                    queue[tail++] = target;
            }
        }
        return tail < count ? null : depths;
    }

    internal override void Draw(ContentCanvas canvas) {
        PixelChart chart = canvas.Chart;
        int count = Places.Count;
        int[]? colors = null;
        if (Look is { NodeColors: { } nodeColors }) {
            colors = new int[count];
            int paletteIndex = 0;
            for (int i = 0; i < count; i++)
                colors[i] = nodeColors[i] ?? SankeyColors[paletteIndex++ % SankeyColors.Length];
        }
        double[] incoming = new double[count], outgoing = new double[count];
        var connections = new GraphConnection[Flows.Count];
        for (int i = 0; i < Flows.Count; i++) {
            ChartFlow flow = Flows[i];
            if ((uint)flow.From >= (uint)count || (uint)flow.To >= (uint)count)
                throw new InvalidOperationException("A flow is between places that are not there.");
            if (!(flow.Value >= 0) || double.IsInfinity(flow.Value))
                throw new InvalidOperationException("A flow must be a number that is not negative.");
            outgoing[flow.From] += flow.Value;
            incoming[flow.To] += flow.Value;
            connections[i] = new(flow.From, flow.To);
        }
        int[] ranks = Depths(count, connections) ?? throw new InvalidOperationException("Flows cannot go in circles.");
        int layers = 1;
        for (int flowIndex = 0; flowIndex < Flows.Count; flowIndex++) {
            ChartFlow flow = Flows[flowIndex];
            if (ranks[flow.From] >= ranks[flow.To])
                throw new InvalidOperationException("Flows cannot go in circles.");
            layers = Math.Max(layers, ranks[flow.To] + 1);
        }
        Align(ranks, layers, connections, Look?.Alignment ?? (HasLook ? "justify" : "left"));
        double Total(int i) {
            return Math.Max(incoming[i], outgoing[i]);
        }

        double maximum = 0;
        for (int i = 0; i < count; i++)
            maximum = Math.Max(maximum, Total(i));
        if (double.IsInfinity(maximum))
            throw new InvalidOperationException("A place's total is too large.");
        canvas.Name = (series, i) => series == 1 ? Places[i] : Places[Flows[i].From] + " → " + Places[Flows[i].To];
        float top = canvas.Begin(chart.Em(6)), bar = Look?.NodeWidth ?? (HasLook ? 10 : chart.Em(0.8f)), pad = chart.Em(1.7f), gap = HasLook ? 6 : chart.Em(0.4f), wrap = chart.Em(10), margin = chart.Margin;
        if (HasLook) {
            top -= margin;
            margin = 0;
        }
        if (maximum == 0 && !HasLook) {
            Vector2 empty = canvas.Room(top, chart.Em(20), chart.Em(10));
            canvas.Finish(empty.X + (margin * 2), top + empty.Y + margin);
            return;
        }
        // Zero-valued Mermaid flows still have named endpoints and hairlines.
        // Keep their data at zero while avoiding an undefined normalization.
        if (maximum == 0)
            maximum = 1;
        bool named = true;
        var texts = new PixelText[count];
        double[] totals = new double[layers];
        int[] counts = new int[layers];
        float[] widths = new float[layers];
        bool showValues = Look?.ShowValues ?? true;
        bool sourceLabels = HasLook;
        // A place's name and its value share a line where the columns have room for that.
        char separator = ' ';
        if (!HasLook) {
            float lines = 0;
            for (int i = 0; i < count; i++)
                widths[ranks[i]] = MathF.Max(widths[ranks[i]], chart.Width(Places[i] + " " + PixelChart.Number(Total(i), chart.Options.Culture)));
            foreach (float line in widths)
                lines = line > wrap ? float.PositiveInfinity : lines + line;
            if (canvas.HasWidth ? lines + (layers * ((gap * 2) + chart.Em(4))) > canvas.Room(top, 0, 0).X : float.IsInfinity(lines))
                separator = '\n';
            Array.Clear(widths);
        }
        for (int i = 0; i < count; i++) {
            double value = Total(i);
            string label = sourceLabels ? showValues
                ? Places[i] + " " + Look?.Prefix + SankeyTotal(value, DisplayCulture.OrInvariant(chart.Options.Culture)) + Look?.Suffix
                : Places[i]
                : Places[i] + separator + PixelChart.Number(value, chart.Options.Culture);
            if (Look?.Labels?[i] is { Count: > 0 } lines) {
                // The value follows the label's last line, and takes no style from it (diagram-sankey layout/layout.ts nodeLabel).
                if (showValues)
                    lines[^1].Runs.Add(new(label[Places[i].Length..]));
                texts[i] = new PixelText(lines, chart.Font with { Size = chart.Font.Size * (14f / 16) }, float.PositiveInfinity, false);
            }
            else {
                texts[i] = HasLook ? new PixelText(label.AsMemory(), chart.Font with { Size = chart.Font.Size * (14f / 16) }, float.PositiveInfinity, false) : chart.Wrap(label, wrap);
            }

            totals[ranks[i]] += Total(i) / maximum;
            counts[ranks[i]]++;
            widths[ranks[i]] = MathF.Max(widths[ranks[i]], texts[i].Size.X);
        }
        Vector2 room = canvas.Room(top, 0, chart.Em(22));
        if (HasLook) {
            room = new(MathF.Max(1, canvas.Width), MathF.Max(1, canvas.Height - top));
            bar = MathF.Min(bar, room.X / layers);
        }
        // Without room for labels there are none.
        float least = layers * chart.Em(1.5f), labels = Folds.Sum(widths) + (layers * gap * 2) + least;
        bool[]? chosen = null;
        if (!HasLook && ((canvas.HasWidth && room.X < labels) || (canvas.HasHeight && Folds.Max(counts) * ((chart.Line * 2) + gap) > room.Y))) {
            Array.Clear(widths);
            float most = canvas.HasWidth ? MathF.Min(wrap, ((room.X - least) / layers) - (gap * 2)) : wrap;
            named = most >= chart.Em(3);
            // One line each, shortened to its column; a column with too many has those of its largest places.
            for (int i = 0; i < count && named; i++) {
                string value = " " + PixelChart.Number(Total(i), chart.Options.Culture);
                texts[i] = chart.Fit(Places[i] + value, chart.Font, most, 1, tail: value.Length);
                widths[ranks[i]] = MathF.Max(widths[ranks[i]], texts[i].Size.X);
            }
            if (!named || (canvas.HasHeight && Folds.Max(counts) * (chart.Line + gap) > room.Y))
                chosen = new bool[count];
        }
        // The layer holding the largest node (the first such): outlined labels turn there. A label left of the plot or right of
        // it stands outside it, and the plot keeps its width; the view box grows over it, with an outlined label's 2 px halo
        // (diagram-sankey layout/layout.ts: the bounds are the union of the nodes, links and label boxes).
        int central = 0;
        double largest = 0;
        for (int i = 0; i < count; i++) {
            if (Total(i) > largest) {
                largest = Total(i);
                central = ranks[i];
            }
        }
        bool outlined = Look is { OutlinedLabels: true } && HasLook && named && layers > 1;
        // Mermaid keeps its 400 px plot however many nodes share a column, writing their labels over each other; the plot grows instead
        // so each label keeps its own line, and the view box follows (below).
        float plot = HasLook && named ? MathF.Max(room.Y, Folds.Max(counts) * chart.Font.Size * (14f / 16)) : room.Y, between = HasLook && layers > 1 ? MathF.Max(0, ((room.X - bar) / (layers - 1)) - bar)
            : canvas.HasWidth && layers > 1 ? MathF.Max(1, (room.X - (bar * layers) - Folds.Sum(widths) - (named ? ((layers * 2) - 1) * gap : 0)) / (layers - 1)) : chart.Em(7);
        if (chosen is not null)
            pad = MathF.Min(pad, plot / (Folds.Max(counts) * 4));
        float stackGap = HasLook || Look?.NodePadding is not null ? MathF.Min((Look?.NodePadding ?? 12) + (HasLook && showValues ? 15 : 0), MathF.Max(0, (plot - Folds.Max(counts)) / Math.Max(1, Folds.Max(counts) - 1)))
            : HasLook && named ? 12 : chosen is null ? gap : pad;
        // A node takes at least its label's height, so labels of one column never touch.
        double scale = 0;
        foreach (double total in totals) {
            if (total > 0) {
                scale = double.MaxValue;
                break;
            }
        }
        for (int i = 0; i < layers; i++) {
            if (totals[i] > 0)
                scale = Math.Min(scale, Math.Max(canvas.HasHeight ? 1 : chart.Em(4), plot - ((HasLook ? stackGap : pad) * (counts[i] - 1))) / totals[i]);
        }
        float[] columns = new float[layers];
        for (int i = 1; i < layers; i++)
            columns[i] = columns[i - 1] + bar + (HasLook ? 0 : widths[i - 1] + (named ? gap * 2 : 0)) + between;
        float lead = 0, trail = 0;
        if (HasLook && named && layers > 1) {
            float halo = outlined ? 2 : 0;
            for (int i = 0; i < count; i++) {
                if (Look is { OutlinedLabels: true } ? ranks[i] < central : margin + columns[ranks[i]] >= room.X / 2)
                    lead = MathF.Max(lead, gap + texts[i].Size.X + halo - columns[ranks[i]]);
                else
                    trail = MathF.Max(trail, columns[ranks[i]] + bar + gap + texts[i].Size.X + halo - room.X);
            }
        }
        for (int i = 0; i < layers; i++)
            columns[i] += lead;
        float height;
        double[] ys = new double[count], inputs = new double[count], outputs = new double[count];
        double[]? starts = null, ends = null;
        if (HasLook) {
            // Mermaid 13 places nodes and links by its d3-sankey port, with nodePadding plus 15 for the values (diagram-sankey
            // layout/layout.ts:128-136, layout/d3-sankey.ts).
            double[] values = new double[count], bottoms = new double[count];
            for (int i = 0; i < count; i++)
                values[i] = Total(i);
            starts = new double[Flows.Count];
            ends = new double[Flows.Count];
            double ky = D3SankeyLayout.Lay(count, layers, ranks, Flows, values, top, top + plot, (Look?.NodePadding ?? 12) + (showValues ? 15 : 0),
                ys, bottoms, starts, ends);
            scale = ky * maximum;
            height = plot;
        }
        else {
            float[] used = new float[layers];
            for (int i = 0; i < count; i++)
                used[ranks[i]] += Slot(i) + (used[ranks[i]] > 0 ? stackGap : 0);
            // Labels that push a column past the height asked for make the flows thinner.
            while (canvas.HasHeight && Folds.Max(used) > plot + 0.5f && scale > 1e-3) {
                scale *= 0.9;
                Array.Clear(used);
                for (int i = 0; i < count; i++)
                    used[ranks[i]] += Slot(i) + (used[ranks[i]] > 0 ? stackGap : 0);
            }
            height = Folds.Max(used);
            float[] next = new float[layers];
            for (int i = 0; i < layers; i++)
                next[i] = top + ((height - used[i]) / 2) + (canvas.HasHeight ? MathF.Max(0, (plot - height) / 2) : 0);
            for (int i = 0; i < count; i++) {
                float size = (float)(Total(i) / maximum * scale);
                ys[i] = next[ranks[i]] + ((Slot(i) - size) / 2);
                next[ranks[i]] += Slot(i) + stackGap;
                inputs[i] = ys[i] + ((Total(i) - incoming[i]) / maximum * scale / 2);
                outputs[i] = ys[i] + ((Total(i) - outgoing[i]) / maximum * scale / 2);
            }
        }
        // Each label's first line, beside the middle of its node. d3 keeps nodes a padding apart, which can be less than a
        // label; Mermaid then writes labels over each other, and here a column's labels are pushed apart until each keeps its
        // own lines. A label that is alone there keeps its place, past the plot's top or foot too: the view box grows over it.
        LabelFont labelFont = chart.Font with { Size = chart.Font.Size * (14f / 16) };
        float above = 0;
        float[]? labelY = null;
        long labelSteps = 0;
        // The nodes column by column, each from its top, and where each column ends in them.
        int[] order = [], columnEnd = [];
        if (HasLook && named) {
            labelY = new float[count];
            order = new int[count];
            columnEnd = new int[layers];
            // Mermaid 13 writes a one-line label's baseline at the node's middle, 0.35 em lower without values (layout.ts
            // nodes, dy); a line is drawn about its middle, which sits LineHeight / 2 - Ascent from its baseline. A label of
            // several lines is centred on the node.
            float baseline = (showValues ? 0 : labelFont.Size * 0.35f) - labelFont.Ascent + (labelFont.LineHeight / 2);
            for (int i = 0; i < count; i++) {
                float size = MathF.Max(1, (float)(Total(i) / maximum * scale));
                labelY[i] = NodeTop(i, size) + (size / 2) + (texts[i].Lines.Count == 1 ? baseline : -((texts[i].Lines.Count - 1) * labelFont.LineHeight / 2));
            }
            // Column by column, each from its top.
            for (int i = 0, start = 0; i < layers; start += counts[i++])
                columnEnd[i] = start;
            for (int i = 0; i < count; i++)
                order[columnEnd[ranks[i]]++] = i;
            int[]? spare = null;
            for (int i = 0; i < layers; i++)
                labelSteps += AdaptiveOrder.Sort(order.AsSpan(columnEnd[i] - counts[i], counts[i]), labelY, [], false, ref spare);
            float[] own = [.. labelY];
            PushDown(labelY, order, own);
            // Then back up from the drawing's foot, and down once more from its top, as d3-sankey resolves node collisions
            // (layout/d3-sankey.ts resolveCollisions): a label pushed past the foot moves the ones above it up instead of
            // making the drawing taller, where the column's labels fit in it.
            float foot = top + height;
            for (int k = count - 1; k >= 0; k--) {
                int node = order[k];
                float lines = texts[node].Lines.Count * labelFont.LineHeight;
                float highest = k < count - 1 && ranks[order[k + 1]] == ranks[node] ? labelY[order[k + 1]] - lines : MathF.Max(own[node], foot - lines + (labelFont.LineHeight / 2));
                labelY[node] = MathF.Min(labelY[node], highest);
            }
            PushDown(labelY, order, own);
            Part(labelY, order);
            float halo = outlined ? 2 : 0;
            for (int i = 0; i < count; i++)
                above = MathF.Max(above, top - labelY[i] + (labelFont.LineHeight / 2) + halo);
            above = MathF.Ceiling(above);
            for (int i = 0; i < count; i++) {
                labelY[i] += above;
                ys[i] += above;
            }
            for (int f = 0; f < Flows.Count; f++) {
                starts![f] += above;
                ends![f] += above;
            }
            top += above;
        }

        // Each label of a column below the one above it, and the first below the drawing's top, or where its own node has it.
        void PushDown(float[] ys, int[] order, float[] own) {
            for (int k = 0; k < order.Length; k++) {
                int node = order[k];
                float lowest = MathF.Min(own[node], top + (labelFont.LineHeight / 2));
                if (k > 0 && ranks[order[k - 1]] == ranks[node])
                    lowest = ys[order[k - 1]] + (texts[order[k - 1]].Lines.Count * labelFont.LineHeight);
                ys[node] = MathF.Max(ys[node], lowest);
            }
        }

        // A label longer than the way to the next column reaches into the labels there, which Mermaid writes over each other: the
        // two part, and those next to them make room, as long as each stays nearer to its own node than to the next of its column.
        void Part(float[] ys, int[] order) {
            const float Least = 0.92f, Farthest = 1.5f;
            int[] byTop = new int[count];
            float[] keys = new float[count], own = new float[count], before = new float[count], up = new float[count], down = new float[count], high = new float[count], from = new float[count], to = new float[count];
            for (int k = 0; k < count; k++) {
                int node = order[k];
                (byTop[k], keys[k], own[node]) = (node, ys[node], ys[node]);
                up[node] = down[node] = Farthest * labelFont.LineHeight;
                if (k > 0 && ranks[order[k - 1]] == ranks[node])
                    up[node] = down[order[k - 1]] = MathF.Min(Farthest * labelFont.LineHeight, (ys[node] - ys[order[k - 1]]) / 2);
            }
            Array.Sort(keys, byTop);
            ys.CopyTo(before, 0);
            // The labels one try moved; one that needs more is given up.
            Buffer32<int> moved = default;
            int moves = 0;
            float most = 0;
            for (int i = 0; i < count; i++) {
                high[i] = (texts[i].Lines.Count - 1 + Least) * labelFont.LineHeight;
                from[i] = TextX(i);
                to[i] = from[i] + texts[i].Size.X;
                most = MathF.Max(most, high[i]);
            }
            // Labels whose own places are farther apart than this cannot meet, however they move.
            float window = most + (2 * Farthest * labelFont.LineHeight);
            long last = labelSteps + MaxPartSteps;
            for (int k = 1; k < count; k++) {
                for (int at = k - 1; at >= 0 && keys[k] - keys[at] <= window && labelSteps < last; at--) {
                    labelSteps++;
                    (int upper, int lower) = (byTop[at], byTop[k]);
                    float need = high[upper] - (ys[lower] - ys[upper]);
                    if (ranks[upper] == ranks[lower] || need <= 0.01f || !Beside(upper, lower))
                        continue;
                    _ = Keep(Move(k, need / 2) && Move(at, -need / 2)) || Keep(Move(k, need)) || Keep(Move(at, -need));
                }
            }

            bool Beside(int first, int second) {
                return from[first] < to[second] && from[second] < to[first];
            }

            // Ends a try: the places it gave stay, or are taken back.
            bool Keep(bool fits) {
                foreach (int node in moved[..moves])
                    (fits ? before : ys)[node] = (fits ? ys : before)[node];
                moves = 0;
                return fits;
            }

            // Moves a label, and those in its way before it; false when one would come too far from its node.
            bool Move(int k, float by) {
                int node = byTop[k];
                if (moves == 32)
                    return false;
                moved[moves++] = node;
                ys[node] += by;
                if (ys[node] - own[node] > down[node] || own[node] - ys[node] > up[node])
                    return false;
                int step = by > 0 ? 1 : -1;
                for (int at = k + step; at >= 0 && at < count && MathF.Abs(keys[at] - keys[k]) <= window; at += step) {
                    labelSteps++;
                    (int upper, int lower) = by > 0 ? (node, byTop[at]) : (byTop[at], node);
                    float apart = ys[lower] - ys[upper], need = MathF.Min(high[upper], before[lower] - before[upper]) - apart;
                    if (need > 0.01f && (ranks[upper] == ranks[lower] || Beside(upper, lower)) && !Move(at, step * need))
                        return false;
                }
                return true;
            }
        }
        // On a light page crossing ribbons darken each other, as Mermaid's do; on a dark one that would hide them.
        bool multiply = chart.Options.Theme is not { DarkPage: true };
        // Fainter there: several bands over each other would be too bright for the light labels.
        byte alpha = multiply ? (byte)128 : (byte)102;
        for (int f = 0; f < Flows.Count; f++) {
            ChartFlow flow = Flows[f];
            float size = (float)(flow.Value / maximum * scale), left = margin + columns[ranks[flow.From]] + bar, right = margin + columns[ranks[flow.To]];
            var points = new Vector2[66];
            if (HasLook)
                Ribbon(points, new(left, (float)starts![f] + (size / 2)), new(right, (float)ends![f] + (size / 2)), MathF.Max(1, size) / 2);
            for (int i = 0; i <= 32 && !HasLook; i++) {
                float t = i / 32f, u = 1 - t, middle = (left + right) / 2;
                float x = (u * u * u * left) + (3 * u * t * middle) + (t * t * t * right);
                float y = Between.Lerp((float)outputs[flow.From], (float)inputs[flow.To], t * t * (3 - (2 * t)));
                points[i] = new(x, y);
                points[65 - i] = new(x, y + size);
            }
            // The lowest link ends at the plot's end, not a rounding error past it.
            foreach (ref Vector2 point in points.AsSpan()) {
                if (point.Y - (top + height) is > 0 and < 0.01f)
                    point.Y = top + height;
            }
            if (Look is { LinkColor: SankeyLinkColor.Gradient }) {
                chart.Scene.FillGradientPolygon(points, new GeometryGradient(new(left, 0), new(right, 0), new(Color(flow.From), alpha), new(Color(flow.To), alpha)), multiply);
            }
            else if (HasLook) {
                chart.Scene.FillPolygon(points, new RgbaColor(Look?.LinkColor switch {
                    SankeyLinkColor.Source => Color(flow.From),
                    SankeyLinkColor.Target => Color(flow.To),
                    _ => Look?.FixedLinkColor ?? 0,
                }, alpha), multiply);
            }
            else {
                chart.Scene.FillGradientPolygon(points, new GeometryGradient(new(left, 0), new(right, 0), Tint(flow.From), Tint(flow.To)), multiply);
            }

            canvas.Add(points, f, flow.Value);
            if (!HasLook) {
                outputs[flow.From] += size;
                inputs[flow.To] += size;
            }
        }
        // Mermaid sizes its view box to what is drawn, a label beside the lowest bar included.
        float labelBottom = 0;
        if (chosen is not null)
            Choose();
        for (int i = 0; i < count; i++) {
            float size = MathF.Max(1, (float)(Total(i) / maximum * scale)), x = margin + columns[ranks[i]];
            float nodeTop = NodeTop(i, size);
            // The lowest bar ends at the plot's end, not a rounding error past it.
            if (nodeTop + size - (top + height) is > 0 and < 0.01f)
                size = MathF.BitDecrement(top + height - nodeTop);
            chart.Fill(x, nodeTop, bar, size, Color(i));
            canvas.Add(x, nodeTop, bar, size, i, Total(i), 1);
            if (named) {
                float textX = TextX(i);
                if (texts[i].IsStyled) {
                    chart.Block(texts[i], textX, labelY![i] - (labelFont.LineHeight / 2), color: (chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb, leftAligned: true);
                    labelBottom = MathF.Max(labelBottom, labelY[i] - (labelFont.LineHeight / 2) + texts[i].Size.Y);
                }
                else if (HasLook) {
                    float y = labelY![i];
                    foreach ((string text, float width) in texts[i].Lines) {
                        chart.Put(text, labelFont, textX, y, width, (chart.Options.Theme?.Text ?? PixelScene.Foreground).Rgb);
                        labelBottom = MathF.Max(labelBottom, y + (labelFont.LineHeight / 2));
                        y += labelFont.LineHeight;
                    }
                }
                else if (chosen is null || chosen[i]) {
                    // In a crowded drawing a name can be on many ribbons, which together are too strong for it.
                    if (chosen is not null)
                        chart.Scene.FillRectangle(new(textX - 2, LabelMiddle(i) - (texts[i].Size.Y / 2) + 1), new(textX + texts[i].Size.X + 2, LabelMiddle(i) + (texts[i].Size.Y / 2) - 1), 2, new RgbaColor(PixelScene.Backdrop, 170));
                    chart.Block(texts[i], textX, LabelMiddle(i) - (texts[i].Size.Y / 2));
                }
            }
        }
        void Choose() {
            int[] largestFirst = new int[count];
            for (int i = 0; i < count; i++)
                largestFirst[i] = i;
            Array.Sort(largestFirst, (a, b) => ranks[a] != ranks[b] ? ranks[a] - ranks[b] : Total(b) != Total(a) ? Total(b).CompareTo(Total(a)) : a - b);
            var taken = new List<float>();
            for (int k = 0; k < count; k++) {
                int i = largestFirst[k];
                if (k == 0 || ranks[i] != ranks[largestFirst[k - 1]])
                    taken.Clear();
                float middle = LabelMiddle(i);
                bool free = named;
                foreach (float other in taken)
                    free &= MathF.Abs(other - middle) >= chart.Line;
                if (free) {
                    chosen![i] = true;
                    taken.Add(middle);
                }
                else if (Places[i].Length > 0) {
                    canvas.OmittedNames++;
                }
            }
        }

        // The page's colour behind a label that a bar of the next column leaves too faint to read; the bands are half as strong.
        for (int i = 0; HasLook && named && i < count; i++) {
            float textX = TextX(i), textTop = labelY![i] - (labelFont.LineHeight / 2);
            if (OverFaintBar(ranks[i], textX, textTop, texts[i].Size))
                chart.Fill(textX - 2, textTop, texts[i].Size.X + 4, texts[i].Size.Y, chart.Options.Theme!.Background.Rgb, 150, 2);
        }
        t_labelSteps = labelSteps;
        canvas.Finish(margin + columns[^1] + bar + (named ? gap : 0) + widths[^1] + margin, top + height + margin);
        if (lead > 0 || trail > 0)
            chart.Resize(MathF.Ceiling(lead + room.X + trail), chart.Size.Y);
        labelBottom = MathF.Max(labelBottom, above > 0 ? top + height : 0);
        if (labelBottom > chart.Size.Y)
            chart.Resize(chart.Size.X, MathF.Ceiling(labelBottom));

        float TextX(int i) {
            float x = margin + columns[ranks[i]];
            // The side is the one the room was made for, whatever the plot moved right for it.
            bool before = Look is { OutlinedLabels: true } ? ranks[i] < central : HasLook ? x - lead >= room.X / 2 : ranks[i] == layers - 1;
            return HasLook && layers > 1 && before
                ? (HasLook ? x - gap - texts[i].Size.X : MathF.Max(margin, x - gap - texts[i].Size.X))
                : x + bar + gap;
        }

        // Whether a bar under a label has less than 3:1 contrast with its letters.
        bool OverFaintBar(int rank, float x, float y, Vector2 size) {
            if (chart.Options.Theme is not { } theme)
                return false;
            // The label starts beside its own bar and runs over the columns next to it, on one side.
            int step = margin + columns[rank] < x ? 1 : -1;
            for (int column = rank + step; column >= 0 && column < layers; column += step) {
                float left = margin + columns[column];
                if (step > 0 ? left >= x + size.X : left + bar <= x)
                    break;
                if (step > 0 ? left + bar <= x : left >= x + size.X)
                    continue;
                labelSteps += counts[column];
                foreach (int i in order.AsSpan(columnEnd[column] - counts[column], counts[column])) {
                    float high = MathF.Max(1, (float)(Total(i) / maximum * scale)), nodeTop = NodeTop(i, high);
                    if (nodeTop < y + size.Y - 2 && nodeTop + high > y + 2 && PixelChart.ContrastRatio(theme.Text.Rgb, Color(i)) < 3)
                        return true;
                }
            }
            return false;
        }

        // d3 can put an empty node on the plot's foot; its hairline stays inside the plot.
        float NodeTop(int i, float size) {
            return HasLook ? MathF.Min((float)ys[i], top + height - size) : (float)ys[i];
        }

        float Slot(int i) {
            float size = (float)(Total(i) / maximum * scale);
            return MathF.Max(size, named && chosen is null ? texts[i].Size.Y : 0);
        }

        // A host's label beside the middle of its place, inside the plot.
        float LabelMiddle(int i) {
            float half = texts[i].Size.Y / 2;
            return Math.Clamp((float)(ys[i] + (Total(i) / maximum * scale / 2)), top + half, MathF.Max(top + half, top + height - half));
        }
        // Faint enough for a name on it.
        RgbaColor Tint(int place) {
            return new(Color(place), MarkStyle.ReadableAlpha(Color(place), chart.Options.Theme, 100));
        }

        int Color(int i) {
            return colors is not null ? colors[i]
                    : HasLook ? SankeyColors[i % SankeyColors.Length] : chart.Mark(Palette.ChartColors[i % Palette.ChartColors.Length]).Ink;
        }
    }

    /// <summary>
    /// The outline of a link as Mermaid 13 strokes it (d3's <c>sankeyLinkHorizontal</c>): a band <paramref name="half"/> to each side of a
    /// curve that leaves and arrives level, as wide on its slope as at its ends. The upper edge goes from left to right, the lower one back.
    /// </summary>
    private static void Ribbon(Span<Vector2> points, Vector2 from, Vector2 to, float half) {
        int last = (points.Length / 2) - 1;
        float middle = (from.X + to.X) / 2;
        bool folds = false;
        for (int i = 0; i <= last; i++) {
            float t = i / (float)last, u = 1 - t;
            var center = new Vector2((u * u * u * from.X) + (3 * u * t * middle) + (t * t * t * to.X), Between.Lerp(from.Y, to.Y, t * t * (3 - (2 * t))));
            var along = new Vector2(3 * (middle - from.X) * ((u * u) + (t * t)), 6 * u * t * (to.Y - from.Y));
            float length = along.Length();
            Vector2 aside = length > 0 ? new Vector2(along.Y, -along.X) * (half / length) : new(0, -half);
            points[i] = center + aside;
            points[^(i + 1)] = center - aside;
            folds |= i > 0 && (points[i].X < points[i - 1].X || points[^(i + 1)].X < points[^i].X);
        }
        if (!folds)
            return;
        // A band wider than its bend is round folds over itself on the inner side: there its edge is the outermost one at each place.
        var edges = new Buffer128<Vector2>();
        Span<Vector2> copy = edges[..points.Length];
        points.CopyTo(copy);
        for (int i = 0; i <= last; i++) {
            float x = Between.Lerp(from.X, to.X, i / (float)last), upper = float.MaxValue, lower = float.MinValue;
            for (int k = 0; k < last; k++) {
                if (Crosses(copy[k], copy[k + 1], x, out float y))
                    upper = MathF.Min(upper, y);
                if (Crosses(copy[^(k + 1)], copy[^(k + 2)], x, out y))
                    lower = MathF.Max(lower, y);
            }
            points[i] = new(x, upper < float.MaxValue ? upper : copy[i].Y);
            points[^(i + 1)] = new(x, lower > float.MinValue ? lower : copy[^(i + 1)].Y);
        }

        static bool Crosses(Vector2 a, Vector2 b, float x, out float y) {
            y = 0;
            if (x < MathF.Min(a.X, b.X) || x > MathF.Max(a.X, b.X))
                return false;
            y = b.X == a.X ? a.Y : a.Y + ((b.Y - a.Y) * ((x - a.X) / (b.X - a.X)));
            return true;
        }
    }
}
