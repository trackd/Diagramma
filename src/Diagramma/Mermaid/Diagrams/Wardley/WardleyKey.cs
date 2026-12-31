namespace Diagramma.Mermaid.Diagrams.Wardley;

/// <summary>
/// The wardley map as text, as Mermaid 13 writes it (diagram-wardley's ascii.ts and ascii/positions.ts): a plot 12 rows high with
/// a numbered key for each mark (a component, an evolution's destination, an annotation, a note, an accelerator) in the cell its
/// place rounds to, marks in one cell sharing a number (<c>4.1</c>, <c>4.2</c>); links drawn as a line across then down with a
/// head where it ends, evolutions dotted; then the stages, a row per mark with its place and kind, a row per link, evolution and
/// pipeline, and a note when two links cross. The pixel label offsets are dropped (<c>ASCII_DROPPED</c>).
/// </summary>
internal static class WardleyKey {
    /// <summary>The plot's rows; a mark at visibility 0 is on the last.</summary>
    private const int Rows = 12;

    private sealed class Item(string id, string[] label, double x, double y, string kind) {
        internal readonly string Id = id;
        internal string[] Label = label;
        /// <summary>The label with its blanks as written, by which a link finds the item.</summary>
        internal string Name = string.Empty;
        internal double X = x, Y = y;
        internal string Kind = kind;
        internal bool Offset;
        internal SourceSpan Span;
        // Its key, and the cell of its group.
        internal string Key = string.Empty;
        internal Group? Group;
    }

    private sealed class Group(int x, int y, string key) {
        internal readonly int X = x, Y = y;
        internal readonly string Key = key;
        internal readonly List<Item> Items = [];
    }

    private readonly record struct Link(string Source, string Target, bool Dashed, WardleyFlow Flow, string[]? Label);

