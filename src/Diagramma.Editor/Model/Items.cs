using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Diagrams.Cartesian;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Diagrams.EventModeling;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Gantt;
using Diagramma.Mermaid.Diagrams.Git;
using Diagramma.Mermaid.Diagrams.Ishikawa;
using Diagramma.Mermaid.Diagrams.Journey;
using Diagramma.Mermaid.Diagrams.Json;
using Diagramma.Mermaid.Diagrams.Kanban;
using Diagramma.Mermaid.Diagrams.Mindmap;
using Diagramma.Mermaid.Diagrams.Packet;
using Diagramma.Mermaid.Diagrams.Pie;
using Diagramma.Mermaid.Diagrams.Quadrant;
using Diagramma.Mermaid.Diagrams.Radar;
using Diagramma.Mermaid.Diagrams.Railroad;
using Diagramma.Mermaid.Diagrams.Requirement;
using Diagramma.Mermaid.Diagrams.Sankey;
using Diagramma.Mermaid.Diagrams.Timeline;
using Diagramma.Mermaid.Diagrams.Treemap;
using Diagramma.Mermaid.Diagrams.TreeView;
using Diagramma.Mermaid.Diagrams.Usecase;
using Diagramma.Mermaid.Diagrams.Venn;
using Diagramma.Mermaid.Diagrams.Wardley;
using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Mermaid.Syntax;
using static Diagramma.Editor.DiagramElementActions;

namespace Diagramma.Editor.Model;

/// <summary>
/// One statement of a type that has no elements and links of its own here: a slice, a task, a node of a tree.
/// <see cref="Text"/> is what it shows, and <see cref="Id"/> what a text is written behind when it shows none.
/// </summary>
internal readonly record struct Item(string Kind, SourceSpan Text, SourceSpan Id, DiagramElementActions Actions) {
    /// <summary>Whether the text is the name that other statements know it by, so that they change with it.</summary>
    public bool IsName { get; init; }
    /// <summary>Whether it is there only because another statement names it, so that it has no place of its own to move from.</summary>
    public bool IsImplied { get; init; }
}

/// <summary>Which statements are items, for every type but those with an edit class of their own.</summary>
internal static class Items {
    private const DiagramElementActions Move = MoveUp | MoveDown, Whole = Rename | Delete | AddAfter | Move;

