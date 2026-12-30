using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Diagrams.Entity;
using Diagramma.Mermaid.Diagrams.EventModeling;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Gantt;
using Diagramma.Mermaid.Diagrams.Git;
using Diagramma.Mermaid.Diagrams.Mindmap;
using Diagramma.Mermaid.Diagrams.Radar;
using Diagramma.Mermaid.Diagrams.Requirement;
using Diagramma.Mermaid.Diagrams.Sequence;
using Diagramma.Mermaid.Diagrams.Wardley;
using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Editor;

/// <summary>
/// Every name of the library that the written C# uses, and nowhere else. The compiler checks them, so a name that changes in the
/// library is one edit here.
/// </summary>
internal static class CSharpNames {
    /// <summary>The containers that also have a builder to keep in a variable: Subgraph has InSubgraph.</summary>
    public static readonly HashSet<string> Containers = new(StringComparer.Ordinal) {
        Subgraph, Composite, Namespace, nameof(SequenceBuilder.Box), Section, Topic, Column, Folder, Entry, Group, Cause,
    };

    // The diagram and what every builder has.
    public const string Mermaid = nameof(MermaidDiagram);
    public const string Flowchart = nameof(MermaidDiagram.Flowchart), Sequence = nameof(MermaidDiagram.Sequence), ClassDiagram = nameof(MermaidDiagram.ClassDiagram);
    public const string StateDiagram = nameof(MermaidDiagram.StateDiagram), EntityDiagram = nameof(MermaidDiagram.EntityDiagram);
    public const string Direction = nameof(DiagramDirection);
    public const string ToSvg = nameof(MermaidBuilder.ToSvg), Title = nameof(MermaidBuilderExtensions.Title), Settings = nameof(MermaidBuilderExtensions.Settings), Raw = nameof(MermaidBuilderExtensions.Raw);
    public const string Link = nameof(FlowchartBuilder.Link), Target = "target";

    // Settings and styles.
    public const string SettingsType = nameof(MermaidSettings), Theme = nameof(MermaidSettings.Theme), ThemeType = nameof(MermaidTheme), FontFamily = nameof(MermaidSettings.FontFamily);
    public const string FontSize = nameof(MermaidSettings.FontSize), Curve = nameof(MermaidSettings.Curve), CurveType = nameof(MermaidCurve), ThemeVariables = nameof(MermaidSettings.ThemeVariables);
    public const string StyleType = nameof(MermaidStyle), Fill = nameof(MermaidStyle.Fill), Stroke = nameof(MermaidStyle.Stroke), TextColor = nameof(MermaidStyle.Text);
    public const string StrokeWidth = nameof(MermaidStyle.StrokeWidth), Dashed = nameof(MermaidStyle.Dashed), Bold = nameof(MermaidStyle.Bold);
    public const string LinkTargetType = nameof(MermaidLinkTarget), Markdown = $"{nameof(MermaidLabel)}.{nameof(MermaidLabel.Markdown)}", Ink = nameof(RgbaColor);

    // Flowcharts.
    public const string Node = nameof(FlowchartBuilder.Node), Nodes = nameof(FlowchartBuilder.Nodes), Decision = nameof(FlowchartBuilder.Decision), Database = nameof(FlowchartBuilder.Database);
    public const string Subgraph = nameof(FlowchartBuilder.Subgraph), Edge = nameof(FlowchartBuilder.Edge), Style = nameof(FlowchartBuilder.Style);
    public const string Shape = nameof(FlowchartNodeShape), Arrow = nameof(FlowchartArrow), ArrowLine = nameof(FlowchartArrow.Line), ArrowStart = nameof(FlowchartArrow.Start);
    public const string ArrowEnd = nameof(FlowchartArrow.End), ArrowLength = nameof(FlowchartArrow.Length), ArrowStyle = nameof(FlowchartArrow.Style);
    public const string LineType = nameof(FlowchartEdgeStroke), HeadType = nameof(FlowchartArrowHead), ShapeArgument = "shape", ArrowArgument = "arrow";

