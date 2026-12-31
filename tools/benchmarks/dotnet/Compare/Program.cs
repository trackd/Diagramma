// Diagramma.Bench.Compare: every .NET engine in one JIT process.
//   support <corpusDir> <out.json> [drawingsDir]    accept/render per source and engine (renders / errors / wrong type /
//                                     unsupported); with a folder, every SVG is kept there for correctness.mjs
//   bench [BenchmarkDotNet args]      warm throughput with MemoryDiagnoser over BENCH_CORPUS (perf/*.mmd), filtered by
//                                     BENCH_INPUTS (comma-separated names) and BENCH_ENGINES
//   bench-png [BenchmarkDotNet args]  the same for PNG: source to PNG bytes per engine that has a PNG path (PngBenchmark),
//                                     and Diagramma's split into arrange, rasterise and rasterise+encode (PngSplitBenchmark)
//   outputs <corpusDir> <outDir>      every engine's SVG and PNG of each perf input, as files, with outputs.json
//                                     (bytes and pixel size); run.mjs guard reads them for the "draws the diagram" check
using System.Diagnostics;
using System.Text.Json;
using System.Xml;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using Diagramma.Benchmarks;

if (args.Length > 0 && args[0] == "support") return Support.Run(args[1], args[2], args.Length > 3 ? args[3] : null);
if (args.Length > 0 && args[0] == "exec") return Exec.Run(args[1..]);
// `bench` stays the SVG rows alone, whatever the filter, so its results keep their shape.
if (args.Length > 0 && args[0] == "bench") {
    BenchmarkSwitcher.FromTypes([typeof(RenderBenchmark)]).Run(args[1..]);
    return 0;
}
if (args.Length > 0 && args[0] == "bench-png") {
    BenchmarkSwitcher.FromTypes([typeof(PngBenchmark), typeof(PngSplitBenchmark)]).Run(args[1..]);
    return 0;
}
if (args.Length > 2 && args[0] == "outputs") return Outputs.Run(args[1], args[2]);
Console.Error.WriteLine("usage: support <corpusDir> <out.json> [drawingsDir] | bench [BenchmarkDotNet args] | bench-png [BenchmarkDotNet args] | outputs <corpusDir> <outDir>");
return 2;

internal static class Support {
    public static int Run(string corpus, string output, string? drawings) {
        var entries = JsonDocument.Parse(File.ReadAllText(Path.Combine(corpus, "support.json"))).RootElement.EnumerateArray()
            .Select(e => (name: e.GetProperty("name").GetString()!, type: e.GetProperty("type").GetString()!)).ToList();
        var results = new List<Dictionary<string, object?>>();
        foreach (var engine in Engine.All) {
            int ok = 0;
            if (drawings is not null)
                Directory.CreateDirectory(Path.Combine(drawings, engine.Name));
            foreach (var (name, type) in entries) {
                string source = File.ReadAllText(Path.Combine(corpus, "support", name + ".mmd"));
                var r = new Dictionary<string, object?> { ["name"] = name, ["engine"] = engine.Name, ["expectedType"] = type };
                var sw = Stopwatch.StartNew();
                try {
                    var output1 = RunWithTimeout(() => engine.Render(source), TimeSpan.FromSeconds(30));
                    r["ms"] = sw.Elapsed.TotalMilliseconds;
                    r["reportedType"] = output1.ReportedType;
                    if (output1.Svg is not null) {
                        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
                        using var reader = XmlReader.Create(new StringReader(output1.Svg), settings);
                        reader.MoveToContent();
                        if (reader.LocalName != "svg")
                            throw new EngineException("output root is <" + reader.LocalName + ">", false);
                        while (reader.Read()) { }
                        r["svgLength"] = output1.Svg.Length;
                        if (drawings is not null)
                            File.WriteAllText(Path.Combine(drawings, engine.Name, name + ".svg"), engine.RenderMarked(source));
                    }
                    else {
                        r["pixels"] = output1.Pixels;
                    }

                    if (output1.Warnings.Length > 0)
                        r["warnings"] = output1.Warnings.Length;
                    r["status"] = "renders";
                    ok++;
                }
                catch (EngineException ex) {
                    r["ms"] = sw.Elapsed.TotalMilliseconds;
                    r["status"] = ex.Unsupported ? "unsupported" : "errors";
                    r["reportedType"] = ex.ReportedType;
                    r["error"] = Trim(ex.Message);
                }
                catch (TimeoutException) {
                    r["status"] = "errors";
                    r["error"] = "timeout after 30 s";
                }
                catch (Exception ex) when (ex is not OutOfMemoryException) {
                    r["ms"] = sw.Elapsed.TotalMilliseconds;
                    r["status"] = ex is XmlException ? "errors" : Engine.LooksUnsupported(ex.Message) ? "unsupported" : "errors";
                    r["error"] = Trim(ex.GetType().Name + ": " + ex.Message);
                }
                results.Add(r);
            }
            Console.WriteLine($"{engine.Name}: {ok}/{entries.Count} render");
        }
        File.WriteAllText(output, JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        return 0;
    }

    private static T RunWithTimeout<T>(Func<T> func, TimeSpan timeout) {
        var task = Task.Factory.StartNew(func, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try { if (!task.Wait(timeout)) throw new TimeoutException(); }
        catch (AggregateException ex) when (ex.InnerException is not null) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw(); }
        return task.Result;
    }

    private static string Trim(string s) => s.Length > 400 ? s[..400] + "…" : s;
}

[MemoryDiagnoser]
public class RenderBenchmark {
    private static readonly string Corpus = Environment.GetEnvironmentVariable("BENCH_CORPUS") ?? Path.GetFullPath("tools/benchmarks/.cache/corpus");

