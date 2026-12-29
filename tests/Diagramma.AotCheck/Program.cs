// Draws every fixture in every format and prints one hash, then one for the builders. The output must be the same from both of these, and the publish
// must have no warnings (it fails on them, as every build here does):
//   dotnet run -c Release --project tests/Diagramma.AotCheck -- tests/Diagramma.Tests/Fixtures/mermaid.md
//   dotnet publish -c Release -r win-x64 tests/Diagramma.AotCheck, then the published executable with the same argument
// When they differ, add --each to both to print a hash per drawing and format, and a folder after it to save the outputs there and compare them.
// The output must not depend on the processor either: dotnet run with --processors draws again without AVX2 (and so without fused
// multiply-add) and without any vector instructions, and names each output that differs.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Cynefin;
using Diagramma.Mermaid.Diagrams.Requirement;
using Diagramma.Rendering;

if (args.Length > 1 && args[1] == "--processors") {
    string[] full = Draw(null), other;
    int differ = 0;
    foreach (string setting in (string[])["DOTNET_EnableAVX2", "DOTNET_EnableHWIntrinsic"]) {
        other = Draw(setting);
        for (int i = 0; i < Math.Max(full.Length, other.Length); i++) {
            string a = i < full.Length ? full[i] : "nothing", b = i < other.Length ? other[i] : "nothing";
            if (a == b)
                continue;
            differ++;
            Console.WriteLine($"{setting}=0: {b}, not {a}");
        }
    }
    Console.WriteLine($"{full.Length} lines, {differ} differ");
    return differ == 0 && full.Length > 0 ? 0 : 1;
}

var renderer = new ImageRenderer();
using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
int drawn = 0, missing = 0;
bool each = args.Length > 1 && args[1] == "--each";
string? folder = each && args.Length > 2 ? Directory.CreateDirectory(args[2]).FullName : null;
// After the file's drawings, two whose raster casts shadows: nested frames and nodes under the default theme and under neo, whose
// shadows differ in offset and ink, and neo's gradient outline; the published examples cast none.
const string Shadows = "flowchart TD\n  subgraph outer [Outer]\n    subgraph inner [Inner]\n      A --> B\n    end\n    C\n  end\n  B --> D\n";
// Then the dashes and the ends the published examples do not draw: a dotted edge, a circle, a cross, and agentflow's own links.
const string Ends = "flowchart LR\n  A -.-> B\n  B --o C\n  C --x D\n", Links = "agentflow LR\n  A[Plan] --> B[Search]\n  B -.- C[Answer]\n";
string[] sources = [.. File.ReadAllText(args[0]).ReplaceLineEndings("\n").Split("```mermaid\n").Skip(1).Select(static part => part[..part.IndexOf("```", StringComparison.Ordinal)]),
    "---\nconfig:\n  theme: default\n---\n" + Shadows, "---\nconfig:\n  theme: neo\n---\n" + Shadows, Ends, Links];
foreach (string source in sources) {
    if (!MermaidDiagram.TryArrange(source, out PixelScene? scene)) {
        missing++;
        continue;
    }
    drawn++;
    var raster = new RasterOptions { Background = 0x1e1e1e, Labels = RasterLabels.Bake };
    Add("png", renderer.RenderPng(scene, new ImageOptions { Compression = PngCompression.Stored, Raster = raster }));
    foreach (ImageProtocol protocol in (ImageProtocol[])[ImageProtocol.Sixel, ImageProtocol.Kitty, ImageProtocol.ITerm2])
        Add(protocol.ToString().ToLowerInvariant(), Encoding.UTF8.GetBytes(renderer.RenderToString(scene, new ImageOptions { Protocol = protocol, Compression = PngCompression.Stored, Raster = raster })));
    Add("svg", Encoding.UTF8.GetBytes(renderer.RenderSvg(scene)));
}
Console.WriteLine($"{drawn} drawn, {missing} missing, {Convert.ToHexString(hash.GetHashAndReset())[..24]}");

