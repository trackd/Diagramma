using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.PowerShell.Sources;

/// <summary>Builds a diagram of objects as rows: what each parameter means depends on the type of diagram.</summary>
internal sealed class Rows {
    private static readonly Dictionary<DiagramType, string[]> s_uses = new() {
        [DiagramType.Flowchart] = ["Name", "Label", "From", "To", "Group"],
        [DiagramType.Swimlane] = ["Name", "Label", "From", "To", "Group"],
        [DiagramType.StateDiagram] = ["Name", "Label", "From", "To", "Group"],
        [DiagramType.ClassDiagram] = ["Name", "Label", "From", "To", "Group"],
        [DiagramType.EntityDiagram] = ["Name", "Label", "From", "To"],
        [DiagramType.Sequence] = ["Name", "Label", "From", "To"],
        [DiagramType.Sankey] = ["From", "To", "Value"],
        [DiagramType.PieChart] = ["Name", "Value"],
        [DiagramType.XyChart] = ["Name", "Value"],
        [DiagramType.Treemap] = ["Name", "Value", "Group"],
        [DiagramType.Timeline] = ["Name", "Label", "Group"],
        [DiagramType.Gantt] = ["Name", "Label", "Start", "Finish", "Group"],
        [DiagramType.Kanban] = ["Name", "Label", "Group"],
        [DiagramType.Mindmap] = ["Name", "Label", "Group"],
        [DiagramType.TreeView] = ["Name", "Label", "Group"],
    };

    private readonly Action<PSObject, Action> _each;
    private readonly Action<string> _say;
    private readonly Selector _name, _label, _from, _to, _value, _group, _start, _finish;

    /// <param name="given">What was given for each parameter.</param>
    /// <param name="each">Runs the work for one object and reports what is wrong with it.</param>
    /// <param name="say">Tells what was used that nobody asked for.</param>
    internal Rows(IReadOnlyDictionary<string, object?> given, Action<PSObject, Action> each, Action<string> say) {
        _each = each;
        _say = say;
        _name = Selector.From("Name", given.GetValueOrDefault("Name"), "Name");
        _label = Selector.From("Label", given.GetValueOrDefault("Label"), "Label");
        _from = Selector.From("From", given.GetValueOrDefault("From"), "From");
        _to = Selector.From("To", given.GetValueOrDefault("To"), "To");
        _value = Selector.From("Value", given.GetValueOrDefault("Value"), "Value", "Count");
        _group = Selector.From("Group", given.GetValueOrDefault("Group"));
        _start = Selector.From("Start", given.GetValueOrDefault("Start"), "Start");
        _finish = Selector.From("Finish", given.GetValueOrDefault("Finish"), "Finish");
    }

    internal static bool Supports(DiagramType type) => s_uses.ContainsKey(type);

    /// <summary>Throws for a type without a mapping, and for a parameter that means nothing for the type.</summary>
    internal static void Check(DiagramType type, IEnumerable<string> given) {
        if (!s_uses.TryGetValue(type, out string[]? uses))
            throw new SettingException("MapNotSupported", $"Objects cannot be laid out as a diagram of the type {type} by themselves; use -Process to build it. These can: {string.Join(", ", s_uses.Keys)}.", type);
        if (given.FirstOrDefault(name => !uses.Contains(name)) is { } other)
            throw new SettingException("ParameterNotUsed", $"-{other} means nothing for a diagram of the type {type}. It uses {string.Join(", ", uses.Select(name => "-" + name))}.", other);
    }

    /// <summary>The names that were asked for and that no object has.</summary>
    internal IEnumerable<string> NotFound => new[] { _name, _label, _from, _to, _value, _group, _start, _finish }
        .Where(selector => selector.IsMistyped).Select(selector => $"No object has the property '{Names.Clean(selector.Asked)}' that -{selector.Parameter} names.");

