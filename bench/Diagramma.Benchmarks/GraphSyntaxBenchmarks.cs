using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using Diagramma.Mermaid;

namespace Diagramma.Benchmarks;

/// <summary>Source → state, class and ER syntax trees only, on a reused context (no layout).</summary>
[MemoryDiagnoser]
[ShortRunJob(RuntimeMoniker.Net10_0)]
public class GraphSyntaxBenchmarks {
    private readonly MermaidParserContext _context = new();
    private string _source = string.Empty;

    [Params("stateDiagram-v2", "classDiagram", "erDiagram")]
    public string Family { get; set; } = string.Empty;

    [GlobalSetup]
    public void Setup() {
        _source = Samples.Blocks[Family];
        if (_context.ParseReused(_source).HasErrors)
            throw new InvalidOperationException($"{Family} has syntax errors");
    }

    [Benchmark]
    public int ParseAst() => _context.ParseReused(_source).NodeCount;
}
