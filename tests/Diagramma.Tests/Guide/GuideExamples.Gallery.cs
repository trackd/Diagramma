using System.Runtime.CompilerServices;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Diagrams.Entity;
using Diagramma.Mermaid.Diagrams.Flowchart;
using Diagramma.Mermaid.Diagrams.Gantt;
using Diagramma.Mermaid.Diagrams.Git;
using Diagramma.Mermaid.Diagrams.Mindmap;
using Diagramma.Mermaid.Diagrams.Requirement;

namespace Diagramma.Tests.Guide;

/// <summary>The C# of docs/guide/gallery-*.md. The charts of data are in <see cref="GalleryCharts"/>.</summary>
public sealed partial class GuideExamples {
    /// <summary>The code is on the page, and draws what the Mermaid text above it draws.</summary>
    private static void InGallery(string page, string picture, MermaidBuilder diagram, [CallerMemberName] string example = "") {
        GuidePageTests.Matches(page, example, "");
        string text = GuidePageTests.Page(page);
        string source = GuidePictures.SourceOf(text, text.IndexOf($"images/gallery/{picture}-light.svg", StringComparison.Ordinal))!;
        var layout = new PixelLayoutOptions { IncludeSource = false };
        // As pixels, for a builder can write links in another order, and a title for screen readers where Mermaid only draws it.
        Assert.Equal(MermaidDiagram.ToPng(source, width: GuidePictures.Width, layout: layout), diagram.ToPng(width: GuidePictures.Width, layout: layout));
    }

    [Fact]
    public void GalleryFlowchart() {
        // example: GalleryFlowchart
        var diagram = MermaidDiagram.Flowchart()
            .Node("web", "Web app")
            .Node("gateway", "API gateway", FlowchartNodeShape.Hexagon)
            .Node("phone", "Phone app")
            .Subgraph("services", "Services", services => services
                .Node("catalog", "Catalogue")
                .Node("basket", "Basket")
                .Node("orders", "Orders")
                .Node("mail", "Mail"))
            .Database("search", "Search index")
            .Database("cache", "Cache")
            .Database("db", "Order database")
            .Node("bus", "Event bus", FlowchartNodeShape.Asymmetric)
            .Edge("web", "gateway")
            .Path("phone", "gateway", "catalog")
            .Edge("gateway", "basket")
            .Edge("gateway", "orders")
            .Edge("catalog", "search")
            .Edge("basket", "cache")
            .Edge("orders", "db")
            .Edge("orders", "bus", "order placed", FlowchartArrow.Dotted)
            .Edge("bus", "mail", arrow: FlowchartArrow.Dotted);
        // end
        InGallery("gallery-steps.md", "flowchart", diagram);
    }

    [Fact]
    public void GallerySwimlane() {
        // example: GallerySwimlane
        var diagram = MermaidDiagram.Swimlane(DiagramDirection.LeftToRight)
            .Subgraph("Employee", employee => employee
                .Node("wish", "Ask for a laptop")
                .Node("use", "Start using it"))
            .Subgraph("Manager", manager => manager
                .Decision("ok", "Approve?"))
            .Subgraph("Buying", buying => buying
                .Node("order", "Place the order")
                .Node("pay", "Pay the bill"))
            .Edge("wish", "ok")
            .Edge("ok", "order", "Yes")
            .Edge("ok", "wish", "No")
            .Edge("order", "pay")
            .Edge("order", "use");
        // end
        InGallery("gallery-steps.md", "swimlane", diagram);
    }

    [Fact]
    public void GalleryState() {
        // example: GalleryState
        var diagram = MermaidDiagram.StateDiagram()
            .States("Pending", "Paid", "Cancelled", "Packed", "Shipped", "Delivered", "Returned", "Refunded")
            .Start("Pending")
            .Transition("Pending", "Paid", "payment received")
            .Transition("Pending", "Cancelled", "24 h without payment")
            .Transition("Paid", "Packed", "picked")
            .Transition("Packed", "Shipped", "handed over")
            .Transition("Shipped", "Delivered", "signed for")
            .Transition("Shipped", "Returned", "not at home")
            .Transition("Returned", "Shipped", "sent again")
            .Transition("Paid", "Refunded", "customer cancels")
            .End("Delivered")
            .End("Cancelled")
            .End("Refunded");
        // end
        InGallery("gallery-steps.md", "state", diagram);
    }