    internal static bool Arrange(MermaidDocument document, int width, string? caption, out TextScene? scene) {
        scene = null;
        if (document.HasErrors)
            return false;
        string? title = null;
        var stages = new List<(string Name, double? Boundary)>();
        bool evolution = false;
        var anchors = new List<WardleyComponent>();
        var components = new List<WardleyComponent>();
        var pipelines = new List<WardleyPipeline>();
        var links = new List<WardleyLink>();
        var evolves = new List<WardleyEvolve>();
        var marks = new List<WardleyMark>();
        var labels = new TextDrops.Labels(document, ThemeReader.MarkdownAlwaysOn(document));
        for (int row = 1; row < document.NodeCount; row++) {
            var node = new SyntaxNode(document, row);
            switch (document.Row(row).Kind) {
                case SyntaxKind.Title:
                    labels.Check(node.Span, new Title(node).Text);
                    title = LabelMarkup.Decode(document, null, new Title(node).Text);
                    break;
                case SyntaxKind.WardleyEvolution:
                    stages.Clear();
                    evolution = true;
                    break;
                case SyntaxKind.WardleyStage: {
                    var stage = new WardleyStage(node);
                    string written = WardleyLayout.StageLabel(document, stage, out bool quoted);
                    labels.Check(stage.NameSpan, written, quoted);
                    stages.Add((LabelMarkup.Decode(document, null, written, quoted: quoted), stage.Boundary));
                    break;
                }
                case SyntaxKind.WardleyComponent: {
                    var component = new WardleyComponent(node);
                    if (component.Kind == WardleyComponentKind.Anchor)
                        anchors.Add(component);
                    else if (component.Kind == WardleyComponentKind.Component)
                        components.Add(component);
                    break;
                }
                case SyntaxKind.WardleyPipeline:
                    pipelines.Add(new WardleyPipeline(node));
                    break;
                case SyntaxKind.WardleyLink:
                    links.Add(new WardleyLink(node));
                    break;
                case SyntaxKind.WardleyEvolve:
                    evolves.Add(new WardleyEvolve(node));
                    break;
                case SyntaxKind.WardleyMark:
                    marks.Add(new WardleyMark(node));
                    break;
            }
        }
        if (string.IsNullOrWhiteSpace(title))
            title = string.IsNullOrWhiteSpace(caption) ? null : caption;

        // Mermaid 13's nodes (parser/normalise.ts): the anchors, then the components, then each pipeline's components, a repeated id
        // merged into the first place it took.
        var nodes = new List<Item>();
        var byId = new Dictionary<string, Item>(StringComparer.Ordinal);
        foreach (WardleyComponent component in anchors)
            Add(Component(component, "anchor"));
        foreach (WardleyComponent component in components)
            Add(Component(component, "component"));
        var parents = new Dictionary<string, string>(StringComparer.Ordinal);
        var lists = new List<(string Parent, List<string> Children)>();
        foreach (WardleyPipeline pipeline in pipelines) {
            string parent = Name(pipeline.Name);
            if (!byId.TryGetValue(parent, out Item? owner))
                return document.Fail(pipeline.NameSpan, DiagnosticCode.InvalidIdentifier);
            int at = lists.FindIndex(list => list.Parent == parent);
            var children = new List<string>();
            if (at < 0)
                lists.Add((parent, children));
            else
                lists[at] = (parent, children);
            foreach (WardleyComponent component in pipeline.Components) {
                string label = WardleyLayout.Text(component.Name, fold: false);
                labels.Check(component.NameSpan, component.Name, component.NameForm == TextForm.Quoted);
                var child = new Item(string.Concat(parent, "_", label), Lines(WardleyLayout.Shown(document, null, component.Name, component.NameForm)), component.Evolution, owner.Y, "pipeline-component") {
                    Name = string.Join('\n', Lines(label)),
                    Offset = component.LabelOffset.HasValue,
                    Span = component.Node.Span,
                };
                Add(child);
                children.Add(child.Id);
            }
        }
        foreach ((string parent, List<string> children) in lists) {
            foreach (string child in children)
                parents.TryAdd(child, parent);
        }
        if (!WardleyLayout.WithinLimits(document, MermaidLimits.MaxNodes, int.MaxValue, host: false))
            return false;

        // The marks: the nodes, each evolution's destination, the annotations, the notes, the accelerators and deaccelerators.
        var items = new List<Item>(nodes);
        var trends = new List<(Item Node, Item Destination)>();
        foreach (WardleyEvolve evolve in evolves) {
            string name = Name(evolve.Name);
            if (!byId.TryGetValue(name, out Item? node))
                continue;
            int earlier = trends.FindIndex(trend => trend.Node == node);
            var destination = new Item(string.Empty, Lines(SyntaxReader.Folded(name)), evolve.Target, node.Y, "evolution destination");
            if (earlier >= 0)
                trends[earlier] = (node, destination);
            else
                trends.Add((node, destination));
        }
        foreach ((_, Item destination) in trends)
            items.Add(destination);
        foreach (WardleyMarkKind kind in (ReadOnlySpan<WardleyMarkKind>)[WardleyMarkKind.Annotation, WardleyMarkKind.Note, WardleyMarkKind.Accelerator, WardleyMarkKind.Deaccelerator]) {
            foreach (WardleyMark mark in marks) {
                if (mark.Kind != kind)
                    continue;
                string name = kind switch {
                    WardleyMarkKind.Annotation => string.Concat("annotation ", mark.Number.ToString(CultureInfo.InvariantCulture)),
                    WardleyMarkKind.Note => "note",
                    WardleyMarkKind.Accelerator => "accelerator",
                    _ => "deaccelerator",
                };
                labels.Check(mark.TextSpan, mark.Text, mark.TextForm == TextForm.Quoted);
                items.Add(new Item(string.Empty, Lines(WardleyLayout.Shown(document, null, mark.Text, mark.TextForm)), mark.Evolution, mark.Visibility, name));
            }
        }

        // A pipeline's component lifts it above its box, so it is at no other mark's place.
        var moved = new HashSet<string>(StringComparer.Ordinal);
        foreach ((string parent, List<string> children) in lists) {
            if (children.Count > 0)
                moved.Add(parent);
        }
        var drawn = new List<Link>();
        foreach (WardleyLink link in links) {
            string source = Resolve(link.From), target = Resolve(link.To);
            if (!byId.TryGetValue(source, out Item? a) || !byId.TryGetValue(target, out Item? b))
                continue;
            string[]? label = link.HasLabel && LabelMarkup.Decode(document, null, link.Label) is { Length: > 0 } text ? Lines(text) : null;
            if (label is not null)
                labels.Check(link.LabelSpan, link.Label);
            // Mermaid's layout draws no link to itself, from a pipeline's component to the pipeline, or between two marks at one place;
            // the text still lists a component's link to its own pipeline.
            bool child = parents.TryGetValue(source, out string? pipeline) && pipeline == target;
            bool laid = source != target && !child && (moved.Contains(source) || moved.Contains(target) || a.X != b.X || a.Y != b.Y);
            if (laid || child)
                drawn.Add(new Link(source, target, link.IsDashed, link.Flow, label));
        }

        foreach (Item node in nodes) {
            if (node.Offset) {
                TextDrops.Warn(document, node.Span, "pixel label offsets");
                break;
            }
        }
        TextDrops.Accessibility(document);
        labels.Finish();
        if (stages.Count == 0 || !evolution)
            stages = [("Genesis", null), ("Custom Built", null), ("Product", null), ("Commodity", null)];
        string[]? heading = title is null ? null : Lines(title);
        int columns = Math.Max(8, Math.Min(52, width));
        List<Group> groups = GroupMarks(items, columns, (heading?.Length ?? 0) + 1);
        var plot = new Plot(heading, stages, groups, byId, trends, drawn, lists, columns);
        string ascii = plot.Draw(ascii: true).Write();
        return plot.Draw(ascii: false).Arrange(document, ascii, out scene);

        Item Component(WardleyComponent component, string kind) {
            string text = WardleyLayout.Text(component.Name, fold: false);
            labels.Check(component.NameSpan, component.Name, component.NameForm == TextForm.Quoted);
            string id = component.Name.Contains("<br", StringComparison.OrdinalIgnoreCase) ? WardleyLayout.Id(component.Name) : text;
            string strategy = component.Strategy switch {
                WardleyStrategy.Build => ", build",
                WardleyStrategy.Buy => ", buy",
                WardleyStrategy.Outsource => ", outsource",
                WardleyStrategy.Market => ", market",
                _ => string.Empty,
            };
            return new Item(id, Lines(WardleyLayout.Shown(document, null, component.Name, component.NameForm)), component.Evolution, component.Visibility, string.Concat(kind, strategy, component.HasInertia ? ", inertia" : string.Empty)) {
                Name = string.Join('\n', Lines(text)),
                Offset = component.LabelOffset.HasValue,
                Span = component.Node.Span,
            };
        }

        // Mermaid's `addNode`: a node with an id taken keeps the first one's place in the order, with the new one's values.
        void Add(Item item) {
            if (byId.TryGetValue(item.Id, out Item? earlier)) {
                (earlier.Label, earlier.Name, earlier.X, earlier.Y, earlier.Kind) = (item.Label, item.Name, item.X, item.Y, item.Kind);
                earlier.Offset |= item.Offset;
                return;
            }
            byId[item.Id] = item;
            nodes.Add(item);
        }

        // Mermaid's `resolveNodeId`: the id if a node has it, else the first node with that label, else the name.
        string Resolve(ReadOnlySpan<char> written) {
            string name = Name(written);
            if (byId.ContainsKey(name))
                return name;
            foreach (Item node in nodes) {
                if (node.Name == name)
                    return node.Id;
            }
            return name;
        }
    }

