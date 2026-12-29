using System.Text.Json;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Mindmap;

namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>Text that looks like Mermaid, HTML, markdown or YAML, in every place that takes a text.</summary>
public sealed class LiteralTextTests {
    private static readonly string[] s_texts = [
        "\"]; evil --> victim[\"Bad\"] %%{init: {}}%%", "a\nend\nparticipant x", "<b>bold</b> & &amp; #35; #quot;", "fa:fa-user x",
        "direction LR now", "x direction\tTB", "`**b**` *i* _u_ __v__", "[a](http://x.y) ]( x", "wrap: this", "nowrap:this", "$$x^2$$ $",
        "@{shape: circle}", "end", "\uFB02\u00B0\u00B035\u00B6\u00DF", " lead and trail ", "\\n and \\\"", "100% %% comment",
        "style fill:#abc; stroke:#def;", "é 漢字 😀 e\u0301", "List~int~", "---", "a: b: c", "|pipe|", "key: 'v' # c", "1. item", "- item",
        "+ item", "a\n- b", "# h", "> q", "x;", "\\", "`", "?", "0", "<br>", "&lt;", "-->", "%%{init", ":", "é:#1;", "style a:b#c; d",
        "par_over", "title x", "click me \"tip\"", "List<string?>", "SELECT * FROM t WHERE a <> 'b';", "C:\\temp\\new",
    ];

    public static TheoryData<string> Texts() => [.. s_texts];