    internal void Fill(MermaidBuilder builder, DiagramType type, IReadOnlyList<PSObject> items) {
        switch (builder) {
            case FlowchartBuilder flowchart:
                Graph(items,
                    (into, name, label) => _ = label is null ? into.Node(name) : into.Node(name, label), flowchart, group => flowchart.InSubgraph(group),
                    (from, to, label) => _ = label is null ? flowchart.Edge(from, to) : flowchart.Edge(from, to, label));
                break;
            case StateDiagramBuilder states:
                Graph(items, (into, name, label) => into.State(name, label), states, group => states.InComposite(group), (from, to, label) => states.Transition(from, to, label));
                break;
            case ClassDiagramBuilder classes:
                Graph(items, (into, name, label) => into.Class(name, label), classes, group => classes.InNamespace(group), (from, to, label) => classes.Relation(from, to, label));
                break;
            case EntityDiagramBuilder entities:
                Graph(items, (into, name, _) => into.Entity(name), entities, _ => entities, (from, to, label) => entities.OneToMany(from, to, label ?? ""));
                break;
            case SequenceBuilder sequence:
                Graph(items, (into, name, label) => into.Participant(name, label), sequence, _ => sequence, (from, to, label) => sequence.Message(from, to, label ?? ""));
                break;
            case SankeyBuilder sankey:
                foreach (PSObject item in items)
                    _each(item, () => sankey.Flow(_from.Required(item), _to.Required(item), _value.Number(item)));
                break;
            case PieChartBuilder pie:
                foreach (PSObject item in items)
                    _each(item, () => pie.Slice(NameOf(item), _value.Number(item)));
                break;
            case XyChartBuilder chart:
                var bars = new List<(string Name, double Value)>();
                foreach (PSObject item in items)
                    _each(item, () => bars.Add((NameOf(item), _value.Number(item))));
                chart.XAxis("", [.. bars.Select(bar => bar.Name)]).Bar("", [.. bars.Select(bar => bar.Value)]);
                break;
            case TreemapBuilder treemap:
                Groups(items, treemap, group => treemap.InGroup(group), (into, item) => into.Leaf(NameOf(item), _value.Number(item)));
                break;
            case TimelineBuilder timeline:
                Groups(items, timeline, group => timeline.InSection(group), (into, item) => into.Period(NameOf(item), (string[])[.. _label.Texts(item)]));
                break;
            case GanttBuilder gantt:
                var tasks = new Unique();
                Groups(items, gantt, group => gantt.InSection(group), (into, item) => Task(into, item, tasks));
                break;
            case KanbanBuilder kanban:
                var cards = new Unique();
                Groups(items, null, group => kanban.InColumn(group), (into, item) => {
                    string name = NameOf(item);
                    string id = cards.Of(name);
                    string? label = _label.Text(item) ?? (id == name ? null : name);
                    _ = (into ?? throw _group.Missing()).Card(id, label);
                });
                break;
            case MindmapBuilder mindmap:
                Tree(items, mindmap, (into, node) => into.InTopic(node.Label ?? node.Name));
                break;
            case TreeViewBuilder tree:
                Tree(items, tree, (into, node) => into.InEntry(node.Name, node.Label));
                break;
            default:
                throw new SettingException("MapNotSupported", $"Objects cannot be laid out as a diagram of the type {type}.", type);
        }
    }

    // A string or a number is its own name.
    private string NameOf(PSObject item) => TryName(item) ?? throw _name.Missing();

    private string? TryName(PSObject item) => _name.Text(item) is { Length: > 0 } name ? name
        : !_name.IsGiven && item.BaseObject is string or IConvertible and not PSCustomObject ? Selector.ToText(item) is { Length: > 0 } own ? own : null : null;

    private delegate void AddNode<T>(T into, string name, string? label);

    /// <summary>Elements by name, each in its group, and links between them. An element that only a link names is made for it.</summary>
    private void Graph<T>(IReadOnlyList<PSObject> items, AddNode<T> node, T root, Func<string, T> open, Action<string, string, string?> link) where T : class {
        var known = new Dictionary<string, (string? Label, string? Group)>(StringComparer.Ordinal);
        var order = new List<string>();
        var links = new List<(PSObject Item, string From, string To, string? Label)>();
        Relations? relations = _from.IsGiven || _to.IsGiven || _group.IsGiven ? null : Relations.Of(items);
        if (relations is not null)
            _say(relations.Said);
        foreach (PSObject item in items) {
            _each(item, () => {
                string? name = TryName(item), from = _from.Text(item), label = _label.Text(item), group = _group.Text(item);
                string[] to = relations?.To is { } needed ? [.. needed(item)] : [.. _to.Texts(item)];
                if (relations?.Key?.Invoke(item) is { } key) {
                    // Two can have one name, but not one number.
                    Add(key, string.IsNullOrEmpty(label) ? name : label, null);
                    if (relations.From!(item) is { } above)
                        links.Add((item, above, key, null));
                    return;
                }
                from = string.IsNullOrEmpty(from) ? name : from;
                if (name is null && (from is null || to.Length == 0))
                    throw from is null ? _name.Missing() : _to.Missing();
                // With a link of its own, the label is the link's.
                bool isLink = to.Length > 0;
                if (name is not null)
                    Add(name, isLink ? null : label, group);
                foreach (string end in to) {
                    Add(from!, null, null);
                    Add(end, null, null);
                    links.Add((item, from!, end, label));
                }
            });
        }
        foreach (IGrouping<string, string> group in order.GroupBy(name => known[name].Group ?? "", StringComparer.Ordinal)) {
            T into = group.Key.Length == 0 ? root : open(group.Key);
            foreach (string name in group)
                node(into, name, known[name].Label);
        }
        foreach ((PSObject item, string from, string to, string? label) in links)
            _each(item, () => link(from, to, string.IsNullOrEmpty(label) ? null : label));

        void Add(string name, string? label, string? group) {
            label = string.IsNullOrEmpty(label) ? null : label;
            group = string.IsNullOrEmpty(group) ? null : group;
            if (known.TryGetValue(name, out (string? Label, string? Group) old))
                known[name] = (old.Label ?? label, old.Group ?? group);
            else {
                known.Add(name, (label, group));
                order.Add(name);
            }
        }
    }