    // Sequence diagrams.
    public const string Participant = nameof(SequenceBuilder.Participant), Participants = nameof(SequenceBuilder.Participants), Actor = nameof(SequenceBuilder.Actor);
    public const string ParticipantDatabase = nameof(SequenceBuilder.Database), Queue = nameof(SequenceBuilder.Queue), ParticipantKind = nameof(SequenceParticipantKind);
    public const string Box = nameof(SequenceBuilder.Box), Call = nameof(SequenceBuilder.Call), Reply = nameof(SequenceBuilder.Reply), Send = nameof(SequenceBuilder.Send), Message = nameof(SequenceBuilder.Message);
    public const string Create = nameof(SequenceBuilder.Create), Destroy = nameof(SequenceBuilder.Destroy), DestroySelf = nameof(SequenceBuilder.DestroySelf);
    public const string Activate = nameof(SequenceBuilder.Activate), Deactivate = nameof(SequenceBuilder.Deactivate);
    public const string AutoNumber = nameof(SequenceBuilder.AutoNumber);
    public const string NoteLeft = nameof(SequenceBuilder.NoteLeft), NoteRight = nameof(SequenceBuilder.NoteRight), NoteOver = nameof(SequenceBuilder.NoteOver);
    public const string Loop = nameof(SequenceBuilder.Loop), Opt = nameof(SequenceBuilder.Opt), Break = nameof(SequenceBuilder.Break), Rect = nameof(SequenceBuilder.Rect);
    public const string Alt = nameof(SequenceBuilder.Alt), Else = nameof(SequenceAltBuilder.Else), Par = nameof(SequenceBuilder.Par), And = nameof(SequenceParBuilder.And);
    public const string Critical = nameof(SequenceBuilder.Critical), Option = nameof(SequenceCriticalBuilder.Option);
    public const string MessageArrow = nameof(SequenceArrow), MessageLine = nameof(SequenceArrow.Line), MessageHead = nameof(SequenceArrow.Head), TwoWay = nameof(SequenceArrow.TwoWay);
    public const string AtSender = nameof(SequenceArrow.AtSender), CircleAtSender = nameof(SequenceArrow.CircleAtSender), CircleAtReceiver = nameof(SequenceArrow.CircleAtReceiver);
    public const string LineStyleType = nameof(SequenceLineStyle), MessageHeadType = nameof(SequenceArrowHead), LabelArgument = "label", KindArgument = "kind";

    // Class diagrams.
    public const string Class = nameof(ClassDiagramBuilder.Class), Interface = nameof(ClassDiagramBuilder.Interface), Enumeration = nameof(ClassDiagramBuilder.Enumeration), Namespace = nameof(ClassDiagramBuilder.Namespace);
    public const string Annotation = nameof(ClassBuilder.Annotation), Attribute = nameof(ClassBuilder.Attribute), Method = nameof(ClassBuilder.Method), Inherits = nameof(ClassDiagramBuilder.Inherits);
    public const string Implements = nameof(ClassDiagramBuilder.Implements), Relation = nameof(ClassDiagramBuilder.Relation), RelationKind = nameof(ClassRelationKind), ClassNote = nameof(ClassDiagramBuilder.Note);
    public const string Visibility = nameof(ClassMemberVisibility), Classifier = nameof(ClassMemberClassifier), FromCount = "fromCount", ToCount = "toCount", TypeArgument = "type";
    public const string VisibilityArgument = "visibility", ClassifierArgument = "classifier", ReturnsArgument = "returns", ParametersArgument = "parameters";

    // State diagrams.
    public const string State = nameof(StateDiagramBuilder.State), States = nameof(StateDiagramBuilder.States), Choice = nameof(StateDiagramBuilder.Choice), Fork = nameof(StateDiagramBuilder.Fork);
    public const string Join = nameof(StateDiagramBuilder.Join), Composite = nameof(StateDiagramBuilder.Composite), Region = nameof(StateDiagramBuilder.Region), Start = nameof(StateDiagramBuilder.Start);
    public const string End = nameof(StateDiagramBuilder.End), Transition = nameof(StateDiagramBuilder.Transition);

    // Entity relationship diagrams.
    public const string Entity = nameof(EntityDiagramBuilder.Entity), PrimaryKey = nameof(EntityBuilder.PrimaryKey), ForeignKey = nameof(EntityBuilder.ForeignKey), Field = nameof(EntityBuilder.Field);
    public const string OneToOne = nameof(EntityDiagramBuilder.OneToOne), OneToMany = nameof(EntityDiagramBuilder.OneToMany), ManyToOne = nameof(EntityDiagramBuilder.ManyToOne), ManyToMany = nameof(EntityDiagramBuilder.ManyToMany);
    public const string Relationship = nameof(EntityDiagramBuilder.Relationship), Cardinality = nameof(EntityCardinality), Keys = nameof(EntityKeys), CommentArgument = "comment", Identifying = "identifying";

