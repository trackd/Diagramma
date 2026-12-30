using System.Buffers;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Diagramma.Charts;
using Diagramma.Editor;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Diagrams.Mindmap;
using Diagramma.Mermaid.Diagrams.Radar;
using Diagramma.Mermaid.Diagrams.Requirement;

namespace Diagramma.Tests.Guide;

/// <summary>
/// The C# examples of the pages in docs/guide. Each stands between two marks, runs here, and is on its page word for word; what it
/// writes is the output that the page shows (<see cref="GuidePageTests"/>). To change an example, change it here and on the page.
/// </summary>
[Collection(PicturesWithSource.Name)]
public sealed partial class GuideExamples : IDisposable {
    // What the examples write to is this test's own, not the process's console or disk.
#pragma warning disable IDE1006 // Named as what an example calls.
    private readonly StringWriter Console = new() { NewLine = "\n" };
#pragma warning restore IDE1006
    private readonly Files File = new();

    private sealed class Files {
        internal Dictionary<string, string> Texts { get; } = [];
        internal Dictionary<string, byte[]> Bytes { get; } = [];
        internal void WriteAllText(string path, string text) => Texts[path] = text;
        internal void WriteAllBytes(string path, byte[] bytes) => Bytes[path] = bytes;
    }

    public void Dispose() => Console.Dispose();

    private void OnPage(string page, [CallerMemberName] string example = "") {
        GuidePageTests.Matches(page, example, Console.ToString());
        Assert.All(File.Texts, static file => Assert.StartsWith("<svg", file.Value));
        Assert.All(File.Bytes, static file => Assert.Equal("PNG"u8.ToArray(), file.Value[1..4]));
    }

    [Fact]
    public void WalkTheTree() {
        // example: WalkTheTree
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart LR\nA -->|yes| B\nB --> C");
        foreach (FlowchartEdge link in document.Descendants<FlowchartEdge>())
            Console.WriteLine($"Line {link.Node.Line}: {link.From.Id} to {link.To.Id}");
        // end
        OnPage("csharp-api.md");
    }

