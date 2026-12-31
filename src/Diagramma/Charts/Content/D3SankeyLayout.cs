namespace Diagramma.Charts.Content;

/// <summary>
/// d3-sankey 0.12.3's node breadths, as Mermaid 13 ports them (diagram-sankey layout/d3-sankey.ts:217-455): each column
/// stacked and spread, then <see cref="Iterations"/> passes that move each node toward its links, right to left and left to
/// right, by <c>alpha = 0.99^i</c>, each followed by a collision pass that sorts the column by its top again. Each node keeps
/// its links in index ranges of two arrays, sorted in place as d3 sorts its link lists, so a pass allocates nothing. d3 sorts
/// the whole list of each neighbour of a node it moves; here a list that was in order before the move only has that node's own
/// links moved in it, which gives the same order for a small part of the work.
/// </summary>
internal static class D3SankeyLayout {
    /// <summary>Relaxation passes (metrics.ts <c>iterations</c>).</summary>
    private const int Iterations = 6;
    /// <summary>Each pass moves a node <c>Decay^i</c> of the way to its ideal place (metrics.ts <c>decay</c>).</summary>
    private const double Decay = 0.99;
    /// <summary>A collision pushes a node only when it overlaps by more than this (metrics.ts <c>collision</c>).</summary>
    private const double Collision = 1e-6;

    /// <summary>The links and nodes the last layout of this thread looked at, for the test that holds it to the size of its input.</summary>
    [ThreadStatic] internal static long t_steps;

