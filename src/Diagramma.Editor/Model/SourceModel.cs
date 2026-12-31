using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Agentflow;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Diagrams.Entity;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Diagrams.State;
using Diagramma.Mermaid.Diagrams.Usecase;
using Diagramma.Mermaid.Diagrams.Venn;
using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Editor.Model;

/// <summary>A box or a group. <see cref="LabelSpan"/> is empty when the id is what is shown.</summary>
internal readonly record struct Element(string Id, string Label, string Kind, string? Group, SourceSpan Span, SourceSpan LabelSpan, SyntaxNode Node) {
    public DiagramElementActions Actions { get; init; }
    /// <summary>What it is when the type has no elements and links of its own.</summary>
    public Item Item { get; init; }
    /// <summary>The numbers and dates that it has; null for none.</summary>
    public List<ItemValue>? Values { get; init; }
    /// <summary>The kinds it can be moved into; null when no other is there.</summary>
    public System.Collections.ObjectModel.ReadOnlyCollection<string>? Homes { get; init; }
    /// <summary>What it is among the <see cref="Forms"/>, or a word of the source that is none of them.</summary>
    public string? Form { get; init; }
    /// <summary>What it can become without being another statement; null for nothing else.</summary>
    public System.Collections.ObjectModel.ReadOnlyCollection<DiagramKind>? Forms { get; init; }
}

/// <summary>A link, message, relation or transition. Its index counts them in the order of the source.</summary>
internal readonly record struct Link(int Index, string From, string To, string Label, string Kind, SourceSpan Span, SourceSpan OperatorSpan, SourceSpan LabelSpan, SyntaxNode Node);

/// <summary>What the designer knows of a source: read again after every change, never kept.</summary>
internal sealed class SourceModel {
    public MermaidDocument Document { get; }
    public SyntaxNode Diagram { get; }
    public string Type { get; }
    /// <summary>Whether it has elements, groups and links; the elements of any other type are its statements.</summary>
    public bool HasLinks => Type is "flowchart" or "swimlane" or "sequence" or "class" or "state" or "er";
    public bool Editable => HasLinks || Elements.Count > 0 || Offers.Elements.Length > 0;
    /// <summary>What can be added when the elements are statements.</summary>
    public Offers.Set Offers { get; private set; } = Suggestions.Offers.Of("");
    public string Direction { get; private set; } = "";
    public List<Element> Groups { get; } = [];
    public List<Element> Elements { get; } = [];
    public List<Link> Links { get; } = [];
    /// <summary>Every node of the tree under the diagram, in the order of the source.</summary>
    public List<SyntaxNode> Nodes { get; } = [];

    // Where the first of each id is.
    private readonly Dictionary<string, int> _elementAt = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _groupAt = new(StringComparer.Ordinal);

