using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Mermaid;

/// <summary>Builds a Sankey diagram: flows between nodes, each as wide as its value. Start with <see cref="MermaidDiagram.Sankey"/>.</summary>
/// <remarks>
/// There is no call for a node: naming one in a flow adds it, and the same name is the same node. A misspelled name is so a node of
/// its own, which the drawing shows.
/// </remarks>
/// <example><code>
/// var energy = MermaidDiagram.Sankey()
///     .Flow("Sun", "House", 6)
///     .Flow("Grid", "House", 9);
/// Console.WriteLine(energy.ToMermaid());
/// </code></example>
public sealed class SankeyBuilder : MermaidBuilder {
    private static readonly SourceSyntax s_syntax = new(namesAreIds: false);

    // The flows from each node, to find a circle: the index of its first one, and of the next one after each; -1 for none.
    private readonly Dictionary<string, int> _nodes = new(StringComparer.Ordinal);
    private readonly List<int> _first = [], _seen = [], _open = [];
    private readonly List<(int To, int Next)> _flows = [];
    private int _search;

    internal SankeyBuilder() : base("sankey\n", s_syntax) { }

    /// <summary>Adds a flow, and its nodes if they are new.</summary>
    /// <param name="from">The node it leaves.</param>
    /// <param name="to">The node it reaches.</param>
    /// <param name="value">Its width: zero or more.</param>
    /// <exception cref="ArgumentException">The flow would close a circle, which Mermaid cannot draw.</exception>
    public SankeyBuilder Flow(string from, string to, double value) {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), value, $"The value from '{ControlText.Visible(from)}' to '{ControlText.Visible(to)}' must be a finite number, zero or more.");
        int source = Node(from), target = Node(to);
        if (Reaches(target, source))
            throw new ArgumentException($"A flow from '{ControlText.Visible(from)}' to '{ControlText.Visible(to)}' would close a circle, which a Sankey diagram cannot have.", nameof(to));
        _flows.Add((target, _first[source]));
        _first[source] = _flows.Count - 1;
        SourceText output = Source.Elements;
        SourceWriter.Field(output, from);
        output.Write(',');
        SourceWriter.Field(output, to);
        output.Write(',');
        SourceWriter.Number(output, value);
        output.Write('\n');
        return this;
    }

    /// <summary>Adds a flow for each item.</summary>
    /// <param name="items">The items.</param>
    /// <param name="from">The node an item's flow leaves.</param>
    /// <param name="to">The node it reaches.</param>
    /// <param name="value">Its width, of any number type.</param>
    public SankeyBuilder Flows<T, TValue>(IEnumerable<T> items, Func<T, string> from, Func<T, string> to, Func<T, TValue> value) where TValue : INumber<TValue> {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        ArgumentNullException.ThrowIfNull(value);
        foreach (T item in items)
            Flow(from(item), to(item), double.CreateChecked(value(item)));
        return this;
    }

    private protected override string? Incomplete => _flows.Count > 0 ? null : "The diagram has no flows. Add them with Flow.";

    private protected override void Start() {
        _nodes.Clear();
        _first.Clear();
        _seen.Clear();
        _flows.Clear();
        _search = 0;
    }

    private int Node(string name) {
        string key = string.IsNullOrWhiteSpace(name) ? " " : SourceWriter.Key(name, lineBreak: '\n');
        if (!_nodes.TryGetValue(key, out int node)) {
            node = _first.Count;
            _nodes.Add(key, node);
            _first.Add(-1);
            _seen.Add(0);
        }
        return node;
    }

    /// <summary>Whether flows lead from one node to another, or the two are the same.</summary>
    private bool Reaches(int from, int to) {
        if (from == to)
            return true;
        if (_first[from] < 0)
            return false;
        Span<int> seen = CollectionsMarshal.AsSpan(_seen);
        _search++;
        _open.Clear();
        _open.Add(from);
        while (_open.Count > 0) {
            int node = _open[^1];
            _open.RemoveAt(_open.Count - 1);
            for (int flow = _first[node]; flow >= 0; flow = _flows[flow].Next) {
                int next = _flows[flow].To;
                if (next == to)
                    return true;
                if (seen[next] == _search)
                    continue;
                seen[next] = _search;
                _open.Add(next);
            }
        }
        return false;
    }
}
