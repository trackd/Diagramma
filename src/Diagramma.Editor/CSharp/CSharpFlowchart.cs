using System.Globalization;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.CSharp;

/// <summary>A flowchart as C#: the nodes in their subgraphs, the edges, then colours and links.</summary>
internal class CSharpFlowchart(SourceModel model, CSharpCode code) : CSharpDiagram(model, code) {
    // The place of each edge in the source the builder writes, which has those of Raw behind all others.
    private readonly Dictionary<SyntaxNode, int> _edges = [];

    protected override string Factory => $"{(Model.Type == "swimlane" ? CSharpNames.Swimlane : CSharpNames.Flowchart)}({Direction()})";

    private readonly HashSet<int> _linked = Lines(model, SyntaxKind.FlowchartEdge);

    protected override string Declare(List<string> names, Func<int, string> label) {
        FlowchartBuilder builder = MermaidDiagram.Flowchart();
        for (int i = 0; i < names.Count; i++)
            builder.Node(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override void Write() {
        Elements();
        var raw = new List<Link>();
        int count = 0;
        foreach (Link link in Model.Links) {
            if (!IsKnown(link.From) || !IsKnown(link.To)) {
                Code.Lost("Nothing can be called 'connectors' in an agentflow, and Mermaid draws no edge to it.");
                continue;
            }
            FlowchartEdge edge = link.Node.As<FlowchartEdge>();
            if (!edge.IdSpan.IsEmpty || (edge.HasLabel && IsMarkup(edge.Label)))
                raw.Add(link);
            else
                _edges[link.Node] = count++;
        }
        Dictionary<int, string> styles = LinkStyles();
        Dictionary<string, string> lines = SharedLines(styles);
        var paths = new CSharpPaths(Code, CSharpNames.Edge);
        paths.Begin(Model.Links.FindAll(link => IsPlain(link, styles)).ConvertAll(link => (link.From, link.To)));
        foreach (Link link in Model.Links) {
            if (!_edges.ContainsKey(link.Node))
                continue;
            if (HasComments(link.Node) || !IsPlain(link, styles))
                paths.End();
            Comments(link.Node);
            if (IsPlain(link, styles))
                paths.Plain(link.From, link.To);
            else
                Edge(link, styles.TryGetValue(link.Index, out string? style) ? lines.GetValueOrDefault(style, style) : null);
        }
        paths.End();
        foreach (Link link in raw) {
            _edges[link.Node] = count++;
            RawEdge(link);
        }
        foreach (Element box in Model.Elements)
            Labels(box);
        foreach (SyntaxNode node in Model.Nodes)
            Statement(node, styles);
    }

    /// <summary>Whether the edge is an arrow without a text.</summary>
    private bool IsPlain(Link link, Dictionary<int, string> styles) =>
        _edges.ContainsKey(link.Node) && !styles.ContainsKey(link.Index) && link.Node.As<FlowchartEdge>() is var edge && (!edge.HasLabel || edge.Label.IsEmpty) && Look(edge) == default;

    protected virtual void Elements() => Elements(Model.Diagram);

    private void Elements(SyntaxNode parent) {
        foreach (SyntaxNode node in parent.Children()) {
            if (node.Kind == SyntaxKind.FlowchartSubgraph) {
                FlowchartSubgraph group = node.As<FlowchartSubgraph>();
                FlowchartNode head = group.AsNode;
                string id = head.Id.ToString();
                if (IsKnown(id))
                    continue;
                AddName(id);
                string label = Label(head);
                Comments(node);
                Code.Open(CSharpNames.Subgraph, "group", Text(id), label);
                Elements(node);
                Code.Close(group.Direction is { } direction ? Of(direction) : "", "direction");
                if (head.HasLabel && IsMarkup(head.Label))
                    Code.Lost("The title of a subgraph has tags, an icon or a formula, which the builder writes as text.");
            }
            else if (node.Kind == SyntaxKind.FlowchartNode && node.As<FlowchartNode>() is { IsSubgraph: false } box && !IsKnown(box.Id.ToString())) {
                Node(box);
            }
        }
    }

    private void Node(FlowchartNode box) {
        string id = box.Id.ToString(), label = Label(box);
        AddName(id);
        if (!_linked.Contains(box.Node.Line))
            Comments(box.Node);
        switch (box.Shape) {
            case FlowchartNodeShape.Rectangle when label.Length == 0:
                Code.Plain(CSharpNames.Node, CSharpNames.Nodes, id);
                break;
            case FlowchartNodeShape.Rectangle:
                Code.Call(CSharpNames.Node, Text(id), label);
                break;
            case FlowchartNodeShape.Rhombus:
                Code.Call(CSharpNames.Decision, Text(id), label);
                break;
            case FlowchartNodeShape.Cylinder:
                Code.Call(CSharpNames.Database, Text(id), label);
                break;
            default:
                Code.Call(CSharpNames.Node, Text(id), label, label.Length == 0 ? $"{CSharpNames.ShapeArgument}: {Of(box.Shape)}" : Of(box.Shape));
                break;
        }
    }

    /// <summary>The label as an argument; empty when it is the id.</summary>
    private static string Label(FlowchartNode box) =>
        !box.HasLabel ? "" : IsMarkdown(box.LabelForm) ? $"{CSharpNames.Markdown}({Text(Decode(box.Label))})"
        : Decode(box.Label) is var label && !box.Id.SequenceEqual(label) ? Text(label) : "";

    /// <summary>What only <c>@{…}</c> can say of a node: a label with tags, an image, an icon, a size.</summary>
    protected virtual void Labels(Element box) {
        FlowchartNode node = box.Node.As<FlowchartNode>();
        var said = new List<string>();
        foreach (SyntaxNode child in box.Node.Children()) {
            if (child.Kind != SyntaxKind.FlowchartNodeProperty || child.As<FlowchartNodeProperty>() is not { IsOnEdge: false } property || property.GetKeyText() is "shape" or "label")
                continue;
            said.Add($"{property.Key}: {Value(property)}");
        }
        if (said.Count > 0)
            Code.Note("Node has only a label and a shape: Raw has what else @{ } says of it.");
        if (node.HasLabel && !IsMarkdown(node.LabelForm) && IsMarkup(node.Label)) {
            said.Add($"label: \"{node.Label.ToString().Replace("\"", "#quot;", StringComparison.Ordinal)}\"");
            Code.Note(Tags);
        }
        if (said.Count > 0)
            Raw($"{Id(box.Id)}@{{ {string.Join(", ", said)} }}");
        if (ClassesOf(box.Id, box.Node) is { Length: > 0 } classes)
            Raw(classes, RawNote);
    }