    public static bool TryRead(SyntaxNode node, out Item item) {
        item = node.Kind switch {
            SyntaxKind.FlowchartSubgraph when node.As<FlowchartSubgraph>().AsNode is var flow => new("flow", flow.HasLabel ? flow.LabelSpan : default, flow.IdSpan, Whole),
            SyntaxKind.FlowchartNode when node.As<FlowchartNode>() is { IsSubgraph: false } step => new("step", step.HasLabel ? step.LabelSpan : default, step.IdSpan, Rename | Move),
            SyntaxKind.FlowchartEdge when node.As<FlowchartEdge>() is var edge => new("link", edge.HasLabel ? edge.LabelSpan : default, default, edge.HasLabel ? Rename : None),
            SyntaxKind.ArchitectureGroup when node.As<ArchitectureGroup>() is var group => new("group", group.TitleSpan, group.IdSpan, Rename | Delete | AddAfter | Move),
            SyntaxKind.ArchitectureService when node.As<ArchitectureService>() is var service => new("service", service.TitleSpan, service.IdSpan, Whole),
            SyntaxKind.ArchitectureJunction when node.As<ArchitectureJunction>() is var junction => new("junction", default, junction.IdSpan, Delete | AddAfter | Move),
            SyntaxKind.ArchitectureEdge when node.As<ArchitectureEdge>() is var edge => new("link", edge.TitleSpan, default, Delete | Move | (edge.TitleSpan.IsEmpty ? None : Rename)),
            SyntaxKind.BlockNode when node.As<BlockNode>() is var block => new("block", block.FirstMention.HasLabel ? block.FirstMention.LabelSpan : default, block.IdSpan, Whole),
            SyntaxKind.BlockComposite when node.As<BlockComposite>() is var composite => new("group", composite.LabelSpan, composite.IdSpan, Delete | AddAfter | Move | (composite.IdSpan.IsEmpty ? None : Rename)),
            SyntaxKind.BlockSpace => new("space", default, default, Delete | AddAfter | Move),
            SyntaxKind.BlockEdge when node.As<BlockEdge>() is var edge => new("link", edge.LabelSpan, default, Delete | (edge.LabelSpan.IsEmpty ? None : Rename)),
            SyntaxKind.C4Element => new("element", Argument(node, 1), Argument(node, 0), Whole),
            SyntaxKind.C4Boundary => new("boundary", Argument(node, 1), Argument(node, 0), Whole),
            SyntaxKind.C4Relationship => new("link", Argument(node, 2), default, Rename | Delete | Move),
            SyntaxKind.C4BetaElement when node.As<C4BetaElement>() is var element => new("element", element.NameSpan, element.IdSpan, Rename | Delete | Move),
            SyntaxKind.C4BetaRelation when node.As<C4BetaRelation>() is var relation => new("link", relation.DescriptionSpan, default, Delete | Move | (relation.DescriptionSpan.IsEmpty ? None : Rename)),
            SyntaxKind.CartesianAxis when node.As<CartesianAxis>() is var axis => new("axis", axis.TitleSpan, default, axis.TitleSpan.IsEmpty ? None : Rename),
            SyntaxKind.CartesianCategory => new("category", node.As<CartesianCategory>().TextSpan, default, Rename),
            SyntaxKind.CartesianSeries when node.As<CartesianSeries>() is var series => new("series", series.NameSpan, default, Delete | AddAfter | Move | (series.NameSpan.IsEmpty ? None : Rename)),
            SyntaxKind.CartesianValue => new("value", node.As<CartesianValue>().ValueSpan, default, Rename),
            // The domains are five fixed names.
            SyntaxKind.CynefinDomain => new("domain", node.As<CynefinDomain>().NameSpan, default, Delete | AddAfter),
            SyntaxKind.CynefinItem => new("item", node.As<CynefinItem>().LabelSpan, default, Whole),
            SyntaxKind.CynefinTransition when node.As<CynefinTransition>() is var transition => new("link", transition.LabelSpan, default, Delete | Move | (transition.LabelSpan.IsEmpty ? None : Rename)),
            // Its number says where a frame stands, not its line.
            SyntaxKind.EventModelingFrame => new("frame", node.As<EventModelingFrame>().NameSpan, default, Rename | Delete | AddAfter),
            SyntaxKind.GanttSection => new("section", node.As<GanttSection>().NameSpan, default, Whole),
            SyntaxKind.GanttTask => new("task", node.As<GanttTask>().LabelSpan, default, Whole),
            SyntaxKind.GitCommit => new("commit", node.As<GitCommit>().IdSpan, default, Delete | AddAfter | Move | (node.As<GitCommit>().IdSpan.IsEmpty ? None : Rename)) { IsName = true },
            SyntaxKind.GitBranch => new("branch", node.As<GitBranch>().NameSpan, default, Rename | Delete | AddAfter) { IsName = true },
            // To take one of these out gives what follows another branch.
            SyntaxKind.GitCheckout => new("checkout", default, node.As<GitCheckout>().NameSpan, AddAfter),
            SyntaxKind.GitMerge => new("merge", default, node.As<GitMerge>().NameSpan, Delete | AddAfter),
            SyntaxKind.GitCherryPick => new("cherry-pick", default, node.As<GitCherryPick>().IdSpan, Delete | AddAfter),
            SyntaxKind.IshikawaNode => new("cause", node.As<IshikawaNode>().TextSpan, default, Whole),
            SyntaxKind.JourneySection => new("section", node.As<JourneySection>().NameSpan, default, Whole),
            SyntaxKind.JourneyTask => new("task", node.As<JourneyTask>().NameSpan, default, Whole),
            // A key made of a list or an object is no text.
            SyntaxKind.JsonMember => new("member", node.As<JsonMember>().RawKeySpan, default, node.As<JsonMember>().TryGetKeyValue(out _) ? Delete | AddAfter | Move : Whole),
            SyntaxKind.JsonDatum when IsInKey(node) => default,
            SyntaxKind.JsonDatum when node.As<JsonDatum>().Kind is not (JsonDatumKind.Object or JsonDatumKind.Array) => new("value", node.Span, default, Rename | (node.Parent.Kind == SyntaxKind.JsonDatum ? Delete | AddAfter | Move : None)),
            SyntaxKind.JsonDatum when node.Parent.Kind == SyntaxKind.JsonDatum => new("value", default, default, Delete | AddAfter | Move),
            SyntaxKind.KanbanColumn when node.As<KanbanColumn>() is var column => new("column", column.LabelSpan.IsEmpty ? column.IdSpan : column.LabelSpan, default, Whole),
            SyntaxKind.KanbanCard when node.As<KanbanCard>() is var card => new("card", card.LabelSpan.IsEmpty ? card.IdSpan : card.LabelSpan, default, Whole),
            SyntaxKind.MindmapNode when node.As<MindmapNode>() is var topic => new("topic", topic.LabelSpan.IsEmpty ? topic.IdSpan : topic.LabelSpan, default, Whole),
            // Bits that are written as places stay where they are.
            SyntaxKind.PacketField => new("field", node.As<PacketField>().LabelSpan, default, Rename | Delete | AddAfter | (node.Text is ['+', ..] ? Move : None)),
            SyntaxKind.PieSlice => new("slice", node.As<PieSlice>().LabelSpan, default, Whole),
            SyntaxKind.QuadrantAxis => new("axis", node.As<QuadrantAxis>().LowSpan, default, Rename | Delete),
            SyntaxKind.QuadrantLabel => new("quadrant", node.As<QuadrantLabel>().TextSpan, default, Rename | Delete),
            SyntaxKind.QuadrantPoint => new("point", node.As<QuadrantPoint>().NameSpan, default, Whole),
            // The values of each curve are in the order of the axes.
            SyntaxKind.RadarAxis when node.As<RadarAxis>() is var axis => new("axis", axis.LabelSpan, axis.IdSpan, Rename),
            SyntaxKind.RadarCurve when node.As<RadarCurve>() is var curve => new("curve", curve.LabelSpan, curve.IdSpan, Whole),
            SyntaxKind.RadarValue => new("value", node.As<RadarValue>().ValueSpan, default, Rename),
            SyntaxKind.RailroadRule => new("rule", node.As<RailroadRule>().NameSpan, default, Whole) { IsName = true },
            SyntaxKind.RailroadElement when !node.As<RailroadElement>().TextSpan.IsEmpty => new("symbol", node.As<RailroadElement>().TextSpan, default, Rename),
            SyntaxKind.RequirementDefinition => new("requirement", node.As<RequirementDefinition>().NameSpan, default, Whole) { IsName = true },
            SyntaxKind.RequirementRelationship => new("link", default, default, Delete | Move),
            SyntaxKind.SankeyNode => new("node", node.As<SankeyNode>().NameSpan, default, Rename | Delete | AddAfter) { IsName = true },
            SyntaxKind.SankeyLink => new("link", node.As<SankeyLink>().ValueSpan, default, Rename | Delete | Move),
            SyntaxKind.TimelineSection => new("section", node.As<TimelineSection>().NameSpan, default, Whole),
            SyntaxKind.TimelinePeriod => new("period", node.As<TimelinePeriod>().TextSpan, default, Whole),
            SyntaxKind.TimelineEvent => new("event", node.As<TimelineEvent>().TextSpan, default, Whole),
            SyntaxKind.TreeViewNode => new("entry", node.As<TreeViewNode>().NameSpan, default, Whole),
            SyntaxKind.TreemapItem => new("part", node.As<TreemapItem>().LabelSpan, default, Whole),
            SyntaxKind.UsecaseElement when node.As<UsecaseElement>() is var element => new("element", element.HasLabel ? element.LabelSpan : default, element.IdSpan, node.Parent.Kind == SyntaxKind.UsecaseRelation ? Rename | Delete | AddAfter : Whole) {
                IsImplied = node.Parent.Kind == SyntaxKind.UsecaseRelation,
            },
            SyntaxKind.UsecaseBoundary when node.As<UsecaseBoundary>() is var boundary => new("boundary", boundary.TitleSpan, boundary.IdSpan, Delete | AddAfter | Move | (boundary.TitleSpan.IsEmpty ? None : Rename)),
            SyntaxKind.UsecaseRelation when node.As<UsecaseRelation>() is var relation => new("link", relation.LabelSpan, default, Delete | Move | (relation.LabelSpan.IsEmpty ? None : Rename)),
            SyntaxKind.UsecaseNote => new("note", node.As<UsecaseNote>().TextSpan, default, Rename | Delete | Move),
            SyntaxKind.VennArea => new(node.As<VennArea>().IsUnion ? "union" : "set", node.As<VennArea>().LabelSpan, default, Delete | AddAfter | Move | (node.As<VennArea>().LabelSpan.IsEmpty ? None : Rename)),
            SyntaxKind.VennMember => new("name", node.As<VennMember>().NameSpan, default, Rename) { IsName = true },
            SyntaxKind.VennText => new("text", node.As<VennText>().LabelSpan, node.As<VennText>().IdSpan, Rename | Delete | Move),
            SyntaxKind.WardleyComponent => new("component", node.As<WardleyComponent>().NameSpan, default, Whole) { IsName = true },
            SyntaxKind.WardleyPipeline => new("pipeline", default, node.As<WardleyPipeline>().NameSpan, Delete),
            SyntaxKind.WardleyLink when node.As<WardleyLink>() is var link => new("link", link.LabelSpan, default, Delete | Move | (link.LabelSpan.IsEmpty ? None : Rename)),
            SyntaxKind.WardleyEvolve => new("evolve", default, node.As<WardleyEvolve>().NameSpan, Delete),
            SyntaxKind.WardleyMark => new("note", node.As<WardleyMark>().TextSpan, default, Delete | (node.As<WardleyMark>().TextSpan.IsEmpty ? None : Rename)),
            SyntaxKind.ZenUmlParticipant when node.As<ZenUmlParticipant>() is var participant => new("participant", participant.LabelSpan.IsEmpty ? participant.NameSpan : participant.LabelSpan, default, participant.IsExplicit ? Whole : Rename | Delete | AddAfter) {
                IsName = participant.LabelSpan.IsEmpty || participant.LabelSpan == participant.Canonical.NameSpan || participant.LabelSpan == participant.NameSpan,
                IsImplied = !participant.IsExplicit,
            },
            SyntaxKind.ZenUmlStatement when node.As<ZenUmlStatement>() is var statement => new("message", statement.LabelSpan.IsEmpty ? statement.MethodSpan : statement.LabelSpan, default,
                Delete | Move | (statement.LabelSpan.IsEmpty && statement.MethodSpan.IsEmpty ? None : Rename)),
            _ => default,
        };
        return item.Kind is not null;
    }

