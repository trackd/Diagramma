using System.Buffers;
using System.Globalization;
using System.Reflection;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>The paths the documentation calls allocation-free: building again in a cleared builder, and writing to a buffer.</summary>
[Collection(SerialAllocations.Name)]
public sealed class GenerationAllocationTests {
    private static readonly string[] s_names = [.. Enumerable.Range(0, 50).Select(index => "n" + index.ToString(CultureInfo.InvariantCulture))];
    /// <summary>Not written in the call: in a Debug build, the caller allocates to pass constant numbers as a span.</summary>
    private static readonly double[] s_values = [1, 2.5];

    /// <summary>The overloads that take an array are for PowerShell: names written out in C# go to the one with a span, which needs no array.</summary>
    [Fact]
    public void NamesWrittenOut_NeedNoArray() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        Assert.Equal(0, Allocations.Measure(() => flow.Style(default, "a", "b")));
        Assert.Equal(0, Allocations.Measure(() => flow.Nodes()));
    }

    [Fact]
    public void AListWrittenOut_NeedsNoArray() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart().Nodes("a", "b");
        GitGraphBuilder git = MermaidDiagram.GitGraph();
        VennBuilder venn = MermaidDiagram.Venn().Sets("A", "B");
        TimelineBuilder timeline = MermaidDiagram.Timeline();
        EventModelingBuilder events = MermaidDiagram.EventModeling();
        Assert.Equal(0, Allocations.Measure(() => {
            flow.Clear();
            flow.Path("a", "b").Path(["b", "a"]);
        }, warmup: 256));
        Assert.Equal(0, Allocations.Measure(() => {
            git.Clear();
            git.Commit("one", ["v1", "v2"]);
        }, warmup: 256));
        Assert.Equal(0, Allocations.Measure(() => {
            venn.Clear();
            venn.Sets("A", "B").Union(["A", "B"], "both");
        }, warmup: 256));
        Assert.Equal(0, Allocations.Measure(() => {
            timeline.Clear();
            timeline.Period("2020").Period("2021", "a", "b");
        }, warmup: 256));
        Assert.Equal(0, Allocations.Measure(() => {
            events.Clear();
            events.Ui("Cart").Command("Add", from: ["Cart"]).Event("Added", null, null, "Add");
        }, warmup: 256));
    }

    /// <summary>PowerShell cannot call a method that takes a span, so each has a twin that takes an array.</summary>
    [Fact]
    public void EveryCallThatTakesAList_AlsoTakesAnArray() {
        const BindingFlags Public = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        int found = 0;
        List<string> missing = [];
        foreach (Type type in typeof(MermaidBuilder).Assembly.GetExportedTypes().Where(static type => type.Namespace == typeof(MermaidBuilder).Namespace)) {
            foreach (MethodInfo method in type.GetMethods(Public)) {
                Type[] parameters = [.. method.GetParameters().Select(static parameter => parameter.ParameterType)];
                if ((type.Name.EndsWith("Builder", StringComparison.Ordinal) || type == typeof(TypeGraph)) && parameters.Any(IsList)) {
                    found++;
                    Type[] twin = [.. parameters.Select(static parameter => IsList(parameter) ? parameter.GetGenericArguments()[0].MakeArrayType() : parameter)];
                    if (type.GetMethod(method.Name, Public, twin) is not { } other || other.ReturnType != method.ReturnType)
                        missing.Add(type.Name + "." + method);
                }
            }
        }
        Assert.Empty(missing);
        Assert.InRange(found, 60, int.MaxValue);

        static bool IsList(Type type) {
            return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ReadOnlySpan<>) && type != typeof(ReadOnlySpan<char>);
        }
    }

    [Fact]
    public void AnArrayOfNames_IsAsTheNamesWrittenOut() {
        string[] names = ["a", "b"];
        Assert.Equal(MermaidDiagram.Flowchart().Nodes("a", "b").ToMermaid(), MermaidDiagram.Flowchart().Nodes(names).ToMermaid());
        Assert.Throws<ArgumentNullException>(() => MermaidDiagram.Flowchart().Nodes(null!));
    }

    [Fact]
    public void TitleSettingsAndRaw_AreAlsoMethodsOfTheBuilder() {
        var settings = new MermaidSettings { Theme = MermaidTheme.Forest };
        PieChartBuilder pie = MermaidDiagram.PieChart(), chain = MermaidDiagram.PieChart().Title("Orders").Settings(settings).Slice("open", 1).Raw("%% done\n");
        pie.SetTitle("Orders");
        pie.SetSettings(settings);
        pie.Slice("open", 1).AddRaw("%% done\n");
        Assert.Equal(chain.ToMermaid(), pie.ToMermaid());
        Assert.Throws<ArgumentNullException>(() => pie.AddRaw(null!));
    }

    [Fact]
    public void AClearedFlowchart_IsBuiltAgainForNothing() {
        FlowchartBuilder flow = MermaidDiagram.Flowchart();
        Assert.Equal(0, Allocations.Measure(() => {
            flow.Clear();
            flow.Subgraph("group", static group => group.Nodes(s_names)).Node("api", "Order <API>", FlowchartNodeShape.Stadium);
            foreach (string name in s_names)
                flow.Edge(name, "group", "reads", FlowchartArrow.Dotted);
            flow.Style(new MermaidStyle { Fill = 0xffe0e0 }, "n1", "n2");
        }, warmup: 256));
        GeneratedDiagram.Parse(flow);
    }

    [Fact]
    public void AClearedSequence_IsBuiltAgainForNothing() {
        SequenceBuilder sequence = MermaidDiagram.Sequence();
        Assert.Equal(0, Allocations.Measure(() => {
            sequence.Clear();
            sequence.Participants("a", "b").Box("box", static box => box.Actor("c", "A person"));
            foreach (string name in s_names) {
                sequence.Call("a", "b", name, static steps => steps
                    .Alt("x", static found => found.Reply("b", "a", "order"))
                    .Else("y", static missing => missing.NoteLeft("a", "n").Rect(default, static rect => rect.Send("a", "c", "z"))));
                using (sequence.OpenBlock(SequenceBlockKind.Loop, name))
                    sequence.NoteOver("a", "c", "n");
            }
        }, warmup: 256));
        GeneratedDiagram.Parse(sequence);
    }

    [Fact]
    public void TheOtherTypes_AreBuiltAgainForNothing() {
        ClassDiagramBuilder classes = MermaidDiagram.ClassDiagram();
        StateDiagramBuilder states = MermaidDiagram.StateDiagram();
        GanttBuilder plan = MermaidDiagram.Gantt();
        XyChartBuilder chart = MermaidDiagram.XyChart();
        var start = GanttStart.After("n0");
        Assert.Equal(0, Allocations.Measure(() => {
            classes.Clear();
            states.Clear();
            states.Composite("group", static group => group.Start("n0").State("n0", "First").Region().State("inner"));
            plan.Clear();
            plan.Task("n0", new DateOnly(2026, 1, 5), TimeSpan.FromDays(1)).Exclude(weekends: true);
            chart.Clear();
            chart.XAxis("Month", "Jan", "Feb").YAxis("Orders", 0, 5).Bar("2026", s_values);
            foreach (string name in s_names) {
                classes.Class(name, static added => added.Attribute("x", "int").Method("F", "bool", "int y")).Inherits(name, "n0");
                if (name == "n0")
                    continue;
                states.State(name).Transition("n0", name, "go");
                plan.Task(name, start, TimeSpan.FromHours(5));
            }
        }, warmup: 256));
        Assert.All<MermaidBuilder>([classes, states, plan, chart], builder => GeneratedDiagram.Parse(builder));
    }

    /// <summary>Both ways to add what stands in something: a lambda that uses nothing from around it, and the builder in a variable.</summary>
    [Fact]
    public void TreesAndBoards_AreBuiltAgainForNothing() {
        MindmapBuilder map = MermaidDiagram.Mindmap("Root");
        TimelineBuilder timeline = MermaidDiagram.Timeline();
        JourneyBuilder journey = MermaidDiagram.Journey();
        KanbanBuilder board = MermaidDiagram.Kanban();
        TreeViewBuilder tree = MermaidDiagram.TreeView();
        TreemapBuilder sizes = MermaidDiagram.Treemap();
        IshikawaBuilder bones = MermaidDiagram.Ishikawa("Effect");
        MermaidBuilder[] all = [map, timeline, journey, board, tree, sizes, bones];
        Assert.Equal(0, Allocations.Measure(() => {
            foreach (MermaidBuilder builder in all)
                builder.Clear();
            MindmapBuilder topic = map.InTopic("group");
            TimelineBuilder period = timeline.InSection("group");
            JourneyBuilder section = journey.InSection("group");
            KanbanColumnBuilder column = board.InColumn("group");
            TreeViewBuilder folder = tree.InFolder("group");
            TreemapBuilder group = sizes.InGroup("group");
            IshikawaBuilder cause = bones.InCause("group");
            foreach (string name in s_names) {
                topic.Topic(name, static inner => inner.Topics("a", "b"));
                period.Period(name, "a", "b");
                section.Task(name, 3, "Ann");
                column.Card(name, assigned: "Ann", priority: KanbanPriority.High);
                folder.Folder(name, static inner => inner.File("a", "about"));
                group.Group(name, static inner => inner.Leaf("a", 2.5));
                cause.Cause(name, static inner => inner.Causes("a", "b"));
            }
        }, warmup: 256));
        Assert.All(all, builder => GeneratedDiagram.Parse(builder));
    }

    /// <summary>The names of a chart are its texts, and git's branches are builders.</summary>
    [Fact]
    public void GraphsAndCharts_AreBuiltAgainForNothing() {
        GitGraphBuilder graph = MermaidDiagram.GitGraph();
        QuadrantBuilder quadrant = MermaidDiagram.Quadrant();
        RadarBuilder radar = MermaidDiagram.Radar();
        SankeyBuilder sankey = MermaidDiagram.Sankey();
        PacketBuilder packet = MermaidDiagram.Packet();
        VennBuilder venn = MermaidDiagram.Venn();
        CynefinBuilder cynefin = MermaidDiagram.Cynefin();
        WardleyBuilder wardley = MermaidDiagram.Wardley();
        MermaidBuilder[] all = [graph, quadrant, radar, sankey, packet, venn, cynefin, wardley];
        Assert.Equal(0, Allocations.Measure(() => {
            foreach (MermaidBuilder builder in all)
                builder.Clear();
            GitGraphBuilder branch = graph.Commit("first").InBranch("a branch");
            foreach (string name in s_names) {
                branch.Commit(name, tag: "v1");
                graph.CherryPick(name).Branch("other", static other => other.Commit());
            }
            graph.Merge("a branch");
            quadrant.XAxis("low", "high").Quadrants("one", "two", "three", "four");
            radar.Range(0, 10).Graticule(RadarGraticule.Polygon);
            venn.Sets("a", "b").Union(["a", "b"], "both", static both => both.Text("x", 0x112233), 2, new() { Fill = 1 });
            wardley.Anchor("root", 0.9, 0.5).InPipeline("root").Component("inside", 0.3);
            string last = "last";
            foreach (string name in s_names) {
                quadrant.Point(name, 0.25, 0.75, 5, new() { Fill = 0xff0000, Stroke = 2, StrokeWidth = 1 });
                radar.Axis(name).Curve(name, s_values); // an array: a list written here is one more array for each call in a Debug build
                sankey.Flow(name, last, 2).Flow("first", name, 1);
                packet.Field(name, 7);
                venn.Set(name, size: 3, style: new() { Fill = 1 }).InSet(name).Texts("x", "y");
                cynefin.Items(CynefinDomainKind.Clear, name).Transition(CynefinDomainKind.Clear, CynefinDomainKind.Complex, name);
                wardley.Component(name, 0.5, 0.25, WardleyStrategy.Buy, inertia: true, (1, 2)).Depends("root", name, "needs").Evolve(name, 0.5);
                last = name;
            }
        }, warmup: 256));
        Assert.All(all, builder => GeneratedDiagram.Parse(builder));
    }

    [Fact]
    public void BoxesAndLines_AreBuiltAgainForNothing() {
        FlowchartBuilder lanes = MermaidDiagram.Swimlane();
        BlockBuilder blocks = MermaidDiagram.Block(columns: 3);
        ArchitectureBuilder services = MermaidDiagram.Architecture();
        RequirementBuilder requirements = MermaidDiagram.Requirements(DiagramDirection.LeftToRight);
        C4Builder systems = MermaidDiagram.C4(shapesPerRow: 3);
        UseCaseBuilder uses = MermaidDiagram.UseCase();
        AgentflowBuilder agents = MermaidDiagram.Agentflow();
        MermaidBuilder[] all = [lanes, blocks, services, requirements, systems, uses, agents];
        Assert.Equal(0, Allocations.Measure(() => {
            foreach (MermaidBuilder builder in all)
                builder.Clear();
            FlowchartBuilder lane = lanes.InSubgraph("group");
            BlockBuilder group = blocks.InGroup("group", "A group", columns: 2);
            blocks.Group("other", static other => other.Space().Arrow("arrow", "x"), span: 2);
            ArchitectureBuilder cloud = services.InGroup("cloud", "A group", "cloud");
            cloud.Junction("middle");
            AgentflowBuilder agent = agents.Input("ask", value: "now").Connector("api", "An API", "http").Collapse("agent").InFlow("agent", "The agent");
            UseCaseBuilder desk = uses.Actor("clerk", "A clerk", UseCaseFigure.Hollow).InBoundary("desk", "The desk");
            C4Builder shop = systems.InBoundary("shop", "A shop", type: "SYSTEM");
            foreach (string name in s_names) {
                cloud.Service(name, "A service", "server").Edge(name, "middle", "goes", arrows: ArchitectureArrows.End);
                requirements.Requirement(name, "What it says", "1.1", RequirementRisk.High, RequirementMethod.Test).Relation(name, "n1", RequirementRelationKind.Traces);
                shop.Container(name, "A container", technology: "C#", description: "Does things").Relation(name, "n1", "calls", "HTTPS");
                agent.Tool(name, "Does it", parameters: "a :: B", connector: "api.call").Edge("ask", name, "does", style: new MermaidStyle { Stroke = 0xff }).Metadata(name, ("retry", "2"));
                desk.UseCase(name, "Does it", stereotype: "main").Edge("clerk", name, "does", new FlowchartArrow { Style = new MermaidStyle { Stroke = 0xff } }).Note(name, "Often");
                lane.Node(name);
                group.Block(name, "A block", span: 2).Edge(name, "arrow", "goes", FlowchartArrow.Dotted);
            }
            blocks.Style(new MermaidStyle { Fill = 0xffe0e0 }, "n1");
            services.AlignRow("n1", "n2");
            uses.Include("n1", "n2").Table("order", ("id", "7"), ("line", "a"), ("line", "b"));
            systems.Style(new MermaidStyle { Fill = 0xffe0e0 }, "n1").RelationStyle("n1", "n1", moveY: -10);
            requirements.Element("part", "software").Style(new MermaidStyle { Fill = 0xffe0e0, Dashed = true }, "n1");
        }, warmup: 256));
        Assert.All(all, builder => GeneratedDiagram.Parse(builder));
    }

    [Fact]
    public void EveryBuilder_WritesToABufferForNothing() {
        var buffer = new ArrayBufferWriter<char>(1 << 16);
        using var output = new StreamWriter(Stream.Null);
        Assert.All(LiteralTextTests.Places("Order <API> #1; \uFB02\u00B0 *x* direction LR"), place => {
            Assert.Equal(0, Allocations.Measure(() => {
                buffer.ResetWrittenCount();
                place.Builder.WriteTo(buffer);
            }, warmup: 64));
            Assert.Equal(0, Allocations.Measure(() => place.Builder.WriteTo(output), warmup: 64));
        });
    }
}