    // Charts.
    public const string Gantt = nameof(MermaidDiagram.Gantt), PieChart = nameof(MermaidDiagram.PieChart), XyChart = nameof(MermaidDiagram.XyChart);
    public const string Task = nameof(GanttBuilder.Task), Milestone = nameof(GanttBuilder.Milestone), Section = nameof(GanttBuilder.Section), Exclude = nameof(GanttBuilder.Exclude), AxisFormat = nameof(GanttBuilder.AxisFormat);
    public const string After = $"{nameof(GanttStart)}.{nameof(GanttStart.After)}", Weekends = "weekends";
    public const string Slice = nameof(PieChartBuilder.Slice), ShowValues = "showValues", Horizontal = "horizontal";
    public const string XAxis = nameof(XyChartBuilder.XAxis), YAxis = nameof(XyChartBuilder.YAxis), Bar = nameof(XyChartBuilder.Bar), Line = nameof(XyChartBuilder.Line);

    // Trees and boards.
    public const string Mindmap = nameof(MermaidDiagram.Mindmap), Ishikawa = nameof(MermaidDiagram.Ishikawa), TreeView = nameof(MermaidDiagram.TreeView), Treemap = nameof(MermaidDiagram.Treemap);
    public const string Timeline = nameof(MermaidDiagram.Timeline), Journey = nameof(MermaidDiagram.Journey), Kanban = nameof(MermaidDiagram.Kanban);
    public const string Topic = nameof(MindmapBuilder.Topic), Topics = nameof(MindmapBuilder.Topics), Cause = nameof(IshikawaBuilder.Cause), Causes = nameof(IshikawaBuilder.Causes);
    public const string File = nameof(TreeViewBuilder.File), Files = nameof(TreeViewBuilder.Files), Path = nameof(FlowchartBuilder.Path), Folder = nameof(TreeViewBuilder.Folder), Entry = nameof(TreeViewBuilder.Entry), Leaf = nameof(TreemapBuilder.Leaf), Group = nameof(TreemapBuilder.Group);
    public const string Period = nameof(TimelineBuilder.Period), Column = nameof(KanbanBuilder.Column), Card = nameof(KanbanColumnBuilder.Card), Cards = nameof(KanbanColumnBuilder.Cards);
    public const string IconArgument = "icon", HighlightArgument = "highlight", AssignedArgument = "assigned", TicketArgument = "ticket", PriorityArgument = "priority";

    // Event models, railroad diagrams, JSON and ZenUML.
    public const string EventModeling = nameof(MermaidDiagram.EventModeling), Railroad = nameof(MermaidDiagram.Railroad), Json = nameof(MermaidDiagram.Json), ZenUml = nameof(MermaidDiagram.ZenUml);
    public const string NewFlow = nameof(EventModelingBuilder.NewFlow), NameArgument = "name", FromArgument = "from", Collapse = nameof(JsonBuilder.Collapse);
    public const string Rule = nameof(RailroadPartBuilder.Rule), Rules = nameof(RailroadPartBuilder.Rules), Terminal = nameof(RailroadPartBuilder.Terminal), Terminals = nameof(RailroadPartBuilder.Terminals);
    public const string Special = nameof(RailroadPartBuilder.Special), PartSequence = nameof(RailroadPartBuilder.Sequence), Optional = nameof(RailroadPartBuilder.Optional);
    public const string OneOrMore = nameof(RailroadPartBuilder.OneOrMore), ZeroOrMore = nameof(RailroadPartBuilder.ZeroOrMore);
    public const string Return = nameof(ZenUmlBuilder.Return), CommentCall = nameof(ZenUmlBuilder.Comment), Divider = nameof(ZenUmlBuilder.Divider), Reference = nameof(ZenUmlBuilder.Reference);
    public const string If = nameof(ZenUmlBuilder.If), ElseIf = nameof(ZenUmlIfBuilder.ElseIf), Try = nameof(ZenUmlBuilder.Try), Catch = nameof(ZenUmlTryBuilder.Catch), Finally = nameof(ZenUmlTryBuilder.Finally);
    public const string While = nameof(ZenUmlBuilder.While), ForEach = nameof(ZenUmlBuilder.ForEach), StereotypeArgument = "stereotype", FillArgument = "fill", ArgumentsArgument = "arguments";