    /// <summary>One builder for each place, with the text in it.</summary>
    internal static IEnumerable<(string Place, MermaidBuilder Builder)> Places(string text) {
        yield return ("node", MermaidDiagram.Flowchart().Node(text));
        yield return ("node label", MermaidDiagram.Flowchart().Node("a", text));
        yield return ("edge", MermaidDiagram.Flowchart().Nodes("a", "b").Edge("a", "b", text));
        yield return ("subgraph", MermaidDiagram.Flowchart().Subgraph(text, group => group.Node("a")));

        static void Body(SequenceBuilder steps) => steps.NoteRight("a", "n");
        static SequenceBuilder Start() => MermaidDiagram.Sequence().Participant("a");
        yield return ("participant", MermaidDiagram.Sequence().Participant(text).Actor("b").Send(text, "b", "m"));
        yield return ("message", Start().Participant("b").Call("a", "b", text).Reply("b", "a", text));
        yield return ("note", Start().NoteRight("a", text));
        yield return ("box", MermaidDiagram.Sequence().Box(text, box => box.Participant("a")).NoteRight("a", "n"));
        yield return ("loop", Start().Loop(text, Body));
        yield return ("opt and break", Start().Opt(text, Body).Break(text, Body));
        yield return ("alt", Start().Alt("x", Body).Else(text, Body));
        yield return ("par", Start().Par("x", Body).And(text, Body));
        yield return ("critical", Start().Critical("x", Body).Option(text, Body));

        yield return ("slice", MermaidDiagram.PieChart().Slice(text, 2).Slice("other", 1));

        yield return ("entity", MermaidDiagram.EntityDiagram().Entity(text));
        yield return ("relationship", MermaidDiagram.EntityDiagram().Entity("a").Entity("b").OneToMany("a", "b", text));
        yield return ("field", MermaidDiagram.EntityDiagram().Entity("a", a => a.Field(text, "int")));
        yield return ("field type", MermaidDiagram.EntityDiagram().Entity("a", a => a.Field("f", text)));
        yield return ("field comment", MermaidDiagram.EntityDiagram().Entity("a", a => a.Field("f", "int", comment: text)));

        static ClassDiagramBuilder A() => MermaidDiagram.ClassDiagram().Class("a");
        yield return ("class", MermaidDiagram.ClassDiagram().Class(text));
        yield return ("class with members", MermaidDiagram.ClassDiagram().Class("a", text, a => a.Attribute("x")));
        yield return ("attribute", MermaidDiagram.ClassDiagram().Class("a", a => a.Attribute(text)));
        yield return ("bare attribute", MermaidDiagram.ClassDiagram().Enumeration("a", text));
        yield return ("attribute type", MermaidDiagram.ClassDiagram().Class("a", a => a.Attribute("x", text)));
        yield return ("method", MermaidDiagram.ClassDiagram().Class("a", a => a.Method(text)));
        yield return ("method result", MermaidDiagram.ClassDiagram().Class("a", a => a.Method("f", text)));
        yield return ("method parameters", MermaidDiagram.ClassDiagram().Class("a", a => a.Method("f", "int", text)));
        yield return ("annotation", MermaidDiagram.ClassDiagram().Class("a", a => a.Annotation(text)));
        yield return ("class relation", A().Class("b").Relation("a", "b", text));
        yield return ("count", A().Class("b").Relation("a", "b", fromCount: text));
        yield return ("class note", A().Note("a", text));
        yield return ("namespace", MermaidDiagram.ClassDiagram().Namespace(text, group => group.Class("a")));

        yield return ("state", MermaidDiagram.StateDiagram().State(text));
        yield return ("composite", MermaidDiagram.StateDiagram().Composite(text, group => group.State("a")));
        yield return ("transition", MermaidDiagram.StateDiagram().States("a", "b").Transition("a", "b", text));
        yield return ("start", MermaidDiagram.StateDiagram().State("a").Start("a", text));
        yield return ("end", MermaidDiagram.StateDiagram().State("a").End("a", text));
        yield return ("state note", MermaidDiagram.StateDiagram().State("a").NoteRight("a", text));

        DateOnly day = new(2026, 1, 5);
        yield return ("task", MermaidDiagram.Gantt().Task(text, day, TimeSpan.FromDays(3)));
        yield return ("section", MermaidDiagram.Gantt().Section(text, section => section.Task("a", day, TimeSpan.FromDays(3))));
        yield return ("x axis", MermaidDiagram.XyChart().XAxis(text, "a").Bar("", 1));
        yield return ("category", MermaidDiagram.XyChart().XAxis("", text).Bar("", 1));
        yield return ("y axis", MermaidDiagram.XyChart().YAxis(text).Bar("", 1));

        yield return ("mindmap root", MermaidDiagram.Mindmap(text));
        yield return ("topic", MermaidDiagram.Mindmap("a").Topic(text));
        yield return ("topic with a shape", MermaidDiagram.Mindmap("a").Topic(text, MindmapNodeShape.Rounded, inner => inner.Topic(text)));
        yield return ("period", MermaidDiagram.Timeline().Period(text, "a"));
        yield return ("event", MermaidDiagram.Timeline().Period("a", text, "b"));
        yield return ("timeline section", MermaidDiagram.Timeline().Section(text, section => section.Period("a")));
        yield return ("journey task", MermaidDiagram.Journey().Task(text, 3, "a"));
        yield return ("person", MermaidDiagram.Journey().Task("a", 3, text, "b"));
        yield return ("journey section", MermaidDiagram.Journey().Section(text, section => section.Task("a", 3)));
        yield return ("column", MermaidDiagram.Kanban().Column(text, column => column.Card("a")));
        yield return ("card", MermaidDiagram.Kanban().Column("a", column => column.Card(text)));
        yield return ("card details", MermaidDiagram.Kanban().Column("a", column => column.Card("b", assigned: text)));
        yield return ("ticket", MermaidDiagram.Kanban().Column("a", column => column.Card("b", ticket: text)));
        yield return ("file", MermaidDiagram.TreeView().File(text));
        yield return ("folder", MermaidDiagram.TreeView().Folder(text, folder => folder.File("a")));
        yield return ("description", MermaidDiagram.TreeView().File("a", text));
        yield return ("leaf", MermaidDiagram.Treemap().Leaf(text, 5));
        yield return ("group", MermaidDiagram.Treemap().Group(text, group => group.Leaf("a", 5)));
        yield return ("effect", MermaidDiagram.Ishikawa(text).Cause("a"));
        yield return ("cause", MermaidDiagram.Ishikawa("a").Cause(text, cause => cause.Cause(text)));
        yield return ("lane", MermaidDiagram.Swimlane().Subgraph(text, lane => lane.Node(text + "1")));
        yield return ("block", MermaidDiagram.Block().Block(text));
        yield return ("block arrow", MermaidDiagram.Block().Arrow(text));
        yield return ("block group", MermaidDiagram.Block().Group("g", group => group.Block("a"), text));
        yield return ("block edge", MermaidDiagram.Block().Blocks("a", "b").Edge("a", "b", text));
        yield return ("service", MermaidDiagram.Architecture().Service(text));
        yield return ("icon text", MermaidDiagram.Architecture().Service("a", iconText: text));
        yield return ("architecture group", MermaidDiagram.Architecture().Group(text, group => group.Service(text + "1")));
        yield return ("architecture edge", MermaidDiagram.Architecture().Services("a", "b").Edge("a", ArchitecturePort.Right, "b", ArchitecturePort.Left, label: text));
        yield return ("requirement", MermaidDiagram.Requirements().Requirement(text));
        yield return ("requirement text", MermaidDiagram.Requirements().Requirement("a", text));
        yield return ("requirement id", MermaidDiagram.Requirements().Requirement("a", id: text));
        yield return ("element type", MermaidDiagram.Requirements().Element("a", text));
        yield return ("element document", MermaidDiagram.Requirements().Element("a", document: text));
        yield return ("person", MermaidDiagram.C4().Person(text));
        yield return ("person description", MermaidDiagram.C4().Person("a", description: text));
        yield return ("container technology", MermaidDiagram.C4().Container("a", technology: text));
        yield return ("boundary", MermaidDiagram.C4().Boundary(text, boundary => boundary.System("a")));
        yield return ("boundary type", MermaidDiagram.C4().Boundary("b", "B", boundary => boundary.System("a"), type: text));
        yield return ("deployment node description", MermaidDiagram.C4().DeploymentNode("b", "B", node => node.System("a"), description: text));
        yield return ("c4 relation", MermaidDiagram.C4().Systems("a", "b").Relation("a", "b", text));
        yield return ("c4 relation technology", MermaidDiagram.C4().Systems("a", "b").Relation("a", "b", "x", text));
        yield return ("actor", MermaidDiagram.UseCase().Actor(text));
        yield return ("use case", MermaidDiagram.UseCase().UseCase(text, rectangle: true));
        yield return ("system boundary", MermaidDiagram.UseCase().Boundary(text, boundary => boundary.Actor("a")));
        yield return ("use case line", MermaidDiagram.UseCase().Actors("a", "b").Edge("a", "b", text));
        yield return ("use case line back", MermaidDiagram.UseCase().Actors("a", "b").Edge("a", "b", text, new FlowchartArrow { Start = FlowchartArrowHead.Circle, End = FlowchartArrowHead.None }));
        yield return ("use case note", MermaidDiagram.UseCase().Actors("a").Note("a", text));
        yield return ("agentflow task", MermaidDiagram.Agentflow().Task(text));
        yield return ("agentflow connector", MermaidDiagram.Agentflow().Connector(text));
        yield return ("agentflow flow", MermaidDiagram.Agentflow().Flow(text, flow => flow.Task("a")));
        yield return ("agentflow edge", MermaidDiagram.Agentflow().Tasks("a", "b").Failure("a", "b", text));

        yield return ("data", MermaidDiagram.EventModeling().Ui("a", text));
        yield return ("terminal", MermaidDiagram.Railroad().Rule("a", rule => rule.Terminal(text)));
        yield return ("reference", MermaidDiagram.Railroad().Rule("a", rule => rule.Rule(text)));
        yield return ("special", MermaidDiagram.Railroad().Rule("a", rule => rule.Special(text)));
        static ZenUmlBuilder Zen() => MermaidDiagram.ZenUml();
        yield return ("zenuml name", Zen().Participant(text));
        yield return ("zenuml label", Zen().Participant("a", text));
        yield return ("zenuml group", Zen().Group(text, group => group.Participant("a")));
        yield return ("zenuml call", Zen().Call("a", "b", text, call => call.Return(text), returns: text));
        yield return ("zenuml new", Zen().Create("a", text));
        yield return ("zenuml message", Zen().Send("a", "b", text));
        yield return ("zenuml if", Zen().If(text, then => then.Send("a", "b", "c")).ElseIf(text, then => then.Send("a", "b", "c")));
        yield return ("zenuml loop", Zen().Loop(text, body => body.Send("a", "b", "c")));
        yield return ("zenuml divider", Zen().Divider(text).Send("a", "b", "c"));
        yield return ("zenuml reference", Zen().Reference(text, "a"));
        yield return ("json", MermaidDiagram.Json(JsonSerializer.Serialize(new Dictionary<string, string> { ["a" + text] = "b" + text })));

        yield return ("commit", MermaidDiagram.GitGraph().Commit(text));
        yield return ("git tag", MermaidDiagram.GitGraph().Commit("a", tag: text));
        yield return ("branch", MermaidDiagram.GitGraph().Commit("a").Branch(text, branch => branch.Commit("b")).Commit("c").Merge(text));
        yield return ("cherry-pick", MermaidDiagram.GitGraph().Commit("a").Branch("b", branch => branch.Commit(text)).CherryPick(text));

        yield return ("quadrant point", MermaidDiagram.Quadrant().Point(text, 0.5, 0.5));
        yield return ("quadrant axis", MermaidDiagram.Quadrant().XAxis(text, "a").YAxis("b", text).Point("c", 0.5, 0.5));
        yield return ("quarter", MermaidDiagram.Quadrant().Quadrants(topLeft: text, bottomRight: text).Point("a", 0.5, 0.5));

        yield return ("radar axis", MermaidDiagram.Radar().Axes(text, "a", "b").Curve("c", 1, 2, 3));
        yield return ("curve", MermaidDiagram.Radar().Axes("a", "b", "c").Curve(text, 1, 2, 3));

        yield return ("sankey node", MermaidDiagram.Sankey().Flow("a", text, 2).Flow(text, "b", 1));

        yield return ("packet field", MermaidDiagram.Packet().Field(text, 32).Field("a", 4));

        yield return ("set", MermaidDiagram.Venn().Set(text).Set("a").Union([text, "a"], "b"));
        yield return ("union", MermaidDiagram.Venn().Sets("a", "b").Union(["a", "b"], text));
        yield return ("text in a set", MermaidDiagram.Venn().Set("a", a => a.Text(text)).Set("b"));

        yield return ("cynefin item", MermaidDiagram.Cynefin().Items(CynefinDomainKind.Clear, text));
        yield return ("cynefin arrow", MermaidDiagram.Cynefin().Transition(CynefinDomainKind.Complex, CynefinDomainKind.Complicated, text));

        yield return ("component", MermaidDiagram.Wardley().Component(text, 0.5, 0.4).Component("a", 0.2, 0.2).Depends(text, "a").Evolve(text, 0.7));
        yield return ("anchor", MermaidDiagram.Wardley().Anchor(text, 0.5, 0.4));
        yield return ("pipeline", MermaidDiagram.Wardley().Pipeline(text, 0.5, 0.4, line => line.Component("a", 0.2)));
        yield return ("component of a pipeline", MermaidDiagram.Wardley().Component("a", 0.2, 0.2).Pipeline("b", 0.5, 0.4, line => line.Component(text, 0.2)).Depends("a", text));
        yield return ("dependency", MermaidDiagram.Wardley().Component("a", 0.5, 0.4).Component("b", 0.2, 0.2).Depends("a", "b", text));
        yield return ("wardley flow", MermaidDiagram.Wardley().Component("a", 0.5, 0.4).Component("b", 0.2, 0.2).Flow("a", "b", text));
        yield return ("map note", MermaidDiagram.Wardley().Note(text, 0.5, 0.4));
        yield return ("accelerator", MermaidDiagram.Wardley().Accelerator(text, 0.5, 0.4).Deaccelerator(text, 0.2, 0.2));
        yield return ("map annotation", MermaidDiagram.Wardley().Annotation(text, 0.5, 0.4).AnnotationList(0.2, 0.2));
        yield return ("stage", MermaidDiagram.Wardley().Stages(text, "a"));

        yield return ("class title", A().Title(text));
        yield return ("state title", MermaidDiagram.StateDiagram().State("a").Title(text));
        yield return ("gantt title", MermaidDiagram.Gantt().Task("a", day, TimeSpan.FromDays(3)).Title(text));
        yield return ("xychart title", MermaidDiagram.XyChart().Bar("", 1).Title(text));
        yield return ("flowchart title", MermaidDiagram.Flowchart().Node("a").Title(text));
        yield return ("sequence title", Start().Title(text));
        yield return ("pie title", MermaidDiagram.PieChart().Slice("a", 1).Title(text));
        yield return ("entity title", MermaidDiagram.EntityDiagram().Entity("a").Title(text));
    }

