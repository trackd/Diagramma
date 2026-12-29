#:project ../src/Diagramma.Editor/Diagramma.Editor.csproj
#:property PublishAot=false
// Proves that the C# the editor writes is a file `dotnet run` takes as it is, with the library as a package:
//   dotnet run --file tools/RunCSharp.cs -- <empty folder> [type or type/template ...]
// Packs src/Diagramma, runs the program of one template of every type against that package, two at a time, and compares each SVG with what the
// library draws from the Mermaid text. The packages stay in the folder, away from the shared cache; delete it afterwards.
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Diagramma.Editor;
using Diagramma.Mermaid;

if (args.Length == 0) {
    Console.Error.WriteLine("Name an empty folder.");
    return 2;
}
string root = Path.GetFullPath(Path.Combine(Here(), "..")), folder = Path.GetFullPath(args[0]), packages = Path.Combine(folder, "packages");
if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any()) {
    Console.Error.WriteLine($"{folder} is not empty.");
    return 2;
}
_ = Directory.CreateDirectory(packages);
(int packed, string said) = await Run(root, "pack", "src/Diagramma", "-c", "Release", "-o", packages);
if (packed != 0) {
    Console.Error.WriteLine(said);
    return 1;
}
// Diagramma comes from the folder alone, also when nuget.org has one of the same version.
File.WriteAllText(Path.Combine(folder, "nuget.config"), """
    <configuration>
      <packageSources><clear /><add key="here" value="packages" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources>
      <packageSourceMapping>
        <packageSource key="here"><package pattern="Diagramma" /></packageSource>
        <packageSource key="nuget.org"><package pattern="*" /></packageSource>
      </packageSourceMapping>
    </configuration>
    """);

string templates = Path.Combine(root, "src/Diagramma.Editor.Web/wwwroot/element/templates");
string[] types = args.Length > 1 ? args[1..] : [.. Directory.GetDirectories(templates).Select(path => Path.GetFileName(path)!).Order(StringComparer.Ordinal)];
int faults = 0;
await Parallel.ForEachAsync(types, new ParallelOptions { MaxDegreeOfParallelism = 2 }, async (type, cancel) => {
    string own = Path.Combine(folder, type); // or type/template, for that one
    string source = File.ReadAllText(type.Contains('/', StringComparison.Ordinal) ? Path.Combine(templates, type + ".mmd") : Directory.GetFiles(Path.Combine(templates, type), "*.mmd").Order(StringComparer.Ordinal).First());
    _ = Directory.CreateDirectory(own);
    using (var editor = new DiagramEditor())
        File.WriteAllText(Path.Combine(own, "diagram.cs"), editor.WriteCSharp(source).Code);
    (int exit, string output) = await Run(own, "run", "--file", "diagram.cs");
    string file = Path.Combine(own, "diagram.svg"), drawn = File.Exists(file) ? File.ReadAllText(file) : "", expected = MermaidDiagram.ToSvg(source, cancellationToken: cancel);
    File.WriteAllText(Path.Combine(own, "expected.svg"), expected);
    string result = exit != 0 ? $"exit {exit}: {output}" : Same(drawn, expected) is { Length: > 0 } same ? same : $"DIFFERENT, {drawn.Length} and {expected.Length} characters";
    if (!result.StartsWith("same", StringComparison.Ordinal))
        _ = Interlocked.Increment(ref faults);
    Console.WriteLine($"{type}: {result}");
});
Console.WriteLine($"{types.Length - faults} of {types.Length} the same");
return faults == 0 ? 0 : 1;

// A builder's title is also there for screen readers, in types where Mermaid's is only drawn; and it can write links in another order.
static string Same(string drawn, string expected) {
    if (drawn == expected)
        return "same";
    string bare = Regex.Replace(drawn, "\n?<title>[^<]*</title>", "", RegexOptions.None, TimeSpan.FromSeconds(5)).Replace(" role=\"img\"", "", StringComparison.Ordinal);
    if (bare == expected)
        return "same, with a title for screen readers";
    return bare.Split('\n').Order(StringComparer.Ordinal).SequenceEqual(expected.Split('\n').Order(StringComparer.Ordinal)) ? "same, in another order" : "";
}

async Task<(int, string)> Run(string directory, params string[] arguments) {
    var start = new ProcessStartInfo("dotnet", arguments) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
    if (directory != root) {
        start.Environment["NUGET_PACKAGES"] = Path.Combine(folder, "cache");
        // Where `dotnet run` builds a file (on Linux and macOS): nothing stays outside the folder, and an earlier run's build is not taken for this one.
        start.Environment["XDG_DATA_HOME"] = Path.Combine(folder, "data");
    }
    using Process process = Process.Start(start)!;
    Task<string> output = process.StandardOutput.ReadToEndAsync(), error = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    return (process.ExitCode, await output + await error);
}

static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;
