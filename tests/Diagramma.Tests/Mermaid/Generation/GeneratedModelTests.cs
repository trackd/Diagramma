using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Diagrams.Entity;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Git;
using Diagramma.Mermaid.Diagrams.Mindmap;
using Diagramma.Mermaid.Diagrams.Radar;
using Diagramma.Mermaid.Diagrams.Requirement;
using Diagramma.Mermaid.Diagrams.Wardley;
using Diagramma.Mermaid.Diagrams.ZenUml;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>
/// Diagrams by chance from a fixed seed through every builder, with labels Mermaid could read as syntax: the source must parse without a
/// word and the drawing must show each label as it was given. With DIAGRAMMA_BUILDER_SOURCES set to a file, the sources and their labels are
/// written there, for tools/mermaid-comparison/builder-sources.mjs to check them with Mermaid 13.
/// </summary>
public class GeneratedModelTests {
    private const int Count = 40;
    private static readonly string[] s_labels = [
        "Orders", "end", "graph", "subgraph", "class", "state", "title", "x", "say \"hi\"", "a 'b' `c`", "[x] {y} (z)", "a]", "two\nlines", "#35;", "# heading", "50%% off", "%% note",
        @"C:\new\temp", @"\n", "宽字符", "שלום", "é ñ", "👩‍👩‍👧", "a: b", "a; b", "a, b", "a | b", "<b>tag</b>", "&amp; &lt;", "a --> b", "A->>B: c", "1. one", "- two", "**bold** _it_", "$x$", "@{ shape: x }",
        ":::c", "~T~", "https://a.example/b?c=d&e=f", "note right of", "[*]", "---", "", " ", "accTitle: x", "click A", "default", "0", "o", "100%",
    ];

    private static readonly string[] s_types = ["flowchart", "sequence", "class", "state", "entity", "gantt", "pie", "xychart", "mindmap", "timeline", "journey", "kanban", "treeview", "treemap", "ishikawa", "eventmodeling", "railroad", "json", "zenuml", "git", "quadrant", "radar", "sankey", "packet", "venn", "cynefin", "wardley", "swimlane", "block", "architecture", "requirement", "c4", "usecase", "agentflow"];

    public static TheoryData<string> Types() => [.. s_types];

    [Theory]
    [MemberData(nameof(Types))]
    public void Model_KeepsItsLabelsThroughTheSource(string type) {
        var broken = new List<string>();
        for (int index = 0; index < Count; index++) {
            (MermaidBuilder builder, List<string> labels) = Generate(type, index);
            string source = builder.ToMermaid();
            MermaidDocument document = SceneParser.Parse(source);
            if (!document.Diagnostics.IsEmpty)
                broken.Add($"{index}: {document.Diagnostics[0].Code}\n{source}");
            else {
                string drawn = GeneratedDiagram.DrawnText(builder);
                foreach (string label in labels)
                    if (!drawn.Contains(GeneratedDiagram.WithoutSpace(label), StringComparison.Ordinal)) {
                        broken.Add($"{index}: lacks {label}\n{source}");
                        break;
                    }
            }
        }
        Assert.True(broken.Count == 0, $"{broken.Count} of {Count}:\n{string.Join('\n', broken.Take(3))}");
    }

    /// <summary>
    /// The model as it was built against the model the source parses to: groups, boxes, lines with their ends, click links with
    /// their address and tooltip, and the colours of styles, boxes and grounds, by the parts of the drawing.
    /// </summary>
    [Theory]
    [MemberData(nameof(Types))]
    public void Model_IsReadAsItWasBuilt(string type) {
        var broken = new List<string>();
        for (int index = 0; index < Count; index++) {
            var random = new Random((type.Length * 7919) + (type[0] * 101) + index + 100_000);
            (MermaidBuilder builder, List<string> expected) = GenerateParts(type, random);
            string source = builder.ToMermaid();
            MermaidDocument document = SceneParser.Parse(source);
            if (MermaidDiagram.Arrange(document) is not { } scene || !document.Diagnostics.IsEmpty) {
                broken.Add($"{index}: {(document.Diagnostics.IsEmpty ? "no scene" : document.Diagnostics[0].ToString())}\n{source}");
                continue;
            }
            string[] found = [.. scene.Parts.SelectMany(part => Parts(scene, part))];
            string svg = builder.ToSvg();
            string[] lacking = [.. expected.Except(found).Where(part => part[0] != '#' || !svg.Contains(part, StringComparison.OrdinalIgnoreCase))];
            if (lacking.Length > 0)
                broken.Add($"{index}: lacks {string.Join(", ", lacking)} in {string.Join(", ", found)}\n{source}");
        }
        Assert.True(broken.Count == 0, $"{broken.Count} of {Count}:\n{string.Join('\n', broken.Take(3))}");

        static IEnumerable<string> Parts(PixelScene scene, ScenePart part) {
            if (part.From >= 0 && part.To >= 0)
                yield return $"{scene.Parts[part.From].Id}>{scene.Parts[part.To].Id}";
            else
                yield return part.Id.Length > 0 ? part.Id : part.Text;
            if (part.Link is { } link)
                yield return $"{part.Id}@{link.Url}@{part.Tooltip}";
        }
    }