// The builders, whose collection methods are generic over the caller's types. Prints a second hash, which must be the same too.
(string Name, int Days, decimal Price)[] rows = [("A <1>", 1, 1.5m), ("B", 2, 2m)];
var day = new DateOnly(2026, 1, 5);
MermaidBuilder[] builders = [
    MermaidDiagram.Flowchart().Subgraph("All", all => all.Nodes(rows, row => row.Name)).Edges(rows, row => row.Name, _ => "B").Style(new MermaidStyle { Fill = 0xffe0e0 }, "B"),
    MermaidDiagram.Sequence().Participants("a", "b").Call("a", "b", "x", call => call.Reply("b", "a", "y")),
    MermaidDiagram.PieChart().Slices(rows, row => row.Name, row => row.Price),
    MermaidDiagram.EntityDiagram().Entities(rows, row => row.Name, (entity, row) => entity.Field("days", "int")).OneToMany("B", "A <1>", "x"),
    MermaidDiagram.ClassDiagram().Classes(rows, row => row.Name, (added, row) => added.Attribute("Days", "int")).Inherits("B", "A <1>"),
    MermaidDiagram.StateDiagram().States("A <1>", "B").Transitions(rows, row => row.Name, _ => "B", row => row.Name),
    MermaidDiagram.Gantt().Sections(rows, row => row.Name, (section, row) => section.Task(row.Name, day, TimeSpan.FromDays(row.Days))),
    MermaidDiagram.XyChart().XAxis("", rows, row => row.Name).Bar("Days", rows, row => row.Days).Line("Price", rows, row => row.Price),
    // The other types, as the guide's page of short examples has them.
    MermaidDiagram.Swimlane()
        .Subgraph("Shop", shop => shop.Path("Order", "Pay"))
        .Subgraph("Warehouse", warehouse => warehouse.Path("Pack", "Ship"))
        .Edge("Pay", "Pack"),
    MermaidDiagram.Block(columns: 2)
        .Block("Router", span: 2)
        .Blocks("Web 1", "Web 2")
        .Edge("Router", "Web 1"),
    MermaidDiagram.Agentflow()
        .Input("Question")
        .Tool("Search")
        .Path("Question", "Search", "Answer"),
    MermaidDiagram.UseCase()
        .Actor("Customer")
        .UseCases("Browse", "Order")
        .Edge("Customer", "Browse")
        .Edge("Customer", "Order"),
    MermaidDiagram.ZenUml()
        .Participants("Customer", "Shop", "Bank")
        .Call("Customer", "Shop", "checkout()", shop => shop
            .Call("Shop", "Bank", "charge()")),
    MermaidDiagram.EventModeling()
        .Ui("BookPage")
        .Command("BorrowBook")
        .Event("BookBorrowed"),
    MermaidDiagram.Architecture()
        .Service("web", "Web", "server")
        .Service("db", "Orders", "database")
        .Edge("web", ArchitecturePort.Right, "db", ArchitecturePort.Left),
    MermaidDiagram.C4()
        .Person("Customer")
        .System("Shop", description: "Sells things")
        .Relation("Customer", "Shop", "orders"),
    MermaidDiagram.Requirements()
        .Requirement("Keep orders", "No order is lost")
        .Element("Orders", "database")
        .Relation("Orders", "Keep orders", RequirementRelationKind.Satisfies),
    MermaidDiagram.Packet()
        .Field("Version", 4)
        .Field("Kind", 4)
        .Field("Length", 24),
    MermaidDiagram.Railroad()
        .Rule("number", number => number
            .Optional(sign => sign.Terminal("-"))
            .OneOrMore(digits => digits.Rule("digit"))),
    MermaidDiagram.Json("""{ "service": "checkout", "retries": 3 }"""),
    MermaidDiagram.Timeline()
        .Period("2004", "Facebook", "Google")
        .Period("2005", "YouTube"),
    MermaidDiagram.Journey()
        .Task("Make tea", 5, "Me")
        .Task("Go upstairs", 3, "Me", "Cat"),
    MermaidDiagram.Kanban()
        .Column("To do", todo => todo.Cards("Write", "Test"))
        .Columns("Doing", "Done"),
    MermaidDiagram.GitGraph()
        .Commit("start")
        .Branch("search", search => search.Commit("index"))
        .Merge("search"),
    MermaidDiagram.Mindmap("Product")
        .Topic("Shop", shop => shop.Topics("Search", "Cart"))
        .Topic("Stock"),
    MermaidDiagram.TreeView()
        .Folder("src", src => src.Files("index.ts", "app.ts"))
        .File("README.md"),
    MermaidDiagram.Treemap()
        .Group("People", people => people.Leaf("Salaries", 700).Leaf("Training", 40))
        .Leaf("Rent", 120),
    MermaidDiagram.Ishikawa("Blurry photo")
        .Cause("User", user => user.Causes("Shaky hands", "In a hurry"))
        .Cause("Too dark"),
    MermaidDiagram.Quadrant()
        .XAxis("Little effort", "Much effort")
        .YAxis("Little value", "Much value")
        .Point("Search", x: 0.25, y: 0.82),
    MermaidDiagram.Radar()
        .Axes("Code", "Tests", "Design")
        .Curve("Web team", 8, 6, 9),
    MermaidDiagram.Sankey()
        .Flow("Sun", "House", 6)
        .Flow("Grid", "House", 9),
    MermaidDiagram.Venn()
        .Sets("Design", "Code")
        .Union(["Design", "Code"], "Prototypes"),
    MermaidDiagram.Cynefin()
        .Items(CynefinDomainKind.Clear, "Disk is full")
        .Items(CynefinDomainKind.Complex, "Slow now and then"),
    MermaidDiagram.Wardley()
        .Anchor("Guest", visibility: 0.95, evolution: 0.63)
        .Component("Tea", visibility: 0.79, evolution: 0.61)
        .Depends("Guest", "Tea"),
];
foreach (MermaidBuilder builder in builders)
    hash.AppendData(Encoding.UTF8.GetBytes(builder.ToMermaid() + builder.ToSvg()));
Console.WriteLine($"{builders.Length} built, {Convert.ToHexString(hash.GetHashAndReset())[..24]}");
return missing == 0 ? 0 : 1;

// What this program prints with --each in a process of its own, with one processor setting off.
string[] Draw(string? off) {
    var start = new ProcessStartInfo(Environment.ProcessPath!, [args[0], "--each"]) { RedirectStandardOutput = true };
    if (off is not null)
        start.Environment[off] = "0";
    using Process process = Process.Start(start)!;
    string[] lines = process.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    process.WaitForExit();
    return process.ExitCode == 0 ? lines : throw new InvalidOperationException($"{off ?? "The first run"}: exit code {process.ExitCode}");
}

void Add(string format, byte[] output) {
    hash.AppendData(output);
    if (each)
        Console.WriteLine($"{drawn:00}.{format} {Convert.ToHexString(SHA256.HashData(output))[..24]}");
    if (folder is not null)
        File.WriteAllBytes(Path.Combine(folder, $"{drawn:00}.{format}"), output);
}