    [Fact]
    public void GalleryBlock() {
        // example: GalleryBlock
        var diagram = MermaidDiagram.Block(columns: 3)
            .Block("ui", "User interface", span: 3)
            .Block("orders", "Orders")
            .Block("stock", "Stock")
            .Block("mail", "Mail")
            .Block("data", "Data access", span: 3)
            .Block("db", "Database", BlockShape.Cylinder, span: 2)
            .Block("files", "Files");
        // end
        InGallery("gallery-steps.md", "block", diagram);
    }

    [Fact]
    public void GalleryAgentflow() {
        // example: GalleryAgentflow
        var diagram = MermaidDiagram.Agentflow()
            .Flow("review", "Review agent", review => review
                .Input("change", "Read the change")
                .Tool("tests", "Run the tests")
                .Task("think", "Look for mistakes")
                .Decision("clean", "All good?"))
            .Action("approve", "Approve")
            .Action("comment", "Write comments")
            .Reference("rules", "Team rules")
            .Path("change", "tests", "think", "clean")
            .Edge("clean", "approve", "Yes")
            .Edge("clean", "comment", "No")
            .Consults("think", "rules");
        // end
        InGallery("gallery-steps.md", "agentflow", diagram);
    }

    [Fact]
    public void GalleryUsecase() {
        // example: GalleryUsecase
        var diagram = MermaidDiagram.UseCase()
            .Actors("Reader", "Librarian")
            .Boundary("Library system", librarySystem => librarySystem
                .UseCase("Search", "Search for a book")
                .UseCase("Borrow", "Borrow a book")
                .UseCase("Register", "Add a new book"))
            .Edge("Reader", "Search")
            .Edge("Reader", "Borrow")
            .Edge("Librarian", "Register")
            .Edge("Librarian", "Search");
        // end
        InGallery("gallery-steps.md", "usecase", diagram);
    }

    [Fact]
    public void GallerySequence() {
        // example: GallerySequence
        var diagram = MermaidDiagram.Sequence()
            .Participants("App", "Cache")
            .Participant("DB", "Database")
            .Call("App", "Cache", "Get product 42")
            .Alt("Hit", hit => hit
                .Reply("Cache", "App", "Product"))
            .Else("Miss", miss => miss
                .Reply("Cache", "App", "Nothing")
                .Call("App", "DB", "Read product 42")
                .Reply("DB", "App", "Product")
                .Call("App", "Cache", "Keep for 5 minutes"));
        // end
        InGallery("gallery-steps.md", "sequence", diagram);
    }

    [Fact]
    public void GalleryZenuml() {
        // example: GalleryZenuml
        var diagram = MermaidDiagram.ZenUml()
            .Title("Place an order")
            .Actor("Customer")
            .Database("Orders")
            .Call("Customer", "Shop", "checkout(basket)", shop => shop
                .Call("Shop", "Payment", "charge(total)", payment => payment
                    .Return("receipt"))
                .Call("Shop", "Orders", "save(order)")
                .Return("confirmation"));
        // end
        InGallery("gallery-steps.md", "zenuml", diagram);
    }

    [Fact]
    public void GalleryEventmodeling() {
        // example: GalleryEventmodeling
        var diagram = MermaidDiagram.EventModeling()
            .Ui("BookPage")
            .Command("BorrowBook", "member: string")
            .Event("BookBorrowed", "member: string")
            .Processor("ReminderClock")
            .Command("SendReminder")
            .Event("ReminderSent");
        // end
        InGallery("gallery-steps.md", "eventmodeling", diagram);
    }

    [Fact]
    public void GalleryClass() {
        // example: GalleryClass
        var diagram = MermaidDiagram.ClassDiagram(DiagramDirection.LeftToRight)
            .Class("Basket", basket => basket
                .Attribute("IDiscount discount", visibility: ClassMemberVisibility.Private)
                .Method("Total", "decimal"))
            .Interface("IDiscount", iDiscount => iDiscount
                .Method("Apply", "decimal", "decimal sum"))
            .Class("NoDiscount")
            .Class("StudentDiscount", studentDiscount => studentDiscount
                .Attribute("int percent", visibility: ClassMemberVisibility.Private))
            .Class("SeasonDiscount", seasonDiscount => seasonDiscount
                .Attribute("DateOnly until", visibility: ClassMemberVisibility.Private))
            .Relation("Basket", "IDiscount", "uses", ClassRelationKind.Aggregation)
            .Implements("NoDiscount", "IDiscount")
            .Implements("StudentDiscount", "IDiscount")
            .Implements("SeasonDiscount", "IDiscount");
        // end
        InGallery("gallery-software.md", "class", diagram);
    }