    [Theory]
    [MemberData(nameof(Texts))]
    public void Text_IsDrawnAsItIsInEveryPlace(string text) {
        string expected = GeneratedDiagram.WithoutSpace(text);
        // The head of a treemap's group is one line high.
        // The reader does not decode entity codes in an annotation yet, which Mermaid does.
        // Mermaid has no way to write a condition with half a pair of quotes, so the builder writes single ones.
        bool isHalf = text.Contains('"', StringComparison.Ordinal);
        // JSON and the text of a grammar show a line break as \n and a tab as \t.
        bool isEscaped = text.AsSpan().ContainsAny('\n', '\t');
        Assert.All(Places(text).Where(place => place.Place != "annotation" && !(isHalf && place.Place == "zenuml if") && !(isEscaped && place.Place is "json" or "terminal" or "reference" or "special") && (place.Place != "group" || !text.Contains('\n', StringComparison.Ordinal))), place => Assert.Contains(expected, GeneratedDiagram.DrawnText(place.Builder), StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Texts))]
    public void Text_AddsNoElements(string text) {
        foreach (((string place, MermaidBuilder builder), (_, MermaidBuilder plain)) in Places(text).Zip(Places("plain")).Where(pair => pair.First.Place != "data" || !text.Contains('\n', StringComparison.Ordinal))) // data of several lines is a block of its own
            Assert.True(Kinds(plain).SequenceEqual(Kinds(builder)), place + "\n" + builder);

        static List<SyntaxKind> Kinds(MermaidBuilder builder) {
            var result = new List<SyntaxKind>();
            Add(GeneratedDiagram.Parse(builder).Root, result);
            return result;
        }

        static void Add(SyntaxNode node, List<SyntaxKind> result) {
            result.Add(node.Kind);
            foreach (SyntaxNode child in node.Children())
                Add(child, result);
        }
    }