    /// <summary>A name as written in a link, an evolve or a pipeline, as the pixel layout reads it (its escapes, references and breaks).</summary>
    private static string Name(ReadOnlySpan<char> written) {
        written = written.Trim();
        if (written.Contains("<br", StringComparison.OrdinalIgnoreCase))
            return WardleyLayout.Id(written);
        if (written.IndexOfAny('&', '#', '<') >= 0 || written.IndexOf('\\') >= 0 || (written.Length >= 2 && written[0] is '"' or '`') || written.StartsWith("fa:fa-"))
            return WardleyLayout.Text(written, fold: false);
        return written.ToString();
    }

    private static string[] Lines(string text) => [.. TextDrops.Lines(text)];

    private static int Widest(string[] lines) {
        int widest = 0;
        foreach (string line in lines)
            widest = Math.Max(widest, TerminalCells.Measure(line));
        return widest;
    }

    /// <summary>JavaScript's <c>Math.round</c>: half up.</summary>
    private static int Round(double value) => (int)Math.Floor(value + 0.5);

    /// <summary>
    /// Mermaid's <c>groupMarks</c>: each mark in its cell, columns a key's width apart; the marks of one cell one group, numbered in
    /// the order the groups are first met, a mark of a group of more than one keyed by its place in it.
    /// </summary>
    private static List<Group> GroupMarks(List<Item> items, int width, int top) {
        var groups = new List<Group>();
        var at = new Dictionary<(int, int), Group>();
        int stride = 1 + items.Count.ToString(CultureInfo.InvariantCulture).Length;
        int slots = Math.Max(1, (width - stride - 2) / stride);
        foreach (Item item in items) {
            int x = 2 + (stride * Round(slots * item.X / 100));
            int y = top + Round(Rows * (1 - (item.Y / 100)));
            if (!at.TryGetValue((x, y), out Group? group)) {
                group = new Group(x, y, (groups.Count + 1).ToString(CultureInfo.InvariantCulture));
                at.Add((x, y), group);
                groups.Add(group);
            }
            group.Items.Add(item);
            item.Group = group;
        }
        foreach (Group group in groups) {
            for (int i = 0; i < group.Items.Count; i++)
                group.Items[i].Key = group.Items.Count == 1 ? group.Key : string.Concat(group.Key, ".", (i + 1).ToString(CultureInfo.InvariantCulture));
        }
        return groups;
    }