    public static string Step(EventModelingKind kind) => kind switch {
        EventModelingKind.Ui => nameof(EventModelingBuilder.Ui),
        EventModelingKind.Processor => nameof(EventModelingBuilder.Processor),
        EventModelingKind.Command => nameof(EventModelingBuilder.Command),
        EventModelingKind.ReadModel => nameof(EventModelingBuilder.ReadModel),
        _ => nameof(EventModelingBuilder.Event),
    };

    // Git graphs.
    public const string GitGraph = nameof(MermaidDiagram.GitGraph), Commit = nameof(GitGraphBuilder.Commit), Branch = nameof(GitGraphBuilder.Branch), Merge = nameof(GitGraphBuilder.Merge);
    public const string CherryPick = nameof(GitGraphBuilder.CherryPick), MainBranch = "mainBranch", TagArgument = "tag", MessageArgument = "message", ParentArgument = "parent", OrderArgument = "order";

    // Quadrant charts.
    public const string Quadrant = nameof(MermaidDiagram.Quadrant), QuadrantXAxis = nameof(QuadrantBuilder.XAxis), QuadrantYAxis = nameof(QuadrantBuilder.YAxis), Quadrants = nameof(QuadrantBuilder.Quadrants), Point = nameof(QuadrantBuilder.Point);
    public const string TopRight = "topRight", TopLeft = "topLeft", BottomLeft = "bottomLeft", BottomRight = "bottomRight", RadiusArgument = "radius", StyleArgument = "style";

    // Radar charts.
    public const string Radar = nameof(MermaidDiagram.Radar), Axis = nameof(RadarBuilder.Axis), Axes = nameof(RadarBuilder.Axes), RadarCurve = nameof(RadarBuilder.Curve), Range = nameof(RadarBuilder.Range);
    public const string Graticule = nameof(RadarBuilder.Graticule), HideLegend = nameof(RadarBuilder.HideLegend), MaxArgument = "max", TicksArgument = "ticks";

    // Sankey diagrams.
    public const string Sankey = nameof(MermaidDiagram.Sankey), SankeyFlow = nameof(SankeyBuilder.Flow);

    // Packet diagrams.
    public const string Packet = nameof(MermaidDiagram.Packet), PacketField = nameof(PacketBuilder.Field);

    // Venn diagrams.
    public const string ContentArgument = "content", Venn = nameof(MermaidDiagram.Venn), Set = nameof(VennBuilder.Set), Union = nameof(VennBuilder.Union), VennText = nameof(VennPartBuilder.Text), VennTexts = nameof(VennPartBuilder.Texts), SizeArgument = "size";

    // Cynefin diagrams.
    public const string Cynefin = nameof(MermaidDiagram.Cynefin), Items = nameof(CynefinBuilder.Items), CynefinTransition = nameof(CynefinBuilder.Transition);

    // Wardley maps.
    public const string Wardley = nameof(MermaidDiagram.Wardley), Anchor = nameof(WardleyBuilder.Anchor), Component = nameof(WardleyBuilder.Component), Pipeline = nameof(WardleyBuilder.Pipeline), Depends = nameof(WardleyBuilder.Depends);
    public const string MapFlow = nameof(WardleyBuilder.Flow), Evolve = nameof(WardleyBuilder.Evolve), MapNote = nameof(WardleyBuilder.Note), Accelerator = nameof(WardleyBuilder.Accelerator), Deaccelerator = nameof(WardleyBuilder.Deaccelerator);
    public const string MapAnnotation = nameof(WardleyBuilder.Annotation), AnnotationList = nameof(WardleyBuilder.AnnotationList), Stages = nameof(WardleyBuilder.Stages), Size = nameof(WardleyBuilder.Size), EvolutionArgument = "evolution";
    public const string InertiaArgument = "inertia", LabelOffsetArgument = "labelOffset", DashedArgument = "dashed", FlowArgument = "flow", NumberArgument = "number";

