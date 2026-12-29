using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Diagrams.Entity;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Diagrams.State;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor;

/// <summary>A box or a group. <see cref="LabelSpan"/> is empty when the id is what is shown.</summary>
internal readonly record struct Element(string Id, string Label, string Kind, string? Group, SourceSpan Span, SourceSpan LabelSpan, SyntaxNode Node);

/// <summary>A link, message, relation or transition. Its index counts them in the order of the source.</summary>
internal readonly record struct Link(int Index, string From, string To, string Label, string Kind, SourceSpan Span, SourceSpan OperatorSpan, SourceSpan LabelSpan, SyntaxNode Node);

/// <summary>What the designer knows of a source: read again after every change, never kept.</summary>
internal sealed class DiagramModel {
    public MermaidDocument Document { get; }
    public SyntaxNode Diagram { get; }
    public string Type { get; }
    public bool Editable => Type is "flowchart" or "swimlane" or "sequence" or "class" or "state" or "er";
    public string Direction { get; private set; } = "";
    public List<Element> Groups { get; } = [];
    public List<Element> Elements { get; } = [];
    public List<Link> Links { get; } = [];
    /// <summary>Every node of the tree under the diagram, in the order of the source.</summary>
    public List<SyntaxNode> Nodes { get; } = [];

    // Where the first of each id is.
    private readonly Dictionary<string, int> _elementAt = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _groupAt = new(StringComparer.Ordinal);

    public DiagramModel(MermaidDocument document) {
        Document = document;
        Diagram = DiagramTypes.Diagram(document);
        Type = DiagramTypes.Name(Diagram);
        if (Diagram.IsDefault)
            return;
        Collect(Diagram);
        if (!Editable)
            return;
        foreach (SyntaxNode node in Nodes)
            Add(node);
        if (Type is "flowchart" or "swimlane")
            Direction = Name(Diagram.As<FlowchartDiagram>().Direction);
        else if (Type != "sequence" && Direction.Length == 0)
            Direction = "TB";
    }

    public bool TryFind(string id, out Element element) {
        if (_elementAt.TryGetValue(id, out int at)) {
            element = Elements[at];
            return true;
        }
        return TryFindGroup(id, out element);
    }

    public bool TryFindGroup(string id, out Element group) {
        bool found = _groupAt.TryGetValue(id, out int at);
        group = found ? Groups[at] : default;
        return found;
    }

    public string Write() {
        using var json = new JsonOutput();
        json.Writer.WriteStartObject();
        json.Text("type", Type);
        json.Writer.WriteBoolean("editable", Editable);
        json.Text("direction", Direction);
        var config = new ConfigEdit(Document);
        json.Text("theme", config.Read("theme"));
        json.Text("look", config.Read("look"));
        json.Text("layout", config.Read("layout"));
        Write(json, "groups", Groups);
        Write(json, "elements", Elements);
        json.Writer.WriteStartArray("links");
        foreach (Link link in Links) {
            json.Writer.WriteStartObject();
            json.Writer.WriteNumber("index", link.Index);
            json.Text("from", link.From);
            json.Text("to", link.To);
            json.Text("label", link.Label);
            json.Text("kind", link.Kind);
            json.Span("span", link.Span);
            json.Span("labelSpan", link.LabelSpan);
            json.Writer.WriteEndObject();
        }
        json.Writer.WriteEndArray();
        (Kind[] elements, Kind[] links) = Kinds.Of(Type);
        Write(json, "kinds", elements);
        Write(json, "linkKinds", links);
        json.Writer.WriteEndObject();
        return json.Finish();
    }

    private static void Write(JsonOutput json, string name, List<Element> elements) {
        json.Writer.WriteStartArray(name);
        foreach (Element element in elements) {
            json.Writer.WriteStartObject();
            json.Text("id", element.Id);
            json.Text("label", element.Label);
            json.Text("kind", element.Kind);
            if (element.Group is null)
                json.Writer.WriteNull("group");
            else
                json.Text("group", element.Group);
            json.Span("span", element.Span);
            json.Span("labelSpan", element.LabelSpan);
            json.Writer.WriteEndObject();
        }
        json.Writer.WriteEndArray();
    }

    private static void Write(JsonOutput json, string name, Kind[] kinds) {
        json.Writer.WriteStartArray(name);
        foreach (Kind kind in kinds) {
            json.Writer.WriteStartObject();
            json.Text("id", kind.Id);
            json.Text("name", kind.Name);
            json.Writer.WriteEndObject();
        }
        json.Writer.WriteEndArray();
    }

    // The reader limits how deep a source can nest.
    private void Collect(SyntaxNode parent) {
        foreach (SyntaxNode node in parent.Children()) {
            Nodes.Add(node);
            Collect(node);
        }
    }

