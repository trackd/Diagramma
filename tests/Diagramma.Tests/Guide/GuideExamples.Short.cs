using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Diagrams.Requirement;

namespace Diagramma.Tests.Guide;

/// <summary>The shortest useful diagram of each type, on a page of their own.</summary>
public sealed partial class GuideExamples {
    [Fact]
    public void PictureWithItsSource() {
        // example: PictureWithItsSource
        string source = "flowchart LR\nA[Read me] --> B";
        byte[] png = MermaidDiagram.ToPng(source, layout: new() { IncludeSource = true });

        if (MermaidDiagram.TryReadSource(png, out string? found))
            Console.WriteLine(found);
        // end
        OnPage("output-formats.md");
    }

    [Fact]
    public void ShortFlowchart() {
        // example: ShortFlowchart
        var steps = MermaidDiagram.Flowchart()
            .Path("Cart", "Pay", "Ship")
            .Edge("Pay", "Cart", "declined");
        Console.WriteLine(steps.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortSwimlane() {
        // example: ShortSwimlane
        var lanes = MermaidDiagram.Swimlane()
            .Subgraph("Shop", shop => shop.Path("Order", "Pay"))
            .Subgraph("Warehouse", warehouse => warehouse.Path("Pack", "Ship"))
            .Edge("Pay", "Pack");
        Console.WriteLine(lanes.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortStates() {
        // example: ShortStates
        var order = MermaidDiagram.StateDiagram()
            .Start("Open")
            .Path("Open", "Paid", "Sent")
            .End("Sent");
        Console.WriteLine(order.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortBlock() {
        // example: ShortBlock
        var rack = MermaidDiagram.Block(columns: 2)
            .Block("Router", span: 2)
            .Blocks("Web 1", "Web 2")
            .Edge("Router", "Web 1");
        Console.WriteLine(rack.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortAgentflow() {
        // example: ShortAgentflow
        var agent = MermaidDiagram.Agentflow()
            .Input("Question")
            .Tool("Search")
            .Path("Question", "Search", "Answer");
        Console.WriteLine(agent.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortUseCase() {
        // example: ShortUseCase
        var uses = MermaidDiagram.UseCase()
            .Actor("Customer")
            .UseCases("Browse", "Order")
            .Edge("Customer", "Browse")
            .Edge("Customer", "Order");
        Console.WriteLine(uses.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortSequence() {
        // example: ShortSequence
        var login = MermaidDiagram.Sequence()
            .Participants("Browser", "Server")
            .Call("Browser", "Server", "log in")
            .Reply("Server", "Browser", "welcome");
        Console.WriteLine(login.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortZenUml() {
        // example: ShortZenUml
        var checkout = MermaidDiagram.ZenUml()
            .Participants("Customer", "Shop", "Bank")
            .Call("Customer", "Shop", "checkout()", shop => shop
                .Call("Shop", "Bank", "charge()"));
        Console.WriteLine(checkout.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortEventModel() {
        // example: ShortEventModel
        var borrow = MermaidDiagram.EventModeling()
            .Ui("BookPage")
            .Command("BorrowBook")
            .Event("BookBorrowed");
        Console.WriteLine(borrow.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortClass() {
        // example: ShortClass
        var types = MermaidDiagram.ClassDiagram()
            .Class("Order", order => order.Attribute("Id", "int"))
            .Class("Line")
            .Relation("Order", "Line", "has");
        Console.WriteLine(types.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortEntity() {
        // example: ShortEntity
        var tables = MermaidDiagram.EntityDiagram()
            .Entity("Customer", customer => customer.PrimaryKey("id", "int"))
            .Entity("Order")
            .OneToMany("Customer", "Order", "places");
        Console.WriteLine(tables.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortArchitecture() {
        // example: ShortArchitecture
        var cloud = MermaidDiagram.Architecture()
            .Service("web", "Web", "server")
            .Service("db", "Orders", "database")
            .Edge("web", ArchitecturePort.Right, "db", ArchitecturePort.Left);
        Console.WriteLine(cloud.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortC4() {
        // example: ShortC4
        var systems = MermaidDiagram.C4()
            .Person("Customer")
            .System("Shop", description: "Sells things")
            .Relation("Customer", "Shop", "orders");
        Console.WriteLine(systems.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortRequirement() {
        // example: ShortRequirement
        var needs = MermaidDiagram.Requirements()
            .Requirement("Keep orders", "No order is lost")
            .Element("Orders", "database")
            .Relation("Orders", "Keep orders", RequirementRelationKind.Satisfies);
        Console.WriteLine(needs.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortPacket() {
        // example: ShortPacket
        var header = MermaidDiagram.Packet()
            .Field("Version", 4)
            .Field("Kind", 4)
            .Field("Length", 24);
        Console.WriteLine(header.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortRailroad() {
        // example: ShortRailroad
        var number = MermaidDiagram.Railroad()
            .Rule("number", number => number
                .Optional(sign => sign.Terminal("-"))
                .OneOrMore(digits => digits.Rule("digit")));
        Console.WriteLine(number.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortJson() {
        // example: ShortJson
        var settings = MermaidDiagram.Json("""{ "service": "checkout", "retries": 3 }""");
        Console.WriteLine(settings.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortGantt() {
        // example: ShortGantt
        var plan = MermaidDiagram.Gantt()
            .Task("Write", new DateOnly(2026, 1, 5), TimeSpan.FromDays(5))
            .Task("Test", GanttStart.After("Write"), TimeSpan.FromDays(3));
        Console.WriteLine(plan.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortTimeline() {
        // example: ShortTimeline
        var history = MermaidDiagram.Timeline()
            .Period("2004", "Facebook", "Google")
            .Period("2005", "YouTube");
        Console.WriteLine(history.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortJourney() {
        // example: ShortJourney
        var day = MermaidDiagram.Journey()
            .Task("Make tea", 5, "Me")
            .Task("Go upstairs", 3, "Me", "Cat");
        Console.WriteLine(day.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortKanban() {
        // example: ShortKanban
        var board = MermaidDiagram.Kanban()
            .Column("To do", todo => todo.Cards("Write", "Test"))
            .Columns("Doing", "Done");
        Console.WriteLine(board.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortGitGraph() {
        // example: ShortGitGraph
        var graph = MermaidDiagram.GitGraph()
            .Commit("start")
            .Branch("search", search => search.Commit("index"))
            .Merge("search");
        Console.WriteLine(graph.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortMindmap() {
        // example: ShortMindmap
        var map = MermaidDiagram.Mindmap("Product")
            .Topic("Shop", shop => shop.Topics("Search", "Cart"))
            .Topic("Stock");
        Console.WriteLine(map.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortTreeView() {
        // example: ShortTreeView
        var files = MermaidDiagram.TreeView()
            .Folder("src", src => src.Files("index.ts", "app.ts"))
            .File("README.md");
        Console.WriteLine(files.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortTreemap() {
        // example: ShortTreemap
        var costs = MermaidDiagram.Treemap()
            .Group("People", people => people.Leaf("Salaries", 700).Leaf("Training", 40))
            .Leaf("Rent", 120);
        Console.WriteLine(costs.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortIshikawa() {
        // example: ShortIshikawa
        var causes = MermaidDiagram.Ishikawa("Blurry photo")
            .Cause("User", user => user.Causes("Shaky hands", "In a hurry"))
            .Cause("Too dark");
        Console.WriteLine(causes.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortPie() {
        // example: ShortPie
        var shares = MermaidDiagram.PieChart()
            .Slice("Paid", 42)
            .Slice("Open", 8);
        Console.WriteLine(shares.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortXyChart() {
        // example: ShortXyChart
        var orders = MermaidDiagram.XyChart()
            .XAxis("Month", "Jan", "Feb", "Mar")
            .Bar("Orders", 31, 42, 55);
        Console.WriteLine(orders.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortQuadrant() {
        // example: ShortQuadrant
        var ideas = MermaidDiagram.Quadrant()
            .XAxis("Little effort", "Much effort")
            .YAxis("Little value", "Much value")
            .Point("Search", x: 0.25, y: 0.82);
        Console.WriteLine(ideas.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortRadar() {
        // example: ShortRadar
        var teams = MermaidDiagram.Radar()
            .Axes("Code", "Tests", "Design")
            .Curve("Web team", 8, 6, 9);
        Console.WriteLine(teams.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortSankey() {
        // example: ShortSankey
        var energy = MermaidDiagram.Sankey()
            .Flow("Sun", "House", 6)
            .Flow("Grid", "House", 9);
        Console.WriteLine(energy.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortVenn() {
        // example: ShortVenn
        var skills = MermaidDiagram.Venn()
            .Sets("Design", "Code")
            .Union(["Design", "Code"], "Prototypes");
        Console.WriteLine(skills.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortCynefin() {
        // example: ShortCynefin
        var problems = MermaidDiagram.Cynefin()
            .Items(CynefinDomainKind.Clear, "Disk is full")
            .Items(CynefinDomainKind.Complex, "Slow now and then");
        Console.WriteLine(problems.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }

    [Fact]
    public void ShortWardley() {
        // example: ShortWardley
        var tea = MermaidDiagram.Wardley()
            .Anchor("Guest", visibility: 0.95, evolution: 0.63)
            .Component("Tea", visibility: 0.79, evolution: 0.61)
            .Depends("Guest", "Tea");
        Console.WriteLine(tea.ToMermaid());
        // end
        OnPage("builder-examples.md");
    }
}