    // Boxes and lines.
    public const string Swimlane = nameof(MermaidDiagram.Swimlane), Block = nameof(MermaidDiagram.Block);
    public const string Blocks = nameof(BlockBuilder.Blocks), BlockArrow = nameof(BlockBuilder.Arrow), Space = nameof(BlockBuilder.Space);
    public const string ColumnsArgument = "columns", SpanArgument = "span", DirectionArgument = "direction";
    public const string Architecture = nameof(MermaidDiagram.Architecture), Service = nameof(ArchitectureBuilder.Service), Services = nameof(ArchitectureBuilder.Services), Junction = nameof(ArchitectureBuilder.Junction);
    public const string Requirements = nameof(MermaidDiagram.Requirements), Requirement = nameof(RequirementBuilder.Requirement), Element = nameof(RequirementBuilder.Element), Elements = nameof(RequirementBuilder.Elements);
    public const string DocumentArgument = "document", IdArgument = "id", RiskArgument = "risk", VerifyArgument = "verify";
    public const string C4 = nameof(MermaidDiagram.C4), Person = nameof(C4Builder.Person), System = nameof(C4Builder.System), SystemDatabase = nameof(C4Builder.SystemDatabase), SystemQueue = nameof(C4Builder.SystemQueue);
    public const string Container = nameof(C4Builder.Container), ContainerDatabase = nameof(C4Builder.ContainerDatabase), ContainerQueue = nameof(C4Builder.ContainerQueue);
    public const string ComponentDatabase = nameof(C4Builder.ComponentDatabase), ComponentQueue = nameof(C4Builder.ComponentQueue);
    public const string Boundary = nameof(C4Builder.Boundary), DeploymentNode = nameof(C4Builder.DeploymentNode), RelationStyle = nameof(C4Builder.RelationStyle);
    public const string TechnologyArgument = "technology", DescriptionArgument = "description", ExternalArgument = "external", MoveXArgument = "moveX", MoveYArgument = "moveY";
    public const string ShapesPerRowArgument = "shapesPerRow", BoundariesPerRowArgument = "boundariesPerRow";
    public const string UseCase = nameof(UseCaseBuilder.UseCase), UseCases = nameof(UseCaseBuilder.UseCases), Actors = nameof(UseCaseBuilder.Actors), Table = nameof(UseCaseBuilder.Table);
    public const string Include = nameof(UseCaseBuilder.Include), Extend = nameof(UseCaseBuilder.Extend), Note = nameof(UseCaseBuilder.Note);
    public const string FigureArgument = "figure", BusinessArgument = "business", RectangleArgument = "rectangle", PackageArgument = "package";
    public const string Agentflow = nameof(MermaidDiagram.Agentflow), Flow = nameof(AgentflowBuilder.Flow), Input = nameof(AgentflowBuilder.Input), Inputs = nameof(AgentflowBuilder.Inputs), Tool = nameof(AgentflowBuilder.Tool), Tools = nameof(AgentflowBuilder.Tools);
    public const string Action = nameof(AgentflowBuilder.Action), Actions = nameof(AgentflowBuilder.Actions), References = nameof(AgentflowBuilder.References), Connector = nameof(AgentflowBuilder.Connector);
    public const string Failure = nameof(AgentflowBuilder.Failure), Consults = nameof(AgentflowBuilder.Consults), Metadata = nameof(AgentflowBuilder.Metadata);
    public const string AlignRow = nameof(ArchitectureBuilder.AlignRow), AlignColumn = nameof(ArchitectureBuilder.AlignColumn);
    public const string IconTextArgument = "iconText", FromPortArgument = "fromPort", ToPortArgument = "toPort", ArrowsArgument = "arrows", FromGroupArgument = "fromGroup", ToGroupArgument = "toGroup";