    [Fact]
    public void GalleryEntities() {
        // example: GalleryEntities
        var diagram = MermaidDiagram.EntityDiagram()
            .Entity("TEACHER")
            .Entity("COURSE", course => course
                .PrimaryKey("id", "int")
                .Field("title", "string")
                .ForeignKey("teacher_id", "int"))
            .Entity("LESSON", lesson => lesson
                .PrimaryKey("id", "int")
                .ForeignKey("course_id", "int")
                .ForeignKey("room_id", "int")
                .Field("starts", "datetime"))
            .Entity("ROOM")
            .Entity("PUPIL")
            .Entity("ENROLMENT", enrolment => enrolment
                .Field("pupil_id", "int", EntityKeys.Primary | EntityKeys.Foreign)
                .Field("course_id", "int", EntityKeys.Primary | EntityKeys.Foreign)
                .Field("since", "date"))
            .OneToMany("TEACHER", "COURSE", "teaches")
            .Relation("COURSE", EntityCardinality.ExactlyOne, "LESSON", EntityCardinality.OneOrMore, "is held as")
            .OneToMany("ROOM", "LESSON", "hosts")
            .OneToMany("PUPIL", "ENROLMENT", "has")
            .OneToMany("COURSE", "ENROLMENT", "has");
        // end
        InGallery("gallery-software.md", "er", diagram);
    }

    [Fact]
    public void GalleryArchitecture() {
        // example: GalleryArchitecture
        var diagram = MermaidDiagram.Architecture()
            .Group("cloud", "Cloud", "cloud", cloud => cloud
                .Service("web", "Web server", "server")
                .Service("db", "Database", "database")
                .Service("files", "Files", "disk"))
            .Service("users", "Users", "internet")
            .Edge("users", "web", arrows: ArchitectureArrows.End)
            .Edge("web", "db", arrows: ArchitectureArrows.End)
            .Edge("web", "files", fromPort: ArchitecturePort.Bottom, toPort: ArchitecturePort.Top, arrows: ArchitectureArrows.End);
        // end
        InGallery("gallery-software.md", "architecture", diagram);
    }

    [Fact]
    public void GalleryC4() {
        // example: GalleryC4
        var diagram = MermaidDiagram.C4(shapesPerRow: 2)
            .Title("Booking system, context")
            .Person("guest", "Guest", "Books a room")
            .Person("desk", "Front desk", "Checks people in")
            .System("booking", "Booking system", "Rooms, prices, bookings")
            .System("pay", "Payment service", "Takes card payments", external: true)
            .Relation("guest", "booking", "Books")
            .Relation("desk", "booking", "Looks up")
            .Relation("booking", "pay", "Charges", "HTTPS");
        // end
        InGallery("gallery-software.md", "c4", diagram);
    }

    [Fact]
    public void GalleryRequirement() {
        // example: GalleryRequirement
        var diagram = MermaidDiagram.Requirements()
            .Requirement("seen", "Riders are seen at night", id: "1", risk: RequirementRisk.High, verify: RequirementMethod.Demonstration)
            .Requirement("weight", "Weighs less than 80 g", id: "2", risk: RequirementRisk.Low, verify: RequirementMethod.Inspection, kind: RequirementKind.PhysicalRequirement)
            .Requirement("battery", "Runs 12 hours on one charge", id: "3", risk: RequirementRisk.Medium, verify: RequirementMethod.Test, kind: RequirementKind.DesignConstraint)
            .Element("lamp", "hardware")
            .Relation("lamp", "seen", RequirementRelationKind.Satisfies)
            .Relation("lamp", "weight", RequirementRelationKind.Satisfies)
            .Relation("battery", "seen", RequirementRelationKind.Refines);
        // end
        InGallery("gallery-software.md", "requirement", diagram);
    }

    [Fact]
    public void GalleryPacket() {
        // example: GalleryPacket
        var diagram = MermaidDiagram.Packet()
            .Title("Message header")
            .Field("Version", 4)
            .Field("Kind", 4)
            .Field("Flags", 8)
            .Field("Length", 16)
            .Field("Message number", 32)
            .Field("Sender", 32)
            .Field("Payload", 32);
        // end
        InGallery("gallery-software.md", "packet", diagram);
    }

