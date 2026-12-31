// Profiling recipe for Diagramma: see README.md.
//   gen <dir>                                   writes the hostile sources (Generators.cs) as .mmd files and index.json
//   measure <dir>... --out FILE [--n N] [--filter REGEX] [--skip REGEX] [--no-time]
//                                               per source: cells, pixels, SVG and PNG time (best of N) and allocation,
//                                               and the hashes of every output (cells at 80/160, SVG and PNG under the
//                                               default and mermaid13 themes)
//   compare BASE.json HEAD.json [--ledger FILE] per-type before/after table, changed hashes, optional ledger
//   trace <dir>... [--filter REGEX] [--stage cells|pixels|svg|png|all] [--seconds S] [--top N]
//                                               EventPipe sampling in process: methods ranked by CPU time and allocation
using System.Globalization;
using System.Text.Json;
using Diagramma.Profiling;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length == 0) {
    Console.Error.WriteLine("usage: gen <dir> | measure <dir>... --out FILE | compare BASE HEAD [--ledger FILE] | trace <dir>...");
    return 2;
}
string[] rest = args[1..];
string? Option(string name, string? fallback = null) {
    int index = Array.IndexOf(rest, name);
    return index >= 0 && index + 1 < rest.Length ? rest[index + 1] : fallback;
}
string[] Positional() {
    var list = new List<string>();
    for (int i = 0; i < rest.Length; i++) {
        if (rest[i].StartsWith("--", StringComparison.Ordinal)) {
            if (rest[i] is not "--no-time")
                i++;
            continue;
        }
        list.Add(rest[i]);
    }
    return [.. list];
}

switch (args[0]) {
    case "gen": {
        string dir = rest[0];
        Directory.CreateDirectory(dir);
        var index = new List<object>();
        int n = 0;
        foreach (var item in Generators.All()) {
            string file = $"g{++n:0000}.mmd";
            File.WriteAllText(Path.Combine(dir, file), item.Source);
            index.Add(new { file, id = item.Id, type = item.Type, length = item.Source.Length });
        }
        File.WriteAllText(Path.Combine(dir, "index.json"), JsonSerializer.Serialize(index, Measure.Indented));
        Console.WriteLine($"{n} sources in {dir}");
        return 0;
    }
    case "measure":
        return Measure.Run(Corpus.Load(Positional(), Option("--filter"), Option("--skip")), Option("--out") ?? "measure.json",
            int.Parse(Option("--n", "5")!, CultureInfo.InvariantCulture), !rest.Contains("--no-time"));
    case "compare":
        return Measure.Compare(rest[0], rest[1], Option("--ledger"));
    case "trace":
        return Tracing.Run(Corpus.Load(Positional(), Option("--filter"), Option("--skip")), Option("--stage", "all")!,
            double.Parse(Option("--seconds", "10")!, CultureInfo.InvariantCulture), int.Parse(Option("--top", "25")!, CultureInfo.InvariantCulture));
    default:
        Console.Error.WriteLine($"unknown command {args[0]}");
        return 2;
}