    private void Add(SyntaxNode node) {
        switch (node.Kind) {
            case SyntaxKind.FlowchartSubgraph: {
                FlowchartNode named = node.As<FlowchartSubgraph>().AsNode;
                AddGroup(new(named.Id.ToString(), Decode(named.Label), "group", GroupOf(node.Parent), node.Span, named.HasLabel ? named.LabelSpan : default, node));
                break;
            }
            case SyntaxKind.FlowchartNode when node.As<FlowchartNode>() is { IsSubgraph: false } box:
                AddElement(new(box.Id.ToString(), Decode(box.Label), Kinds.Name(box.Shape), GroupOf(node.Parent), box.IdSpan, box.HasLabel ? box.LabelSpan : default, node));
                break;
            case SyntaxKind.FlowchartEdge: {
                var edge = node.As<FlowchartEdge>();
                Add(edge.From.Id, edge.To.Id, edge.Label, Kinds.Name(edge), edge.OperatorSpan, edge.HasLabel ? edge.LabelSpan : default, node);
                break;
            }
            case SyntaxKind.SequenceBox: {
                var box = node.As<SequenceBox>();
                AddGroup(new(BoxId(node), Decode(box.Label), "group", null, node.Span, box.LabelSpan, node));
                break;
            }
            case SyntaxKind.SequenceParticipant: {
                var participant = node.As<SequenceParticipant>();
                string? group = participant.TryGetBox(out SequenceBox inside) ? BoxId(inside.Node) : null;
                string id = participant.Id.ToString();
                AddElement(new(id, participant.HasAlias ? Decode(participant.GetLabelText()) : id, Kinds.Name(participant.Kind), group,
                    participant.IsImplicit ? participant.IdSpan : node.Span, participant.HasAlias ? participant.AliasSpan : default, node));
                break;
            }
            case SyntaxKind.SequenceMessage: {
                var message = node.As<SequenceMessage>();
                Add(message.From.Id, message.To.Id, message.Text, message.Operator.ToString(), message.OperatorSpan, message.TextSpan, node);
                break;
            }
            case SyntaxKind.ClassNamespace: {
                var space = node.As<ClassNamespace>();
                AddGroup(new(space.Name.ToString(), Decode(space.HasLabel ? space.Label : space.Name), "group", GroupOf(node.Parent), node.Span, space.HasLabel ? space.LabelSpan : default, node));
                break;
            }
            case SyntaxKind.ClassNode: {
                var type = node.As<ClassNode>();
                AddElement(new(type.Id.ToString(), type.Id.ToString(), "class", type.TryGetNamespace(out ClassNamespace around) ? around.Name.ToString() : null, type.IdSpan, default, node));
                break;
            }
            case SyntaxKind.ClassDeclaration when node.As<ClassDeclaration>() is { HasLabel: true } declared:
                Change(declared.Id, element => element with { Label = Decode(node.As<ClassDeclaration>().Label), LabelSpan = node.As<ClassDeclaration>().LabelSpan });
                break;
            case SyntaxKind.ClassAnnotation:
                Change(node.As<ClassAnnotation>().Owner.Id, element => element with { Kind = Kinds.Name(node.As<ClassAnnotation>().Name) });
                break;
            case SyntaxKind.ClassRelation: {
                var relation = node.As<ClassRelation>();
                Add(relation.From.Id, relation.To.Id, relation.Label, relation.Operator.ToString(), relation.OperatorSpan, relation.LabelSpan, node);
                break;
            }
            case SyntaxKind.StateNode: {
                var state = node.As<StateNode>();
                string? group = state.TryGetParent(out StateComposite around) ? around.State.Id.ToString() : null;
                if (!state.IsComposite)
                    AddElement(new(StateId(state), state.IsMarker ? "" : Decode(state.Label), Kinds.Name(state.Kind), group, state.IsMarker ? node.Span : state.IdSpan, state.HasLabel ? state.LabelSpan : default, node));
                break;
            }
            case SyntaxKind.StateComposite: {
                StateNode state = node.As<StateComposite>().State;
                AddGroup(new(state.Id.ToString(), Decode(state.Label), "group", GroupOf(node.Parent), node.Span, state.HasLabel ? state.LabelSpan : default, node));
                break;
            }
            case SyntaxKind.StateTransition: {
                var transition = node.As<StateTransition>();
                Add(StateId(transition.From), StateId(transition.To), transition.Label, "-->", transition.OperatorSpan, transition.LabelSpan, node);
                break;
            }
            case SyntaxKind.EntitySubgraph: {
                var group = node.As<EntitySubgraph>();
                AddGroup(new(group.Name.ToString(), Decode(group.Title.IsEmpty ? group.Name : group.Title.Trim('"')), "group", GroupOf(node.Parent), node.Span,
                    group.TitleSpan == group.NameSpan ? default : Unquoted(group.TitleSpan), node));
                break;
            }
            case SyntaxKind.EntityNode: {
                var entity = node.As<EntityNode>();
                AddElement(new(entity.Name.ToString(), Decode(entity.Name), "entity", GroupOf(node.Parent), entity.NameSpan, default, node));
                break;
            }
            case SyntaxKind.EntityDeclaration when node.As<EntityDeclaration>() is { HasAlias: true } declared:
                Change(declared.Name, element => element with { Label = Decode(node.As<EntityDeclaration>().Alias.Trim('"')), LabelSpan = Unquoted(node.As<EntityDeclaration>().AliasSpan) });
                break;
            case SyntaxKind.EntityRelationship: {
                var relation = node.As<EntityRelationship>();
                Add(relation.FromSpan.Of(Document.Source), relation.ToSpan.Of(Document.Source), relation.Label.Trim('"'), relation.Operator.ToString(), relation.OperatorSpan, Unquoted(relation.LabelSpan), node);
                break;
            }
            case SyntaxKind.ClassDirection when node.Parent == Diagram:
                Direction = Name(node.As<ClassDirection>().Direction);
                break;
            case SyntaxKind.StateDirection when node.Parent == Diagram:
                Direction = Name(node.As<StateDirection>().Direction);
                break;
            case SyntaxKind.EntityDirection when node.Parent == Diagram:
                Direction = Name(node.As<EntityDirection>().Direction);
                break;
        }
    }

