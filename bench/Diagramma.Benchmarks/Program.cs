using Diagramma.Layout;
using Diagramma.Mermaid;
using BenchmarkDotNet.Running;
using Diagramma.Benchmarks;

if (args is ["--sizes"]) {
    ImagingBenchmarks.PrintSizes();
    return;
}

if (args is ["--check"]) {
    // Smoke check: every sample must parse before spending time on a benchmark run.
    foreach ((string name, string source) in Samples.Blocks)
        Console.WriteLine($"{name}: {(MermaidDiagram.TryArrangeText(source, out _) ? "ok" : "FAILED")}");
    return;
}

BenchmarkSwitcher.FromAssembly(typeof(MermaidBenchmarks).Assembly).Run(args);