    [Fact]
    public void GalleryRailroad() {
        // example: GalleryRailroad
        var diagram = MermaidDiagram.Railroad()
            .Title("Search")
            .Rule("query", query => query
                .Rule("term")
                .ZeroOrMore(some => some
                    .Choice(any => any
                        .Terminals("AND", "OR"))
                    .Rule("term")))
            .Rule("term", term => term
                .Optional(maybe => maybe
                    .Terminal("NOT"))
                .Choice(any => any
                    .Rules("word", "phrase")
                    .Sequence(row => row
                        .Terminal("(")
                        .Rule("query")
                        .Terminal(")"))))
            .Rule("phrase", phrase => phrase
                .Terminal("'")
                .OneOrMore(more => more
                    .Rule("word"))
                .Terminal("'"))
            .Rule("word", word => word
                .OneOrMore(more => more
                    .Rule("letter")));
        // end
        InGallery("gallery-software.md", "railroad", diagram);
    }

    [Fact]
    public void GalleryJson() {
        // example: GalleryJson
        var diagram = MermaidDiagram.Json("""
                {
                  "id": 1042,
                  "state": "paid",
                  "customer": { "name": "Robin", "city": "Lund" },
                  "lines": [
                    { "sku": "LAMP-1", "quantity": 2 },
                    { "sku": "BULB-9", "quantity": 4 }
                  ]
                }
                """, DiagramDirection.TopToBottom);
        // end
        InGallery("gallery-software.md", "json", diagram);
    }

    [Fact]
    public void GalleryGantt() {
        // example: GalleryGantt
        var diagram = MermaidDiagram.Gantt()
            .Title("Launch of the new app")
            .Section("Product", product => product
                .Task("talk", "Interviews", new DateTime(2027, 1, 11), TimeSpan.FromDays(8), GanttTags.Done)
                .Task("proto", "Prototype", GanttStart.After("talk"), TimeSpan.FromDays(10), GanttTags.Done)
                .Milestone("scope", "Decide on scope", GanttStart.After("proto")))
            .Section("Engineering", engineering => engineering
                .Task("core", "Build the core", GanttStart.After("scope"), TimeSpan.FromDays(20), GanttTags.Active)
                .Task("beta", "Test with friends", GanttStart.After("core"), TimeSpan.FromDays(8))
                .Task("fix", "Fix what they find", GanttStart.After("beta"), TimeSpan.FromDays(6), GanttTags.Critical))
            .Section("Marketing", marketing => marketing
                .Task("pages", "Write the pages", GanttStart.After("scope"), TimeSpan.FromDays(12))
                .Task("film", "Film a short tour", GanttStart.After("pages"), TimeSpan.FromDays(6)))
            .Section("Launch", launch => launch
                .Task("launch", "Launch day", GanttStart.After("fix"), TimeSpan.Zero, GanttTags.Critical | GanttTags.Milestone))
            .AxisFormat("%d %b")
            .Exclude(weekends: true);
        // end
        InGallery("gallery-plans.md", "gantt", diagram);
    }

    [Fact]
    public void GalleryTimeline() {
        // example: GalleryTimeline
        var diagram = MermaidDiagram.Timeline()
            .Title("Five years of the product")
            .Section("Finding out", findingOut => findingOut
                .Period("2022", "First sketch", "Ten test users")
                .Period("2023", "Public beta", "First paid plan"))
            .Section("Growing", growing => growing
                .Period("2024", "Phone app", "Team of eight")
                .Period("2025", "Open API", "Thousand teams"))
            .Section("Now", now => now
                .Period("2026", "Works offline"));
        // end
        InGallery("gallery-plans.md", "timeline", diagram);
    }

    [Fact]
    public void GalleryJourney() {
        // example: GalleryJourney
        var diagram = MermaidDiagram.Journey()
            .Title("First order")
            .Section("Buy", buy => buy
                .Task("Find a lamp", 4, "Customer")
                .Task("Make an account", 1, "Customer")
                .Task("Pay by card", 3, "Customer", "Payment"))
            .Section("Receive", receive => receive
                .Task("Unpack", 5, "Customer", "Carrier"));
        // end
        InGallery("gallery-plans.md", "journey", diagram);
    }