    // By hand: WebAssembly knows a type's name only from a file beside it, which may not have come.
    private static readonly Dictionary<Type, (string Name, string Namespace)> s_types = new() {
        [typeof(DiagramDirection)] = (nameof(DiagramDirection), "Diagramma.Mermaid.Syntax"),
        [typeof(MermaidTheme)] = (nameof(MermaidTheme), "Diagramma.Mermaid"),
        [typeof(MermaidCurve)] = (nameof(MermaidCurve), "Diagramma.Mermaid"),
        [typeof(MermaidLinkTarget)] = (nameof(MermaidLinkTarget), "Diagramma.Mermaid"),
        [typeof(FlowchartNodeShape)] = (nameof(FlowchartNodeShape), "Diagramma.Mermaid.Diagrams.Flowchart"),
        [typeof(FlowchartEdgeStroke)] = (nameof(FlowchartEdgeStroke), "Diagramma.Mermaid.Diagrams.Flowchart"),
        [typeof(FlowchartArrowHead)] = (nameof(FlowchartArrowHead), "Diagramma.Mermaid.Diagrams.Flowchart"),
        [typeof(SequenceParticipantKind)] = (nameof(SequenceParticipantKind), "Diagramma.Mermaid.Diagrams.Sequence"),
        [typeof(SequenceLineStyle)] = (nameof(SequenceLineStyle), "Diagramma.Mermaid.Diagrams.Sequence"),
        [typeof(SequenceArrowHead)] = (nameof(SequenceArrowHead), "Diagramma.Mermaid.Diagrams.Sequence"),
        [typeof(SequenceArrow)] = (nameof(SequenceArrow), "Diagramma.Mermaid"),
        [typeof(ClassMemberVisibility)] = (nameof(ClassMemberVisibility), "Diagramma.Mermaid.Diagrams.Class"),
        [typeof(ClassMemberClassifier)] = (nameof(ClassMemberClassifier), "Diagramma.Mermaid.Diagrams.Class"),
        [typeof(ClassRelationKind)] = (nameof(ClassRelationKind), "Diagramma.Mermaid"),
        [typeof(EntityCardinality)] = (nameof(EntityCardinality), "Diagramma.Mermaid.Diagrams.Entity"),
        [typeof(EntityKeys)] = (nameof(EntityKeys), "Diagramma.Mermaid.Diagrams.Entity"),
        [typeof(GanttTags)] = (nameof(GanttTags), "Diagramma.Mermaid.Diagrams.Gantt"),
        [typeof(MindmapNodeShape)] = (nameof(MindmapNodeShape), "Diagramma.Mermaid.Diagrams.Mindmap"),
        [typeof(GitCommitType)] = (nameof(GitCommitType), "Diagramma.Mermaid.Diagrams.Git"),
        [typeof(RadarGraticule)] = (nameof(RadarGraticule), "Diagramma.Mermaid.Diagrams.Radar"),
        [typeof(CynefinDomainKind)] = (nameof(CynefinDomainKind), "Diagramma.Mermaid.Diagrams.Cynefin"),
        [typeof(WardleyStrategy)] = (nameof(WardleyStrategy), "Diagramma.Mermaid.Diagrams.Wardley"),
        [typeof(Diagramma.Mermaid.Diagrams.Wardley.WardleyFlow)] = (nameof(Diagramma.Mermaid.Diagrams.Wardley.WardleyFlow), "Diagramma.Mermaid.Diagrams.Wardley"),
        [typeof(KanbanPriority)] = (nameof(KanbanPriority), "Diagramma.Mermaid"),
        [typeof(BlockShape)] = (nameof(BlockShape), "Diagramma.Mermaid.Diagrams.Block"),
        [typeof(BlockArrowDirection)] = (nameof(BlockArrowDirection), "Diagramma.Mermaid.Diagrams.Block"),
        [typeof(ArchitecturePort)] = (nameof(ArchitecturePort), "Diagramma.Mermaid.Diagrams.Architecture"),
        [typeof(ArchitectureArrows)] = (nameof(ArchitectureArrows), "Diagramma.Mermaid"),
        [typeof(RequirementKind)] = (nameof(RequirementKind), "Diagramma.Mermaid.Diagrams.Requirement"),
        [typeof(RequirementRelationKind)] = (nameof(RequirementRelationKind), "Diagramma.Mermaid.Diagrams.Requirement"),
        [typeof(RequirementRisk)] = (nameof(RequirementRisk), "Diagramma.Mermaid"),
        [typeof(RequirementMethod)] = (nameof(RequirementMethod), "Diagramma.Mermaid"),
        [typeof(C4DiagramKind)] = (nameof(C4DiagramKind), "Diagramma.Mermaid.Diagrams.C4"),
        [typeof(C4RelationKind)] = (nameof(C4RelationKind), "Diagramma.Mermaid.Diagrams.C4"),
        [typeof(UseCaseFigure)] = (nameof(UseCaseFigure), "Diagramma.Mermaid"),
        [typeof(MermaidBuilder)] = (nameof(MermaidBuilder), "Diagramma.Mermaid"),
        [typeof(ZenUmlParticipantKind)] = (nameof(ZenUmlParticipantKind), "Diagramma.Mermaid.Diagrams.ZenUml"),
        [typeof(RgbaColor)] = (nameof(RgbaColor), "Diagramma.Rendering"),
    };

    /// <summary>A type of the library as the program writes it, and the namespace it then needs.</summary>
    public static (string Name, string Namespace) Of<T>() => s_types[typeof(T)];
}