    private static (MermaidBuilder, List<string>) GenerateParts(string type, Random random) {
        var parts = new List<string>();
        List<string> texts = parts; // where nothing has a name, the parts are found by what they show
        int nodes = random.Next(3, 7);
        string Name(int at) {
            string name = $"N{at}";
            if (!parts.Contains(name))
                parts.Add(name);
            return name;
        }
        string Url(string name, string? tip) {
            string url = $"https://a.example/{random.Next(99)}?b=c&d={random.Next(9)}#e";
            parts.Add($"{name}@{url}@{tip}");
            return url;
        }
        (string, string) Line(int from, int to) {
            parts.Add($"N{from}>N{to}");
            return (Name(from), Name(to));
        }
        string? Tip() => random.Next(2) == 0 ? null : "a tip";
        int Ink() {
            int ink = random.Next(0x1000000);
            parts.Add($"#{ink:x6}"); // A colour the drawing must hold.
            return ink;
        }
        MermaidStyle Look() => new() { Fill = Ink(), Stroke = Ink(), Text = random.Next(0x1000000), StrokeWidth = random.Next(1, 5), Dashed = random.Next(2) == 0, Bold = random.Next(2) == 0 };
        switch (type) {
            case "flowchart": {
                FlowchartBuilder chart = MermaidDiagram.Flowchart();
                FlowchartNodeShape[] shapes = Enum.GetValues<FlowchartNodeShape>();
                _ = chart.Subgraph("Outer", "Outer group", outer => {
                    _ = outer.Node(Name(0), "first", shapes[random.Next(shapes.Length)]);
                    _ = outer.Subgraph("Inner", inner => _ = inner.Node(Name(1), "second", shapes[random.Next(shapes.Length)]), DiagramDirection.LeftToRight);
                });
                parts.AddRange(["Outer", "Inner"]);
                for (int i = 2; i < nodes; i++)
                    _ = chart.Node(Name(i));
                for (int i = 1; i < nodes; i++) {
                    (string from, string to) = Line(random.Next(i), i);
                    _ = chart.Edge(from, to, random.Next(2) == 0 ? default : (MermaidLabel)$"edge {i}");
                }
                string? tip = Tip();
                _ = chart.Style(Look(), Name(0), Name(nodes - 1)).Link("N1", Url("N1", tip), tip);
                return (chart, parts);
            }
            case "class": {
                ClassDiagramBuilder chart = MermaidDiagram.ClassDiagram().Namespace("Space", space => _ = space.Class(Name(0), members => _ = members.Attribute("id", "int").Method("run", "void", "int count")).Class(Name(1)));
                parts.Add("Space");
                for (int i = 2; i < nodes; i++)
                    _ = chart.Class(Name(i));
                ClassRelationKind[] kinds = Enum.GetValues<ClassRelationKind>();
                for (int i = 1; i < nodes; i++) {
                    (string from, string to) = Line(random.Next(i), i);
                    _ = chart.Relation(from, to, $"line {i}", kinds[random.Next(kinds.Length)], "1", "*");
                }
                string? tip = Tip();
                return (chart.Link("N0", Url("N0", tip), tip).Style(new MermaidStyle { Fill = Ink(), StrokeWidth = 2 }, "N1", "N2"), parts);
            }
            case "state": {
                StateDiagramBuilder chart = MermaidDiagram.StateDiagram().Composite("Whole", "The whole", whole => _ = whole.State(Name(0), "first").State(Name(1)).Transition("N0", "N1"));
                parts.AddRange(["Whole", "N0>N1"]);
                for (int i = 2; i < nodes; i++)
                    _ = chart.State(Name(i));
                for (int i = 3; i < nodes; i++) {
                    (string from, string to) = Line(random.Next(2, i), i);
                    _ = chart.Transition(from, to, random.Next(2) == 0 ? null : $"step {i}");
                }
                string? tip = Tip();
                string url = $"https://a.example/{random.Next(99)}";
                parts.Add($"N2@{url}@{tip ?? url}"); // Mermaid's grammar needs a tooltip here: the address when none is given.
                _ = chart.Transition("Whole", "N2").Link("N2", url, tip);
                parts.Add("Whole>N2");
                return (chart.Style(new MermaidStyle { Fill = Ink(), Text = Ink() }, "N0", "N2"), parts);
            }
            case "sequence": {
                SequenceBuilder chart = MermaidDiagram.Sequence().AutoNumber();
                _ = chart.Box("Team", box => _ = box.Participant(Name(0), "first").Actor(Name(1), "second"), new RgbaColor(Ink()));
                for (int i = 2; i < nodes; i++)
                    _ = chart.Participant(Name(i));
                void Say(SequenceBuilder body, string text) {
                    (string from, string to) = Line(random.Next(nodes), random.Next(nodes));
                    _ = body.Message(from, to, text);
                }
                for (int i = 0; i < 3; i++)
                    _ = random.Next(7) switch {
                        0 => chart.Loop("again", body => Say(body, "in a loop")),
                        1 => chart.Opt("perhaps", body => Say(body, "in an option")),
                        2 => chart.Alt("one", body => Say(body, "in the first")).Else("two", body => Say(body, "in the second")),
                        3 => chart.Par("one", body => Say(body, "in the first")).And("two", body => Say(body, "in the second")),
                        4 => chart.Critical("must", body => Say(body, "in a must")).Option("else", body => Say(body, "in an else")),
                        5 => chart.Break("stop", body => Say(body, "in a break")),
                        _ => chart.Rect(new RgbaColor(Ink()), body => Say(body, "in a ground")),
                    };
                Say(chart.AutoNumber(random.Next(99), random.Next(1, 9)), "at the end");
                return (chart, parts);
            }
            case "entity": {
                EntityDiagramBuilder chart = MermaidDiagram.EntityDiagram((DiagramDirection)random.Next(4));
                EntityCardinality[] ends = [.. Enum.GetValues<EntityCardinality>().Where(end => end != EntityCardinality.Parent)];
                for (int i = 0; i < nodes; i++)
                    _ = chart.Entity(Name(i), fields => _ = fields.PrimaryKey("id", "int").ForeignKey("other", "int"));
                for (int i = 1; i < nodes; i++) {
                    (string from, string to) = Line(random.Next(i), i);
                    _ = chart.Relation(from, ends[random.Next(ends.Length)], to, ends[random.Next(ends.Length)], $"line {i}", random.Next(2) == 0);
                }
                return (chart, parts);
            }
            case "gantt": {
                GanttBuilder chart = MermaidDiagram.Gantt();
                for (int i = 0; i < nodes; i++) {
                    if (i % 2 == 0)
                        _ = chart.InSection($"part {i}");
                    _ = chart.Task(Name(i), $"task {i}", i == 0 ? new DateTime(2024, 1, 1) : GanttStart.After($"N{i - 1}"), TimeSpan.FromDays(random.Next(1, 9)), i % 3 == 1 ? GanttTags.Critical : GanttTags.None);
                }
                return (chart.Link("N0", Url("N0", null)), parts);
            }
            case "pie": {
                PieChartBuilder chart = MermaidDiagram.PieChart();
                for (int i = 0; i < nodes; i++)
                    _ = chart.Slice(Name(i), random.Next(1, 100));
                return (chart, parts);
            }
            case "mindmap": {
                MindmapNodeShape[] shapes = Enum.GetValues<MindmapNodeShape>();
                MindmapBuilder chart = MermaidDiagram.Mindmap("Root", shapes[random.Next(shapes.Length)]), inner = chart;
                for (int i = 0; i < nodes; i++) {
                    texts.Add($"N{i}");
                    if (random.Next(2) == 0)
                        inner = inner.InTopic($"N{i}", shapes[random.Next(shapes.Length)]);
                    else
                        _ = (random.Next(2) == 0 ? chart : inner).Topic($"N{i}", shapes[random.Next(shapes.Length)]);
                }
                return (chart, texts);
            }
            case "timeline": {
                TimelineBuilder chart = MermaidDiagram.Timeline(random.Next(2) == 0 ? DiagramDirection.LeftToRight : DiagramDirection.TopToBottom);
                for (int i = 0; i < nodes; i++) {
                    texts.AddRange([$"N{i}", $"E{i}"]);
                    _ = (i % 2 == 0 ? chart : chart.InSection("part")).Period($"N{i}", $"E{i}", "more");
                }
                return (chart, texts);
            }
            case "journey": {
                JourneyBuilder chart = MermaidDiagram.Journey();
                for (int i = 0; i < nodes; i++) {
                    int score = random.Next(6);
                    texts.Add($"N{i}: {score} (Ann, Bo)");
                    _ = (i % 2 == 0 ? chart : chart.InSection("part")).Task($"N{i}", score, "Ann", "Bo");
                }
                return (chart, texts);
            }
            case "kanban": {
                KanbanBuilder chart = MermaidDiagram.Kanban().Columns("Todo", "Done");
                KanbanPriority[] priorities = Enum.GetValues<KanbanPriority>();
                for (int i = 0; i < nodes; i++) {
                    texts.Add($"N{i}");
                    _ = chart.InColumn(i % 2 == 0 ? "Todo" : "Done").Card($"N{i}", assigned: random.Next(2) == 0 ? "Ann" : null, ticket: $"MC-{i}", priority: priorities[random.Next(priorities.Length)]);
                }
                return (chart, texts);
            }
            case "treeview": {
                TreeViewBuilder chart = MermaidDiagram.TreeView(), inner = chart;
                for (int i = 0; i < nodes; i++) {
                    texts.Add($"N{i}");
                    if (random.Next(2) == 0)
                        inner = inner.InFolder($"N{i}", highlight: random.Next(2) == 0);
                    else
                        _ = (random.Next(2) == 0 ? chart : inner).File($"N{i}", icon: "file");
                }
                return (chart, texts);
            }
            case "treemap": {
                TreemapBuilder chart = MermaidDiagram.Treemap(), group = chart.InGroup("Whole", new MermaidStyle { Fill = 0x112233 });
                for (int i = 0; i < nodes; i++) {
                    texts.Add($"N{i}");
                    _ = (i % 2 == 0 ? chart : group).Leaf($"N{i}", random.Next(10, 99), random.Next(2) == 0 ? default : Look());
                }
                return (chart, texts);
            }
            case "ishikawa": {
                IshikawaBuilder chart = MermaidDiagram.Ishikawa("Effect"), cause = chart;
                for (int i = 0; i < nodes; i++) {
                    texts.Add($"N{i}");
                    cause = (random.Next(2) == 0 ? chart : cause).InCause($"N{i}");
                }
                return (chart, texts);
            }
            case "eventmodeling": {
                EventModelingBuilder chart = MermaidDiagram.EventModeling();
                for (int i = 0; i < nodes; i++) {
                    parts.Add($"{i + 1:00}"); // Mermaid gives a step a number, not a name
                    if (i > 0)
                        parts.Add($"{i:00}>{i + 1:00}");
                    _ = (i % 3) switch {
                        0 => chart.Ui($"N{i}"),
                        1 => chart.Command($"N{i}", "{ id: 1 }", from: $"N{i - 1}"),
                        _ => chart.Event($"Lane.N{i}", "a\nb"),
                    };
                }
                return (chart, texts);
            }
            case "railroad": {
                texts.AddRange(["N0", "N1", "? N2 ?", "N3"]);
                return (MermaidDiagram.Railroad().Rule("a", a => a.Terminal("N0").Optional(b => b.Rule("N1")).Choice(c => c.Special("N2").Sequence(d => d.Terminals("N3", "x")))), texts);
            }
            case "zenuml": {
                ZenUmlBuilder chart = MermaidDiagram.ZenUml().Group("Inside", group => group.Database("N0").Participant("N1", kind: ZenUmlParticipantKind.Cloud, fill: new RgbaColor(0xffeedd)));
                parts.AddRange(["N0", "N1", "N0>N1", "N1>N0", "N2>N0"]);
                return (chart.Call("N0", "N1", "go(x)", call => call.If("a > b", yes => yes.Return("one")).Else(no => no.Send("N1", "N0", "two"))).Create("N1", "N2").Reply("N2", "N0", "x"), parts);
            }
            case "json": {
                texts.AddRange(["N0", "N1: 5"]);
                return (MermaidDiagram.Json("{\"N0\": {\"N1\": 5}}").Style(new() { Fill = Ink() }, "N0.N1"), texts);
            }
            case "git": {
                GitGraphBuilder chart = MermaidDiagram.GitGraph(random.Next(2) == 0 ? DiagramDirection.LeftToRight : DiagramDirection.BottomToTop).Commit(Name(0)), other = chart.InBranch(Name(1)).Commit(Name(2));
                GitCommitType[] kinds = Enum.GetValues<GitCommitType>();
                for (int i = 3; i < nodes; i++)
                    _ = (random.Next(2) == 0 ? chart : other).Commit(Name(i), kind: kinds[random.Next(kinds.Length)]);
                _ = chart.Commit(Name(90)).Merge("N1", Name(91));
                return (chart.Branch(Name(92), last => last.CherryPick("N2")), parts);
            }
            case "quadrant": {
                QuadrantBuilder chart = MermaidDiagram.Quadrant().XAxis("low", "high").Quadrants("Best", bottomLeft: "Worst");
                texts.AddRange(["Best", "Worst"]);
                for (int i = 0; i < nodes; i++) {
                    texts.Add($"N{i}");
                    _ = chart.Point($"N{i}", random.NextDouble(), random.NextDouble(), random.Next(2) == 0 ? null : random.Next(3, 20), new() { Fill = Ink(), Stroke = Ink(), StrokeWidth = random.Next(1, 5) });
                }
                return (chart, texts);
            }
            case "radar": {
                RadarBuilder chart = MermaidDiagram.Radar().Graticule((RadarGraticule)random.Next(2), random.Next(2, 6)).Range(random.Next(3), 100);
                for (int i = 0; i < nodes; i++)
                    _ = chart.Axis(Name(i));
                for (int i = 0; i < 3; i++) {
                    texts.Add($"curve {i}");
                    _ = chart.Curve($"curve {i}", Enumerable.Range(0, nodes), _ => random.Next(5, 90));
                }
                return (chart, texts);
            }
            case "sankey": {
                SankeyBuilder chart = MermaidDiagram.Sankey();
                for (int i = 1; i < nodes; i++) {
                    texts.AddRange([$"N{i - 1}", $"N{i}"]);
                    _ = chart.Flow($"N{random.Next(i)}", $"N{i}", random.Next(1, 90)).Flow($"N{i - 1}", $"N{i}", random.Next(1, 90) / 8.0);
                }
                return (chart, texts);
            }
            case "packet": {
                PacketBuilder chart = MermaidDiagram.Packet();
                for (int i = 0, at = 0; i < nodes; i++) {
                    int bits = random.Next(1, 50);
                    texts.Add($"{at}-{at + bits - 1}: N{i}");
                    at += bits;
                    _ = chart.Field($"N{i}", bits);
                }
                return (chart, texts);
            }
            case "venn": {
                VennBuilder chart = MermaidDiagram.Venn();
                for (int i = 0; i < 3; i++)
                    _ = random.Next(2) == 0 ? chart.Set(Name(i), size: random.Next(5, 20), content: set => set.Text("in it"), style: new() { Fill = Ink(), Stroke = Ink(), StrokeWidth = 2 }) : chart.InSet(Name(i)).Texts("in it", "too") is null ? chart : chart;
                parts.AddRange(["N0,N1", "N0,N1,N2"]);
                VennPartBuilder both = chart.InUnion(["N0", "N1"], "Both", style: new() { Fill = Ink() });
                _ = both.Text("shared", random.Next(0x1000000));
                return (chart.Union(["N0", "N1", "N2"], "All"), parts);
            }
            case "cynefin": {
                CynefinBuilder chart = MermaidDiagram.Cynefin();
                CynefinDomainKind[] domains = Enum.GetValues<CynefinDomainKind>();
                for (int i = 0; i < nodes; i++) {
                    texts.Add($"N{i}");
                    CynefinDomainKind from = domains[random.Next(5)], to = domains[((int)from + random.Next(1, 5)) % 5];
                    _ = chart.Items(domains[random.Next(5)], $"N{i}").Transition(from, to, random.Next(2) == 0 ? null : "goes");
                    texts.Add($"{from}>{to}".ToLowerInvariant());
                }
                return (chart, texts);
            }
            case "wardley": {
                WardleyBuilder chart = MermaidDiagram.Wardley().Size(900, 500).Anchor(Name(0), 0.9, 0.5);
                for (int i = 1; i < nodes; i++) {
                    _ = chart.Component(Name(i), random.NextDouble(), random.NextDouble(), (WardleyStrategy)random.Next(5), inertia: random.Next(2) == 0, random.Next(2) == 0 ? null : (-10, 5));
                    (string from, string to) = Line(random.Next(i), i);
                    _ = random.Next(2) == 0 ? chart.Depends(from, to, "needs", dashed: random.Next(2) == 0) : chart.Flow(from, to);
                }
                WardleyPipelineBuilder pipeline = chart.Evolve("N1", 0.9).InPipeline("N1");
                parts.AddRange(["N1_early", "N1_late", "N1_late>N0"]);
                _ = pipeline.Component("early", 0.1, (3, 4)).Component("late", 0.8);
                return (chart.Flow("N0", "late", flow: WardleyFlow.Backward).Annotation("why", 0.4, 0.4).AnnotationList(0.1, 0.1), parts);
            }
            case "swimlane": {
                FlowchartBuilder chart = MermaidDiagram.Swimlane(DiagramDirection.LeftToRight);
                parts.AddRange(["One", "Two"]);
                for (int i = 0; i < nodes; i++) {
                    _ = chart.InSubgraph(i % 2 == 0 ? "One" : "Two").Node(Name(i));
                    if (i > 0) {
                        (string from, string to) = Line(random.Next(i), i);
                        _ = chart.Edge(from, to);
                    }
                }
                return (chart.Style(Look(), Name(0)), parts);
            }
            case "block": {
                BlockBuilder chart = MermaidDiagram.Block(columns: 3), inner = chart.InGroup("Outer", "Outer group", span: 2, columns: 2);
                BlockShape[] shapes = Enum.GetValues<BlockShape>();
                BlockArrowDirection[] ways = Enum.GetValues<BlockArrowDirection>();
                parts.Add("Outer");
                for (int i = 0; i < nodes; i++) {
                    BlockBuilder at = random.Next(2) == 0 ? chart : inner;
                    _ = random.Next(3) == 0 ? at.Space().Arrow(Name(i), "way", ways[random.Next(ways.Length)]) : at.Block(Name(i), $"block {i}", shapes[random.Next(shapes.Length)], random.Next(1, 4));
                }
                _ = inner.Block("last");
                for (int i = 1; i < nodes; i++) {
                    (string from, string to) = Line(random.Next(i), i);
                    FlowchartArrow arrow = new() { Line = (FlowchartEdgeStroke)random.Next(3), Start = (FlowchartArrowHead)random.Next(4), End = (FlowchartArrowHead)random.Next(4) };
                    _ = chart.Edge(from, to, random.Next(2) == 0 ? default : (MermaidLabel)$"edge {i}", arrow);
                }
                return (chart.Style(Look(), Name(0)), parts);
            }
            case "architecture": {
                ArchitectureBuilder chart = MermaidDiagram.Architecture(), inner = chart.InGroup("Outer", "Outer group", "cloud").InGroup("Inner");
                ArchitecturePort[] sides = Enum.GetValues<ArchitecturePort>();
                parts.AddRange(["Outer", "Inner"]);
                for (int i = 0; i < nodes; i++) {
                    ArchitectureBuilder at = random.Next(3) switch { 0 => chart, 1 => chart.InGroup("Outer"), _ => inner };
                    _ = random.Next(4) == 0 ? at.Junction(Name(i)) : at.Service(Name(i), $"service {i}", random.Next(2) == 0 ? null : "database");
                }
                for (int i = 1; i < nodes; i++) {
                    var arrows = (ArchitectureArrows)random.Next(4);
                    int other = random.Next(i);
                    // The drawing says that a line leads to its only arrowhead.
                    _ = arrows == ArchitectureArrows.Start ? Line(i, other) : Line(other, i);
                    (ArchitecturePort fromPort, ArchitecturePort toPort) = (sides[random.Next(4)], sides[random.Next(4)]);
                    _ = chart.Edge(Name(other), Name(i), random.Next(2) == 0 ? default : (MermaidLabel)$"edge {i}", fromPort, toPort, arrows);
                }
                return (chart, parts);
            }
            case "requirement": {
                RequirementBuilder chart = MermaidDiagram.Requirements(DiagramDirection.LeftToRight);
                for (int i = 0; i < nodes; i++) {
                    _ = random.Next(3) == 0 ? chart.Element(Name(i), "part", document: "doc") : chart.Requirement(Name(i), $"text {i}", $"{i}.1",
                        (RequirementRisk)random.Next(3), (RequirementMethod)random.Next(4), (RequirementKind)random.Next(6));
                    if (i > 0) {
                        (string from, string to) = Line(random.Next(i), i);
                        _ = chart.Relation(from, to, (RequirementRelationKind)random.Next(7));
                    }
                }
                return (chart.Style(Look(), Name(0)), parts);
            }
            case "c4": {
                C4Builder chart = MermaidDiagram.C4((C4DiagramKind)random.Next(5)), inner = chart.InBoundary("Outer", "Outer boundary", "SYSTEM").InDeploymentNode("Inner", description: "A machine");
                parts.AddRange(["Outer", "Inner"]);
                for (int i = 0; i < nodes; i++) {
                    C4Builder at = i switch { 0 => chart, 1 => chart.InBoundary("Outer"), 2 => inner, _ => random.Next(3) switch { 0 => chart, 1 => chart.InBoundary("Outer"), _ => inner } };
                    bool external = random.Next(2) == 0;
                    _ = random.Next(5) switch {
                        0 => at.Person(Name(i), $"person {i}", "someone", external),
                        1 => at.SystemQueue(Name(i), $"system {i}", external: external),
                        2 => at.Container(Name(i), $"container {i}", "C#", "does things", external),
                        3 => at.ContainerDatabase(Name(i), description: "keeps things", external: external),
                        _ => at.Component(Name(i), technology: "F#", external: external),
                    };
                    if (i > 0) {
                        var kind = (C4RelationKind)random.Next(7);
                        int other = random.Next(i);
                        _ = kind == C4RelationKind.Back ? Line(i, other) : Line(other, i);
                        _ = chart.Relation($"N{other}", $"N{i}", $"relation {i}", random.Next(2) == 0 ? default : (MermaidLabel)"HTTPS", kind);
                    }
                }
                var colors = new MermaidStyle { Fill = Ink(), Stroke = Ink(), Text = random.Next(0x1000000) };
                return (chart.Style(colors, Name(0)).RelationStyle("N0", "N1", new MermaidStyle { Stroke = 0x123456 }, moveY: -10), parts);
            }
            case "usecase": {
                UseCaseBuilder chart = MermaidDiagram.UseCase(), shop = chart.InBoundary("Shop", "The shop", package: true);
                parts.Add("Shop");
                FlowchartArrow[] arrows = [default, FlowchartArrow.Open, new() { End = FlowchartArrowHead.Circle }, new() { End = FlowchartArrowHead.Cross }, new() { Length = 3, Style = new MermaidStyle { Stroke = 0x123456 } }];
                for (int i = 0; i < nodes; i++) {
                    UseCaseBuilder at = i == 0 || random.Next(2) == 0 ? shop : chart;
                    _ = i % 2 == 0 ? at.Actor(Name(i), $"actor {i}", (UseCaseFigure)random.Next(3), stereotype: random.Next(2) == 0 ? null : "human")
                        : at.UseCase(Name(i), $"case {i}", rectangle: random.Next(2) == 0);
                    if (i == 0)
                        continue;
                    int other = random.Next(i);
                    (string from, string to) = Line(other, i);
                    _ = (i - other) % 2 != 0 ? chart.Edge(from, to, random.Next(2) == 0 ? default : (MermaidLabel)$"line {i}", arrows[random.Next(arrows.Length)])
                        : i % 2 == 0 || random.Next(3) == 0 ? chart.Inherits(from, to) : random.Next(2) == 0 ? chart.Include(from, to) : chart.Extend(from, to);
                }
                return (chart.Style(Look(), Name(1)), parts);
            }
            case "agentflow": {
                AgentflowBuilder chart = MermaidDiagram.Agentflow(), agent = chart.InFlow("agent", "An agent"), inner = agent.InFlow("inner", direction: DiagramDirection.LeftToRight);
                parts.Add("agent");
                AgentflowBuilder[] places = [chart, agent, inner];
                for (int i = 0; i < nodes; i++) {
                    AgentflowBuilder at = i == 0 ? inner : places[random.Next(3)];
                    string label = $"step {i}";
                    _ = random.Next(7) switch {
                        0 => at.Input(Name(i), label, value: "[1]"), 1 => at.Tool(Name(i), label, "a :: B", "C", "d.e"), 2 => at.Decision(Name(i), label), 3 => at.Reference(Name(i), label),
                        4 => at.Action(Name(i), label), 5 => at.Connector(Name(i), label, "http"), _ => at.Task(Name(i), label),
                    };
                    if (i == 0)
                        continue;
                    (string from, string to) = Line(random.Next(i), i);
                    MermaidLabel text = random.Next(2) == 0 ? default : (MermaidLabel)$"line {i}";
                    MermaidStyle style = random.Next(3) == 0 ? new MermaidStyle { Stroke = 0x123456 } : default;
                    _ = random.Next(3) switch { 0 => chart.Edge(from, to, text, 1 + random.Next(3), style), 1 => chart.Failure(from, to, text, 1 + random.Next(3), style), _ => chart.Consults(from, to, text, 1 + random.Next(3), style) };
                }
                return (chart.Style(Look(), Name(0)).Metadata("agent", ("model", "m"), ("a key", "x: }")), parts);
            }
            default: {
                XyChartBuilder chart = MermaidDiagram.XyChart().XAxis("across", "a", "b", "c").YAxis("up", 0, 9);
                return (chart.Bar("Bars", 1, 2, 3).Line("Lines", 3, 2, 1), parts);
            }
        }
    }

