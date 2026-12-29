using Diagramma.Mermaid;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace Diagramma.Benchmarks;

/// <summary>Source → the ten chart-like syntax trees only, on a reused context (no lowering or layout).</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class ChartSyntaxBenchmarks {
    private readonly MermaidParserContext _context = new();
    private string _source = string.Empty;

    [Params("journey", "timeline", "packet", "pie", "quadrantChart", "sankey-beta", "treemap-beta", "radar-beta", "gantt", "xychart")]
    public string Family { get; set; } = string.Empty;

    [GlobalSetup]
    public void Setup() {
        _source = Samples.Blocks[Family];
        if (_context.Parse(_source).HasErrors)
            throw new InvalidOperationException($"{Family} has syntax errors");
    }

    [Benchmark]
    public int ParseAst() => _context.Parse(_source).NodeCount;
}
