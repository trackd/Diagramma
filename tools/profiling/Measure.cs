using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Profiling;

/// <summary>Time, allocation and output hashes per source and stage.</summary>
internal static class Measure {
    /// <summary>The options every JSON file this tool writes shares: one instance, so its metadata is built once.</summary>
    internal static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>Mermaid 13's limits, which an integrator may set for pixels: the hostile sources are measured at these.</summary>
    internal static PixelLayoutOptions Options(DiagramTheme theme, bool hostile) {
        var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 800, Now = Now, IncludeSource = false };
        return hostile ? options with { MaxNodes = 10_000, MaxEdges = 5_000, MaxDepth = 100 } : options;
    }

    /// <summary>The Exporter's fixed date, so Gantt drawings do not change with the day.</summary>
    private static readonly DateTime Now = new(2026, 1, 7);

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..24];
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes))[..24];

    /// <summary>Best time (µs) and least allocation of <paramref name="runs"/> runs; fewer runs when one takes over 300 ms.</summary>
    private static (double Us, long Bytes, T Result) Best<T>(int runs, Func<object?> prepare, Func<object?, T> work) {
        double best = double.MaxValue;
        long bytes = long.MaxValue;
        T result = default!;
        for (int run = 0; run < runs; run++) {
            object? input = prepare();
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            result = work(input);
            double us = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            bytes = Math.Min(bytes, GC.GetAllocatedBytesForCurrentThread() - before);
            best = Math.Min(best, us);
            if (us > 300_000 && run >= 1)
                break;
        }
        return (Math.Round(best), bytes, result);
    }

    internal static int Run(List<Corpus.Item> items, string output, int runs, bool timed) {
        using var context = new MermaidParserContext();
        // Warm up the shared paths.
        for (int i = 0; i < 3; i++) {
            var warm = MermaidDiagram.Arrange(context.ParseReused("flowchart LR\n A-->B"), Options(DiagramTheme.Default, false));
            new ImageRenderer().RenderPng(warm!);
            MermaidDiagram.ArrangeText(context.ParseReused("flowchart LR\n A-->B"));
        }
        if (!timed)
            runs = 1;
        var results = new JsonArray();
        var total = Stopwatch.StartNew();
        foreach (var item in items) {
            var r = new JsonObject { ["id"] = item.Id, ["type"] = item.Type };
            var clock = Stopwatch.StartNew();
            void Stage(string key, Action action) {
                try {
                    action();
                }
                catch (Exception e) {
                    r[key] = "throw " + e.GetType().Name + ": " + e.Message;
                }
            }
            string Why(MermaidDocument doc) {
                foreach (var d in doc.Diagnostics) {
                    if (d.Severity == DiagnosticSeverity.Error)
                        return "none " + d.Code;
                }

                return "none";
            }
            Stage("parse", () => {
                var parse = Best(runs, () => null, _ => {
                    using var doc = context.ParseReused(item.Source);
                    return doc.NodeCount;
                });
                r["parseUs"] = parse.Us;
                r["parseBytes"] = parse.Bytes;
            });
            // Cells at 160 columns (timed) and 80 (hashed).
            Stage("cells160", () => {
                var cells = Best(runs, () => context.ParseReused(item.Source), doc => (doc, MermaidDiagram.TryArrangeText((MermaidDocument)doc!, out TextScene? cells, new TextLayoutOptions { Width = 160 }) ? cells : null));
                if (cells.Result.Item2 is not { } scene) {
                    r["cells160"] = Why((MermaidDocument)cells.Result.doc!);
                    return;
                }
                r["cellUs"] = cells.Us;
                r["cellBytes"] = cells.Bytes;
                r["cells160"] = Hash(scene.ToText());
                r["cells80"] = MermaidDiagram.TryArrangeText(context.ParseReused(item.Source), out TextScene? narrow) ? Hash(narrow.ToText()) : "none";
            });
            foreach (var (theme, name) in new[] { (DiagramTheme.Default, "m13"), (DiagramTheme.Classic, "default") }) {
                bool time = name == "m13";
                var options = Options(theme, item.Hostile);
                PixelScene? pixels = null;
                Stage("px-" + name, () => {
                    var px = Best(time ? runs : 1, () => context.ParseReused(item.Source), doc => (doc, MermaidDiagram.TryArrange((MermaidDocument)doc!, out PixelScene? drawn, options) ? drawn : null));
                    pixels = px.Result.Item2;
                    if (pixels is null) {
                        r["px-" + name] = Why((MermaidDocument)px.Result.doc!);
                    }
                    else if (time) {
                        r["pxUs"] = px.Us;
                        r["pxBytes"] = px.Bytes;
                    }
                });
                if (pixels is null)
                    continue;
                Stage("svg-" + name, () => {
                    var svg = Best(time ? runs : 1, () => null, _ => new ImageRenderer().RenderSvg(pixels));
                    r["svg-" + name] = Hash(svg.Result);
                    if (time) {
                        r["svgUs"] = svg.Us;
                        r["svgBytes"] = svg.Bytes;
                        r["svgLength"] = svg.Result.Length;
                    }
                });
                Stage("png-" + name, () => {
                    var png = Best(time ? Math.Min(runs, 3) : 1, () => null, _ => new ImageRenderer().RenderPng(pixels));
                    r["png-" + name] = Hash(png.Result);
                    if (time) {
                        r["pngUs"] = png.Us;
                        r["pngBytes"] = png.Bytes;
                    }
                });
            }
            results.Add(r);
            if (clock.Elapsed.TotalSeconds > 5)
                Console.Error.WriteLine($"  slow: {item.Id} {clock.Elapsed.TotalSeconds:F1} s");
        }
        File.WriteAllText(output, results.ToJsonString(Indented));
        Console.WriteLine($"{results.Count} sources in {total.Elapsed.TotalSeconds:F0} s -> {output}");
        PrintTypes(results);
        return 0;
    }

    private static double Num(JsonNode? node, string key) => node?[key] is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? double.Parse(v.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture) : 0;

    private static void PrintTypes(JsonArray results) {
        Console.WriteLine($"{"type",-14}{"n",5}{"parse ms",10}{"cell ms",10}{"cell MB",9}{"px ms",10}{"px MB",9}{"svg ms",9}{"png ms",9}  worst (px+svg+png)");
        foreach (var group in results.GroupBy(r => (string)r!["type"]!).OrderBy(g => g.Key, StringComparer.Ordinal)) {
            var worst = group.MaxBy(r => Num(r, "pxUs") + Num(r, "svgUs") + Num(r, "pngUs"));
            Console.WriteLine($"{group.Key,-14}{group.Count(),5}{group.Sum(r => Num(r, "parseUs")) / 1000,10:F1}{group.Sum(r => Num(r, "cellUs")) / 1000,10:F1}{group.Sum(r => Num(r, "cellBytes")) / 1e6,9:F1}" +
                $"{group.Sum(r => Num(r, "pxUs")) / 1000,10:F1}{group.Sum(r => Num(r, "pxBytes")) / 1e6,9:F1}{group.Sum(r => Num(r, "svgUs")) / 1000,9:F1}" +
                $"{group.Sum(r => Num(r, "pngUs")) / 1000,9:F1}  {worst?["id"]} {(Num(worst, "pxUs") + Num(worst, "svgUs") + Num(worst, "pngUs")) / 1000:F0} ms");
        }
    }

    private static double Num(JsonArray pair, int index) => double.Parse(pair[index]!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);

    private static readonly string[] Hashes = ["cells80", "cells160", "svg-m13", "png-m13", "svg-default", "png-default", "px-m13", "px-default", "error"];
    private static readonly string[] Metrics = ["parseUs", "parseBytes", "cellUs", "cellBytes", "pxUs", "pxBytes", "svgUs", "svgBytes", "pngUs", "pngBytes"];

    /// <summary>A run's sources by id; a repeated id (one source in two directories) is told apart by its count, #2 on.</summary>
    private static Dictionary<string, JsonNode?> ById(string path) {
        var byId = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (JsonNode? r in JsonNode.Parse(File.ReadAllText(path))!.AsArray()) {
            string id = (string)r!["id"]!, key = id;
            for (int n = 2; byId.ContainsKey(key); n++)
                key = id + "#" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            byId[key] = r;
        }
        return byId;
    }

    internal static int Compare(string basePath, string headPath, string? ledger) {
        var before = ById(basePath);
        var after = ById(headPath);
        var changed = new List<string>();
        var items = new JsonArray();
        foreach (var (id, b) in before) {
            if (!after.TryGetValue(id, out var a))
                continue;
            var item = new JsonObject { ["id"] = id, ["type"] = (string)b!["type"]! };
            foreach (string metric in Metrics) {
                if (b[metric] is not null || a![metric] is not null)
                    item[metric] = new JsonArray(Num(b, metric), Num(a, metric));
            }

            foreach (string key in Hashes) {
                if (b[key]?.ToJsonString() != a![key]?.ToJsonString())
                    changed.Add($"{id} {key} {b[key]?.ToJsonString()} -> {a[key]?.ToJsonString()}");
            }

            items.Add(item);
        }
        Console.WriteLine($"{"type",-14}{"n",5}{"cell ms",16}{"cell MB",14}{"px ms",16}{"px MB",14}{"svg ms",16}{"png ms",16}");
        var summary = new JsonObject();
        foreach (var group in items.GroupBy(r => (string)r!["type"]!).OrderBy(g => g.Key, StringComparer.Ordinal)) {
            string Pair(string metric, double scale) {
                double x = group.Sum(r => r![metric] is JsonArray p ? Num(p, 0) : 0) / scale, y = group.Sum(r => r![metric] is JsonArray p ? Num(p, 1) : 0) / scale;
                return $"{x:F1}->{y:F1}";
            }
            Console.WriteLine($"{group.Key,-14}{group.Count(),5}{Pair("cellUs", 1000),16}{Pair("cellBytes", 1e6),14}{Pair("pxUs", 1000),16}{Pair("pxBytes", 1e6),14}{Pair("svgUs", 1000),16}{Pair("pngUs", 1000),16}");
            var row = new JsonObject();
            foreach (string metric in Metrics)
                row[metric] = new JsonArray(group.Sum(r => r![metric] is JsonArray p ? Num(p, 0) : 0), group.Sum(r => r![metric] is JsonArray p ? Num(p, 1) : 0));
            summary[group.Key] = row;
        }
        Console.WriteLine(changed.Count == 0 ? $"outputs: all {items.Count} compared identical ({before.Count - items.Count} only in base)" : $"outputs: {changed.Count} differ");
        foreach (string line in changed.Take(50))
            Console.WriteLine("  " + line);
        if (ledger is not null) {
            var document = new JsonObject { ["summary"] = summary, ["changed"] = new JsonArray([.. changed.Select(c => (JsonNode)c)]), ["items"] = items };
            File.WriteAllText(ledger, document.ToJsonString(Indented));
        }
        return changed.Count == 0 ? 0 : 1;
    }
}
