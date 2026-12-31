namespace Diagramma.Mermaid.Diagrams.EventModeling;

/// <summary>
/// The event model's text output, as Mermaid 13 draws it (diagram-eventmodeling's ascii.ts): one box a frame, stacked top to bottom in
/// source order with a blank line between, each holding <c>id keyword name</c>, its lane's label and its data lines; and the relations
/// on rails at the left, a rail a source that is still live (a free rail is taken again after its last target), each leaving its
/// source's box by a <c>┌──┤</c> on the box's first line and entering each target's box by <c>├──►┤</c>, dotted for a relation the
/// model infers, crossing the rails it passes over with <c>╪</c>.
/// </summary>
internal static class EventModelingCells {
    private readonly record struct Relation(int Source, int Target, bool Inferred);

    internal static bool Arrange(MermaidDocument document, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        var dataBlocks = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (EventModelingDataBlock block in document.Descendants<EventModelingDataBlock>()) {
            foreach (EventModelingData data in block.Data) {
                dataBlocks.TryAdd(block.GetNameText(), data.GetValueText());
                break;
            }
        }
        var frames = new List<EventModelingFrame>();
        var labels = new List<List<string>>();
        var lanes = new List<(int Band, string? Space)>();
        var laneOf = new List<int>();
        var byId = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (EventModelingFrame frame in document.Descendants<EventModelingFrame>()) {
            ReadOnlySpan<char> name = frame.Name;
            if (!EventModelingParser.IsPlainName(name))
                name = frame.GetNameText().AsSpan();
            int dot = name.IndexOf('.');
            bool qualified = dot >= 0 && !name[(dot + 1)..].Contains('.');
            string? space = qualified ? name[..dot].ToString() : null;
            int band = frame.Kind switch {
                EventModelingKind.Ui or EventModelingKind.Processor => 0,
                EventModelingKind.Command or EventModelingKind.ReadModel => 1,
                _ => 2,
            };
            int lane = lanes.IndexOf((band, space));
            if (lane < 0) {
                lane = lanes.Count;
                lanes.Add((band, space));
            }
            string id = frame.GetIdText();
            var lines = new List<string> {
                string.Concat(id, " ", frame.GetKindKeywordText(), " ", name.ToString()),
                space is null ? band switch { 0 => "UI/Automation", 1 => "Command/Read Model", _ => "Events" }
                    : (band switch { 0 => "UI/A: ", 1 => "C/RM: ", _ => "Stream: " }) + space,
            };
            string? content = null;
            ReadOnlySpan<char> reference = frame.DataReference;
            if (reference.Contains("%%{", StringComparison.Ordinal))
                reference = frame.GetDataReferenceText().AsSpan();
            if (frame.HasDataReference && dataBlocks.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(reference, out string? referenced)) {
                content = referenced;
            }
            else {
                foreach (EventModelingData inline in frame.InlineData) {
                    content = inline.GetValueText();
                    break;
                }
            }
            if (!string.IsNullOrEmpty(content))
                DataLines(content, lines);
            byId.TryAdd(id, frames.Count);
            frames.Add(frame);
            labels.Add(lines);
            laneOf.Add(lane);
        }
        CellText.DroppedAccessibility(document);
        if (frames.Count == 0)
            return document.FailEmpty();
        List<Relation> relations = Relate(frames, laneOf, byId);

        // Each source's last target, and a rail for each source while it is live.
        int count = frames.Count;
        int[] last = new int[count], rails = new int[count];
        int[] incoming = new int[count];
        Array.Fill(last, -1);
        foreach (Relation relation in relations) {
            incoming[relation.Target]++;
            last[relation.Source] = Math.Max(last[relation.Source], relation.Target);
        }
        var active = new List<int>();
        for (int i = 0; i < count; i++) {
            if (last[i] < 0) {
                rails[i] = -1;
                continue;
            }
            int free = active.FindIndex(end => end < i);
            int slot = free < 0 ? active.Count : free;
            if (slot == active.Count)
                active.Add(last[i]);
            else
                active[slot] = last[i];
            rails[i] = slot;
        }
        int pitch = GraphLayout.t_roomy ? 3 : 2;
        int left = active.Count > 0 ? (active.Count * pitch) + 1 : 0;
        int[] tops = new int[count], heights = new int[count], widths = new int[count];
        int y = 0;
        for (int i = 0; i < count; i++) {
            int widest = 0;
            foreach (string line in labels[i])
                widest = Math.Max(widest, TerminalCells.Measure(line));
            (tops[i], heights[i], widths[i]) = (y, Math.Max(labels[i].Count, 1 + incoming[i]) + 2, widest + 4);
            y += heights[i] + 1;
        }
        int height = y - 1;
        char[,] grid = new char[height, left + 1];
        for (int row = 0; row < height; row++) {
            for (int column = 0; column <= left; column++)
                grid[row, column] = ' ';
        }
        // Each relation's row on its target: from the box's third line down, one a relation.
        int[] ends = new int[relations.Count], bottoms = new int[count];
        int[] taken = new int[count];
        for (int k = 0; k < relations.Count; k++) {
            int target = relations[k].Target;
            ends[k] = tops[target] + 2 + taken[target]++;
            bottoms[relations[k].Source] = Math.Max(bottoms[relations[k].Source], ends[k]);
        }
        for (int source = 0; source < count; source++) {
            if (rails[source] < 0)
                continue;
            int x = rails[source] * pitch;
            for (int row = tops[source] + 2; row < bottoms[source]; row++)
                grid[row, x] = '│';
        }
        for (int source = 0; source < count; source++) {
            if (rails[source] < 0)
                continue;
            int x = rails[source] * pitch, row = tops[source] + 1;
            grid[row, x] = '┌';
            Tap(grid, x, left, row, leaving: true, inferred: false);
        }
        for (int k = 0; k < relations.Count; k++) {
            Relation relation = relations[k];
            int row = ends[k], x = rails[relation.Source] * pitch;
            grid[row, x] = row == bottoms[relation.Source] ? '└' : '├';
            Tap(grid, x, left, row, leaving: false, relation.Inferred);
        }

        List<CellText.Item> items = CellText.Begin();
        if (left > 0) {
            char[] line = new char[left + 1];
            for (int row = 0; row < height; row++) {
                for (int column = 0; column <= left; column++)
                    line[column] = grid[row, column];
                ReadOnlySpan<char> drawn = line.AsSpan().TrimEnd(' ');
                if (!drawn.IsEmpty)
                    CellText.Glyphs(items, 0, row, drawn.ToString());
            }
        }
        for (int i = 0; i < count; i++) {
            int top = tops[i], width = widths[i], bottom = top + heights[i] - 1;
            string rule = new('─', width - 2);
            CellText.Glyphs(items, left + 1, top, rule + "┐");
            CellText.Glyphs(items, left + 1, bottom, rule + "┘");
            CellText.Glyphs(items, left, bottom, "└");
            if (grid[top, left] == ' ')
                CellText.Glyphs(items, left, top, "┌");
            for (int row = top + 1; row < bottom; row++) {
                if (grid[row, left] == ' ')
                    CellText.Glyphs(items, left, row, "│");
                CellText.Glyphs(items, left + width - 1, row, "│");
            }
            for (int line = 0; line < labels[i].Count; line++)
                CellText.Label(items, left + 2, top + 1 + line, labels[i][line].TrimEnd(' '));
            CellText.Shape(items, left, top, width, heights[i], frames[i].GetIdText());
        }
        foreach (Relation relation in relations)
            CellText.Link(items, relation.Source, relation.Target, directed: true);
        return CellText.Build(items, document.SourceMemory, outlineGlyphs: false, out scene) || document.FailOnce(default, DiagnosticCode.DrawingTooLarge);
    }