    /// <summary>The names in a statement that say another one.</summary>
    public static (SourceSpan First, SourceSpan Second) References(SyntaxNode node) => node.Kind switch {
        SyntaxKind.ArchitectureEdge => (node.As<ArchitectureEdge>().FromSpan, node.As<ArchitectureEdge>().ToSpan),
        SyntaxKind.ArchitectureGroup => (node.As<ArchitectureGroup>().ParentSpan, default),
        SyntaxKind.ArchitectureService => (node.As<ArchitectureService>().ParentSpan, default),
        SyntaxKind.ArchitectureJunction => (node.As<ArchitectureJunction>().ParentSpan, default),
        SyntaxKind.BlockEdge => (node.As<BlockEdge>().FromSpan, node.As<BlockEdge>().ToSpan),
        SyntaxKind.C4Relationship => (Argument(node, 0), Argument(node, 1)),
        SyntaxKind.C4BetaRelation => (node.As<C4BetaRelation>().FromSpan, node.As<C4BetaRelation>().ToSpan),
        SyntaxKind.GitCheckout => (node.As<GitCheckout>().NameSpan, default),
        SyntaxKind.GitMerge => (node.As<GitMerge>().NameSpan, default),
        SyntaxKind.GitCherryPick => (node.As<GitCherryPick>().IdSpan, node.As<GitCherryPick>().ParentSpan),
        SyntaxKind.GanttReference => (node.As<GanttReference>().IdSpan, default),
        SyntaxKind.RailroadElement => (node.As<RailroadElement>().TextSpan, default),
        SyntaxKind.RequirementRelationship => (node.As<RequirementRelationship>().FromSpan, node.As<RequirementRelationship>().ToSpan),
        SyntaxKind.SankeyLink => (node.As<SankeyLink>().FromSpan, node.As<SankeyLink>().ToSpan),
        SyntaxKind.UsecaseRelation => Ends(node.As<UsecaseRelation>()),
        SyntaxKind.UsecaseNote => (node.As<UsecaseNote>().TargetSpan, default),
        SyntaxKind.VennMember => (node.As<VennMember>().NameSpan, default),
        SyntaxKind.WardleyLink => (node.As<WardleyLink>().FromSpan, node.As<WardleyLink>().ToSpan),
        SyntaxKind.WardleyEvolve => (node.As<WardleyEvolve>().NameSpan, default),
        SyntaxKind.WardleyPipeline => (node.As<WardleyPipeline>().NameSpan, default),
        SyntaxKind.ZenUmlParticipant => (node.As<ZenUmlParticipant>().NameSpan, default),
        SyntaxKind.ZenUmlReference => (node.As<ZenUmlReference>().NameSpan, default),
        SyntaxKind.StyleStatement => (node.As<StyleStatement>().TargetsSpan, default),
        SyntaxKind.StyleClassAssignment => (node.As<StyleClassAssignment>().TargetsSpan, default),
        _ => default,
    };