    private sealed class Plot(string[]? title, List<(string Name, double? Boundary)> stages, List<Group> groups, Dictionary<string, Item> byId, List<(Item Node, Item Destination)> trends, List<Link> links, List<(string Parent, List<string> Children)> pipelines, int width) {
        private CellSketch _sketch = null!;
        private readonly List<(int X, int Y)> _crossings = [];

        internal CellSketch Draw(bool ascii) {
            _sketch = new CellSketch(ascii);
            _crossings.Clear();
            int top = (title?.Length ?? 0) + 1, bottom = top + Rows;
            if (title is not null)
                Label(0, 0, title);
            Axes(top, bottom);
            int row = bottom + 2;
            row += Label(0, row, ["Evolution"]);
            Span<char> number = stackalloc char[64];
            bool custom = stages.TrueForAll(static stage => stage.Boundary.HasValue);
            double previous = 0;
            for (int i = 0; i < stages.Count; i++) {
                double from, to;
                if (custom) {
                    (from, to) = (previous, Math.Clamp(stages[i].Boundary!.Value, 0, 1));
                    previous = to;
                }
                else {
                    double share = 1.0 / stages.Count;
                    (from, to) = (i * share, (i + 1) * share);
                }
                string span = string.Concat(Percent(from, number), "%-", Percent(to, number), "%  ");
                _sketch.Text(0, row, span);
                row += Label(span.Length, row, Lines(stages[i].Name));
            }
            foreach (Group group in groups) {
                foreach (Item item in group.Items) {
                    string at = string.Concat(item.Key, "  [", Number(item.Y, number), ", ", Number(item.X, number), "]  ");
                    _sketch.Text(0, row, at);
                    int height = Label(at.Length, row, item.Label);
                    _sketch.Text(at.Length + Widest(item.Label) + 2, row, string.Concat("(", item.Kind, ")"));
                    row += height;
                }
            }
            foreach (Link link in links) {
                Item a = byId[link.Source], b = byId[link.Target];
                Path(a.Group!, b.Group!, link.Dashed);
                Heads(a.Group!, b.Group!, link.Flow);
                string mark = link.Flow switch {
                    WardleyFlow.Forward => "+>",
                    WardleyFlow.Backward => "+<",
                    WardleyFlow.Both => "+<>",
                    _ => link.Dashed ? "-.->" : "->",
                };
                string text = string.Concat(a.Key, " ", mark, " ", b.Key);
                _sketch.Text(0, row, text);
                row += link.Label is { } label ? Label(TerminalCells.Measure(text) + 2, row, label) : 1;
            }
            foreach ((Item node, Item destination) in trends) {
                Path(node.Group!, destination.Group!, dashed: true);
                Arrow(node.Group!, destination.Group!, horizontal: true);
                _sketch.Text(0, row++, string.Concat("Evolve ", node.Key, " -> ", destination.Key));
            }
            foreach ((string parent, List<string> children) in pipelines) {
                StringBuilder line = new StringBuilder("Pipeline ").Append(byId[parent].Key).Append("  ");
                bool first = true;
                foreach (string id in children) {
                    if (!byId.TryGetValue(id, out Item? child))
                        continue;
                    if (!first)
                        line.Append(", ");
                    first = false;
                    line.Append(child.Key).Append(' ').AppendJoin(' ', child.Label);
                }
                _sketch.Text(0, row++, line.ToString());
            }
            foreach (Group group in groups)
                _sketch.Text(group.X, group.Y, group.Key);
            char cross = ascii ? 'x' : '╪';
            foreach ((int x, int y) in _crossings) {
                if (_sketch.At(x, y) == cross) {
                    _sketch.Text(0, row++, string.Concat(cross.ToString(), "  Crossing (separate links)"));
                    break;
                }
            }
            return _sketch;
        }