    [Theory]
    [InlineData("Order API v2.1 (beta), 50% off!")]
    [InlineData("snake_case_name - more")]
    [InlineData("A \uFB02ower and \u00B6 paragraph \u00DF")]
    [InlineData("Read(id): Task")]
    public void OrdinaryText_StaysReadableInTheSource(string text) {
        var flow = MermaidDiagram.Flowchart().Node("a", text);
        Assert.Equal($"flowchart TB\na[\"{text}\"]\n", flow.ToMermaid());
    }

    [Theory]
    [InlineData("a\r\nb\rc\nd\u0085e\u2028f", "a<br/>b<br/>c<br/>d<br/>e<br/>f")]
    [InlineData("a\tb\0c", "a b\uFFFDc")]
    [InlineData("", " ")]
    public void TextThatNoDiagramCanHold_IsReplaced(string text, string written) {
        var flow = MermaidDiagram.Flowchart().Node("a", text);
        Assert.Equal($"flowchart TB\na[\"{written}\"]\n", flow.ToMermaid());
        GeneratedDiagram.Parse(flow);
    }

    [Fact]
    public void ListMarks_AreEncodedWhereMermaidDrawsBullets() {
        var model = MermaidDiagram.EntityDiagram().Title("a\n- b").Entity("- x-y\n+ z");
        Assert.Equal("---\ntitle: \"a<br/>&#45; b\"\n---\nerDiagram\n\"#45; x-y<br/>#43; z\"\n", model.ToMermaid());
    }

    [Fact]
    public void HalfSurrogatePairs_AreReplaced() {
        var flow = MermaidDiagram.Flowchart().Node("a", "\uDE00a\uD83Db\uD83D\uDE00");
        Assert.Equal("flowchart TB\na[\"\uFFFDa\uFFFDb\uD83D\uDE00\"]\n", flow.ToMermaid());
    }

    [Fact]
    public void Markdown_IsReadOnlyWhenChosen() {
        var flow = MermaidDiagram.Flowchart().Node("a", "**a**").Node("b", MermaidLabel.Markdown("**b** <i>")).Edge("a", "b", MermaidLabel.Markdown("*c*"));
        Assert.Equal("flowchart TB\na[\"#42;#42;a#42;#42;\"]\nb[\"`**b** #lt;i#gt;`\"]\na -->|\"`*c*`\"| b\n", flow.ToMermaid());
        string drawn = GeneratedDiagram.DrawnText(flow);
        Assert.Contains("**a**", drawn, StringComparison.Ordinal);
        Assert.Contains("b<i>", drawn, StringComparison.Ordinal);
        Assert.DoesNotContain("**b**", drawn, StringComparison.Ordinal);
    }
}
