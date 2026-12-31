using BenchmarkDotNet.Running;
using Diagramma.Benchmarks;
using Diagramma.Mermaid;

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