    public static IEnumerable<string> Inputs() {
        string? filter = Environment.GetEnvironmentVariable("BENCH_INPUTS");
        string[] names = filter is { Length: > 0 } ? filter.Split(',') : ["bench-flow-10", "bench-flow-50", "bench-flow-200", "bench-sequence-20", "bench-class-20", "bench-pie-10"];
        return names;
    }

    public static IEnumerable<string> Engines() {
        string? filter = Environment.GetEnvironmentVariable("BENCH_ENGINES");
        return Engine.All.Select(e => e.Name).Where(n => filter is not { Length: > 0 } || filter.Split(',').Contains(n));
    }

    [ParamsSource(nameof(Inputs))] public string Input { get; set; } = "";
    [ParamsSource(nameof(Engines))] public string EngineName { get; set; } = "";

    private string _source = "";
    private Engine _engine = null!;

    [GlobalSetup]
    public void Setup() {
        _source = File.ReadAllText(Path.Combine(Corpus, "perf", Input + ".mmd"));
        _engine = Engine.Get(EngineName);
        _ = _engine.Render(_source); // throws for an unsupported input: BenchmarkDotNet reports the case as failed
    }

    [Benchmark]
    public RenderOutput Render() => _engine.Render(_source);
}

/// <summary>Source to PNG file bytes, for every engine with a PNG path. Sizes differ per engine: `outputs` records them.</summary>
[MemoryDiagnoser]
public class PngBenchmark {
    private static readonly string Corpus = Environment.GetEnvironmentVariable("BENCH_CORPUS") ?? Path.GetFullPath("tools/benchmarks/.cache/corpus");

    public static IEnumerable<string> Inputs() => RenderBenchmark.Inputs();

    public static IEnumerable<string> Engines() {
        string? filter = Environment.GetEnvironmentVariable("BENCH_ENGINES");
        return Engine.All.Where(e => e.HasPng).Select(e => e.Name).Where(n => filter is not { Length: > 0 } || filter.Split(',').Contains(n));
    }

    [ParamsSource(nameof(Inputs))] public string Input { get; set; } = "";
    [ParamsSource(nameof(Engines))] public string EngineName { get; set; } = "";

    private string _source = "";
    private Engine _engine = null!;