    /// <summary>
    /// Places nodes <paramref name="count"/> in their <paramref name="layers"/> between <paramref name="top"/> and
    /// <paramref name="bottom"/>: each node's top and bottom, and each link's top edge at its source and at its target.
    /// </summary>
    /// <returns>The px per unit of value (d3's <c>ky</c>).</returns>
    internal static double Lay(int count, int layers, int[] ranks, IList<ChartFlow> flows, double[] values, double top, double bottom,
        double padding, double[] y0, double[] y1, double[] linkTop, double[] linkBottom) {
        int links = flows.Count;
        // Each node's outgoing and incoming links, in flow order (computeNodeLinks).
        int[] outStart = new int[count + 1], inStart = new int[count + 1], outLinks = new int[links], inLinks = new int[links];
        for (int flowIndex = 0; flowIndex < flows.Count; flowIndex++) {
            ChartFlow flow = flows[flowIndex];
            outStart[flow.From + 1]++;
            inStart[flow.To + 1]++;
        }
        for (int i = 0; i < count; i++) {
            outStart[i + 1] += outStart[i];
            inStart[i + 1] += inStart[i];
        }
        int[] outNext = (int[])outStart.Clone(), inNext = (int[])inStart.Clone(), from = new int[links], to = new int[links];
        // Where each link stands in the two lists, its value, and its width once the scale is known.
        int[] outAt = new int[links], inAt = new int[links];
        double[] amounts = new double[links], widths = new double[links];
        for (int f = 0; f < links; f++) {
            (from[f], to[f], amounts[f]) = flows[f];
            outLinks[outAt[f] = outNext[from[f]]++] = f;
            inLinks[inAt[f] = inNext[to[f]]++] = f;
        }
        // The nodes whose list may be out of order by more than the node just moved.
        bool[] outStale = new bool[count], inStale = new bool[count];
        Array.Fill(outStale, true);
        Array.Fill(inStale, true);
        int[]? spare = null;
        long steps = 0;
        // Columns, each in node order (computeNodeLayers).
        int[] columnStart = new int[layers + 1], column = new int[count], columnNext = new int[layers];
        for (int i = 0; i < count; i++)
            columnStart[ranks[i] + 1]++;
        for (int c = 0; c < layers; c++)
            columnStart[c + 1] += columnStart[c];
        Array.Copy(columnStart, columnNext, layers);
        for (int i = 0; i < count; i++)
            column[columnNext[ranks[i]]++] = i;
        int most = 0;
        for (int c = 0; c < layers; c++)
            most = Math.Max(most, columnStart[c + 1] - columnStart[c]);
        double py = Math.Min(padding, (bottom - top) / (most - 1));
        if (double.IsNaN(py))
            py = padding;

        // initializeNodeBreadths: the scale that fits the fullest column, each column stacked from the top, then spread.
        double ky = double.PositiveInfinity;
        for (int c = 0; c < layers; c++) {
            double sum = 0;
            for (int k = columnStart[c]; k < columnStart[c + 1]; k++)
                sum += values[column[k]];
            double fit = (bottom - top - ((columnStart[c + 1] - columnStart[c] - 1) * py)) / sum;
            if (fit < ky)
                ky = fit;
        }
        if (!(ky < double.PositiveInfinity))
            ky = 0;
        for (int f = 0; f < links; f++)
            widths[f] = amounts[f] * ky;
        for (int c = 0; c < layers; c++) {
            double y = top;
            int length = columnStart[c + 1] - columnStart[c];
            for (int k = columnStart[c]; k < columnStart[c + 1]; k++) {
                int node = column[k];
                y0[node] = y;
                y1[node] = y + (values[node] * ky);
                y = y1[node] + py;
            }
            y = (bottom - y + py) / (length + 1);
            for (int k = 0; k < length; k++) {
                int node = column[columnStart[c] + k];
                y0[node] += y * (k + 1);
                y1[node] += y * (k + 1);
            }
            for (int k = columnStart[c]; k < columnStart[c + 1]; k++) {
                int node = column[k];
                SortByTarget(node);
                SortBySource(node);
                outStale[node] = inStale[node] = true;
            }
        }
        for (int i = 0; i < Iterations; i++) {
            double alpha = Math.Pow(Decay, i), beta = Math.Max(1 - alpha, (i + 1) / (double)Iterations);
            // relaxRightToLeft: each node toward its outgoing links.
            for (int c = layers - 2; c >= 0; c--) {
                for (int k = columnStart[c]; k < columnStart[c + 1]; k++) {
                    int source = column[k];
                    double y = 0, w = 0;
                    for (int l = outStart[source]; l < outStart[source + 1]; l++) {
                        int link = outLinks[l], target = to[link];
                        double v = amounts[link] * (ranks[target] - ranks[source]);
                        y += SourceTop(source, target) * v;
                        w += v;
                    }
                    Relax(source, y, w, alpha);
                }
                ResolveCollisions(columnStart[c], columnStart[c + 1], beta);
            }
            // relaxLeftToRight: each node toward its incoming links.
            for (int c = 1; c < layers; c++) {
                for (int k = columnStart[c]; k < columnStart[c + 1]; k++) {
                    int target = column[k];
                    double y = 0, w = 0;
                    for (int l = inStart[target]; l < inStart[target + 1]; l++) {
                        int link = inLinks[l], source = from[link];
                        double v = amounts[link] * (ranks[target] - ranks[source]);
                        y += TargetTop(source, target) * v;
                        w += v;
                    }
                    Relax(target, y, w, alpha);
                }
                ResolveCollisions(columnStart[c], columnStart[c + 1], beta);
            }
        }
        // computeLinkBreadths: each node's links stacked in the order its lists were last sorted.
        for (int node = 0; node < count; node++) {
            double down = y0[node], up = y0[node];
            for (int l = outStart[node]; l < outStart[node + 1]; l++) {
                linkTop[outLinks[l]] = down;
                down += widths[outLinks[l]];
            }
            for (int l = inStart[node]; l < inStart[node + 1]; l++) {
                linkBottom[inLinks[l]] = up;
                up += widths[inLinks[l]];
            }
        }
        t_steps = steps;
        return ky;

        // targetTop: the target top that makes the link from source ideal.
        double TargetTop(int source, int target) {
            double y = y0[source] - ((outStart[source + 1] - outStart[source] - 1) * py / 2);
            foreach (int link in outLinks.AsSpan(outStart[source]..outStart[source + 1])) {
                steps++;
                if (to[link] == target)
                    break;
                y += widths[link] + py;
            }
            foreach (int link in inLinks.AsSpan(inStart[target]..inStart[target + 1])) {
                steps++;
                if (from[link] == source)
                    break;
                y -= widths[link];
            }
            return y;
        }

        // sourceTop: the source top that makes the link to target ideal.
        double SourceTop(int source, int target) {
            double y = y0[target] - ((inStart[target + 1] - inStart[target] - 1) * py / 2);
            foreach (int link in inLinks.AsSpan(inStart[target]..inStart[target + 1])) {
                steps++;
                if (from[link] == source)
                    break;
                y += widths[link] + py;
            }
            foreach (int link in outLinks.AsSpan(outStart[source]..outStart[source + 1])) {
                steps++;
                if (to[link] == target)
                    break;
                y -= widths[link];
            }
            return y;
        }

        void Relax(int node, double y, double w, double alpha) {
            if (!(w > 0))
                return;
            double d = ((y / w) - y0[node]) * alpha;
            y0[node] += d;
            y1[node] += d;
            // reorderNodeLinks: a list in order but for this node's links has them moved, up from the first or down from the last,
            // so that links side by side keep the order of their indexes.
            int step = d > 0 ? -1 : 1, first = inStart[node], end = inStart[node + 1];
            for (int l = d > 0 ? end - 1 : first; l >= first && l < end; l += step) {
                int source = from[inLinks[l]];
                if (outStale[source])
                    SortByTarget(source);
                else
                    Slide(inLinks[l], outLinks, outAt, to, outStart[source], outStart[source + 1]);
            }
            first = outStart[node];
            end = outStart[node + 1];
            for (int l = d > 0 ? end - 1 : first; l >= first && l < end; l += step) {
                int target = to[outLinks[l]];
                if (inStale[target])
                    SortBySource(target);
                else
                    Slide(outLinks[l], inLinks, inAt, from, inStart[target], inStart[target + 1]);
            }
        }

        // Moves one link of a list to its place among the others, which are in order.
        void Slide(int link, int[] list, int[] at, int[] ends, int low, int high) {
            int k = at[link];
            double y = y0[ends[link]];
            steps++;
            for (; k > low && Before(y, link, y0[ends[list[k - 1]]], list[k - 1]); k--, steps++)
                at[list[k] = list[k - 1]] = k;
            for (; k + 1 < high && Before(y0[ends[list[k + 1]]], list[k + 1], y, link); k++, steps++)
                at[list[k] = list[k + 1]] = k;
            at[list[k] = link] = k;
        }

        // resolveCollisions, the column sorted by top first (stable, as Array.prototype.sort is).
        void ResolveCollisions(int first, int end, double alpha) {
            if (end <= first)
                return;
            steps += AdaptiveOrder.Sort(column.AsSpan(first..end), y0, [], false, ref spare);
            int middle = first + ((end - first) >> 1), subject = column[middle];
            bool pushed = BottomToTop(first, y0[subject] - py, middle - 1, alpha);
            pushed |= TopToBottom(end, y1[subject] + py, middle + 1, alpha);
            pushed |= BottomToTop(first, bottom, end - 1, alpha);
            pushed |= TopToBottom(end, top, first, alpha);
            if (!pushed)
                return;
            // The lists these nodes are in are sorted again when a neighbour next moves, as d3 leaves them until then.
            foreach (int node in column.AsSpan(first..end)) {
                foreach (int link in inLinks.AsSpan(inStart[node]..inStart[node + 1]))
                    outStale[from[link]] = true;
                foreach (int link in outLinks.AsSpan(outStart[node]..outStart[node + 1]))
                    inStale[to[link]] = true;
                steps += inStart[node + 1] - inStart[node] + outStart[node + 1] - outStart[node] + 4;
            }
        }

        bool TopToBottom(int end, double y, int at, double alpha) {
            bool pushed = false;
            for (; at < end; at++) {
                int node = column[at];
                double d = (y - y0[node]) * alpha;
                if (d > Collision) {
                    y0[node] += d;
                    y1[node] += d;
                    pushed = true;
                }
                y = y1[node] + py;
            }
            return pushed;
        }

        bool BottomToTop(int first, double y, int at, double alpha) {
            bool pushed = false;
            for (; at >= first; at--) {
                int node = column[at];
                double d = (y1[node] - y) * alpha;
                if (d > Collision) {
                    y0[node] -= d;
                    y1[node] -= d;
                    pushed = true;
                }
                y = y0[node] - py;
            }
            return pushed;
        }

        // ascendingTargetBreadth and ascendingSourceBreadth: by the other end's top, then by link index.
        void SortByTarget(int node) {
            int first = outStart[node], end = outStart[node + 1];
            steps += AdaptiveOrder.Sort(outLinks.AsSpan(first..end), y0, to, true, ref spare);
            for (int k = first; k < end; k++)
                outAt[outLinks[k]] = k;
            outStale[node] = false;
        }

        void SortBySource(int node) {
            int first = inStart[node], end = inStart[node + 1];
            steps += AdaptiveOrder.Sort(inLinks.AsSpan(first..end), y0, from, true, ref spare);
            for (int k = first; k < end; k++)
                inAt[inLinks[k]] = k;
            inStale[node] = false;
        }

        static bool Before(double y, int link, double otherY, int other) {
            return y < otherY || (y == otherY && link < other);
        }
    }
}
