using static Diagramma.Rendering.Palette;

namespace Diagramma.Mermaid.Diagrams.Git;

/// <summary>
/// The git graph as text, as Mermaid 13 writes it (diagram-gitgraph's ascii.ts and ascii/rails.ts): the commits numbered along the
/// time axis, each a mark on its branch's lane (<c>● ○ ◆ ◎ ★</c>: normal, reverse, highlight, merge, cherry-pick), a rail from
/// each parent to its commit, and under the drawing a key of the lanes (where the graph runs down or up) and of the commits: the
/// number, the id, the tags in brackets, and what a merge or a cherry-pick joins. A commit's mark and a branch's name keep the
/// branch's colour.
/// </summary>
internal static partial class GitLayout {
    /// <summary>The rails through a cell: its arms, and whether more than one parent's rail passes.</summary>
    private struct Ink {
        internal int Arms, Path;
        internal bool Shared;
    }

    private static bool Draw(MermaidDocument document, List<Branch> branches, List<Commit> commits, string direction, string? title, int width, out TextScene? scene) {
        scene = null;
        TextDrops.Accessibility(document);
        int[] lanes = LaneOrder(branches);
        bool horizontal = direction is not ("TB" or "BT"), upward = direction == "BT";
        // Mermaid's lane spacing: a row for each line of the name and one between in a graph that runs right, else a column for
        // the widest lane number and one between.
        int digits = Digits(commits.Count), nameWidth = 0;
        int[] laneRows = new int[lanes.Length + 1];
        for (int lane = 0; lane < lanes.Length; lane++) {
            Branch branch = branches[lanes[lane]];
            branch.Lane = lane;
            int lines = 0;
            foreach (Range line in branch.Name.AsSpan().Split('\n')) {
                nameWidth = Math.Max(nameWidth, TerminalCells.Measure(branch.Name.AsSpan()[line]));
                lines++;
            }
            laneRows[lane + 1] = laneRows[lane] + (horizontal ? Math.Max(2, lines + 1) : Digits(lanes.Length) + 1);
        }
        int step = Math.Max(digits + 1, 3), timeEnd = 2 + (Math.Max(0, commits.Count - 1) * step);
        // The commit numbers' row and the one under it; a graph with no commit that runs right has neither (Mermaid trims them).
        int head = horizontal && commits.Count == 0 ? 0 : 2;

        // The rails: a commit after its parent on the same lane is joined along the lane; any other leaves its parent one cell on,
        // runs along the first free track under the lanes, and comes in one cell before the commit.
        var rails = new Dictionary<(int X, int Y), Ink>();
        var trackEnds = new List<int>();
        long work = 0;
        int right = 0, bottom = 0;
        Span<(int X, int Y)> points = stackalloc (int X, int Y)[6];
        for (int child = 0; child < commits.Count; child++) {
            Commit commit = commits[child];
            int second = commit.Second >= 0 ? commit.Second : commit.Cherry;
            for (int k = 0; k < 2; k++) {
                int parent = k == 0 ? commit.First : second;
                // A commit that is its own parent draws nothing, a parent named twice one rail.
                if (parent < 0 || parent == child || (k == 1 && parent == commit.First))
                    continue;
                int from = Time(parent), to = Time(child);
                int source = laneRows[branches[commits[parent].Branch].Lane], lane = laneRows[branches[commit.Branch].Lane];
                int count = 2;
                if (source == lane && parent + 1 == child) {
                    (points[0], points[1]) = (Project(from, source), Project(to, lane));
                }
                else {
                    // A replaced id can put the parent after the commit.
                    int start = Math.Min(from, to), slot = 0;
                    while (slot < trackEnds.Count && trackEnds[slot] >= start)
                        slot++;
                    if (slot == trackEnds.Count)
                        trackEnds.Add(0);
                    trackEnds[slot] = Math.Max(from, to);
                    int track = laneRows[^1] + slot;
                    points[0] = Project(from, source);
                    points[1] = Project(from + 1, source);
                    points[2] = Project(from + 1, track);
                    points[3] = Project(to - 1, track);
                    points[4] = Project(to - 1, lane);
                    points[5] = Project(to, lane);
                    count = 6;
                }
                for (int i = 0; i < count; i++) {
                    (right, bottom) = (Math.Max(right, points[i].X + 1), Math.Max(bottom, points[i].Y + 1));
                    if (i > 0)
                        work += Math.Abs(points[i].X - points[i - 1].X) + Math.Abs(points[i].Y - points[i - 1].Y);
                }
                // Mermaid's cell work limit.
                if (Math.Max(work, (long)right * bottom) > CellSketch.MaxCells)
                    return document.Fail(default, DiagnosticCode.DrawingTooLarge);
                for (int i = 1; i < count; i++) {
                    (int x, int y) = points[i - 1];
                    int dx = Math.Sign(points[i].X - x), dy = Math.Sign(points[i].Y - y);
                    int way = dx > 0 ? CellSketch.Right : dx < 0 ? CellSketch.Left : dy > 0 ? CellSketch.Down : CellSketch.Up;
                    while (x != points[i].X || y != points[i].Y) {
                        Arm(x, y, way, parent);
                        (x, y) = (x + dx, y + dy);
                        Arm(x, y, (way + 2) % 4, parent);
                    }
                }
            }
        }

        string ascii = Sketch(true).Write();
        return Sketch(false).Arrange(document, ascii, out scene);

        int Time(int index) {
            return 2 + (index * step);
        }

        (int X, int Y) Project(int time, int lane) {
            return horizontal ? (nameWidth + 1 + time, head + lane) : (digits + 2 + lane, 2 + (upward ? timeEnd + 2 - time : time));
        }

        void Arm(int x, int y, int way, int path) {
            ref Ink ink = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(rails, (x, y), out bool exists);
            if (!exists)
                ink.Path = path;
            ink.Shared |= ink.Path != path;
            ink.Arms |= CellSketch.Arm(way);
        }

        CellSketch Sketch(bool plain) {
            var sketch = new CellSketch(plain);
            foreach (KeyValuePair<(int X, int Y), Ink> cell in rails) {
                // Two parents' rails cross without joining.
                char glyph = cell.Value.Arms == 0x55 && cell.Value.Shared ? plain ? '#' : '╪' : CellSketch.GlyphFor(cell.Value.Arms, plain);
                sketch.Put(cell.Key.X, cell.Key.Y, glyph == '\0' ? plain ? '-' : '─' : glyph);
            }
            Span<char> number = stackalloc char[11];
            for (int lane = 0; lane < lanes.Length; lane++) {
                (int x, int y) = Project(0, laneRows[lane]);
                var color = TextColor.Of(ChartColors[lane % ChartColors.Length]);
                if (horizontal) {
                    sketch.Text(0, y, branches[lanes[lane]].Name, color);
                }
                else {
                    (lane + 1).TryFormat(number, out int length, default, CultureInfo.InvariantCulture);
                    sketch.Text(x, 0, number[..length], color);
                }
            }
            for (int i = 0; i < commits.Count; i++) {
                Commit commit = commits[i];
                (int x, int y) = Project(Time(i), laneRows[branches[commit.Branch].Lane]);
                (i + 1).TryFormat(number, out int length, default, CultureInfo.InvariantCulture);
                sketch.Text(horizontal ? x : 0, horizontal ? 0 : y, number[..length]);
                sketch.Mark(x, y, Symbol(commit, plain), TextColor.Of(ChartColors[branches[commit.Branch].Lane % ChartColors.Length]));
            }
            int row = sketch.Rows + 1;
            if (!horizontal) {
                for (int lane = 0; lane < lanes.Length; lane++) {
                    // A name of more than one line continues at the first column.
                    string name = branches[lanes[lane]].Name;
                    (lane + 1).TryFormat(number, out int length, default, CultureInfo.InvariantCulture);
                    sketch.Text(0, row, string.Concat("Lane ", number[..length], "  ", name));
                    row += name.AsSpan().Count('\n') + 1;
                }
            }
            for (int i = 0; i < commits.Count; i++, row++) {
                Commit commit = commits[i];
                (i + 1).TryFormat(number, out int length, default, CultureInfo.InvariantCulture);
                int x = sketch.Text(sketch.Text(0, row, number[..length]) + 2, row, commit.Id);
                if (commit.Tags is { } tags) {
                    for (int tag = 0; tag < tags.Count; tag++) {
                        x = sketch.Text(x, row, " [");
                        x = sketch.Text(x, row, tags[tag]);
                        x = sketch.Text(x, row, "]");
                    }
                }
                if (commit.Second >= 0) {
                    x = sketch.Text(x, row, "  merge ");
                    x = sketch.Text(x, row, commits[commit.First].Id);
                    x = sketch.Text(x, row, " + ");
                    sketch.Text(x, row, commits[commit.Second].Id);
                }
                else if (commit.Cherry >= 0) {
                    x = sketch.Text(x, row, "  pick ");
                    x = sketch.Text(x, row, commits[commit.Cherry].Id);
                    x = sketch.Text(x, row, " onto ");
                    sketch.Text(x, row, commits[commit.First].Id);
                }
            }
            sketch.Heading(title, width);
            return sketch;
        }
    }

    /// <summary>A commit's mark: a merge is drawn as its <c>type:</c> when it has one.</summary>
    private static char Symbol(Commit commit, bool plain) {
        int kind = commit.Second >= 0 && !commit.Typed ? 3 : commit.Cherry >= 0 ? 4 : (int)commit.Type;
        return (plain ? "oO*MP" : "●○◆◎★")[kind];
    }

    private static int Digits(int value) {
        int digits = 1;
        for (; value >= 10; value /= 10)
            digits++;
        return digits;
    }
}