    private void Add(ReadOnlySpan<char> from, ReadOnlySpan<char> to, ReadOnlySpan<char> label, string kind, SourceSpan operatorSpan, SourceSpan labelSpan, SyntaxNode node) =>
        Links.Add(new(Links.Count, from.Trim('"').ToString(), to.Trim('"').ToString(), Decode(label), kind, node.Span, operatorSpan, labelSpan, node));

    private void AddElement(Element element) {
        _elementAt.TryAdd(element.Id, Elements.Count);
        Elements.Add(element);
    }

    private void AddGroup(Element group) {
        _groupAt.TryAdd(group.Id, Groups.Count);
        Groups.Add(group);
    }

    private void Change(ReadOnlySpan<char> id, Func<Element, Element> change) {
        if (_elementAt.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(id, out int at))
            Elements[at] = change(Elements[at]);
    }

    private static string? GroupOf(SyntaxNode node) {
        for (; !node.IsDefault; node = node.Parent) {
            switch (node.Kind) {
                case SyntaxKind.FlowchartSubgraph:
                    return node.As<FlowchartSubgraph>().AsNode.Id.ToString();
                case SyntaxKind.ClassNamespace:
                    return node.As<ClassNamespace>().Name.ToString();
                case SyntaxKind.StateComposite:
                    return node.As<StateComposite>().State.Id.ToString();
                case SyntaxKind.EntitySubgraph:
                    return node.As<EntitySubgraph>().Name.ToString();
                case SyntaxKind.Document:
                    return null;
            }
        }
        return null;
    }

    /// <summary>
    /// The id of a state. Mermaid writes each start and end as <c>[*]</c>: here they are <c>[*]start</c> and <c>[*]end</c>, with
    /// <c>@</c> and the state they are in, and <c>#2</c> and so on for a region after the first.
    /// </summary>
    public static string StateId(StateNode state) {
        if (!state.IsMarker)
            return state.Id.ToString();
        string id = state.Kind == StateNodeKind.Final ? "[*]end" : "[*]start";
        if (state.TryGetParent(out StateComposite around))
            id += "@" + around.State.Id.ToString();
        if (!state.TryGetRegion(out StateRegion region))
            return id;
        int number = 1;
        foreach (SyntaxNode node in region.Node.Parent.Children()) {
            if (node == region.Node)
                break;
            number += node.Kind == SyntaxKind.StateRegion ? 1 : 0;
        }
        return number == 1 ? id : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{id}#{number}");
    }

    private SourceSpan Unquoted(SourceSpan span) =>
        span.Length > 1 && Document.Source[span.Start] == '"' && Document.Source[span.End - 1] == '"' ? new(span.Start + 1, span.Length - 2) : span;

    // Mermaid has no id for a box: its place in the source serves, and is true as long as this source is.
    private static string BoxId(SyntaxNode box) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"box@{box.Span.Start}");

    private static string Decode(ReadOnlySpan<char> label) => MermaidText.Decode(label);

    public static string Name(DiagramDirection direction) => direction switch {
        DiagramDirection.LeftToRight => "LR",
        DiagramDirection.RightToLeft => "RL",
        DiagramDirection.BottomToTop => "BT",
        _ => "TB",
    };
}
