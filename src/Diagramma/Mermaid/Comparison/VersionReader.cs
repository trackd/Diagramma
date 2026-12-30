using System.Buffers;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Diagramma.Mermaid.Diagrams.Agentflow;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Diagrams.Cartesian;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Diagrams.Entity;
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
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Diagrams.State;
using Diagramma.Mermaid.Diagrams.Timeline;
using Diagramma.Mermaid.Diagrams.TreeView;
using Diagramma.Mermaid.Diagrams.Treemap;
using Diagramma.Mermaid.Diagrams.Usecase;
using Diagramma.Mermaid.Diagrams.Venn;
using Diagramma.Mermaid.Diagrams.Wardley;
using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Mermaid.Syntax;

namespace Diagramma.Mermaid.Comparison;

/// <summary>
/// Reads the elements, groups and links of a document of any type, in the order of its tree. The title, the direction, settings, styles, classes and
/// click actions are none of them, so two versions that differ only there have no changes.
/// </summary>
internal sealed class VersionReader {
    private readonly MermaidDocument _document;
    private readonly List<VersionPart> _parts = [];
    /// <summary>Behind the last part that was read inside each.</summary>
    private readonly List<int> _ends = [];
    /// <summary>What other statements add to a row, such as <c>Order : +pay()</c>, and the part of each row.</summary>
    private readonly ulong[] _folds;
    private readonly int[] _partOfRow;
    private readonly List<(int Row, SourceSpan Label)> _labels = [];
    /// <summary>The first element of each id, then of each group; and the one mention that stands for a use case or a ZenUML participant.</summary>
    private readonly Dictionary<ulong, int> _elements = [];
    private readonly Dictionary<ulong, int> _groups = [];
    private readonly List<VersionMember> _members = [];
    private readonly List<SourceSpan> _holes = [];
    /// <summary>The number of the region of a state that is being read, and the branch that commits go to.</summary>
    private int _region, _branch = -1;

    private VersionReader(MermaidDocument document) {
        _document = document;
        _folds = ArrayPool<ulong>.Shared.Rent(document.NodeCount);
        _partOfRow = ArrayPool<int>.Shared.Rent(document.NodeCount);
        _folds.AsSpan().Clear();
        _partOfRow.AsSpan().Fill(-1);
    }

    /// <exception cref="InsufficientExecutionStackException">The source nests too deeply.</exception>
    public static DiagramVersion Read(MermaidDocument document, string source) {
        var reader = new VersionReader(document);
        try {
            reader.Walk(document.Root, -1);
            VersionPart[] parts = reader.Finish();
            // Until now they had the syntax row of their owner.
            return new(source, parts, [.. reader._members.Select(member => member with { Part = reader._partOfRow[member.Part] }).Where(static member => member.Part >= 0)]);
        }
        finally {
            ArrayPool<ulong>.Shared.Return(reader._folds);
            ArrayPool<int>.Shared.Return(reader._partOfRow);
        }
    }

    private void Walk(SyntaxNode parent, int inside) {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        int around = _region;
        _region = 0;
        foreach (SyntaxNode node in parent.Children()) {
            if (node.Kind == SyntaxKind.StateRegion) {
                int regions = ++_region;
                WalkRegion(node, inside, regions);
                _region = regions;
                continue;
            }
            if (node.Kind is SyntaxKind.JsonKey or SyntaxKind.FrontMatter or SyntaxKind.Directive)
                continue;
            int count = _parts.Count, part = Read(node, inside);
            int holder = part >= 0 && (_parts[part].Kind != DiagramPartKind.Link || node.Kind == SyntaxKind.ZenUmlStatement) ? part : inside;
            if (node.Kind != SyntaxKind.RailroadRule)
                Walk(node, holder);
            if (_parts.Count == count)
                continue;
            _ends[count] = _parts.Count;
            if (part == count && _parts[part].Content == 0)
                ReadContent(part);
        }
        _region = around;
    }

    // A marker is known by its region; the regions of a state inside start again.
    private void WalkRegion(SyntaxNode region, int inside, int number) {
        foreach (SyntaxNode node in region.Children()) {
            _region = number;
            int count = _parts.Count, part = Read(node, inside);
            Walk(node, part >= 0 && _parts[part].Kind != DiagramPartKind.Link ? part : inside);
            if (_parts.Count > count)
                _ends[count] = _parts.Count;
        }
    }

    private static int Row(int row) => -2 - row;

    private VersionPart[] Finish() {
        Span<VersionPart> parts = CollectionsMarshal.AsSpan(_parts);
        foreach ((int row, SourceSpan label) in _labels) {
            if (_partOfRow[row] is >= 0 and var part)
                SetLabel(ref parts[part], label);
        }
        foreach (ref VersionPart part in parts) {
            part.Group = Resolve(part.Group);
            if (_folds[part.Row] is not 0 and var more) {
                part.Content = TextHash.Add(part.Content, more);
                part.Telling = true;
            }
            part.FromPart = part.FromPart < -1 ? Resolve(part.FromPart) : Find(part.FromHash);
            part.ToPart = part.ToPart < -1 ? Resolve(part.ToPart) : Find(part.ToHash);
        }
        return _parts.ToArray();
    }