    /// <summary>What a node stands in: a text of a Venn diagram in its set, which the tree does not say.</summary>
    public static SyntaxNode Around(SyntaxNode node) =>
        node.Kind == SyntaxKind.VennText && node.As<VennText>().TryGetArea(out VennArea area) ? area.Node : node.Parent;

    private static bool IsInKey(SyntaxNode node) {
        while (node.Kind == SyntaxKind.JsonDatum)
            node = node.Parent;
        return node.Kind == SyntaxKind.JsonKey;
    }

    private static (SourceSpan, SourceSpan) Ends(UsecaseRelation relation) {
        SourceSpan first = default;
        foreach (UsecaseElement end in relation.Ends) {
            if (!first.IsEmpty)
                return (first, end.IdSpan);
            first = end.IdSpan;
        }
        return (first, default);
    }

    /// <summary>The text of what is not written as other labels are: keys, values and names of a table.</summary>
    public static string? Text(SyntaxNode node) => node.Kind switch {
        SyntaxKind.JsonMember => node.As<JsonMember>().GetKeyText(),
        SyntaxKind.JsonDatum when node.As<JsonDatum>() is { Kind: JsonDatumKind.String } text => text.GetString(),
        SyntaxKind.SankeyNode when node.As<SankeyNode>() is var name && name.Name.Contains("\"\"", StringComparison.Ordinal) => name.Name.ToString().Replace("\"\"", "\"", StringComparison.Ordinal),
        _ => null,
    };

