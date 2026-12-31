// dotnet run -c Release -- <checkout of Mermaid>          counts and times, and prints the tables as Markdown
// dotnet run -c Release -- <checkout of Mermaid> count    counts alone, in a few seconds
using System.Globalization;
using System.Reflection;
using System.Xml;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using Comparison;

if (args.Length == 0) {
    Console.Error.WriteLine("Name a checkout of Mermaid, as the readme says.");
    return 2;
}
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
List<Example> examples = Examples.Read(args[0]);
HashSet<Example>[] drawn = Libraries.All.Select(library => examples.Where(example => Draws(library.ToSvg, example.Source)).ToHashSet()).ToArray();

Console.WriteLine($"| Type | Examples | {string.Join(" | ", Libraries.All.Select(static library => $"{library.Name} {Version(library.Of)}"))} |");
Console.WriteLine("|---|" + string.Concat(Enumerable.Repeat("---:|", Libraries.All.Length + 1)));
foreach (IGrouping<string, Example>? type in examples.GroupBy(static example => example.Type).OrderBy(static group => group.Key, StringComparer.OrdinalIgnoreCase))
    Console.WriteLine($"| {type.Key} | {type.Count()} | {string.Join(" | ", drawn.Select(set => type.Count(set.Contains)))} |");
Console.WriteLine($"| **All** | **{examples.Count}** | {string.Join(" | ", drawn.Select(static set => $"**{set.Count}**"))} |");
Console.WriteLine();
foreach (Example example in examples.Where(example => !drawn[0].Contains(example)))
    Console.WriteLine($"Diagramma does not draw {example.Name}.");
List<Example> timed = Examples.Timed(examples.Where(example => drawn.All(set => set.Contains(example))));
foreach (Example example in timed) {
    foreach ((string Name, Type Of, Func<string, string> ToSvg) library in Libraries.All) {
        try { library.ToSvg(example.Source); }
        catch (Exception exception) { Console.WriteLine($"{library.Name} does not draw {example.Name}: {exception.Message}"); }
    }
}
if (args.Length > 1)
    return 0;

// BenchmarkDotNet runs each case in a process of its own, which reads its text from here.
string folder = Directory.CreateTempSubdirectory("comparison").FullName;
try {
    foreach (Example example in timed)
        File.WriteAllText(Path.Combine(folder, example.Name + ".mmd"), example.Source);
    Environment.SetEnvironmentVariable(Rendering.FolderVariable, folder);
    ManualConfig config = ManualConfig.CreateEmpty().AddJob(Job.Default.WithMaxIterationCount(20)).AddDiagnoser(MemoryDiagnoser.Default)
        .AddColumnProvider(DefaultColumnProviders.Instance).AddLogger(new StreamLogger(Path.Combine(folder, "log.txt")))
        .WithArtifactsPath(Path.Combine(folder, "artifacts"));
    Summary summary = BenchmarkRunner.Run<Rendering>(config);
    Console.WriteLine(string.Join("  \n", summary.HostEnvironmentInfo.ToFormattedString().Where(static line => line.Trim().Length > 0)) + "\n");
    foreach (bool isTime in (ReadOnlySpan<bool>)[true, false]) {
        Console.WriteLine($"| {(isTime ? "Time, ms" : "Allocated, KB")} | {string.Join(" | ", Libraries.All.Select(static library => library.Name))} |");
        Console.WriteLine("|---|" + string.Concat(Enumerable.Repeat("---:|", Libraries.All.Length)));
        foreach (Example example in timed)
            Console.WriteLine($"| {example.Type} ({example.Name}) | {string.Join(" | ", Libraries.All.Select(library => Cell(summary, example.Name, library.Name, isTime)))} |");
        Console.WriteLine();
    }
}
finally {
    Directory.Delete(folder, recursive: true);
}
return 0;

static string Cell(Summary summary, string example, string library, bool isTime) {
    BenchmarkReport? report = summary.Reports.FirstOrDefault(report => (string)report.BenchmarkCase.Parameters["Example"] == example && (string)report.BenchmarkCase.Parameters["Library"] == library);
    if (report?.ResultStatistics is not { } time)
        return "failed";
    return isTime ? $"{time.Mean / 1e6:0.000} ±{time.ConfidenceInterval.Margin / 1e6:0.000}"
        : $"{report.GcStats.GetBytesAllocatedPerOperation(report.BenchmarkCase) / 1024.0:N0}";
}

// Drawn: no exception, within 30 seconds, and what comes back is XML with <svg> at its root. It does not say that the drawing is right.
static bool Draws(Func<string, string> toSvg, string source) {
    try {
        Task<string> drawing = Task.Factory.StartNew(() => toSvg(source), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        if (!drawing.Wait(TimeSpan.FromSeconds(30)))
            return false;
        using var reader = XmlReader.Create(new StringReader(drawing.Result), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
        reader.MoveToContent();
        bool isSvg = reader.LocalName == "svg";
        while (reader.Read()) { }
        return isSvg;
    }
    catch (Exception exception) when (exception is not OutOfMemoryException) {
        return false;
    }
}

static string Version(Type type) {
    return type.Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";
}