    protected const string Tags = "A builder writes a label as text: Raw has those with tags, icons and formulas.";

    private static string Value(FlowchartNodeProperty property) => property.HasQuotedValue ? $"\"{property.Value.Trim('"')}\"" : property.Value.ToString();

    protected static string Label(Link link) {
        FlowchartEdge edge = link.Node.As<FlowchartEdge>();
        return !edge.HasLabel || edge.Label.IsEmpty ? "" : IsMarkdown(edge.LabelForm) ? $"{CSharpNames.Markdown}({Text(Decode(edge.Label))})" : Text(link.Label);
    }

    protected virtual void Edge(Link link, string? style) {
        FlowchartEdge edge = link.Node.As<FlowchartEdge>();
        string label = Label(link);
        string arrow = Arrow(Look(edge), style);
        Code.Call(CSharpNames.Edge, Text(link.From), Text(link.To), label, arrow.Length > 0 && label.Length == 0 ? $"{CSharpNames.ArrowArgument}: {arrow}" : arrow);
    }

    private static FlowchartArrow Look(FlowchartEdge edge) => new() {
        Line = edge.Line,
        Start = edge.FromEnd,
        End = edge.Line == FlowchartEdgeStroke.Invisible ? FlowchartArrowHead.None : edge.ToEnd,
        Length = Math.Max(1, edge.Length),
    };