    /// <summary>
    /// The statement of an item, where the tree has less, or has more: a group of an architecture diagram ends behind all that is in it,
    /// wherever that is written, and an actor or a participant starts at its name.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="node">The item.</param>
    /// <param name="alone">Whether no other is declared on its line.</param>
    public static SourceSpan Statement(string source, SyntaxNode node, bool alone) {
        SourceSpan span = node.Span;
        if (node.Kind is not (SyntaxKind.ArchitectureGroup or SyntaxKind.UsecaseElement or SyntaxKind.ZenUmlParticipant or SyntaxKind.RadarCurve))
            return span;
        int from = span.Start == 0 ? 0 : source.LastIndexOf('\n', span.Start - 1) + 1, to = source.AsSpan(span.Start).IndexOfAny('\r', '\n');
        to = to < 0 ? source.Length : span.Start + to;
        ReadOnlySpan<char> before = source.AsSpan(from, span.Start - from).TrimStart(), line = source.AsSpan(span.Start, to - span.Start);
        int start = span.Start - before.Length;
        switch (node.Kind) {
            case SyntaxKind.ArchitectureGroup:
                return new(span.Start, (line.IndexOf("%%") is >= 0 and var comment ? line[..comment] : line).TrimEnd().Length);
            case SyntaxKind.RadarCurve:
                return before.TrimEnd() is "curve" && source.AsSpan(span.End, Math.Max(0, to - span.End)).TrimStart() is not [',', ..] ? SourceSpan.FromBounds(start, span.End) : span;
            case SyntaxKind.UsecaseElement:
                return node.Parent.Kind != SyntaxKind.UsecaseRelation && before.TrimEnd() is "actor" && source.AsSpan(span.End, Math.Max(0, to - span.End)).IndexOf(',') < 0
                    ? SourceSpan.FromBounds(start, span.End) : span;
            default:
                if (!alone || !node.As<ZenUmlParticipant>().IsDeclaration || before is not ([] or ['@', ..]) || line.ContainsAny('{', '}'))
                    return span;
                return new(start, before.Length + (line.IndexOf("//") is >= 0 and var note ? line[..note] : line).TrimEnd().Length);
        }
    }

