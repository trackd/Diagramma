using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Agentflow;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor;

/// <summary>An agentflow as C#: the steps in the flows that hold them, the edges, then what else is said of them.</summary>
internal sealed class CSharpAgentflow(SourceModel model, CSharpCode code) : CSharpFlowchart(model, code) {
    private readonly List<SyntaxNode> _steps = []; // in the order of the source, which decides where they are drawn
    private int _classesAt;

    protected override string Factory => $"{CSharpNames.Agentflow}({Direction()})";

    protected override bool HasPath => false;

    protected override string Declare(List<string> names, Func<int, string> label) {
        AgentflowBuilder builder = MermaidDiagram.Agentflow();
        for (int i = 0; i < names.Count; i++)
            builder.Task(names[i], label(i));
        return builder.ToMermaid();
    }

    protected override void Elements() {
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph)
                _steps.Add(node);
        }
        _steps.Sort((one, other) => one.Span.Start.CompareTo(other.Span.Start));
        Elements("");
    }

    // A step belongs to the flow that mentions it first, wherever its label stands.
    private void Elements(string flow) {
        foreach (SyntaxNode node in _steps) {
            var step = node.As<AgentflowNode>();
            string id = step.Id.ToString();
            if (IsKnown(id) || (SourceModel.FlowOf(step) ?? "") != flow)
                continue;
            AddName(id);
            Comments(node.Span.Start);
            string label = Label(step);
            if (!step.IsFlow) {
                Step(step, id, label);
                continue;
            }
            Code.Open(CSharpNames.Flow, "flow", Text(id), label);
            Elements(id);
            Code.Close(node.As<FlowchartSubgraph>().Direction is { } direction ? Of(direction) : "");
            if (label.Length > 0 && IsMarkup(step.GetLabelText()))
                Code.Lost("The title of a flow has tags, an icon or a formula, which the builder writes as text.");
        }
    }

    private void Step(AgentflowNode step, string id, string label) {
        (string one, string many) = Call(step);
        var said = new List<string?> { Text(id), label };
        foreach (FlowchartNodeProperty property in Metadata(step.Node)) {
            if (Argument(one, property.GetKeyText()) is { } argument && TryText(property, out string value))
                said.Add($"{argument}: {Text(value)}");
        }
        if (said.Count == 2 && label.Length == 0 && many.Length > 0)
            Code.Plain(one, many, id);
        else
            Code.Call(one, said.ToArray());
    }

    private static (string One, string Many) Call(AgentflowNode step) => step.IsConnector ? (CSharpNames.Connector, "") : step.Node.As<FlowchartNode>().Shape switch {
        FlowchartNodeShape.Subroutine => (CSharpNames.Tool, CSharpNames.Tools),
        FlowchartNodeShape.LeanRight => (CSharpNames.Input, CSharpNames.Inputs),
        FlowchartNodeShape.Rhombus => (CSharpNames.Decision, nameof(AgentflowBuilder.Decisions)),
        FlowchartNodeShape.Document => (CSharpNames.Reference, CSharpNames.References),
        FlowchartNodeShape.Hexagon => (CSharpNames.Action, CSharpNames.Actions),
        _ => (CSharpNames.Task, nameof(AgentflowBuilder.Tasks)),
    };

    /// <summary>The argument that says the value of a key when a step is added; null for one that <c>Metadata</c> has to say.</summary>
    private static string? Argument(string call, string key) => (call, key) switch {
        (CSharpNames.Input, "value" or "example") or (CSharpNames.Tool, "returns") or (CSharpNames.Connector, "protocol" or "endpoint") => key,
        (CSharpNames.Tool, "params") => "parameters",
        (CSharpNames.Tool or CSharpNames.Action, "connectorRef") => "connector",
        _ => null,
    };

    /// <summary>What <c>@{…}</c> says of a step; of a key that comes again, the last.</summary>
    private static List<FlowchartNodeProperty> Metadata(SyntaxNode step) {
        var found = new List<FlowchartNodeProperty>();
        foreach (SyntaxNode child in step.Children()) {
            if (child.Kind != SyntaxKind.FlowchartNodeProperty || child.As<FlowchartNodeProperty>() is not { IsOnEdge: false } property)
                continue;
            found.RemoveAll(other => other.GetKeyText() == property.GetKeyText());
            found.Add(property);
        }
        return found;
    }

    /// <summary>The value of a key as text; false for one over several lines and for a list or an object.</summary>
    private static bool TryText(FlowchartNodeProperty property, out string text) {
        ReadOnlySpan<char> value = property.Value;
        text = "";
        if (value.Contains('\n') || value is ['|' or '>' or '&' or '*' or '!', ..] || (!property.HasQuotedValue && value is ['[' or '{', ..]))
            return false;
        text = new ConfigValue("", value.ToString(), null).Text;
        return true;
    }

    private static string Label(AgentflowNode step) {
        if (!step.Node.As<FlowchartNode>().HasLabel)
            return "";
        string text = Decode(step.GetLabelText());
        return step.LabelType == AgentflowLabelType.Markdown && text.Length > 0 ? $"{CSharpNames.Markdown}({Text(text)})" : step.Id.SequenceEqual(text) ? "" : Text(text);
    }

    protected override void Statement(SyntaxNode node, Dictionary<int, string> styles) {
        // The last class wins, and a link gives its step the class `clickable`: Raw keeps the order of both.
        Classes(node.Span.Start);
        if (node.Kind == SyntaxKind.Click && Model.Nodes.Exists(other => other.Kind == SyntaxKind.StyleClassDefinition && other.Text.Contains("clickable", StringComparison.Ordinal)))
            RawStatement(Rewrite(node.Span, node.As<Click>().TargetSpan), "A link of a step with classes stands in Raw, behind the classes, because it adds one.");
        else
            base.Statement(node, styles);
    }

    /// <summary>Writes the classes that steps and flows have with <c>:::</c> before a place in the source, and that were not written yet.</summary>
    private void Classes(int before) {
        foreach (SyntaxNode node in Model.Nodes) {
            if (node.Kind == SyntaxKind.StyleClassReference && node.Span.Start >= _classesAt && node.Span.Start < before && node.Parent.Kind is SyntaxKind.FlowchartNode or SyntaxKind.FlowchartSubgraph)
                Raw($"class {Id(node.Parent.As<AgentflowNode>().Id.ToString())} {node.As<StyleClassReference>().Name}", "The builders have no call for classDef and class: Raw has them.");
        }
        _classesAt = Math.Max(_classesAt, before);
    }

    protected override void Labels(Element box) => Labels(box.Node, box.Id);

    protected override void Write() {
        base.Write();
        Classes(int.MaxValue);
        foreach (Element flow in Model.Groups)
            Labels(flow.Node, flow.Id);
    }

    /// <summary>The metadata, which no drawing shows, and whether a flow is collapsed.</summary>
    private void Labels(SyntaxNode node, string id) {
        var step = node.As<AgentflowNode>();
        var values = new List<string?> { Text(id) };
        var raw = new List<string>();
        foreach (FlowchartNodeProperty property in Metadata(node)) {
            string key = property.GetKeyText(), value = property.Value.ToString();
            if (key is "shape" or "label" or "labelType" or "view" or "__proto__" or "constructor" or "prototype")
                continue;
            if (TryText(property, out string text)) {
                if (step.IsFlow || Argument(Call(step).One, key) is null)
                    values.Add($"({Text(key)}, {Text(text)})");
            }
            else if (value is ['[' or '{', ..] && !value.Contains('\n', StringComparison.Ordinal))
                raw.Add($"{property.Key}: {value}");
            else
                Code.Lost($"The metadata '{key}' has several lines, which the program leaves out.");
        }
        if (step.IsCollapsed)
            Code.Call(CSharpNames.Collapse, Text(id));
        if (values.Count > 1)
            Code.Call(CSharpNames.Metadata, values.ToArray());
        if (raw.Count > 0)
            Raw($"{Id(id)}@{{ {string.Join(", ", raw)} }}", "Metadata has only texts: Raw has the lists.");
        if (!step.IsFlow && IsMarkup(step.GetLabelText()))
            Raw($"{Id(id)}@{{ label: \"{step.GetLabelText().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "#quot;", StringComparison.Ordinal).ReplaceLineEndings("<br/>")}\" }}", Tags);
    }

    protected override void Edge(Link link, string? style) {
        var edge = link.Node.As<FlowchartEdge>();
        string label = Label(link), name = edge.Line == FlowchartEdgeStroke.Dotted ? CSharpNames.Consults : edge.ToEnd == FlowchartArrowHead.Cross ? CSharpNames.Failure : CSharpNames.Edge;
        Code.Call(name, Text(link.From), Text(link.To), label, edge.Length > 1 ? $"length: {edge.Length}" : null, style is null ? null : $"style: {style}");
    }
}