    /// <param name="document">What was read.</param>
    /// <param name="forCode">Whether it is for the C# writer: no statements, and an agentflow as the graph its builder makes.</param>
    public SourceModel(MermaidDocument document, bool forCode = false) {
        Document = document;
        Diagram = DiagramTypes.Diagram(document);
        Type = DiagramTypes.Name(Diagram);
        if (Diagram.IsDefault)
            return;
        Collect(Diagram);
        if (!HasLinks && !(forCode && Type == "agentflow")) {
            if (!forCode)
                ReadItems();
            return;
        }
        foreach (SyntaxNode node in Nodes)
            Add(node);
        if (Type is "flowchart" or "swimlane")
            Direction = Name(Diagram.As<FlowchartDiagram>().Direction);
        else if (Type == "agentflow")
            Direction = Name(Diagram.As<AgentflowDiagram>().Direction);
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

    // The reader limits how deep a source can nest.
    private void Collect(SyntaxNode parent) {
        foreach (SyntaxNode node in parent.Children()) {
            Nodes.Add(node);
            Collect(node);
        }
    }

    private void ReadItems() {
        // The beta form of C4 has other statements for the same things.
        if (!Nodes.Exists(node => node.Kind is SyntaxKind.C4BetaElement or SyntaxKind.C4BetaRelation))
            Offers = Suggestions.Offers.Of(Type);
        Dictionary<string, SyntaxNode>? chosen = Type is "usecase" or "zenuml" ? new(StringComparer.Ordinal) : null;
        var shared = new HashSet<int>();
        if (chosen is not null)
            Choose(chosen, shared);
        foreach (SyntaxNode node in Nodes) {
            if (node.Span.IsEmpty || !Items.TryRead(node, out Item item) || (chosen is not null && Identity(node) is { } same && chosen[same] != node))
                continue;
            SourceSpan text = Bare(Document.Source, item.Text);
            string? parent = null;
            for (SyntaxNode around = Items.Around(node); !item.IsImplied && !around.IsDefault && parent is null; around = around.Parent) {
                if (Items.TryRead(around, out Item outer))
                    parent = ItemId(outer.Kind, around);
            }
            // A step is in the flow that names it, also when a link outside does so first.
            if (item.Kind == "step" && !node.As<AgentflowNode>().TryGetCollapsedInto(out _))
                parent = node.As<AgentflowNode>().TryGetParent(out AgentflowNode flow) ? ItemId("flow", flow.Node) : null;
            string label = Items.Text(node) ?? Decode(text.IsEmpty ? item.Id.Of(Document.Source) : text.Of(Document.Source));
            SourceSpan span = Items.Statement(Document.Source, node, !shared.Contains(node.Index));
            if (item.Kind == "step") {
                // What stands in a global block is in no flow, wherever it is written.
                if (!node.As<AgentflowNode>().IsGlobal && Items.TryStep(Document.Source, span, out SourceSpan statement))
                    span = statement;
                else
                    item = item with { Actions = item.Actions & ~(DiagramElementActions.MoveUp | DiagramElementActions.MoveDown) };
            }
            (string? form, System.Collections.ObjectModel.ReadOnlyCollection<DiagramKind>? forms) = Forms.Of(Type, node);
            AddElement(new(ItemId(item.Kind, node), label, item.Kind, parent, span, text, node) { Actions = item.Actions | (forms is null ? 0 : DiagramElementActions.ChangeKind) | (Offers.IsEnd(item.Kind) ? DiagramElementActions.Connect : 0), Item = item, Form = form, Forms = forms, Values = Values.Of(node, Document.Source) is { Count: > 0 } values ? values : null });
        }
        if (Type is "treeview" or "ishikawa" or "venn") {
            // Here a node ends with its line, and what is in it follows.
            for (int i = Elements.Count - 1; i >= 0; i--) {
                if (Elements[i].Group is { } inside && (Elements[i].Kind != "text" || IsBelow(Elements[i].Node)) && _elementAt.TryGetValue(inside, out int at) && Elements[at].Span.End < Elements[i].Span.End)
                    Elements[at] = Elements[at] with { Span = SourceSpan.FromBounds(Elements[at].Span.Start, Elements[i].Span.End) };
            }
        }
        // A move needs one to change places with.
        var last = new Dictionary<(string? Group, string? Kind), int>();
        for (int i = 0; i < Elements.Count; i++) {
            if (!HasPlace(i))
                continue;
            (string?, string?) parent = (Elements[i].Group, HasOrderByKind ? Elements[i].Kind : null);
            if (last.TryGetValue(parent, out int before)) {
                if (!CanSwap(Elements[before], Elements[i]))
                    (Elements[before], Elements[i]) = (Without(before, DiagramElementActions.MoveDown), Without(i, DiagramElementActions.MoveUp));
            }
            else {
                Elements[i] = Without(i, DiagramElementActions.MoveUp);
            }

            last[parent] = i;
        }
        foreach (int i in last.Values)
            Elements[i] = Without(i, DiagramElementActions.MoveDown);
        FindHomes();
        if (Offers.Links.Length > 0)
            Suggestions.Offers.ReadLinks(this);
    }

    // What takes something inside it, and what has another place to go to than where it is, or than in itself.
    private void FindHomes() {
        // How many that hold each kind stand before each element.
        Dictionary<string, int[]>? holders = null;
        for (int i = 0; i < Elements.Count; i++) {
            if (Suggestions.Offers.Holds(Offers, Elements[i]))
                Elements[i] = Elements[i] with { Actions = Elements[i].Actions | DiagramElementActions.AddInside };
        }
        for (int i = 0; i < Elements.Count; i++) {
            Element element = Elements[i];
            System.Collections.ObjectModel.ReadOnlyCollection<string> homes = element.Item.IsImplied ? [] : Suggestions.Offers.Homes(Type, element.Kind);
            // The middle of a tree is its first.
            if (homes.Count == 0 || !HasPlace(i) || (element.Group is null && Type is "mindmap" or "ishikawa"))
                continue;
            holders ??= new(StringComparer.Ordinal);
            if (!holders.TryGetValue(homes[0], out int[]? before)) {
                before = new int[Elements.Count + 1];
                for (int k = 0; k < Elements.Count; k++)
                    before[k + 1] = before[k] + (Elements[k].Kind == homes[0] && (Elements[k].Actions & DiagramElementActions.AddInside) != 0 ? 1 : 0);
                holders.Add(homes[0], before);
            }
            int low = i + 1, high = Elements.Count;
            while (low < high) {
                int middle = (low + high) >>> 1;
                if (Elements[middle].Span.Start < element.Span.End)
                    low = middle + 1;
                else
                    high = middle;
            }
            int others = before[^1] - (before[low] - before[i]) - (element.Group is null ? 0 : 1);
            if (others > 0 || (element.Group is not null && homes.Count > 1))
                Elements[i] = element with { Actions = element.Actions | DiagramElementActions.MoveInto, Homes = homes };
        }
    }

    // A text that names its sets can stand anywhere.
    private static bool IsBelow(SyntaxNode text) {
        foreach (VennMember _ in text.As<VennText>().Members)
            return false;
        return true;
    }

    /// <summary>
    /// Every mention of a use case or a participant is a node: the one that declares it stands for it, else the first.
    /// </summary>
    private void Choose(Dictionary<string, SyntaxNode> chosen, HashSet<int> shared) {
        SyntaxNode before = default;
        foreach (SyntaxNode node in Nodes) {
            if (Identity(node) is not { } id || node.Span.IsEmpty)
                continue;
            if (!chosen.TryGetValue(id, out SyntaxNode known) || (IsDeclared(node) && !IsDeclared(known)))
                chosen[id] = node;
            if (Type != "zenuml" || !IsDeclared(node))
                continue;
            if (!before.IsDefault && before.Span.Start <= node.Span.Start && !Document.Source.AsSpan(before.Span.Start, node.Span.Start - before.Span.Start).Contains('\n')) {
                shared.Add(before.Index);
                shared.Add(node.Index);
            }
            before = node;
        }
    }

    private static bool IsDeclared(SyntaxNode node) =>
        node.Kind == SyntaxKind.ZenUmlParticipant ? node.As<ZenUmlParticipant>().IsDeclaration : node.Parent.Kind != SyntaxKind.UsecaseRelation;

    /// <summary>What a mention is of, for the types where a name alone makes an element.</summary>
    public static string? Identity(SyntaxNode node) => node.Kind switch {
        SyntaxKind.UsecaseElement => node.As<UsecaseElement>().Id.ToString(),
        SyntaxKind.ZenUmlParticipant => node.As<ZenUmlParticipant>().GetNameText(),
        _ => null,
    };

    private Element Without(int at, DiagramElementActions actions) => Elements[at] with { Actions = Elements[at].Actions & ~actions };

    // Links and what is not drawn beside it are no neighbours of a boundary or a flow: only its like is.
    private bool HasOrderByKind => Type is "usecase" or "agentflow";

    private bool HasPlace(int at) => !Elements[at].Item.IsImplied && (Elements[at].Kind != "step" || (Elements[at].Item.Actions & DiagramElementActions.MoveUp) != 0);

    /// <summary>The one that an element changes places with: the nearest before (-1) or behind (1) it in the same parent, or -1.</summary>
    public int Neighbour(int at, int step) {
        for (int i = at + step; (uint)i < (uint)Elements.Count; i += step) {
            if (Elements[i].Group == Elements[at].Group && HasPlace(i) && (!HasOrderByKind || Elements[i].Kind == Elements[at].Kind))
                return i;
        }
        return -1;
    }

    private bool CanSwap(Element first, Element second) =>
        (first.Actions & DiagramElementActions.MoveDown) != 0 && (second.Actions & DiagramElementActions.MoveUp) != 0 && first.Span.End <= second.Span.Start
        && (first.Kind == second.Kind || (Type is "architecture" or "block" or "c4" && first.Kind != "link" && second.Kind != "link"));

    private static string ItemId(string kind, SyntaxNode node) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{kind}@{node.Span.Start}");

    /// <summary>A text without the spaces and the quotes around it.</summary>
    public static SourceSpan Bare(string source, SourceSpan span) {
        ReadOnlySpan<char> text = span.Of(source);
        int start = span.Start + text.Length - text.TrimStart().Length;
        text = text.Trim();
        return text.Length > 1 && text[0] is '"' or '\'' && text[^1] == text[0] ? new(start + 1, text.Length - 2) : new(start, text.Length);
    }

    private void Add(SyntaxNode node) {
        switch (node.Kind) {
            case SyntaxKind.FlowchartSubgraph: {
                FlowchartNode named = node.As<FlowchartSubgraph>().AsNode;
                AddGroup(new(named.Id.ToString(), Label(named), "group", Type == "agentflow" ? FlowOf(node.As<AgentflowNode>()) : GroupOf(node.Parent), node.Span, named.HasLabel ? named.LabelSpan : default, node));
                break;
            }
            case SyntaxKind.FlowchartNode when node.As<FlowchartNode>() is { IsSubgraph: false } box:
                AddElement(new(box.Id.ToString(), Label(box), Kinds.Name(box.Shape), Type == "agentflow" ? FlowOf(node.As<AgentflowNode>()) : GroupOf(node.Parent), box.IdSpan, box.HasLabel ? box.LabelSpan : default, node));
                break;
            case SyntaxKind.FlowchartEdge: {
                FlowchartEdge edge = node.As<FlowchartEdge>();
                Add(edge.From.Id, edge.To.Id, edge.Label, Kinds.Name(edge), edge.OperatorSpan, edge.HasLabel ? edge.LabelSpan : default, node);
                break;
            }
            case SyntaxKind.SequenceBox: {
                SequenceBox box = node.As<SequenceBox>();
                AddGroup(new(BoxId(node), Decode(box.Label), "group", null, node.Span, box.LabelSpan, node));
                break;
            }
            case SyntaxKind.SequenceParticipant: {
                SequenceParticipant participant = node.As<SequenceParticipant>();
                string? group = participant.TryGetBox(out SequenceBox inside) ? BoxId(inside.Node) : null;
                string id = participant.Id.ToString();
                AddElement(new(id, participant.HasAlias ? Decode(participant.GetLabelText()) : id, Kinds.Name(participant.Kind), group,
                    participant.IsImplicit ? participant.IdSpan : node.Span, participant.HasAlias ? participant.AliasSpan : default, node));
                break;
            }
            case SyntaxKind.SequenceMessage: {
                SequenceMessage message = node.As<SequenceMessage>();
                Add(message.From.Id, message.To.Id, message.Text, message.Operator.ToString(), message.OperatorSpan, message.TextSpan, node);
                break;
            }
            case SyntaxKind.ClassNamespace: {
                ClassNamespace space = node.As<ClassNamespace>();
                AddGroup(new(space.Name.ToString(), Decode(space.HasLabel ? space.Label : space.Name), "group", GroupOf(node.Parent), node.Span, space.HasLabel ? space.LabelSpan : default, node));
                break;
            }
            case SyntaxKind.ClassNode: {
                ClassNode type = node.As<ClassNode>();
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
                ClassRelation relation = node.As<ClassRelation>();
                Add(relation.From.Id, relation.To.Id, relation.Label, relation.Operator.ToString(), relation.OperatorSpan, relation.LabelSpan, node);
                break;
            }
            case SyntaxKind.StateNode: {
                StateNode state = node.As<StateNode>();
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
                StateTransition transition = node.As<StateTransition>();
                Add(StateId(transition.From), StateId(transition.To), transition.Label, "-->", transition.OperatorSpan, transition.LabelSpan, node);
                break;
            }
            case SyntaxKind.EntitySubgraph: {
                EntitySubgraph group = node.As<EntitySubgraph>();
                AddGroup(new(group.Name.ToString(), Decode(group.Title.IsEmpty ? group.Name : group.Title.Trim('"')), "group", GroupOf(node.Parent), node.Span,
                    group.TitleSpan == group.NameSpan ? default : Unquoted(group.TitleSpan), node));
                break;
            }
            case SyntaxKind.EntityNode: {
                EntityNode entity = node.As<EntityNode>();
                AddElement(new(entity.Name.ToString(), Decode(entity.Name), "entity", GroupOf(node.Parent), entity.NameSpan, default, node));
                break;
            }
            case SyntaxKind.EntityDeclaration when node.As<EntityDeclaration>() is { HasAlias: true } declared:
                Change(declared.Name, element => element with { Label = Decode(node.As<EntityDeclaration>().Alias.Trim('"')), LabelSpan = Unquoted(node.As<EntityDeclaration>().AliasSpan) });
                break;
            case SyntaxKind.EntityRelationship: {
                EntityRelationship relation = node.As<EntityRelationship>();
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

    // An agentflow's label can also be a value of its metadata, with the escapes of YAML.
    private string Label(FlowchartNode box) => Decode(Type == "agentflow" ? box.Node.As<AgentflowNode>().GetLabelText() : box.Label);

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

    /// <summary>The flow that a step of an agentflow belongs to: the one that mentions it first, or the one around it where nothing is drawn.</summary>
    public static string? FlowOf(AgentflowNode step) =>
        step.TryGetParent(out AgentflowNode flow) ? flow.Id.ToString() : step.TryGetCollapsedInto(out _) ? GroupOf(step.Node.Parent) : null;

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

    internal static string Decode(ReadOnlySpan<char> label) => MermaidText.Decode(label);

    public static string Name(DiagramDirection direction) => direction switch {
        DiagramDirection.LeftToRight => "LR",
        DiagramDirection.RightToLeft => "RL",
        DiagramDirection.BottomToTop => "BT",
        _ => "TB",
    };
}