    /// <summary>
    /// The statement of a step of an agentflow, when it has one that says nothing else: its id with a text in brackets, <c>@{ … }</c> and
    /// <c>:::class</c>. False where a link names it first.
    /// </summary>
    public static bool TryStep(string source, SourceSpan id, out SourceSpan statement) {
        int from = id.Start == 0 ? 0 : source.LastIndexOf('\n', id.Start - 1) + 1, at = id.End;
        ReadOnlySpan<char> before = source.AsSpan(from, id.Start - from).TrimStart();
        for (int start = -1; start != at;) {
            start = at;
            if (source.AsSpan(at) is ['[' or '(' or '{' or '>', ..] or ['@', '{', ..]) {
                at = Closed(source, at);
            }
            else if (source.AsSpan(at) is [':', ':', ':', ..]) {
                at += 3;
                while (at < source.Length && (char.IsLetterOrDigit(source[at]) || source[at] is '_' or '-'))
                    at++;
            }
        }
        statement = SourceSpan.FromBounds(id.Start - before.Length, at);
        ReadOnlySpan<char> behind = source.AsSpan(at);
        behind = (behind.IndexOf('\n') is >= 0 and var end ? behind[..end] : behind).Trim();
        return before.TrimEnd() is "" or "connector" && behind is [] or ";" or ['%', '%', ..];
    }

    // Behind the bracket that closes the one at a place; what stands in quotes closes none.
    private static int Closed(string source, int at) {
        int depth = 0;
        for (int i = at; i < source.Length; i++) {
            switch (source[i]) {
                case '"' when source.IndexOf('"', i + 1) is >= 0 and var quote:
                    i = quote;
                    break;
                case '[' or '(' or '{':
                case '>' when i == at:
                    depth++;
                    break;
                case ']' or ')' or '}' when --depth == 0:
                    return i + 1;
            }
        }
        return at;
    }

    private static SourceSpan Argument(SyntaxNode call, int index) {
        foreach (SyntaxNode node in call.Children()) {
            if (node.Kind == SyntaxKind.C4Argument && node.As<C4Argument>().NameSpan.IsEmpty && index-- == 0)
                return node.As<C4Argument>().ValueSpan;
        }
        return default;
    }
}