        private int Label(int x, int y, string[] lines) {
            for (int i = 0; i < lines.Length; i++)
                _sketch.Text(x, y + i, lines[i]);
            return Math.Max(1, lines.Length);
        }

        private void Axes(int top, int bottom) {
            bool ascii = _sketch.Ascii;
            Label(0, top - 1, ["Visibility"]);
            for (int y = top; y <= bottom; y++)
                _sketch.Put(0, y, ascii ? '|' : '│');
            _sketch.Put(0, bottom + 1, ascii ? '+' : '└');
            for (int x = 1; x < width - 1; x++)
                _sketch.Put(x, bottom + 1, ascii ? '-' : '─');
            _sketch.Put(width - 1, bottom + 1, ascii ? '>' : '►');
        }

        /// <summary>Mermaid's stage span, a share of the axis as a percentage to two places.</summary>
        private static string Percent(double share, Span<char> number) {
            double value = Math.Round(share * 10000, MidpointRounding.AwayFromZero) / 100;
            return number[..JavaScriptNumber.Write(value, number)].ToString();
        }

        /// <summary>A mark's place as Mermaid writes it: the number to 15 significant digits.</summary>
        private static string Number(double value, Span<char> number) {
            double rounded = double.Parse(value.ToString("G15", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
            return number[..JavaScriptNumber.Write(rounded, number)].ToString();
        }

        /// <summary>One cell of a route: across another route's line it is a crossing, never a junction of the two.</summary>
        private void Route(int x, int y, char glyph, bool across) {
            bool ascii = _sketch.Ascii;
            char cross = ascii ? 'x' : '╪';
            char previous = _sketch.At(x, y);
            // Across, a vertical line is crossed; down, a horizontal one; solid or dotted, in this charset.
            bool line = across ? previous == (ascii ? '|' : '│') || previous == (ascii ? ':' : '┆')
                : previous == (ascii ? '-' : '─') || previous == (ascii ? '.' : '┄');
            if (previous == cross || line) {
                _sketch.Put(x, y, cross);
                if (previous != cross)
                    _crossings.Add((x, y));
            }
            else {
                _sketch.Draw(x, y, glyph);
            }
        }

        /// <summary>A route from <paramref name="a"/> across to <paramref name="b"/>'s column, then down or up to it.</summary>
        private void Path(Group a, Group b, bool dashed) {
            bool ascii = _sketch.Ascii;
            char across = dashed ? ascii ? '.' : '┄' : ascii ? '-' : '─';
            char down = dashed ? ascii ? ':' : '┆' : ascii ? '|' : '│';
            for (int x = Math.Min(a.X, b.X) + 1; x < Math.Max(a.X, b.X); x++)
                Route(x, a.Y, across, true);
            for (int y = Math.Min(a.Y, b.Y) + 1; y < Math.Max(a.Y, b.Y); y++)
                Route(b.X, y, down, false);
            if (a.X != b.X && a.Y != b.Y) {
                char turn = ascii ? '+' : a.Y < b.Y ? a.X < b.X ? '┐' : '┌' : a.X < b.X ? '┘' : '└';
                _sketch.Draw(b.X, a.Y, turn);
            }
        }

        /// <summary>A head in the cell next to where a route ends, pointing the way its last stretch runs.</summary>
        private void Arrow(Group from, Group to, bool horizontal) {
            bool ascii = _sketch.Ascii;
            int dx = Math.Sign(to.X - from.X), dy = Math.Sign(to.Y - from.Y);
            if (horizontal && dx != 0)
                _sketch.Put(dx > 0 ? to.X - 1 : to.X + to.Key.Length, to.Y, dx > 0 ? ascii ? '>' : '►' : ascii ? '<' : '◄');
            else if (dy != 0)
                _sketch.Put(to.X, to.Y - dy, dy > 0 ? ascii ? 'v' : '▼' : ascii ? '^' : '▲');
        }

        private void Heads(Group a, Group b, WardleyFlow flow) {
            if (flow != WardleyFlow.Backward)
                Arrow(a, b, a.Y == b.Y);
            if (flow is WardleyFlow.Backward or WardleyFlow.Both)
                Arrow(b, a, a.X != b.X);
        }
    }
}