    /// <summary>
    /// A line from a rail at <paramref name="from"/> to the boxes' left side at <paramref name="to"/>: a tee on the side, an arrowhead
    /// before it into a box, and <c>╪</c> where it crosses another rail.
    /// </summary>
    private static void Tap(char[,] grid, int from, int to, int row, bool leaving, bool inferred) {
        for (int x = from + 1; x < to; x++)
            grid[row, x] = grid[row, x] == '│' ? '╪' : inferred ? '┄' : '─';
        grid[row, to] = '┤';
        if (!leaving)
            grid[row, to - 1] = '►';
    }

    /// <summary>
    /// The relations, as the SVG draws them: each frame's sources that come before it, else (unless it resets) the box before its run
    /// on the lane, which is inferred.
    /// </summary>
    private static List<Relation> Relate(List<EventModelingFrame> frames, List<int> laneOf, Dictionary<string, int> byId) {
        var relations = new List<Relation>();
        var sources = new List<int>();
        int runStart = 0;
        for (int target = 0; target < frames.Count; target++) {
            if (target > 0 && laneOf[target - 1] != laneOf[target])
                runStart = target;
            sources.Clear();
            bool written = false;
            foreach (EventModelingSource source in frames[target].Sources) {
                written = true;
                ReadOnlySpan<char> id = source.Id;
                if (id.Contains("%%{", StringComparison.Ordinal))
                    id = source.GetIdText().AsSpan();
                if (byId.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(id, out int index) && index <= target && !sources.Contains(index))
                    sources.Add(index);
            }
            if (!written && !frames[target].IsReset && runStart > 0)
                relations.Add(new(runStart - 1, target, Inferred: true));
            sources.Sort();
            foreach (int source in sources)
                relations.Add(new(source, target, Inferred: false));
        }
        return relations;
    }

    /// <summary>
    /// The data as Mermaid 13 writes it in a box: each source line with its leading blanks (a tab to the next stop of four), a blank line
    /// kept, a carriage return starting a line.
    /// </summary>
    private static void DataLines(string content, List<string> lines) {
        foreach (Range range in content.AsSpan().Split('\n')) {
            foreach (Range part in content.AsSpan()[range].Split('\r')) {
                ReadOnlySpan<char> line = content.AsSpan()[range][part];
                if (line.Contains('\t')) {
                    var expanded = new StringBuilder(line.Length + 8);
                    foreach (char c in line) {
                        if (c == '\t')
                            expanded.Append(' ', 4 - (expanded.Length % 4));
                        else
                            expanded.Append(c);
                    }
                    lines.Add(expanded.ToString());
                }
                else {
                    lines.Add(line.ToString());
                }
            }
        }
    }
}