    private void RawEdge(Link link) {
        FlowchartEdge edge = link.Node.As<FlowchartEdge>();
        // The builder knows how its arrow is written.
        string line = MermaidDiagram.Flowchart().Nodes("a", "b").Edge("a", "b", arrow: Look(edge)).ToMermaid();
        line = line[line.LastIndexOf("a ", StringComparison.Ordinal)..].TrimEnd()[2..^2];
        string label = !edge.HasLabel || edge.Label.IsEmpty ? ""
            : IsMarkdown(edge.LabelForm) ? $"|\"`{edge.Label}`\"|" : $"|\"{edge.Label.ToString().Replace("\"", "#quot;", StringComparison.Ordinal)}\"|";
        string id = edge.IdSpan.IsEmpty ? "" : $"{edge.Id}@";
        Raw($"{Id(link.From)} {id}{line}{label} {Id(link.To)}", id.Length > 0 ? "Edge has no id: Raw has the edges with one." : Tags);
        foreach (SyntaxNode child in link.Node.Children()) {
            if (child.Kind == SyntaxKind.FlowchartNodeProperty)
                Raw($"{id}{{ {child.As<FlowchartNodeProperty>().Key}: {Value(child.As<FlowchartNodeProperty>())} }}");
        }
    }

    /// <summary>The styles that one edge alone has and that the builder can say, by the edge's number.</summary>
    private Dictionary<int, string> LinkStyles() {
        var styles = new Dictionary<int, string>();
        var seen = new HashSet<int>();
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind != SyntaxKind.LinkStyle || node.As<LinkStyle>() is not { HasInterpolate: false } link)
                continue;
            bool isKnown = TryStyle(link.Children, out string? style) && !style.Contains(CSharpNames.Fill, StringComparison.Ordinal);
            foreach (SyntaxNode child in link.Children) {
                if (child.Kind != SyntaxKind.LinkStyleTarget || child.As<LinkStyleTarget>().Index is not { } index)
                    continue;
                if (seen.Add(index) && isKnown && index < Model.Links.Count && _edges.ContainsKey(Model.Links[index].Node))
                    styles[index] = style!;
            }
        }
        return styles;
    }

    /// <summary>A variable for each style that several edges have.</summary>
    private Dictionary<string, string> SharedLines(Dictionary<int, string> styles) {
        var lines = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Link link in Model.Links) {
            if (styles.TryGetValue(link.Index, out string? style) && !lines.ContainsKey(style) && styles.Values.Count(other => other == style) > 1)
                lines[style] = Code.Value("", "line", style);
        }
        return lines;
    }

    protected virtual void Statement(SyntaxNode node, Dictionary<int, string> styles) {
        if (node.Kind is SyntaxKind.LinkStyle or SyntaxKind.StyleStatement or SyntaxKind.Click)
            Comments(node);
        if (node.Kind == SyntaxKind.LinkStyle)
            LinkStyle(node.As<LinkStyle>(), styles);
        else if (node.Kind == SyntaxKind.EmbeddedDiagram)
            Code.Lost("The builder has no call for a diagram inside a node.");
        else
            TryShared(node);
    }

    private void LinkStyle(LinkStyle link, Dictionary<int, string> styles) {
        bool isKnown = TryStyle(link.Children, out string? style) && !link.HasInterpolate;
        var targets = new List<string>();
        foreach (SyntaxNode child in link.Children) {
            if (child.Kind != SyntaxKind.LinkStyleTarget)
                continue;
            LinkStyleTarget target = child.As<LinkStyleTarget>();
            if (target.IsDefault)
                targets.Add("default");
            else if (target.Index is { } index && index < Model.Links.Count && !(isKnown && styles.GetValueOrDefault(index) == style))
                targets.Add(_edges[Model.Links[index].Node].ToString(CultureInfo.InvariantCulture));
        }
        if (targets.Count > 0) {
            string interpolate = link.HasInterpolate ? $" interpolate {link.Interpolate}" : "";
            Raw($"linkStyle {string.Join(',', targets)}{interpolate} {link.Value}".TrimEnd(), "An edge has no place for some of linkStyle: Raw has it, with the numbers that the edges have here.");
        }
    }
}