    /// <summary>Objects under the heading of their group, the groups in the order in which they come.</summary>
    private void Groups<T>(IReadOnlyList<PSObject> items, T root, Func<string, T> open, Action<T, PSObject> add) {
        var grouped = new List<(string Group, PSObject Item)>();
        foreach (PSObject item in items)
            _each(item, () => grouped.Add((_group.Text(item) ?? "", item)));
        foreach (IGrouping<string, (string Group, PSObject Item)> group in grouped.GroupBy(row => row.Group, StringComparer.Ordinal).OrderBy(group => group.Key.Length > 0)) {
            T into = group.Key.Length == 0 ? root : open(group.Key);
            foreach ((_, PSObject item) in group)
                _each(item, () => add(into, item));
        }
    }

    private void Task(GanttBuilder into, PSObject item, Unique tasks) {
        string name = NameOf(item), label = _label.Text(item) is { Length: > 0 } text ? text : name;
        DateTime start = _start.Time(item);
        object finish = _finish.Of(item) ?? throw _finish.Missing();
        if (finish is TimeSpan length)
            into.Task(tasks.Of(name), label, start, length);
        else
            into.Task(tasks.Of(name), label, start, _finish.Time(item));
    }

    private sealed record Node(string Name, string? Label, string? Parent) {
        internal List<Node> Children { get; } = [];
    }

    /// <summary>Objects below the one that their group names; one whose group no object has is at the top.</summary>
    private void Tree<T>(IReadOnlyList<PSObject> items, T root, Func<T, Node, T> open) {
        var nodes = new List<Node>();
        var byName = new Dictionary<string, Node>(StringComparer.Ordinal);
        foreach (PSObject item in items) {
            _each(item, () => {
                string? group = _group.Text(item);
                var node = new Node(NameOf(item), _label.Text(item) is { Length: > 0 } label ? label : null, string.IsNullOrEmpty(group) ? null : group);
                nodes.Add(node);
                byName.TryAdd(node.Name, node);
            });
        }
        var top = new List<Node>();
        foreach (Node node in nodes) {
            if (node.Parent is null)
                top.Add(node);
            else if (byName.TryGetValue(node.Parent, out Node? parent))
                parent.Children.Add(node);
            else {
                // A group that only its members name.
                parent = new Node(node.Parent, null, null);
                byName.Add(node.Parent, parent);
                parent.Children.Add(node);
                top.Add(parent);
            }
        }
        var seen = new HashSet<Node>();
        var pending = new Stack<(T Into, Node Node)>();
        for (int i = top.Count - 1; i >= 0; i--)
            pending.Push((root, top[i]));
        while (pending.TryPop(out (T Into, Node Node) next)) {
            seen.Add(next.Node);
            T into = open(next.Into, next.Node);
            for (int i = next.Node.Children.Count - 1; i >= 0; i--)
                pending.Push((into, next.Node.Children[i]));
        }
        if (nodes.Find(node => !seen.Contains(node)) is { } lost)
            throw new SettingException("GroupsInCircle", $"'{Names.Clean(lost.Name)}' is below itself: the groups go in a circle.");
    }

    /// <summary>Gives a name that is there already a number, for diagrams where a name stands for one thing.</summary>
    private sealed class Unique {
        private readonly HashSet<string> _taken = new(StringComparer.Ordinal);

        internal string Of(string name) {
            string free = name;
            for (int i = 2; !_taken.Add(free); i++)
                free = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{name} {i}");
            return free;
        }
    }
}