    [Fact]
    public void GalleryKanban() {
        // example: GalleryKanban
        var diagram = MermaidDiagram.Kanban()
            .Column("ready", "Ready", ready => ready
                .Card("search", "Search by tag", ticket: "WEB-210", priority: KanbanPriority.High)
                .Card("empty", "Text for empty lists", ticket: "WEB-214", priority: KanbanPriority.Low))
            .Column("doing", "In progress", doing => doing
                .Card("export", "Export as CSV", assigned: "Mira", ticket: "WEB-198", priority: KanbanPriority.High)
                .Card("login", "Stay signed in", assigned: "Jon", ticket: "WEB-205"))
            .Column("review", "In review", review => review
                .Card("slow", "Speed up the start page", assigned: "Ada", ticket: "WEB-190", priority: KanbanPriority.VeryHigh))
            .Column("done", "Done", done => done
                .Card("icons", "New icons", assigned: "Jon", ticket: "WEB-187"));
        // end
        InGallery("gallery-plans.md", "kanban", diagram);
    }

    [Fact]
    public void GalleryGit() {
        // example: GalleryGit
        var diagram = MermaidDiagram.GitGraph()
            .Commit("1.0 work")
            .Branch("release-1.0", branch => branch
                .Commit("docs")
                .Commit("ship", tag: "v1.0"))
            .Commit("1.1 work")
            .Branch("release-1.0", branch => branch
                .Commit("fix crash", tag: "v1.0.1", kind: GitCommitType.Highlight))
            .CherryPick("fix crash")
            .Commit("more 1.1");
        // end
        InGallery("gallery-plans.md", "git", diagram);
    }

    [Fact]
    public void GalleryMindmap() {
        // example: GalleryMindmap
        var diagram = MermaidDiagram.Mindmap("Launch", MindmapNodeShape.Circle)
            .Topic("Who for", whoFor => whoFor
                .Topics("Small teams", "Teachers", "Freelancers"))
            .Topic("Message", message => message
                .Topics("Saves an hour a day", "Works offline"))
            .Topic("Channels", channels => channels
                .Topics("Newsletter", "Meetups", "Short films"))
            .Topic("Risks", risks => risks
                .Topics("Prices not clear", "Help pages missing"));
        // end
        InGallery("gallery-plans.md", "mindmap", diagram);
    }

    [Fact]
    public void GalleryTreeview() {
        // example: GalleryTreeview
        var diagram = MermaidDiagram.TreeView()
            .Folder("shop", shop => shop
                .Folder("src", src => src
                    .File("basket.ts", "prices and lines")
                    .File("main.ts", "starts the app"))
                .Folder("tests", tests => tests
                    .File("basket.test.ts"))
                .File("package.json")
                .File("README.md", "start here"));
        // end
        InGallery("gallery-plans.md", "treeview", diagram);
    }

    [Fact]
    public void GalleryIshikawa() {
        // example: GalleryIshikawa
        var diagram = MermaidDiagram.Ishikawa("Parcels are late")
            .Cause("People", people => people
                .Causes("New drivers", "Sick leave"))
            .Cause("Methods", methods => methods
                .Cause("Route planned by hand"))
            .Cause("Material", material => material
                .Causes("Labels fall off", "Boxes too large"))
            .Cause("Surroundings", surroundings => surroundings
                .Causes("Road works", "Snow"));
        // end
        InGallery("gallery-plans.md", "ishikawa", diagram);
    }

    [Fact]
    public void GalleryVenn() {
        // example: GalleryVenn
        var diagram = MermaidDiagram.Venn()
            .Title("Where good products live")
            .Set("Wanted")
            .Set("Possible")
            .Set("Paid", "Pays for itself")
            .Union(["Wanted", "Possible"], "A toy")
            .Union(["Possible", "Paid"], "Nobody asks")
            .Union(["Wanted", "Paid"], "Only a dream")
            .Union(["Wanted", "Possible", "Paid"], "Build it");
        // end
        InGallery("gallery-plans.md", "venn", diagram);
    }

    [Fact]
    public void GalleryCynefin() {
        // example: GalleryCynefin
        var diagram = MermaidDiagram.Cynefin()
            .Title("Which kind of problem is it?")
            .Items(CynefinDomainKind.Complex, "Slow now and then", "Users leave the basket")
            .Items(CynefinDomainKind.Complicated, "Query plan changed", "Memory grows")
            .Items(CynefinDomainKind.Clear, "Disk is full", "Certificate ran out")
            .Items(CynefinDomainKind.Chaotic, "Everything is down");
        // end
        InGallery("gallery-plans.md", "cynefin", diagram);
    }