    private int Resolve(int place) => place < -1 ? _partOfRow[-2 - place] : place;

    private int Find(ulong id) => id == 0 ? -1 : _elements.TryGetValue(id, out int at) || _groups.TryGetValue(id, out at) ? at : -1;

    /// <summary>Reads one node: the part it is, or -1 when it is none.</summary>
    private int Read(SyntaxNode node, int inside) {
        switch (node.Kind) {
            case SyntaxKind.FlowchartSubgraph:
            case SyntaxKind.FlowchartNode: {
                var box = node.As<FlowchartNode>();
                ulong content = 1 + (ulong)box.Shape;
                if (_document.Type == DiagramType.Agentflow) {
                    inside = node.As<AgentflowNode>().TryGetParent(out AgentflowNode flow) ? Row(flow.Node.Index) : -1;
                    // Its text can also be a number in its metadata.
                    content = TextHash.Add(content, TextHash.Of(node.As<AgentflowNode>().GetLabelText()));
                }
                return Formed(Add(node, box.IsSubgraph ? DiagramPartKind.Group : DiagramPartKind.Element, inside, box.IdSpan, box.HasLabel ? box.LabelSpan : default,
                    content), (byte)box.Shape);
            }
            case SyntaxKind.FlowchartNodeProperty when node.As<FlowchartNodeProperty>() is var property && property.Node.Parent.Kind != SyntaxKind.FlowchartEdge:
                if (_document.Text(property.KeySpan) is not ("label" or "shape"))
                    Fold(node.Parent.Index, Hash(property.KeySpan, property.ValueSpan));
                return -1;
            case SyntaxKind.FlowchartEdge: {
                var edge = node.As<FlowchartEdge>();
                int part = Join(node, inside, (Row(edge.From.Node.Index), edge.FromSpan), (Row(edge.To.Node.Index), edge.ToSpan), edge.HasLabel ? edge.LabelSpan : default,
                    1 + (ulong)edge.Line + ((ulong)edge.FromEnd << 8) + ((ulong)edge.ToEnd << 16));
                // Its node starts behind the first name.
                if (!edge.FromSpan.IsEmpty && edge.FromSpan.Start < edge.ToSpan.Start)
                    CollectionsMarshal.AsSpan(_parts)[part].Span = SourceSpan.FromBounds(edge.FromSpan.Start, edge.ToSpan.End);
                CollectionsMarshal.AsSpan(_parts)[part].Operator = edge.OperatorSpan;
                return part;
            }
            case SyntaxKind.EmbeddedDiagram:
                if (inside >= 0)
                    Fold(_parts[inside].Row, TextHash.AddText(1, node.Text));
                return -1;

            case SyntaxKind.SequenceBox:
                return Add(node, DiagramPartKind.Group, inside, default, node.As<SequenceBox>().LabelSpan, 1);
            case SyntaxKind.SequenceParticipant: {
                var participant = node.As<SequenceParticipant>();
                return Formed(Add(node, DiagramPartKind.Element, participant.TryGetBox(out SequenceBox box) ? Row(box.Node.Index) : -1, participant.IdSpan,
                    participant.HasAlias ? participant.AliasSpan : default, 1 + (ulong)participant.Kind, ordered: true), (byte)participant.Kind);
            }
            case SyntaxKind.SequenceMessage: {
                var message = node.As<SequenceMessage>();
                int part = Join(node, inside, (Row(message.From.Node.Index), message.FromSpan), (Row(message.To.Node.Index), message.ToSpan), message.TextSpan,
                    TextHash.AddText(1 + (ulong)message.Activation, message.Operator), ordered: true);
                CollectionsMarshal.AsSpan(_parts)[part].Operator = message.OperatorSpan;
                return part;
            }
            case SyntaxKind.SequenceNote: {
                var note = node.As<SequenceNote>();
                return About(Add(node, DiagramPartKind.Element, inside, default, note.TextSpan, TextHash.Add(Hash(note.FirstSpan, note.SecondSpan), (ulong)note.Placement), ordered: true), note.FirstSpan, note.SecondSpan);
            }
            case SyntaxKind.SequenceBlock:
                return Add(node, DiagramPartKind.Group, inside, default, node.As<SequenceBlock>().LabelSpan, 1 + (ulong)node.As<SequenceBlock>().Kind, ordered: true);
            case SyntaxKind.SequenceBranch:
                return Add(node, DiagramPartKind.Group, inside, default, node.As<SequenceBranch>().LabelSpan, 1 + (ulong)node.As<SequenceBranch>().Kind, ordered: true);
            case SyntaxKind.SequenceActivation when node.As<SequenceActivation>().TryGetParticipant(out SequenceParticipant active):
                Fold(active.Node.Index, node.As<SequenceActivation>().IsActivate ? 1ul : 2);
                return -1;
            case SyntaxKind.SequenceDestroy when node.As<SequenceDestroy>().TryGetParticipant(out SequenceParticipant destroyed):
                Fold(destroyed.Node.Index, 3);
                return -1;

            case SyntaxKind.ClassNamespace: {
                var space = node.As<ClassNamespace>();
                return Add(node, DiagramPartKind.Group, inside, space.NameSpan, space.HasLabel ? space.LabelSpan : default, 1);
            }
            case SyntaxKind.ClassNode:
                return Add(node, DiagramPartKind.Element, inside, node.As<ClassNode>().IdSpan, default, 1);
            case SyntaxKind.ClassDeclaration when node.As<ClassDeclaration>() is var declared:
                if (declared.HasLabel)
                    _labels.Add((declared.Owner.Node.Index, declared.LabelSpan));
                if (declared.HasGenerics)
                    Fold(declared.Owner.Node.Index, Hash(declared.GenericsSpan, default));
                return -1;
            case SyntaxKind.ClassAnnotation:
                _members.Add(new(node.As<ClassAnnotation>().Owner.Node.Index, default, node.As<ClassAnnotation>().NameSpan, node.Kind));
                Fold(node.As<ClassAnnotation>().Owner.Node.Index, Hash(node.As<ClassAnnotation>().NameSpan, default));
                return -1;
            case SyntaxKind.ClassMember:
                _members.Add(new(node.As<ClassMember>().Owner.Node.Index, MemberName(node.As<ClassMember>()), node.As<ClassMember>().TextSpan, node.Kind));
                Fold(node.As<ClassMember>().Owner.Node.Index, Hash(node.As<ClassMember>().TextSpan, default));
                return -1;
            case SyntaxKind.ClassRelation: {
                var relation = node.As<ClassRelation>();
                return Join(node, inside, (Row(relation.From.Node.Index), relation.FromSpan), (Row(relation.To.Node.Index), relation.ToSpan), relation.LabelSpan,
                    TextHash.AddText(Hash(relation.HasFromCardinality ? relation.FromCardinalitySpan : default, relation.HasToCardinality ? relation.ToCardinalitySpan : default), relation.Operator));
            }
            case SyntaxKind.ClassNote:
                return About(Add(node, DiagramPartKind.Element, inside, default, node.As<ClassNote>().TextSpan, Hash(node.As<ClassNote>().TargetSpan, default)), node.As<ClassNote>().TargetSpan, default);

            case SyntaxKind.StateNode: {
                var state = node.As<StateNode>();
                int part = Add(node, DiagramPartKind.Element, inside, state.IsMarker ? default : state.IdSpan, state.HasLabel && !state.IsMarker ? state.LabelSpan : default, 1 + (ulong)state.Kind);
                if (state.IsMarker)
                    CollectionsMarshal.AsSpan(_parts)[part].IdHash = TextHash.Add(TextHash.Add((ulong)state.Kind, inside < 0 ? 1 : _parts[inside].IdHash), (ulong)Math.Max(_region, 1));
                return Formed(part, (byte)state.Kind);
            }
            case SyntaxKind.StateComposite: {
                StateNode state = node.As<StateComposite>().State;
                return Add(node, DiagramPartKind.Group, inside, state.IdSpan, state.HasLabel ? state.LabelSpan : default, 1);
            }
            case SyntaxKind.StateDescription:
                Fold(node.As<StateDescription>().State.Node.Index, Hash(node.As<StateDescription>().TextSpan, default));
                return -1;
            case SyntaxKind.StateTransition: {
                var transition = node.As<StateTransition>();
                return Join(node, inside, (Row(transition.From.Node.Index), transition.FromSpan), (Row(transition.To.Node.Index), transition.ToSpan), transition.LabelSpan, 1);
            }
            case SyntaxKind.StateNote: {
                var note = node.As<StateNote>();
                return About(Add(node, DiagramPartKind.Element, inside, note.IdSpan, note.TextSpan, TextHash.Add(Hash(note.TargetSpan, default), note.IsLeft ? 1ul : 0)), note.TargetSpan, default);
            }

            case SyntaxKind.EntitySubgraph: {
                var group = node.As<EntitySubgraph>();
                return Add(node, DiagramPartKind.Group, inside, group.NameSpan, group.TitleSpan == group.NameSpan ? default : group.TitleSpan, 1);
            }
            case SyntaxKind.EntityNode:
                return Add(node, DiagramPartKind.Element, inside, node.As<EntityNode>().NameSpan, default, 1);
            case SyntaxKind.EntityDeclaration when node.As<EntityDeclaration>() is { HasAlias: true } declared:
                _labels.Add((declared.Entity.Node.Index, declared.AliasSpan));
                return -1;
            case SyntaxKind.EntityField:
                _members.Add(new(node.As<EntityField>().Owner.Node.Index, node.As<EntityField>().NameSpan, node.Span, node.Kind));
                Fold(node.As<EntityField>().Owner.Node.Index, Hash(node.Span, default));
                return -1;
            case SyntaxKind.EntityRelationship: {
                var relation = node.As<EntityRelationship>();
                return Join(node, inside, (Row(relation.FromTarget.Index), relation.FromSpan), (Row(relation.ToTarget.Index), relation.ToSpan), relation.LabelSpan, TextHash.AddText(1, relation.Operator));
            }

            case SyntaxKind.ArchitectureGroup:
                return About(Add(node, DiagramPartKind.Group, inside, node.As<ArchitectureGroup>().IdSpan, node.As<ArchitectureGroup>().TitleSpan, Hash(node.As<ArchitectureGroup>().IconSpan, default)), default, node.As<ArchitectureGroup>().ParentSpan);
            case SyntaxKind.ArchitectureService:
                return About(Add(node, DiagramPartKind.Element, inside, node.As<ArchitectureService>().IdSpan, node.As<ArchitectureService>().TitleSpan, Hash(node.As<ArchitectureService>().IconSpan, default)), default, node.As<ArchitectureService>().ParentSpan);
            case SyntaxKind.ArchitectureJunction:
                return About(Add(node, DiagramPartKind.Element, inside, node.As<ArchitectureJunction>().IdSpan, default, 1), default, node.As<ArchitectureJunction>().ParentSpan);
            case SyntaxKind.ArchitectureEdge: {
                var edge = node.As<ArchitectureEdge>();
                return Join(node, inside, edge.FromSpan, edge.ToSpan, edge.TitleSpan);
            }

            case SyntaxKind.BlockNode: {
                var block = node.As<BlockNode>();
                return Add(node, DiagramPartKind.Element, inside, block.IdSpan, !block.FirstMention.ArrowLabelSpan.IsEmpty ? block.FirstMention.ArrowLabelSpan : block.FirstMention.HasLabel ? block.FirstMention.LabelSpan : default, ordered: true);
            }
            case SyntaxKind.BlockComposite:
                return Add(node, DiagramPartKind.Group, inside, node.As<BlockComposite>().IdSpan, node.As<BlockComposite>().LabelSpan, 1 + (ulong)node.As<BlockComposite>().Columns, ordered: true);
            case SyntaxKind.BlockSpace:
                return Add(node, DiagramPartKind.Element, inside, default, default, 1 + (ulong)node.As<BlockSpace>().Columns, ordered: true);
            case SyntaxKind.BlockEdge: {
                var edge = node.As<BlockEdge>();
                return Join(node, inside, edge.FromSpan, edge.ToSpan, edge.LabelSpan, 1 + (ulong)edge.Line + ((ulong)edge.FromEnd << 8) + ((ulong)edge.ToEnd << 16));
            }

            case SyntaxKind.C4Element:
                return Add(node, DiagramPartKind.Element, inside, Argument(node, 0), Argument(node, 1));
            case SyntaxKind.C4Boundary:
                return Add(node, DiagramPartKind.Group, inside, Argument(node, 0), Argument(node, 1));
            case SyntaxKind.C4Relationship:
                return Join(node, inside, Argument(node, 0), Argument(node, 1), Argument(node, 2));
            case SyntaxKind.C4BetaElement: {
                var element = node.As<C4BetaElement>();
                return Add(node, element.IsBoundary ? DiagramPartKind.Group : DiagramPartKind.Element, inside, element.IdSpan, element.NameSpan);
            }
            case SyntaxKind.C4BetaRelation: {
                var relation = node.As<C4BetaRelation>();
                return Join(node, inside, relation.FromSpan, relation.ToSpan, relation.DescriptionSpan);
            }

            case SyntaxKind.CartesianAxis:
                return Add(node, DiagramPartKind.Element, inside, FirstWord(node.Span), node.As<CartesianAxis>().TitleSpan);
            case SyntaxKind.CartesianCategory:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<CartesianCategory>().TextSpan, 1, ordered: true);
            case SyntaxKind.CartesianSeries:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<CartesianSeries>().NameSpan, ordered: true);

