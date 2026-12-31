namespace Diagramma.Tests.Mermaid.Generation;

/// <summary>The builders of boxes and lines other than the flowchart: what they write, and what they refuse.</summary>
public sealed class BoxBuilderTests {
    [Fact]
    public void Swimlane_IsAFlowchartWithAnotherKeyword() {
        FlowchartBuilder lanes = MermaidDiagram.Swimlane(DiagramDirection.LeftToRight, new MermaidSettings { Curve = MermaidCurve.Step })
            .Subgraph("Client", client => client.Node("Ask")).Subgraph("Shop", shop => shop.Decision("ok", "In stock?")).Edge("Ask", "ok");
        const string Written = """
            swimlane LR
            subgraph Client ["Client"]
              Ask
            end
            subgraph Shop ["Shop"]
              ok{"In stock?"}
            end
            Ask --> ok

            """;
        Assert.Equal("---\nconfig:\n  swimlane:\n    curve: step\n---\n" + Written.ReplaceLineEndings("\n"), lanes.ToMermaid());
        lanes.Clear();
        Assert.EndsWith("swimlane LR\na\n", lanes.Node("a").ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void Block_FillsItsGridInOrder() {
        BlockBuilder blocks = MermaidDiagram.Block(columns: 3)
            .Block("a", "Input").Space().Arrow("go", "Next", BlockArrowDirection.Right)
            .Group("g", inner => inner.Blocks("b", "end"), span: 2, columns: 2)
            .Block("the store", shape: BlockShape.Cylinder, span: 3).Space(2)
            .Edge("a", "b", "then").Edge("b", "end", arrow: FlowchartArrow.Dotted with { Start = FlowchartArrowHead.Cross }).Edge("a", "g", arrow: FlowchartArrow.Open);
        blocks.InGroup("g").Arrow("up", "", BlockArrowDirection.UpLeftRight);
        blocks.Group("one row", "One *row*", row => row.Block("c")).Style(new MermaidStyle { Fill = 0xff0000 }, "a", "g");
        Assert.Equal("""
            block
            columns 3
            a["Input"]
            space
            go<["Next"]>(right)
            block:g:2
              columns 2
              b
              end_["end"]
              up<[" "]>(x, up)
            end
            the_store[("the store")]:3
            space:2
            block:one_row["One #42;row#42;"]
              c
            end
            a -- "then" --> b
            b -. " " x-.-> end_
            a --- g
            style a fill:#ff0000
            style g fill:#ff0000

            """.ReplaceLineEndings("\n"), blocks.ToMermaid());
        GeneratedDiagram.Parse(blocks);
        blocks.Clear();
        Assert.Equal("block\ncolumns 3\na\n", blocks.Block("a").ToMermaid());
    }

    [Fact]
    public void Block_TakesACollection() {
        (string Name, string Rack, int Units)[] servers = [("web", "one", 2), ("db", "one", 1), ("mail", "two", 1)];
        BlockBuilder blocks = MermaidDiagram.Block().Groups(servers.GroupBy(server => server.Rack), rack => rack.Key,
            (group, rack) => group.Blocks(rack, server => server.Name, span: server => server.Units), columns: 2, label: rack => "Rack " + rack.Key)
            .Edges(servers, server => server.Name, _ => "db");
        Assert.Equal("block\nblock:one[\"Rack one\"]\n  columns 2\n  web:2\n  db\nend\nblock:two[\"Rack two\"]\n  columns 2\n  mail\nend\nweb --> db\ndb --> db\nmail --> db\n", blocks.ToMermaid());
    }

    [Fact]
    public void Block_RefusesWhatMermaidCannotDraw() {
        BlockBuilder blocks = MermaidDiagram.Block().Blocks("a", "b");
        Assert.Throws<ArgumentException>(() => blocks.Block("a"));
        Assert.Throws<ArgumentException>(() => blocks.Edge("a", "b", arrow: FlowchartArrow.Invisible));
        Assert.Throws<ArgumentException>(() => blocks.Edge("a", "b", arrow: new FlowchartArrow { Length = 2 }));
        Assert.Throws<ArgumentException>(() => blocks.Edge("a", "b", arrow: new FlowchartArrow { Style = new() { Stroke = 1 } }));
        Assert.Throws<ArgumentOutOfRangeException>(() => blocks.Space(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => blocks.Block("c", span: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => blocks.Block("c", shape: (BlockShape)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => blocks.Arrow("c", direction: (BlockArrowDirection)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Block(columns: -1));
        blocks.InGroup("g", "Title", span: 3, columns: 2);
        Assert.Throws<ArgumentException>(() => blocks.InGroup("g", columns: 3));
        Assert.Throws<ArgumentException>(() => blocks.InGroup("g", label: "Other"));
        blocks.InGroup("empty");
        Assert.Contains("is empty", Assert.Throws<InvalidOperationException>(blocks.ToMermaid).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Architecture_NamesTheGroupOfEachThing() {
        ArchitectureBuilder cloud = MermaidDiagram.Architecture()
            .Edge("web", "db", "asks \"it\"", arrows: ArchitectureArrows.End)
            .Group("API", "The API", "cloud", api => api
                .Service("db", "Data", "database")
                .Group("in", inner => inner.Junction("title x"))
                .Services("web", "Backend"))
            .Service("T", "", iconText: "txt")
            .Edge("Backend", "T", fromPort: ArchitecturePort.Bottom, toPort: ArchitecturePort.Top, arrows: ArchitectureArrows.Both, fromGroup: true)
            .Edge("title x", "web", fromPort: ArchitecturePort.Left, toPort: ArchitecturePort.Bottom, arrows: ArchitectureArrows.Start)
            .AlignRow("web", "db").AlignColumn("Backend", "T");
        cloud.InGroup("API").InGroup("in").Service("more", icon: "logos:aws");
        Assert.Equal("""
            architecture
            group API(cloud)["The API"]
              service db(database)["Data"] in API
              group in_["in"] in API
                junction n_title_x in in_
                service more(logos:aws)["more"] in in_
              service web["web"] in API
              service n_Backend["Backend"] in API
            service n_T "txt"
            web:R -["asks #quot;it#quot;"]-> L:db
            n_Backend{group}:B <--> T:n_T
            n_title_x:L <-- B:web
            align row web db
            align column n_Backend n_T

            """.ReplaceLineEndings("\n"), cloud.ToMermaid());
        GeneratedDiagram.Parse(cloud);
        Assert.Equal(cloud.ToMermaid(), cloud.ToMermaid());
    }

    [Fact]
    public void Architecture_TakesACollection() {
        (string Name, string Zone, string Calls)[] apps = [("web", "front", "api"), ("api", "back", "db"), ("db", "back", "db")];
        ArchitectureBuilder cloud = MermaidDiagram.Architecture()
            .Groups(apps.GroupBy(app => app.Zone), zone => zone.Key, (group, zone) => group.Services(zone, app => app.Name, icon: _ => "server"))
            .Edges(apps[..2], app => app.Name, app => app.Calls, arrows: ArchitectureArrows.End);
        Assert.Equal("architecture\ngroup front[\"front\"]\n  service web(server)[\"web\"] in front\ngroup back[\"back\"]\n  service api(server)[\"api\"] in back\n  service db(server)[\"db\"] in back\nweb:R --> L:api\napi:R --> L:db\n", cloud.ToMermaid());
    }

    [Fact]
    public void Architecture_RefusesWhatMermaidCannotDraw() {
        ArchitectureBuilder cloud = MermaidDiagram.Architecture().Services("a", "b").Group("g", group => group.Services("c", "d"));
        Assert.Throws<ArgumentException>(() => cloud.Service("x", icon: "a b"));
        Assert.Throws<ArgumentException>(() => cloud.Service("x", icon: ""));
        Assert.Throws<ArgumentException>(() => cloud.Service("x", icon: "cloud", iconText: "x"));
        Assert.Throws<ArgumentException>(() => cloud.InGroup("g", icon: "cloud"));
        Assert.Throws<ArgumentException>(() => cloud.AlignRow("a"));
        Assert.Throws<ArgumentException>(() => cloud.AlignRow("a", "b", "a"));
        Assert.Throws<ArgumentOutOfRangeException>(() => cloud.Edge("a", "b", fromPort: (ArchitecturePort)9, toPort: ArchitecturePort.Left));
        Assert.Throws<ArgumentOutOfRangeException>(() => cloud.Edge("a", "b", fromPort: ArchitecturePort.Left, toPort: ArchitecturePort.Left, arrows: (ArchitectureArrows)4));
        Assert.Contains("'g' is a group", Fault(diagram => diagram.Edge("a", "g", fromPort: ArchitecturePort.Left, toPort: ArchitecturePort.Left)), StringComparison.Ordinal);
        Assert.Contains("'g' is a group", Fault(diagram => diagram.AlignRow("a", "g")), StringComparison.Ordinal);
        Assert.Contains("same group", Fault(diagram => diagram.Edge("c", "d", fromPort: ArchitecturePort.Left, toPort: ArchitecturePort.Left, toGroup: true)), StringComparison.Ordinal);
        Assert.Contains("'a' stands in no group", Fault(diagram => diagram.Edge("a", "d", fromPort: ArchitecturePort.Left, toPort: ArchitecturePort.Left, fromGroup: true)), StringComparison.Ordinal);
        Assert.Contains("did you mean 'a'", Fault(diagram => diagram.Edge("A", "d", fromPort: ArchitecturePort.Left, toPort: ArchitecturePort.Left)), StringComparison.Ordinal);

        static string Fault(Action<ArchitectureBuilder> add) {
            ArchitectureBuilder diagram = MermaidDiagram.Architecture().Services("a", "b").Group("g", group => group.Services("c", "d"));
            _ = diagram.ToMermaid();
            add(diagram);
            _ = Assert.Throws<InvalidOperationException>(diagram.ToMermaid);
            return Assert.Throws<InvalidOperationException>(diagram.ToMermaid).Message;
        }
    }

    [Fact]
    public void Requirements_AreWrittenWithTheirFields() {
        RequirementBuilder diagram = MermaidDiagram.Requirements(DiagramDirection.LeftToRight)
            .Relation("the store", "Keep \"data\"", RequirementRelationKind.Satisfies)
            .Requirement("Keep \"data\"", "Nothing is lost", id: "1.1", risk: RequirementRisk.High, verify: RequirementMethod.Test)
            .Requirement("direction", MermaidLabel.Markdown("**fast**"), kind: RequirementKind.PerformanceRequirement)
            .Element("the store", "software", document: "docs/store")
            .Elements("a", "b")
            .Style(new MermaidStyle { Fill = 0xff0000, Dashed = true }, "the store", "a");
        Assert.Equal("""
            requirementDiagram
            direction LR
            requirement "Keep #quot;data#quot;" {
              id: "1.1"
              text: "Nothing is lost"
              risk: high
              verifymethod: test
            }
            performanceRequirement "direction" {
              text: "`**fast**`"
            }
            element "the store" {
              type: "software"
              docref: "docs/store"
            }
            element "a" {
            }
            element "b" {
            }
            "the store" - satisfies -> "Keep #quot;data#quot;"
            style "the store" fill:#ff0000,stroke-dasharray:5
            style "a" fill:#ff0000,stroke-dasharray:5

            """.ReplaceLineEndings("\n"), diagram.ToMermaid());
        GeneratedDiagram.Parse(diagram);
        diagram.Clear();
        Assert.Equal("requirementDiagram\ndirection LR\nelement \"a\" {\n}\n", diagram.Element("a").ToMermaid());
    }

    [Fact]
    public void Requirements_TakeCollections() {
        (string Name, string Text, bool Risky, string Part)[] needs = [("safe", "Is safe", true, "door"), ("quiet", "Is quiet", false, "motor")];
        RequirementBuilder diagram = MermaidDiagram.Requirements()
            .Requirements(needs, need => need.Name, need => need.Text, risk: need => need.Risky ? RequirementRisk.High : null)
            .Elements(needs, need => need.Part, type: _ => "part")
            .Relations(needs, need => need.Part, need => need.Name, RequirementRelationKind.Satisfies);
        string source = diagram.ToMermaid();
        Assert.Contains("requirement \"safe\" {\n  text: \"Is safe\"\n  risk: high\n}\nrequirement \"quiet\" {\n  text: \"Is quiet\"\n}\n", source, StringComparison.Ordinal);
        Assert.EndsWith("\"door\" - satisfies -> \"safe\"\n\"motor\" - satisfies -> \"quiet\"\n", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Requirements_RefuseWhatMermaidCannotDraw() {
        RequirementBuilder diagram = MermaidDiagram.Requirements().Requirement("a").Element("b");
        Assert.Throws<ArgumentException>(() => diagram.Element("a"));
        Assert.Throws<ArgumentException>(() => diagram.Requirement("c", kind: RequirementKind.Element));
        Assert.Throws<ArgumentOutOfRangeException>(() => diagram.Requirement("c", kind: (RequirementKind)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => diagram.Requirement("c", risk: (RequirementRisk)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => diagram.Requirement("c", verify: (RequirementMethod)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => diagram.Relation("a", "b", (RequirementRelationKind)99));
        diagram.Relation("a", "bb", RequirementRelationKind.Traces);
        Assert.Contains("is used but never added", Assert.Throws<InvalidOperationException>(diagram.ToMermaid).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void C4_IsWrittenAsItIsBuilt() {
        C4Builder diagram = MermaidDiagram.C4(C4DiagramKind.Container, DiagramDirection.LeftToRight, shapesPerRow: 3)
            .Person("user", "User", "Buys \"things\"")
            .Boundary("shop", "Shop", shop => shop
                .Container("web", "Web shop", technology: "C#", description: "Takes orders")
                .ContainerDatabase("orders", description: "Keeps them")
                .ContainerQueue("jobs", technology: "SQS"), type: "SYSTEM", direction: DiagramDirection.TopToBottom)
            .DeploymentNode("host", "Host", host => host.System("Big mail"), description: "A machine")
            .System("mail", external: true)
            .Relation("user", "web", "Orders", "HTTPS")
            .Relation("web", "orders", kind: C4RelationKind.TwoWay)
            .Style(new MermaidStyle { Fill = 0xffeecc, Text = 0 }, "web", "shop")
            .RelationStyle("user", "web", new MermaidStyle { Stroke = 0x00ff00 }, moveX: 5, moveY: -20);
        Assert.Equal("""
            C4Container
            direction LR
            Person(user, "User", "Buys #quot;things#quot;")
            Boundary(shop, "Shop", "SYSTEM") {
            direction TB
              Container(web, "Web shop", "C#35;", "Takes orders")
              ContainerDb(orders, "orders", "", "Keeps them")
              ContainerQueue(jobs, "jobs", "SQS")
            }
            """.ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim()), diagram.ToMermaid().Split('\n').Take(9).Select(line => line.Trim()));
        string source = diagram.ToMermaid();
        Assert.Contains("(host, \"Host\", \"node\", \"A machine\") {\n", source, StringComparison.Ordinal);
        Assert.Contains("System_Ext(mail, \"mail\")\nRel(user, web, \"Orders\", \"HTTPS\")\nBiRel(web, orders, \" \")\n", source, StringComparison.Ordinal);
        Assert.EndsWith("""
            UpdateLayoutConfig("3", "0")
            UpdateElementStyle(web, $bgColor="#ffeecc", $fontColor="#000000")
            UpdateElementStyle(shop, $bgColor="#ffeecc", $fontColor="#000000")
            UpdateRelStyle(user, web, $lineColor="#00ff00", $offsetX="5", $offsetY="-20")

            """.ReplaceLineEndings("\n"), source, StringComparison.Ordinal);
        GeneratedDiagram.Parse(diagram);
        diagram.Clear();
        Assert.Equal("C4Container\ndirection LR\nPerson(a, \"a\")\nUpdateLayoutConfig(\"3\", \"0\")\n", diagram.Person("a").ToMermaid());
    }

    [Fact]
    public void C4_TakesCollections() {
        (string Name, string Label, string Technology, string Team)[] apps = [("web", "Web", "C#", "Shop"), ("api", "API", "Go", "Shop"), ("mail", "Mail", "PHP", "Office")];
        C4Builder diagram = MermaidDiagram.C4()
            .Boundaries(apps.GroupBy(app => app.Team), team => team.Key, (boundary, team) => boundary.Containers(team, app => app.Name, app => app.Label, app => app.Technology))
            .People("Ann", "Bob").Systems(apps, app => app.Name + " system").Components("x", "y")
            .Relations(apps, _ => "Ann", app => app.Name, app => app.Label, _ => "HTTPS");
        diagram.InBoundary("Shop").Component("late");
        string source = diagram.ToMermaid();
        Assert.Contains("Container(api, \"API\", \"Go\")", source, StringComparison.Ordinal);
        Assert.Contains("Rel(Ann, mail, \"Mail\", \"HTTPS\")\n", source, StringComparison.Ordinal);
        Assert.Equal(2, source.Split("Boundary(").Length - 1);
        GeneratedDiagram.Parse(diagram);
    }

    [Fact]
    public void C4_RefusesWhatMermaidCannotDraw() {
        C4Builder diagram = MermaidDiagram.C4().Person("a").Boundary("b", "B", b => b.System("c"), type: "firm");
        Assert.Throws<ArgumentException>(() => diagram.System("a"));
        Assert.Throws<ArgumentException>(() => diagram.InBoundary("a"));
        Assert.Throws<ArgumentException>(() => diagram.InBoundary("b", type: "other"));
        Assert.Throws<ArgumentException>(() => diagram.InDeploymentNode("b"));
        Assert.Throws<ArgumentException>(() => diagram.Style(new MermaidStyle { Dashed = true }, "a"));
        Assert.Throws<ArgumentException>(() => diagram.RelationStyle("a", "c", new MermaidStyle { Fill = 1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => diagram.Relation("a", "c", kind: (C4RelationKind)7));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.C4((C4DiagramKind)9));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.C4(shapesPerRow: -1));
        diagram.Relation("a", "cc");
        Assert.Contains("is used but never added", Assert.Throws<InvalidOperationException>(diagram.ToMermaid).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UseCases_AreWrittenAsTheyAreBuilt() {
        UseCaseBuilder diagram = MermaidDiagram.UseCase()
            .Actor("Big customer", figure: UseCaseFigure.Hollow, stereotype: "human", business: true)
            .Actor("robot", "Robot", icon: "fa:robot")
            .Actors("Guest", "end")
            .Boundary("Shop", shop => shop.UseCases("Browse", "Pay").UseCase("Audit", rectangle: true))
            .Boundary("back", "Back office", back => back.UseCase("Send", business: true), package: true)
            .Table("order", ("id", "#7"), ("line", "a"), ("line", "b"))
            .Edge("Big customer", "Browse")
            .Edge("Guest", "Browse", "looks", new FlowchartArrow { Start = FlowchartArrowHead.Circle, End = FlowchartArrowHead.None })
            .Edge("robot", "order", arrow: FlowchartArrow.Open with { Length = 2, Style = new MermaidStyle { Stroke = 0xff0000 } })
            .Include("Browse", "Pay").Extend("Audit", "Pay").Inherits("Guest", "Big customer")
            .Note("Pay", "By card")
            .Style(new MermaidStyle { Fill = 0xff }, "Shop", "Pay");
        Assert.Equal("""
            usecase
            actor Big_customer("Big customer")@{ type: hollow, business: true } <<human>>
            actor robot("Robot")@{ icon: "fa:robot" }
            actor Guest
            actor end_("end")
            systemBoundary Shop["Shop"]
              Browse("Browse")
              Pay("Pay")
              Audit["Audit"]
            end
            systemBoundary back["Back office"]@{ type: package }
              Send("Send")@{ business: true }
            end
            json order@{
              "id": "\u00237",
              "line": ["a", "b"]
            }
            Big_customer --> Browse
            Guest o-- "looks" -- Browse
            robot _e1@--- order
            Browse ..> : include Pay
            Audit ..> : extend Pay
            Guest --|> Big_customer
            note for Pay "By card"
            style _e1 stroke:#ff0000
            style Shop fill:#0000ff
            style Pay fill:#0000ff

            """.ReplaceLineEndings("\n"), diagram.ToMermaid());
        GeneratedDiagram.Parse(diagram);
        diagram.Clear();
        Assert.Equal("usecase\nactor a\n", diagram.Actor("a").ToMermaid());
        Assert.Equal("usecase\ndirection TB\nactor a\n", MermaidDiagram.UseCase(DiagramDirection.TopToBottom).Actor("a").ToMermaid());
    }

    [Fact]
    public void UseCases_TakeCollections() {
        (string Who, string Does, string Area)[] rights = [("Ann", "Order", "Shop"), ("Bob", "Pack", "Store"), ("Ann", "Pay", "Shop")];
        UseCaseBuilder diagram = MermaidDiagram.UseCase()
            .Actors(rights.DistinctBy(right => right.Who), right => right.Who, right => right.Who.ToUpperInvariant())
            .Boundaries(rights.GroupBy(right => right.Area), area => area.Key, (boundary, area) => boundary.UseCases(area, right => right.Does))
            .Edges(rights, right => right.Who, right => right.Does, right => right.Area)
            .Table("rights", rights, right => right.Does, right => right.Who);
        string source = diagram.ToMermaid();
        Assert.Contains("actor Ann(\"ANN\")\n", source, StringComparison.Ordinal);
        Assert.Contains("systemBoundary Shop[\"Shop\"]\n  Order(\"Order\")\n  Pay(\"Pay\")\nend\n", source, StringComparison.Ordinal);
        Assert.Contains("Bob -- \"Store\" --> Pack\n", source, StringComparison.Ordinal);
        GeneratedDiagram.Parse(diagram);
    }

    [Fact]
    public void UseCases_RefuseWhatMermaidCannotDraw() {
        UseCaseBuilder diagram = MermaidDiagram.UseCase().Actors("a", "a2").UseCases("u").Boundary("b", b => b.UseCase("in"));
        Assert.Throws<ArgumentException>(() => diagram.UseCase("a"));
        Assert.Throws<ArgumentException>(() => diagram.InBoundary("a"));
        Assert.Throws<ArgumentException>(() => diagram.InBoundary("b", package: true));
        Assert.Throws<ArgumentException>(() => diagram.InBoundary("b").InBoundary("c"));
        Assert.Throws<ArgumentException>(() => diagram.Actor("x", figure: UseCaseFigure.Hollow, icon: "fa:user"));
        Assert.Throws<ArgumentException>(() => diagram.Actor("x", figure: UseCaseFigure.Filled, business: true));
        Assert.Throws<ArgumentException>(() => diagram.Actor("x", stereotype: " "));
        Assert.Throws<ArgumentException>(() => diagram.UseCase("x", rectangle: true, business: true));
        Assert.Throws<ArgumentException>(() => diagram.Edge("a", "u", arrow: FlowchartArrow.Dotted));
        Assert.Throws<ArgumentException>(() => diagram.Edge("a", "u", arrow: FlowchartArrow.TwoWay));
        Assert.Throws<ArgumentException>(() => diagram.Edge("a", "u", arrow: new FlowchartArrow { End = FlowchartArrowHead.Cross, Length = 2 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => diagram.Actor("x", figure: (UseCaseFigure)9));
        Assert.Throws<InvalidOperationException>(() => diagram.InBoundary("b").Table("t"));
        Assert.Contains("used but never added", Refusal(uses => uses.Edge("a", "c")), StringComparison.Ordinal);
        Assert.Contains("is a boundary", Refusal(uses => uses.Edge("a", "b")), StringComparison.Ordinal);
        Assert.Contains("only a use case", Refusal(uses => uses.Include("a", "u")), StringComparison.Ordinal);
        Assert.Contains("inherits from an actor", Refusal(uses => uses.Inherits("a", "u")), StringComparison.Ordinal);
        Assert.Contains("a table has no notes", Refusal(uses => uses.Table("t", ("k", "v")).Note("t", "x")), StringComparison.Ordinal);
        Assert.Contains("no circle or cross", Refusal(uses => uses.Table("t", ("k", "v")).Edge("a", "t", arrow: new FlowchartArrow { End = FlowchartArrowHead.Cross })), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => MermaidDiagram.UseCase().Table("Order data", ("k", "v")));
        Assert.Throws<ArgumentException>(() => MermaidDiagram.UseCase().Table("t", ("k", "v"), ("l", "v"), ("k", "v")));

        static string Refusal(Action<UseCaseBuilder> add) {
            UseCaseBuilder uses = MermaidDiagram.UseCase().Actor("a").UseCase("u").Boundary("b", b => b.UseCase("in"));
            add(uses);
            return Assert.Throws<InvalidOperationException>(uses.ToMermaid).Message;
        }
    }

    [Fact]
    public void Agentflows_AreWrittenAsTheyAreBuilt() {
        AgentflowBuilder diagram = MermaidDiagram.Agentflow()
            .Connector("git", "Git host", protocol: "http", endpoint: "https://git.example/{x}")
            .Flow("review", "Review agent", review => review
                .Input("diff", "The diff", value: "a").Task("read", "Read it").Tool("lint", "Run linter", parameters: "path :: String", returns: "Report", connector: "git.lint")
                .Decision("ok", "Clean?").Reference("guide", "Style guide"))
            .Flow("after", after => after.Action("Send mail").Tasks("end"), DiagramDirection.LeftToRight)
            .Edge("diff", "read").Edge("ok", "Send mail", "yes", length: 2, style: new MermaidStyle { Stroke = 0xff0000 })
            .Failure("lint", "read").Consults("read", "guide", "looks up")
            .Metadata("review", ("model", "claude"), ("a key", "\"x\"")).Collapse("after")
            .Style(new MermaidStyle { Fill = 0xff }, "review", "ok").Link("diff", "https://example.org", "Look");
        Assert.Equal("""
            agentflow TB
            connector git["Git host"]@{ protocol: "http", endpoint: "https://git.example/\u007bx\u007d" }
            flow review["Review agent"]
              diff["The diff"]@{ shape: input, value: "a" }
              read["Read it"]@{ shape: task }
              lint["Run linter"]@{ shape: tool, params: "path :: String", returns: "Report", connectorRef: "git.lint" }
              ok["Clean?"]@{ shape: decision }
              guide["Style guide"]@{ shape: refdoc }
            end
            flow after["after"]
              direction LR
              Send_mail["Send mail"]@{ shape: action }
              end_["end"]@{ shape: task }
            end
            diff --> read
            ok --->|"yes"| Send_mail
            lint --x read
            read -.-|"looks up"| guide
            linkStyle 1 stroke:#ff0000
            review@{ model: "claude", "a key": "\u0022x\u0022" }
            after@{ view: collapsed }
            style review fill:#0000ff
            style ok fill:#0000ff
            click diff href "https://example.org" "Look"

            """.ReplaceLineEndings("\n"), diagram.ToMermaid());
        GeneratedDiagram.Parse(diagram);
        diagram.Clear();
        Assert.Equal("agentflow TB\na@{ shape: task }\n", diagram.Task("a").ToMermaid());
        Assert.StartsWith("agentflow LR\n", MermaidDiagram.Agentflow(DiagramDirection.LeftToRight).Task("a").ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void Agentflows_TakeCollectionsAndWordsOfTheirOwn() {
        (string Agent, string Step, string? Next)[] steps = [("Writer", "Draft", "Check"), ("Editor", "Check", null)];
        AgentflowBuilder diagram = MermaidDiagram.Agentflow()
            .Flows(steps, step => step.Agent, (flow, step) => flow.Tasks([step], one => one.Step, one => one.Step + "!"))
            .Edges(steps.Where(step => step.Next is not null), step => step.Step, step => step.Next!, _ => "then")
            .Inputs("flow", "flowers", "global").Tools("globalist", "connector").Actions("connector2", "connectors").References("agentflow").Decisions("agentflows", "direction");
        string source = diagram.ToMermaid();
        Assert.Contains("flow Writer[\"Writer\"]\n  Draft[\"Draft!\"]@{ shape: task }\nend\n", source, StringComparison.Ordinal);
        Assert.Contains("Draft -->|\"then\"| Check\n", source, StringComparison.Ordinal);
        Assert.Contains("flow_[\"flow\"]@{ shape: input }\n", source, StringComparison.Ordinal);
        GeneratedDiagram.Parse(diagram);
    }

    [Fact]
    public void Agentflows_ConnectAPathAndAddItsTasks() {
        AgentflowBuilder diagram = MermaidDiagram.Agentflow().Input("Question");
        diagram.InFlow("Agent").Tool("Search").Path("Question", "Search", "Think").Path("Think", "Search");
        Assert.Equal("""
            agentflow TB
            Question@{ shape: input }
            flow Agent["Agent"]
              Search@{ shape: tool }
              Think@{ shape: task }
            end
            Question --> Search
            Search --> Think
            Think --> Search

            """, diagram.ToMermaid(), ignoreLineEndingDifferences: true);
    }

    [Fact]
    public void Agentflows_RefuseWhatMermaidCannotDraw() {
        AgentflowBuilder diagram = MermaidDiagram.Agentflow().Task("a").Flow("f", flow => flow.Task("b"));
        Assert.Throws<ArgumentException>(() => diagram.Tool("a"));
        Assert.Throws<ArgumentException>(() => diagram.InFlow("a"));
        Assert.Throws<ArgumentException>(() => diagram.InFlow("f", "Other"));
        Assert.Throws<ArgumentException>(() => diagram.InFlow("f").InFlow("f"));
        Assert.Throws<ArgumentOutOfRangeException>(() => diagram.Edge("a", "b", length: 0));
        Assert.Throws<ArgumentException>(() => diagram.Edge("a", "b", style: new MermaidStyle { Fill = 1 }));
        Assert.Throws<ArgumentException>(() => diagram.Metadata("a", ("shape", "tool")));
        Assert.Throws<ArgumentException>(() => diagram.Metadata("a", (" ", "x")));
        Assert.Throws<ArgumentException>(() => diagram.Metadata("a", ("x", "1"), ("x", "2")));
        Assert.Contains("is no flow", Assert.Throws<InvalidOperationException>(() => MermaidDiagram.Agentflow().Task("a").Collapse("a").ToMermaid()).Message, StringComparison.Ordinal);
        Assert.Contains("used but never added", Assert.Throws<InvalidOperationException>(() => MermaidDiagram.Agentflow().Task("a").Consults("a", "c").ToMermaid()).Message, StringComparison.Ordinal);
    }
}
