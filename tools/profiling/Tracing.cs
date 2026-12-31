using System.Diagnostics;
using System.Diagnostics.Tracing;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Microsoft.Diagnostics.NETCore.Client;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Etlx;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Parsers.Clr;

namespace Diagramma.Profiling;

/// <summary>
/// An EventPipe session on this process (CPU samples every millisecond, a GC allocation tick every ~100 KB) while the chosen
/// stages run over the sources in a loop, then the methods ranked: own time (the first Diagramma frame of each sample, so
/// framework callees count to their Diagramma caller), inclusive time, and allocation by first Diagramma frame and by type.
/// </summary>
internal static class Tracing {
    private const string Library = "Diagramma";

    internal static int Run(List<Corpus.Item> items, string stage, double seconds, int top) {
        if (items.Count == 0) {
            Console.Error.WriteLine("no sources");
            return 1;
        }
        using var context = new MermaidParserContext();
        bool cells = stage is "cells" or "all", pixels = stage is "pixels" or "svg" or "png" or "all";
        bool svg = stage is "svg" or "all", png = stage is "png" or "all";
        var prepared = new List<(MermaidDocument? Doc, PixelScene? Scene, Corpus.Item Item)>();
        // Prepared scenes for svg/png-only runs; a warm-up pass for everything.
        foreach (var item in items) {
            PixelScene? scene = null;
            if (stage is "svg" or "png")
                _ = MermaidDiagram.TryArrange(context.ParseReused(item.Source), out scene, Measure.Options(DiagramTheme.Default, item.Hostile));
            prepared.Add((null, scene, item));
        }
        void Once() {
            foreach (var (_, scene, item) in prepared) {
                if (cells)
                    _ = MermaidDiagram.TryArrangeText(context.ParseReused(item.Source), out _, new TextLayoutOptions { Width = 160 });
                var pixelScene = scene;
                if (stage is "pixels" or "all")
                    _ = MermaidDiagram.TryArrange(context.ParseReused(item.Source), out pixelScene, Measure.Options(DiagramTheme.Default, item.Hostile));
                if (pixelScene is null)
                    continue;
                if (svg)
                    new ImageRenderer().RenderSvg(pixelScene);
                if (png)
                    new ImageRenderer().RenderPng(pixelScene);
            }
        }
        var warm = Stopwatch.StartNew();
        Once();
        Console.WriteLine($"one pass over {items.Count} sources: {warm.Elapsed.TotalMilliseconds:F0} ms (warm-up)");

        string path = Path.Combine(Path.GetTempPath(), $"diagramma-trace-{Environment.ProcessId}.nettrace");
        var providers = new[] {
            new EventPipeProvider("Microsoft-DotNETCore-SampleProfiler", EventLevel.Informational),
            new EventPipeProvider("Microsoft-Windows-DotNETRuntime", EventLevel.Verbose,
                (long)(ClrTraceEventParser.Keywords.GC | ClrTraceEventParser.Keywords.Loader | ClrTraceEventParser.Keywords.Jit | ClrTraceEventParser.Keywords.NGen)),
        };
        var client = new DiagnosticsClient(Environment.ProcessId);
        long allocated = GC.GetAllocatedBytesForCurrentThread(), passes = 0;
        var clock = Stopwatch.StartNew();
        using (var session = client.StartEventPipeSession(providers, requestRundown: true, circularBufferMB: 1024)) {
            using var file = File.Create(path);
            var copy = Task.Run(() => session.EventStream.CopyTo(file));
            do {
                Once();
                passes++;
            } while (clock.Elapsed.TotalSeconds < seconds);
            session.Stop();
            copy.Wait();
        }
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Console.WriteLine($"{passes} passes in {clock.Elapsed.TotalSeconds:F1} s, {clock.Elapsed.TotalMilliseconds / passes:F1} ms and {allocated / passes / 1e6:F2} MB per pass");

        string etlx = TraceLog.CreateFromEventPipeDataFile(path);
        using var log = new TraceLog(etlx);
        var own = new Dictionary<string, double>(StringComparer.Ordinal);
        var self = new Dictionary<string, double>(StringComparer.Ordinal);
        var inclusive = new Dictionary<string, double>(StringComparer.Ordinal);
        var ownAlloc = new Dictionary<string, double>(StringComparer.Ordinal);
        var inclusiveAlloc = new Dictionary<string, double>(StringComparer.Ordinal);
        var typeAlloc = new Dictionary<string, double>(StringComparer.Ordinal);
        double samples = 0, ticks = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (TraceEvent ev in log.Events) {
            bool sample = ev.ProviderName == "Microsoft-DotNETCore-SampleProfiler";
            double weight;
            string? type = null;
            if (sample) {
                weight = 1;
            }
            else if (ev is GCAllocationTickTraceData tick) {
                weight = tick.AllocationAmount64;
                type = tick.TypeName;
            }
            else {
                continue;
            }

            var stack = ev.CallStack();
            string? first = null, topFrame = null;
            seen.Clear();
            if (stack is not null)
                topFrame = stack.CodeAddress.ModuleName + "!" + Shorten(stack.CodeAddress.FullMethodName);
            for (var frame = stack; frame is not null; frame = frame.Caller) {
                var address = frame.CodeAddress;
                if (!string.Equals(address.ModuleName, Library, StringComparison.OrdinalIgnoreCase))
                    continue;
                string name = Shorten(address.FullMethodName);
                first ??= name;
                if (seen.Add(name))
                    (sample ? inclusive : inclusiveAlloc)[name] = (sample ? inclusive : inclusiveAlloc).GetValueOrDefault(name) + weight;
            }
            if (first is null)
                continue;
            if (sample) {
                samples++;
                own[first] = own.GetValueOrDefault(first) + 1;
                string key = topFrame == null || topFrame.StartsWith(Library + "!", StringComparison.OrdinalIgnoreCase) ? first : topFrame + " <- " + first;
                self[key] = self.GetValueOrDefault(key) + 1;
            }
            else {
                ticks += weight;
                ownAlloc[first] = ownAlloc.GetValueOrDefault(first) + weight;
                string key = $"{type} <- {first}";
                typeAlloc[key] = typeAlloc.GetValueOrDefault(key) + weight;
            }
        }
        void Print(string title, Dictionary<string, double> table, double total, Func<double, string> show) {
            Console.WriteLine($"\n{title}");
            foreach (var (name, value) in table.OrderByDescending(p => p.Value).Take(top))
                Console.WriteLine($"  {value / total * 100,5:F1}%  {show(value),10}  {name}");
        }
        double perPassMs = clock.Elapsed.TotalMilliseconds / passes / Math.Max(1, samples);
        Print("own CPU (first Diagramma frame; framework callees included)", own, samples, v => $"{v * perPassMs:F2} ms");
        Print("self CPU (top frame; framework frames with their first Diagramma caller)", self, samples, v => $"{v * perPassMs:F2} ms");
        Print("inclusive CPU", inclusive, samples, v => $"{v * perPassMs:F2} ms");
        double scale = allocated / Math.Max(1, ticks) / passes;
        Print("own allocation (first Diagramma frame)", ownAlloc, ticks, v => $"{v * scale / 1e3:F0} KB");
        Print("inclusive allocation", inclusiveAlloc, ticks, v => $"{v * scale / 1e3:F0} KB");
        Print("allocation by type and first Diagramma frame", typeAlloc, ticks, v => $"{v * scale / 1e3:F0} KB");
        Console.WriteLine($"\n(per pass; {samples} CPU samples, {ticks / 1e6:F0} MB in allocation ticks)");
        try {
            File.Delete(path);
            File.Delete(etlx);
        }
        catch (IOException) {
        }
        return 0;
    }

    /// <summary>Drops the namespace and parameter list: <c>LayeredGraph.Rank</c>.</summary>
    private static string Shorten(string full) {
        int paren = full.IndexOf('(', StringComparison.Ordinal);
        string name = paren >= 0 ? full[..paren] : full;
        int lastDot = name.LastIndexOf('.');
        int typeDot = lastDot > 0 ? name.LastIndexOf('.', lastDot - 1) : -1;
        return typeDot >= 0 ? name[(typeDot + 1)..] : name;
    }
}