            case SyntaxKind.CynefinDomain:
                return Add(node, DiagramPartKind.Group, inside, node.As<CynefinDomain>().NameSpan, default, 1);
            case SyntaxKind.CynefinItem:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<CynefinItem>().LabelSpan);
            case SyntaxKind.CynefinTransition: {
                var transition = node.As<CynefinTransition>();
                return Join(node, inside, transition.FromSpan, transition.ToSpan, transition.LabelSpan);
            }

            case SyntaxKind.EventModelingFrame:
                return Add(node, DiagramPartKind.Element, inside, node.As<EventModelingFrame>().IdSpan, node.As<EventModelingFrame>().NameSpan, ordered: true);
            case SyntaxKind.EventModelingEntity:
                return Add(node, DiagramPartKind.Element, inside, node.As<EventModelingEntity>().NameSpan, default);
            case SyntaxKind.EventModelingDataBlock:
                return Add(node, DiagramPartKind.Element, inside, node.As<EventModelingDataBlock>().NameSpan, default);
            case SyntaxKind.EventModelingNote:
                return Add(node, DiagramPartKind.Element, inside, node.As<EventModelingNote>().FrameSpan, default);
            case SyntaxKind.EventModelingScenario:
                return Add(node, DiagramPartKind.Group, inside, node.As<EventModelingScenario>().FrameSpan, default);
            case SyntaxKind.EventModelingStep:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<EventModelingStep>().NameSpan, ordered: true);

            case SyntaxKind.GanttSection:
                return Add(node, DiagramPartKind.Group, inside, default, node.As<GanttSection>().NameSpan, 1, ordered: true);
            case SyntaxKind.GanttTask:
                return Add(node, DiagramPartKind.Element, inside, node.As<GanttTask>().IdSpan, node.As<GanttTask>().LabelSpan, ordered: true);

            case SyntaxKind.GitBranch:
                return _branch = Add(node, DiagramPartKind.Group, -1, node.As<GitBranch>().NameSpan, default);
            case SyntaxKind.GitCheckout:
                _branch = _groups.GetValueOrDefault(TextHash.Of(_document.Text(Bare(node.As<GitCheckout>().NameSpan))), -1);
                return -1;
            case SyntaxKind.GitCommit: {
                var commit = node.As<GitCommit>();
                return Add(node, DiagramPartKind.Element, _branch, commit.IdSpan, commit.HasId ? default : commit.MessageSpan.IsEmpty ? commit.TagSpan : commit.MessageSpan, ordered: true);
            }
            case SyntaxKind.GitMerge:
                return Add(node, DiagramPartKind.Element, _branch, node.As<GitMerge>().IdSpan, node.As<GitMerge>().NameSpan, ordered: true);
            case SyntaxKind.GitCherryPick:
                return Add(node, DiagramPartKind.Element, _branch, default, node.As<GitCherryPick>().IdSpan, ordered: true);

            case SyntaxKind.IshikawaNode:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<IshikawaNode>().TextSpan, 1, ordered: true);
            case SyntaxKind.JourneySection:
                return Add(node, DiagramPartKind.Group, inside, default, node.As<JourneySection>().NameSpan, 1, ordered: true);
            case SyntaxKind.JourneyTask:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<JourneyTask>().NameSpan, ordered: true);

            case SyntaxKind.JsonMember: {
                ulong value = 1;
                SourceSpan drawn = node.Span;
                foreach (JsonDatum datum in node.Children<JsonDatum>())
                    (value, drawn) = (Value(datum), datum.Node.Span);
                int part = Add(node, DiagramPartKind.Element, inside, default, node.As<JsonMember>().KeySpan, value);
                ref VersionPart member = ref CollectionsMarshal.AsSpan(_parts)[part];
                (member.Telling, member.Statement) = (value > 0xFF, drawn);
                return part;
            }
            case SyntaxKind.JsonDatum when node.Parent.Kind == SyntaxKind.JsonDatum:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<JsonDatum>().Kind is JsonDatumKind.Object or JsonDatumKind.Array ? default : node.Span, 1 + (ulong)node.As<JsonDatum>().Kind, ordered: true);

            case SyntaxKind.KanbanColumn when node.As<KanbanColumn>() is var column:
                return Add(node, DiagramPartKind.Group, inside, column.HasBrackets ? column.IdSpan : default, column.LabelSpan.IsEmpty ? column.IdSpan : column.LabelSpan, 1, ordered: true);
            case SyntaxKind.KanbanCard when node.As<KanbanCard>() is var card:
                return Add(node, DiagramPartKind.Element, inside, card.HasBrackets ? card.IdSpan : default, card.LabelSpan.IsEmpty ? card.IdSpan : card.LabelSpan, 1, ordered: true);
            case SyntaxKind.KanbanMetadata when node.As<KanbanMetadata>() is var data:
                Fold(node.Parent.Index, Hash(data.KeySpan, data.ValueSpan));
                return -1;
            case SyntaxKind.MindmapNode when node.As<MindmapNode>() is var topic:
                return Add(node, DiagramPartKind.Element, inside, topic.LabelSpan.IsEmpty ? default : topic.IdSpan, topic.LabelSpan.IsEmpty ? topic.IdSpan : topic.LabelSpan, 1 + (ulong)topic.Shape, ordered: true);
            case SyntaxKind.MindmapIcon:
                Fold(node.Parent.Index, Hash(node.As<MindmapIcon>().ValueSpan, default));
                return -1;

            case SyntaxKind.PacketField:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<PacketField>().LabelSpan, ordered: true);
            case SyntaxKind.PieSlice:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<PieSlice>().LabelSpan);
            case SyntaxKind.QuadrantAxis:
                return Add(node, DiagramPartKind.Element, inside, FirstWord(node.Span), default);
            case SyntaxKind.QuadrantLabel:
                return Add(node, DiagramPartKind.Element, inside, FirstWord(node.Span), node.As<QuadrantLabel>().TextSpan);
            case SyntaxKind.QuadrantPoint:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<QuadrantPoint>().NameSpan);
            case SyntaxKind.RadarAxis when node.As<RadarAxis>() is var axis:
                return Add(node, DiagramPartKind.Element, inside, axis.IdSpan, axis.LabelSpan == axis.IdSpan ? default : axis.LabelSpan, 1, ordered: true);
            case SyntaxKind.RadarCurve when node.As<RadarCurve>() is var curve:
                return Add(node, DiagramPartKind.Element, inside, curve.IdSpan, curve.LabelSpan == curve.IdSpan ? default : curve.LabelSpan);
            case SyntaxKind.RailroadRule:
                return Add(node, DiagramPartKind.Element, inside, node.As<RailroadRule>().NameSpan, default);

            case SyntaxKind.RequirementDefinition:
                return Add(node, DiagramPartKind.Element, inside, node.As<RequirementDefinition>().NameSpan, default);
            case SyntaxKind.RequirementRelationship: {
                var relation = node.As<RequirementRelationship>();
                return Join(node, inside, relation.FromSpan, relation.ToSpan, relation.RelationSpan, 1);
            }
            case SyntaxKind.SankeyNode:
                return Add(node, DiagramPartKind.Element, inside, node.As<SankeyNode>().NameSpan, default, 1);
            case SyntaxKind.SankeyLink: {
                var link = node.As<SankeyLink>();
                return Join(node, inside, (Row(link.From.Node.Index), link.FromSpan), (Row(link.To.Node.Index), link.ToSpan), link.ValueSpan, 1);
            }

            case SyntaxKind.TimelineSection:
                return Add(node, DiagramPartKind.Group, inside, default, node.As<TimelineSection>().NameSpan, 1, ordered: true);
            case SyntaxKind.TimelinePeriod:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<TimelinePeriod>().TextSpan, 1, ordered: true);
            case SyntaxKind.TimelineEvent:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<TimelineEvent>().TextSpan, 1, ordered: true);
            case SyntaxKind.TreeViewNode:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<TreeViewNode>().NameSpan, ordered: true);
            case SyntaxKind.TreemapItem:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<TreemapItem>().LabelSpan);

            case SyntaxKind.UsecaseElement: {
                var element = node.As<UsecaseElement>();
                return Formed(Mention(node, inside, element.IdSpan, element.HasLabel ? element.LabelSpan : default,
                    TextHash.Add(1 + (ulong)element.Kind, element.HasStereotype ? TextHash.Of(element.Stereotype) : 0), declared: node.Parent.Kind != SyntaxKind.UsecaseRelation), (byte)element.Kind);
            }
            case SyntaxKind.UsecaseBoundary when node.As<UsecaseBoundary>() is var boundary:
                return Add(node, DiagramPartKind.Group, inside, boundary.IdSpan, boundary.HasTitle ? boundary.TitleSpan : default, 1);
            case SyntaxKind.UsecaseRelation: {
                var relation = node.As<UsecaseRelation>();
                (SourceSpan from, SourceSpan to) = Ends(relation);
                return Join(node, inside, from, to, relation.LabelSpan, 1 + (ulong)relation.Kind + ((ulong)relation.FromEnd << 8) + ((ulong)relation.ToEnd << 16));
            }
            case SyntaxKind.UsecaseNote:
                return About(Add(node, DiagramPartKind.Element, inside, default, node.As<UsecaseNote>().TextSpan, Hash(node.As<UsecaseNote>().TargetSpan, default)), node.As<UsecaseNote>().TargetSpan, default);
            case SyntaxKind.UsecaseJson:
                return Add(node, DiagramPartKind.Element, inside, node.As<UsecaseJson>().IdSpan, default);

            case SyntaxKind.VennArea: {
                var area = node.As<VennArea>();
                SourceSpan sets = default;
                foreach (VennMember member in area.Members)
                    sets = sets.IsEmpty ? member.NameSpan : SourceSpan.FromBounds(sets.Start, member.NameSpan.End);
                return Add(node, DiagramPartKind.Element, inside, sets, area.HasLabel ? area.LabelSpan : default, 1 + (ulong)BitConverter.DoubleToInt64Bits(area.Size ?? 0));
            }
            case SyntaxKind.VennText: {
                var text = node.As<VennText>();
                return Add(node, DiagramPartKind.Element, text.TryGetArea(out VennArea area) ? Row(area.Node.Index) : inside, text.IdSpan, text.LabelSpan == text.IdSpan ? default : text.LabelSpan, 1);
            }

            case SyntaxKind.WardleyComponent:
                return Add(node, DiagramPartKind.Element, inside, node.As<WardleyComponent>().NameSpan, default);
            case SyntaxKind.WardleyPipeline:
                return Add(node, DiagramPartKind.Group, inside, node.As<WardleyPipeline>().NameSpan, default, 1);
            case SyntaxKind.WardleyLink: {
                var link = node.As<WardleyLink>();
                return Join(node, inside, link.FromSpan, link.ToSpan, link.HasLabel ? link.LabelSpan : default);
            }
            case SyntaxKind.WardleyEvolve:
                return Add(node, DiagramPartKind.Element, inside, node.As<WardleyEvolve>().NameSpan, default);
            case SyntaxKind.WardleyMark:
                return Add(node, DiagramPartKind.Element, inside, default, node.As<WardleyMark>().TextSpan);

            case SyntaxKind.ZenUmlGroup:
                return Add(node, DiagramPartKind.Group, inside, default, node.As<ZenUmlGroup>().LabelSpan, 1);
            case SyntaxKind.ZenUmlParticipant: {
                var participant = node.As<ZenUmlParticipant>();
                if (participant.IsStarter && participant.NameSpan.IsEmpty)
                    return -1;
                int part = Mention(node, participant.TryGetGroup(out ZenUmlGroup group) ? Row(group.Node.Index) : -1, participant.NameSpan,
                    participant.LabelSpan == participant.NameSpan || participant.LabelSpan == participant.Canonical.NameSpan ? default : participant.LabelSpan,
                    TextHash.Add(Hash(participant.StereotypeSpan, participant.ColorSpan), (ulong)participant.Kind), participant.IsDeclaration);
                CollectionsMarshal.AsSpan(_parts)[part].Ordered = true;
                return part;
            }
            case SyntaxKind.ZenUmlStatement: {
                var statement = node.As<ZenUmlStatement>();
                if (statement.Kind == ZenUmlStatementKind.Fragment)
                    return Add(node, DiagramPartKind.Group, inside, default, statement.LabelSpan, 1 + (ulong)statement.Fragment, ordered: true);
                if (statement.Kind is ZenUmlStatementKind.Divider or ZenUmlStatementKind.Reference)
                    return Add(node, DiagramPartKind.Element, inside, default, statement.LabelSpan, 1 + (ulong)statement.Kind, ordered: true);
                return Join(node, inside, Mentioned(statement.TryGetFrom(out ZenUmlParticipant from) ? from : default), Mentioned(statement.TryGetTo(out ZenUmlParticipant to) ? to : default),
                    statement.LabelSpan.IsEmpty ? statement.MethodSpan : statement.LabelSpan,
                    TextHash.Add(TextHash.Add(Hash(statement.ArgumentsSpan, statement.AssigneeSpan), TextHash.Of(_document.Text(statement.AssigneeTypeSpan))), (ulong)statement.Kind), ordered: true);
            }
            case SyntaxKind.ZenUmlSection when node.As<ZenUmlSection>() is { KeywordSpan.IsEmpty: false } section:
                return Add(node, DiagramPartKind.Group, inside, default, section.LabelSpan, 1 + (ulong)section.Kind, ordered: true);
            default:
                return -1;
        }
    }

    // The value of a member that has one; what is in a list or an object are parts.
    private static ulong Value(JsonDatum datum) => datum.Kind is JsonDatumKind.Object or JsonDatumKind.Array ? 1 + (ulong)datum.Kind : TextHash.AddText(1, datum.RawText);

    private static SourceSpan Mentioned(ZenUmlParticipant participant) => participant.Node.IsDefault ? default : participant.Canonical.NameSpan;

    private static (SourceSpan, SourceSpan) Ends(UsecaseRelation relation) {
        SourceSpan first = default;
        foreach (UsecaseElement end in relation.Ends) {
            if (!first.IsEmpty)
                return (first, end.IdSpan);
            first = end.IdSpan;
        }
        return (first, default);
    }

    private static SourceSpan Argument(SyntaxNode call, int index) {
        foreach (SyntaxNode node in call.Children()) {
            if (node.Kind == SyntaxKind.C4Argument && node.As<C4Argument>().NameSpan.IsEmpty && index-- == 0)
                return node.As<C4Argument>().ValueSpan;
        }
        return default;
    }

    /// <summary>The name of a member without its type, which stands before it or behind a colon.</summary>
    private SourceSpan MemberName(ClassMember member) {
        ReadOnlySpan<char> name = _document.Text(member.NameSpan);
        if (name.IndexOf(':') is > 0 and var colon)
            name = name[..colon];
        name = name.TrimEnd();
        int from = name.LastIndexOfAny(' ', '\t') + 1;
        return new(member.NameSpan.Start + from, name.Length - from);
    }

    private SourceSpan FirstWord(SourceSpan span) {
        int end = _document.Text(span).IndexOfAny(MermaidText.WordEnds);
        return end < 0 ? span : new(span.Start, end);
    }

    private ulong Hash(SourceSpan first, SourceSpan second) => TextHash.Add(1 + TextHash.Of(_document.Text(first)), TextHash.Of(_document.Text(second)));

    // The order counts: the members of a class are drawn in theirs.
    private void Fold(int row, ulong value) => _folds[row] = TextHash.Add(_folds[row], value);

    /// <summary>
    /// A use case or a participant that any statement can name: the first mention makes it, and the one that declares it says what it is.
    /// </summary>
    private int Mention(SyntaxNode node, int inside, SourceSpan id, SourceSpan label, ulong content, bool declared) {
        if (!_elements.TryGetValue(TextHash.Of(_document.Text(Bare(id))), out int known)) {
            known = Add(node, DiagramPartKind.Element, declared || inside < -1 ? inside : -1, id, label, content);
            _parts[known] = _parts[known] with { Declared = declared };
            return known;
        }
        ref VersionPart part = ref CollectionsMarshal.AsSpan(_parts)[known];
        if (declared && !part.Declared) {
            (part.Span, part.Group, part.Content, part.Declared) = (node.Span, inside, content, true);
            SetLabel(ref part, label);
        }
        return known;
    }

    private int Join(SyntaxNode node, int inside, (int Part, SourceSpan Name) from, (int Part, SourceSpan Name) to, SourceSpan label, ulong content, bool ordered = false) {
        int at = Add(node, DiagramPartKind.Link, inside, default, label, content, ordered);
        ref VersionPart part = ref CollectionsMarshal.AsSpan(_parts)[at];
        (part.FromPart, part.ToPart, part.From, part.To) = (from.Part, to.Part, Bare(from.Name), Bare(to.Name));
        return at;
    }

    private int Join(SyntaxNode node, int inside, SourceSpan from, SourceSpan to, SourceSpan label, ulong content = 0, bool ordered = false) {
        int at = Add(node, DiagramPartKind.Link, inside, default, label, content, ordered);
        ref VersionPart part = ref CollectionsMarshal.AsSpan(_parts)[at];
        (part.From, part.To) = (Bare(from), Bare(to));
        (part.FromHash, part.ToHash) = (TextHash.Of(_document.Text(part.From)), TextHash.Of(_document.Text(part.To)));
        return at;
    }

    private int Formed(int at, byte form) {
        // A name in a relation says nothing of the form that its declaration gave.
        if (form != 0)
            CollectionsMarshal.AsSpan(_parts)[at].Form = form;
        return at;
    }

    /// <summary>Keeps the names that the statement of a part says beside its own.</summary>
    private int About(int at, SourceSpan first, SourceSpan second) {
        ref VersionPart part = ref CollectionsMarshal.AsSpan(_parts)[at];
        (part.From, part.To) = (Bare(first), Bare(second));
        (part.FromHash, part.ToHash) = (TextHash.Of(_document.Text(part.From)), TextHash.Of(_document.Text(part.To)));
        return at;
    }

    /// <param name="node">The statement.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="inside">The part it is in, -1 for none, or a <see cref="Row"/>.</param>
    /// <param name="id">Its id, when it has one that is not just its text.</param>
    /// <param name="label">Its text.</param>
    /// <param name="content">The rest of what it says; when 0, the rest of its statement, once what is in it has been read.</param>
    /// <param name="ordered">Whether its place counts.</param>
    private int Add(SyntaxNode node, DiagramPartKind kind, int inside, SourceSpan id, SourceSpan label, ulong content = 0, bool ordered = false) {
        int at = _parts.Count;
        var part = new VersionPart {
            Kind = kind, Syntax = node.Kind, Span = node.Span, Statement = node.Span, Row = node.Index, Group = inside, Id = Bare(id), FromPart = -1, ToPart = -1, Content = content, Ordered = ordered,
        };
        part.IdHash = TextHash.Of(_document.Text(part.Id));
        SetLabel(ref part, label);
        _parts.Add(part);
        _ends.Add(at + 1);
        _partOfRow[node.Index] = at;
        if (part.IdHash != 0 && kind != DiagramPartKind.Link)
            (kind == DiagramPartKind.Group ? _groups : _elements).TryAdd(part.IdHash, at);
        return at;
    }

    private void SetLabel(ref VersionPart part, SourceSpan label) {
        part.Label = Bare(label);
        part.LabelHash = TextHash.Of(_document.Text(part.Label));
    }

    /// <summary>The words of a statement that are not its id, its text, its ends or a part inside it; of a group, those of its first line.</summary>
    private void ReadContent(int at) {
        ref VersionPart part = ref CollectionsMarshal.AsSpan(_parts)[at];
        SourceSpan span = part.Span;
        if (part.Kind == DiagramPartKind.Group && _document.Text(span).IndexOf('\n') is >= 0 and var line)
            span = new(span.Start, line);
        _holes.Clear();
        _holes.Add(part.Id);
        _holes.Add(part.Label);
        _holes.Add(part.From);
        _holes.Add(part.To);
        for (int i = at + 1; i < _ends[at]; i = _ends[i])
            _holes.Add(_parts[i].Span);
        bool holds = _holes.Count > 4;
        _holes.Sort(static (a, b) => a.Start.CompareTo(b.Start));
        ulong hash = 1;
        int from = span.Start;
        foreach (SourceSpan hole in _holes) {
            if (hole.IsEmpty || hole.Start < from || hole.Start >= span.End)
                continue;
            hash = TextHash.AddStatement(hash, _document.Text(SourceSpan.FromBounds(from, hole.Start)), holds);
            from = hole.End;
        }
        if (from < span.End)
            hash = TextHash.AddStatement(hash, _document.Text(SourceSpan.FromBounds(from, span.End)), holds);
        part.Content = hash;
    }

    /// <summary>A text without the spaces and the quotes around it.</summary>
    private SourceSpan Bare(SourceSpan span) {
        ReadOnlySpan<char> text = _document.Text(span);
        int start = span.Start + text.Length - text.TrimStart().Length;
        text = text.Trim();
        return text.Length > 1 && text[0] is '"' or '\'' && text[^1] == text[0] ? new(start + 1, text.Length - 2) : new(start, text.Length);
    }
}