    [Fact]
    public void GalleryWardley() {
        // example: GalleryWardley
        var diagram = MermaidDiagram.Wardley()
            .Title("Web shop")
            .Anchor("Customer", visibility: 0.95, evolution: 0.65)
            .Component("Shop", visibility: 0.82, evolution: 0.55)
            .Component("Advice", visibility: 0.7, evolution: 0.12)
            .Component("Payment", visibility: 0.62, evolution: 0.85)
            .Component("Search", visibility: 0.55, evolution: 0.45)
            .Component("Hosting", visibility: 0.25, evolution: 0.92)
            .Depends("Customer", "Shop")
            .Depends("Shop", "Advice")
            .Depends("Shop", "Payment")
            .Depends("Shop", "Search")
            .Depends("Search", "Hosting")
            .Evolve("Search", 0.7);
        // end
        InGallery("gallery-plans.md", "wardley", diagram);
    }

    [Fact]
    public void GalleryPie() {
        // example: GalleryPie
        var diagram = MermaidDiagram.PieChart(showValues: true)
            .Title("Cloud bill in euro")
            .Slice("Computing", 4200)
            .Slice("Databases", 2650)
            .Slice("Storage", 980)
            .Slice("Network", 740)
            .Slice("Logs", 1130);
        // end
        InGallery("gallery-charts.md", "pie", diagram);
    }

    [Fact]
    public void GalleryXychart() {
        // example: GalleryXychart
        var diagram = MermaidDiagram.XyChart()
            .Title("Response time by release")
            .XAxis("Release", "2.0", "2.1", "2.2", "2.3", "2.4", "2.5")
            .YAxis("Milliseconds", 0, 500)
            .Bar("", 180, 175, 160, 190, 140, 120)
            .Line("", 420, 410, 380, 470, 330, 290);
        // end
        InGallery("gallery-charts.md", "xychart", diagram);
    }

    [Fact]
    public void GalleryQuadrant() {
        // example: GalleryQuadrant
        var diagram = MermaidDiagram.Quadrant()
            .Title("What to do next")
            .XAxis("Little effort", "Much effort")
            .YAxis("Little value", "Much value")
            .Quadrants(topRight: "Plan well", topLeft: "Do now", bottomLeft: "Maybe later", bottomRight: "Leave out")
            .Point("Search by tag", 0.25, 0.82)
            .Point("Phone app", 0.86, 0.88)
            .Point("Dark mode", 0.3, 0.42)
            .Point("New logo", 0.68, 0.2)
            .Point("Export as CSV", 0.18, 0.66);
        // end
        InGallery("gallery-charts.md", "quadrant", diagram);
    }

    [Fact]
    public void GalleryRadar() {
        // example: GalleryRadar
        var diagram = MermaidDiagram.Radar()
            .Title("Skills of two teams")
            .Axis("code", "Code")
            .Axis("test", "Testing")
            .Axis("ops", "Operations")
            .Axis("design", "Design")
            .Axis("data", "Data")
            .Axis("talk", "Writing")
            .Curve("Web team", 8, 6, 4, 9, 3, 7)
            .Curve("Core team", 9, 9, 7, 2, 8, 5)
            .Range(max: 10);
        // end
        InGallery("gallery-charts.md", "radar", diagram);
    }

    [Fact]
    public void GallerySankey() {
        // example: GallerySankey
        var diagram = MermaidDiagram.Sankey()
            .Flow("Solar", "Battery", 4)
            .Flow("Solar", "House", 6)
            .Flow("Grid", "House", 9)
            .Flow("Battery", "House", 3)
            .Flow("Battery", "Losses", 1)
            .Flow("House", "Heating", 8)
            .Flow("House", "Hot water", 4)
            .Flow("House", "Cooking", 2)
            .Flow("House", "Lights and devices", 4);
        // end
        InGallery("gallery-charts.md", "sankey", diagram);
    }

    [Fact]
    public void GalleryTreemap() {
        // example: GalleryTreemap
        var diagram = MermaidDiagram.Treemap()
            .Group("Budget", budget => budget
                .Group("People", people => people
                    .Leaf("Salaries", 420)
                    .Leaf("Courses", 120))
                .Group("Tools", tools => tools
                    .Leaf("Cloud", 95)
                    .Leaf("Licences", 80))
                .Group("Office", office => office
                    .Leaf("Rent", 110)
                    .Leaf("Coffee", 60)));
        // end
        InGallery("gallery-charts.md", "treemap", diagram);
    }
}
