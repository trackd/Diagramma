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