    [GlobalSetup]
    public void Setup() {
        _source = File.ReadAllText(Path.Combine(Corpus, "perf", Input + ".mmd"));
        _engine = Engine.Get(EngineName);
        _ = _engine.RenderPng(_source); // throws for an unsupported input: BenchmarkDotNet reports the case as failed
    }

    [Benchmark]
    public PngOutput Png() => _engine.RenderPng(_source);
}

/// <summary>Where Diagramma's PNG time goes: source to scene, scene to pixels, scene to PNG (pixels plus the encoder).</summary>
[MemoryDiagnoser]
public class PngSplitBenchmark {
    private static readonly string Corpus = Environment.GetEnvironmentVariable("BENCH_CORPUS") ?? Path.GetFullPath("tools/benchmarks/.cache/corpus");

    public static IEnumerable<string> Inputs() => RenderBenchmark.Inputs();

    [ParamsSource(nameof(Inputs))] public string Input { get; set; } = "";

    private string _source = "";
    private readonly DiagrammaEngine _engine = new();
    private Diagramma.Rendering.PixelScene _scene = null!;

    [GlobalSetup]
    public void Setup() {
        _source = File.ReadAllText(Path.Combine(Corpus, "perf", Input + ".mmd"));
        _scene = _engine.Arrange(_source);
        _ = _engine.EncodePng(_scene);
    }

    [Benchmark] public Diagramma.Rendering.PixelScene Arrange() => _engine.Arrange(_source);
    [Benchmark] public long Rasterize() => _engine.Rasterize(_scene);
    [Benchmark] public PngOutput ScenePng() => _engine.EncodePng(_scene);
}

internal static class Outputs {
    public static int Run(string corpus, string output) {
        var inputs = JsonDocument.Parse(File.ReadAllText(Path.Combine(corpus, "perf.json"))).RootElement.EnumerateArray().Select(e => e.GetProperty("name").GetString()!).ToList();
        string? filter = Environment.GetEnvironmentVariable("BENCH_INPUTS");
        if (filter is { Length: > 0 })
            inputs = inputs.Where(filter.Split(',').Contains).ToList();
        var results = new List<Dictionary<string, object?>>();
        foreach (var engine in Engine.All) {
            Directory.CreateDirectory(Path.Combine(output, engine.Name));
            foreach (string input in inputs) {
                string source = File.ReadAllText(Path.Combine(corpus, "perf", input + ".mmd"));
                foreach (string kind in new[] { "svg", "png" }) {
                    if (kind == "svg" ? engine.Output != OutputKind.Svg : !engine.HasPng)
                        continue;
                    var r = new Dictionary<string, object?> { ["engine"] = engine.Name, ["input"] = input, ["kind"] = kind };
                    string file = Path.Combine(output, engine.Name, input + "." + kind);
                    try {
                        var task = Task.Factory.StartNew(() => {
                            if (kind == "svg") {
                                string svg = engine.Render(source).Svg!;
                                File.WriteAllText(file, svg);
                                r["bytes"] = System.Text.Encoding.UTF8.GetByteCount(svg);
                            }
                            else {
                                var png = engine.RenderPng(source);
                                File.WriteAllBytes(file, png.Png);
                                (r["bytes"], r["width"], r["height"]) = (png.Png.Length, png.Width, png.Height);
                            }
                        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                        if (!task.Wait(TimeSpan.FromSeconds(60)))
                            throw new TimeoutException("timeout after 60 s");
                        r["ok"] = true;
                        r["file"] = Path.Combine(engine.Name, input + "." + kind).Replace('\\', '/');
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException) {
                        var inner = ex is AggregateException { InnerException: { } e } ? e : ex;
                        r["ok"] = false;
                        r["error"] = inner.Message.Length > 300 ? inner.Message[..300] : inner.Message;
                    }
                    results.Add(r);
                }
            }
            Console.WriteLine($"{engine.Name}: {results.Count(r => (string)r["engine"]! == engine.Name && r["ok"] is true)} outputs");
        }
        File.WriteAllText(Path.Combine(output, "outputs.json"), JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        return 0;
    }
}