    [Fact]
    public void Sources_AreWrittenForMermaid() {
        if (Environment.GetEnvironmentVariable("DIAGRAMMA_BUILDER_SOURCES") is not { Length: > 0 } file)
            return;
        var rows = s_types.SelectMany(type => Enumerable.Range(0, Count).Select(index => {
            (MermaidBuilder builder, List<string> labels) = Generate(type, index);
            return new { type, source = builder.ToMermaid(), labels };
        })).Concat(s_types.SelectMany(type => Enumerable.Range(0, Count).Select(index => {
            (MermaidBuilder builder, _) = GenerateParts(type, new Random((type.Length * 7919) + (type[0] * 101) + index + 100_000));
            return new { type, source = builder.ToMermaid(), labels = new List<string>() };
        })));
        File.WriteAllText(file, JsonSerializer.Serialize(rows));
    }

    private static (MermaidBuilder, List<string>) Generate(string type, int index) {
        var random = new Random((type.Length * 7919) + (type[0] * 101) + index);
        var labels = new List<string>();
        string Label() {
            string label = s_labels[random.Next(s_labels.Length)];
            labels.Add(label);
            return label;
        }
        string OneLine() {
            string label = Label().ReplaceLineEndings("\\"); // a grammar's text shows a line break as \n
            labels[^1] = label;
            return label;
        }
        string Bare() {
            string label = Label().ReplaceLineEndings("/").Replace('\\', '/').Replace('"', '\'');
            labels[^1] = label;
            return label;
        }
        int nodes = random.Next(2, 6);
        string Name(int at) => $"N{at}";
        string Any() => Name(random.Next(nodes));
        switch (type) {
            case "flowchart": {
                FlowchartBuilder chart = MermaidDiagram.Flowchart();
                for (int i = 0; i < nodes; i++)
                    _ = chart.Node(Name(i), Label(), random.Next(3) switch { 0 => FlowchartNodeShape.Rectangle, 1 => FlowchartNodeShape.Rounded, _ => FlowchartNodeShape.Stadium });
                for (int i = 1; i < nodes; i++)
                    _ = chart.Edge(Name(i - 1), Name(i), Label());
                return (chart, labels);
            }
            case "sequence": {
                SequenceBuilder chart = MermaidDiagram.Sequence();
                for (int i = 0; i < nodes; i++)
                    _ = chart.Participant(Name(i), Label());
                for (int i = 0; i < nodes; i++)
                    _ = random.Next(3) switch { 0 => chart.NoteOver(Any(), Label()), 1 => chart.Loop(Label(), body => body.Send(Name(0), Name(1), Label())), _ => chart.Send(Any(), Any(), Label()) };
                return (chart, labels);
            }
            case "class": {
                ClassDiagramBuilder chart = MermaidDiagram.ClassDiagram();
                for (int i = 0; i < nodes; i++)
                    _ = chart.Class(Name(i), Label());
                _ = chart.Relation(Name(0), Name(1), Label()).Note(Name(0), Label());
                return (chart, labels);
            }
            case "state": {
                StateDiagramBuilder chart = MermaidDiagram.StateDiagram();
                for (int i = 0; i < nodes; i++)
                    _ = chart.State(Name(i), Label());
                _ = chart.Transition(Name(0), Name(1), Label()).NoteRight(Name(1), Label());
                return (chart, labels);
            }
            case "entity": {
                EntityDiagramBuilder chart = MermaidDiagram.EntityDiagram();
                for (int i = 0; i < nodes; i++)
                    _ = chart.Entity(Name(i), fields => fields.Field("id", "int", EntityKeys.Primary, Label()));
                _ = chart.OneToMany(Name(0), Name(1), Label());
                return (chart, labels);
            }
            case "gantt": {
                GanttBuilder chart = MermaidDiagram.Gantt().InSection(Label());
                for (int i = 0; i < nodes; i++)
                    _ = chart.Task(Name(i), Label(), new DateTime(2024, 1, 1 + i), TimeSpan.FromDays(random.Next(1, 9)));
                return (chart, labels);
            }
            case "pie": {
                PieChartBuilder chart = MermaidDiagram.PieChart();
                for (int i = 0; i < nodes; i++) {
                    string label = $"{Label()} {i}";
                    labels[^1] = label;
                    _ = chart.Slice(label, random.Next(1, 100));
                }
                return (chart, labels);
            }
            case "mindmap": {
                MindmapBuilder chart = MermaidDiagram.Mindmap(Label()).Topic(Label(), MindmapNodeShape.Hexagon).Topic(Label(), topic => topic.Topic(Label()));
                return (chart.Topic(Label(), MindmapNodeShape.Cloud, topic => topic.Topics(Label(), Label())), labels);
            }
            case "timeline":
                return (MermaidDiagram.Timeline().Period(Label(), Label(), Label()).Section(Label(), section => section.Period(Label(), Label())), labels);
            case "journey":
                return (MermaidDiagram.Journey().Task(Label(), 3, "Ann").Section(Label(), section => section.Task(Label(), random.Next(6), Name(0), Name(1))), labels);
            case "kanban": {
                KanbanBuilder chart = MermaidDiagram.Kanban().Column(Name(0), Label(), column => column.Card(Name(1), Label(), assigned: Label()));
                return (chart.Column(Name(2), Label(), column => column.Card(Name(3), Label(), ticket: Label(), priority: KanbanPriority.High)), labels);
            }
            case "treeview":
                return (MermaidDiagram.TreeView().Folder("f" + Label(), folder => folder.File("g" + Label(), "h" + Label())), labels);
            case "treemap":
                return (MermaidDiagram.Treemap().Leaf(Label(), 500).Group(Label(), group => group.Leaf(Label(), 500)), labels);
            case "ishikawa":
                return (MermaidDiagram.Ishikawa("e" + Label()).Cause("a" + Label(), cause => cause.Causes("b" + Label(), "c" + Label())), labels);
            case "eventmodeling":
                return (MermaidDiagram.EventModeling().Ui("Cart", Label()).Command("Shop.Add", Label() + "\n  " + Label()).NewFlow().Event("Shop.Added", Label(), from: "Shop.Add"), labels);
            case "railroad":
                return (MermaidDiagram.Railroad().Rule("a-1", rule => rule.Terminal(OneLine()).Optional(some => some.Rule(OneLine()).ZeroOrMore(more => more.Special(OneLine())))
                    .Choice(any => any.Terminals(OneLine(), "b").Sequence(both => both.OneOrMore(more => more.Rule("c")).Terminal(OneLine())))), labels);
            case "zenuml":
                return (MermaidDiagram.ZenUml().Participant("A", "a" + Label()).Group("G", group => group.Actor("b" + Label())).Call("A", "B", "c" + Label(), call => call
                    .Loop("d" + Label(), loop => loop.Send("B", "A", "e" + OneLine())).Return("f" + Label()), returns: "g" + Label())
                    .Divider("h" + OneLine()).Reference("i" + Label(), "A", "B").Comment("**bold**").Reply("B", "A", ""), labels);
            case "json":
                // JSON is shown with its escapes.
                return (MermaidDiagram.Json(JsonSerializer.Serialize(new Dictionary<string, object> { ["a" + Bare()] = "b" + Bare() })), labels);
            case "git": {
                string Unique(int at) {
                    string label = $"{Label()} {at}";
                    return labels[^1] = label;
                }
                GitGraphBuilder chart = MermaidDiagram.GitGraph().Commit(Unique(0), tag: Label());
                return (chart.Branch(Unique(1), branch => branch.Commit(Unique(2), tag: Label())).Commit(Unique(3)).Merge(labels[2], Unique(4)), labels);
            }
            case "quadrant":
                return (MermaidDiagram.Quadrant().XAxis(Label(), Label()).YAxis(Label()).Quadrants(Label(), Label(), Label(), Label()).Point("a" + Label(), 0.2, 0.3).Point("b" + Label(), 0.7, 0.8), labels);
            case "radar":
                return (MermaidDiagram.Radar().Axis("a", Label()).Axis("b", Label()).Axis("c", Label()).Curve("1" + Label(), 1, 2, 3).Curve("2" + Label(), 3, 2, 1), labels);
            case "sankey":
                return (MermaidDiagram.Sankey().Flow("a" + Label(), "b" + Label(), 3).Flow("a" + Label(), "b" + Label(), 1).Flow("a" + Label(), "c" + Label(), 2), labels);
            case "packet":
                return (MermaidDiagram.Packet().Field(Label(), 32).Field(Label(), 64), labels);
            case "venn":
                return (MermaidDiagram.Venn().Set("a", Label()).Set("b", b => b.Text(Label())).Union(["a", "b"], Label(), content: both => both.Text(Label())), labels);
            case "cynefin":
                return (MermaidDiagram.Cynefin().Items(CynefinDomainKind.Complex, Label(), Label()).Transition(CynefinDomainKind.Complex, CynefinDomainKind.Complicated, Label()), labels);
            case "wardley": {
                string first = "a" + Label(), second = "b" + Label();
                WardleyBuilder chart = MermaidDiagram.Wardley().Anchor(first, 0.9, 0.3).Component(second, 0.4, 0.6).Depends(first, second, Label()).Note(Label(), 0.2, 0.2).Annotation(Label(), 0.3, 0.8).AnnotationList(0.1, 0.5);
                return (chart.Pipeline(second, line => line.Component("c" + Label(), 0.2).Component("d", 0.7)), labels);
            }
            case "swimlane":
                return (MermaidDiagram.Swimlane().Subgraph("lane", Label(), lane => lane.Node(Name(0), Label()).Decision(Name(1), Label())).Edge(Name(0), Name(1), Label()), labels);
            case "block":
                return (MermaidDiagram.Block().Block(Name(0), "a" + Label()).Block(Name(1), "b" + Label(), BlockShape.Rounded).Arrow(Name(2), "c" + Label())
                    .Group(Name(3), "e" + Label(), group => group.Block(Name(4), "d" + Label())).Edge(Name(0), Name(1), "f" + Label()), labels);
            case "architecture":
                return (MermaidDiagram.Architecture().Service(Name(0), "a" + Label()).Service(Name(1), "b" + Label(), "server").Service(Name(2), "c" + Label(), iconText: "d" + Label())
                    .Group(Name(3), "e" + Label(), group => group.Service(Name(4), "f" + Label())).Edge(Name(0), Name(1), "g" + Label()), labels);
            case "requirement":
                return (MermaidDiagram.Requirements().Requirement("a" + Label(), "b" + Label(), "c" + Label()).Element("d" + Label(), "e" + Label(), "f" + Label())
                    .Relation("a" + labels[0], "d" + labels[3], RequirementRelationKind.Traces), labels);
            case "c4":
                return (MermaidDiagram.C4(C4DiagramKind.Container).Person(Name(0), "a" + Label(), "b" + Label())
                    .Boundary(Name(1), "c" + Label(), boundary => boundary.Container(Name(2), "d" + Label(), "e" + Label(), "f" + Label()), type: "g" + Label())
                    .Relation(Name(0), Name(2), "h" + Label(), "i" + Label()), labels);
            case "usecase":
                return (MermaidDiagram.UseCase().Actor(Name(0), "a" + Label(), stereotype: "b" + Label()).UseCase(Name(1), "c" + Label(), rectangle: true)
                    .Boundary(Name(2), "d" + Label(), boundary => boundary.UseCase(Name(3), "e" + Label())).Edge(Name(0), Name(1), "f" + Label()).Note(Name(1), "g" + Label())
                    .Table("data", ("h" + Label(), "i" + Label())), labels);
            case "agentflow":
                return (MermaidDiagram.Agentflow().Input(Name(0), "a" + Label()).Tool(Name(1), "b" + Label(), parameters: "a :: }").Connector(Name(2), "c" + Label(), endpoint: "%% \"x\"")
                    .Flow(Name(3), "d" + Label(), flow => flow.Decision(Name(4), "e" + Label())).Edge(Name(0), Name(1), "f" + Label()).Consults(Name(1), Name(2), "g" + Label()), labels);
            default: {
                XyChartBuilder chart = MermaidDiagram.XyChart().XAxis(Label(), "a", "b").YAxis(Label(), 0, 9);
                return (chart.Bar("Bars", random.Next(1, 9), random.Next(1, 9)), labels);
            }
        }
    }
}