    // example: Logos
    sealed class Logos(GeometryImage logo) : IDiagramImageResolver {
        public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
            image = logo;
            return reference is "logo";
        }
    }
    // end

    [Fact]
    public void DrawText() {
        // example: DrawText
        string source = """
            flowchart LR
            A[Start] --> B{Ready?}
            B -->|yes| C[Go]
            """;

        Console.WriteLine(MermaidDiagram.ToText(source));
        // end
        OnPage("getting-started.md");
        GuidePageTests.Shows("index.md", Console.ToString());

        // The picture beside it is of the same source.
        PixelScene picture = MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = DiagramTheme.Default, IncludeSource = false });
        Assert.Equal(GuidePageTests.Read(Path.Combine(GuidePageTests.Folder, "images", "first.svg")).TrimEnd(), new ImageRenderer().RenderSvg(picture).TrimEnd());
    }

    [Fact]
    public void WriteSvg() {
        // example: WriteSvg
        string source = "flowchart LR\nA[Start] --> B{Ready?}";

        string svg = MermaidDiagram.ToSvg(source);
        File.WriteAllText("diagram.svg", svg);
        // end
        OnPage("getting-started.md");
    }

    [Fact]
    public void WritePng() {
        // example: WritePng
        byte[] png = MermaidDiagram.ToPng("flowchart LR\nA[Start] --> B{Ready?}", scale: 2);
        File.WriteAllBytes("diagram.png", png);
        // end
        OnPage("getting-started.md");
    }

    [Fact]
    public void BuildInCode() {
        // example: BuildInCode
        var flow = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
            .Node("Cart")
            .Decision("paid", "Paid?")
            .Edge("Cart", "paid", "check out");

        File.WriteAllText("cart.svg", flow.ToSvg());
        Console.WriteLine(flow.ToText());
        // end
        OnPage("getting-started.md");
    }

    [Fact]
    public void CatchAnError() {
        // example: CatchAnError
        try {
            MermaidDiagram.ToSvg("flowchart LR\nA[Start --> B");
        } catch (MermaidException error) {
            Console.WriteLine($"Line {error.Line}, column {error.Column}: {error.ShortMessage}");
        }
        // end
        OnPage("getting-started.md");
    }

    [Fact]
    public void CorrectAMistake() {
        // example: CorrectAMistake
        string source = "flowchart LR\nsubgraph Shop\nCart --> Pay";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        foreach (DiagnosticFix fix in MermaidDiagram.GetFixes(document)) {
            Console.WriteLine($"{fix.Diagnostic.Message} {fix.Title}");
            Console.WriteLine(fix.Apply(source));
        }
        // end
        OnPage("getting-started.md");
    }

    [Fact]
    public void ListAllMessages() {
        // example: ListAllMessages
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart LR\nA[Start --> B");
        foreach (Diagnostic found in document.Diagnostics) {
            var (line, column) = document.GetLineColumn(found.Span.Start);
            Console.WriteLine($"{found.Severity} at {line}:{column}: {found.Message}");
        }

        bool isDrawn = MermaidDiagram.TryArrange(document, out PixelScene? scene);
        Console.WriteLine(isDrawn ? "Drawn" : "Not drawn");
        // end
        OnPage("getting-started.md");
    }

    [Fact]
    public void FitTextIntoColumns() {
        // example: FitTextIntoColumns
        if (MermaidDiagram.TryArrangeText("flowchart LR\nA --> B", out TextScene? scene, new TextLayoutOptions { Width = 60 }))
            Console.WriteLine(scene.ToText(CellCharset.Ascii));
        // end
        OnPage("csharp-api.md");
    }

    [Fact]
    public void SetTheLayout() {
        // example: SetTheLayout
        var layout = new PixelLayoutOptions { Theme = DiagramTheme.Default, NodeSpacing = 30 };
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --> B", layout);
        var renderer = new ImageRenderer();
        File.WriteAllText("diagram.svg", renderer.RenderSvg(scene));
        File.WriteAllBytes("diagram.png", renderer.RenderPng(scene));
        // end
        OnPage("csharp-api.md");
    }

    [Fact]
    public void DrawOneDocumentTwice() {
        // example: DrawOneDocumentTwice
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart LR\nA --> B --> C");

        bool hasText = MermaidDiagram.TryArrangeText(document, out TextScene? text, new TextLayoutOptions { Width = 60 });
        bool hasPicture = MermaidDiagram.TryArrange(document, out PixelScene? picture, new PixelLayoutOptions { MaxNodes = 2 });

        Console.WriteLine(hasText ? "Text" : "No text");
        Console.WriteLine(hasPicture ? "Picture" : "No picture");
        foreach (Diagnostic message in document.Diagnostics)
            Console.WriteLine($"{message.Severity} {message.Code}: {message.Message}");
        // end
        OnPage("csharp-api.md");
    }

    [Fact]
    public void ShowAPictureInABox() {
        // example: ShowAPictureInABox
        byte[] pixels = new byte[32 * 32 * 4];
        Array.Fill(pixels, (byte)255);
        var logo = new GeometryImage(32, 32, pixels);

        var layout = new PixelLayoutOptions { Theme = DiagramTheme.Default, ImageResolver = new Logos(logo) };
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA@{ img: \"logo\", label: \"Shop\" }", layout);
        // end
        OnPage("csharp-api.md");
        GuidePageTests.Matches("csharp-api.md", nameof(Logos), "");
        Assert.Contains("<image", new ImageRenderer().RenderSvg(scene!));
    }

    [Fact]
    public void PickATheme() {
        // example: PickATheme
        var layout = new PixelLayoutOptions { Theme = DiagramTheme.Dark };
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --> B", layout);
        File.WriteAllText("dark.svg", new ImageRenderer().RenderSvg(scene));
        // end
        OnPage("themes.md");
    }

    [Fact]
    public void KeepYourOwnTheme() {
        // example: ThemeByName
        var named = new PixelLayoutOptions { Theme = DiagramTheme.FromMermaid(MermaidTheme.Neo) };
        // end
        Assert.Contains("linearGradient", new ImageRenderer().RenderSvg(MermaidDiagram.Arrange("flowchart LR\nA --> B", named)), StringComparison.Ordinal);

        // example: KeepYourOwnTheme
        var layout = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Dark };
        // end
        OnPage("themes.md");
    }

    [Fact]
    public void ChangeColours() {
        // example: ChangeColours
        DiagramTheme shop = DiagramTheme.Default with {
            NodeFill = 0xFFF3E0,
            NodeStroke = 0xE65100,
            Line = 0x5D4037,
        };
        var layout = new PixelLayoutOptions { Theme = shop };
        // end
        OnPage("themes.md");
    }

    [Fact]
    public void UseMermaidsNames() {
        // example: UseMermaidsNames
        var settings = new MermaidSettings {
            Theme = MermaidTheme.Base,
            ThemeVariables = new Dictionary<string, string> { ["primaryColor"] = "#ffe0b2" },
        };
        var flow = MermaidDiagram.Flowchart(settings: settings).Node("Cart");
        Console.WriteLine(flow.ToMermaid());
        // end
        OnPage("themes.md");
    }

    [Fact]
    public void AnSvgInsideAWebPage() {
        // example: AnSvgInsideAWebPage
        string svg = MermaidDiagram.ToSvg("flowchart LR\nA --> B", layout: new PixelLayoutOptions { IdPrefix = "cart" });
        string page = $"<h1>Cart</h1>{svg}";
        // end
        OnPage("output-formats.md");
        Assert.StartsWith("<h1>Cart</h1><svg xmlns=\"http://www.w3.org/2000/svg\" id=\"cart\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public void WriteAnSvgWithItsOwnId() {
        // example: WriteAnSvgWithItsOwnId
        PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { Theme = DiagramTheme.Default });
        var options = new ImageOptions { Svg = new SvgOptions { IdPrefix = "cart" } };
        File.WriteAllText("cart.svg", new ImageRenderer().RenderSvg(scene, options));
        // end
        OnPage("output-formats.md");
    }

    [Fact]
    public void WriteIntoABuffer() {
        // example: WriteIntoABuffer
        var output = new ArrayBufferWriter<byte>();
        MermaidDiagram.WriteSvg("flowchart LR\nA --> B", output);
        Console.WriteLine(output.WrittenCount > 0);
        // end
        OnPage("output-formats.md");
    }

    [Fact]
    public void WriteALargerPng() {
        // example: WriteALargerPng
        byte[] png = MermaidDiagram.ToPng("flowchart LR\nA --> B", scale: 2);
        File.WriteAllBytes("diagram.png", png);
        // end
        OnPage("output-formats.md");
    }

    [Fact]
    public void ShowInTheTerminal() {
        // example: ShowInTheTerminal
        var flow = MermaidDiagram.Flowchart().Node("Cart").Node("Paid").Edge("Cart", "Paid");
        Console.Write(flow.ToTerminal(protocol: ImageProtocol.Kitty));
        // end
        // The page can't show the picture, so it shows no output.
        Assert.StartsWith("\u001b_G", Console.ToString());
        Console.GetStringBuilder().Clear();
        OnPage("output-formats.md");
    }

    [Fact]
    public void ShowMermaidTextInTheTerminal() {
        // example: ShowMermaidTextInTheTerminal
        Console.Write(MermaidDiagram.ToTerminal("flowchart LR\nCart --> Paid", protocol: ImageProtocol.Kitty));
        // end
        // The page can't show the picture, so it shows no output.
        Assert.StartsWith("\u001b_G", Console.ToString());
        Console.GetStringBuilder().Clear();
        OnPage("output-formats.md");
    }

    [Fact]
    public void WriteBothKindsOfText() {
        // example: WriteBothKindsOfText
        TextScene scene = MermaidDiagram.ArrangeText("flowchart LR\nA --> B", new TextLayoutOptions { Width = 100 });
        Console.WriteLine(scene.ToText(CellCharset.Unicode));
        Console.WriteLine(scene.ToText(CellCharset.Ascii));
        // end
        OnPage("output-formats.md");
    }

    [Fact]
    public void BuildAFlowchart() {
        // example: BuildAFlowchart
        var flow = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
            .Node("Cart")
            .Decision("paid", "Paid?")
            .Subgraph("Shipping", shipping => shipping.Database("Orders"))
            .Edge("Cart", "paid", "check out")
            .Edge("paid", "Orders", "yes");

        Console.WriteLine(flow.ToMermaid());
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildWithIfAndLoops() {
        // example: BuildWithIfAndLoops
        bool checksFraud = true;
        string[] regions = ["Europe", "Asia"];

        var plan = MermaidDiagram.Flowchart();
        var shop = plan.InSubgraph("Shop");
        shop.Node("api", "Order API");

        if (checksFraud)
            shop.Node("fraud", "Fraud check").Edge("api", "fraud");
        else
            plan.Node("unchecked", "No fraud check").Edge("api", "unchecked");

        foreach (string region in regions) {
            shop.Subgraph(region, inner => {
                inner.Database(region + " orders");
                plan.Node(region + " bank").Edge(region + " orders", region + " bank");
            });
        }

        shop.Node("Cache").Edge("api", "Cache");
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildFromAList() {
        // example: BuildFromAList
        var projects = new[] {
            (Name: "Web", Uses: new[] { "Orders", "Billing" }),
            (Name: "Orders", Uses: new[] { "Billing" }),
            (Name: "Billing", Uses: Array.Empty<string>()),
        };

        var flow = MermaidDiagram.Flowchart()
            .Nodes(projects, project => project.Name)
            .Edges(projects, project => project.Name, project => project.Uses);
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildASequence() {
        // example: BuildASequence
        var login = MermaidDiagram.Sequence()
            .Actor("user", "User")
            .Participant("api", "Order API")
            .Call("user", "api", "GET /orders/42", call => call
                .Alt("found", found => found.Reply("api", "user", "200 order"))
                .Else("missing", missing => missing.Reply("api", "user", "404")));
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildTheOtherTypes() {
        // example: BuildTheOtherTypes
        var classes = MermaidDiagram.ClassDiagram()
            .Class("Order", order => order.Attribute("Id", "int"))
            .Class("Line")
            .Relation("Order", "Line", "has");

        var states = MermaidDiagram.StateDiagram()
            .Start("Open")
            .Path("Open", "Paid", "Sent")
            .Transition("Open", "Cancelled", "after 30 days")
            .State("Cancelled")
            .End("Sent");

        var tables = MermaidDiagram.EntityDiagram()
            .Entity("Customer", customer => customer.PrimaryKey("id", "int"))
            .Entity("Order", order => order.PrimaryKey("id", "int").ForeignKey("customer_id", "int"))
            .OneToMany("Customer", "Order", "places");

        var plan = MermaidDiagram.Gantt()
            .Section("Build", build => build
                .Task("code", "Write it", new DateOnly(2026, 1, 5), TimeSpan.FromDays(5))
                .Task("test", "Test it", GanttStart.After("code"), TimeSpan.FromDays(3)));

        var shares = MermaidDiagram.PieChart()
            .Slice("Paid", 42)
            .Slice("Open", 8);

        var orders = MermaidDiagram.XyChart()
            .XAxis("Month", "Jan", "Feb", "Mar")
            .YAxis("Orders", 0, 60)
            .Bar("2026", 31, 42, 55);
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildAPath() {
        // example: BuildAPath
        var flow = MermaidDiagram.Flowchart().Path("Cart", "Pay", "Ship");
        Console.WriteLine(flow.ToMermaid());
        // end
        OnPage("builders.md");
    }

    // The same as on the page.
    private sealed record Order(int Id, DateTime? Paid, List<OrderLine> Lines);
    private sealed record OrderLine(string Product, decimal Price);

    [Fact]
    public void ChooseMembers() {
        // example: ChooseMembers
        var chosen = MermaidDiagram.ClassDiagram()
            .Type<Order>(member => member.Name != "Id")
            .Type<OrderLine>(nonPublic: true);
        // end
        Assert.DoesNotContain("Id : int", chosen.ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void BuildFromTypes() {
        // example: BuildFromTypes
        var model = MermaidDiagram.ClassDiagram()
            .Type<Order>()
            .Type<OrderLine>();
        Console.WriteLine(model.ToMermaid());
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildTablesFromTypes() {
        // example: BuildTablesFromTypes
        var tables = MermaidDiagram.EntityDiagram().TypesFrom(typeof(Order));
        Console.WriteLine(tables.ToMermaid());
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void ChooseTypes() {
        // example: ChooseTypes
        var near = TypeGraph.From([typeof(Order)], depth: 1).Where(type => !type.IsEnum);
        var part = MermaidDiagram.ClassDiagram().Types(near);
        // end
        Assert.Contains("class OrderLine", part.ToMermaid(), StringComparison.Ordinal);
    }

    [Fact]
    public void BuildTrees() {
        // example: BuildTrees
        var map = MermaidDiagram.Mindmap("Product", MindmapNodeShape.Circle)
            .Topic("Shop", shop => shop.Topics("Search", "Cart"))
            .Topic("Stock");

        var files = MermaidDiagram.TreeView()
            .Folder("src", src => src.File("index.ts", "starts here").File("app.ts"))
            .File("README.md");

        var costs = MermaidDiagram.Treemap()
            .Group("People", people => people.Leaf("Salaries", 700).Leaf("Training", 40))
            .Leaf("Rent", 120);

        var causes = MermaidDiagram.Ishikawa("Blurry photo")
            .Cause("User", user => user.Causes("Shaky hands", "In a hurry"))
            .Cause("Too dark");
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildSectionsAndColumns() {
        // example: BuildSectionsAndColumns
        var history = MermaidDiagram.Timeline()
            .Period("2004", "Facebook", "Google")
            .Period("2005", "YouTube");

        var day = MermaidDiagram.Journey()
            .Section("Work", work => work
                .Task("Make tea", 5, "Me")
                .Task("Go upstairs", 3, "Me", "Cat"));

        var board = MermaidDiagram.Kanban()
            .Column("To do", todo => todo
                .Card("docs", "Write the docs", assigned: "Ann", priority: KanbanPriority.High))
            .Columns("Doing", "Done");
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildNotations() {
        // example: BuildNotations
        var model = MermaidDiagram.EventModeling()
            .Ui("BookPage")
            .Command("Library.BorrowBook", "{ book: 42 }")
            .Event("Library.BookBorrowed")
            .ReadModel("MyBooks")
            .Processor("DueDateClock", from: "Library.BookBorrowed");

        var number = MermaidDiagram.Railroad()
            .Rule("number", number => number
                .Optional(sign => sign.Terminal("-"))
                .OneOrMore(digits => digits.Rule("digit")))
            .Rule("digit", digit => digit.Special("0 to 9"));

        var settings = MermaidDiagram.Json("""{ "service": "checkout", "retry": { "attempts": 3 } }""")
            .Collapse("retry");

        var checkout = MermaidDiagram.ZenUml()
            .Actor("Customer").Participants("Shop", "Payment")
            .Call("Customer", "Shop", "checkout()", shop => shop
                .Call("Shop", "Payment", "charge(total)", returns: "receipt")
                .If("receipt.isPaid", then => then.Return("confirmation"))
                .Else(otherwise => otherwise.Return("try another card")));
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildAGitGraph() {
        // example: BuildAGitGraph
        var graph = MermaidDiagram.GitGraph()
            .Commit("start")
            .Branch("search", search => search.Commit("index").Commit("ranking"))
            .Commit("fix a typo")
            .Merge("search", tag: "v2.0");
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildPlots() {
        // example: BuildPlots
        var ideas = MermaidDiagram.Quadrant()
            .XAxis("Little effort", "Much effort")
            .YAxis("Little value", "Much value")
            .Quadrants(topRight: "Plan well", topLeft: "Do now", bottomLeft: "Later", bottomRight: "Leave out")
            .Point("Search", x: 0.25, y: 0.82)
            .Point("Phone app", x: 0.86, y: 0.88);

        var teams = MermaidDiagram.Radar()
            .Axes("Code", "Tests", "Design")
            .Curve("Web team", 8, 6, 9)
            .Curve("Core team", 9, 9, 2)
            .Range(max: 10)
            .Graticule(RadarGraticule.Polygon);

        var energy = MermaidDiagram.Sankey()
            .Flow("Sun", "House", 6)
            .Flow("Grid", "House", 9)
            .Flow("House", "Heating", 8);

        var header = MermaidDiagram.Packet()
            .Field("Version", 4)
            .Field("Kind", 4)
            .Field("Length", 24);
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildMaps() {
        // example: BuildMaps
        var skills = MermaidDiagram.Venn()
            .Set("Design", design => design.Text("Colours"))
            .Set("Code")
            .Union(["Design", "Code"], both => both.Text("Prototypes"));

        var problems = MermaidDiagram.Cynefin()
            .Items(CynefinDomainKind.Clear, "Disk is full")
            .Items(CynefinDomainKind.Complex, "Slow now and then")
            .Transition(CynefinDomainKind.Complex, CynefinDomainKind.Clear, "learn");

        var tea = MermaidDiagram.Wardley()
            .Anchor("Guest", visibility: 0.95, evolution: 0.63)
            .Component("Tea", visibility: 0.79, evolution: 0.61)
            .Pipeline("Kettle", visibility: 0.43, evolution: 0.35, kettle => kettle
                .Component("Campfire", 0.2)
                .Component("Electric", 0.63))
            .Depends("Guest", "Tea")
            .Depends("Tea", "Kettle", "hot water")
            .Evolve("Kettle", 0.62);
        // end
        OnPage("builders.md");
    }

    [Fact]
    public void BuildBoxesAndGroups() {
        // example: BuildBoxesAndGroups
        var process = MermaidDiagram.Swimlane()
            .Subgraph("Shop", shop => shop.Nodes("Order", "Pay"))
            .Subgraph("Warehouse", warehouse => warehouse.Nodes("Pack", "Ship"))
            .Edge("Order", "Pay")
            .Edge("Pay", "Pack")
            .Edge("Pack", "Ship");

        var rack = MermaidDiagram.Block(columns: 3)
            .Block("Router", span: 3)
            .Blocks("web 1", "web 2")
            .Block("Orders", shape: BlockShape.Cylinder)
            .Edge("Router", "Orders");

        var cloud = MermaidDiagram.Architecture()
            .Group("API", api => api
                .Service("web", "Web", "server")
                .Service("db", "Orders", "database"))
            .Edge("web", "db", arrows: ArchitectureArrows.End);

        var needs = MermaidDiagram.Requirements()
            .Requirement("Keep orders", "No order is lost", id: "1.1", risk: RequirementRisk.High, verify: RequirementMethod.Test)
            .Element("Orders", "database")
            .Relation("Orders", "Keep orders", RequirementRelationKind.Satisfies);

        var systems = MermaidDiagram.C4(C4DiagramKind.Container)
            .Person("user", "Customer", "Buys things")
            .Boundary("shop", "Shop", shop => shop
                .Container("web", "Web shop", technology: "C#", description: "Takes orders")
                .ContainerDatabase("orders", "Orders", technology: "PostgreSQL"))
            .System("mail", "Mail", external: true)
            .Relation("user", "web", "Orders", technology: "HTTPS")
            .Relation("web", "orders", "Writes")
            .Relation("web", "mail", "Sends");

        var uses = MermaidDiagram.UseCase()
            .Actors("Customer", "Guest")
            .Boundary("Shop", shop => shop.UseCases("Browse", "Order", "Pay"))
            .Edge("Customer", "Order")
            .Edge("Guest", "Browse")
            .Include("Order", "Pay");

        var agents = MermaidDiagram.Agentflow()
            .Flow("review", "Review agent", review => review
                .Input("diff", "The diff").Task("read", "Read it").Tool("lint", "Run linter").Decision("ok", "Clean?").Reference("guide", "Style guide"))
            .Edge("diff", "read").Edge("read", "lint").Edge("lint", "ok")
            .Failure("lint", "read")
            .Consults("read", "guide")
            .Metadata("review", ("model", "claude-opus"), ("instruction", "Be brief."));
        // end
        OnPage("builders.md");
    }

    private sealed record Part(string Name, Part[] Parts);

    [Fact]
    public void BuildATreeFromATree() {
        string[] ideas = ["Radio"];
        // example: BuildATreeFromATree
        Part[] parts = [
            new("Engine", [new("Pump", []), new("Belt", [])]),
            new("Wheels", []),
        ];

        var map = MermaidDiagram.Mindmap("Car")
            .Topics(parts, part => part.Name, part => part.Parts);

        var later = map.InTopic("Later");
        foreach (string idea in ideas)
            later.Topic(idea);
        // end
        OnPage("builders.md");
        Assert.Equal("mindmap\nCar\n  Engine\n    Pump\n    Belt\n  Wheels\n  Later\n    Radio\n", map.ToMermaid());
    }

    [Fact]
    public void DrawForAStranger() {
        // example: DrawForAStranger
        string source = "flowchart LR\nA[Read me] --> B";
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Default, Security = SecurityProfile.Strict };

        var renderer = new ImageRenderer();
        if (MermaidDiagram.TryArrange(source, out PixelScene? scene, options) && renderer.TryRenderSvg(scene, out string? svg))
            File.WriteAllText("diagram.svg", svg);
        // end
        Assert.Single(File.Texts);
        // What the page says of links: the SVG never has a dangerous one, and under Strict the program isn't given it either.
        const string Click = "flowchart LR\nA\nclick A href \"javascript:alert(1)\"";
        Assert.DoesNotContain("<a ", new ImageRenderer().RenderSvg(MermaidDiagram.Arrange(Click)), StringComparison.Ordinal);
        Assert.Contains(MermaidDiagram.Arrange(Click).Parts, static part => part.Link is not null);
        Assert.DoesNotContain(MermaidDiagram.Arrange(Click, options).Parts, static part => part.Link is not null);
        OnPage("limits-and-security.md");
    }

    [Fact]
    public void RefuseALongText() {
        // example: RefuseALongText
        string longText = "flowchart LR\n" + new string('A', 60_000);

        if (!MermaidDiagram.TryArrangeText(longText, out TextScene? drawing, new TextLayoutOptions { Security = SecurityProfile.Strict }))
            Console.WriteLine("This diagram can't be drawn.");
        // end
        Assert.Null(drawing);
        Assert.Equal("LIMIT", Assert.Throws<MermaidException>(() => MermaidDiagram.ArrangeText(longText)).Code);
        OnPage("limits-and-security.md");
    }

    [Fact]
    public void ChangeAProfile() {
        // example: ChangeAProfile
        SecurityProfile mine = SecurityProfile.Strict with { MaxSourceLength = 10_000, References = ReferencePolicy.None };
        // end
        Assert.Equal(SecurityProfile.Strict.Deadline, mine.Deadline);
        OnPage("limits-and-security.md");
    }

    [Fact]
    public void KeepLinksToYourOwnHosts() {
        // example: KeepLinksToYourOwnHosts
        SecurityProfile mine = SecurityProfile.Strict with { AllowedHosts = ["contoso.com", "*.contoso.com"] };

        string source = """
            flowchart LR
            A[Ours] --> B[Theirs]
            click A href "https://www.contoso.com/start"
            click B href "https://contoso.com.example.net/start"
            """;
        string svg = MermaidDiagram.ToSvg(source, layout: new PixelLayoutOptions { Security = mine });
        Console.WriteLine(svg.Contains("href=\"https://www.contoso.com"));
        Console.WriteLine(svg.Contains("href=\"https://contoso.com.example.net"));
        // end
        OnPage("limits-and-security.md");
    }

    [Fact]
    public void DrawSomeTypesOnly() {
        // example: DrawSomeTypesOnly
        SecurityProfile mine = SecurityProfile.Strict with { AllowedTypes = [DiagramType.Flowchart, DiagramType.Sequence] };

        try {
            MermaidDiagram.Arrange("pie\n\"open\" : 2", new PixelLayoutOptions { Security = mine });
        }
        catch (MermaidException error) {
            Console.WriteLine($"{error.Code}: {error.ShortMessage}");
        }
        // end
        OnPage("limits-and-security.md");
    }

    [Fact]
    public void StopADrawing() {
        // example: StopADrawing
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try {
            string svg = MermaidDiagram.ToSvg("flowchart LR\nA --> B", cancellationToken: stop.Token);
            Console.WriteLine("drawn");
        }
        catch (OperationCanceledException) {
            Console.WriteLine("stopped");
        }
        // end
        OnPage("limits-and-security.md");
    }

    [Fact]
    public void TellALimit() {
        // example: TellALimit
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse("flowchart LR\nA --> B --> C --> D");

        if (!MermaidDiagram.TryArrange(document, out _, new PixelLayoutOptions { MaxNodes = 3 }))
            foreach (Diagnostic message in document.Diagnostics)
                Console.WriteLine($"{(message.Code.IsLimit() ? "Too large" : "Mistake")}: {message.Message}");
        // end
        OnPage("limits-and-security.md");
    }

    [Fact]
    public void ReadADiagram() {
        // example: ReadADiagram
        using var editor = new DiagramEditor();
        DiagramModel model = editor.Read("flowchart LR\ncart[Cart] -->|check out| paid{Paid?}");

        foreach (DiagramElement element in model.Elements)
            Console.WriteLine($"{element.Id}: {element.Label}, a {element.Kind}, at {element.Span.Start}");
        foreach (DiagramLink link in model.Links)
            Console.WriteLine($"{link.From} to {link.To}: {link.Label}");
        // end
        OnPage("editor.md");
    }

    [Fact]
    public void ChangeADiagram() {
        // example: ChangeADiagram
        string source = "flowchart LR\n%% Ask first\ncart[Cart] --> paid{Paid?}";

        using var editor = new DiagramEditor();
        EditResult renamed = editor.Apply(source, DiagramEdit.Rename("cart", "Basket"));
        EditResult added = editor.Apply(renamed.Source, DiagramEdit.Add("Ship it", from: "paid"));
        Console.WriteLine(added.Source);

        EditResult wrong = editor.Apply(source, DiagramEdit.Delete("nobody"));
        Console.WriteLine($"{wrong.IsApplied}: {wrong.Error}");
        // end
        OnPage("editor.md");
    }

    [Fact]
    public void FindAtAPlace() {
        // example: FindAtAPlace
        string source = "flowchart LR\ncart[Cart] --> paid{Paid?}";
        using var editor = new DiagramEditor();
        DiagramElement? found = editor.Read(source).FindElementAt(source.IndexOf("Paid?", StringComparison.Ordinal));
        Console.WriteLine(found?.Id);
        // end
        OnPage("editor.md");
    }

    [Fact]
    public void WriteTheCode() {
        // example: WriteTheCode
        using var editor = new DiagramEditor();
        CSharpProgram program = editor.WriteCSharp("pie\n\"Paid\" : 42\n\"Open\" : 8");
        Console.WriteLine(program.Code);
        // end
        OnPage("editor.md");
    }

    [Fact]
    public void DrawAChart() {
        // example: DrawAChart
        var chart = new ChartModel { Title = "Response time" };
        chart.XAxis.Categories = ["Mon", "Tue", "Wed", "Thu", "Fri"];
        chart.YAxis.Unit = "ms";
        chart.Add(ChartKind.Area, "median", [48, 52, 50, 61, 55]);
        chart.Add(ChartKind.Line, "slowest 5 %", [120, 135, 128, 160, 142]);

        File.WriteAllText("response.svg", chart.ToSvg(DiagramTheme.Default));
        // end
        OnPage("charts.md");
        Assert.Equal(GuidePageTests.Read(Path.Combine(GuidePageTests.Folder, "images", "chart.svg")).TrimEnd(), File.Texts["response.svg"].TrimEnd());
    }

    [Fact]
    public void ChartObjects() {
        // example: ChartObjects
        var files = new[] { (Name: "video.mp4", Size: 734_003_200), (Name: "photos.zip", Size: 209_715_200), (Name: "notes.txt", Size: 20_480) };

        var sizes = new ChartModel { Title = "Largest files", Horizontal = true };
        sizes.XAxis.Categories = [.. files.Select(file => file.Name)];
        sizes.YAxis.Unit = "MB";
        sizes.Add(ChartKind.Bars, null, [.. files.Select(file => file.Size / 1e6)]);

        File.WriteAllText("sizes.svg", sizes.ToSvg());
        // end
        OnPage("charts.md");
    }

    [Fact]
    public void ChartAPie() {
        // example: ChartAPie
        ChartModel orders = ChartModel.Pie(["Paid", "Open", "Late"], [42, 8, 3], "Orders");
        File.WriteAllBytes("orders.png", orders.ToPng(width: 600));
        // end
        OnPage("charts.md");
    }

    [Fact]
    public void ChartTimes() {
        // example: ChartTimes
        DateTimeOffset[] days = [new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 3, 8, 0, 0, 0, TimeSpan.Zero), new(2026, 3, 29, 0, 0, 0, TimeSpan.Zero)];

        var visits = new ChartModel { Title = "Visits" };
        visits.Add(ChartKind.Line, "site", days, [1200, 1350, 2100]);
        visits.YAxis.Minimum = 0;
        visits.YAxis.Format = "N0";

        var options = new ChartOptions { Width = 640, Height = 320, Theme = DiagramTheme.Dark, Culture = CultureInfo.GetCultureInfo("sv-SE") };
        File.WriteAllText("visits.svg", visits.ToSvg(options: options));
        // end
        OnPage("charts.md");
    }

    [Fact]
    public void UpdateAChart() {
        // example: UpdateAChart
        var cpu = new TimeSeries(window: TimeSpan.FromMinutes(2));
        var live = new ChartModel { Title = "CPU" };
        live.Add(ChartKind.Area, null, cpu);
        (live.YAxis.Minimum, live.YAxis.Maximum) = (0, 100);

        ChartView view = live.Arrange(new ChartOptions { Width = 800, Height = 240 });
        var frames = new FrameRenderer();
        var output = new ArrayBufferWriter<char>();

        void Tick(double percent) {
            cpu.Add(DateTimeOffset.UtcNow, percent);
            view.Update();
            output.Clear();
            if (frames.Render(view.Scene, column: 0, row: 0, output)) {
                // Something changed: write output.WrittenSpan to the terminal.
            }
        }

        Tick(35);
        Tick(60);
        // end
        OnPage("charts.md");
        Assert.Equal(2, cpu.Count);
        Assert.True(output.WrittenCount > 0);
    }

    [Fact]
    public void ShowTheNewestOfAHistory() {
        // example: ShowTheNewestOfAHistory
        var load = new TimeSeries();
        load.Add(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero), 40);
        load.Add(new DateTimeOffset(2026, 3, 1, 12, 20, 0, TimeSpan.Zero), 70);

        var recent = new ChartModel();
        ChartSeries series = recent.Add(ChartKind.Line, null, load);
        if (load.Latest is { } newest) {
            recent.XAxis.Maximum = TimeSeries.ToSeconds(newest);
            recent.XAxis.Minimum = TimeSeries.ToSeconds(newest.AddMinutes(-10));
        }
        // end
        OnPage("charts.md");
        series.Kind = ChartKind.Bars;
        Assert.Equal(new DateTimeOffset(2026, 3, 1, 12, 10, 0, TimeSpan.Zero), TimeSeries.ToTime(recent.XAxis.Minimum!.Value));
        recent.Arrange();
    }

    [Fact]
    public void FollowThePointer() {
        // example: FollowThePointer
        var chart = new ChartModel();
        chart.Add(ChartKind.Line, "load", [3, 8, 5]);
        ChartView view = chart.Arrange(new ChartOptions { Width = 400, Height = 300 });
        if (view.NearestByX(new Vector2(200, 200)) is { } nearest)
            Console.WriteLine(view.Describe(nearest));
        // end
        OnPage("charts.md");
        Assert.Equal("load, 1: 8", view.Describe(view.NearestByX(new Vector2(200, 200))!.Value));
    }

    [Fact]
    public void PointAtAChart() {
        // example: PointAtAChart
        var chart = new ChartModel();
        chart.XAxis.Categories = ["Mon", "Tue"];
        chart.Add(ChartKind.Bars, "orders", [12, 30]);
        ChartView view = chart.Arrange(new ChartOptions { Width = 400, Height = 300 });

        if (view.HitTest(new Vector2(300, 200)) is { } hit) {
            Console.WriteLine($"Series {hit.Series}, value {hit.Index}: {hit.Y}");
            Console.WriteLine(view.Describe(hit));
            view.Mark(hit);
        }
        // end
        OnPage("charts.md");
    }
}
